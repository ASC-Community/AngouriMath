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

/// <summary>Integrals where the antiderivative F has no value at an end, only a limit.</summary>
public class IntegralWithLimitsTest
{
    private static JsonNode Answer(string f, string from, string to, string value, string F)
        => JsonNode.Parse(Claims.Check(new JsonObject { ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value, ["antiderivative"] = F }.ToJsonString()))!;
    private static string? Check(string f, string from, string to, string value, string F) => (string?)Answer(f, from, to, value, F)["status"];

    [Theory]
    [InlineData("""{"integral_of": "ln(x)", "from": "0", "to": "1", "is": "-1", "antiderivative": "x*ln(x) - x"}""",
        """{"status":"proved","claim":"the integral of ln(x) from 0 to 1 is -1. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    [InlineData("""{"integral_of": "sqrt(1 + cos(x))", "from": "0", "to": "pi", "is": "2sqrt(2)", "antiderivative": "2sin(x)/sqrt(1 + cos(x))"}""",
        """{"status":"proved","claim":"the integral of sqrt(1 + cos(x)) from 0 to pi is 2*sqrt(2)"}""")]
    [InlineData("""{"integral_of": "x^(-1/3)", "from": "0", "to": "1", "is": "1", "antiderivative": "3/2*x^(2/3)"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a), with a limit where F has no value, and that is larger","claim":"the integral of exp((-1/3)*ln(x)) from 0 to 1 is 1. Here a^b is exp(b*ln(a)) where b is not a whole number that is written out, so a has to be above 0. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    [InlineData("""{"integral_of": "ln(x)", "from": "1", "to": "0", "is": "2", "antiderivative": "x*ln(x) - x"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a), with a limit where F has no value, and that is smaller","claim":"the integral of ln(x) from 1 to 0 is 2. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "0", "to": "1", "is": "0", "antiderivative": "ln(x)"}""",
        """{"status":"refuted","reason":"f has no integral, also no improper one, as |f| is at least k/|x - 0| near x = 0 for some k > 0, wherever f has a value","claim":"the integral of 1/x from 0 to 1 is 0. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    // ---- true claims. Each also with the ends the other way around, with F + 1, and with something small added to V

    [Theory]
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x")]
    [InlineData("ln(x)^2", "0", "1", "2", "2x - 2x*ln(x) + x*ln(x)^2")]
    [InlineData("x^3*ln(x)", "0", "e", "3e^4/16", "x^4*ln(x)/4 - x^4/16")]
    [InlineData("ln(x)*sqrt(x)", "0", "1", "-4/9", "-4/9*x^(3/2) + 2/3*x^(3/2)*ln(x)")]
    [InlineData("ln(x)/sqrt(x)", "0", "1", "-4", "2sqrt(x)*ln(x) - 4sqrt(x)")]
    [InlineData("ln(2 - x)", "1", "2", "-1", "-(2 - x)*ln(2 - x) + (2 - x)")]    // on the other side
    [InlineData("ln(x - pi)", "pi", "pi + 1", "-1", "(x - pi)*ln(x - pi) - (x - pi)")]
    [InlineData("ln(abs(x))", "-1", "0", "-1", "x*ln(abs(x)) - x")]
    [InlineData("ln(ln(x))/x", "1", "e", "-1", "-ln(x) + ln(x)*ln(ln(x))")]
    [InlineData("-1/(x*ln(x)^2)", "0", "1/2", "-1/ln(2)", "1/ln(x)")]
    [InlineData("cos(x)*ln(sin(x))", "0", "pi/2", "-1", "sin(x)*ln(sin(x)) - sin(x)")]
    [InlineData("1/sqrt(1 - x^2)", "0", "1", "pi/2", "arctan(x/sqrt(1 - x^2))")]
    [InlineData("1/sqrt(1 - x^2)", "-1", "1", "pi", "arctan(x/sqrt(1 - x^2))")]    // both ends
    [InlineData("-1/(1 + x^2)", "0", "1", "-pi/4", "arctan(1/x)")]
    [InlineData("-1/(1 + x^2)", "-1", "0", "-pi/4", "arctan(1/x)")]
    [InlineData("1/(2 + cos(x))", "0", "pi", "pi/sqrt(3)", "2arctan(tan(x/2)/sqrt(3))/sqrt(3)")]
    [InlineData("1/(2 + cos(x))", "pi", "2pi", "pi/sqrt(3)", "2arctan(tan(x/2)/sqrt(3))/sqrt(3)")]
    [InlineData("x^(-1/3)", "0", "1", "3/2", "3/2*x^(2/3)")]
    [InlineData("1/(1 + x^(2/3))", "0", "1", "3 - 3pi/4", "3x^(1/3) - 3arctan(x^(1/3))")]
    [InlineData("(1 - x)^(1/3)/(1 - x)", "0", "1", "3", "-3(1 - x)^(1/3)")]
    [InlineData("x^e", "0", "1", "1/(1 + e)", "x^(1 + e)/(1 + e)")]
    [InlineData("2^ln(x)/x", "0", "1", "1/ln(2)", "2^ln(x)/ln(2)")]
    [InlineData("-e^(1/x)/x^2", "-1", "0", "-1/e", "e^(1/x)")]
    [InlineData("2e^(-1/x^2)/x^3", "0", "1", "1/e", "e^(-1/x^2)")]
    [InlineData("sqrt(1 + cos(x))", "0", "pi", "2sqrt(2)", "2sin(x)/sqrt(1 + cos(x))")]
    [InlineData("sqrt(1 - cos(x))", "0", "pi", "2sqrt(2)", "-2sin(x)/sqrt(1 - cos(x))")]
    [InlineData("(x*cos(x) - sin(x))/x^2", "0", "pi", "-1", "sin(x)/x")]    // 0/0 with the limit 1
    [InlineData("0", "0", "1", "0", "abs(x)/x")]
    [InlineData("ln(x)", "0", "10^(-30)", "10^(-30)*(ln(10^(-30)) - 1)", "x*ln(x) - x")]
    [InlineData("ln(x)", "0", "10^30", "10^30*(ln(10^30) - 1)", "x*ln(x) - x")]
    [InlineData("ln(x + 10^(-30))", "-10^(-30)", "0", "10^(-30)*(ln(10^(-30)) - 1)", "(x + 10^(-30))*ln(x + 10^(-30)) - (x + 10^(-30))")]
    [InlineData("ln(x)*x/sqrt(x^2)", "0", "1", "-1", "x*ln(x) - x")]
    public void Proved(string f, string from, string to, string value, string F)
    {
        Assert.Equal("proved", Check(f, from, to, value, F));
        Assert.Equal("proved", Check(f, to, from, $"-({value})", $"{F} + 1"));
        Assert.Equal("refuted", Check(f, from, to, $"{value} + 10^(-40)", F));
        Assert.Equal("refuted", Check(f, to, from, $"-({value}) - 10^(-40)", F));
    }

    // ---- what a careless proof would prove. Next to each is what the careless one takes for the limit

    [Theory]
    // F has no limit: it goes to infinity
    [InlineData("1/x", "0", "1", "0", "ln(x)")]    // 0
    [InlineData("1/x^2", "0", "1", "-1", "-1/x")]    // 0
    [InlineData("ln(x)/x", "0", "1", "0", "ln(x)^2/2")]    // 0
    [InlineData("1/(x*ln(x))", "0", "1/2", "ln(ln(2))", "ln(-ln(x))")]    // 0
    [InlineData("tan(x)", "0", "pi/2", "0", "-ln(cos(x))")]    // 0
    [InlineData("(ln(x) - 2)/(2x*sqrt(x))", "0", "1", "0", "-ln(x)/sqrt(x)")]    // 0, as for ln(x)*sqrt(x)
    [InlineData("1/(2sqrt(x)) + 1/x", "0", "1", "1", "sqrt(x) + ln(x)")]    // 0
    [InlineData("-1/(x*ln(x)^2)", "1", "2", "1/ln(2)", "1/ln(x)")]    // 0, as at 0
    [InlineData("10^(-40)/x", "0", "1", "0", "10^(-40)*ln(x)")]    // 0
    // e^(1/x) goes to 0 from one side only
    [InlineData("-e^(1/x)/x^2", "0", "1", "e", "e^(1/x)")]    // 0
    [InlineData("-e^(1/x)/x^2", "-1", "1", "e - 1/e", "e^(1/x)")]
    [InlineData("2x*e^(1/x) - e^(1/x)", "0", "1", "e", "x^2*e^(1/x)")]    // 0 infinity, and it is not 0
    // F goes up and down
    [InlineData("-cos(1/x)/x^2", "0", "1", "sin(1)", "sin(1/x)")]    // 0
    [InlineData("cos(ln(x))/x", "0", "1", "0", "sin(ln(x))")]    // 0
    [InlineData("-sin(ln(x))/x", "0", "1", "0", "cos(ln(x))")]    // 1
    [InlineData("sin(1/x)/x^2*e^cos(1/x)", "0", "1", "e^cos(1)", "e^cos(1/x)")]    // 0
    // F has no value on this side of the end
    [InlineData("ln(x)", "-1", "0", "1", "x*ln(x) - x")]    // 0
    [InlineData("ln(x)", "0", "-1", "-1", "x*ln(x) - x")]
    [InlineData("ln(x)", "-1", "1", "-1", "x*ln(x) - x")]
    [InlineData("x^(-1/3)", "-1", "0", "-3/2", "3/2*x^(2/3)")]
    [InlineData("1/(2sqrt(-x))", "0", "1", "0", "sqrt(-x)*ln(e)")]
    [InlineData("1/sqrt(1 - x^2)", "0", "1 + 10^(-30)", "pi/2", "arctan(x/sqrt(1 - x^2))")]
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x + 0*sqrt(x - 10^(-30))")]    // but it has from 10^(-30) on
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x + 0*ln(abs(x - 10^(-30)))")]    // but for one x
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x + 0/(10^(-30) - x)")]
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x + 0/sin(1/x)")]    // but for infinitely many
    [InlineData("ln(x) + 0/sin(1/x)", "0", "1", "-1", "x*ln(x) - x")]    // f too
    [InlineData("ln(x) + 0*ln(x - 10^(-30))", "0", "1", "-1", "x*ln(x) - x")]
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x + 0/e^sqrt(-x)")]    // a power of e is above 0, if it has a value
    [InlineData("ln(x) + 0*sqrt(-x)", "0", "1", "-1", "x*ln(x) - x")]
    // next to 10/13, in a part that does not begin at the end. e^(-1/x) (x - 10/13) goes to 0 at the end, and it rises next to 10/13. But it is below 0 on the left of it
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x + 0/(e^(-1/x)*(x - 10/13) + 10^(-60)*(x - 1/2))")]
    [InlineData("ln(1 - x)", "0", "1", "-1", "-(1 - x)*ln(1 - x) + (1 - x) + 0/(e^(-1/(1 - x))*(1 - x - 10/13) + 10^(-60)*(1/2 - x))")]
    // from 0 to 0 the integral is 0, and the limits from both sides are not equal. For the second 0 the kernel does not show that it is one
    [InlineData("-1/(1 + x^2)", "0", "0", "-pi", "arctan(1/x)")]
    [InlineData("-1/(1 + x^2)", "0", "arctan(1)^2 - pi^2/16", "-pi", "arctan(1/x)")]
    // F has its limits at the ends, and jumps or has a pole between them
    [InlineData("ln(x) - 1/(1 + (x - 1/2)^2)", "0", "1", "-1 + 2arctan(2)", "x*ln(x) - x + arctan(1/(x - 1/2))")]
    [InlineData("ln(x) - 1/(x - 1/2)^2", "0", "1", "3", "x*ln(x) - x + 1/(x - 1/2)")]
    [InlineData("ln(x) - 1/(1 + (x - 10^(-20))^2)", "0", "1", "-1 + arctan(1/(1 - 10^(-20))) + arctan(10^20)", "x*ln(x) - x + arctan(1/(x - 10^(-20)))")]
    // equal sizes take each other away, and what is left is not 0
    [InlineData("0", "0", "1", "1", "(1/x + 1) - 1/x")]    // 0, and it is 1
    [InlineData("0", "0", "1", "-ln(2)", "ln(x) - ln(2x)")]    // 0, and it is -ln 2
    [InlineData("0", "0", "1", "1/2", "e^(ln(x) - ln(2x))")]    // 0, and it is 1/2
    [InlineData("0", "0", "1", "1", "x*ln(e^(1/x))")]    // 0, and it is 1
    [InlineData("1/x", "0", "1", "1", "(x*ln(x) + 1 - 1)/x")]    // -1, and it goes to -infinity
    [InlineData("0", "0", "1", "0", "0*ln(-x)")]    // 0, and it has no value
    public void NotProved(string f, string from, string to, string value, string F)
    {
        Assert.NotEqual("proved", Check(f, from, to, value, F));
        Assert.NotEqual("proved", Check(f, to, from, $"-({value})", F));
    }

    // A number that is 0, and the kernel does not show it. So x/(it + x) may go to 0 or to 1.
    [Theory, InlineData("0"), InlineData("1")]
    public void NotProvedWithAHidden0(string limit)
    {
        const string zero = "(arctan(1)^2 - pi^2/16)";
        Assert.Equal(Sign.Unknown, Decide.SignOf(Arctan(1) * Arctan(1) - Pi * Pi / 16));
        Assert.Equal("unknown", Check($"{zero}/({zero} + x)^2", "0", "1", $"1/({zero} + 1) - {limit}", $"x/({zero} + x)"));
    }

    // The limit is another number than a careless proof would take.
    [Theory]
    [InlineData("(x*cos(x) - sin(x))/x^2", "0", "pi", "0", "sin(x)/x")]    // 0, and it is 1
    [InlineData("-1/(1 + x^2)", "0", "1", "3pi/4", "arctan(1/x)")]    // -pi/2
    [InlineData("-1/(1 + x^2)", "-1", "0", "3pi/4", "arctan(1/x)")]    // pi/2
    [InlineData("sqrt(1 + cos(x))", "0", "pi", "-2sqrt(2)", "2sin(x)/sqrt(1 + cos(x))")]
    [InlineData("sqrt(1 + cos(x))", "0", "pi", "0", "2sin(x)/sqrt(1 + cos(x))")]
    [InlineData("0", "0", "1", "1", "abs(x)/x")]
    [InlineData("-1", "0", "1", "0", "x*(1/x - 1)")]    // 0 infinity is 1 here
    [InlineData("1/(x*(ln(x) + 1)^2)", "0", "1/e^2", "2", "ln(x)/(ln(x) + 1)")]    // 0, and it is 1
    public void Refuted(string f, string from, string to, string value, string F) => Assert.Equal("refuted", Check(f, from, to, value, F));

    // ---- the size of terms close to a number

    private static string? SizeOf(Term t, Term c, int side) => new OneSidedLimit(c, side).SizeOf(t) is { } size ? $"{size.Factor.At(X)}; {size.Power}; {size.LogPower}{(size.Exponent is { } exponent ? $"; exp({exponent})" : "")}" : null;

    [Fact] public void Size()
    {
        Rational half = new(1, 2);
        var wrong = new List<string>();
        // This is 0, and the kernel does not show it.
        var hidden0 = Arctan(1) * Arctan(1) - Pi * Pi / 16;
        Assert.Equal(Sign.Unknown, Decide.SignOf(hidden0));
        foreach (var (t, c, side, size) in new (Term, Term, int, string?)[]
        {
            (X, 0, 1, "1; 1; 0"), (X, 0, -1, "-1; 1; 0"), (X, 2, 1, "2; 0; 0"), (7, 0, 1, "7; 0; 0"), (0, 0, 1, "0; 0; 0"), (2 - X, 2, 1, "-1; 1; 0"), (2 - X, 2, -1, "1; 1; 0"),
            (Ln(X), 0, 1, "-1; 0; 1"), (Ln(X), 0, -1, null), (Ln(-1 * X), 0, -1, "-1; 0; 1"), (Ln(X), 1, -1, "-1; 1; 0"), (Ln(X), 2, 1, "ln(2); 0; 0"), (Ln(X * X), 0, -1, "-2; 0; 1"), (Ln(1 / X), 0, 1, "1; 0; 1"), (Ln(Ln(1 / X)), 0, 1, "0; 0; 1"),
            (X * Ln(X), 0, 1, "-1; 1; 1"), (Ln(X) / X, 0, 1, "-1; -1; 1"), (1 / Ln(X), 0, 1, "-1; 0; -1"), (Sqrt(-1 * Ln(X)), 0, 1, "1; 0; 1/2"), (Sqrt(Ln(X)), 0, 1, null),
            (X + X * X, 0, 1, "1; 1; 0"), (X * X + X, 0, 1, "1; 1; 0"), (Ln(X) + X, 0, 1, "-1; 0; 1"), (X + Ln(X), 0, 1, "-1; 0; 1"), (X * Ln(X) + X, 0, 1, "-1; 1; 1"), (X + X * Ln(X), 0, 1, "-1; 1; 1"), (1 / X + Ln(X), 0, 1, "1; -1; 0"),
            (X - X, 0, 1, "0; 2; 0"), (Sin(X), 0, 1, "1; 1; 0"), (1 - Cos(X), 0, -1, "1/2; 2; 0"), (Sin(X) / X, 0, -1, "1; 0; 0"), (X - Sin(X), 0, 1, "0; 2; 0"), (Sqrt(X) + 1 - 1, 0, 1, "1; 1/2; 0"), (X * Ln(X) + 1 - 1, 0, 1, "-1; 1; 1"), (Sin(X), Pi, 1, "-1; 1; 0"), (Cos(X), Pi / 2, -1, "1; 1; 0"),
            (Sqrt(X), 0, 1, "1; 1/2; 0"), (Sqrt(X), 0, -1, null), (Sqrt(1 - X * X), 1, -1, "sqrt(2); 1/2; 0"), (Sqrt(X - X), 0, 1, null), (Ln(X - X), 0, 1, null), (1 / (X - X), 0, 1, null), (1 / (X + hidden0), 0, 1, null), (Sqrt(X + hidden0), 0, 1, null), (Ln(X + hidden0), 0, 1, null), (Exp((X + hidden0) / (X * X)), 0, 1, null), (Arctan((X + hidden0) / (X * X)), 0, 1, null), (1 / X, 0, -1, "-1; -1; 0"),
            (Exp(X), 0, 1, "1; 0; 0"), (Exp(1 / X), 0, 1, "1; 0; 0; exp(1/x)"), (Exp(1 / X), 0, -1, "1; 0; 0; exp(1/x)"), (Exp(-1 / X), 0, 1, "1; 0; 0; exp((-1)/x)"), (Exp(half * Ln(X)), 0, 1, "1; 1/2; 0"), (Exp(-half * Ln(4 * X)), 0, 1, "1/2; -1/2; 0"), (Exp(half * Ln(X)), 0, -1, null), (Exp(2 * Ln(-1 * Ln(X))), 0, 1, "1; 0; 2"),
            (Exp(Ln(X) - Ln(2 * X)), 0, 1, "1/2; 0; 0"), (Exp(1 / X + 1 / X), 0, -1, "1; 0; 0; exp(1/x + 1/x)"), (Arctan(1 / X), 0, 1, "pi/2; 0; 0"), (Arctan(1 / X), 0, -1, "(-pi)/2; 0; 0"), (Arctan(X), 1, 1, "arctan(1); 0; 0"), (Arctan(X), 0, 1, "1; 1; 0"), (Arctan(Ln(X)), 0, 1, "(-pi)/2; 0; 0"), (Arctan(Ln(X) - Ln(2 * X)), 0, 1, "arctan(0 - ln(2)); 0; 0"),
            (Sin(1 / X), 0, 1, "0; 0; 1"), (Cos(1 / X), 0, 1, "0; 0; 1"), (Sin(Ln(-1 * X)), 0, 1, null), (Cos(Ln(-1 * X)), 0, 1, null), (Sin(1 / X) * Ln(X), 0, 1, "0; 0; 2"), (Sin(1 / X) / Ln(X), 0, 1, "0; 0; 0"), (Sin(1 / X) + X - X, 0, 1, "0; 0; 1"), (Cos(X), 0, 1, "1; 0; 0"), (X * Sin(1 / X), 0, 1, "0; 1; 1"), (Letter('a'), 0, 1, null), (Pi, 0, 1, "pi; 0; 0"), (Ln(-1), 0, 1, null), (0 * Ln(-1), 0, 1, null)
        })
            if (SizeOf(t, c, side) != size) wrong.Add($"{t} at {c}, side {side}: {SizeOf(t, c, side)}, and not {size}");
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    // ---- all x of a part but one end

    private static bool HasSlope(Term t, Term c, Term far, int side)
    {
        var x = new Enclosure(Enclosure.Of(side == 1 ? c : far, 64)!.Value.Low, Enclosure.Of(side == 1 ? far : c, 64)!.Value.High);
        return new PartWithoutEnd(new(c, far, x, 64, false), new(c, side), far).HasSlope(t);
    }

    [Fact] public void HasSlopeBesideAnEnd()
    {
        Rational half = new(1, 2), tiny = new(1, System.Numerics.BigInteger.One << 200);
        foreach (var t in new[] { X, Pi, Ln(X), 1 / X, Sqrt(X), 1 / Ln(X), Ln(-1 * Ln(X)), Sqrt(X * X), Sqrt(X - half * X * X), 1 / Sin(X), 1 / (1 - Cos(X)), Ln(Sin(X)), Exp(1 / X), Sin(1 / X), Cos(1 / X), Arctan(1 / X), Ln(X + Exp(1 / X)), 1 / (X + Sqrt(X)), 1 / (0 * Ln(X) + X),
            Ln(1 - Exp(half * Ln(X))), Ln(2 - Sqrt(X)), 1 / (Sqrt(X) - 2), Sqrt(X / (1 - X)), Ln(1 + 1 / X), 1 / Exp(-1 / X), Ln(-1 / Ln(X)), Ln(1 + 10 * X - 7 * X * X), Ln(1 + Exp(-1 / X) - 1) })
            Assert.True(HasSlope(t, 0, half, 1), $"{t}");
        foreach (var t in new[] { Letter('a'), Ln(-1 * X), 1 / (0 * X), Sqrt(0 * X), Sqrt(-1 * X), Ln(X - tiny), Ln(X - half), Sqrt(half - X), 1 / (X - half), 1 / (X - tiny), 1 / Sin(1 / X), Ln(Ln(X)), Ln(X * X - X), Sqrt(Ln(X)), 1 / (X - X * X * 2), Ln(X + Ln(X)), Ln(1 - 1 / X),
            Ln(Sin(1 / X)), 1 + Ln(-1 * X), Ln(-1 * X) + 1, 2 * Ln(-1 * X), Ln(-1 * X) * 2, Ln(-1 * X) / 2, 2 / Ln(Ln(X)), Exp(Ln(-1 * X)), Sin(Ln(-1 * X)), Cos(Ln(-1 * X)), Arctan(Ln(-1 * X)), Ln(Exp(half * Ln(X)) - half),
            1 / Exp(Ln(-1 * X)), Sqrt(Exp(Ln(-1 * X))), Ln(Exp(Ln(-1 * X))), Ln(1 / Ln(X)), Ln(Ln(X) / X), Ln(-1 * (0 * Ln(X) + 3 - 1 + (X - 1))) })
            Assert.False(HasSlope(t, 0, half, 1), $"{t}");
        // The value at the other end is 0, or below 0.
        Assert.False(HasSlope(Ln(half - X * X), 0, Sqrt(half), 1));
        Assert.False(HasSlope(Ln(0 / X + Ln(X)), 0, 2, 1));
        // On the left of an end, as for x from 1/2 to 1 without 1.
        foreach (var t in new[] { Ln(1 - X), 1 / (1 - X), 1 / (X - 1), Sqrt(1 - X * X), 1 / Ln(X), Ln(-1 * Ln(X)), Ln(Sqrt(1 - X) + 1) })
            Assert.True(HasSlope(t, 1, half, -1), $"{t}");
        foreach (var t in new[] { Ln(X - 1), Sqrt(X * X - 1), Ln(Ln(X)), Ln(1 - tiny - X), Sqrt(X - half), 1 / (X - half) })
            Assert.False(HasSlope(t, 1, half, -1), $"{t}");
    }

    // ---- limits

    // As a tree this has 2^200 parts. If each were asked more than once, this would not end.
    [Fact] public void AsksNotTooOften()
    {
        var (t, u, v) = (Ln(X), 1 - Cos(X), Sin(X) - X);
        for (var k = 0; k < 200; k++) (t, u, v) = (t * t, Sin(u + u), v * v + Sin(v));
        foreach (var w in new[] { t, u, v, t + u * v })
        {
            Assert.False(HasSlope(1 / w, 0, 1, 1));
            Assert.Null(new OneSidedLimit(0, 1).SizeOf(1 / (w - w)));
        }
    }

    [Fact] public void SizeOfALongTerm()
    {
        var t = X;
        for (var k = 0; k < 200; k++) t += t;
        Assert.NotNull(new OneSidedLimit(0, 1).SizeOf(t));
        Assert.NotNull(new OneSidedLimit(0, 1).SizeOf(Sum(2, 300)));
        Assert.Null(new OneSidedLimit(0, 1).SizeOf(Sum(2, 3000)));

        static Term Sum(int from, int to) => to - from == 1 ? Ln(X + from) : Sum(from, (from + to) / 2) + Sum((from + to) / 2, to);
    }

    // Each part of the sum is a question to the algebra. After some of them no more are asked, and that does not show that the number is 0.
    [Fact] public void AsksTheAlgebraNotTooOften()
    {
        var hidden0 = Arctan(1) * Arctan(1) - Pi * Pi / 16;
        Assert.Equal(Sign.Unknown, Decide.SignOf(hidden0));
        Term t = new Rational(1, System.Numerics.BigInteger.One << 500);
        for (var k = 1; k < 200; k++) t += Sin(k) * hidden0;
        Assert.Equal(Sign.Unknown, new OneSidedLimit(0, 1).SizeOf(t)!.Sign);
    }

    // A number next to 0, and the enclosure does not show that it is not 0.
    [Fact] public void ASmallNumberIsNot0()
    {
        var small = Sqrt(2) + new Rational(1, System.Numerics.BigInteger.One << 500) - Sqrt(2);
        foreach (var t in new[] { small, small * small, Sqrt(small * small), Arctan(small), 1 - Cos(small), -1 * small * small })
            Assert.NotEqual(Sign.Zero, new OneSidedLimit(0, 1).SizeOf(t)?.Sign);
    }

    [Theory, InlineData(1 << 18), InlineData(1 << 20)]
    public void OnASmallStack(int size)
    {
        var (t, u, F) = (Ln(X), 1 / Sqrt(X), Ln(X));
        for (var k = 0; k < 20_000; k++) (t, u, F) = (Ln(X) * t, u + 1, Arctan(F));
        bool? found = null;
        Finding? finding = null;
        var thread = new Thread(() => (found, finding) = (HasSlope(t, 0, 1, 1) || HasSlope(u, 0, 1, 1) || new OneSidedLimit(0, 1).SizeOf(F) is not null, DefiniteIntegral.Is(u, 0, 1, 2, F)), size);
        thread.Start();
        thread.Join();
        Assert.False(found);
        Assert.IsType<Finding.Unknown>(finding);
    }
}
