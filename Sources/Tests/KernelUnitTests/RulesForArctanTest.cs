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
}
