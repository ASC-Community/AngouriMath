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

/// <summary>Integrals that are cut at an x between the ends, because the antiderivative F jumps there or has no value.</summary>
public class IntegralInPiecesTest
{
    private static string? Check(string f, string from, string to, string value, string F)
        => (string?)JsonNode.Parse(Claims.Check(new JsonObject { ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value, ["antiderivative"] = F }.ToJsonString()))!["status"];

    [Theory]
    [InlineData("""{"integral_of": "1/(2 + cos(x))", "from": "0", "to": "2pi", "is": "2pi/sqrt(3)", "antiderivative": "2arctan(tan(x/2)/sqrt(3))/sqrt(3)"}""",
        """{"status":"proved","claim":"the integral of 1/(2 + cos(x)) from 0 to 2*pi is 2*pi/sqrt(3)"}""")]
    [InlineData("""{"integral_of": "-1/(1 + x^2)", "from": "-1", "to": "1", "is": "pi/2", "antiderivative": "arctan(1/x)"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a) for each piece of the line, cut at x = 0, with a limit where F has no value, and that is smaller","claim":"the integral of -1/(1 + x*x) from -1 to 1 is pi/2"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "-1", "to": "1", "is": "0", "antiderivative": "ln(abs(x))"}""",
        """{"status":"refuted","reason":"f has no integral, also no improper one, as |f| is at least k/|x - 0| near x = 0 for some k > 0, wherever f has a value","claim":"the integral of 1/x from -1 to 1 is 0. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    // The place that is found is 0, where the line begins. That is no cut.
    [InlineData("""{"integral_of": "(x + 3x^2)/sqrt(x^2 + 2x^3)", "from": "0", "to": "-1/3", "is": "1", "antiderivative": "sqrt(x^2 + 2x^3)"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a), and that is smaller","claim":"the integral of (x + 3*(x*x))/sqrt(x*x + 2*(x*x*x)) from 0 to -1/3 is 1. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    // Each also with the ends the other way around, with F + 1, and with something small added to V.
    [Theory]
    // F jumps
    [InlineData("-1/(1 + x^2)", "-1", "1", "-pi/2", "arctan(1/x)")]
    [InlineData("1/(2 + cos(x))", "0", "2pi", "2pi/sqrt(3)", "2arctan(tan(x/2)/sqrt(3))/sqrt(3)")]
    [InlineData("1/(2 + cos(x))", "pi/2", "4", "pi/sqrt(3) + 2arctan(tan(2)/sqrt(3))/sqrt(3) + pi/sqrt(3) - 2arctan(1/sqrt(3))/sqrt(3)", "2arctan(tan(x/2)/sqrt(3))/sqrt(3)")]
    [InlineData("2/(1 + x^2)", "0", "2", "2arctan(2)", "arctan(2x/(1 - x^2))")]
    [InlineData("0", "-1", "sqrt(5)", "0", "abs(x - sqrt(2))/(x - sqrt(2))")]
    [InlineData("-1/(1 + (x - 7/3)^2) - 1/(1 + (x - pi)^2)", "0", "4", "-arctan(5/3) - arctan(7/3) - arctan(4 - pi) - arctan(pi)", "arctan(1/(x - 7/3)) + arctan(1/(x - pi))")]    // two jumps
    // F has the same limit from both sides
    [InlineData("ln(abs(x))", "-1", "1", "-2", "x*ln(abs(x)) - x")]
    [InlineData("ln(abs(x - 1/3))", "0", "1", "2/3*ln(2/3) + 1/3*ln(1/3) - 1", "(x - 1/3)*ln(abs(x - 1/3)) - x")]
    [InlineData("1/sqrt(abs(x))", "-1", "4", "6", "2x/sqrt(abs(x))")]
    [InlineData("(x*cos(x) - sin(x))/x^2", "-pi", "pi", "0", "sin(x)/x")]
    [InlineData("sin(x)/sqrt(1 - cos(x))", "-1", "2", "2sqrt(1 - cos(2)) - 2sqrt(1 - cos(1))", "2sqrt(1 - cos(x))")]
    // at the end too
    [InlineData("ln(x) - 1/(1 + (x - 1/2)^2)", "0", "1", "-1 - 2arctan(1/2)", "x*ln(x) - x + arctan(1/(x - 1/2))")]
    // something that goes up and down for ever, times something that goes to 0
    [InlineData("sin(ln(x))", "0", "1", "-1/2", "x*(sin(ln(x)) - cos(ln(x)))/2")]
    [InlineData("2x*sin(1/x) - cos(1/x)", "-1/pi", "2/pi", "4/pi^2", "x^2*sin(1/x)")]
    public void Proved(string f, string from, string to, string value, string F)
    {
        Assert.Equal("proved", Check(f, from, to, value, F));
        Assert.Equal("proved", Check(f, to, from, $"-({value})", $"{F} + 1"));
        Assert.Equal("refuted", Check(f, from, to, $"{value} + 10^(-40)", F));
        Assert.Equal("refuted", Check(f, to, from, $"-({value}) - 10^(-40)", F));
    }

    // There is no integral, or it is not shown that there is one. The value is what a careless proof would find.
    [Theory]
    [InlineData("tan(x)", "0", "pi", "0", "-ln(abs(cos(x)))")]
    [InlineData("1/(x - 1/3) + ln(abs(x))", "-1", "1", "-2 + ln(1/2)", "ln(abs(x - 1/3)) + x*ln(abs(x)) - x")]    // after a cut that is right
    [InlineData("-cos(1/x)/x^2", "-1", "1", "2sin(1)", "sin(1/x)")]    // up and down for ever
    [InlineData("-sin(ln(abs(x)))/x", "-1", "1", "0", "cos(ln(abs(x)))")]
    [InlineData("ln(x)", "-1", "1", "-2", "x*ln(x) - x")]    // no value on the left
    [InlineData("ln(-x)", "-1", "1", "-2", "x*ln(-x) - x")]
    // next to the jump there is one more x without a value, or infinitely many
    [InlineData("-1/(1 + x^2)", "-1", "1", "-pi/2", "arctan(1/x) + 0/(x - 10^(-30))")]
    [InlineData("-1/(1 + x^2)", "-1", "1", "-pi/2", "arctan(1/x) + 0/(x + 10^(-30))")]
    [InlineData("-1/(1 + x^2)", "-1", "1", "-pi/2", "arctan(1/x) + 0/sin(1/x)")]
    [InlineData("-1/(1 + x^2) + 0/sin(1/x)", "-1", "1", "-pi/2", "arctan(1/x)")]
    [InlineData("-1/(1 + x^2) + 0*sqrt(x)", "-1", "1", "-pi/2", "arctan(1/x)")]
    [InlineData("-1/(1 + x^2)", "-1", "1", "-pi/2", "arctan(1/x) + 0*sqrt(-x)")]
    public void NotProved(string f, string from, string to, string value, string F)
    {
        Assert.Equal("unknown", Check(f, from, to, value, F));
        Assert.Equal("unknown", Check(f, to, from, $"-({value})", F));
    }

    // Such integrals have no value: f grows too fast at 0 or at an end.
    [Theory]
    [InlineData("1/x", "-1", "1", "0", "ln(abs(x))")]    // both sides cancel each other
    [InlineData("1/x", "-1", "2", "ln(2)", "ln(abs(x))")]
    [InlineData("1/x^3", "-1", "1", "0", "-1/(2x^2)")]
    [InlineData("1/x^2", "-1", "1", "-2", "-1/x")]
    [InlineData("-e^(1/x)/x^2", "-1", "1", "e - 1/e", "e^(1/x)")]    // a limit from the left only
    [InlineData("e^(-1/x)/x^2", "-1", "1", "1/e - e", "e^(-1/x)")]    // from the right only
    public void NoValue(string f, string from, string to, string value, string F)
    {
        Assert.Equal("refuted", Check(f, from, to, value, F));
        Assert.Equal("refuted", Check(f, to, from, $"-({value})", F));
    }

    // True. The place is no short number, or there are too many of them.
    [Theory]
    [InlineData("-1/(1 + (x - e)^2)", "0", "4", "arctan(1/(4 - e)) - pi + arctan(1/e) - pi + pi", "arctan(1/(x - e))")]
    [InlineData("1/(2 + cos(x))", "0", "100pi", "100pi/sqrt(3)", "2arctan(tan(x/2)/sqrt(3))/sqrt(3)")]
    public void NotFound(string f, string from, string to, string value, string F) => Assert.Equal("unknown", Check(f, from, to, value, F));

    [Fact] public void PlacesToCut()
    {
        foreach (var number in new Term[] { 0, 1, -1, 2, new Rational(1, 3), new Rational(-7, 3), new Rational(1001, 1000), Pi, -1 * Pi, new Rational(7, 2) * Pi, Sqrt(2), -1 * Sqrt(new Rational(2, 3)) })
        {
            var y = Enclosure.Of(number, 100)!.Value;
            var found = PlaceToCut.In(new(y.Low - new Rational(1, 1 << 30) * new Rational(1, 1 << 30), y.High + new Rational(1, 1 << 30) * new Rational(1, 1 << 30))).First();
            Assert.Equal(Sign.Zero, Decide.SignOf(number - found));
        }
        var e = Enclosure.Of(Exp(1), 100)!.Value;
        Assert.Empty(PlaceToCut.In(e));
        // Known to 1/100 or so only. With 1/32 less, the first one begins at 1.
        foreach (var (low, high, number) in new (Rational, Rational, Term)[] { (new(33, 32), new(34, 32), 1), (new(157, 50), new(63, 20), Pi), (new(-101, 200), new(-1, 2), new Rational(-1, 2)), (new(1, 100), new(1, 50), 0) })
            Assert.Equal(Sign.Zero, Decide.SignOf(number - PlaceToCut.In(new(low, high)).First()));
        Assert.Empty(PlaceToCut.In(new(new Rational(271, 100), new Rational(272, 100))));
        // The place is precise, but the number that is meant may be a short one next to it.
        Assert.Equal(["1/8192", "0"], PlaceToCut.In(new(new(1, 8192), new Rational(1, 8192) + new Rational(1, 1 << 30) * new Rational(1, 1 << 30))).Select(number => number.ToString()));
    }

    // From a to a, the place is known exactly. As a fraction times pi it has some 200 steps, and this one some 2000.
    [Fact] public void AnExactPlaceOnASmallStack()
    {
        Term[] found = [];
        var place = new Rational(BigInteger.Pow(7, 1000), BigInteger.Pow(10, 1000));
        var thread = new Thread(() => found = [.. PlaceToCut.In(new(place, place))], 256 * 1024);
        thread.Start();
        thread.Join();
        // It is 10^-155, so 0 is close to it.
        Assert.Equal([0], found);
    }
}
