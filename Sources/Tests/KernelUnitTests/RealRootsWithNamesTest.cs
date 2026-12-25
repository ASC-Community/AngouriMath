//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;
using static AngouriMath.Kernel.PolynomialInNames;

namespace AngouriMath.KernelTests;

/// <summary>Claims about all real roots, for all real values of the names for which some conditions hold.</summary>
public sealed class RealRootsWithNamesTest
{
    /// <summary>The conditions, the roots and the factors are lists with ';' between them.</summary>
    private static JsonNode Answer(string polynomial, string conditions, string roots, string? factors = null)
    {
        var request = new JsonObject { ["polynomial"] = polynomial, ["over"] = "real", ["roots"] = List(roots) };
        if (conditions != "") request["if"] = List(conditions);
        if (factors is not null) request["factors"] = List(factors);
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;

        static JsonArray List(string texts) => new([.. texts.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(text => JsonValue.Create(text))]);
    }

    private static void Is(string status, string? reason, JsonNode answer) => Assert.Equal((status, reason), ((string?)answer["status"], (string?)answer["reason"]));

    private const string NotFound = "no proof was found, and no numbers for the names that show it to be false", NoNumbers = "no numbers for the names were found for which all conditions hold";
    private const string Stopped = "the work was stopped before a proof was found, or numbers for the names that show it to be false";

    // ---- whole requests, as they are written

    [Theory]
    [InlineData("""{"polynomial": "x^2 - a^2", "over": "real", "roots": ["a", "-a"]}""",
        """{"status":"proved","claim":"for all real a, the real roots of x^2 - a^2 = 0 are exactly: a; -a"}""")]
    [InlineData("""{"polynomial": "a*x^2 + b*x + c", "over": "real", "if": ["a != 0", "b^2 > 4a*c"], "roots": ["(-b + sqrt(b^2 - 4a*c))/(2a)", "(-b - sqrt(b^2 - 4a*c))/(2a)"]}""",
        """{"status":"proved","claim":"for all real a, b, c with a != 0 and -4*a*c + b^2 > 0, the real roots of a*x^2 + b*x + c = 0 are exactly: (-b + sqrt(-4*a*c + b^2))/(2*a); (-b - sqrt(-4*a*c + b^2))/(2*a)"}""")]
    [InlineData("""{"polynomial": "x^2 - a", "over": "real", "roots": ["sqrt(a)", "-sqrt(a)"]}""",
        """{"status":"refuted","reason":"for a = -1: 0 + sqrt(-1) is not real","claim":"for all real a, the real roots of x^2 - a = 0 are exactly: sqrt(a); -sqrt(a)"}""")]
    [InlineData("""{"polynomial": "x^2 - a", "over": "real", "if": ["a < 0", "b <= 1", "c >= b"], "roots": []}""",
        """{"status":"proved","claim":"for all real a, b, c with a < 0 and b - 1 <= 0 and -b + c >= 0, x^2 - a = 0 has no real roots"}""")]
    [InlineData("""{"polynomial": "x^4 + x^2 + 1", "over": "real", "factors": ["x^2 + x + 1"], "roots": []}""", """{"status":"proved","claim":"x^4 + x^2 + 1 = 0 has no real roots"}""")]
    public void Requests(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    // ---- proved

    [Theory]
    // Without a square root nothing about signs is needed, but that what remains has no zero.
    [InlineData("x - a", "", "a"), InlineData("a*x - b", "a != 0", "b/a"), InlineData("(a^2 + 1)*x - b", "", "b/(a^2 + 1)"), InlineData("(x - a)^2*(x - b)", "", "a;b"), InlineData("a^2 + 1", "", ""), InlineData("a", "a < 0", "")]
    [InlineData("x^2 - a", "a > 0", "sqrt(a);-sqrt(a)"), InlineData("x^2 - a", "a >= 0", "sqrt(a);-sqrt(a)"), InlineData("x^2 + a", "a <= 0", "sqrt(-a);-sqrt(-a)"), InlineData("x^2 - a", "0 > a", "")]
    [InlineData("x^2 + a^2 + 1", "", ""), InlineData("x^2 + a^2", "a != 0", ""), InlineData("x^2 - a^2", "", "sqrt(a^2);-sqrt(a^2)")]
    // A product of conditions, and a quotient below the root.
    [InlineData("a*x^2 - b", "a*b > 0", "sqrt(b/a);-sqrt(b/a)"), InlineData("a*x^2 - b", "a*b < 0", ""), InlineData("a*x^2 - b", "a < 0;b < 0", "sqrt(b/a);-sqrt(b/a)"), InlineData("x^2 - a^3*b", "a*b >= 0", "sqrt(a^3*b);-sqrt(a^3*b)")]
    [InlineData("a*x^2 + b*x + c", "a != 0;b^2 >= 4a*c", "-b/(2a) + sqrt(b^2/(4a^2) - c/a);-b/(2a) - sqrt(b^2/(4a^2) - c/a)"), InlineData("a*x^2 + b*x + c", "b^2 < 4a*c", "")]
    [InlineData("a*x^2 + b*x + c", "a > 0;c < 0", "(-b + sqrt(b^2 - 4a*c))/(2a);(-b - sqrt(b^2 - 4a*c))/(2a)"), InlineData("a*x^2 + b*x + c", "a*c < 0", "(-b + sqrt(b^2 - 4a*c))/(2a);(-b - sqrt(b^2 - 4a*c))/(2a)")]
    // Completing the square, also in a name.
    [InlineData("x^2 + x + 1 + a^2", "", ""), InlineData("x^2 + a*x + a^2 + 1", "", ""), InlineData("x^2 - (a - b)^2", "", "sqrt((a - b)^2);-sqrt((a - b)^2)"), InlineData("(a^2 - a + 1)*x - 1", "", "1/(a^2 - a + 1)"), InlineData("x^2 + (a - b)^2", "a != b", "")]
    [InlineData("x^2 - a^2 + a*b - b^2", "", "sqrt(a^2 - a*b + b^2);-sqrt(a^2 - a*b + b^2)"), InlineData("x^2 + a^2 - a*b + b^2 + 1", "", ""), InlineData("(-a^2 + a - 1)*x - 1", "", "-1/(a^2 - a + 1)")]
    // A changed name.
    [InlineData("x^2 - 2a*x + 1", "a > 1", "a + sqrt(a^2 - 1);a - sqrt(a^2 - 1)"), InlineData("x^2 - a*x + 1", "a < -2", "(a + sqrt(a^2 - 4))/2;(a - sqrt(a^2 - 4))/2"), InlineData("x^2 - a*x + 1", "-2 < a;a < 2", ""), InlineData("x^2 - a", "a >= 2", "sqrt(a);-sqrt(a)")]
    [InlineData("x^2 + a^2 - c^2", "c > a;a > 0", "sqrt(c^2 - a^2);-sqrt(c^2 - a^2)"), InlineData("x^2 - a", "a > b;b > c;c > 0", "sqrt(a);-sqrt(a)"), InlineData("x^2 - 2a + b", "2a - b > 3", "sqrt(2a - b);-sqrt(2a - b)"), InlineData("x^2 - a*(1 - a)", "a > 0;a < 1", "sqrt(a - a^2);-sqrt(a - a^2)")]
    // Which name is changed, and in which order, makes a difference.
    [InlineData("x^2 - a - c^2", "a != b;a > 0", "sqrt(a + c^2);-sqrt(a + c^2)"), InlineData("x^2 - a + b - c^2", "a > 0;b > 0;a > b", "sqrt(a - b + c^2);-sqrt(a - b + c^2)"), InlineData("x^2 - a + 2", "a/2 > 1", "sqrt(a - 2);-sqrt(a - 2)"), InlineData("x^2 - a + b - b^4", "a > b", "sqrt(a - b + b^4);-sqrt(a - b + b^4)")]
    // A name is 0 or not.
    [InlineData("x^3 - a^3", "", "a"), InlineData("x^4 - a^4", "", "a;-a"), InlineData("x^3 - a*x", "a > 0", "0;sqrt(a);-sqrt(a)"), InlineData("x^3 - a*x", "a < 0", "0"), InlineData("x^4 + a^2*x^2 + 1", "", "")]
    // Of two conditions on the same sign both count.
    [InlineData("a*x - b", "a >= 0;-2a != 0", "b/a"), InlineData("x^2 - a", "a >= 0;0 >= -3a;a != 0", "sqrt(a);-sqrt(a)")]
    // A set: some numbers may be equal, and one may be written twice. The last claim has a root without its partner, which is not needed.
    [InlineData("x^2 - a^2", "", "a;-a;sqrt(a^2);-sqrt(a^2)"), InlineData("x^2 - a^2", "", "a;sqrt(a^2);-sqrt(a^2)"), InlineData("x - a", "b != 0", "a;a*b/b"), InlineData("x^2 - a^2", "", "a;-a;sqrt(a^2)")]
    // For some names p is not of degree 2, but it has no root there.
    [InlineData("a^2*x^2 + 1", "", ""), InlineData("a^2*x^2 + a*x + 1", "", "")]
    [InlineData("x - 1", "a > 50", "1"), InlineData("x - 1", "a > 0;a < 1", "1"), InlineData("x - 1", "a > b;b > c;c > d;d > 0", "1")]
    public void Proved(string polynomial, string conditions, string roots) => Is("proved", null, Answer(polynomial, conditions, roots));

    // ---- false for some values of the names. A careless rule could prove each of these.

    [Theory]
    // The number is real for some names only.
    [InlineData("x^2 - a", "", "sqrt(a);-sqrt(a)", "for a = -1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a", "a != 0", "sqrt(a);-sqrt(a)", "for a = -1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a", "a < 0", "sqrt(a);-sqrt(a)", "for a = -1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a", "a <= 0", "sqrt(a);-sqrt(a)", "for a = -1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a*b", "a > 0", "sqrt(a*b);-sqrt(a*b)", "for a = 1, b = -1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a*b", "a != 0;b != 0", "sqrt(a*b);-sqrt(a*b)", "for a = 1, b = -1: 0 + sqrt(-1) is not real")]
    [InlineData("a*x^2 - b", "a != 0;b > 0", "sqrt(b/a);-sqrt(b/a)", "for a = -1, b = 1: 0 + sqrt(-1) is not real")]
    [InlineData("a*x^2 + b*x + c", "a != 0", "(-b + sqrt(b^2 - 4a*c))/(2a);(-b - sqrt(b^2 - 4a*c))/(2a)", "for a = 1, b = 0, c = 1: 0 + sqrt(-1) is not real")]
    [InlineData("a*x^2 + b*x + c", "a != 0;b^2 + 4a*c > 0", "(-b + sqrt(b^2 - 4a*c))/(2a);(-b - sqrt(b^2 - 4a*c))/(2a)", "for a = 1, b = 0, c = 1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a^2 + b^2", "a > b", "sqrt(a^2 - b^2);-sqrt(a^2 - b^2)", "for a = 0, b = -1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a^2 + 1", "a > -1", "sqrt(a^2 - 1);-sqrt(a^2 - 1)", "for a = 0: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a^2 + 3a*b - b^2", "", "sqrt(a^2 - 3a*b + b^2);-sqrt(a^2 - 3a*b + b^2)", "for a = 1, b = 1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 + a^2", "a != 0", "a*sqrt(-1);-a*sqrt(-1)", "for a = 1: 0 + sqrt(-1) is not real")]
    [InlineData("x^2 - a", "a > -1/1000", "sqrt(a);-sqrt(a)", null)]
    // There is a real root for some names.
    [InlineData("x^2 + a^2", "", "", "for a = 0: there are 1 different real roots, and 0 are given")]
    [InlineData("x^2 + a", "a >= 0", "", "for a = 0: there are 1 different real roots, and 0 are given")]
    [InlineData("x^2 + a", "a != 0", "", "for a = -1: there are 2 different real roots, and 0 are given")]
    [InlineData("x^2 - a", "a > 0", "", "for a = 1: there are 2 different real roots, and 0 are given")]
    [InlineData("a*x^2 + b*x + c", "a != 0;b^2 <= 4a*c", "", "for a = 1, b = 0, c = 0: there are 1 different real roots, and 0 are given")]
    [InlineData("a*x^2 + b*x + c", "a > 0;c > 0", "", "for a = 1, b = 2, c = 1: there are 1 different real roots, and 0 are given")]
    [InlineData("x^2 + 2a*x + a^2", "a != 0", "", "for a = 1: there are 1 different real roots, and 0 are given")]
    [InlineData("x^2 + a^2 - 2a*b + b^2", "a != 0;b != 0", "", "for a = 1, b = 1: there are 1 different real roots, and 0 are given")]
    [InlineData("x^2 + a*x + 1", "a > -2", "", "for a = 2: there are 1 different real roots, and 0 are given")]
    [InlineData("x^4 + a*x^2 + 1", "", "", "for a = -2: there are 2 different real roots, and 0 are given")]
    [InlineData("x^4 + a^2*x^2", "", "", "for a = 0: there are 1 different real roots, and 0 are given")]
    [InlineData("a*x + a^2 + 1", "", "", "for a = 1: there are 1 different real roots, and 0 are given")]
    // A number that is a root, or has a value, for some names only.
    [InlineData("x^2 - a^2", "", "sqrt(a^2)", "for a = 1: there are 2 different real roots, and 1 are given")]
    [InlineData("x - a", "", "sqrt(a^2)", "for a = -1: 1 is not a root")]
    [InlineData("x^2 - a", "a >= 0", "sqrt(a)", "for a = 1: there are 2 different real roots, and 1 are given")]
    [InlineData("x^2 - a", "a > 0", "sqrt(a);-sqrt(4a)", "for a = 1: -2 is not a root")]
    [InlineData("a*x - b", "", "b/a", "for a = 0, b = 0: b/a has no value")]
    [InlineData("a*x - b", "a >= 0", "b/a", "for a = 0, b = 0: b/a has no value")]
    [InlineData("a*x - b", "a >= b;b >= 0", "b/a", "for a = 0, b = 0: b/a has no value")]
    [InlineData("a*x^2 - b", "a >= 0;b > 0", "sqrt(b/a);-sqrt(b/a)", "for a = 0, b = 1: sqrt(b/a) has no value")]
    [InlineData("(a - b)*x - 1", "a != 0;b != 0", "1/(a - b)", "for a = 1, b = 1: 1/(a - b) has no value")]
    [InlineData("(a^2 - 1)*x - 1", "a >= 1", "1/(a^2 - 1)", "for a = 1: 1/(a^2 - 1) has no value")]
    [InlineData("a*(x - 1)", "a >= 0", "1", "for a = 0: every real number is a root of the zero polynomial")]
    // The help is not to be trusted.
    [InlineData("(x - 1)*(x^2 - a)", "a >= 0", "1", "for a = 0: there are 2 different real roots, and 1 are given", "x^2 - a")]
    [InlineData("(x - 1)*(x^2 + a)", "a >= 0", "1", "for a = 0: there are 2 different real roots, and 1 are given", "x^2 + a;x^2 + 1;0;a;1")]
    public void NotProved(string polynomial, string conditions, string roots, string? reason, string? factors = null)
    {
        var answer = Answer(polynomial, conditions, roots, factors);
        if (reason is null) Is("unknown", NotFound, answer);
        else Is("refuted", reason, answer);
    }

    // With a + b > 1000 no numbers with a at most 0 are found, as none that is tried is above 1000. So these are false, and nothing refutes them: only the proof can go wrong.
    [Theory]
    [InlineData("a*(x - 1)", "", "1"), InlineData("a*x - b", "", "b/a"), InlineData("a*x - 1", "a >= 0", "1/a"), InlineData("x - 1", "", "a/a"), InlineData("a^2*x - 1", "", "1/a^2"), InlineData("a^3*b", "", ""), InlineData("(a^2 + a*b + b^2 - 1000100)*(x - 1)", "", "1")]
    [InlineData("x^2 - a", "", "sqrt(a);-sqrt(a)"), InlineData("x^2 - a", "a != 0", "sqrt(a);-sqrt(a)"), InlineData("x^2 - a^3", "", "sqrt(a^3);-sqrt(a^3)"), InlineData("a*x^2 - 1", "a >= 0", "sqrt(1/a);-sqrt(1/a)"), InlineData("a*x^2 - 1", "a != 0", "sqrt(1/a);-sqrt(1/a)")]
    [InlineData("x^2 - 2a - b + 1000", "", "sqrt(2a + b - 1000);-sqrt(2a + b - 1000)"), InlineData("x^2 - a - c^2", "", "sqrt(a + c^2);-sqrt(a + c^2)"), InlineData("x^2 - a*c", "c > 0", "sqrt(a*c);-sqrt(a*c)"), InlineData("x^2 - a*c", "a*c != 0;c > 0", "sqrt(a*c);-sqrt(a*c)")]
    [InlineData("x^2 + a^2", "", ""), InlineData("x^2 + a", "", ""), InlineData("x^2 + a", "a >= 0", ""), InlineData("x^2 + a*x + a^2", "", ""), InlineData("x^2 + a^2*c^2", "c != 0", ""), InlineData("a*x^2 + a*x + a", "", ""), InlineData("x^4 + a*x^2 + a", "", ""), InlineData("x^4 + a^2*x^2 + a^2", "", "")]
    [InlineData("x^3 + a*x", "", "0"), InlineData("(x - 1)*(x^2 + a)", "", "1", "x^2 + a"), InlineData("(x - 1)*(x^2 + a)", "a >= 0", "1", "x;x^2 + a;x^3 - x^2 + a*x - a"), InlineData("(x^2 + 2a*x + 2a^2)*(x - 1)", "", "1", "x^2 + 2a*x + 2a^2"), InlineData("x^2 + (a - 7/3)^2", "a != 0", "")]
    [InlineData("x^2 - c*b^2 - a", "c >= 0;a*c >= 0", "sqrt(c*b^2 + a);-sqrt(c*b^2 + a)"), InlineData("x^2 - a^2", "", "sqrt(a^2);-a"), InlineData("x - a", "", "sqrt(a^2)"), InlineData("x - a", "", "a;a + (a - 1000)*(b - 1000)"), InlineData("x^2 - a", "a >= 0", "sqrt(a);-a*sqrt(1/a)"), InlineData("(x - a - 1)*(x^2 + a)", "a >= 0", "a + 1")]
    public void FalseForNumbersThatAreNotTried(string polynomial, string conditions, string roots, string? factors = null)
    {
        Is("unknown", NotFound, Answer(polynomial, "a + b > 1000;" + conditions, roots, factors));
        Is("unknown", NotFound, Answer(polynomial, conditions + ";a + b > 1000", roots, factors));
    }

    // A claim about no numbers at all is not proved.
    [Theory]
    [InlineData("x^2 - a", "a > 0;a < 0", "sqrt(a);-sqrt(a)"), InlineData("x - 1", "a > b;b > a", "2"), InlineData("x - 1", "a^2 < 0", "1"), InlineData("x - 1", "a > 0;-a > 0", "1"), InlineData("x - 1", "a^2 + 1 <= 0", "2")]
    [InlineData("x - 1", "a > 1000", "1")]    // there are some, but they are not found
    public void ConditionsThatExcludeEachOther(string polynomial, string conditions, string roots) => Is("unknown", NoNumbers, Answer(polynomial, conditions, roots));

    // ---- true, and not proved

    [Theory]
    [InlineData("(x^2 + x + 1)*(x^2 + a^2 + 1)", "", "")]                                // proved with one factor as a help, see below
    [InlineData("x^2 + (a^2 + 1)*(b^2 + 1) - 2a*b*(a - 1)*(b - 1)/100", "", "")]         // a sign that no rule finds
    [InlineData("x - 1", "(a - b)*c != 0", "1/(a - b)*(a - b)")]                         // a factor of a condition
    [InlineData("a*x - 1", "a^3 > 0", "1/a", true)]
    public void TrueAndUnknown(string polynomial, string conditions, string roots, bool proved = false) => Is(proved ? "proved" : "unknown", proved ? null : NotFound, Answer(polynomial, conditions, roots));

    [Theory]
    [InlineData("(x^2 + x + 1)*(x^2 + a^2 + 1)", "", "", "x^2 + x + 1"), InlineData("(x^2 + x + 1)*(x^2 + a^2 + 1)", "", "", "2x^2 + 2a^2 + 2"), InlineData("(x^2 + a)^3*(x - 1)^2", "a > 0", "1", "x^2 + a"), InlineData("(a*x^2 + b)*(x^2 + x + a)", "a > 1;b > 0", "", "a*x^2 + b;x^2 + x + a;x;7")]
    public void WithFactors(string polynomial, string conditions, string roots, string factors) => Is("proved", null, Answer(polynomial, conditions, roots, factors));

    // ---- what is read

    [Theory]
    [InlineData("x - a", "a", "a", "'a' is not a condition: write a != 0, a < 0, a > 0, a <= 0 or a >= 0")]
    [InlineData("x - a", "a = 0", "a", "'a = 0' is not a condition: write a != 0, a < 0, a > 0, a <= 0 or a >= 0")]
    [InlineData("x - a", "0 < a < 1", "a", "'0 < a < 1' is not a condition: write a != 0, a < 0, a > 0, a <= 0 or a >= 0")]
    [InlineData("x - a", "0 <= a < 1", "a", "'<' was not expected at position 4 of ' a < 1'")]
    [InlineData("x - a", "a => 0", "a", "'a =' ends too early", true)]
    [InlineData("x - a", "a <> 0", "a", "'>' was not expected at position 1 of '> 0'")]
    [InlineData("x - a", "x > 0", "a", "'x > 0' has the unknown x: a condition is about the names")]
    [InlineData("x - a", "1 > 0", "a", "'1 > 0' is not about a name")]
    [InlineData("x - a", "a >= a", "a", "'a >= a' is not about a name")]
    [InlineData("x - a", "1/a > 0", "a", "a division by something with a letter is not a polynomial")]
    [InlineData("x - a", "", "(a, 1)", "with names or conditions a root cannot be an interval")]
    [InlineData("x^2 - a*b", "a > 0;b > 0", "sqrt(a)*sqrt(b)", "two different square roots in one number cannot be stated yet")]
    public void Declined(string polynomial, string conditions, string roots, string reason, bool startOnly = false)
    {
        var answer = Answer(polynomial, conditions, roots);
        if (startOnly) Assert.Equal("declined", (string?)answer["status"]);
        else Is("declined", reason, answer);
    }

    [Theory]
    [InlineData("""{"polynomial": "x - a", "over": "complex", "roots": ["a"], "factors": []}""", "\"factors\" are a help for claims about real roots only")]
    [InlineData("""{"polynomial": "x - a", "over": "real", "roots": ["a"], "factors": "x"}""", "\"factors\" has to be a list")]
    [InlineData("""{"polynomial": "x - a", "over": "real", "roots": ["a"], "factors": ["sqrt(x)"]}""", "a square root can only be in a root")]
    [InlineData("""{"polynomial": "x - a", "over": "both", "roots": ["a"]}""", "\"over\" has to be \"real\" or \"complex\"")]
    [InlineData("""{"polynomial": "x - a", "over": "complex", "if": ["a > 0"], "roots": ["a"]}""", "'a > 0' is not a condition: write a != 0")]
    public void DeclinedRequests(string request, string reason) => Is("declined", reason, JsonNode.Parse(Claims.Check(request))!);

    [Fact] public void ManyFactors() => Is("declined", "there may be up to 40 factors", Answer("x - a", "", "a", string.Join(';', Enumerable.Range(1, 41).Select(k => $"x^2 + {k}"))));

    // Without a limit this takes long: each of the 16 names can be the one for completing the square, then each of 15, and so on.
    [Fact] public void MuchWork() => Is("unknown", Stopped, Answer(string.Join(" + ", "xabcdfghjklmnopq".Select(letter => $"{letter}^2")) + " + 1", "", ""));
    // Each term is divided by each of the ten long conditions.
    [Fact] public void MuchWorkWithConditions() => Is("unknown", Stopped, Answer(string.Join(" + ", "xabcdfghj".Select(letter => $"{letter}^2/4")) + " + 1",
        string.Join(";", Enumerable.Range(1, 10).Select(k => $"({string.Join("+", "abcdfghjklmnop".AsEnumerable())})*({string.Join("+", "qrstuvwyzABCD".AsEnumerable())}+{k}) != 0")), ""));

    // ---- from C#

    private static readonly PolynomialInNames x = Letter('x'), a = Letter('a');

    [Fact] public void AConditionWithoutAName()
    {
        Assert.IsType<Finding.Proved>(RootSetWithNames.CheckReal(x - a, [new(5, Signs.Positive)], [new(a, 1)]));
        Assert.Equal(new Finding.Unknown(NoNumbers), RootSetWithNames.CheckReal(x - a, [new(5, Signs.Negative)], [new(a, 1)]));
        Assert.Equal(new Finding.Unknown(NoNumbers), RootSetWithNames.CheckReal(x - a, [new(0, Signs.NotZero)], [new(2 * a, 1)]));
        Assert.Equal(new Finding.Unknown(NoNumbers), RootSetWithNames.CheckReal(x - a, [new(a, Signs.None)], [new(a, 1)]));
    }
    [Fact] public void OneSignExactly()
    {
        Assert.IsType<Finding.Proved>(RootSetWithNames.CheckReal(x * x - a, [new(a, Signs.Zero)], [new(0, 1, a, 1, 1), new(0, -1, a, 1, 1)]));
        Assert.IsType<Finding.Refuted>(RootSetWithNames.CheckReal(x * x + a, [new(a, Signs.AtMostZero)], [new(0, 1)]));
        Assert.IsType<Finding.Refuted>(RootSetWithNames.CheckReal(x * x + a, [new(a, Signs.All)], [new(0, 1)]));
    }
    [Fact] public void XIsNotInACondition() => Assert.Throws<ArgumentException>(() => RootSetWithNames.CheckReal(x - a, [new(x, Signs.Positive)], [new(a, 1)]));
    [Fact] public void XIsNotInARoot() => Assert.Throws<ArgumentException>(() => RootSetWithNames.CheckReal(x - a, [], [new(x, 1)]));
    [Fact] public void ThePolynomial0() => Assert.Equal(new Finding.Refuted("every real number is a root of the zero polynomial"), RootSetWithNames.CheckReal(0, [], []));
}
