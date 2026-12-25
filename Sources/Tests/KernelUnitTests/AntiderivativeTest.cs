//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

public class AntiderivativeTest
{
    private static JsonNode Answer(string F, string f) => JsonNode.Parse(Claims.Check(new JsonObject { ["antiderivative"] = F, ["of"] = f, ["for_all"] = "x" }.ToJsonString()))!;
    private static string? Check(string F, string f) => (string?)Answer(F, f)["status"];

    // ---- whole requests

    [Fact] public void TheLogarithm() => Assert.Equal(
        """{"status":"proved","claim":"for every real x for which F = x*ln(x) - x, its derivative F' by the rules and f = ln(x) have a value: F' = f"}""",
        Claims.Check("""{"antiderivative": "x*ln(x) - x", "of": "ln(x)", "for_all": "x"}"""));
    [Fact] public void TheWrongSign() => Assert.Equal(
        """{"status":"refuted","reason":"for x = 2 F' is larger","claim":"for every real x for which F = x*ln(x) + x, its derivative F' by the rules and f = ln(x) have a value: F' = f"}""",
        Claims.Check("""{"antiderivative": "x*ln(x) + x", "of": "ln(x)", "for_all": "x"}"""));

    [Theory]
    [InlineData("""{"antiderivative": "x", "of": "1"}""")]
    [InlineData("""{"antiderivative": "x", "of": "1", "for_all": "t"}""")]
    [InlineData("""{"antiderivative": "x", "for_all": "x"}""")]
    [InlineData("""{"of": "x", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "x", "of": "1", "relation": "=", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "x", "of": "1", "left": "1", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "x", "of": "1", "from": "0", "to": "1", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "ln(y)", "of": "1/x", "for_all": "x"}""")]
    [InlineData("""{"antiderivative": "log(x)", "of": "1/x", "for_all": "x"}""")]
    public void NotRead(string request) => Assert.Equal("declined", (string?)JsonNode.Parse(Claims.Check(request))!["status"]);
    [Fact] public void SaysWhatIsMissing() => Assert.Contains("\\\"for_all\\\"", Claims.Check("""{"antiderivative": "x", "of": "1"}"""));

    // ---- known integrals, and the same with something small added, or with a wrong factor

    [Theory]
    [InlineData("7", "0")]
    [InlineData("x", "1")]
    [InlineData("x^100/100", "x^99")]
    [InlineData("-1/x", "1/x^2")]
    [InlineData("ln(x)", "1/x")]
    [InlineData("ln(-x)", "1/x")]
    [InlineData("ln(abs(x))", "1/x")]
    [InlineData("2x^(3/2)/3", "sqrt(x)")]
    [InlineData("2sqrt(x)", "1/sqrt(x)")]
    [InlineData("x*ln(x) - x", "ln(x)")]
    [InlineData("x^2*ln(x)/2 - x^2/4", "x*ln(x)")]
    [InlineData("ln(x)^2/2", "ln(x)/x")]
    [InlineData("ln(abs(ln(x)))", "1/(x*ln(x))")]
    [InlineData("e^x*(x - 1)", "x*e^x")]
    [InlineData("-e^(-x^2)/2", "x*e^(-x^2)")]
    [InlineData("2^x/ln(2)", "2^x")]
    [InlineData("x^x", "x^x*(ln(x) + 1)")]
    [InlineData("e^x*(sin(x) - cos(x))/2", "e^x*sin(x)")]
    [InlineData("x - ln(1 + e^x)", "1/(1 + e^x)")]
    [InlineData("-cos(x)", "sin(x)")]
    [InlineData("sin(3x + 1)/3", "cos(3x + 1)")]
    [InlineData("-ln(cos(x))", "tan(x)")]
    [InlineData("-ln(abs(cos(x)))", "tan(x)")]
    [InlineData("tan(x)", "1/cos(x)^2")]
    [InlineData("tan(x) - x", "tan(x)^2")]
    [InlineData("x/2 - sin(2x)/4", "sin(x)^2")]
    [InlineData("cos(x)^3/3 - cos(x)", "sin(x)^3")]
    [InlineData("sin(x) - x*cos(x)", "x*sin(x)")]
    [InlineData("ln(abs(tan(x/2)))", "1/sin(x)")]
    [InlineData("ln(abs(1/cos(x) + tan(x)))", "1/cos(x)")]
    [InlineData("2arctan(tan(x/2)/sqrt(3))/sqrt(3)", "1/(2 + cos(x))")]
    [InlineData("arctan(x)", "1/(1 + x^2)")]
    [InlineData("x*arctan(x) - ln(1 + x^2)/2", "arctan(x)")]
    [InlineData("ln(abs((x - 1)/(x + 1)))/2", "1/(x^2 - 1)")]
    [InlineData("ln(1 + x)/3 - ln(x^2 - x + 1)/6 + arctan((2x - 1)/sqrt(3))/sqrt(3)", "1/(1 + x^3)")]
    [InlineData("arctan(x/sqrt(2))/sqrt(2)", "1/(x^2 + 2)")]
    [InlineData("arcsin(x)", "1/sqrt(1 - x^2)")]
    [InlineData("-arccos(x)", "1/sqrt(1 - x^2)")]
    [InlineData("x*arcsin(x) + sqrt(1 - x^2)", "arcsin(x)")]
    [InlineData("(x*sqrt(1 - x^2) + arcsin(x))/2", "sqrt(1 - x^2)")]
    [InlineData("ln(x + sqrt(1 + x^2))", "1/sqrt(1 + x^2)")]
    [InlineData("x/sqrt(1 + x^2)", "1/((1 + x^2)*sqrt(1 + x^2))")]
    [InlineData("2arctan(sqrt(x))", "1/(sqrt(x)*(1 + x))")]
    [InlineData("2(sqrt(x) - 1)*e^sqrt(x)", "e^sqrt(x)")]
    [InlineData("arctan(sqrt(x^2 - 1))", "1/(x*sqrt(x^2 - 1))")]
    public void Proved(string F, string f)
    {
        Assert.Equal("proved", Check(F, f));
        Assert.Equal("proved", Check($"{F} - 10^(-60)*pi", f));
        Assert.Equal("refuted", Check($"{F} + 10^(-60)*x", f));
        Assert.Equal("refuted", Check($"101/100*({F}) + x/50", f));
        Assert.Equal("refuted", Check(F, $"{f} - 10^(-9)*x"));
    }

    // ---- nearly right

    [Theory]
    [InlineData("x^2", "x")]
    [InlineData("1/x", "1/x^2")]
    [InlineData("ln(x)", "1/abs(x) - 1/(x^2 + 1)")]
    [InlineData("ln(2x)/2", "1/x")]
    [InlineData("ln(x^2 + 1)", "1/(x^2 + 1)")]
    [InlineData("x*ln(x)", "ln(x)")]
    [InlineData("e^(2x)", "e^(2x)")]
    [InlineData("e^(x^2)", "e^(x^2)")]
    [InlineData("e^(x^2)/(2x)", "e^(x^2)")]
    [InlineData("e^x*(x + 1)", "x*e^x")]
    [InlineData("cos(x)", "sin(x)")]
    [InlineData("-cos(2x)", "sin(2x)")]
    [InlineData("sin(x)^3/3", "sin(x)^2")]
    [InlineData("x/2 + sin(2x)/4", "sin(x)^2")]
    [InlineData("ln(cos(x))", "tan(x)")]
    [InlineData("tan(x) + x", "tan(x)^2")]
    [InlineData("arctan(2x)", "1/(1 + 4x^2)")]
    [InlineData("arctan(x/2)", "1/(4 + x^2)")]
    [InlineData("arccos(x)", "1/sqrt(1 - x^2)")]
    [InlineData("arcsin(x/2)/2", "1/sqrt(4 - x^2)")]
    [InlineData("x*arcsin(x) - sqrt(1 - x^2)", "arcsin(x)")]
    [InlineData("ln(sqrt(1 + x^2) - x)", "1/sqrt(1 + x^2)")]
    [InlineData("sqrt(1 + x^2)", "x*sqrt(1 + x^2)")]
    [InlineData("sqrt(x^2)", "1")]
    [InlineData("sqrt(x)", "1/sqrt(x)")]
    [InlineData("x^x", "x^x*ln(x)")]
    [InlineData("x^x", "x*x^(x - 1)")]
    [InlineData("2^x", "2^x")]
    [InlineData("ln(abs(tan(x)))", "1/sin(x)")]
    [InlineData("2arctan(tan(x/2)*sqrt(3))/sqrt(3)", "1/(2 + cos(x))")]
    // For x above 0 it is right.
    [InlineData("sqrt(x^2 + x^3)*sqrt(x^2 + x^3)/sqrt(x^2)", "1 + 2x")]
    [InlineData("arctan(sqrt(x^2 - 1))", "1/(sqrt(x^2)*sqrt(x^2 - 1))")]
    [InlineData("-ln((1 + sqrt(1 + x^2))/x)", "1/(abs(x)*sqrt(1 + x^2)) + (x - 2)*(x - 1/2)")]
    [InlineData("x^((3))/3", "abs(x)^((3))/x")] [InlineData("x^(4/2)/2", "abs(x)")]
    public void Refuted(string F, string f) => Assert.Equal("refuted", Check(F, f));

    // ---- false, but right for each x that is tried

    [Theory]
    [InlineData("abs(x + 10^7)", "1")]
    [InlineData("ln((x + 10^7)^2)/2", "1/abs(x + 10^7)")]
    [InlineData("(x + 10^7)*sqrt((x + 10^7)^2)/2", "x + 10^7")]
    [InlineData("sin(6000pi*x)", "6000pi")]
    [InlineData("arcsin(sin(x/10^7))", "1/10^7")]
    [InlineData("-cos(3000pi*x)/(3000pi) + x", "1")]
    public void FalseBeyondWhatIsTried(string F, string f) => Assert.Equal("unknown", Check(F, f));

    // ---- F, F' and f have no value together

    [Theory]
    [InlineData("sqrt(x - x) + x", "1")]
    [InlineData("sqrt(-x^2)", "0")]
    [InlineData("ln(-1) + x", "1")]
    [InlineData("0*ln(-1 - x^2) + x", "1")]
    [InlineData("ln(x)", "1/x + 0*ln(-x)")]
    [InlineData("ln(-1 - x^2)", "2x/(1 + x^2)")]    // F' and f have values, and F has none
    [InlineData("ln(x - sqrt(1 + x^2))", "1/sqrt(1 + x^2)")]
    [InlineData("1/(x - x)", "0")]
    public void NoX(string F, string f) => Assert.Equal(("unknown", "no x was found for which all of it has a value"), ((string?)Answer(F, f)["status"], (string?)Answer(F, f)["reason"]));

    // ---- the rules, compared with the slope between two points next to each other

    public static TheoryData<Term> Terms() => new()
    {
        3, Pi, X, X + 2, X * Sin(X), Sin(X) / X, 1 / (X * X), Sqrt(X), Sqrt(X * X + 1), Exp(2 * X), Ln(X), Ln(3 * X + 1), Sin(X * X), Cos(3 * X), Arctan(X), Arctan(X * X),
        Exp(Sin(X)) / (1 + Cos(X) * Cos(X)), Ln(Sqrt(X) + Arctan(1 / X)), Sqrt(2) * X, Sqrt(Sqrt(X))
    };
    [Theory, MemberData(nameof(Terms))]
    public void Slope(Term F)
    {
        var step = new Rational(1, BigInteger.One << 60);
        foreach (var x in new Rational[] { new(1, 3), 1, new(5, 2), 7 })
        {
            var slope = (Enclosure.Of(F, 200, x + step)!.Value.Low - Enclosure.Of(F, 200, x - step)!.Value.Low) / (2 * step);
            var difference = slope - Enclosure.Of(Derivative.Of(F)!, 200, x)!.Value.Low;
            Assert.True((difference * difference * (BigInteger.One << 60) - 1).Sign < 0, $"{F} at {x}");
        }
    }

    // Where F has no derivative, the rules give no value.
    [Fact] public void NoDerivative()
    {
        Assert.Null(Enclosure.Of(Derivative.Of(Sqrt(X))!, 64, 0));
        Assert.Null(Enclosure.Of(Derivative.Of(Sqrt(X * X))!, 64, 0));
        Assert.Null(Enclosure.Of(Derivative.Of(0 * Sqrt(X))!, 64, 0));
        Assert.Null(Enclosure.Of(Derivative.Of(Ln(X))!, 64, 0));
        Assert.Null(Enclosure.Of(Derivative.Of(1 / X)!, 64, 0));
    }

    // tan(tan(...)) as text holds x 2^k times.
    [Fact] public void PartsThatOccurOftenAreWorkedOutOnce()
    {
        var F = X;
        for (var k = 0; k < 100; k++) F = Sin(F) + F * F;
        Assert.NotNull(Derivative.Of(F));
    }
    [Fact] public void OnASmallStack()
    {
        var F = X;
        for (var k = 0; k < 20_000; k++) F += 1;
        Finding? finding = null;
        var thread = new Thread(() => finding = ForEveryX.IsAntiderivative(F, 1), 1 << 20);
        thread.Start();
        thread.Join();
        Assert.Equal(new Finding.Unknown("it is nested too deeply"), finding);
    }
}
