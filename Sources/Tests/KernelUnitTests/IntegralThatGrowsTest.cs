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

/// <summary>Integrals that have no value, as they grow without limit at infinity or at a number.</summary>
public class IntegralThatGrowsTest
{
    private static JsonNode Answer(string f, string from, string to, string? F = null, string value = "none", string? pole = null)
    {
        var request = new JsonObject { ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value };
        if (pole is not null) request["pole"] = pole;
        if (F is not null) request["antiderivative"] = F;
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;
    }
    private static string? Check(string f, string from, string to, string? F = null, string value = "none", string? pole = null) => (string?)Answer(f, from, to, F, value, pole)["status"];

    // This is 0, and the kernel does not show it.
    private static readonly Term Hidden0 = Arctan(1) * Arctan(1) - Pi * Pi / 16;

    private static Finding At(Term f, IntegralEnd from, IntegralEnd to, IntegralEnd place, Term? F = null)
    {
        var finding = IntegralThatGrows.HasNoIntegral(f, [new(from, to, place)], out var where, F);
        if (finding is Finding.Proved) Assert.Same(place, where?.Place);
        return finding;
    }

    [Theory]
    [InlineData("""{"integral_of": "1/x", "from": "1", "to": "infinity", "is": "none"}""",
        """{"status":"proved","claim":"f = 1/x has no integral from 1 to infinity, also no improper one, as |f| is at least k/(|x|*ln|x|) near x = infinity for some k > 0"}""")]
    [InlineData("""{"integral_of": "x^(-3/2)", "from": "0", "to": "1", "is": "none"}""",
        """{"status":"proved","claim":"f = 1/(sqrt(x)*sqrt(x)*sqrt(x)) has no integral from 0 to 1, also no improper one, as |f| is at least k/(h*ln(1/h)) for h = |x - 0| near x = 0, on one side of it, for some k > 0"}""")]
    [InlineData("""{"integral_of": "2 + sin(x)", "from": "0", "to": "infinity", "is": "none", "antiderivative": "2x - cos(x)"}""",
        """{"status":"proved","claim":"f = 2 + sin(x) has no integral from 0 to infinity, also no improper one, as an antiderivative of f goes to infinity or -infinity for x that go to infinity, wherever f has a value"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "1", "to": "infinity", "is": "0", "antiderivative": "ln(x)"}""",
        """{"status":"refuted","reason":"f has no integral, also no improper one, as |f| is at least k/(|x|*ln|x|) near x = infinity for some k > 0","claim":"the integral of 1/x from 1 to infinity is 0. It is meant as an improper integral: a limit at infinity, and at each x where f has no value"}""")]
    [InlineData("""{"integral_of": "1/x^2", "from": "1", "to": "infinity", "is": "none"}""",
        """{"status":"unknown","reason":"it is not shown that the integral grows without limit at an end or at 0, and there may be one. An \"antiderivative\" can help, and so can a point from a to b where f has a pole, such as \"pole\": \"pi/2\"","claim":"f = 1/(x*x) has no integral from 1 to infinity, also no improper one"}""")]
    [InlineData("""{"integral_of": "sin(x)", "from": "0", "to": "infinity", "is": "none", "antiderivative": "-cos(x)"}""",
        """{"status":"unknown","reason":"it is not shown that the integral grows without limit at an end or at 0, and there may be one. What can help is a point from a to b where f has a pole, such as \"pole\": \"pi/2\"","claim":"f = sin(x) has no integral from 0 to infinity, also no improper one"}""")]
    [InlineData("""{"integral_of": "sin(x)^2", "from": "0", "to": "infinity", "is": "none", "antiderivative": "x/2 + sin(2x)/4"}""",
        """{"status":"unknown","reason":"F' = f is not proved for the antiderivative F that was given, as for x = 2 f is larger, and it is not shown that the integral grows without limit at an end or at 0","claim":"f = sin(x)*sin(x) has no integral from 0 to infinity, also no improper one"}""")]
    [InlineData("""{"integral_of": "1", "from": "0", "to": "1", "is": "none", "antiderivative": "1/x + arcsin(1)"}""",
        """{"status":"unknown","reason":"F' = f is not proved for the antiderivative F that was given, and it is not shown that the integral grows without limit at an end or at 0","claim":"f = 1 has no integral from 0 to 1, also no improper one"}""")]
    [InlineData("""{"integral_of": "(2 + sin(1/x))/x^2", "from": "0", "to": "1", "is": "none", "antiderivative": "cos(1/x) - 2/x"}""",
        """{"status":"proved","claim":"f = (2 + sin(1/x))/(x*x) has no integral from 0 to 1, also no improper one, as an antiderivative of f goes to infinity or -infinity for x that go to 0 from one side, wherever f has a value"}""")]
    [InlineData("""{"integral_of": "(2 + sin(1/x))/x^2", "from": "-1", "to": "0", "is": "0", "antiderivative": "cos(1/x) - 2/x"}""",
        """{"status":"refuted","reason":"f has no integral, also no improper one, as an antiderivative of f goes to infinity or -infinity for x that go to 0 from one side, wherever f has a value","claim":"the integral of (2 + sin(1/x))/(x*x) from -1 to 0 is 0. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    [InlineData("""{"integral_of": "sin(x)", "from": "0", "to": "infinity", "is": "none", "pole": "1"}""",
        """{"status":"unknown","reason":"f is read as p/q, and it is not shown that q is 0 at the pole. It is also not shown that the integral grows without limit at this point, at an end or at 0","claim":"f = sin(x) has no integral from 0 to infinity, also no improper one"}""")]
    [InlineData("""{"integral_of": "sin(x)", "from": "0", "to": "infinity", "is": "none", "pole": "1", "antiderivative": "cos(x)"}""",
        """{"status":"unknown","reason":"f is read as p/q, and it is not shown that q is 0 at the pole. It is also not shown that the integral grows without limit at this point, at an end or at 0. F' = f is not proved for the antiderivative F that was given, as for x = 2 f is larger","claim":"f = sin(x) has no integral from 0 to infinity, also no improper one"}""")]
    [InlineData("""{"integral_of": "sin(x)", "from": "0", "to": "infinity", "is": "none", "pole": "-1", "antiderivative": "-cos(x)"}""",
        """{"status":"unknown","reason":"it is not shown that the pole is from a to b, and that a and b differ. It is also not shown that the integral grows without limit at this point, at an end or at 0","claim":"f = sin(x) has no integral from 0 to infinity, also no improper one"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    // ---- no integral, by the size of f. Each also the other way around, and with a value in the place of "none".

    [Theory]
    // at infinity
    [InlineData("1/x", "1", "infinity")]
    [InlineData("1/(1 + x)", "0", "infinity")]
    [InlineData("x/(1 + x^2)", "-infinity", "infinity")]
    [InlineData("2", "0", "infinity")]
    [InlineData("-10^(-40)", "-infinity", "0")]
    [InlineData("1/sqrt(x)", "1", "infinity")]
    [InlineData("x^(-9/10)", "1", "infinity")]
    [InlineData("e^x", "0", "infinity")]
    [InlineData("e^(-x)", "-infinity", "infinity")]
    [InlineData("e^(-x)/x^50", "-infinity", "-1")]
    [InlineData("ln(x)", "1", "infinity")]
    [InlineData("1/(x*ln(x))", "2", "infinity")]
    [InlineData("1/(x*sqrt(ln(x)))", "2", "infinity")]
    [InlineData("1/ln(x)", "2", "infinity")]
    [InlineData("sin(1/x)", "1", "infinity")]
    [InlineData("sqrt(x^2 + 1) + x", "0", "infinity")]
    [InlineData("tanh(x) - 1/2", "0", "infinity")]
    // at a number, on the side that is between the ends
    [InlineData("x^(-3/2)", "0", "1")]
    [InlineData("x^(-11/10)", "0", "1")]
    [InlineData("1/(x*ln(x))", "0", "1/2")]
    [InlineData("ln(x)/x", "0", "1")]
    [InlineData("1/abs(x)", "-1", "1")]
    [InlineData("e^(1/x)", "0", "1")]
    [InlineData("e^(1/x)", "-1", "1")]
    [InlineData("tan(x)^(3/2)", "0", "pi/2")]
    [InlineData("1/(1 - x)^(3/2)", "0", "1")]
    [InlineData("1/sqrt(1 - cos(x))", "0", "1")]
    [InlineData("1/(e^sqrt(x) - 1)^2", "0", "1")]
    // f goes nowhere near x = 5, and has no value at all from -1 to 0
    [InlineData("1/(x - 5) + 1/x", "0", "infinity")]
    [InlineData("1/(x*sqrt(x))", "-1", "1")]
    public void BySize(string f, string from, string to)
    {
        Assert.Equal("proved", Check(f, from, to));
        Assert.Equal("proved", Check(f, to, from));
        Assert.Equal("refuted", Check(f, from, to, value: "0"));
        Assert.Equal("refuted", Check(f, to, from, value: "17", pole: "1"));
    }

    // ---- by F, where f goes up and down. Without F nothing is shown.

    [Theory]
    [InlineData("2 + sin(x)", "0", "infinity", "2x - cos(x)")]
    [InlineData("sin(x)^2", "-infinity", "infinity", "x/2 - sin(2x)/4")]
    [InlineData("-1 - cos(x)", "-infinity", "0", "-x - sin(x)")]
    [InlineData("1/x*(2 + cos(ln(x)))", "1", "infinity", "2ln(x) + sin(ln(x))")]
    [InlineData("(2 + sin(1/x))/x^2", "0", "1", "cos(1/x) - 2/x")]
    public void ByAnAntiderivative(string f, string from, string to, string F)
    {
        Assert.Equal("unknown", Check(f, from, to));
        Assert.Equal("proved", Check(f, from, to, F));
        Assert.Equal("proved", Check(f, to, from, F));
        Assert.Equal("refuted", Check(f, from, to, F, "0"));
        // F' = f is false
        Assert.Equal("unknown", Check(f, from, to, F + " + x/10^40"));
    }

    // ---- at a point that is named

    [Theory]
    [InlineData("abs(x - 2)^(-3/2)", "0", "3", "2")]
    [InlineData("abs(x - pi)^(-1)", "3", "4", "pi")]
    [InlineData("e^(1/(x - 1))", "0", "2", "1")]
    [InlineData("e^(1/(1 - x))", "0", "2", "1")]
    [InlineData("abs(tan(x))", "0", "pi", "pi/2")]
    public void AtAPoint(string f, string from, string to, string point)
    {
        Assert.Equal("proved", Check(f, from, to, pole: point));
        Assert.Equal("proved", Check(f, to, from, pole: point));
        Assert.Equal("refuted", Check(f, from, to, pole: point, value: "0"));
        Assert.Equal("unknown", Check(f, from, to));
        // the point is not between the ends, or beside the right one
        Assert.Equal("unknown", Check(f, from, $"{point} - 1/10", pole: point));
        Assert.Equal("unknown", Check(f, $"{point} + 1/10", $"{point} + 1/5", pole: point));
        Assert.Equal("unknown", Check(f, from, to, pole: $"{point} - 1/10^40"));
        Assert.Equal("unknown", Check(f, point, point, pole: point));
    }

    // The point that is named is the wrong one, and the integral grows at an end.
    [Theory]
    [InlineData("1/x", "1", "infinity", "5")]
    [InlineData("1/sqrt(x)", "1", "infinity", "0")]
    [InlineData("x^(-3/2)", "0", "1", "1")]
    [InlineData("1/abs(x)^(3/2)", "-1", "1", "1/2")]
    public void WrongPoint(string f, string from, string to, string point)
    {
        Assert.Equal("proved", Check(f, from, to, pole: point));
        Assert.Equal("refuted", Check(f, to, from, pole: point, value: "3"));
    }

    // ---- claims that are false, or true and not shown

    [Theory]
    // there is an integral. The size is close to the limit, or f is large on the side that is not between the ends
    [InlineData("1/x^2", "1", "infinity")]
    [InlineData("x^(-11/10)", "1", "infinity")]
    [InlineData("1/(x*ln(x)^2)", "2", "infinity")]
    [InlineData("1/(x*ln(x)^(11/10))", "2", "infinity")]
    [InlineData("e^(-x)*x^50", "0", "infinity")]
    [InlineData("e^(-x)", "0", "infinity")]
    [InlineData("e^x", "-infinity", "0")]
    [InlineData("1/sqrt(x)", "0", "1")]
    [InlineData("x^(-9/10)", "0", "1")]
    [InlineData("1/(x*ln(x)^2)", "0", "1/2")]
    [InlineData("ln(x)", "0", "1")]
    [InlineData("e^(1/x)", "-1", "0")]
    [InlineData("e^(1/x)/x^2", "-infinity", "0")]
    [InlineData("e^(-1/x)", "0", "1")]
    [InlineData("e^(-1/x)/x^2", "0", "infinity")]
    [InlineData("0", "0", "infinity")]
    [InlineData("0*x", "-infinity", "infinity")]
    // what grows cancels
    [InlineData("1/x - 1/(1 + x)", "1", "infinity")]
    [InlineData("1/x - 1/tan(x)", "0", "1")]
    [InlineData("tanh(x) - 1", "0", "infinity")]
    [InlineData("sqrt(x^4 + 1) - x^2", "0", "infinity")]
    [InlineData("1/x - 1/x", "1", "infinity")]
    // it has a limit though f does not go to 0 fast, or f goes up and down
    [InlineData("sin(x)/x", "0", "infinity")]
    [InlineData("sin(x)", "0", "infinity")]
    [InlineData("cos(x^2)", "0", "infinity")]
    [InlineData("x*cos(x^4)", "0", "infinity")]
    [InlineData("sin(1/x)", "0", "1")]
    // the ends are the same, or not beside the place
    [InlineData("2", "infinity", "infinity")]
    [InlineData("2", "-infinity", "-infinity")]
    [InlineData("1/x^2", "0", "0")]
    [InlineData("1/x^2", "1", "2")]
    [InlineData("2", "0", "10^50")]
    // an end has no value
    [InlineData("2", "ln(-1)", "infinity")]
    [InlineData("2", "infinity", "ln(-1)")]
    [InlineData("1/x^2", "0", "ln(-1)")]
    // f grows at a place that is not named
    [InlineData("abs(x - 1/3)^(-3/2)", "0", "1")]
    // true, and not shown
    [InlineData("1/(x*ln(x)*ln(ln(x)))", "3", "infinity")]
    [InlineData("abs(sin(x))", "0", "infinity")]
    // an exponent that grows as slowly as a power of ln(x) gives no size. The first has an integral
    [InlineData("e^sqrt(-ln(x))", "0", "1")]
    [InlineData("e^(-sqrt(-ln(x)))/x^2", "0", "1")]
    public void NotProved(string f, string from, string to)
    {
        Assert.Equal("unknown", Check(f, from, to));
        Assert.Equal("unknown", Check(f, to, from));
    }

    // A coefficient is 0, and that is not shown. So the sign of the largest part is not known, and there is an integral. For sqrt(3) arctan(sqrt(3)) it is shown.
    [Theory]
    [InlineData("(sqrt(3)*arctan(sqrt(3)) - pi/sqrt(3))/x", "1", "infinity", "0", null)]
    [InlineData("1/(1 + x^2) + (sqrt(3)*arctan(sqrt(3)) - pi/sqrt(3))", "0", "infinity", "pi/2", "arctan(x) + (sqrt(3)*arctan(sqrt(3)) - pi/sqrt(3))*x")]
    [InlineData("(arctan(1)^2 - pi^2/16)/x", "1", "infinity", "0", null)]
    [InlineData("(arctan(1)^2 - pi^2/16)/x^2", "0", "1", "0", null)]
    [InlineData("1/(1 + x^2) + (arctan(1)^2 - pi^2/16)", "0", "infinity", "pi/2", "arctan(x) + (arctan(1)^2 - pi^2/16)*x")]
    [InlineData("2x + (arctan(1)^2 - pi^2/16)/x^2", "0", "1", "1", "x^2 - (arctan(1)^2 - pi^2/16)/x")]
    public void NumberThatIs0(string f, string from, string to, string value, string? F)
    {
        Assert.Equal(Sign.Unknown, Decide.SignOf(Hidden0));
        Assert.Equal("unknown", Check(f, from, to, F));
        Assert.Equal("unknown", Check(f, to, from, F));
        Assert.NotEqual("refuted", Check(f, from, to, F, value));
    }

    // F is no antiderivative, or does not grow, or grows somewhere else.
    [Theory]
    [InlineData("sin(x)", "0", "infinity", "-cos(x)")]
    [InlineData("sin(x)", "0", "infinity", "x - cos(x)")]
    [InlineData("x*cos(x)", "0", "infinity", "x*sin(x) + cos(x)")]    // up and down, and more and more
    [InlineData("1/(1 + x^2)", "0", "infinity", "arctan(x)")]
    [InlineData("1/x^2", "1", "infinity", "-1/x")]
    [InlineData("2 + sin(x)", "0", "100", "2x - cos(x)")]
    [InlineData("2 + sin(x)", "infinity", "infinity", "2x - cos(x)")]
    [InlineData("(2 + sin(1/x))/x^2", "0", "0", "cos(1/x) - 2/x")]
    [InlineData("(2 + sin(1/x))/x^2", "1", "2", "cos(1/x) - 2/x")]
    [InlineData("(2 + sin(1/x))/x^2", "1", "infinity", "cos(1/x) - 2/x")]
    [InlineData("e^x*(3 + sin(x))", "0", "infinity", "3e^x + e^x*(sin(x) - cos(x))/2")]    // true, and not shown
    public void NotProvedByAnAntiderivative(string f, string from, string to, string F) => Assert.Equal("unknown", Check(f, from, to, F));

    // For x above 0 each F is 1/x plus a number, and goes to infinity. But F' has no value there, as a root is that of 0. So F' = f says nothing about f above 0.
    // A root of 0 has no size, so these F have none. That is what refuses them today.
    [Fact] public void TheDerivativeNeedsAValue()
    {
        Term[] others = [Sqrt(Sqrt(X * X) - X), Sqrt((X - X) * (X - X)), Sqrt(0), Arctan(1 / (1 + Sqrt(1 - X / X))), Sqrt(1 - X / Sqrt(X * X))];
        foreach (var t in others)
            Assert.Equal(new Finding.Unknown("at no place that is shown to be from a to b it is shown that F goes to infinity or to -infinity"), At(1, 0, 1, 0, 1 / X + t));
    }

    [Fact] public void Sides()
    {
        var (minus, plus, zero, none) = (IntegralEnd.MinusInfinity, IntegralEnd.Infinity, Hidden0, Ln(-1));
        Assert.Equal(Sign.Unknown, Decide.SignOf(Hidden0));
        Check([1], 0, 1, 0);
        Check([-1], 0, 1, 1);
        Check([-1, 1], 0, 1, 1 / Pi);
        Check([-1, 1], minus, plus, Pi);
        Check([1], 2, plus, 2);
        Check([1], 2, plus, plus);
        Check([1], minus, 2, minus);
        Check([], 0, 1, 2);
        Check([], 0, 1, -1);
        Check([], 1, 1, 1);
        Check([], 0, 1, plus);
        Check([], minus, 1, plus);
        Check([], plus, plus, plus);
        // it is not shown that the third number is 0
        Check([], zero, 1, 0);
        Check([], 0, 1, zero);
        // no value
        Check([], none, 1, 1);
        Check([], none, plus, plus);
        Check([], minus, plus, none);

        static void Check(int[] sides, IntegralEnd from, IntegralEnd to, IntegralEnd place)
        {
            Assert.Equal(sides, new IntegralPlace(from, to, place).Sides.Order());
            Assert.Equal(sides, new IntegralPlace(to, from, place).Sides.Order());
        }
    }

    [Fact] public void ThePlace()
    {
        var (none, f) = (Ln(-1), 1 / (Sqrt(X * X) * Sqrt(Sqrt(X * X))));
        var notShown = new Finding.Unknown("at no place that is shown to be from a to b it is shown that |f| is large enough");
        Assert.IsType<Finding.Proved>(At(f, IntegralEnd.MinusInfinity, IntegralEnd.Infinity, 0));
        Assert.Equal(notShown, At(f, 1, 2, 0));
        Assert.Equal(notShown, At(f, 0, 0, 0));
        Assert.Equal(notShown, At(f, 0, none, 0));
        // no value at the place
        Assert.Equal(notShown, At(1 / (X - none), IntegralEnd.MinusInfinity, IntegralEnd.Infinity, none));
        // the start is 0, and that is not shown
        Assert.Equal(notShown, At(f, Hidden0, 1, 0));
    }

    // It is proved that there is an integral. So it can not be proved that there is none, also not with this F.
    [Theory]
    [InlineData("1/x^2", "1", "infinity", "1", "-1/x")]
    [InlineData("e^(-x)", "0", "infinity", "1", "-e^(-x)")]
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x")]
    [InlineData("1/(x*ln(x)^2)", "2", "infinity", "1/ln(2)", "-1/ln(x)")]
    [InlineData("1/sqrt(x)", "0", "1", "2", "2sqrt(x)")]
    [InlineData("x^(-2/3)", "0", "1", "3", "3x^(1/3)")]
    public void HasAnIntegral(string f, string from, string to, string value, string F)
    {
        Assert.Equal("proved", Check(f, from, to, F, value));
        Assert.Equal("unknown", Check(f, from, to, F));
        Assert.Contains("the integral is F(b) - F(a)", (string?)Answer(f, from, to, F, value + " + 1")["reason"]);
    }

    [Fact] public void AtAnInfinityThatIsNoEnd()
    {
        Assert.IsType<Finding.Unknown>(At(1, 0, 1, IntegralEnd.Infinity));
        Assert.IsType<Finding.Unknown>(At(1, 0, IntegralEnd.MinusInfinity, IntegralEnd.Infinity));
        Assert.IsType<Finding.Proved>(At(1, 0, IntegralEnd.MinusInfinity, IntegralEnd.MinusInfinity));
    }

    // As trees these have 2^200 parts.
    [Fact] public void ManyParts()
    {
        var (t, u) = (1 / X, X);
        for (var k = 0; k < 200; k++) (t, u) = (t * t, u + u);
        Assert.IsType<Finding.Proved>(At(t, 0, 1, 0));
        Assert.IsType<Finding.Unknown>(At(t, 1, IntegralEnd.Infinity, IntegralEnd.Infinity));
        Assert.IsType<Finding.Proved>(At(u, 1, IntegralEnd.Infinity, IntegralEnd.Infinity));
        Term deep = X;
        for (var k = 0; k < 100_000; k++) deep += 1;
        Assert.IsType<Finding.Unknown>(At(deep, 0, IntegralEnd.Infinity, IntegralEnd.Infinity));
        Assert.IsType<Finding.Unknown>(At(deep, 0, 1, 0, deep));
    }
}
