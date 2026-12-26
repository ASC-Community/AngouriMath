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


/// <summary>Integrals up to infinity or from -infinity.</summary>
public class IntegralToInfinityTest
{
    private static JsonNode Answer(string f, string from, string to, string value, string F)
        => JsonNode.Parse(Claims.Check(new JsonObject { ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value, ["antiderivative"] = F }.ToJsonString()))!;
    private static string? Check(string f, string from, string to, string value, string F) => (string?)Answer(f, from, to, value, F)["status"];

    [Theory]
    [InlineData("""{"integral_of": "1/(1 + x^2)", "from": "-infinity", "to": "infinity", "is": "pi", "antiderivative": "arctan(x)"}""",
        """{"status":"proved","claim":"the integral of 1/(1 + x*x) from -infinity to infinity is pi. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    [InlineData("""{"integral_of": "exp(-x)", "from": "0", "to": "oo", "is": "2", "antiderivative": "-exp(-x)"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a), with a limit where F has no value, and that is smaller","claim":"the integral of exp(-x) from 0 to infinity is 2. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "-oo", "to": "-1", "is": "0", "antiderivative": "ln(-x)"}""",
        """{"status":"refuted","reason":"f has no integral, also no improper one, as |f| is at least k/(|x|*ln|x|) near x = -infinity for some k > 0","claim":"the integral of 1/x from -infinity to -1 is 0. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    [InlineData("""{"integral_of": "sin(x)", "from": "-oo", "to": "-1", "is": "0", "antiderivative": "-cos(x)"}""",
        """{"status":"unknown","reason":"near x = -infinity it is not shown that F has a value, and F' and f for all x but finitely many","claim":"the integral of sin(x) from -infinity to -1 is 0. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    [InlineData("""{"integral_of": "1/x^2", "from": "1", "to": "infinity", "is": "2"}""",
        """{"status":"unknown","reason":"without an antiderivative this can only be refuted","claim":"the integral of 1/(x*x) from 1 to infinity is 2. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    [InlineData("""{"integral_of": "-1/(1 + x^2)", "from": "-infinity", "to": "infinity", "is": "0", "antiderivative": "arctan(1/x)"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a) for each piece of the line, cut at x = 0, with a limit where F has no value, and that is smaller","claim":"the integral of -1/(1 + x*x) from -infinity to infinity is 0. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    [InlineData("""{"integral_of": "0", "from": "infinity", "to": "inf", "is": "0", "antiderivative": "1"}""",
        """{"status":"unknown","reason":"both ends are the same infinity","claim":"the integral of 0 from infinity to infinity is 0. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    [InlineData("""{"integral_of": "0/(x + 1)", "from": "0", "to": "infinity", "is": "5", "antiderivative": "5"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a), and that is smaller","claim":"the integral of 0/(x + 1) from 0 to infinity is 5. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    [Theory]
    [InlineData("infinity"), InlineData("+infinity"), InlineData("Infinity"), InlineData(" inf "), InlineData("oo"), InlineData("+oo"), InlineData("\u221e")]
    public void Names(string infinity)
    {
        Assert.Equal("proved", Check("1/x^2", "1", infinity, "1", "-1/x"));
        if (!infinity.Contains('+')) Assert.Equal("proved", Check("1/x^2", "-" + infinity.Trim(), "-1", "1", "-1/x"));
    }

    // It is no number.
    [Theory]
    [InlineData("1", "2infinity", "1", "x"), InlineData("1", "1/infinity", "1", "x"), InlineData("infinity", "2", "1", "x"), InlineData("1", "2", "infinity", "x"), InlineData("1", "2", "1", "infinity")]
    public void NotRead(string f, string to, string value, string F) => Assert.Equal("declined", Check(f, "1", to, value, F));

    // Each also with the ends the other way around, with F + 1, and with something small added to V.
    [Theory]
    [InlineData("1/(1 + x^2)", "-infinity", "infinity", "pi", "arctan(x)")]
    [InlineData("1/(1 + x^2)", "0", "infinity", "pi/2", "arctan(x)")]
    [InlineData("1/(1 + x^2)", "1", "infinity", "pi/4", "arctan(x)")]
    [InlineData("1/(1 + x^2)", "infinity", "-infinity", "-pi", "arctan(x)")]
    [InlineData("e^(-x)", "0", "infinity", "1", "-e^(-x)")]
    [InlineData("e^x", "-infinity", "0", "1", "e^x")]
    [InlineData("x*e^(-x)", "0", "infinity", "1", "-(x+1)*e^(-x)")]
    [InlineData("x^2*e^(-x)", "0", "infinity", "2", "-(x^2+2x+2)*e^(-x)")]
    [InlineData("x^5*e^(-2x)", "0", "infinity", "15/8", "-(4x^5+10x^4+20x^3+30x^2+30x+15)*e^(-2x)/8")]
    [InlineData("x*e^(-x^2)", "0", "infinity", "1/2", "-e^(-x^2)/2")]
    [InlineData("x*e^(-x^2)", "-infinity", "infinity", "0", "-e^(-x^2)/2")]
    [InlineData("x^3*e^(-x^2)", "0", "infinity", "1/2", "-(x^2+1)*e^(-x^2)/2")]
    [InlineData("x*e^(-x)", "0", "infinity", "1", "-(x+1)/e^x")]
    [InlineData("1/x^2", "1", "infinity", "1", "-1/x")]
    [InlineData("1/x^2", "-infinity", "-2", "1/2", "-1/x")]
    [InlineData("1/x^3", "2", "infinity", "1/8", "-1/(2x^2)")]
    [InlineData("1/x^(3/2)", "1", "infinity", "2", "-2/sqrt(x)")]
    [InlineData("1/(x*sqrt(x))", "4", "infinity", "1", "-2/sqrt(x)")]
    [InlineData("x^(-4/3)", "1", "infinity", "3", "-3*x^(-1/3)")]
    [InlineData("1/(x^2 + 2x + 5)", "-infinity", "infinity", "pi/2", "arctan((x+1)/2)/2")]
    [InlineData("1/(x^2 - x + 1)", "-infinity", "infinity", "2pi/sqrt(3)", "2/sqrt(3)*arctan((2x-1)/sqrt(3))")]
    [InlineData("1/(x^2 - 2x + 5)", "1", "infinity", "pi/4", "arctan((x-1)/2)/2")]
    [InlineData("1/(x^2-1)", "2", "infinity", "ln(3)/2", "(ln(x-1)-ln(x+1))/2")]
    [InlineData("1/(x^2-1)", "2", "infinity", "ln(3)/2", "ln((x-1)/(x+1))/2")]
    [InlineData("1/(x*(x+1))", "1", "infinity", "ln(2)", "ln(x)-ln(x+1)")]
    [InlineData("1/(x*(x+1))", "1", "infinity", "ln(2)", "ln(x/(x+1))")]
    [InlineData("1/(x*(x^2+1))", "1", "infinity", "ln(2)/2", "ln(x)-ln(x^2+1)/2")]
    [InlineData("1/(x^2*(x+1))", "1", "infinity", "1-ln(2)", "-1/x-ln(x)+ln(x+1)")]
    [InlineData("1/(x^4+1)", "0", "infinity", "pi/(2sqrt(2))", "ln((x^2+sqrt(2)*x+1)/(x^2-sqrt(2)*x+1))/(4sqrt(2))+(arctan(sqrt(2)*x+1)+arctan(sqrt(2)*x-1))/(2sqrt(2))")]
    [InlineData("1/(x^2+1)^2", "-infinity", "infinity", "pi/2", "x/(2(x^2+1))+arctan(x)/2")]
    [InlineData("x/(x^2+1)^2", "0", "infinity", "1/2", "-1/(2(x^2+1))")]
    [InlineData("1/(x^2+1)^(3/2)", "0", "infinity", "1", "x/sqrt(x^2+1)")]
    [InlineData("1/(x^2+1)^(3/2)", "-infinity", "infinity", "2", "x/sqrt(x^2+1)")]
    [InlineData("1/((x^2+1)*(x^2+4))", "-infinity", "infinity", "pi/6", "arctan(x)/3-arctan(x/2)/6")]
    [InlineData("x^2/((x^2+1)*(x^2+4))", "0", "infinity", "pi/6", "2arctan(x/2)/3-arctan(x)/3")]
    [InlineData("ln(x)/x^2", "1", "infinity", "1", "-(ln(x)+1)/x")]
    [InlineData("ln(x)/x^3", "1", "infinity", "1/4", "-(2ln(x)+1)/(4x^2)")]
    [InlineData("1/(x*ln(x)^2)", "e", "infinity", "1", "-1/ln(x)")]
    [InlineData("e^(-x)*cos(x)", "0", "infinity", "1/2", "e^(-x)*(sin(x)-cos(x))/2")]
    [InlineData("e^(-x)*sin(x)", "0", "infinity", "1/2", "-e^(-x)*(sin(x)+cos(x))/2")]
    [InlineData("e^(-2x)*sin(3x)", "0", "infinity", "3/13", "-e^(-2x)*(2sin(3x)+3cos(3x))/13")]
    [InlineData("1/(e^x+1)", "0", "infinity", "ln(2)", "x-ln(1+e^x)")]
    [InlineData("1/(e^x+1)", "0", "infinity", "ln(2)", "-ln(1+e^(-x))")]
    [InlineData("1/(e^x+e^(-x))", "-infinity", "infinity", "pi/2", "arctan(e^x)")]
    [InlineData("e^x/(1+e^x)^2", "-infinity", "infinity", "1", "-1/(1+e^x)")]
    [InlineData("e^x/(1+e^x)^2", "-infinity", "infinity", "1", "e^x/(1+e^x)")]
    [InlineData("4/(e^x+e^(-x))^2", "-infinity", "infinity", "2", "(e^x-e^(-x))/(e^x+e^(-x))")]
    [InlineData("e^(-abs(x))", "-infinity", "infinity", "2", "abs(x)/x*(1-e^(-abs(x)))")]
    [InlineData("e^(-sqrt(x))", "0", "infinity", "2", "-2(sqrt(x)+1)*e^(-sqrt(x))")]
    [InlineData("e^(-sqrt(x))/sqrt(x)", "0", "infinity", "2", "-2e^(-sqrt(x))")]
    [InlineData("1/(sqrt(x)*(1+x))", "0", "infinity", "pi", "2arctan(sqrt(x))")]
    [InlineData("1/(x*sqrt(x^2-1))", "1", "infinity", "pi/2", "arctan(sqrt(x^2-1))")]
    [InlineData("e^(1/x)/x^2", "1", "infinity", "e-1", "-e^(1/x)")]
    [InlineData("e^(-1/x)/x^2", "0", "infinity", "1", "e^(-1/x)")]
    [InlineData("sin(1/x)/x^2", "2/pi", "infinity", "1", "cos(1/x)")]
    [InlineData("arctan(x)/(1+x^2)", "0", "infinity", "pi^2/8", "arctan(x)^2/2")]
    [InlineData("arctan(x)/x^2", "1", "infinity", "pi/4+ln(2)/2", "-arctan(x)/x+ln(x)-ln(1+x^2)/2")]
    [InlineData("2^(-x)", "0", "infinity", "1/ln(2)", "-2^(-x)/ln(2)")]
    [InlineData("ln(1+1/x^2)", "0", "infinity", "pi", "x*ln(1+1/x^2)+2arctan(x)")]
    [InlineData("ln(1+1/x^2)", "-infinity", "infinity", "2pi", "x*ln(1+1/x^2)+2arctan(x)")]
    [InlineData("sqrt(x)/(1+x)^2", "0", "infinity", "pi/2", "arctan(sqrt(x))-sqrt(x)/(1+x)")]
    [InlineData("1/(x^2+1)-1/(x+1)^2", "0", "infinity", "pi/2-1", "arctan(x)+1/(x+1)")]
    [InlineData("x/(x^2+1)-1/(x+1)", "0", "infinity", "0", "ln(x^2+1)/2-ln(x+1)")]
    [InlineData("1/(1 + x^2)", "-infinity", "2", "pi/2 + arctan(2)", "arctan(x)")]
    [InlineData("-1/(1 + (x - pi)^2)", "0", "infinity", "-pi/2 - arctan(pi)", "arctan(1/(x - pi))")]    // cut at pi
    public void Proved(string f, string from, string to, string value, string F)
    {
        Assert.Equal("proved", Check(f, from, to, value, F));
        Assert.Equal("proved", Check(f, to, from, $"-({value})", $"{F} + 1"));
        Assert.Equal("refuted", Check(f, from, to, $"{value} + 10^(-40)", F));
        Assert.Equal("refuted", Check(f, to, from, $"-({value}) - 10^(-40)", F));
    }

    // There is no integral, or it is not shown that there is one. The value is what a careless proof would find.
    [Theory]
    // F goes to infinity
    // both sides cancel each other
    // F goes up and down
    [InlineData("sin(x)", "0", "infinity", "1", "-cos(x)")]
    [InlineData("cos(x)", "0", "infinity", "0", "sin(x)")]
    [InlineData("x*sin(x)", "0", "infinity", "0", "sin(x) - x*cos(x)")]
    [InlineData("cos(ln(x))/x", "1", "infinity", "0", "sin(ln(x))")]
    // no limit at an x between the ends
    [InlineData("1/(x^2 - 1)", "0", "infinity", "0", "ln(abs((x - 1)/(x + 1)))/2")]
    [InlineData("1/(x - 3)^2", "2", "infinity", "-1", "-1/(x - 3)")]
    [InlineData("1/x^2", "1", "infinity", "1", "-1/x + 0*abs(abs(x - 2) + abs(x - 3) - 1)")]    // F' has no value from 2 to 3
    // F or f has no value for some x, however large it is, or for infinitely many
    [InlineData("1/(1 + x^2)", "0", "infinity", "pi/2", "arctan(x) + 0/(x - 10^30)")]
    [InlineData("1/(1 + x^2)", "0", "infinity", "pi/2", "arctan(x) + 0*sqrt(10^30 - x)")]
    [InlineData("1/(1 + x^2)", "0", "infinity", "pi/2", "arctan(x) + 0*sqrt(x - 10^30)")]
    [InlineData("1/(1 + x^2)", "0", "infinity", "pi/2", "arctan(x) + 0/sin(x)")]
    [InlineData("1/(1 + x^2) + 0/sin(x)", "0", "infinity", "pi/2", "arctan(x)")]
    [InlineData("1/(1 + x^2) + 0/(x^2 - 9x + 20)", "0", "infinity", "pi/2", "arctan(x) + 0*ln(x^2 - 9x + 20)")]    // no value from 4 to 5
    [InlineData("1/(1 + x^2)", "-infinity", "0", "pi/2", "arctan(x) + 0*ln(x)")]
    public void NotProved(string f, string from, string to, string value, string F)
    {
        Assert.Equal("unknown", Check(f, from, to, value, F));
        Assert.Equal("unknown", Check(f, to, from, $"-({value})", F));
    }

    // Such integrals have no value: f grows too fast at 0 or at an end.
    [Theory]
    [InlineData("1/x", "1", "infinity", "0", "ln(x)")]
    [InlineData("1", "0", "infinity", "0", "x")]
    [InlineData("e^x", "0", "infinity", "-1", "e^x")]
    [InlineData("1/sqrt(x)", "1", "infinity", "-2", "2sqrt(x)")]
    [InlineData("1/(x*ln(x))", "2", "infinity", "-ln(ln(2))", "ln(ln(x))")]
    [InlineData("e^(-x)", "-infinity", "infinity", "0", "-e^(-x)")]    // on one side only
    [InlineData("10^(-40)/x", "1", "infinity", "0", "10^(-40)*ln(x)")]
    [InlineData("(x*e^x - e^x)/x^2", "1", "infinity", "-e", "e^x/x")]
    [InlineData("e^x - 1", "0", "infinity", "-1", "e^x - x")]
    [InlineData("1 - e^x/(1 + e^x)^2*0 - 2e^(2x)/(1 + e^(2x))", "0", "infinity", "ln(2)", "x - ln(1 + e^(2x))")]    // x - 2x
    [InlineData("x", "-infinity", "infinity", "0", "x^2/2")]
    [InlineData("x/(1 + x^2)", "-infinity", "infinity", "0", "ln(1 + x^2)/2")]
    [InlineData("1", "-infinity", "infinity", "0", "x")]
    [InlineData("1/x^2", "-infinity", "infinity", "0", "-1/x")]
    [InlineData("1/x^2", "0", "infinity", "0", "-1/x")]
    public void NoValue(string f, string from, string to, string value, string F)
    {
        Assert.Equal("refuted", Check(f, from, to, value, F));
        Assert.Equal("refuted", Check(f, to, from, $"-({value})", F));
    }

    [Theory]
    [InlineData("1/(x*ln(x)*ln(ln(x))^2)", "e^e", "infinity", "1", "-1/ln(ln(x))", "near x = infinity it")]    // it is rounded to a number a little below 0 for 1/x
    [InlineData("cos(x)", "-infinity", "-1", "0", "sin(x)", "near x = -infinity it")]
    [InlineData("1/x^2 + 0*ln(100 - x)", "1", "infinity", "1", "-1/x", "near x = 512/5 it")]
    [InlineData("-1/(1 + (x - 3)^2) - 1/(1 + (x + 4)^2)", "-infinity", "infinity", "0", "arctan(1/(x - 3)) + arctan(1/(x + 4))", "the integral is F(b) - F(a) for each piece of the line, cut at x = -4, 3, with a limit")]
    [InlineData("-1/(1 + (x + 3)^2) - 1/(1 + (x + 4)^2)", "-infinity", "-1", "0", "arctan(1/(x + 3)) + arctan(1/(x + 4))", "the integral is F(b) - F(a) for each piece of the line, cut at x = -4, -3, with a limit")]
    public void Reason(string f, string from, string to, string value, string F, string near) => Assert.StartsWith(near, (string?)Answer(f, from, to, value, F)["reason"]);

    // F has no x in it, so it has a value for h = 0, and f has none.
    [Theory]
    [InlineData("0/(x + 1)", "0", "infinity", "0", "5", "proved")]
    [InlineData("0/(x^2 + 1)", "infinity", "-infinity", "0", "sqrt(2)*pi", "proved")]
    [InlineData("0/(x + 1)", "0", "infinity", "5", "5", "refuted")]
    [InlineData("0/x", "0", "1", "0", "5", "proved")]
    [InlineData("0/(x - 10^30)", "0", "infinity", "0", "5", "proved")]
    [InlineData("0*ln(x - 10)", "0", "infinity", "0", "5", "unknown")]
    [InlineData("0", "0", "infinity", "0", "ln(-1)", "unknown")]
    public void FWithoutX(string f, string from, string to, string value, string F, string status) => Assert.Equal(status, Check(f, from, to, value, F));

    [Fact] public void AnEndIsANumberOrInfinite()
    {
        Assert.Null(default(IntegralEnd));
        Assert.Throws<ArgumentNullException>(() => (IntegralEnd)(Term)null!);
        Assert.Empty(typeof(IntegralEnd).GetConstructors());
        Assert.Equal(((Term?)Pi, 0, "pi"), (((IntegralEnd)Pi).Number, ((IntegralEnd)Pi).Infinite, $"{(IntegralEnd)Pi}"));
        Assert.Equal((null, 1, "infinity"), (IntegralEnd.Infinity.Number, IntegralEnd.Infinity.Infinite, $"{IntegralEnd.Infinity}"));
        Assert.Equal((null, -1, "-infinity"), (IntegralEnd.MinusInfinity.Number, IntegralEnd.MinusInfinity.Infinite, $"{IntegralEnd.MinusInfinity}"));
    }

    // The limit is another number than a careless proof would take. Next to each is that number.
    [Theory]
    [InlineData("1/(1 + x^2)", "0", "infinity", "0", "arctan(x)")]    // 0
    [InlineData("1/(1 + x^2)", "-infinity", "infinity", "0", "arctan(x)")]    // pi/2 on both sides
    [InlineData("1/(1 + x^2)", "0", "infinity", "-pi/2", "arctan(x)")]    // -pi/2
    [InlineData("0", "1", "infinity", "-1", "(x + 1) - x")]    // 0, and it is 1
    [InlineData("0", "1", "infinity", "ln(2)", "ln(2x) - ln(x)")]    // 0, and it is ln 2
    [InlineData("0", "1", "infinity", "-1", "e^x*e^(-x)")]    // 0, and it is 1
    [InlineData("0", "1", "infinity", "-e", "e^(x + 1)*e^(-x)")]    // 0, and it is e
    [InlineData("1/(e^x + 1)", "0", "infinity", "0", "x - ln(2 + 2e^x)")]    // -ln 4, and it is -ln 2
    [InlineData("2x/(1 + x^2) - 2x/(4 + x^2)", "0", "infinity", "0", "ln(1 + x^2) - ln(4 + x^2)")]    // -ln 4, and it is 0
    [InlineData("1/(x^2 + 1)^(3/2)", "-infinity", "0", "-1", "x/sqrt(x^2 + 1)")]    // 1, and it is -1
    public void Refuted(string f, string from, string to, string value, string F) => Assert.Equal("refuted", Check(f, from, to, value, F));

    // The same way to see what is left also helps next to a number: 0/x is 0 for each x but 0, and so is 1/x - 1/x.
    [Theory]
    [InlineData("1", "-1", "1", "2", "x + 0/x")]
    [InlineData("1/(2sqrt(x))", "0", "1", "1", "sqrt(x) + 0/x")]
    [InlineData("1", "-1", "1", "2", "x + 1/x^2 - (1 + x^2*x)/x^2 + (x^3 - x)/x^2 + 1/x")]
    [InlineData("1/x - cos(x)/sin(x)", "0", "1", "-ln(sin(1))", "ln(x) - ln(sin(x))")]
    // e^(1/x) goes to 0 on one side, and to infinity on the other
    [InlineData("e^(1/x)/(x^2*(1 + e^(1/x))^2)", "-1", "1", "1 - 1/(1 + 1/e) + 1/(1 + e)", "1/(1 + e^(1/x))")]
    [InlineData("-e^(1/(x - 2))/((x - 2)^2*(1 + e^(2/(x - 2))))", "0", "3", "-arctan(1/sqrt(e)) + arctan(e) - pi/2", "arctan(e^(1/(x - 2)))")]
    // The place is close to 0 or 3, or 1/x is, and is not that number
    [InlineData("-1/(1 + (x - 1/5000)^2)", "-1", "1", "arctan(5000/4999) + arctan(5000/5001) - pi", "arctan(1/(x - 1/5000))")]
    [InlineData("-1/(1 + (x - 30001/10000)^2)", "4", "2", "pi - arctan(10000/9999) - arctan(10000/10001)", "arctan(1/(x - 30001/10000))")]
    [InlineData("-1/(1 + (x - 10000)^2)", "-infinity", "infinity", "-pi", "arctan(1/(x - 10000))")]
    [InlineData("-1/(1 + (x - 100000000)^2)", "1", "infinity", "arctan(1/99999999) - pi", "arctan(1/(x - 100000000))")]
    [InlineData("1/sqrt(x^2 + 1) - 1/sqrt(x^2 + 1)", "0", "infinity", "0", "sqrt(x^2 + 1) - sqrt(x^2 + 1)")]
    public void WhatCancels(string f, string from, string to, string value, string F) => Assert.Equal("proved", Check(f, from, to, value, F));

    [Theory]
    [InlineData("x/sqrt(x^2 + 1) - 1", "0", "infinity", "-1", "sqrt(x^2 + 1) - x")]    // roots that cancel
    [InlineData("1/(1 + x^2) + e^(-e)*0", "0", "ln(-1)", "pi/2", "arctan(x)")]
    [InlineData("1/(1 + x^2)", "ln(-1)", "infinity", "pi/2", "arctan(x)")]
    public void NotShown(string f, string from, string to, string value, string F) => Assert.Equal("unknown", Check(f, from, to, value, F));

    // ---- a pole at or between the ends

    private static JsonNode None(string f, string from, string to, string? pole, string value = "none")
    {
        var request = new JsonObject { ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value };
        if (pole is not null) request["pole"] = pole;
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;
    }

    [Fact] public void NoIntegral() => Assert.Equal(
        """{"status":"proved","claim":"f = 1/x has no integral from -infinity to infinity, also no improper one, as |f| is at least k/|x - 0| near x = 0 for some k > 0, wherever f has a value"}""",
        None("1/x", "-infinity", "infinity", "0").ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

    // Each also the other way around, and with a number as the value.
    [Theory]
    [InlineData("1/x", "-infinity", "infinity", null)]
    [InlineData("1/x^2", "0", "infinity", null)]
    [InlineData("1/(x + 1)", "-infinity", "-1", null)]
    [InlineData("1/(x - pi)^2", "3", "infinity", "pi")]
    [InlineData("1/(x - pi)", "-infinity", "4", "pi")]
    [InlineData("cos(x)/x", "-infinity", "0", "0")]
    [InlineData("1/(x - 10^30)", "10^30", "infinity", "10^30")]
    public void NoIntegralTo(string f, string from, string to, string? pole)
    {
        Assert.Equal("proved", (string?)None(f, from, to, pole)["status"]);
        Assert.Equal("proved", (string?)None(f, to, from, pole)["status"]);
        if (pole is not null) Assert.Equal("refuted", (string?)None(f, from, to, pole, "0")["status"]);
    }

    // The pole is not between the ends, or both ends are the same, or it is no pole, or f goes to 0 too slowly, which is no pole.
    [Theory]
    [InlineData("1/x", "1", "infinity", "0")]
    [InlineData("1/x", "-infinity", "-1/10^20", "0")]
    [InlineData("1/x", "infinity", "1", "0")]
    [InlineData("1/x", "infinity", "infinity", "0")]
    [InlineData("1/x", "-infinity", "-infinity", "0")]
    [InlineData("sin(x)/x", "0", "infinity", "0")]
    [InlineData("1/x", "1", "infinity", "1")]
    [InlineData("1/x", "1", "infinity", "ln(-1)")]
    public void APoleIsNotShown(string f, string from, string to, string pole) => Assert.IsType<Finding.Unknown>(IntegralWithPoleTest.Pole(f, from, to, pole));

    [Fact] public void InfinityIsNoPole() => Assert.Equal("declined", (string?)None("1/x", "1", "infinity", "infinity")["status"]);

    // ---- a jump and a pole at c. With more than 1024 bits c is rounded for an enclosure, but c - c is still 0. Next to c, the ends are 10^-(n + 50) away from it.

    private static string OneOver10To(int n) => $"1/1{new string('0', n)}";

    [Theory]
    [InlineData("", "-1", 280), InlineData("1/3 + ", "0", 280), InlineData("-", "-1", 280)]
    [InlineData("", "-1", 400), InlineData("1/3 + ", "0", 400), InlineData("-", "-1", 400)]
    public void AtALongNumber(string before, string below, int n)
    {
        var (c, tiny) = ($"({before}{OneOver10To(n)})", OneOver10To(n + 50));
        string f = $"-1/(1 + (x - {c})^2)", F = $"arctan(1/(x - {c}))", f2 = $"-1/(x - {c})^2", F2 = $"1/(x - {c})";
        // F goes from 0 to -pi/2, and from pi/2 to 0.
        Assert.NotEqual("refuted", Check(f, "-infinity", "infinity", "-pi", F));
        Assert.NotEqual("proved", Check(f, "-infinity", "infinity", "0", F));
        Assert.Equal("proved", Check(f, c, "infinity", "-pi/2", F));
        Assert.NotEqual("proved", Check(f, c, "infinity", "pi/2", F));
        // The first end is below the jump, and the second above it.
        Assert.NotEqual("refuted", Check(f, $"{c} - {tiny}", "infinity", $"-pi/2 - arctan({tiny})", F));
        Assert.NotEqual("proved", Check(f, $"{c} - {tiny}", "infinity", $"arctan(1/({tiny}))", F));
        Assert.NotEqual("refuted", Check(f, $"{c} + {tiny}", "infinity", $"-arctan(1/({tiny}))", F));
        Assert.NotEqual("proved", Check(f, $"{c} + {tiny}", "infinity", $"-pi/2 - arctan({tiny})", F));
        // The same for the pole.
        Assert.Equal("unknown", Check(f2, $"{c} - {tiny}", "infinity", $"1/({tiny})", F2));
        Assert.Equal("unknown", Check(f2, below, "infinity", "0", F2));
        Assert.NotEqual("refuted", Check(f2, $"{c} + {tiny}", "infinity", $"-1/({tiny})", F2));
        Assert.Equal("proved", (string?)None(f2, below, "infinity", c)["status"]);
        Assert.Equal("proved", (string?)None(f2, $"{c} - {tiny}", "infinity", c)["status"]);
        Assert.Equal("unknown", (string?)None(f2, $"{c} + {tiny}", "infinity", c)["status"]);
    }

    // ---- sizes with a power of e. x is h here, so 1/x goes to infinity

    private static string? SizeOf(Term t) => new OneSidedLimit(0, 1).SizeOf(t) is { } s ? $"{s.Factor.At(X)}; {s.Power}; {s.LogPower}; {s.Exponent}; {s.Order}" : null;

    [Fact] public void SizesWithAPowerOfE()
    {
        var u = 1 / X;
        var wrong = new List<string>();
        // This is 0, and the kernel does not show it.
        Term hidden0 = Arctan(1) * Arctan(1) - Pi * Pi / 16;
        Assert.Equal(Sign.Unknown, Decide.SignOf(hidden0));
        foreach (var (t, size) in new (Term, string?)[]
        {
            (Exp(u), "1; 0; 0; 1/x; 1"), (Exp(-1 * u), "1; 0; 0; -1/x; -1"), (u * Exp(-1 * u), "1; -1; 0; -1/x; -1"), (X / Exp(u), "1; 1; 0; -1/x; -1"), (Sqrt(4 * Exp(u)), "2; 0; 0; 1/2*(1/x); 1"),
            (Exp(u) * Exp(-1 * u), "1; 0; 0; ; 0"), (Exp(u + 1) / Exp(u), "1*exp(1); 0; 0; ; 0"), (Exp(u) - Exp(u), "0; 1; 0; ; -1"), (Exp(u) + u, "1; 0; 0; 1/x; 1"), (u + Exp(-1 * u), "1; -1; 0; ; 1"), (Exp(-1 * u) + X, "1; 1; 0; ; -1"),
            (Exp(u) + Exp(2 * u), "1; 0; 0; 2*(1/x); 1"), (Exp(2 * u) + Exp(u), "1; 0; 0; 2*(1/x); 1"), (Exp(u) + 3 * Exp(u + 1), "1*(1*exp(-1)) + 3; 0; 0; 1/x + 1; 1"), (Ln(Exp(u) + 1), "1; -1; 0; ; 1"), (Ln(X * Exp(-1 * u)), "-1; -1; 0; ; 1"), (Ln(-1 * Exp(u)), null),
            (Exp(Ln(X) * 3), "0; 0; 0; ; 0"), (Exp(-3 * Ln(X) + 1), null), (X * Exp(Ln(X) * 3), "0; 1; 0; ; -1"), (Exp(new Rational(1, 3) * Ln(Exp(u))), "1; 0; 0; 1/3*(1/x); 1"), (1 - (1 + X * X * X * Exp(-1 * u)), "0; 1; 0; ; -1"), (Sin(X * X * X * Exp(-1 * u)), "0; 0; 0; ; 0"), (Exp(Sqrt(u)), "1; 0; 0; sqrt(1/x); 1"), (Exp(Exp(u)), "1; 0; 0; exp(1/x); 1"), (Exp(-1 * Exp(u)) * Exp(u), "1; 0; 0; -exp(1/x) + 1/x; -1"),
            // As slowly as a power of L
            (Exp(-1 * Sqrt(-1 * Ln(X))), "0; 0; 0; ; 0"), (Exp(-1 * Ln(X) * Ln(X)), "0; 0; 0; ; 0"), (Exp(Sqrt(-1 * Ln(X))), null), (Exp(Ln(X) * Ln(X)), null), (u * Exp(-1 * Ln(X) * Ln(X)), "0; -1; 0; ; 1"), (Exp(u - Sqrt(-1 * Ln(X))) * Exp(-1 * u), null), (Exp(-1 * u - Ln(X) * Ln(X)) * Exp(u) * X, null),
            (Arctan(Exp(u)), "pi/2; 0; 0; ; 0"), (Arctan(-1 * Exp(u)), "(-pi)/2; 0; 0; ; 0"), (Sin(Exp(u)), "0; 0; 1; ; 1"), (Exp(u * hidden0), null), (Exp(u - u), "1; 0; 0; ; 0"), (Exp(u * u - u * u + u), "1; 0; 0; 1/x*(1/x) - 1/x*(1/x) + 1/x; 1"), (hidden0 * Exp(u), "(arctan(1)*arctan(1) - pi*pi/16)*1; 0; 0; 1/x; 1"),
            (u + 1 - u, "1; 0; 0; ; 0"), (u - (u + X), "-1; 1; 0; ; -1"), (Ln(X) - Ln(3 * X), "0 - ln(3); 0; 0; ; 0"), (2 * Ln(X) - Ln(X * X + X * X * X), "0; 0; 0; ; 0"), (Ln(X) / 2 - Ln(Sqrt(5 * X)), "0 - ln(sqrt(5)); 0; 0; ; 0"), (Ln(2 * X) * 3 - 3 * Ln(X), "ln(2)*3 + 0; 0; 0; ; 0"), (Ln(2 * X) / 3 - Ln(X) / 3, "ln(2)/3 + 0; 0; 0; ; 0"), (u - Ln(2 * Exp(u) + 1), "0 - ln(2); 0; 0; ; 0"),
            (u + X - 2 * u, "-1; -1; 0; ; 1"), (Ln(X) - Ln(3 * X) + u - u, "0 - ln(3) + 0 + 0; 0; 0; ; 0"), (Ln(Ln(u)) - Ln(3 * Ln(u)), "0; 0; 1; ; 1"), (u * u + u - u * u, "0; -2; 0; ; 1"), (Sin(u) * Ln(X) - Sin(u) * Ln(X), "0; 1; 0; ; -1")
        })
        {
            var found = SizeOf(t);
            if (found != size) wrong.Add($"{t}: {found}, and not {size}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    // ---- signs next to infinity: a sum is divided by its largest part

    private static bool HasSlope(Term t, Term far) => HasSlope(t, 0, 1, far);
    private static bool HasSlope(Term t, Rational c, int side, Term far)
    {
        var end = Enclosure.Of(far, 64)!.Value;
        return new PartWithoutEnd(new(c, far, side == 1 ? new(c, end.High) : new(end.Low, c), 64, false), new(c, side), far).HasSlope(t);
    }

    [Fact] public void SignsNextToInfinity()
    {
        var u = 1 / X;
        Rational tenth = new(1, 10), half = new(1, 2);
        foreach (var t in new[] { u * u - 2 * u - 5, u * u * u - 9 * u * u + 1, u - Sqrt(u) - 1, u - Exp(half * Ln(u)) - 1, u + Sin(u) - 3, u + 3 * Arctan(u) * Cos(u), u * u - u * Exp(-1 * u), Sqrt(u * u - u) - u / 2, (u - 3) / (u - 2) - half, u - Ln(1 + X), Sqrt(X) - X, 1 - X - 2 * X * X, u - 5 })
        {
            Assert.True(HasSlope(1 / t, tenth), $"{t}");
            Assert.True(HasSlope(Ln(t), tenth), $"{t}");
            Assert.True(HasSlope(1 / (0 - t), tenth), $"{t}");
            Assert.False(HasSlope(Ln(-1 * t), tenth), $"{t}");
        }
        // Each is 0 or has no value for some x up to 1/10. The numbers after them are 1/x for one of those.
        foreach (var t in new[]
        {
            u * u - 12 * u, -12 * u + u * u, u * u - 100 * u + 1, u - 11 + 0 * u, Sin(u) + 1, u * Sin(u), Sqrt(u - 11) + 1, u + Ln(u - 11), u + 1 / (u - 11), u - 4 * Sqrt(u) + 0 * X, // 16
            new Rational(3, 2) - Arctan(u), Arctan(-1 * u) + new Rational(3, 2), // 14.1
            2 - Exp(u - 12), Exp(-1 * u) - new Rational(1, 100_000) // 12.7 and 11.5
        })
            Assert.False(HasSlope(1 / t, tenth), $"{t}");
        // x is not above 0 here, and t is not either.
        Assert.False(HasSlope(Ln(X * (2 + Sin(1 / (X + 1)))), -1, 1, -half));
        Assert.False(HasSlope(Ln(X * (2 + Sin(1 / X))), 0, -1, -tenth));
    }

    [Theory, InlineData(1 << 18), InlineData(1 << 20)]
    public void OnASmallStack(int size)
    {
        var (t, u, v) = (X, X, Exp(X));
        for (var k = 0; k < 20_000; k++) (t, u, v) = (Exp(-1 * X) * t, X - u, Ln(v) + X);
        Finding?[] found = [];
        var thread = new Thread(() => found = [DefiniteIntegral.Is(1, 1, IntegralEnd.Infinity, 1, t), DefiniteIntegral.Is(1, IntegralEnd.MinusInfinity, IntegralEnd.Infinity, 1, u), DefiniteIntegral.Is(v, 1, IntegralEnd.Infinity, 1, X)], size);
        thread.Start();
        thread.Join();
        Assert.All(found, finding => Assert.IsNotType<Finding.Proved>(finding));
        Assert.Equal(3, found.Length);
    }

    // As a tree this has 2^200 parts. If each were asked more than once, this would not end.
    [Fact] public void AsksNotTooOften()
    {
        var (t, u, v) = (1 / X, Exp(1 / X), Ln(X));
        for (var k = 0; k < 200; k++) (t, u, v) = (t + t, u + u, v + v);
        foreach (var w in new[] { t, u, v, t - t, t - v, v - v }) _ = (new OneSidedLimit(0, 1).SizeOf(w), HasSlope(1 / w, 1));
    }
}
