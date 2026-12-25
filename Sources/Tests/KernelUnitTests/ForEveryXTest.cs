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

public class ForEveryXTest
{
    private static JsonNode Answer(string left, string right, string relation = "=", string name = "x")
        => JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = relation, ["right"] = right, ["for all"] = name }.ToJsonString()))!;
    private static string? Check(string left, string right) => (string?)Answer(left, right)["status"];

    // ---- whole requests

    [Fact] public void SinSquared() => Assert.Equal(
        """{"status":"proved","claim":"for every real x for which both sides have a value: sin(x)*sin(x) = 1 - cos(x)*cos(x)"}""",
        Claims.Check("""{"left": "sin(x)^2", "relation": "=", "right": "1 - cos(x)^2", "for all": "x"}"""));
    [Fact] public void TheRootOfASquare() => Assert.Equal(
        """{"status":"refuted","reason":"for x = -2 the left side is larger","claim":"for every real x for which both sides have a value: sqrt(x*x) = x"}""",
        Claims.Check("""{"left": "sqrt(x^2)", "relation": "=", "right": "x", "for all": "x"}"""));
    [Fact] public void NoValueAnywhere() => Assert.Equal(
        """{"status":"unknown","reason":"no x was found for which all of it has a value","claim":"for every real x for which both sides have a value: ln(-1 - x*x) = ln(-1 - x*x)"}""",
        Claims.Check("""{"left": "ln(-1 - x^2)", "relation": "=", "right": "ln(-1 - x^2)", "for all": "x"}"""));

    // ---- powers

    // x^3 has a value for x below 0, and e^(3 ln x) has none. With the second in place of the first, x^(6/2) = abs(x)^(6/2) would be proved.
    [Theory]
    [InlineData("3")] [InlineData("(3)")] [InlineData("((3))")] [InlineData("3.0")] [InlineData("(6/2)")] [InlineData("(1+2)")] [InlineData("(-(-3))")] [InlineData("(-3)")] [InlineData("(-(3))")] [InlineData("(-6/2)")]
    public void AWholePowerHasAValueBelow0(string power)
    {
        Assert.Equal("refuted", Check($"x^{power}", $"abs(x)^{power}"));
        Assert.Equal("proved", Check($"x^{power}*x^2", $"x*x*x^{power}"));
    }

    [Fact] public void APowerForAbove0OnlySaysSo() => Assert.Equal(
        """{"status":"proved","claim":"for every real x for which both sides have a value: exp(1/3*ln(x)) = exp(1/3*ln(x)). Here a^b is exp(b*ln(a)) where b is not a whole number that is written out, so a has to be above 0"}""",
        Claims.Check("""{"left": "x^(1/3)", "relation": "=", "right": "x^(2/6)", "for all": "x"}"""));

    [Theory]
    [InlineData("2^x", false)] [InlineData("(1 + pi)^(1/3)*x", false)] [InlineData("e^x", false)] [InlineData("x^(3/2)", false)] [InlineData("sqrt(x)^3", false)]
    [InlineData("x^x", true)] [InlineData("x^sqrt(9)", true)] [InlineData("(x^2 + 1)^(1/3)", true)] [InlineData("(-2)^x + 0*x", true)]
    public void OnlySuchPowersSaySo(string side, bool says) => Assert.Equal(says, ((string)Answer(side, side)["claim"]!).Contains("has to be above 0"));

    // ---- without "for all" there is no x

    [Theory]
    [InlineData("""{"left": "x", "relation": "=", "right": "x"}""", "'x' is not known here: a number is written with fractions, pi, e, sqrt, exp, ln, sin, cos, tan, arctan, arcsin and arccos")]
    [InlineData("""{"left": "abs(2)", "relation": "=", "right": "2"}""", "'abs' is not known here: a number is written with fractions, pi, e, sqrt, exp, ln, sin, cos, tan, arctan, arcsin and arccos")]
    [InlineData("""{"left": "x(x + 1)", "relation": "=", "right": "x", "for all": "x"}""", "a multiplication sign is missing after x")]
    [InlineData("""{"left": "x^(202/2)", "relation": "=", "right": "x", "for all": "x"}""", "a power is above 100")]
    [InlineData("""{"left": "x", "relation": "=", "right": "x", "for all": "y"}""", "\"for all\" has to be \"x\"")]
    [InlineData("""{"left": "x", "relation": "=", "right": "x", "for all": 1}""", "for all has to be a text")]
    [InlineData("""{"left": "x^2", "relation": ">=", "right": "0", "for all": "x"}""", "for all x, \"relation\" has to be =")]
    [InlineData("""{"left": "x", "right": "x", "for all": "x"}""", "relation has to be a text")]
    [InlineData("""{"left": "x", "relation": "=", "right": "x", "for all": "x", "where": "x > 0"}""", "'where' is not known: a claim for all x has \"left\", \"relation\" and \"right\", or \"antiderivative\" and \"of\"")]
    [InlineData("""{"left": "x + y", "relation": "=", "right": "y + x", "for all": "x"}""", "'y' is not known here: a number is written with fractions, x, abs, pi, e, sqrt, exp, ln, sin, cos, tan, arctan, arcsin and arccos")]
    [InlineData("""{"left": "x/0", "relation": "=", "right": "1", "for all": "x"}""", "a division by 0")]
    [InlineData("""{"polynomial": "x", "over": "real", "roots": ["0"], "for all": "x"}""", "'polynomial' is not known: a claim for all x has \"left\", \"relation\" and \"right\", or \"antiderivative\" and \"of\"")]
    public void NotRead(string request, string reason) => Assert.Equal(("declined", reason), ((string?)JsonNode.Parse(Claims.Check(request))!["status"], (string?)JsonNode.Parse(Claims.Check(request))!["reason"]));

    // This number is above 0 and below 2^(-64), so the first enclosure does not show its sign. The answer without x stays what it was.
    [Fact] public void ARootWithoutX()
    {
        const string Tiny = "(pi - 3.14159265358979323846264338327950288419716939937510)";
        Assert.Equal("unknown", (string?)JsonNode.Parse(Claims.Check($$"""{"left": "sqrt({{Tiny}})^2", "relation": "=", "right": "{{Tiny}}"}"""))!["status"]);
    }

    [Fact] public void MoreThanFiftyFunctions()
    {
        var many = string.Join(" + ", Enumerable.Range(1, 51).Select(k => $"sin({k}x)"));
        Assert.Equal("declined", Check(many, many));
    }

    // ---- true for every x for which both sides have a value

    [Theory]
    [InlineData("(x + 1)^2", "x^2 + 2x + 1")]
    [InlineData("x/x", "1")]
    [InlineData("sqrt(2)*sqrt(3)", "sqrt(6)")]
    [InlineData("sin(1)^2 + cos(1)^2", "1")]
    [InlineData("0", "0")]
    [InlineData("x^0", "1")]
    [InlineData("(x^2 - 1)/(x - 1)", "x + 1")]
    [InlineData("1/(x - 1) - 1/(x + 1)", "2/(x^2 - 1)")]
    [InlineData("sqrt(2)*x*sqrt(3)", "sqrt(6)*x")]
    [InlineData("x*(arctan(1) - pi/4)", "0")]
    // Powers and logarithms.
    [InlineData("e^(x + 1)", "e*e^x")]
    [InlineData("(e^x + e^(-x))^2/4 - (e^x - e^(-x))^2/4", "1")]
    [InlineData("ln(e^x)", "x")]
    [InlineData("ln(x^2)", "2ln(x)")]
    [InlineData("ln(x^2)", "2ln(-x)")]
    [InlineData("ln((x + 1)/(x - 1))", "ln(x + 1) - ln(x - 1)")]
    [InlineData("2^x*2^x", "4^x")]
    // Roots.
    [InlineData("sqrt(x)^2", "x")]
    [InlineData("sqrt(x)^3", "x*sqrt(x)")]
    [InlineData("1/sqrt(x)", "sqrt(x)/x")]
    [InlineData("sqrt(x + 1/x)^4", "x^2 + 2 + 1/x^2")]
    [InlineData("1/(sqrt(x + 1) - sqrt(x))", "sqrt(x + 1) + sqrt(x)")]
    [InlineData("(sqrt(1 + sqrt(x))*sqrt(x))^2", "x + x*sqrt(x)")]
    [InlineData("sin(sqrt(x)^2)", "sin(x)")]
    [InlineData("abs(x)^2", "x^2")]
    [InlineData("ln(abs(x))", "ln(x^2)/2")]
    // Sines.
    [InlineData("sin(2x)", "2sin(x)*cos(x)")]
    [InlineData("cos(3x)", "4cos(x)^3 - 3cos(x)")]
    [InlineData("tan(x)^2 + 1", "1/cos(x)^2")]
    [InlineData("sin(x + pi/4)*sqrt(2)", "sin(x) + cos(x)")]
    [InlineData("sin(x + 1)*sin(x - 1)", "sin(x)^2 - sin(1)^2")]
    [InlineData("tan(x/2)", "sin(x)/(1 + cos(x))")]
    [InlineData("tan(x/2)", "(1 - cos(x))/sin(x)")]
    // The cosine of an arctangent is above 0 for every x.
    [InlineData("sin(arctan(x))", "x/sqrt(1 + x^2)")]
    [InlineData("cos(2arctan(x))", "(1 - x^2)/(1 + x^2)")]
    [InlineData("tan(2arctan(x))", "2x/(1 - x^2)")]
    [InlineData("sin(arcsin(x))", "x")]
    [InlineData("cos(arcsin(x))", "sqrt(1 - x^2)")]
    [InlineData("arcsin(x) + arccos(x)", "pi/2")]
    public void Proved(string left, string right)
    {
        Assert.Equal("proved", Check(left, right));
        Assert.Equal("refuted", Check(left, $"({right}) + 10^(-60)"));
        Assert.Equal("refuted", Check($"({left}) + 10^(-99)*10^(-99)*(x - 5)", right));
    }

    // ---- false, and true for some x

    [Theory]
    [InlineData("sqrt(x^2)", "x", "for x = -2 the left side is larger")]
    [InlineData("x", "abs(x)", "for x = -2 the right side is larger")]
    [InlineData("sqrt((x - 1)^2)", "x - 1", "for x = 1/2 the left side is larger")]
    [InlineData("e^(ln(x^2)/2)", "x", "for x = -2 the left side is larger")]
    [InlineData("(x^2)^(1/4)*(x^2)^(1/4)", "x", "for x = -2 the left side is larger")]
    [InlineData("arctan(tan(x))", "x", "for x = 2 the right side is larger")]
    [InlineData("arcsin(sin(x))", "x", "for x = 2 the right side is larger")]
    [InlineData("arctan(x) + arctan(1/x)", "pi/2", "for x = -2 the right side is larger")]
    [InlineData("arctan(x) + arctan(2)", "arctan((x + 2)/(1 - 2x))", "for x = 2 the left side is larger")]
    [InlineData("ln(x^2)", "2ln(x) + 0*abs(x) + (x - 2)*(x - 1/2)", "for x = 3 the right side is larger")]
    [InlineData("sin(x)", "sqrt(1 - cos(x)^2)", "for x = -2 the right side is larger")]
    [InlineData("sqrt(x - 5)*(x - 7)", "0", "for x = 10 the left side is larger")]
    [InlineData("sqrt((x - 4)*(5 - x))", "0", "for x = 9/2 the left side is larger")]
    // True for every whole number, or nearly true.
    [InlineData("sin(pi*x)", "0", "for x = 1/2 the left side is larger")]
    [InlineData("cos(2pi*x)", "1", "for x = 1/2 the right side is larger")]
    [InlineData("x*(x - 1)*(x + 1)*(x - 2)*(x + 2)", "0", "for x = 1/2 the left side is larger")]
    [InlineData("x", "x + 10^(-60)", "for x = 0 the right side is larger")]
    [InlineData("x*sin(1)", "x*(sin(1) + 10^(-99)*10^(-99))", "for x = 2 the right side is larger")]
    [InlineData("sqrt((x - 50)^2)", "50 - x", "for x = 101/2 the left side is larger")]
    [InlineData("sqrt((x + 5000)^2)", "x + 5000", "for x = -1000000 the left side is larger")]
    [InlineData("e^x", "e^(x*(1 + 10^(-30)))", "for x = 2 the right side is larger")]
    public void Refuted(string left, string right, string reason) => Assert.Equal(("refuted", reason), ((string?)Answer(left, right)["status"], (string?)Answer(left, right)["reason"]));

    // ---- false, but true for each x that is tried. So only the proof can find out, and it must not succeed

    private const string Far = "(x + 10^7)";

    [Theory]
    [InlineData($"sqrt({Far}^2)", Far)]
    [InlineData($"sqrt({Far}*{Far})", Far)]
    [InlineData($"e^(ln({Far}^2)/2)", Far)]
    [InlineData($"({Far}^2)^(1/4)*({Far}^2)^(1/4)", Far)]
    [InlineData($"sqrt({Far}^2*(x^2 + 1))", $"{Far}*sqrt(x^2 + 1)")]
    [InlineData($"sqrt({Far}^2)*sqrt({Far}^2)*sqrt({Far}^2)", $"{Far}^3")]
    [InlineData($"arctan({Far}) + arctan(1/{Far})", "pi/2")]
    [InlineData($"2arctan({Far}) - arctan(2{Far}/(1 - {Far}^2))", "pi")]
    [InlineData($"arctan({Far}) + arctan(2)", $"arctan(({Far} + 2)/(1 - 2{Far})) + pi")]
    [InlineData($"x*arctan({Far}) + x*arctan(1/{Far})", "x*pi/2")]
    [InlineData($"arcsin({Far}/sqrt(1 + {Far}^2))", $"pi/2 - arctan(1/{Far})")]
    [InlineData("arctan(tan(x/10^7))", "x/10^7")]
    [InlineData("arcsin(sin(x/10^7))", "x/10^7")]
    [InlineData("cos(x/10^7)", "sqrt(1 - sin(x/10^7)^2)")]
    [InlineData($"cos(arctan({Far}/sqrt(3)))*{Far}", $"abs({Far}*cos(arctan({Far}/sqrt(3))))")]
    [InlineData("sin(3000pi*x)", "0")]
    [InlineData("cos(6000pi*x) + x", "x + 1")]
    public void FalseBeyondWhatIsTried(string left, string right) => Assert.Equal("unknown", Check(left, right));

    // The difference is too small for the enclosures, so only the algebra could show something.
    [Theory]
    [InlineData("ln(x)*ln(x)", "x")]
    [InlineData("sin(x)*sin(x)", "x")]
    [InlineData("arctan(x)^2", "x")]
    [InlineData("sqrt(x)^2", "x + 1")]
    [InlineData("sqrt(x)^2", "-x")]
    [InlineData("sqrt(x)^3", "x")]
    [InlineData("sqrt(x)", "x")]
    [InlineData("sqrt(1/x)^2", "x")]
    [InlineData("sqrt(x)*sqrt(x + 1)", "x")]
    [InlineData("sqrt(x + 1)", "sqrt(x) + 1")]
    [InlineData("sin(x)", "x")]
    [InlineData("sin(x)^2 - cos(x)^2", "1")]
    [InlineData("sin(arctan(x))", "1/sqrt(1 + x^2)")]
    [InlineData("cos(arcsin(x))", "-sqrt(1 - x^2)")]
    [InlineData("ln(x^2)", "ln(x)")]
    [InlineData("ln(x + 1)", "ln(x) + 1")]
    [InlineData("e^(1/(1 + x^2))", "e/e^(1 + x^2)")]
    [InlineData("1/x", "x")]
    public void FalseByVeryLittle(string left, string right)
    {
        const string Tiny = "10^(-99)*10^(-99)*10^(-99)*10^(-99)";
        Assert.Equal("refuted", Check(left, right));
        Assert.Equal("unknown", Check($"1 + {Tiny}*({left})", $"1 + {Tiny}*({right})"));
    }

    [Fact] public void ZeroForMoreAndMoreNumbers()
    {
        // The answers tell which numbers are tried. At the end the product is 0 for all of them, and still not for every x.
        var (product, found) = ("1", 0);
        while (Answer(product, "0") is var answer && (string?)answer["status"] == "refuted")
        {
            product += $"*(x - ({((string)answer["reason"]!).Split(' ')[3]}))";
            Assert.True(++found < 100);
        }
        Assert.Equal(("unknown", true), (Check(product, "0"), found > 20));
        Assert.Equal("unknown", Check($"sin(x)*({product})", "0"));
    }

    // ---- a claim about no x at all

    [Theory]
    [InlineData("ln(-1 - x^2)", "ln(-1 - x^2)")]
    [InlineData("sqrt(-1 - x^2)", "2")]
    [InlineData("0*ln(-x^2)", "0")]
    [InlineData("ln(x) + ln(-x)", "ln(-x) + ln(x)")]
    [InlineData("ln(x^2 - 1)", "ln(x + 1) + ln(1 - x)")]
    [InlineData("ln(x)", "ln(-x) + 1")]
    [InlineData("0/(x - x)", "0")]
    [InlineData("1/(x - x)", "2/(x - x)")]
    [InlineData("0*(1/((x + 1)^2 - x^2 - 2x - 1))", "0")]
    [InlineData("sin(pi/(x - x))", "0")]
    [InlineData("arcsin(2 + x^2)", "arcsin(2 + x^2)")]
    [InlineData("0*sqrt(-1)*x", "0")]
    [InlineData("ln(x - x)", "ln(x - x)")]
    public void NoX(string left, string right) => Assert.Equal(("unknown", "no x was found for which all of it has a value"), ((string?)Answer(left, right)["status"], (string?)Answer(left, right)["reason"]));

    // ---- true, but not shown

    [Theory]
    [InlineData("e^(ln(x))", "x")]
    [InlineData("x^(1/3)*x^(1/3)*x^(1/3)", "x")]
    [InlineData("ln(x^2 - 1)", "ln(x + 1) + ln(x - 1)")]
    [InlineData("sqrt(4x)", "2sqrt(x)")]
    [InlineData("sqrt(x)*sqrt(x + 1)", "sqrt(x*(x + 1))")]
    [InlineData("sqrt(x^4)", "x^2")]
    [InlineData("arctan(-x)", "-arctan(x)")]
    [InlineData("arctan(x) + arctan(1/x)", "pi/2*x/abs(x)")]
    // Both sides have a value for x = 1/7 only, and that is not tried.
    [InlineData("sqrt(-(7x - 1)^2)", "0")]
    public void WhereTheRulesEnd(string left, string right) => Assert.Equal("unknown", Check(left, right));

    // ---- the kernel without the texts

    [Fact] public void AnEnclosureNeedsAnX()
    {
        Assert.Null(Enclosure.Of(X, 64));
        Assert.Null(Enclosure.Of(0 * X, 64));
        Assert.Null(Enclosure.Of(1 / X, 64, 0));
        Assert.Null(Enclosure.Of(new Variable(), 64));
        Assert.Equal("[9, 9]", Enclosure.Of(X * X, 64, 3).ToString());
        Assert.Equal("[9, 9]", Enclosure.Of(X * X, 64, -3).ToString());
        Assert.Equal(Enclosure.Of(Sin(2), 64), Enclosure.Of(Sin(X), 64, 2));
    }
    [Fact] public void ATermWithXHasNoSign()
    {
        Assert.Equal(Sign.Unknown, Decide.SignOf(X - X));
        Assert.Equal(Sign.Unknown, Decide.SignOf(X * X + 1));
        Assert.Equal(Sign.Unknown, Decide.SignOf(0 * X));
    }

    [Fact] public void OnASmallStack()
    {
        var left = X;
        for (var k = 0; k < 20_000; k++) left += 1;
        Finding? finding = null;
        var thread = new Thread(() => finding = ForEveryX.AreEqual(left, left), 1 << 20);
        thread.Start();
        thread.Join();
        Assert.IsType<Finding.Unknown>(finding);
    }
}
