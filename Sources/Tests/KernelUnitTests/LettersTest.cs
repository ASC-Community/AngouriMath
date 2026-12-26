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
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

/// <summary>Claims for every x with more letters than x.</summary>
public class LettersTest
{
    private const string All = "abcdfghjklmnopqrstuvwyzABCDFGHJKLMNOPQRSTUVWYZ";

    private static JsonArray Names(string letters) => new([.. letters.Prepend('x').Select(letter => (JsonNode)letter.ToString())]);
    private static JsonNode Equal(string letters, string left, string right)
        => JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = "=", ["right"] = right, ["for_all"] = Names(letters) }.ToJsonString()))!;
    private static JsonNode Antiderivative(string letters, string F, string f)
        => JsonNode.Parse(Claims.Check(new JsonObject { ["antiderivative"] = F, ["of"] = f, ["for_all"] = Names(letters) }.ToJsonString()))!;
    private static string? Status(JsonNode answer) => (string?)answer["status"];

    // ---- whole requests

    [Theory]
    [InlineData("""{"left": "x^2 - a^2", "relation": "=", "right": "(x - a)*(x + a)", "for_all": ["x", "a"]}""",
        """{"status":"proved","claim":"for every real x, a for which both sides have a value: x*x - a*a = (x - a)*(x + a)"}""")]
    [InlineData("""{"antiderivative": "arctan(x/a)/a", "of": "1/(a^2 + x^2)", "for_all": ["x", "a"]}""",
        """{"status":"proved","claim":"for every real x, a for which F = arctan(x/a)/a, its derivative F' with respect to x by the rules and f = 1/(a*a + x*x) have a value: F' = f"}""")]
    [InlineData("""{"left": "sqrt(a^2*x)", "relation": "=", "right": "a*sqrt(x)", "for_all": ["x", "a"]}""",
        """{"status":"refuted","reason":"for x = 2, a = -1 the left side is larger","claim":"for every real x, a for which both sides have a value: sqrt(a*a*x) = a*sqrt(x)"}""")]
    [InlineData("""{"antiderivative": "a*x^2", "of": "a*x", "for_all": ["x", "a"]}""",
        """{"status":"refuted","reason":"for x = 2, a = 2 F' is larger","claim":"for every real x, a for which F = a*(x*x), its derivative F' with respect to x by the rules and f = a*x have a value: F' = f"}""")]
    [InlineData("""{"left": "ln(-a^2)*x", "relation": "=", "right": "0", "for_all": ["x", "a"]}""",
        """{"status":"unknown","reason":"no numbers for the letters were found for which all of it has a value","claim":"for every real x, a for which both sides have a value: ln(-a*a)*x = 0"}""")]
    // The words for a power are others here, as a and b can be letters of the claim.
    [InlineData("""{"antiderivative": "x^(n + 1)/(n + 1)", "of": "x^n", "for_all": ["x", "n"]}""",
        """{"status":"proved","claim":"for every real x, n for which F = exp((n + 1)*ln(x))/(n + 1), its derivative F' with respect to x by the rules and f = exp(n*ln(x)) have a value: F' = f. Here base^exponent is exp(exponent*ln(base)) where exponent is not a whole number that is written out, so base has to be above 0. For x = 2, n = -1, f has a value and F has none"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    [Theory]
    [InlineData("\"left\": \"sqrt(x^2)\", \"relation\": \"=\", \"right\": \"x\"")]
    [InlineData("\"left\": \"x^(1/3)\", \"relation\": \"=\", \"right\": \"x^(2/6)\"")]
    [InlineData("\"left\": \"sqrt(x^4)\", \"relation\": \"=\", \"right\": \"x^2\"")]
    [InlineData("\"left\": \"y\", \"relation\": \"=\", \"right\": \"x\"")]
    [InlineData("\"antiderivative\": \"x*ln(x)\", \"of\": \"ln(x)\"")]
    public void AListOfXAloneIsX(string claim) => Assert.Equal(Claims.Check($$"""{{{claim}}, "for_all": "x"}"""), Claims.Check($$"""{{{claim}}, "for_all": ["x"]}"""));

    [Theory]
    [InlineData("""["x", 1]""", "a letter has to be a text")]
    [InlineData("""["x", null]""", "a letter has to be a text")]
    [InlineData("""["x", "a", "b", "a"]""", "a letter is twice in \"for_all\"")]
    [InlineData("""["x", "x"]""", "a letter is twice in \"for_all\"")]
    [InlineData("\"x, a\"", "\"for_all\" has to be \"x\", or a list of letters as in [\"x\", \"a\"]")]
    [InlineData("""{"x": "a"}""", "for_all has to be a text")]
    public void NotRead(string names, string reason)
        => Assert.Equal(("declined", reason), (Status(JsonNode.Parse(Read(names))!), (string?)JsonNode.Parse(Read(names))!["reason"]));
    private static string Read(string names) => Claims.Check($$"""{"left": "x", "relation": "=", "right": "x", "for_all": {{names}}}""");

    [Theory]
    [InlineData("e")] [InlineData("i")] [InlineData("X")] [InlineData("E")] [InlineData("I")] [InlineData("")] [InlineData("ab")] [InlineData("pi")] [InlineData("a ")]
    [InlineData("1")] [InlineData("+")] [InlineData(" ")] [InlineData("\0")] [InlineData("{")] [InlineData("[")] [InlineData("\u007f")] [InlineData("\u0080")] [InlineData("\u00e9")] [InlineData("\u0430")] [InlineData("\u1000")] [InlineData("\uffff")]
    public void NoLetter(string name)
    {
        var answer = JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = "x", ["relation"] = "=", ["right"] = "x", ["for_all"] = new JsonArray("x", name) }.ToJsonString()))!;
        Assert.Equal(("declined", $"'{name}' cannot be a letter here: one is a letter from a to z or A to Z, but not e or i, which are numbers, nor X, E or I. x is the first"), (Status(answer), (string?)answer["reason"]));
    }

    [Theory]
    [InlineData("a", "a + b", "'b' is not known here: a number is written with fractions, x, a, pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")]
    [InlineData("ab", "ab", "'ab' is not known here: a number is written with fractions, x, a, b, pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")]
    [InlineData("a", "a(x + 1)", "a multiplication sign is missing after a")]
    [InlineData("a", "x(a + 1)", "a multiplication sign is missing after x")]
    [InlineData("a", "A", "'A' is not known here: a number is written with fractions, x, a, pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")]
    public void ASideThatIsNotRead(string letters, string side, string reason) => Assert.Equal(("declined", reason), (Status(Equal(letters, side, "x")), (string?)Equal(letters, side, "x")["reason"]));

    // Without the list nothing changes, and an integral from a to b has no other letters yet.
    [Theory]
    [InlineData("""{"left": "a", "relation": "=", "right": "a", "for_all": "x"}""", "'a' is not known here: a number is written with fractions, x, pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")]
    [InlineData("""{"left": "a", "relation": "=", "right": "a"}""", "'a' is not known here: a number is written with fractions, pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")]
    [InlineData("""{"integral_of": "a*x", "from": "0", "to": "1", "is": "a/2", "antiderivative": "a*x^2/2"}""", "'a' is not known here: a number is written with fractions, x, pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "a", "is": "a^2/2", "antiderivative": "x^2/2"}""", "'a' is not known here: a number is written with fractions, pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "for_all": ["x", "a"]}""", "'for_all' is not known: an integral has \"integral_of\", \"from\", \"to\", \"is\", \"antiderivative\" and \"pole\"")]
    public void WhereThereAreNone(string request, string reason) => Assert.Equal(("declined", reason), (Status(JsonNode.Parse(Claims.Check(request))!), (string?)JsonNode.Parse(Claims.Check(request))!["reason"]));

    // ---- true wherever both sides have a value

    [Theory]
    [InlineData("ab", "(a + b)^2", "a^2 + 2a*b + b^2")]
    [InlineData("a", "(x^2 - a^2)/(x - a)", "x + a")]
    [InlineData("ab", "a/b + b/a", "(a^2 + b^2)/(a*b)")]
    [InlineData("abc", "1/((x - a)*(x - b)) + c - c", "(1/(x - a) - 1/(x - b))/(a - b)")]
    [InlineData("ab", "sin(a + b)", "sin(a)*cos(b) + cos(a)*sin(b)")]
    [InlineData("ab", "e^(a + b)", "e^a*e^b")]
    [InlineData("ab", "ln(a*b)", "ln(a) + ln(b)")]
    [InlineData("ab", "ln(a*b)", "ln(-a) + ln(-b)")]
    [InlineData("ab", "sqrt(a)*sqrt(b)", "sqrt(a*b)")]
    [InlineData("ab", "a*sqrt(b)*sqrt(b)", "a*b")]
    [InlineData("mn", "x^m*x^n", "x^(m + n)")]
    [InlineData("n", "x^n/x^(n - 1)", "x")]
    [InlineData("a", "sin(arctan(x/a))^2", "x^2/(a^2 + x^2)")]
    [InlineData("ab", "e^(ln(a) - ln(b))", "a/b")]
    [InlineData("a", "sqrt(a^2*x)", "abs(a)*sqrt(x)")]
    [InlineData("aA", "(a - A)*(a + A)", "a^2 - A^2")]
    public void Proved(string letters, string left, string right)
    {
        Assert.Equal("proved", Status(Equal(letters, left, right)));
        Assert.Equal("refuted", Status(Equal(letters, left, $"({right}) + 10^(-60)")));
        Assert.Equal("refuted", Status(Equal(letters, $"({left}) + 10^(-99)*10^(-99)*(x - {letters[0]})", right)));
    }

    [Theory]
    [InlineData("a", "a", "0")]
    [InlineData("a", "a*x", "a")]
    [InlineData("n", "x^(n + 1)/(n + 1)", "x^n")]
    [InlineData("abn", "(a + b*x)^(n + 1)/(b*(n + 1))", "(a + b*x)^n")]
    [InlineData("a", "a^x/ln(a)", "a^x")]
    [InlineData("a", "arctan(x/a)/a", "1/(a^2 + x^2)")]
    [InlineData("ab", "arctan(sqrt(b)*x/sqrt(a))/(sqrt(a)*sqrt(b))", "1/(a + b*x^2)")]
    [InlineData("ab", "ln(abs(a + b*x))/b", "1/(a + b*x)")]
    [InlineData("a", "ln(abs((x - a)/(x + a)))/(2a)", "1/(x^2 - a^2)")]
    [InlineData("a", "ln(x + sqrt(x^2 + a))", "1/sqrt(x^2 + a)")]
    [InlineData("a", "x*sqrt(x^2 + a)/2 + a*ln(x + sqrt(x^2 + a))/2", "sqrt(x^2 + a)")]
    [InlineData("ab", "e^(a*x)*(a*sin(b*x) - b*cos(b*x))/(a^2 + b^2)", "e^(a*x)*sin(b*x)")]
    [InlineData("ab", "sin((a - b)*x)/(2(a - b)) - sin((a + b)*x)/(2(a + b))", "sin(a*x)*sin(b*x)")]
    [InlineData("n", "x^(n + 1)*(ln(x)/(n + 1) - 1/(n + 1)^2)", "x^n*ln(x)")]
    [InlineData("ab", "x*arctan(a*x + b) + b*arctan(a*x + b)/a - ln(1 + (a*x + b)^2)/(2a)", "arctan(a*x + b)")]
    public void Integrals(string letters, string F, string f)
    {
        Assert.Equal("proved", Status(Antiderivative(letters, F, f)));
        // Another letter is a constant.
        Assert.Equal("proved", Status(Antiderivative(letters + "k", $"{F} + sin(k)*{letters[0]}", f)));
        Assert.Equal("refuted", Status(Antiderivative(letters, $"{F} + 10^(-60)*{letters[0]}*x", f)));
        Assert.Equal("refuted", Status(Antiderivative(letters, F, $"{f} - 10^(-60)*{letters[0]}")));
    }

    // ---- false, and true for some numbers, such as all above 0

    [Theory]
    [InlineData("ab", "a", "b", "for x = 2, a = 2, b = 3 the right side is larger")]
    [InlineData("a", "a", "x", "for x = 2, a = 5 the left side is larger")]
    [InlineData("ab", "sin(a)", "sin(b)", "for x = 2, a = 2, b = 3 the left side is larger")]
    [InlineData("aA", "a*x", "A*x", "for x = 2, a = 2, A = 3 the right side is larger")]
    [InlineData("a", "sqrt((x - a)^2)", "x - a", "for x = 2, a = 5 the left side is larger")]
    [InlineData("a", "sqrt((x - a)^2)", "a - x", "for x = 2, a = 1 the left side is larger")]
    [InlineData("ab", "sqrt(a^2*b^2)", "a*b", "for x = 2, a = -1, b = 2 the left side is larger")]
    [InlineData("a", "arctan(x/a) + arctan(a/x)", "pi/2", "for x = 2, a = -1 the right side is larger")]
    [InlineData("a", "ln((x - a)^2)", "2ln(x - a) + (x - 2)*(a - 1)", "for x = 1/2, a = -1 the right side is larger")]
    [InlineData("ab", "arctan(a) + arctan(b)", "arctan((a + b)/(1 - a*b))", "for x = 2, a = 2, b = 3 the left side is larger")]
    // One of the letters is far away: only the last row has a number above 11.
    [InlineData("ab", "sqrt((b - 50)^2)", "50 - b", "for x = 2, a = 1/100, b = 100 the left side is larger")]
    // Equal letters, or letters with the sum 0.
    [InlineData("a", "abs(x - a)*abs(x + a) + 1", "0", "for x = 2, a = 2 the left side is larger")]
    public void Refuted(string letters, string left, string right, string reason) => Assert.Equal(("refuted", reason), (Status(Equal(letters, left, right)), (string?)Equal(letters, left, right)["reason"]));

    [Theory]
    [InlineData("a", "a", "1")]
    [InlineData("a", "a*x", "x")]
    [InlineData("a", "x^a/a", "x^a")]
    [InlineData("a", "a^x", "a^x")]
    [InlineData("a", "a^x", "x*a^(x - 1)")]
    [InlineData("a", "arctan(x/a)", "1/(a^2 + x^2)")]
    [InlineData("ab", "a*b", "a + b")]
    [InlineData("a", "ln(a*x)", "a/x")]
    [InlineData("a", "arcsin(x/a)", "1/sqrt(a^2 - x^2)")]    // for a below 0 it is the opposite
    [InlineData("a", "ln(abs(x + sqrt(x^2 - a^2)))", "1/sqrt(x^2 - a^2) + 10^(-60)*(abs(a) - a)")]
    public void WrongIntegrals(string letters, string F, string f) => Assert.Equal("refuted", Status(Antiderivative(letters, F, f)));

    // ---- false, but too close for the enclosures, or right for all that is tried. So only the algebra could show something

    [Theory]
    [InlineData("ab", "a", "b")]
    [InlineData("a", "a", "x")]
    [InlineData("aA", "a", "A")]
    [InlineData("a", "a", "pi")]
    [InlineData("ab", "sin(a)", "sin(b)")]
    [InlineData("ab", "sqrt(a)", "sqrt(b)")]
    [InlineData("ab", "ln(a)", "ln(b)")]
    [InlineData("ab", "e^a", "e^b")]
    [InlineData("ab", "arctan(a)", "arctan(b)")]
    [InlineData("ab", "arctan(a/b) + arctan(b/a)", "pi/2")]
    [InlineData("ab", "sqrt(a^2*b)", "a*sqrt(b)")]
    [InlineData("ab", "ln(a + b)", "ln(a) + ln(b)")]
    [InlineData("ab", "x^(a*b)", "x^a*x^b")]
    [InlineData("ab", "a^2 - b^2", "(a - b)^2")]
    [InlineData("ab", "sqrt((a - b)^2)", "a - b")]
    [InlineData("ab", "sin(a - b)", "sin(b - a)")]
    public void FalseByVeryLittle(string letters, string left, string right)
    {
        const string Tiny = "10^(-99)*10^(-99)*10^(-99)*10^(-99)";
        Assert.Equal("refuted", Status(Equal(letters, left, right)));
        Assert.Equal("unknown", Status(Equal(letters, $"1 + {Tiny}*({left})", $"1 + {Tiny}*({right})")));
    }

    private const string Far = "(a + 10^7)";

    [Theory]
    [InlineData("a", $"sqrt({Far}^2)", Far)]
    [InlineData("a", $"sqrt({Far}^2*x)", $"{Far}*sqrt(x)")]
    [InlineData("a", $"arctan({Far}/(x^2 + 1)) + arctan((x^2 + 1)/{Far})", "pi/2")]
    [InlineData("ab", $"sqrt({Far}^2)*b", $"{Far}*b")]
    // One letter tells no sign of another.
    [InlineData("ab", $"sqrt({Far}^2) + 0*ln(b) + 0*sqrt(x)", Far)]
    [InlineData("ab", $"sqrt({Far}^2) + 0*ln(b*{Far}) + 0*sqrt(b^2)", Far)]
    [InlineData("a", "(a - 2)*(a - 5)*(a - 1)*(a + 1)*(a + 2)*(a - 1/100)", "0")]
    public void FalseBeyondWhatIsTried(string letters, string left, string right) => Assert.Equal("unknown", Status(Equal(letters, left, right)));

    // The derivative by a, in place of the one by x, would be right here.
    [Theory]
    [InlineData("a", "a", "1")]
    [InlineData("a", "a^2", "2a")]
    [InlineData("a", "a*x", "x")]
    [InlineData("a", "x^a", "x^a*ln(x)")]
    [InlineData("a", "sin(a)", "cos(a)")]
    public void TheDerivativeByX(string letters, string F, string f)
        => Assert.Equal("unknown", Status(Antiderivative(letters, $"10^(-99)*10^(-99)*10^(-99)*10^(-99)*({F}) + x", $"10^(-99)*10^(-99)*10^(-99)*10^(-99)*({f}) + 1")));

    // ---- no numbers for which all of it has a value

    [Theory]
    [InlineData("a", "0/(a - a)", "0")]
    [InlineData("a", "1/((x - a)*(x + a) - x^2 + a^2)", "1/((x - a)*(x + a) - x^2 + a^2)")]
    [InlineData("ab", "ln(a) + ln(b)", "ln(-a) + ln(b) + 0*ln(a)")]
    [InlineData("ab", "sqrt(-1 - a^2 - b^2)", "sqrt(-1 - a^2 - b^2)")]
    public void NoNumbers(string letters, string left, string right) => Assert.Equal(("unknown", "no numbers for the letters were found for which all of it has a value"), (Status(Equal(letters, left, right)), (string?)Equal(letters, left, right)["reason"]));

    // F' and f have values here, and F has none.
    [Fact] public void NoNumbersForF() => Assert.Equal("no numbers for the letters were found for which all of it has a value", (string?)Antiderivative("a", "ln(-1 - x^2 - a^2)", "2x/(1 + x^2 + a^2)")["reason"]);

    // ---- as many letters as there are

    [Fact] public void AllLetters()
    {
        Assert.Equal(46, All.Length);
        var sum = string.Join(" + ", All.AsEnumerable());
        Assert.Equal("proved", Status(Equal(All, sum, string.Join(" + ", All.Reverse()))));
        Assert.Equal("proved", Status(Antiderivative(All, $"({sum})*x", sum)));
        foreach (var letter in All) Assert.Equal("unknown", Status(Equal(All, $"1 + 10^(-99)*10^(-99)*10^(-99)*10^(-99)*({sum})", $"1 + 10^(-99)*10^(-99)*10^(-99)*10^(-99)*({sum.Replace(letter, 'x')})")));
    }
    // They do not count as functions.
    [Fact] public void FiftyFunctionsAndAllLetters()
    {
        var fifty = string.Join(" + ", Enumerable.Range(1, 50).Select(k => $"sin({k}{All[k % 46]})"));
        Assert.Equal("proved", Status(Equal(All, fifty, fifty)));
        Assert.Equal("declined", Status(Equal(All, fifty + " + cos(a)", fifty + " + cos(a)")));
    }

    // ---- the kernel without the texts

    private static readonly Term a = Letter('a'), b = Letter('b');

    [Fact] public void LettersAreTheSameByName()
    {
        Assert.Same(X, Letter('x'));
        Assert.Same(a, Letter('a'));
        Assert.NotEqual(a, b);
        Assert.Equal("(a + b)*x", ((a + b) * X).ToString());
    }
    [Fact] public void ALetterHasNoValueByItself()
    {
        Assert.Null(Enclosure.Of(a, 64));
        Assert.Null(Enclosure.Of(a, 64, 3));
        Assert.Null(Enclosure.Of(X + 0 * a, 64, 3));
        Assert.Equal(Sign.Unknown, Decide.SignOf(a - a));
        Assert.Equal(new Finding.Unknown("no x was found for which all of it has a value"), ForEveryX.AreEqual(a, a));
        Assert.Equal(new Finding.Unknown("no numbers for the letters were found for which all of it has a value"), ForEveryX.AreEqual(a * b, a * b, "a"));
        Assert.IsType<Finding.Proved>(ForEveryX.AreEqual(a * b, b * a, "ab"));
        Assert.IsType<Finding.Proved>(ForEveryX.AreEqual(a * b, b * a, "xabxa"));
    }
    // A copy is another object with the same name. It is never taken for another number.
    [Fact] public void ACopy()
    {
        var copy = (Variable)a with { };
        Assert.IsType<Finding.Unknown>(ForEveryX.AreEqual(a, copy, "a"));
        Assert.IsType<Finding.Unknown>(ForEveryX.AreEqual(a, copy + 1, "a"));
        Assert.True(Algebra.ShowsZero(X + a - copy - X));
        Assert.False(Algebra.ShowsZero(X + a - b - X));
    }
    [Fact] public void TheDerivativeIsByX()
    {
        Assert.Equal((Term)0, Derivative.Of(a));
        Assert.Equal((Term)1, Derivative.Of(X));
        Assert.IsType<Finding.Proved>(ForEveryX.IsAntiderivative(Arctan(X / a) / a, 1 / (a * a + X * X), letters: "a"));
        Assert.IsType<Finding.Refuted>(ForEveryX.IsAntiderivative(a * X, X, letters: "a"));
    }
    [Fact] public void ProductsOfLetters()
    {
        Assert.IsType<Finding.Proved>(ForEveryX.AreEqual((X - a) * (X + a), X * X - a * a, "a"));
        Assert.IsType<Finding.Proved>(ForEveryX.AreEqual(Sin(a + b), Sin(a) * Cos(b) + Cos(a) * Sin(b), "ab"));
        Assert.Equal(new Finding.Refuted("for x = 2, a = -1 the left side is larger"), ForEveryX.AreEqual(Sqrt(a * a * X), a * Sqrt(X), "a"));
    }
    [Fact] public void ANumberForXOnly() => Assert.Equal("a*2 + b", (a * X + b).At(2).ToString());
    [Fact] public void ADefiniteIntegralWithALetterIsUnknown()
    {
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(a * X, 0, 1, a / 2, a * X * X / 2));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, 0, a, a * a / 2, X * X / 2));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, 0, 1, a, X * X / 2));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, 0, 1, new Rational(1, 2), X * X / 2 + a));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, 0, 1, a));
    }
    // The numbers for the letters begin again after some of them. But no two have the same ones each time.
    [Fact] public void NoTwoLettersAreEqual()
    {
        foreach (var one in All)
            foreach (var other in All.Append('x'))
                if (one != other) Assert.IsType<Finding.Refuted>(ForEveryX.AreEqual(Letter(one), Letter(other), All));
    }

    [Fact] public void OnASmallStack()
    {
        var left = a;
        for (var k = 0; k < 20_000; k++) left += b;
        Finding? finding = null;
        var thread = new Thread(() => finding = ForEveryX.AreEqual(left, left, "ab"), 1 << 18);
        thread.Start();
        thread.Join();
        Assert.IsType<Finding.Unknown>(finding);
    }
}
