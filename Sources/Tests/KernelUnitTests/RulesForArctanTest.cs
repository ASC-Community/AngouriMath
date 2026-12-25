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

public class RulesForArctanTest
{
    private static string? Check(string left, string right) => (string?)JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = "=", ["right"] = right }.ToJsonString()))!["status"];

    // ---- sin and cos of a whole multiple of arctan a, and something

    [Theory]
    [InlineData("tan(arctan(2))", "2")]
    [InlineData("tan(arctan(-2))", "-2")]
    [InlineData("sin(arctan(2))", "2/sqrt(5)")]
    [InlineData("cos(arctan(-2))", "1/sqrt(5)")]
    [InlineData("cos(2arctan(1/2))", "3/5")]
    [InlineData("sin(2arctan(1/2))", "4/5")]
    [InlineData("sin(-2arctan(1/2))", "-4/5")]
    // (2 + i)^3 = 2 + 11i, (2 + i)^4 = -7 + 24i and (2 + i)^7 = -278 - 29i.
    [InlineData("tan(3arctan(1/2))", "11/2")]
    [InlineData("tan(4arctan(1/2))", "-24/7")]
    [InlineData("cos(7arctan(1/2))", "-278/(125sqrt(5))")]
    [InlineData("sin(7arctan(1/2))", "-29/(125sqrt(5))")]
    // Roots, and other functions.
    [InlineData("tan(arctan(sqrt(2) + 1))", "sqrt(2) + 1")]
    [InlineData("tan(arctan(pi))", "pi")]
    [InlineData("tan(2arctan(ln(2)))", "2ln(2)/(1 - ln(2)^2)")]
    [InlineData("cos(arctan(1/pi))", "1/sqrt(1 + 1/pi^2)")]
    [InlineData("sin(4arctan(sqrt(2)*pi))", "2sin(2arctan(pi*sqrt(2)))*cos(2arctan(pi*sqrt(2)))")]
    [InlineData("sin(arctan(arctan(2)))", "arctan(2)/sqrt(1 + arctan(2)^2)")]
    [InlineData("sin(arctan(sin(arctan(pi))))", "sin(arctan(pi))/sqrt(1 + sin(arctan(pi))^2)")]
    [InlineData("exp(cos(arctan(2))^2)", "exp(1/5)")]
    [InlineData("sin(sin(arctan(2)))", "sin(2/sqrt(5))")]
    // arcsin x is 2 arctan(x/(1 + sqrt(1 - x^2))).
    [InlineData("sin(arcsin(3/5))", "3/5")]
    [InlineData("cos(arcsin(3/5))", "4/5")]
    [InlineData("sin(arcsin(-1))", "-1")]
    [InlineData("tan(arcsin(1/3))", "1/sqrt(8)")]
    [InlineData("sin(arccos(1/3))", "sqrt(8)/3")]
    [InlineData("cos(arccos(1/pi))", "1/pi")]
    [InlineData("cos(arcsin(1/pi))", "sqrt(1 - 1/pi^2)")]
    [InlineData("sin(arcsin(ln(2)))", "ln(2)")]
    [InlineData("cos(arccos(sin(1)))", "sin(1)")]
    [InlineData("sin(3arcsin(1/3))", "23/27")]
    [InlineData("sin(3arcsin(1/pi))", "3/pi - 4/pi^3")]
    // More than one, and something else beside it.
    [InlineData("tan(arctan(2) + arctan(3))", "-1")]
    [InlineData("tan(4arctan(1/5) - arctan(1/239))", "1")]
    [InlineData("sin(176arctan(1/57) + 28arctan(1/239) - 48arctan(1/682) + 96arctan(1/12943))", "0")]
    [InlineData("tan(arctan(ln(2)) + arctan(1/pi))", "(ln(2) + 1/pi)/(1 - ln(2)/pi)")]
    [InlineData("sqrt(5)*sin(1 + arctan(2))", "sin(1) + 2cos(1)")]
    [InlineData("sqrt(5)*cos(1 + arctan(2))", "cos(1) - 2sin(1)")]
    [InlineData("sqrt(5)*sin(1 - arctan(2))", "sin(1) - 2cos(1)")]
    [InlineData("sqrt(5)*cos(1 - arctan(2))", "cos(1) + 2sin(1)")]
    [InlineData("sqrt(5)*sin(1/pi + arctan(2))", "sin(1/pi) + 2cos(1/pi)")]
    [InlineData("sqrt(5)*sin(1/(3pi) + arctan(2))", "sin(1/(3pi)) + 2cos(1/(3pi))")]
    [InlineData("tan(arctan(2) + pi/4)", "-3")]
    [InlineData("sin(arctan(2)) + sin(2arctan(2)) + sin(4arctan(2))", "2/sqrt(5) + 4/5 - 24/25")]
    // The part beside a whole multiple stays.
    [InlineData("sqrt(5)*sin(3arctan(2)/2)", "sin(arctan(2)/2) + 2cos(arctan(2)/2)")]
    [InlineData("sqrt(5)*sin(2arctan(2)/3)", "2cos(arctan(2)/3) - sin(arctan(2)/3)")]
    [InlineData("sin(arctan(2)/2)^2", "(1 - 1/sqrt(5))/2")]
    [InlineData("sin(arcsin(1/3)/2)^2", "(3 - sqrt(8))/6")]
    public void SinAndCosOfArctan(string left, string right)
    {
        Assert.Equal("proved", Check(left, right));
        Assert.Equal("refuted", Check($"1 + 10^(-99)*({left})", $"1 + 10^(-99)*({right} + 10^(-9))"));
    }

    // With one sign, function or number changed, hidden behind 10^(-99), so that only algebra could show it.
    [Theory]
    [InlineData("cos(arctan(2))", "-1/sqrt(5)")]
    [InlineData("sin(arctan(2))", "-2/sqrt(5)")]
    [InlineData("sin(arctan(-2))", "2/sqrt(5)")]
    [InlineData("tan(arctan(2))", "1/2")]
    [InlineData("tan(arctan(2)/2)", "1")]
    [InlineData("cos(2arctan(1/2))", "-3/5")]
    [InlineData("cos(2arctan(1/2))", "4/5")]
    [InlineData("sin(4arctan(1/2))", "-24/25")]
    [InlineData("cos(arcsin(-3/5))", "-4/5")]
    [InlineData("sin(arccos(-3/5))", "-4/5")]
    [InlineData("cos(arcsin(1/pi))", "-sqrt(1 - 1/pi^2)")]
    [InlineData("tan(arctan(2) + arctan(3))", "1")]
    [InlineData("sqrt(5)*sin(1 + arctan(2))", "2cos(1) - sin(1)")]
    [InlineData("sqrt(5)*sin(3arctan(2)/2)", "2cos(arctan(2)/2) - sin(arctan(2)/2)")]
    public void NearlySinAndCosOfArctan(string left, string right) => Assert.Equal("refuted", Check($"1 + 10^(-99)*({left})", $"1 + 10^(-99)*({right})"));

    [Theory]
    // True, but nothing here knows the sine of half an angle.
    [InlineData("sin(arctan(4/3)/2)", "1/sqrt(5)")]
    // The square of cos 1 is written as (1 + cos 2)/2, and nothing finds the root of that.
    [InlineData("sin(arccos(sin(1)))", "cos(1)")]
    // ln(1 + 1/pi^2) is ln(1 + pi^2) - 2 ln pi, but the rules for ln, and so those for roots, look only at how the number inside is written.
    [InlineData("cos(arctan(1/pi))", "pi/sqrt(1 + pi^2)")]
    [InlineData("sin(arctan(sin(arctan(2))))", "2/3")]
    // No value.
    [InlineData("sin(arcsin(2))", "2")]
    [InlineData("tan(arctan(ln(-1)))", "ln(-1)")]
    [InlineData("0*tan(2arctan(1))", "0")]
    public void WhereTheRulesForSinAndCosOfArctanEnd(string left, string right) => Assert.Equal("unknown", Check(left, right));

    // Each a is written in the other form too, so that the same arctangent has to be found.
    [Fact] public void WholeMultiples()
    {
        foreach (var a in new[] { "2", "-1/3", "sqrt(2)", "pi" })
            for (var n = 1; n <= 9; n++)
            {
                var (x, y) = ($"arctan({a})", $"arctan({a} + sqrt(3) - 3/sqrt(3))");
                Assert.Equal("proved", Check($"sin({n}*{x} + 1)*sqrt(1 + ({a})^2)", $"sin({n - 1}*{y} + 1) + ({a})*cos({n - 1}*{y} + 1)"));
                Assert.Equal("proved", Check($"cos(1 - {n}*{x})*sqrt(1 + ({a})^2)", $"cos(1 - {n - 1}*{y}) + ({a})*sin(1 - {n - 1}*{y})"));
            }
    }

    // Beyond some size this is too much work, and then nothing is shown. It has to end soon, however large the number is.
    [Fact] public void LargeMultiples()
    {
        foreach (var n in new[] { "1000003", $"(10^50 + 1)", "(10^50 + 1/2)" })
            foreach (var a in new[] { "1/2", "ln(2)", "sqrt(2)" })
                Assert.Equal("unknown", Check($"sin({n}*arctan({a}))*sqrt(1 + ({a})^2)", $"sin({n}*arctan({a}) - arctan({a})) + ({a})*cos({n}*arctan({a}) - arctan({a}))"));
        // Here the two sides have the same sine, so its size does not matter.
        Assert.Equal("proved", Check("sin(1000003arctan(1/2))^2", "1 - cos(1000003arctan(1/2))^2"));
    }

    // pi^101 is too long a product. Here the first sine once had to be known before it was worked out, and so nothing was shown.
    [Fact] public void ASineThatNeedsItself() => AlgebraTest.OnAStackOf(1024, () =>
    {
        var text = "ln((2/(3sqrt(2)) - sin(arctan(pi) + sqrt(2)))*sin(arctan(2) + arctan(10^(-50)*pi*pi^(301/3))))";
        Assert.Equal("proved", Check(text, text + " + sin(arctan(1)) - 1/sqrt(2)"));
    });

    // One inside another, on a small stack.
    [Fact] public void OneInsideAnother() => AlgebraTest.OnAStackOf(1024, () =>
    {
        var text = string.Concat(Enumerable.Repeat("sin(arctan(", 20)) + "1/pi" + string.Concat(Enumerable.Repeat("))", 20));
        Assert.NotEqual("refuted", Check(text, "1/sqrt(20 + pi^2)"));
        Assert.NotEqual("refuted", Check(string.Concat(Enumerable.Repeat("sin(3*arctan(", 15)) + "pi" + string.Concat(Enumerable.Repeat("))", 15)), string.Concat(Enumerable.Repeat("sin(3*arctan(", 15)) + "pi+0*pi" + string.Concat(Enumerable.Repeat("))", 15))));
    });

    // ---- sums of arctangents

    [Theory]
    [InlineData("4arctan(1)", "pi")]
    [InlineData("arctan(-1/3)", "-arctan(1/3)")]
    [InlineData("arctan(-pi)", "-arctan(pi)")]
    [InlineData("arctan(2) + arctan(1/2)", "pi/2")]
    [InlineData("arctan(-2) + arctan(-1/2)", "-pi/2")]
    [InlineData("arctan(ln(2)) + arctan(1/ln(2))", "pi/2")]
    [InlineData("arctan(1) + arctan(2) + arctan(3)", "pi")]
    [InlineData("4arctan(1/5) - arctan(1/239)", "pi/4")]
    [InlineData("44arctan(1/57) + 7arctan(1/239) - 12arctan(1/682) + 24arctan(1/12943)", "pi/4")]
    [InlineData("arctan(1/2) + arctan(1/5) + arctan(1/8)", "pi/4")]
    // Fractions of arctangents and of pi.
    [InlineData("arctan(1)/2 + arctan(2)/2 + arctan(3)/2", "pi/2")]
    [InlineData("arctan(2)/3 + arctan(1/2)/3", "pi/6")]
    [InlineData("10^20*arctan(1/2) + 10^20*arctan(1/3)", "10^20*pi/4")]
    [InlineData("arctan(sqrt(3))", "pi/3")]
    [InlineData("arctan(2 - sqrt(3))", "pi/12")]
    [InlineData("arctan(sqrt(2) - 1)", "pi/8")]
    [InlineData("arctan(sqrt(1 - 2/sqrt(5)))", "pi/10")]
    // arcsin and arccos.
    [InlineData("arcsin(1/2)", "pi/6")]
    [InlineData("arcsin(-1)", "-pi/2")]
    [InlineData("arccos(1/sqrt(2))", "pi/4")]
    [InlineData("arccos(-1)", "pi")]
    [InlineData("arcsin(3/5)", "arctan(3/4)")]
    [InlineData("arcsin(3/5)", "2arctan(1/3)")]
    [InlineData("arccos(-1/3)", "pi - arccos(1/3)")]
    [InlineData("arcsin(1/pi)", "arctan(1/(pi*sqrt(1 - 1/pi^2)))")]
    [InlineData("arcsin(3/5) + arcsin(4/5)", "pi/2")]
    // Something else in the sum.
    [InlineData("arctan(tan(1))", "1")]
    [InlineData("arctan(tan(2))", "2 - pi")]
    [InlineData("arctan(tan(pi/7))", "pi/7")]
    [InlineData("arctan((ln(2) + 2 - sqrt(3))/(1 - ln(2)*(2 - sqrt(3))))", "arctan(ln(2)) + pi/12")]
    [InlineData("arctan(2) + ln(4) + arctan(1/2)", "pi/2 + 2ln(2)")]
    [InlineData("arctan(2)*pi*sqrt(2)*sqrt(3) + arctan(1)", "arctan(2)*pi*sqrt(6) + pi/4")]
    // Part of something else.
    [InlineData("ln(2)*arctan(1)", "ln(2)*pi/4")]
    [InlineData("ln(2)*arctan(1) + ln(3)*arctan(2) + ln(3)*arctan(1/2) + arctan(3)", "ln(2)*pi/4 + ln(3)*pi/2 + pi/2 - arctan(1/3)")]
    [InlineData("pi*arctan(1)", "pi^2/4")]
    [InlineData("arctan(1)/pi", "1/4")]
    [InlineData("1/arctan(1)", "4/pi")]
    [InlineData("1/pi + arctan(tan(3/2))", "1/pi + 3/2")]
    [InlineData("arctan(1)*arctan(2)", "pi*arctan(2)/4")]
    [InlineData("arctan(2)*arctan(3) + arctan(2)*arctan(1/3)", "arctan(2)*pi/2")]
    [InlineData("exp(4arctan(1))", "exp(pi)")]
    [InlineData("exp(4arctan(1)) + 4arctan(1)", "exp(pi) + pi")]
    [InlineData("sin(4arctan(1)/7)", "sin(pi/7)")]
    [InlineData("tan(4arctan(1)/7)*ln(2)", "tan(pi/7)*ln(2)")]
    [InlineData("arctan(arctan(1))", "arctan(pi/4)")]
    public void SumsOfArctan(string left, string right)
    {
        Assert.Equal("proved", Check(left, right));
        Assert.Equal("proved", Check($"1 + 10^(-99)*({left})", $"1 + 10^(-99)*({right})"));
        Assert.Equal("refuted", Check($"1 + 10^(-99)*({left})", $"1 + 10^(-99)*({right} + 10^(-40))"));
    }

    // The sine of the difference is 0 in the first ones. In the others a sign or a number is changed. Hidden behind 10^(-99), so that only algebra could show it.
    [Theory]
    [InlineData("arctan(1) + arctan(2) + arctan(3)", "0")]
    [InlineData("arctan(1) + arctan(2) + arctan(3)", "2pi")]
    [InlineData("arctan(2) + arctan(3)", "-pi/4")]
    [InlineData("arctan(tan(2))", "2")]
    [InlineData("4arctan(1)", "0")]
    [InlineData("4arctan(1)", "2pi")]
    [InlineData("ln(2)*4arctan(1)", "ln(2)*2pi")]
    [InlineData("arctan(1)/5 + arctan(2)/5 + arctan(3)/5", "0")]
    [InlineData("arccos(-1/3) + arccos(1/3)", "0")]
    [InlineData("arctan(2) + arctan(1/2)", "-pi/2")]
    [InlineData("arctan(-2)", "arctan(2)")]
    [InlineData("arctan(2) + arctan(1/2)", "pi/3")]
    [InlineData("arctan(1)", "pi/4 + arctan(10^(-50))")]
    [InlineData("ln(2)*arctan(1) + ln(3)*arctan(2) + ln(3)*arctan(1/2)", "ln(3)*pi/4 + ln(2)*pi/2")]
    [InlineData("ln(2)*arctan(1)", "ln(2)*pi/4 + ln(3)")]
    [InlineData("arctan(1)*arctan(2)", "pi*arctan(3)/4")]
    [InlineData("ln(2)*arctan(1)", "pi/4")]
    // A power of e beside an angle that is 0.
    [InlineData("arctan(1) + sqrt(pi)", "pi/4")]
    [InlineData("arctan(1) + exp(1)", "pi/4")]
    [InlineData("ln(2)*arctan(1) + ln(2)*exp(1)", "ln(2)*pi/4")]
    public void NearlySumsOfArctan(string left, string right) => Assert.Equal("refuted", Check($"1 + 10^(-99)*({left})", $"1 + 10^(-99)*({right})"));

    // x - x is 0, but with x = 10^40 pi an enclosure of 64 binary digits only shows that it is between -10^21 and 10^21, and so the arctangent between -pi/2 and pi/2.
    // Here the sine of twice the difference is 0, and its enclosure contains 0. But that goes beyond 3, or below -3.
    [Theory]
    [InlineData("arctan(2 + 10^40*pi - 10^40*pi) + arctan(1/2)", "refuted")]
    [InlineData("arctan(-2 + 10^40*pi - 10^40*pi) + arctan(-1/2)", "refuted")]
    [InlineData("arctan(2 + 10^40*pi - 10^40*pi) - arctan(2)", "proved")]
    public void WhereTheEnclosureIsWide(string left, string status) => Assert.Equal(status, Check(left, "0"));

    // x is just above pi, so arctan(tan x) is x - pi, just above 0. The sine of the difference from x is 0, and that difference is -pi.
    // x is a power of e, and a sum that has one is not looked at.
    [Fact] public void WithARootBesideIt()
    {
        var x = "sqrt(pi + 67280117474995653803718476166/10^28)";
        Assert.Equal("refuted", Check($"1 + 10^(-99)*arctan(tan({x}))", $"1 + 10^(-99)*{x}"));
        Assert.Equal("unknown", Check($"arctan(tan({x}))", $"{x} - pi"));
        // The root of a fraction is a coefficient, and those can be anything where they do not stand before an arctangent.
        Assert.Equal("proved", Check("arctan(tan(sqrt(2)))", "sqrt(2)"));
        // The root is in each part of the difference, so it is taken out.
        Assert.Equal("proved", Check("sqrt(2)*arctan(1)", "sqrt(2)*pi/4"));
    }

    [Theory]
    // True, but it is (arctan 1 - pi/4)(arctan 1 + pi/4), and no factors are looked for.
    [InlineData("arctan(1)^2", "pi^2/16")]
    // True, but the root of a fraction before an arctangent is a coefficient, and only fractions are taken out.
    [InlineData("sqrt(2)*arctan(1)", "pi/sqrt(8)")]
    // The square of cos 1 is written as (1 + cos 2)/2, and nothing finds the root of that.
    [InlineData("arcsin(sin(1))", "1")]
    [InlineData("ln(arctan(1))", "ln(pi) - ln(4)")]
    // With the rules for sines, sums of arctangents are not looked at. This needs both.
    [InlineData("sin(4arctan(1)/7)*cos(1) + cos(pi/7)*sin(1)", "sin(pi/7 + 1)")]
    // No value.
    [InlineData("arctan(ln(0)) + arctan(-ln(0))", "0")]
    [InlineData("arcsin(2) + arccos(2)", "pi/2")]
    [InlineData("0*arctan(1/(4arctan(1) - pi))", "0")]
    [InlineData("arctan(sqrt(2)/0^pi) + arctan(0^pi/sqrt(2))", "pi/2")]
    public void WhereTheRulesForSumsOfArctanEnd(string left, string right) => Assert.Equal("unknown", Check(left, right));

    // Each step of 2 pi/n in this sum of n arctangents gives the same sine. Only one of them is right.
    [Fact] public void OnlyOneMultipleOfPi()
    {
        for (var n = 1; n <= 9; n++)
            for (var k = -5; k <= 5; k++)
                Assert.Equal(k == 0 ? "proved" : "refuted", Check($"1 + 10^(-99)*({n}*arctan(5) + {n}*arctan(1/5))", $"1 + 10^(-99)*({n}*pi/2 + {k}*pi)"));
    }

    // Fifteen arctangents of fractions, each with the one of its inverse.
    [Fact] public void ManyArctangents()
    {
        var text = string.Join(" + ", Enumerable.Range(2, 15).Select(k => $"arctan({k}) + arctan(1/{k})"));
        Assert.Equal("proved", Check(text, "15pi/2"));
        Assert.Equal("refuted", Check($"1 + 10^(-99)*({text})", "1 + 10^(-99)*(13pi/2)"));
    }

    // The numbers are about 10^(-58), so every two of these sines are compared by algebra. Asking for the sine of each difference is too much work, and here it is not needed.
    [Fact] public void ProvedWithoutSums()
    {
        string Text(string x) => string.Concat(Enumerable.Repeat("sin(3*arctan(", 8)) + x + string.Concat(Enumerable.Repeat("))", 8));
        Assert.Equal("proved", Check(Text("7/(10^60/3)"), Text("7/(10^60/3) + 0*pi")));
    }

    // While the sine of one sum is worked out, other sums have to be compared, and each of these has a sine too.
    [Fact] public void SumsInsideEachOther() => AlgebraTest.OnAStackOf(1024, () =>
    {
        var (x, y) = ("1/pi", "1/pi");
        for (var k = 0; k < 12; k++) (x, y) = ($"(arctan({x}) + arctan({k + 2}))", $"(pi/2 - arctan(1/{k + 2}) + arctan({y}))");
        Assert.NotEqual("refuted", Check(x, y));
        Assert.Equal("refuted", Check($"1 + 10^(-99)*{x}", $"1 + 10^(-99)*({y} + pi)"));
    });

    [Theory]
    // The arctangent holds 38 functions, one in the other, and its enclosure is asked for again and again. This took 13 seconds when that counted as one step.
    [InlineData("ln(3+arctan(", "))")]
    // And this 47 seconds, as the sums of arctangents also had all their steps again after the rules for sines had used theirs.
    [InlineData("sin(9^70*arctan(9^70*", "))")]
    public void ManyFunctionsInOneAnother(string before, string after)
    {
        var angle = "2";
        for (var i = 0; i < 19; i++) angle = before + angle + after;
        // The product of the first 30 primes.
        var sum = $"10^(-9)*arctan({angle})*ln(31610054640417607788145206291543662493274686990)^2";
        var time = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal("refuted", Check($"1+10^(-99)*(exp(0+{sum})+exp(1+{sum})+exp(2+{sum}))", $"1+10^(-99)*(exp(3+{sum})+exp(4+{sum})+exp(5+{sum}))"));
        Assert.True(time.Elapsed < TimeSpan.FromSeconds(30), $"{time.Elapsed}");
    }
}
