//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Diagnostics;
using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

/// <summary>Integrals where f, or F' by the rules, has no value for a few x.</summary>
public class IntegralWithExceptionsTest
{
    private static JsonNode Answer(string f, string from, string to, string value, string? F)
    {
        var request = new JsonObject { ["integral_of"] = f, ["from"] = from, ["to"] = to, ["is"] = value };
        if (F is not null) request["antiderivative"] = F;
        return JsonNode.Parse(Claims.Check(request.ToJsonString()))!;
    }
    private static string? Check(string f, string from, string to, string value, string? F) => (string?)Answer(f, from, to, value, F)["status"];

    [Theory]
    [InlineData("""{"integral_of": "sqrt(x)", "from": "0", "to": "1", "is": "2/3", "antiderivative": "2/3*x*sqrt(x)"}""",
        """{"status":"proved","claim":"the integral of sqrt(x) from 0 to 1 is 2/3"}""")]
    [InlineData("""{"integral_of": "1/sqrt(1 - x^2)", "from": "0", "to": "1", "is": "pi/2", "antiderivative": "arcsin(x)"}""",
        """{"status":"proved","claim":"the integral of 1/sqrt(1 - x*x) from 0 to 1 is pi/2. It is meant as an improper integral where f has no value. Near x = 1 no value is shown"}""")]
    [InlineData("""{"integral_of": "1/sqrt(x)", "from": "0", "to": "1", "is": "3", "antiderivative": "2sqrt(x)"}""",
        """{"status":"refuted","reason":"the integral is F(b) - F(a), and that is smaller","claim":"the integral of 1/sqrt(x) from 0 to 1 is 3. It is meant as an improper integral where f has no value. Near x = 0 no value is shown"}""")]
    [InlineData("""{"integral_of": "1/sqrt(x)", "from": "0", "to": "1", "is": "2"}""",
        """{"status":"unknown","reason":"without an antiderivative this can only be refuted","claim":"the integral of 1/sqrt(x) from 0 to 1 is 2"}""")]
    [InlineData("""{"integral_of": "x/sqrt(x^2 - 1)", "from": "-2", "to": "2", "is": "0", "antiderivative": "sqrt(x^2 - 1)"}""",
        """{"status":"unknown","reason":"near x = -1 it is not shown that F has a value, and F' and f for all x but finitely many","claim":"the integral of x/sqrt(x*x - 1) from -2 to 2 is 0"}""")]
    public void Whole(string request, string answer) => Assert.Equal(answer, Claims.Check(request));

    // ---- true claims. Each also with the ends the other way around, with F + 1, and with something small added to V

    [Theory]
    [InlineData("sqrt(x)", "0", "1", "2/3", "2/3*x*sqrt(x)", false)]
    [InlineData("1/sqrt(x)", "0", "1", "2", "2sqrt(x)", true)]
    [InlineData("1/sqrt(1 - x^2)", "-1", "1", "pi", "arcsin(x)", true)]
    [InlineData("1/sqrt(2 - x^2)", "0", "sqrt(2)", "pi/2", "arcsin(x/sqrt(2))", true)]    // an end that is no fraction
    [InlineData("1/sqrt(pi - x)", "0", "pi", "2sqrt(pi)", "-2sqrt(pi - x)", true)]
    [InlineData("arcsin(x)", "0", "1", "pi/2 - 1", "x*arcsin(x) + sqrt(1 - x^2)", false)]
    [InlineData("abs(x)", "-1", "1", "1", "x*abs(x)/2", false)]
    [InlineData("abs(x - 1/3)", "0", "1", "5/18", "(x - 1/3)*abs(x - 1/3)/2", false)]    // 1/3 is never where [0, 1] is cut
    [InlineData("sqrt(x*(x - 1/3)^2)*(3x - 1/3)/(2x*(x - 1/3))", "1/10", "1", "2/3 - 7/(30sqrt(10))", "sqrt(x*(x - 1/3)^2)", true)]    // a square times a number above 0
    [InlineData("abs(x - sqrt(2))", "0", "2", "4 - 2sqrt(2)", "(x - sqrt(2))*abs(x - sqrt(2))/2", false)]
    [InlineData("abs(x)/x", "-1", "2", "1", "abs(x)", true)]
    [InlineData("sqrt(x - x^2)", "0", "1", "pi/8", "(2x - 1)*sqrt(x - x^2)/4 + arcsin(2x - 1)/8", false)]
    [InlineData("1/sqrt(x - x^2)", "0", "1", "pi", "2arcsin(sqrt(x))", true)]
    [InlineData("1/sqrt(3x - x^2 - 2)", "1", "2", "pi", "arcsin(2x - 3)", true)]
    [InlineData("1/(sqrt(x)*(1 + x))", "0", "3", "2pi/3", "2arctan(sqrt(x))", true)]
    [InlineData("cos(sqrt(x))/sqrt(x)", "0", "1", "2sin(1)", "2sin(sqrt(x))", true)]
    [InlineData("cos(x)/sqrt(sin(x))", "0", "pi", "0", "2sqrt(sin(x))", true)]
    [InlineData("cos(x)*sin(x)/abs(sin(x))", "1", "7", "sin(1) + sin(7) - 2sin(1)", "abs(sin(x))", true)]    // for 2 pi too
    [InlineData("sin(x)/sqrt(1 - cos(x))", "0", "pi", "2sqrt(2)", "2sqrt(1 - cos(x))", true)]    // cos has the slope 0 at 0
    [InlineData("sqrt(sin(x))*cos(x)", "0", "pi/2", "2/3", "2/3*sin(x)^(3/2)", false)]
    [InlineData("(3x^2 + 2x)/(2sqrt(x^2 + x^3))", "-1", "1", "sqrt(2)", "sqrt(x^2 + x^3)", true)]
    [InlineData("e^x/sqrt(e^x - 1)", "0", "ln(2)", "2", "2sqrt(e^x - 1)", true)]
    [InlineData("1/(x*sqrt(ln(x)))", "1", "e", "2", "2sqrt(ln(x))", true)]
    [InlineData("x/(2sqrt(1 - x^2)*sqrt(1 - sqrt(1 - x^2)))", "0", "1", "1", "sqrt(1 - sqrt(1 - x^2))", true)]
    [InlineData("(x^2 - 1)/(x - 1)", "0", "2", "4", "x^2/2 + x", true)]
    [InlineData("x^5/(2x + 13x^2 + 15x^3)", "0", "1", "139/3375 - 13/450 + 1/45 + 16/567*ln(2/5) + ln(6)/4375", "139x/3375 - 13x^2/450 + x^3/45 - 16/567*ln(2 + 3x) + ln(1 + 5x)/4375", true)]
    [InlineData("1 + 0/x", "-1", "1", "2", "x", true)]    // f alone has no value at 0
    [InlineData("1", "1", "2", "1", "x + 0*sqrt((x - 4/3)^2)", false)]    // F' alone has none at 4/3
    [InlineData("1/sqrt(x + 10^(-30))", "-10^(-30)", "0", "2/10^15", "2sqrt(x + 10^(-30))", true)]
    [InlineData("1/sqrt(x)", "0", "10^30", "2*10^15", "2sqrt(x)", true)]
    [InlineData("25(cos(50x) - sin(50x))/sqrt(3/2 + sin(50x) + cos(50x))", "0", "1", "sqrt(3/2 + sin(50) + cos(50)) - sqrt(5/2)", "sqrt(3/2 + sin(50x) + cos(50x))", false)]    // here to ask for signs reaches the limit
    [InlineData("e^(-sqrt(x))/sqrt(x)", "0", "4", "2 - 2/e^2", "-2e^(-sqrt(x))", true)]
    public void Proved(string f, string from, string to, string value, string F, bool improper)
    {
        var answer = Answer(f, from, to, value, F);
        Assert.Equal("proved", (string?)answer["status"]);
        Assert.Equal(improper, ((string?)answer["claim"])!.Contains("improper"));
        Assert.Equal("proved", Check(f, to, from, $"-({value})", $"{F} + 1"));
        Assert.Equal("refuted", Check(f, from, to, $"{value} + 10^(-40)", F));
        Assert.Equal("refuted", Check(f, to, from, $"-({value}) - 10^(-40)", F));
        Assert.Equal("proved", Check(f, to, to, "0", F));
        Assert.Equal("refuted", Check(f, to, to, "10^(-40)", F));
    }

    // ---- what a careless proof would prove: F(b) - F(a) is the value in each of these, and F' = f wherever they have a value

    [Theory]
    // F has no value for some x
    [InlineData("1/x", "-1", "1", "0", "ln(abs(x))")]
    [InlineData("abs(x)/x^2", "-1", "1", "0", "abs(x)/x*ln(abs(x))")]
    [InlineData("1/(2x*sqrt(abs(x)))", "-1", "1", "-2", "-1/sqrt(abs(x))")]
    [InlineData("1/x + 1/(2sqrt(x))", "0", "1", "1", "ln(x) + sqrt(x)")]
    [InlineData("1/(2sqrt(x))", "0", "1", "1", "sqrt(x) + 0/x")]
    [InlineData("1/(2sqrt(1 - x))", "0", "1 + 10^(-30)", "1", "-sqrt(1 - x)")]
    [InlineData("1/(2sqrt(x - 10^(-30)))", "0", "1", "sqrt(1 - 10^(-30))", "sqrt(x - 10^(-30))")]
    [InlineData("1/sqrt(1 - x^2)", "-1 - 10^(-30)", "1", "pi", "arcsin(x)")]
    [InlineData("sqrt(x)", "-1", "1", "2/3", "2/3*x*sqrt(x)")]
    // not for a part of the line, though it has at both ends
    [InlineData("x/sqrt(x^2 - 1)", "-2", "2", "0", "sqrt(x^2 - 1)")]
    [InlineData("x/sqrt(x^2 - 10^(-30))", "-1", "1", "0", "sqrt(x^2 - 10^(-30))")]
    [InlineData("-cos(x)/(2sqrt(1/2 - sin(x)))", "0", "pi", "0", "sqrt(1/2 - sin(x))")]
    [InlineData("(3x^2 - 1)/(2sqrt(x^3 - x))", "-1", "1", "0", "sqrt(x^3 - x)")]    // it has at 0 too
    // F' or f has no value for infinitely many x
    [InlineData("1", "0", "1", "1", "x + 0*sqrt(abs(x) - x)")]
    [InlineData("1", "-1", "2", "3", "x + 0*sqrt(abs(x) - x)")]
    [InlineData("1", "-1", "2", "3", "x + 0*abs(abs(x) - x)")]    // F has a value for each x. F' has none above 0
    [InlineData("1", "-1", "1", "2", "x + sqrt(0*x)")]
    [InlineData("1 + 0/sqrt(x)", "-1", "1", "2", "x")]
    [InlineData("1 + 0/(abs(x) - x)", "-1", "1", "2", "x")]
    [InlineData("1 + 0*sqrt(x)", "-1", "1", "2", "x")]
    [InlineData("1 + 0*ln(x)", "-1", "1", "2", "x")]
    [InlineData("1 + 0/(sin(x)^2 + cos(x)^2 - 1)", "0", "1", "1", "x")]
    // F jumps
    [InlineData("1/(2sqrt(x)) - 1/(1 + (x - 1/2)^2)", "0", "1", "1 + 2arctan(2)", "sqrt(x) + arctan(1/(x - 1/2))")]
    // true, but F has only a limit
    [InlineData("ln(x)", "0", "1", "-1", "x*ln(x) - x")]
    [InlineData("1/sqrt(1 - x^2)", "0", "1", "pi/2", "arctan(x/sqrt(1 - x^2))")]
    // true, but a root is 0 between the ends, and that it is not of a number below 0 is not shown
    [InlineData("sin(x)/sqrt(1 - cos(x))", "-1", "2", "2sqrt(1 - cos(2)) - 2sqrt(1 - cos(1))", "2sqrt(1 - cos(x))")]
    public void NotProved(string f, string from, string to, string value, string F) => Assert.Equal("unknown", Check(f, from, to, value, F));

    [Theory]
    [InlineData("1/sqrt(x)", "0", "1", "ln(-1)", "2sqrt(x)")]
    [InlineData("1/sqrt(x)", "0", "ln(-1)", "2", "2sqrt(x)")]
    [InlineData("1/sqrt(x)", "0", "1", "2", "sqrt(x)")]
    public void NotShown(string f, string from, string to, string value, string F) => Assert.Equal("unknown", Check(f, from, to, value, F));

    // ---- what is shown about all x of a part at once

    private static Part From(Term from, Term to, int digits = 64)
        => new(from, to, new(Enclosure.Of(from, digits)!.Value.Low, Enclosure.Of(to, digits)!.Value.High), digits, true);

    [Fact] public void IsAtLeast0()
    {
        foreach (var (t, from, to) in new (Term, Term, Term)[]
        {
            (X, 0, 1), (X - X * X, 0, 1), (X - X * X, new Rational(1, 2), 1), (2 - X * X, 0, Sqrt(2)), (2 - X * X, 1, Sqrt(2)), (X * X, -1, 1), (1 - Cos(X), 0, 1), (1 - Cos(X), new Rational(-1, 2), 0), (Sin(X), 0, 1), (X * X * X, 0, 1),
            (0 * X, -1, 1), (2 * (X * X), -1, 1), (X * X * (1 + X), -1, 1), (Exp(X) - Exp(1), 1, 2), (Sqrt(X) - X, new Rational(1, 2), 1)
        })
            // The middle of [0, 1] is no end of a part there.
            Assert.True(From(from, to).IsAtLeast0(t) || t.Equals(X - X * X) && from.Equals((Term)0), $"{t} from {from} to {to}");
        Rational tiny = new(1, System.Numerics.BigInteger.One << 200);
        foreach (var (t, from, to) in new (Term, Term, Term)[]
        {
            (X, -1, 1), (-1 * X, -1, 1), (X, -tiny, 1), (-1 * X, -1, tiny), (X - X * X, 0, 1 + tiny), (X * X - X, 0, 1), (X * X - tiny, -1, 1), (X * X - 1, -2, 2), (2 - X * X, 0, Sqrt(2) + tiny), (Cos(X), 0, 2), (X * X * X, -1, 1),
            (-1 * X * X, -1, 1), (-1 * (X * X), -1, 1), (X * X * (tiny - X), 0, 1), ((X + tiny) * X, -1, 1), (Cos(X) - 1, 0, 1), (-1 * tiny + 0 * X, 0, 1), (1 / X, -1, 1), (Ln(X), 0, 1), (Sqrt(X), -1, 1)
        })
            Assert.False(From(from, to).IsAtLeast0(t), $"{t} from {from} to {to}");
    }

    [Fact] public void HasValueExceptForFew()
    {
        foreach (var t in new[] { 1 / X, 1 + 1 / X, 2 * (1 / X), 1 / X / X, 1 / (X * X), 1 / Sqrt(X), 1 / Sin(X), 1 / (1 - Cos(X)), 1 / (X * X + X * X * X), 1 / (Exp(X) - 1), 1 / X + 1 / Sin(X), 1 / X * (1 / Sin(X)), 1 / (2 * Sqrt(X * Sin(X))) })
            Assert.True(From(0, new Rational(1, 8)).HasValueExceptForFew(t), $"{t}");
        // For the first ones it is false. The others are too hard: (sin x)^3 as a sum, and a sum of roots.
        foreach (var t in new[] { 1 / (0 * X), 1 / (X - X), 1 + 1 / (0 * X), 1 / (0 * X) + 1, 2 * (1 / (0 * X)), 1 / (0 * X) * 2, 1 / X / (0 * X), 1 / (0 * X) / X, 1 / (X * (0 * X)), 1 / (0 * X * X), Sqrt(-1 - X), 1 / Sqrt(-1 - X), 1 / Sqrt(0 * X), 1 / (Sqrt(X * X) - X), Ln(0 * X),
            1 / (3 * Sin(X) - Sin(3 * X)), 1 / (Sqrt(X) + X) })
            Assert.False(From(0, new Rational(1, 8)).HasValueExceptForFew(t), $"{t}");
    }

    // ---- limits

    // As a tree this has 2^200 parts.
    [Fact] public void AsksNotTooOften()
    {
        var watch = Stopwatch.StartNew();
        var (t, u) = (1 / X, X);
        for (var k = 0; k < 200; k++) (t, u) = (t * t, u * u);
        Assert.False(From(0, 1).HasValueExceptForFew(t));
        Assert.False(From(0, 1).HasValueExceptForFew(1 / u));
        Assert.True(watch.Elapsed.TotalSeconds < 10);
    }

    [Fact] public void CountsItsWork()
    {
        var (part, t) = (From(new Rational(1, 2), 1), 1 / X);
        Assert.Equal(1, part.Work - 9);    // x itself
        Assert.True(part.IsAtLeast0(X - X * X));
        Assert.InRange(part.Work, 410, 500);    // both ends for x - x^2, and for its derivative
        for (var k = 0; k < 200; k++) t *= t;
        part = From(0, 1);
        Assert.False(part.HasValueExceptForFew(t));
        Assert.InRange(part.Work, 1000, 2000);
    }

    // A question to the algebra can take a second. So there is a limit to the work for the ends, and what comes after it is not shown.
    [Fact] public void WorkForEndsHasALimit()
    {
        var part = From(new Rational(1, 2), 1);
        var shown = Enumerable.Range(1, 400).TakeWhile(k => part.IsAtLeast0(k * X - k * X * X)).Count();
        Assert.InRange(shown, 20, 200);
        Assert.InRange(part.Work, 20_000, 25_000);
        Assert.True(From(new Rational(1, 2), 1).IsAtLeast0(400 * X - 400 * X * X));
    }

    [Fact] public void CutsNotTooOften()
    {
        // Without a limit each of these takes 2^17 questions or more.
        Term many = 0;
        for (var k = 1; k <= 40; k++) many += Sin(k);
        Assert.InRange(Asked(0, many, _ => false), 100, 1000);    // the enclosures of x
        Assert.InRange(Asked(0, 1, part => part.IsAtLeast0(X - 2)), 100, 1000);    // what is asked about a part

        static int Asked(Term a, Term b, Func<Part, bool> ask)
        {
            var asked = 0;
            Assert.False(Enclosure.ForAllParts(a, b, 0, true, (part, width) =>
            {
                asked++;
                ask(part);
                return (width - new Rational(1, 1 << 16)).Sign <= 0;
            }, out _));
            return asked;
        }
    }

    [Fact] public void EndsHaveAValue()
    {
        Assert.False(DefiniteIntegral.HasValues(1, Ln(-1), 1, out _));
        Assert.False(DefiniteIntegral.HasValues(1, 1, Ln(-1), out _));
        Assert.True(DefiniteIntegral.HasValues(1, 1, Ln(2), out _));
    }

    // The bounds of f do not ask for signs: they would take longer, and with the same limit fewer claims were refuted.
    [Fact] public void BoundsDoNotAskForSigns()
    {
        Assert.Null(Enclosure.OfIntegral(Sqrt(X - X * X), 0, 1, 0, out _));
        Assert.True(DefiniteIntegral.HasValues(Sqrt(X - X * X), 0, 1, out _));
        // The other way around: here the signs reach the limit. The integral is not an improper one.
        var f = Sqrt(new Rational(3, 2) + Sin(100 * X) + Cos(100 * X));
        Assert.False(Enclosure.ForAllParts(0, 1, 0, true, (part, _) => part.Of(f) is not null, out _));
        Assert.True(DefiniteIntegral.HasValues(f, 0, 1, out _));
    }

    [Theory, InlineData(1 << 18), InlineData(1 << 20)]
    public void OnASmallStack(int size)
    {
        var (t, u, F) = (1 / X, 1 / Sqrt(X), 2 * Sqrt(X));
        for (var k = 0; k < 20_000; k++) (t, u, F) = (1 / X * t, u + 1, Sqrt(F));
        bool? found = null;
        Finding? finding = null;
        var thread = new Thread(() => (found, finding) = (From(0, 1).HasValueExceptForFew(t) || From(0, 1).HasValueExceptForFew(u) || From(0, 1).IsAtLeast0(F), DefiniteIntegral.Is(u, 0, 1, 2, F)), size);
        thread.Start();
        thread.Join();
        Assert.False(found);
        Assert.IsType<Finding.Unknown>(finding);
    }
}
