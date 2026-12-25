//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using AngouriMath.Kernel.Json;
using Xunit;

namespace AngouriMath.KernelTests;

public class ClaimsWithNamesTest
{
    private static JsonNode Answer(string polynomial, string[]? conditions, params string[] roots)
    {
        var request = new JsonObject { ["polynomial"] = polynomial, ["over"] = "complex", ["roots"] = List(roots) };
        if (conditions is not null) request["if"] = List(conditions);
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;

        static JsonArray List(string[] texts) => new([.. texts.Select(text => JsonValue.Create(text))]);
    }

    private static void Is(string status, string? reason, string? claim, JsonNode answer)
        => Assert.Equal((status, reason, claim), ((string?)answer["status"], (string?)answer["reason"], (string?)answer["claim"]));
    private static void Proved(string claim, string polynomial, string[]? conditions, params string[] roots) => Is("proved", null, claim, Answer(polynomial, conditions, roots));
    private static void Refuted(string reason, string claim, string polynomial, string[]? conditions, params string[] roots) => Is("refuted", reason, claim, Answer(polynomial, conditions, roots));
    private static void Declined(string reason, string polynomial, string[]? conditions, params string[] roots) => Is("declined", reason, null, Answer(polynomial, conditions, roots));

    // ---- whole requests, as they are written

    [Fact] public void TheQuadraticFormula() => Assert.Equal(
        """{"status":"proved","claim":"for all complex a, b, c with a != 0, the complex roots of a*x^2 + b*x + c = 0 are exactly: (-b + sqrt(-4*a*c + b^2))/(2*a); (-b - sqrt(-4*a*c + b^2))/(2*a)"}""",
        Claims.Check("""{"polynomial": "a*x^2 + b*x + c", "over": "complex", "if": ["a != 0"], "roots": ["-b/(2a) + sqrt(b^2 - 4a*c)/(2a)", "-b/(2a) - sqrt(b^2 - 4a*c)/(2a)"]}"""));
    [Fact] public void TheQuadraticFormulaWithoutItsCondition() => Assert.Equal(
        """{"status":"refuted","reason":"for a = 0, b = 0: b/a has no value","claim":"for all complex a, b, the complex roots of a*x - b = 0 are exactly: b/a"}""",
        Claims.Check("""{"polynomial": "a*x - b", "over": "complex", "roots": ["b/a"]}"""));

    // ---- what is claimed

    [Fact] public void NoConditions() => Proved("for all complex a, the complex roots of x^2 - a = 0 are exactly: sqrt(a); -sqrt(a)", "x^2 - a", null, "sqrt(a)", "-sqrt(a)");
    [Fact] public void SeveralConditions() => Proved("for all complex a, b with a - b != 0 and b != 0, the complex roots of a*b*x - b^2*x - 1 = 0 are exactly: 1/(a*b - b^2)", "(a - b)*b*x - 1", ["a != b", "0 != -b", "b != 0"], "1/(b*(a - b))");
    [Fact] public void NoRoots() => Proved("for all complex a with a != 0, a = 0 has no complex roots", "a", ["a != 0"]);
    [Fact] public void ConditionsWithoutNamesInTheRest() => Proved("for all complex a with a != 0, the complex roots of x = 0 are exactly: 0", "x", ["a != 0"], "0");
    [Fact] public void ARootTwice() => Proved("for all complex a, the complex roots of x - a = 0 are exactly: a", "x - a", null, "a", "2a/2");
    [Fact] public void Unknown() => Is("unknown", NotFound, "for all complex a, the complex roots of a^2*x + x = 0 are exactly: 0", Answer("(a^2 + 1)*x", null, "0"));
    [Fact] public void XToThe3MinusAToThe3() => Proved("for all complex a, the complex roots of x^3 - a^3 = 0 are exactly: a; -1/2*a + (1/2*a)*sqrt(-3); -1/2*a + (-1/2*a)*sqrt(-3)", "x^3 - a^3", null, "a", "a*(-1 + i*sqrt(3))/2", "-(1 + sqrt(-3))/2*a");

    // ---- which letters are names

    [Theory]
    [InlineData("a", "a"), InlineData("y", "y"), InlineData("A", "A"), InlineData("j", "j"), InlineData("2a", "2*a"), InlineData("2a*b", "2*a*b"), InlineData("a^2b", null), InlineData("a*2b", "2*a*b")]
    [InlineData("ab", null), InlineData("a1", null), InlineData("a b", null), InlineData("alpha", null), InlineData("a(b)", null), InlineData("a(b + 1)", null), InlineData("1/2a", null), InlineData("a/2b", null), InlineData("a/2", "1/2*a")]
    [InlineData("a*e", null), InlineData("a*E", null), InlineData("a*i", null), InlineData("a*I", null), InlineData("a*X", null), InlineData("a*pi", null), InlineData("a/b", null), InlineData("a^b", null), InlineData("a^(-1)", null)]
    [InlineData("sqrt(a)", null), InlineData("a*sqrt(4)", null), InlineData("a - a + 1", "1"), InlineData("a^0", null), InlineData("(a*x)^0 + b", null), InlineData("0^0 + b", null), InlineData("(x - x)^0 + b", null), InlineData("x^0 + b", "b + 1"), InlineData("-a^2", "-a^2"), InlineData("(b + a)*(b - a)", "-a^2 + b^2"), InlineData("a/0", null)]
    public void ReadingAPolynomial(string text, string? read)
    {
        var claim = (string?)Answer($"x^2 + {text}".Replace("+ -", "- "), null)["claim"];
        if (read is null) Assert.Null(claim);
        else Assert.EndsWith($"x^2 + {read} = 0 has no complex roots".Replace("+ -", "- "), claim);
    }

    [Fact] public void ANameOfTwoLetters() => Declined("'ab' is not known here: a name is one letter, and a product is written a*b", "x - ab + c", null);
    [Fact] public void ENextToANumber() => Declined("'e' cannot be used here: x is the unknown, i and e are numbers, and neither these nor X, I and E can be names", "x - 2e*a", null);
    [Fact] public void ANameBeforeABracket() => Declined("a multiplication sign is missing after 'a'", "a(x + 1)", null, "-1");
    [Fact] public void XInARoot() => Declined("'x' cannot be used here: x is the unknown, i and e are numbers, and neither these nor X, I and E can be names", "x - a", null, "x");
    [Fact] public void Sqrt() => Declined("a square root can only be in a root", "x - sqrt(a)", null);
    [Fact] public void SqrtWithoutBrackets() => Declined("'sqrt' needs brackets: write sqrt(a)", "x^2 - a", null, "sqrt a", "-sqrt a");
    [Fact] public void APowerWithExponent0() => Declined("0^0 has no value, so a power with the exponent 0 is not read if there is a name below it", "x - a^0", null, "1");

    // ---- how a root is read. Each line: the text, and the number it names. It has no value where the text has none.

    [Theory]
    [InlineData("b/(2a) + c/(2a)", "(b + c)/(2*a)"), InlineData("b/a + c/2", "(1/2*a*c + b)/a"), InlineData("a/a", "a/a"), InlineData("a*b/a", "a*b/a")]
    [InlineData("1/(1/a)", "a^2/a"), InlineData("a^(-2)", "1/(a^2)"), InlineData("0/a", "0/a"), InlineData("(1/a)^0", null), InlineData("a^0", null), InlineData("sqrt(a)^0", null), InlineData("0^0", null), InlineData("a*2^0", "a"), InlineData("a*i^0", "a")]
    [InlineData("sqrt(a)^2", "a"), InlineData("sqrt(a)*sqrt(4a)", "2*a"), InlineData("sqrt(a) + sqrt(4a)", "3*sqrt(a)"), InlineData("sqrt(a) - sqrt(9a)", "-2*sqrt(a)"), InlineData("sqrt(a^2)", "sqrt(a^2)"), InlineData("sqrt(a)^3", "a*sqrt(a)")]
    [InlineData("sqrt(1/a)^2", "a/(a^2)"), InlineData("0*sqrt(1/a)", "0/a"), InlineData("sqrt(1/a) - sqrt(1/a) + b", "a*b/a"), InlineData("sqrt(0/a)", "0/a"), InlineData("sqrt(a - a)", "0")]
    [InlineData("1/sqrt(a)", "sqrt(a)/a"), InlineData("1/sqrt(1/a)", "a*sqrt(1/a)"), InlineData("sqrt(a)/sqrt(a)", "a/a"), InlineData("1/(b/sqrt(a))", "(a^2)*sqrt(a)/(a^2*b)"), InlineData("1/(1 + sqrt(2))*a", "-a + a*sqrt(2)")]
    [InlineData("sqrt(2)*sqrt(a)", "sqrt(2*a)"), InlineData("sqrt(a)/sqrt(2)", "1/2*sqrt(2*a)"), InlineData("i*a", "a*sqrt(-1)"), InlineData("i*sqrt(3)*a", "a*sqrt(-3)"), InlineData("i*i*a", "-a"), InlineData("sqrt(-2)*sqrt(-3)*a", "(-a)*sqrt(6)")]
    [InlineData("sqrt(2) + a + sqrt(8)", "a + 3*sqrt(2)"), InlineData("(a + sqrt(b))^2", "a^2 + b + (2*a)*sqrt(b)"), InlineData("(a + sqrt(b))*(a - sqrt(b))", "a^2 - b"), InlineData("(sqrt(b) + a)/(2c) - a/(2c)", "sqrt(b)/(2*c)")]
    [InlineData("b/a + sqrt(c)/(a*b)", "(a*b^2 + a*sqrt(c))/(a^2*b)"), InlineData("sqrt(c)/(a*b) + b/a", "(a*b^2 + a*sqrt(c))/(a^2*b)"), InlineData("(a + sqrt(1/b))*(c + sqrt(1/b))", "(a*b*c + 1 + (a*b + b*c)*sqrt(1/b))/b")]
    // sqrt(-1) sqrt(-1) = -1 is not sqrt(1), so the product is not known. And (a + sqrt(b))(a - sqrt(b)) can be 0 where one of them is not.
    [InlineData("i*sqrt(a)", null), InlineData("sqrt(a)*sqrt(b)", null), InlineData("sqrt(a) + sqrt(b)", null), InlineData("sqrt(a) + sqrt(2a)", null), InlineData("1/(a + sqrt(b))", null), InlineData("sqrt(1 + sqrt(a))", null)]
    [InlineData("sqrt(1/a) + sqrt(b/(a*b))", null), InlineData("sqrt(1/a) + sqrt(1/b)", null), InlineData("a/0", null), InlineData("a/(b - b)", null), InlineData("a/(sqrt(b) - sqrt(b))", null), InlineData("sqrt(a", null), InlineData("a^b", null), InlineData("a*pi", null), InlineData("ln(a)", null), InlineData("a, b", null)]
    public void ReadingARoot(string text, string? read)
    {
        var claim = (string?)Answer("x", null, text)["claim"];
        if (read is null) Assert.Null(claim);
        else Assert.EndsWith($"the complex roots of x = 0 are exactly: {read}", claim);
    }

    // For a below 0, sqrt(1/a) is i sqrt(-1/a) and 1/sqrt(a) is -i/sqrt(-a), so the two are not the same number.
    [Fact] public void TwoRootsThatAreNotEqual() => Refuted("for a = -1: there are 2 different roots, and 1 are given",
        "for all complex a with a != 0, the complex roots of a*x^2 - 1 = 0 are exactly: sqrt(1/a); -sqrt(a)/a", "a*x^2 - 1", ["a != 0"], "sqrt(1/a)", "-1/sqrt(a)");

    // ---- conditions

    [Theory]
    [InlineData("a"), InlineData("a = 0"), InlineData("a > 0"), InlineData("a != b != c"), InlineData("!= 0"), InlineData("a !="), InlineData("0 != 0"), InlineData("a != a"), InlineData("1 != 0"), InlineData("x != 0"), InlineData("a != x"), InlineData("1/a != 0"), InlineData("a ≠ 0"), InlineData("sqrt(a) != 0"), InlineData("e != 0")]
    public void NotACondition(string condition) => Assert.Equal("declined", (string?)Answer("x - a", [condition], "a")["status"]);
    [Fact] public void TheUnknownInACondition() => Declined("'x != 0' has the unknown x: a condition is about the names", "x - a", ["x != 0"], "a");
    [Fact] public void AConditionWithoutANumber() => Declined("'0 != 0' is not about a name", "x - a", ["0 != 0"], "a");
    [Fact] public void AConditionOfAnotherKind() => Declined("'a > 0' is not a condition: write a != 0", "x - a", ["a > 0"], "a");

    // ---- requests that cannot be read

    [Theory]
    [InlineData("""{"polynomial": "a*x", "over": "complex"}""")]
    [InlineData("""{"polynomial": "a*x", "over": "complex", "roots": ["0", 1]}""")]
    [InlineData("""{"polynomial": "a*x", "over": "complex", "roots": ["\ud800"]}""")]
    [InlineData("""{"polynomial": "\ud800", "over": "complex", "roots": ["a"]}""")]
    [InlineData("""{"over": "complex", "roots": ["a"]}""")]
    [InlineData("""{"polynomial": "a*x", "roots": ["0"]}""")]
    [InlineData("""{"polynomial": "a*x", "over": "complex", "roots": ["0"], "if": "a != 0"}""")]
    [InlineData("""{"polynomial": "a*x", "over": "complex", "roots": ["0"], "if": [0]}""")]
    [InlineData("""{"polynomial": "a*x", "over": "complex", "roots": ["0"], "where": ["a != 0"]}""")]
    [InlineData("""{"left": "1", "relation": "=", "right": "1", "if": ["a != 0"]}""")]
    public void NotRead(string request) => Assert.Equal("declined", (string?)JsonNode.Parse(Claims.Check(request))!["status"]);

    [Fact] public void OverTheRealNumbers() => Assert.Equal(
        """{"status":"declined","reason":"with names or conditions \"over\" has to be \"complex\" for now: which roots are real can depend on the names"}""",
        Claims.Check("""{"polynomial": "x - a", "over": "real", "roots": ["a"]}"""));
    [Fact] public void AnInterval() => Declined("an interval holds real roots only, and with names all complex roots are asked for", "x - a", null, "(1, 2)");

    // ---- a request without names is answered as before

    // sqrt(8) is 2 sqrt(2), and only without names that is seen in a pair.
    [Theory, InlineData("complex"), InlineData("real")]
    public void AnEmptyListOfConditions(string over) => Assert.Equal(
        """{"status":"proved","claim":"the OVER roots of x^2 - 8 = 0 are exactly: 0 + sqrt(8); 0 - sqrt(8)"}""".Replace("OVER", over),
        Claims.Check("""{"polynomial": "x^2 - 8", "over": "OVER", "if": [], "roots": ["2sqrt(2)", "-sqrt(8)"]}""".Replace("OVER", over)));
    [Fact] public void WithoutNames() => Declined("'X' is not known here: a polynomial has the unknown x and fractions", "X - 1", null, "1");
    [Fact] public void WithoutNamesInARoot() => Declined("'pi' is not known here: a root is written with fractions, sqrt and i, or as an interval (a, b)", "x - 1", null, "pi");
    [Fact] public void ANameInARootOnly() => Refuted("for a = 0: 0 is not a root", "for all complex a, the complex roots of x - 1 = 0 are exactly: a", "x - 1", null, "a");

    // ---- a short text can ask for hours of work

    [Fact] public void AHighDegree() => Declined("with names the degree may be up to 40, and the powers of all letters count together", "a*x^40", null);
    [Fact] public void TheHighestDegree() => Assert.Equal("proved", (string?)Answer("(x - a)^40", null, "a")["status"]);
    [Fact] public void ManyTerms() => Declined("a polynomial has more than 200 terms", "(a + b + c + d + x)^8", null);
    [Fact] public void ManyTermsInARoot() => Declined("a polynomial has more than 200 terms", "x", null, "(a + b + c + d + k)^4*(a + m + n)^4");
    [Fact] public void ManyRoots() => Declined("with names there may be up to 40 roots and 10 conditions", "x - a", null, [.. Enumerable.Range(0, 41).Select(k => $"a + {k}")]);
    [Fact] public void ManyConditions() => Declined("with names there may be up to 40 roots and 10 conditions", "x - a", [.. Enumerable.Range(0, 11).Select(k => $"a != {k}")], "a");

    private const string TooMuchToRead = "reading this takes too much work", Stopped = "the work was stopped before a proof was found, or numbers for the names that show it to be false";
    private const string NotFound = "no proof was found, and no numbers for the names that show it to be false";

    public static TheoryData<string, string, string[], string[]> Slow()
    {
        const string many = "(a^2 + b^2/3 + c^2/7)^17*a^6", unlike = "(a/7^25 + b/11^25 + 1/13^25)^18", p = "(x - 1)*(a^2 + 1)";
        string[] conditions = [.. Enumerable.Range(1, 9).Select(k => $"(a^2 + b^2/{2 * k + 3} + c^2/7)^17*a^6 != 0"), $"{many} != 0"];
        return new()
        {
            // The root 1 in 40 ways, true but not proved, as a^2 + 1 may be 0. The parts of the first differ by numbers only, and those of the second are all different.
            { Stopped, p, conditions, All(k => $"{many}/({k}*{many})*{k}*sqrt({many}/({many}))") },
            { Stopped, p, conditions, All(k => $"({many} + {k})/({many} + {k})*sqrt(({many} + {k}*b)/({many} + {k}*b))") },
            // The common denominator of all is 40 times as long as each.
            { Stopped, string.Join(" + ", Enumerable.Range(1, 38).Select(k => $"a*x^{k}/(7^99 + {k})")), ["a != 0"], ["0"] },
            { TooMuchToRead, "x", [], [$"{unlike}/({unlike})" + string.Concat(Enumerable.Repeat("+1", 900))] },
            { TooMuchToRead, "x", [], ["(" + string.Join(" + ", Enumerable.Range(1, 40).Select(k => $"a^{k}/((7^99)^6 + {k})")) + ")*(b + c)"] },
            { TooMuchToRead, "x", [.. Enumerable.Range(1, 10).Select(k => string.Join(" + ", Enumerable.Repeat("0*(a + b + 1/7)^18", 90)) + " != a")], [.. Enumerable.Repeat(string.Join(" + ", Enumerable.Repeat("0*(a + b + 1/7)^18", 90)), 40)] },
        };

        static string[] All(Func<int, string> root) => [.. Enumerable.Range(1, 40).Select(root)];
    }

    // Each takes up to some seconds. Without a limit it would be minutes.
    [Theory, MemberData(nameof(Slow))]
    public void MuchWork(string reason, string polynomial, string[] conditions, string[] roots)
    {
        var time = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(reason, (string?)Answer(polynomial, conditions, roots)["reason"]);
        Assert.True(time.Elapsed < TimeSpan.FromSeconds(20), $"{time.Elapsed}");
    }
}
