//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Diagnostics;
using System.Numerics;
using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

public class DefiniteIntegralTest
{
    private static JsonNode Answer(string f, string from, string to, string value, string? F)
    {
        var request = new JsonObject { ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value };
        if (F is not null) request["antiderivative"] = F;
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;
    }
    private static string? Check(string f, string from, string to, string value, string? F) => (string?)Answer(f, from, to, value, F)["status"];
    private static string? Reason(string f, string from, string to, string value, string? F) => (string?)Answer(f, from, to, value, F)["reason"];

    // ---- whole requests

    [Theory]
    [InlineData("""{"integral_of": "sin(x)^2", "from": "0", "to": "pi", "is": "pi/2", "antiderivative": "x/2 - sin(2x)/4"}""",
        """{"status":"proved","claim":"the integral of sin(x)*sin(x) from 0 to pi is pi/2"}""")]
    [InlineData("""{"integral_of": "sin(x)^2", "from": "0", "to": "pi", "is": "pi/3", "antiderivative": "x/2 - sin(2x)/4"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a), and that is larger","claim":"the integral of sin(x)*sin(x) from 0 to pi is pi/3"}""")]
    [InlineData("""{"integral_of": "sin(x)^2", "from": "0", "to": "pi", "is": "2", "antiderivative": "x/2 - sin(2x)/4"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a), and that is smaller","claim":"the integral of sin(x)*sin(x) from 0 to pi is 2"}""")]
    [InlineData("""{"integral_of": "sin(x)^2", "from": "0", "to": "pi", "is": "pi/3"}""",
        """{"status":"refuted","reason":"the integral is larger, by the bounds of f","claim":"the integral of sin(x)*sin(x) from 0 to pi is pi/3"}""")]
    [InlineData("""{"integral_of": "sin(x)^2", "from": "0", "to": "pi", "is": "2"}""",
        """{"status":"refuted","reason":"the integral is smaller, by the bounds of f","claim":"the integral of sin(x)*sin(x) from 0 to pi is 2"}""")]
    [InlineData("""{"integral_of": "sin(x)^2", "from": "0", "to": "pi", "is": "pi/2"}""",
        """{"status":"unknown","reason":"without an antiderivative this can only be refuted","claim":"the integral of sin(x)*sin(x) from 0 to pi is pi/2"}""")]
    [InlineData("""{"integral_of": "1/x^2", "from": "-1", "to": "1", "is": "-2", "antiderivative": "-1/x"}""",
        """{"status":"unknown","reason":"near x = 0 it is not shown that F, F' and f have a value","claim":"the integral of 1/(x*x) from -1 to 1 is -2"}""")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "antiderivative": "x^2"}""",
        """{"status":"unknown","reason":"F' = f is false for the antiderivative F that was given: for x = 2 F' is larger","claim":"the integral of x from 0 to 1 is 1/2"}""")]
    [InlineData("""{"integral_of": "sqrt((e^x)^2)", "from": "0", "to": "1", "is": "e - 1", "antiderivative": "e^x"}""",
        """{"status":"unknown","reason":"F' = f is not proved for the antiderivative F that was given: no x was found for which they differ, and it is not proved that there is none","claim":"the integral of sqrt(exp(2*x)) from 0 to 1 is exp(1) - 1"}""")]
    [InlineData("""{"integral_of": "x^(1/3)", "from": "1", "to": "8", "is": "0"}""",
        """{"status":"refuted","reason":"the integral is larger, by the bounds of f","claim":"the integral of exp(1/3*ln(x)) from 1 to 8 is 0. Here a^b is exp(b*ln(a)) where b is not a whole number that is written out, so a has to be above 0"}""")]
    [InlineData("""{"integral_of": "0", "from": "ln(-1)", "to": "1", "is": "0", "antiderivative": "7"}""",
        """{"status":"unknown","reason":"it is not shown that both ends have a value","claim":"the integral of 0 from ln(-1) to 1 is 0"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    [Theory]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1"}""")]
    [InlineData("""{"integral_of": "x", "to": "1", "is": "1/2"}""")]
    [InlineData("""{"integral_of": "x", "from": "0", "is": "1/2"}""")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "x", "is": "1/2"}""")]
    [InlineData("""{"integral_of": "x", "from": "x", "to": "1", "is": "1/2"}""")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "x"}""")]
    [InlineData("""{"integral_of": "t", "from": "0", "to": "1", "is": "1/2"}""")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "for_all": "x"}""")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "antiderivative": null}""")]
    [InlineData("""{"integral_of": "x", "from": "0", "to": "1", "is": "1/2", "antiderivative": "x^2/2", "of": "x"}""")]
    public void NotRead(string request) => Assert.Equal("declined", (string?)JsonNode.Parse(Claims.Check(request))!["status"]);

    [Fact] public void TooManyFunctions()
        => Assert.Contains("too long", Reason("+".Repeated(26, k => $"sin({k}x)"), "0", "+".Repeated(26, k => $"sin({k})"), "1", null));

    // ---- true claims. Each also with the ends the other way around, with F + 1, with something small added to V, and with a far too large V and no F

    [Theory]
    [InlineData("x", "0", "1", "1/2", "x^2/2")]
    [InlineData("x", "3", "1", "-4", "x^2/2")]
    [InlineData("x^3", "-2", "2", "0", "x^4/4")]
    [InlineData("7", "-1", "sqrt(2)", "7sqrt(2) + 7", "7x")]
    [InlineData("0", "0", "1", "0", "5")]
    [InlineData("1/x", "1", "e", "1", "ln(x)")]
    [InlineData("1/x", "-e", "-1", "-1", "ln(-x)")]
    [InlineData("1/x", "-2", "-1", "-ln(2)", "ln(abs(x))")]
    [InlineData("1/x", "1", "10^30", "30ln(10)", "ln(x)")]
    [InlineData("1/x^2", "10^(-30)", "1", "10^30 - 1", "-1/x")]
    [InlineData("1/(x + 10^(-30))^2", "0", "1", "10^30 - 1/(1 + 10^(-30))", "-1/(x + 10^(-30))")]
    [InlineData("ln(x)", "1", "e", "1", "x*ln(x) - x")]
    [InlineData("ln(x)/x", "1", "e^2", "2", "ln(x)^2/2")]
    [InlineData("1/(x*(1 + ln(x)^2))", "1", "e", "pi/4", "arctan(ln(x))")]
    [InlineData("e^x", "0", "100", "e^100 - 1", "e^x")]
    [InlineData("x*e^(-x^2)", "0", "1", "(1 - 1/e)/2", "-e^(-x^2)/2")]
    [InlineData("e^x/(1 + e^x)", "0", "ln(2)", "ln(3/2)", "ln(1 + e^x)")]
    [InlineData("e^x/(1 + e^(2x))", "0", "ln(3)/2", "pi/12", "arctan(e^x)")]
    [InlineData("2^x", "0", "3", "7/ln(2)", "2^x/ln(2)")]
    [InlineData("sqrt(x)", "1", "4", "14/3", "2/3*x*sqrt(x)")]
    [InlineData("x/sqrt(1 + x^2)", "0", "sqrt(3)", "1", "sqrt(1 + x^2)")]
    [InlineData("1/sqrt(x^2 - 1)", "sqrt(2)", "2", "ln(2 + sqrt(3)) - ln(1 + sqrt(2))", "ln(x + sqrt(x^2 - 1))")]
    [InlineData("sin(x)", "0", "pi", "2", "-cos(x)")]
    [InlineData("sin(x)", "0", "10^9*pi", "0", "-cos(x)")]
    [InlineData("sin(x)^2", "0", "pi", "pi/2", "x/2 - sin(2x)/4")]
    [InlineData("x*sin(x)", "0", "pi", "pi", "sin(x) - x*cos(x)")]
    [InlineData("tan(x)", "0", "pi/3", "ln(2)", "-ln(cos(x))")]
    [InlineData("1/cos(x)^2", "-pi/4", "pi/4", "2", "tan(x)")]
    [InlineData("1/cos(x)", "0", "pi/4", "ln(1 + sqrt(2))", "ln(1/cos(x) + tan(x))")]
    [InlineData("sin(x)/(1 + cos(x)^2)", "0", "pi", "pi/2", "-arctan(cos(x))")]
    [InlineData("cos(x)/(1 + sin(x))", "0", "pi", "0", "ln(1 + sin(x))")]
    [InlineData("cos(x)*e^sin(x)", "0", "pi/2", "e - 1", "e^sin(x)")]
    [InlineData("1/(2 + cos(x))", "0", "2pi", "2pi/sqrt(3)", "(x - 2arctan(sin(x)/(2 + sqrt(3) + cos(x))))/sqrt(3)")]
    [InlineData("1/(1 + x^2)", "-1", "1", "pi/2", "arctan(x)")]
    [InlineData("1/(1 + x^2)", "-10^40", "10^40", "2arctan(10^40)", "arctan(x)")]
    [InlineData("1/(1 + x^2)", "1", "sqrt(3)", "pi/12", "-arctan(1/x)")]
    [InlineData("arctan(x)", "0", "1", "pi/4 - ln(2)/2", "x*arctan(x) - ln(1 + x^2)/2")]
    [InlineData("1/sqrt(1 - x^2)", "0", "1/2", "pi/6", "arcsin(x)")]
    [InlineData("1/(x^2 - 1)", "2", "3", "ln(3/2)/2", "ln((x - 1)/(x + 1))/2")]
    [InlineData("1/(x^2 - x)", "1 + 10^(-30)", "2", "ln(1/2) - ln(10^(-30)/(1 + 10^(-30)))", "ln((x - 1)/x)")]    // one part is halved about 100 times
    [InlineData("2x/(1 + x^2)", "0", "sqrt(3)", "ln(1 + sqrt(3)*sqrt(3))", "ln(1 + x^2)")]
    [InlineData("1/sqrt(1 - (x - 5000)^2)", "5000", "10001/2", "pi/6", "arcsin(x - 5000)")]    // no x between the ends is among those that are always tried
    public void Proved(string f, string from, string to, string value, string F)
    {
        Assert.Equal("proved", Check(f, from, to, value, F));
        Assert.Equal("proved", Check(f, to, from, $"-({value})", $"{F} + 1"));
        Assert.Equal("refuted", Check(f, from, to, $"{value} + 10^(-40)", F));
        Assert.Equal("refuted", Check(f, to, from, $"-({value}) - 10^(-40)", F));
        Assert.Equal("proved", Check(f, to, to, "0", F));
        Assert.Equal("refuted", Check(f, to, to, "10^(-40)", F));
    }

    // ---- what a careless proof would prove: F(b) - F(a) is the value in each of these, and F' = f wherever they have a value

    [Theory]
    [InlineData("1/x^2", "-1", "1", "-2", "-1/x")]
    [InlineData("1/x", "-1", "1", "0", "ln(abs(x))")]
    [InlineData("1/x", "-1", "2", "ln(2)", "ln(x^2)/2")]
    [InlineData("1/x^3", "-1", "2", "3/8", "-1/(2x^2)")]
    [InlineData("1/cos(x)^2", "0", "pi", "0", "tan(x)")]
    [InlineData("tan(x)", "0", "pi", "0", "-ln(abs(cos(x)))")]
    [InlineData("1/(x - 1/3)^2", "0", "1", "-9/2", "-1/(x - 1/3)")]
    [InlineData("1/(x - 3/8)^2", "0", "1", "-64/15", "-1/(x - 3/8)")]    // 3/8 is where [0, 1] is cut
    [InlineData("2x/(x^2 - 2)^2", "1", "2", "-3/2", "-1/(x^2 - 2)")]
    [InlineData("1/(x - 1)^2", "1 - 10^(-30)", "2", "-1 - 10^30", "-1/(x - 1)")]
    [InlineData("1/(x - 1)^2", "0", "1 + 10^(-30)", "-1 - 10^30", "-1/(x - 1)")]
    [InlineData("1/(x - pi)^2", "3", "4", "1/(pi - 4) + 1/(3 - pi)", "-1/(x - pi)")]
    [InlineData("1/(x - 10^20)^2", "0", "10^30", "1/(10^20 - 10^30) - 1/10^20", "-1/(x - 10^20)")]
    [InlineData("1/(e^x - 1)^2*e^x", "-1", "1", "1/(1 - e) - 1/(1 - 1/e)", "-1/(e^x - 1)")]
    [InlineData("1/x", "1", "0", "0", "ln(x)")]    // no value at an end
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x")]    // true, but F has no value at 0
    [InlineData("1/sqrt(1 - x^2)", "0", "1", "pi/2", "arcsin(x)")]    // true, but F' has no value at 1
    [InlineData("sqrt(x)", "0", "1", "2/3", "2/3*x*sqrt(x)")]    // true, but F' has no value at 0
    [InlineData("1/(2 + cos(x))", "0", "2pi", "2pi/sqrt(3)", "2arctan(tan(x/2)/sqrt(3))/sqrt(3)")]    // true, but F jumps
    [InlineData("1 + 0/x", "-1", "1", "2", "x")]    // f alone has no value at 0
    [InlineData("1", "-1", "1", "2", "x + 0/x")]    // F alone has none
    [InlineData("1", "-1", "1", "2", "x + 1/x^2 - (1 + x^2*x)/x^2 + (x^3 - x)/x^2 + 1/x")]
    [InlineData("1", "1", "2", "1", "x + 0*sqrt((x - 4/3)^2)")]    // F' alone has none
    [InlineData("1", "-2", "-1", "1", "x + 0*ln(x)")]
    [InlineData("1/x", "-1", "1", "0", "ln(sqrt(x^2))")]
    [InlineData("1/x", "0", "0", "0", "ln(abs(x))")]
    public void NotProved(string f, string from, string to, string value, string F) => Assert.Equal("unknown", Check(f, from, to, value, F));

    // The cosine is from -1 to 1 for any x, so f is at least 2/5. No part has to be cut for that.
    [Fact] public void LongButBounded() => Assert.Equal("refuted", Check("1/(3/2 + cos(x))", "0", "100000", "1", null));

    // It is true that the integral is larger. But cos(x) cos(x) is only known to be above 0 where cos(x) is known, and that would take 100,000 parts.
    [Fact] public void TooLong() => Assert.Equal("unknown", Check("1/(1/2 + cos(x)^2)", "0", "100000", "1", null));

    // As f has bounds, a jump of F makes the value of the integral wrong.
    [Theory]
    [InlineData("-1/(1 + x^2)", "-1", "1", "pi/2", "arctan(1/x)")]
    [InlineData("-1/(1 + x^2)", "-sqrt(2)", "10", "arctan(1/10) + arctan(1/sqrt(2))", "arctan(1/x)")]
    [InlineData("1/(2 + cos(x))", "0", "2pi", "0", "2arctan(tan(x/2)/sqrt(3))/sqrt(3)")]
    [InlineData("1/(2 + cos(x))", "0", "4", "2arctan(tan(2)/sqrt(3))/sqrt(3)", "2arctan(tan(x/2)/sqrt(3))/sqrt(3)")]
    [InlineData("3", "0", "pi", "0", "3arctan(tan(x))")]
    [InlineData("0", "-1", "1", "2", "sqrt(x^2)/x")]
    [InlineData("0", "-1", "sqrt(5)", "2", "abs(x - sqrt(2))/(x - sqrt(2))")]
    [InlineData("2/(1 + x^2)", "0", "2", "arctan(-4/3)", "arctan(2x/(1 - x^2))")]
    [InlineData("1", "1", "-1", "0", "x + abs(x)/x")]
    public void Jumps(string f, string from, string to, string value, string F)
    {
        Assert.Equal("refuted", Check(f, from, to, value, F));
        Assert.EndsWith("by the bounds of f", Reason(f, from, to, value, F));
        Assert.Equal("refuted", Check(f, to, from, $"-({value})", null));
    }

    [Theory]
    [InlineData("1/(x^2 - 2)", "0", "3", "near x = 181/128 ")]
    [InlineData("1/(x - 1000)", "0", "2000", "near x = 1000 ")]
    [InlineData("1/(x - 1/1024)", "0", "1/1024", "near x = 1/1024 ")]
    public void Where(string f, string from, string to, string where) => Assert.StartsWith(where, Reason($"0*({f})", from, to, "0", "1"));

    [Theory]
    [InlineData("x", "0", "1", "ln(-1)")]
    [InlineData("x", "0", "1", "1/(pi - pi)")]
    public void NoNumber(string f, string from, string to, string value)
    {
        Assert.Equal("unknown", Check(f, from, to, value, "x^2/2"));
        Assert.Equal("unknown", Check(f, from, to, value, null));
    }

    // Terms that are made without a reader may have an x where it does not belong.
    [Fact] public void AnXInAnEndOrInTheValue()
    {
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(1, X, X + 1, 1, X));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, X, X + 1, 7));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(1, 0, 1, X, X));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(1, 0, 1, X));
        Assert.IsType<Finding.Proved>(DefiniteIntegral.Is(1, 0, 1, 1, X));
    }

    // ---- enclosures for many x at once

    private static Enclosure Between(Rational low, Rational high) => new(low, high);

    public static TheoryData<Term> Terms() => new()
    {
        3, Pi, X, X * X, X * X * X - X, 1 / X, 1 / (X * X - 2), (X + 1) / (X - 1), Sqrt(X), Sqrt(X * X - 2), Exp(X), Exp(-1 * X * X), Ln(X), Ln(X * X), Sin(X), Cos(X), Sin(5 * X), Cos(X * X), Sin(X) / Cos(X),
        Arctan(X), Arctan(1 / X), Arctan(100 * X), Exp(X) - X * X, Sqrt(2) * X - Pi, Ln(Sin(X)), Sqrt(Cos(X)), 1 / (Sin(X) + Cos(X)), X * Sin(1 / X), Sqrt(2) - X, 1 / (X - Pi), 1 / (X - 1) / (X - 1)
    };
    [Theory, MemberData(nameof(Terms))]
    public void HoldsTheValueForEachX(Term term)
    {
        var shown = 0;
        foreach (var digits in new[] { 8, 64 })
            foreach (var low in new Rational[] { -100, -4, new(-3, 2), -1, new(-1, 7), 0, new(1, 1000), new(1, 3), 1, new(7, 5), 2, 3, new(157, 50), 50 })
                foreach (var width in new Rational[] { 0, new(1, 1000), new(1, 7), new(1, 2), 1, 2, 5, 200 })
                {
                    var all = Enclosure.Of(term, digits, Between(low, low + width));
                    if (all is null) continue;
                    shown++;
                    for (var k = 0; k <= 8; k++)
                    {
                        // Each x in it has a value, and it is in the enclosure.
                        var one = Enclosure.Of(term, 100, low + width * new Rational(k, 8));
                        Assert.NotNull(one);
                        Assert.True((one!.Value.High - all.Value.Low).Sign >= 0 && (all.Value.High - one.Value.Low).Sign >= 0, $"{term} for x = {low + width * new Rational(k, 8)} in {low}, {low + width}");
                    }
                }
        Assert.True(shown > 20, $"{term}: {shown}");
    }

    [Theory]
    [InlineData(-1, 1)] [InlineData(0, 1)] [InlineData(-1, 0)] [InlineData(0, 0)]
    public void NoValueAtZero(int low, int high)
    {
        foreach (var term in new[] { 1 / X, Ln(X), 0 / X, 0 * Ln(X), 1 / Sin(X), 1 / Arctan(X), 1 / (Exp(X) - 1), 1 / Sqrt(X), 1 / (1 - Cos(X)), Ln(Sin(X)), 1 / (X * X) })
            Assert.Null(Enclosure.Of(term, 64, Between(low, high)));
        Assert.Equal(low < 0, Enclosure.Of(Sqrt(X), 64, Between(low, high)) is null);
    }

    // ---- enclosures of integrals

    [Theory]
    [InlineData(2)] [InlineData(5)] [InlineData(8)]
    public void MoreCutsMakeItNarrower(int cuts)
    {
        foreach (var (f, a, b, integral) in new (Term, Term, Term, Term)[]
            { (X, 0, 1, new Rational(1, 2)), (X, 1, 0, new Rational(-1, 2)), (X * X, -1, 2, 3), (Sin(X), 0, Pi, 2), (Sin(X), Pi, 0, -2), (1 / X, 1, Exp(1), 1), (Exp(X), 0, Ln(2), 1), (3, Sqrt(2), Sqrt(3), 3 * (Sqrt(3) - Sqrt(2))), (1 / X, new Rational(1, 1000), 1, Ln(1000)) })
        {
            var (found, exact) = (Enclosure.OfIntegral(f, a, b, cuts, out _)!.Value, Enclosure.Of(integral, 100)!.Value);
            Assert.True((found.Low - exact.High).Sign <= 0 && (exact.Low - found.High).Sign <= 0, $"{f}: {found.Low} {found.High}");
            Assert.True((found.High - found.Low - new Rational(20, 1 << cuts) - new Rational(1, 1 << 30)).Sign <= 0 || cuts < 5 || f is Quotient, $"{f}: {found.Low} {found.High}");
        }
    }

    // ---- the term with a number in the place of x

    [Fact] public void At()
    {
        Assert.Equal(X, X.At(X));
        Assert.Equal(5, X.At(5));
        Assert.Equal(Sqrt(2), Sqrt(X).At(2));
        Assert.Equal(3, Sqrt(X).At(9));
        Assert.Equal(2, (1 + X * X).At(1));
        Assert.Equal(new Rational(1, 4), (1 / X).At(4));
        Assert.Equal(0, (Sin(X) + Arctan(X) + Ln(1 + X)).At(0));
        Assert.Equal(2, (Cos(X) + Exp(X)).At(0));
        Assert.Equal(0, Sin(X).At(Pi));
        Assert.Equal(new Rational(1, 2), Cos(X).At(Pi / 3));
        Assert.Equal(-1, Cos(X).At(Pi));
        Assert.Equal(Sin(1), Sin(X).At(1));
        Assert.Equal(4, (1 + X * X).At(Sqrt(3)));
        Assert.Equal(Ln(3) + Exp(3) + Arctan(3) + Cos(3), (Ln(X) + Exp(X) + Arctan(X) + Cos(X) + Sin(X * Pi)).At(3) is Sum(var others, Constant(var last)) && last.IsZero ? others : 0);
        // A part without a value stays without one.
        foreach (var term in new[] { 0 / X, 0 * Ln(X), X / X, Ln(X) - Ln(X) }) Assert.Null(Enclosure.Of(term.At(0), 64));
        Assert.Null(Enclosure.Of((0 * X).At(Ln(-1)), 64));
        // Close to a half is not a half.
        Assert.NotEqual(new Rational(1, 2), (X + new Rational(1, 2)).At(Sin(new Rational(1, BigInteger.One << 400))));
        Assert.NotEqual(0, X.At(Exp(-1000)));
        var F = Sqrt(X) * Exp(X) / Ln(X) - Cos(X) * Sin(X) + Arctan(X) + Pi;
        Assert.Equal(Sqrt(7) * Exp(7) / Ln(7) - Cos(7) * Sin(7) + Arctan(7) + Pi, F.At(7));
    }

    // As text this holds x 2^100 times.
    [Fact] public void AtWorksOutEachPartOnce()
    {
        var F = X;
        for (var k = 0; k < 100; k++) F = Sin(F) + F * F / 100;
        Assert.NotNull(F.At(new Rational(1, 7)));
    }
    [Fact] public void AnUnprovedHalfIsAskedForOnlyAFewTimes()
    {
        // sqrt(3) arctan(sqrt(3)) = pi/sqrt(3) is true, and not shown.
        var F = X;
        for (var k = 1; k < 60; k++) F += Sqrt(3) * Arctan(Sqrt(3)) - Pi / Sqrt(3) + k * X;
        var watch = Stopwatch.StartNew();
        _ = F.At(1);
        Assert.True(watch.Elapsed.TotalSeconds < 30);
    }

    [Fact] public void LargeAnglesTakeNoTimeWhereTheyAreNotKnown()
    {
        // Took 16 s: each sine was worked out exactly for the start of a part, and then only its size of at most 1 could be used.
        Term large = new Rational(System.Numerics.BigInteger.Pow(10, 70), 1), f = 0 - Sin(X) / (2 + Cos(X)), F = Ln(2 + Cos(X));
        for (var k = 2; k < 22; k++) (f, F) = (f + Cos(large * X + k), F + Sin(large * X + k) / large);
        var watch = Stopwatch.StartNew();
        // It is ln(2 + cos 100000) - ln(2 + cos(1/3)) and very little more, about -1.
        Assert.IsType<Finding.Refuted>(DefiniteIntegral.Is(f, new Rational(1, 3), 100_000, 1, F));
        Assert.True(watch.Elapsed.TotalSeconds < 10);
    }
    [Fact] public void AnAngleOfWhichNothingIsKnown()
    {
        var wide = new Enclosure(0, 2);
        Assert.Equal(new Enclosure(-1, 1), Enclosure.Of(Sin(X), 64, wide));
        Assert.Equal(new Enclosure(-1, 1), Enclosure.Of(Cos(X), 64, wide));
        // Over a little less than 2 the value at the start still counts: sin 0 = 0, and a slope of at most 1.
        Assert.Equal(new Enclosure(new Rational(-15, 8), new Rational(15, 8)), Enclosure.Of(Sin(X), 64, new Enclosure(0, new Rational(15, 8))));
    }

    [Fact] public void OnASmallStack()
    {
        var F = X;
        for (var k = 0; k < 20_000; k++) F += 1;
        (Finding? finding, Term? at) = (null, null);
        var thread = new Thread(() => (finding, at) = (DefiniteIntegral.Is(1, 0, 1, 1, F), F.At(1)), 1 << 20);
        thread.Start();
        thread.Join();
        Assert.IsType<Finding.Unknown>(finding);
        Assert.Null(Enclosure.Of(at!, 64));
    }
}

file static class Texts
{
    public static string Repeated(this string between, int n, Func<int, string> part) => string.Join(between, Enumerable.Range(1, n).Select(part));
}
