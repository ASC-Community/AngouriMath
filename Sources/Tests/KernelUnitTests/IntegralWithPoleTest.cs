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

public class IntegralWithPoleTest
{
    private static JsonNode Answer(string f, string from, string to, string? pole, string value = "none", string? F = null)
    {
        var request = new JsonObject { ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value };
        if (pole is not null) request["pole"] = pole;
        if (F is not null) request["antiderivative"] = F;
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;
    }
    private static string? Check(string f, string from, string to, string? pole, string value = "none", string? F = null) => (string?)Answer(f, from, to, pole, value, F)["status"];
    // Only the theorem about a pole. IntegralThatGrows would show more.
    internal static Finding Pole(string f, string from, string to, string pole)
    {
        return IntegralWithPole.HasNoIntegral(Read(f), new(End(from), End(to), Read(pole)));

        static IntegralEnd End(string text) => text switch { "infinity" => IntegralEnd.Infinity, "-infinity" => IntegralEnd.MinusInfinity, _ => Read(text) };
        static Term Read(string text) => new Reader<CountedTerm>(text, new TermArithmetic(withX: true)).Read().Term;
    }
    private static string? Reason(string f, string from, string to, string pole) => (Pole(f, from, to, pole) as Finding.Unknown)?.Reason;

    // ---- whole requests

    [Theory]
    [InlineData("""{"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": "0"}""",
        """{"status":"proved","claim":"f = 1/x has no integral from -1 to 1, also no improper one, as |f| is at least k/|x - 0| near x = 0 for some k > 0, wherever f has a value"}""")]
    [InlineData("""{"integral_of": "tan(x)", "from": "0", "to": "2", "is": "none", "pole": "pi/2"}""",
        """{"status":"proved","claim":"f = sin(x)/cos(x) has no integral from 0 to 2, also no improper one, as |f| is at least k/|x - pi/2| near x = pi/2 for some k > 0, wherever f has a value"}""")]
    [InlineData("""{"integral_of": "x^(1/3)/(x - 1)", "from": "0", "to": "2", "is": "none", "pole": "1"}""",
        """{"status":"proved","claim":"f = exp(1/3*ln(x))/(x - 1) has no integral from 0 to 2, also no improper one, as |f| is at least k/|x - 1| near x = 1 for some k > 0, wherever f has a value. Here a^b is exp(b*ln(a)) where b is not a whole number that is written out, so a has to be above 0"}""")]
    [InlineData("""{"integral_of": "1/sqrt(x)", "from": "0", "to": "1", "is": "none", "pole": "0"}""",
        """{"status":"unknown","reason":"f is read as p/q, and it is not shown that p and the derivative of q have a value at the pole. It is also not shown that the integral grows without limit at this point, at an end or at 0","claim":"f = 1/sqrt(x) has no integral from 0 to 1, also no improper one"}""")]
    [InlineData("""{"integral_of": "x^(1/3)", "from": "0", "to": "1", "is": "none"}""",
        """{"status":"unknown","reason":"it is not shown that the integral grows without limit at an end or at 0, and there may be one. An \"antiderivative\" can help, and so can a point from a to b where f has a pole, such as \"pole\": \"pi/2\"","claim":"f = exp(1/3*ln(x)) has no integral from 0 to 1, also no improper one. Here a^b is exp(b*ln(a)) where b is not a whole number that is written out, so a has to be above 0"}""")]
    [InlineData("""{"integral_of": "1/(x - 1/2)", "from": "0", "to": "1", "is": "none"}""",
        """{"status":"unknown","reason":"it is not shown that the integral grows without limit at an end or at 0, and there may be one. An \"antiderivative\" can help, and so can a point from a to b where f has a pole, such as \"pole\": \"pi/2\"","claim":"f = 1/(x - 1/2) has no integral from 0 to 1, also no improper one"}""")]
    [InlineData("""{"integral_of": "1/x^2", "from": "-1", "to": "1", "is": "-2", "pole": "0", "antiderivative": "-1/x"}""",
        """{"status":"refuted","reason":"f has no integral, also no improper one, as |f| is at least k/|x - 0| near x = 0 for some k > 0, wherever f has a value","claim":"the integral of 1/(x*x) from -1 to 1 is -2. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    [Theory]
    [InlineData("""{"integral_of": "1/x", "from": "-1", "to": "1", "is": "None", "pole": "0"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "-1", "to": "1", "pole": "0"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": null}""")]
    [InlineData("""{"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": "x"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": "none"}""")]
    [InlineData("""{"integral_of": "1/x", "from": "none", "to": "1", "is": "none", "pole": "0"}""")]
    [InlineData("""{"antiderivative": "1/x", "of": "-1/x^2", "for_all": "x", "pole": "0"}""")]
    public void NotRead(string request) => Assert.Equal("declined", (string?)JsonNode.Parse(Claims.Check(request))!["status"]);

    // ---- true claims. Each also with the ends the other way around, with the pole as an end, and with a value; and no longer with a point beside the pole, or with the pole outside

    [Theory]
    [InlineData("1/x", "-1", "1", "0")]
    [InlineData("-5/x", "-1", "10^30", "0")]
    [InlineData("x^(-2)", "-1", "1", "0")]
    [InlineData("1/(x - 10^(-30))", "0", "1", "10^(-30)")]
    [InlineData("1/(x^2 - 2)", "1", "e", "sqrt(2)")]
    [InlineData("1/(x^2 - 2x*sqrt(2) + 2)", "1", "e", "sqrt(2)")]    // q' is 0 there too
    [InlineData("1/x^20", "-1", "1", "0")]
    [InlineData("sec(x)^2", "0", "pi", "pi/2")]
    [InlineData("1/(1 - sin(x))", "0", "pi", "pi/2")]
    [InlineData("1/ln(x)", "1/2", "2", "1")]
    [InlineData("1/(e^x - 2)", "0", "1", "ln(2)")]
    [InlineData("coth(x)", "-1", "1", "0")]
    [InlineData("1/arctan(x - pi)", "3", "4", "pi")]
    // a sum, and a factor that is not 0
    [InlineData("x + 1/x", "-1", "1", "0")]
    [InlineData("1/x + ln(x + 2)", "-1", "1", "0")]
    [InlineData("1/(x*(x - 1))", "-1", "1/2", "0")]
    [InlineData("1/(x - 1) - 1/x", "-1", "1/2", "0")]
    [InlineData("e^x*cos(x)/x/(2 + x)", "-1", "1", "0")]
    [InlineData("1/(1/x + 1)", "-3", "-1/2", "-1")]
    // p is 0 too, to a lower order
    [InlineData("x/x^2", "-1", "1", "0")]
    [InlineData("sin(x)/x^2", "-1", "1", "0")]
    [InlineData("1/x + 1/x^2", "-1", "1", "0")]
    [InlineData("1/x + cos(x)/x", "-1", "1", "0")]
    [InlineData("(1 - cos(x))/x^3", "-1", "1", "0")]
    [InlineData("(x - sin(x))/x^4", "-1", "1", "0")]
    [InlineData("(x - 1)/(x^2 - 1)^2", "0", "2", "1")]
    [InlineData("x^5/x^6", "-1", "1", "0")]
    // f has no value for infinitely many x
    [InlineData("1/(x - x)", "-1", "1", "0")]
    [InlineData("1/x + 1/(x - x)", "-1", "1", "0")]
    public void Proved(string f, string from, string to, string pole)
    {
        Assert.Equal("proved", Check(f, from, to, pole));
        Assert.Equal("proved", Check(f, to, from, pole));
        Assert.IsType<Finding.Proved>(Pole(f, from, to, pole));
        Assert.IsType<Finding.Proved>(Pole(f, to, from, pole));
        Assert.Equal("proved", Check(f, pole, to, pole));
        Assert.Equal("proved", Check(f, from, pole, pole));
        Assert.Equal("proved", Check(f, pole, to, null));    // the ends are tried without being named
        Assert.Equal("proved", Check(f, from, pole, null));
        Assert.Equal("refuted", Check(f, from, to, pole, "0"));
        Assert.Equal("refuted", Check(f, from, to, pole, "17"));
        Assert.Equal("unknown", Check(f, pole, pole, pole));
        Assert.IsType<Finding.Unknown>(Pole(f, $"{pole} + 10^(-40)", to, pole));
        Assert.IsType<Finding.Unknown>(Pole(f, from, $"{pole} - 10^(-40)", pole));
        Assert.IsType<Finding.Unknown>(Pole(f, to, $"{pole} + 10^(-40)", pole));
        if (f.Contains("- x")) return;
        Assert.Equal("unknown", Check(f, $"{pole} + 10^(-40)", to, pole));
        Assert.Equal("unknown", Check(f, from, $"{pole} - 10^(-40)", pole));
        Assert.IsType<Finding.Unknown>(Pole(f, from, to, $"{pole} + 10^(-40)"));
        Assert.IsType<Finding.Unknown>(Pole(f, from, to, $"{pole} - 10^(-40)"));
    }

    // Next to an end that is the pole, f has to have a value on one side only.
    [Theory]
    [InlineData("cos(sqrt(x))/x", "0", "1", "0")]
    [InlineData("cos(sqrt(-x))/x", "-1", "0", "0")]
    public void OnOneSide(string f, string from, string to, string pole) => Assert.IsType<Finding.Proved>(Pole(f, from, to, pole));

    // Zero is tried too, if no pole is named.
    [Fact] public void TriesZero()
    {
        Assert.Equal("proved", Check("1/x", "-1", "2", null));
        Assert.Equal("unknown", Check("1/x", "1", "2", null));
        Assert.Equal("unknown", Check("x", "-1", "2", null));
    }

    // ---- claims that are false, or true and not shown

    [Theory]
    // there is an integral
    [InlineData("1/sqrt(x)", "0", "1", "0")]
    [InlineData("1/sqrt(abs(x))", "-1", "1", "0")]
    [InlineData("x^(-1/3)", "0", "1", "0")]
    [InlineData("sqrt(x)/x", "0", "1", "0")]
    [InlineData("1/(sqrt(x)*(1 + x))", "0", "1", "0")]
    [InlineData("1/sqrt(1 - x^2)", "-1", "1", "1")]
    [InlineData("ln(x)", "0", "1", "0")]
    [InlineData("1/ln(x)", "0", "1/2", "0")]    // 1/ln(x) goes to 0
    [InlineData("1/ln(x)", "0", "2", "0")]    // it has a pole, but not there
    [InlineData("ln(x)/sqrt(x)", "0", "1", "0")]
    [InlineData("arctan(1/x)", "-1", "1", "0")]
    [InlineData("e^(-1/x^2)", "-1", "1", "0")]
    [InlineData("x", "-1", "1", "0")]
    [InlineData("0", "-1", "1", "0")]
    // f has no value at one x, and there is no pole
    [InlineData("sin(x)/x", "-1", "1", "0")]
    [InlineData("0/x", "-1", "1", "0")]
    [InlineData("x/x", "-1", "1", "0")]
    [InlineData("x^2/x^2", "-1", "1", "0")]
    [InlineData("(x^2 - 1)/(x - 1)", "0", "2", "1")]
    [InlineData("(1 - cos(x))/x^2", "-1", "1", "0")]
    [InlineData("(x - sin(x))/x^3", "-1", "1", "0")]
    [InlineData("1/x - 1/x", "-1", "1", "0")]
    [InlineData("1/x - cos(x)/x", "-1", "1", "0")]
    [InlineData("1/sin(x) - 1/x", "-1", "1", "0")]
    [InlineData("cot(x) - 1/x", "-1", "1", "0")]
    [InlineData("1/(1/x)", "-1", "1", "0")]
    [InlineData("1/(1/x*x)", "-1", "1", "0")]
    [InlineData("1/(x*(1/x))", "-1", "1", "0")]
    [InlineData("1/(x/x)", "-1", "1", "0")]
    [InlineData("tan(x)*cos(x)", "0", "2", "pi/2")]
    // large there, but no pole
    [InlineData("1/(x^2 + 10^(-40))", "-1", "1", "0")]
    [InlineData("1/(x + 10^(-40))", "0", "1", "0")]
    [InlineData("1/(1 + 10^(-40) - sin(x))", "0", "pi", "pi/2")]
    // the pole is somewhere else
    [InlineData("1/x", "1", "2", "0")]
    [InlineData("1/x", "-2", "-1", "0")]
    [InlineData("tan(x)", "0", "3/2", "pi/2")]
    [InlineData("tan(x)", "0", "2", "0")]
    [InlineData("1/(x - sqrt(2) - 10^(-99)*10^(-99)*10^(-99)*10^(-99))", "1", "2", "sqrt(2)")]    // 10^(-396) beside it
    // a number has no value
    [InlineData("1/x", "ln(-1)", "1", "0")]
    [InlineData("1/x", "-1", "ln(-1)", "0")]
    [InlineData("1/(x - 1/2)", "0", "1", "1/2 + 0*ln(0)")]
    public void NotProved(string f, string from, string to, string pole)
    {
        Assert.Equal("unknown", Check(f, from, to, pole));
        Assert.Equal("unknown", Check(f, to, from, pole));
        Assert.NotEqual("proved", Check(f, from, to, null));
    }

    [Theory]
    [InlineData("x^(-3/2)", "0", "1", "0")]
    [InlineData("1/(x*sqrt(x))", "0", "1", "0")]    // q' has no value at 0
    [InlineData("1/abs(x)", "-1", "1", "0")]
    [InlineData("ln(x)/x", "0", "1", "0")]    // p has none
    [InlineData("1/(x*ln(x))", "0", "1/2", "0")]
    [InlineData("e^(1/x)", "0", "1", "0")]
    [InlineData("cos(sqrt(x - sqrt(2)))/(x - sqrt(2))", "sqrt(2)", "2", "sqrt(2)")]    // a root of 0, and sqrt(2) is not exact
    [InlineData("x^20/x^21", "-1", "1", "0")]
    [InlineData("1/(x + arctan(1)^2 - pi^2/16)", "-1", "1", "0")]    // q is 0 there, and that is not shown
    [InlineData("1/(x - 1)", "1 + arctan(1)^2 - pi^2/16", "2", "1")]    // the pole is at the end, and that is not shown
    public void TooHard(string f, string from, string to, string pole)
    {
        Assert.Equal(Sign.Unknown, Decide.SignOf(Arctan(1) * Arctan(1) - Pi * Pi / 16));
        Assert.IsType<Finding.Unknown>(Pole(f, from, to, pole));
    }

    // It is proved that there is an integral. So it can not be proved that there is none.
    [Theory]
    [InlineData("1/sqrt(x)", "0", "1", "0", "2", "2sqrt(x)")]
    [InlineData("x/x", "-1", "1", "0", "2", "x")]
    [InlineData("1/sqrt(1 - x^2)", "0", "1", "1", "pi/2", "arcsin(x)")]
    public void HasAnIntegral(string f, string from, string to, string pole, string value, string F)
    {
        Assert.Equal("proved", Check(f, from, to, pole, value, F));
        Assert.Equal("unknown", Check(f, from, to, pole));
        Assert.Contains("the integral is F(b) - F(a)", (string?)Answer(f, from, to, pole, value + " + 1", F)["reason"]);
    }

    // A value for an integral over a pole is refuted. The ends and 0 are tried without being named, and if the point that is named is no pole.
    [Fact] public void WithAValue()
    {
        Assert.Equal("refuted", Check("1/x", "-1", "1", "0", "0", "ln(abs(x))"));
        Assert.Equal("refuted", Check("1/x", "-1", "1", null, "0", "ln(abs(x))"));
        Assert.Equal("refuted", Check("1/x", "-1", "1", "1", "0", "ln(abs(x))"));
        Assert.Equal("refuted", Check("1/x", "-1", "1", "10^(-40)", "0", "ln(abs(x))"));
        Assert.Equal("unknown", Check("1/(x - 1/2)", "0", "1", null, "0", "ln(abs(x - 1/2))"));
        Assert.Equal("refuted", Check("1/(x - 1/2)", "0", "1", "1/2", "0", "ln(abs(x - 1/2))"));
        Assert.Equal("proved", Check("1/x", "1", "e", "0", "1", "ln(x)"));
    }

    [Fact] public void SaysWhatIsNotShown()
    {
        Assert.Equal("it is not shown that the pole is from a to b, and that a and b differ", Reason("1/x", "1", "2", "0"));
        Assert.Equal("f is read as p/q, and it is not shown that q is 0 at the pole", Reason("1/x", "1", "2", "3/2"));
        Assert.Equal("f is read as p/q, and it is not shown that q is 0 at the pole to a higher order than p", Reason("sin(x)/x", "0", "2", "0"));
        Assert.Equal("f is read as p/q, and both are 0 to a high order at the pole, or have too many parts", Reason("x^20/x^21", "0", "2", "0"));
    }

    // ---- limits

    [Fact] public void ManyParts()
    {
        // As trees these have 2^200 parts. The last one is about sin(x)/x.
        var (t, u, v) = (1 / X, X, Sin(X) / X);
        for (var k = 0; k < 200; k++) (t, u, v) = (t * t, u + u, v * v);
        Assert.IsType<Finding.Proved>(IntegralWithPole.HasNoIntegral(t, new(-1, 1, 0)));
        Assert.IsType<Finding.Proved>(IntegralWithPole.HasNoIntegral(1 / u, new(-1, 1, 0)));
        Assert.IsType<Finding.Unknown>(IntegralWithPole.HasNoIntegral(v, new(-1, 1, 0)));
        Term deep = X;
        for (var k = 0; k < 100_000; k++) deep += 1;
        Assert.IsType<Finding.Unknown>(IntegralWithPole.HasNoIntegral(1 / deep, new(-1, 1, 0)));
    }

    // Each question to the algebra can take a second. The second claim is as true as the first, but with the work that is allowed it is not even shown that q is 0.
    [Fact] public void LimitOnTheWork()
    {
        Assert.Null(Reason(2));
        Assert.Equal("f is read as p/q, and it is not shown that q is 0 at the pole", Reason(9));

        static string? Reason(int n)
        {
            var f = string.Join(" + ", Enumerable.Range(1, n).Select(k => $"1/(x + e^({k}*x))"));
            return IntegralWithPoleTest.Reason($"({f} - ({f.Replace("x", "(arctan(7) + sqrt(5))")}))/(x - (arctan(7) + sqrt(5)))^2", "0", "9", "arctan(7) + sqrt(5)");
        }
    }
}
