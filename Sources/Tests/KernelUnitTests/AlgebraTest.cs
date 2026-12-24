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

public class AlgebraTest
{
    private static string? Check(string left, string right) => (string?)JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = "=", ["right"] = right }.ToJsonString()))!["status"];

    [Theory]
    [InlineData("ln(2)", "ln(2)")]
    [InlineData("(pi + 1)^2", "pi^2 + 2pi + 1")]
    [InlineData("(e + pi)*(e - pi)", "e^2 - pi^2", "unknown")] // e^2 is read as the function e^x of 2, which is not e times e by algebra alone
    [InlineData("(e + pi)*(e - pi)", "e*e - pi^2")]
    [InlineData("pi*sin(1) - 3pi", "pi*(sin(1) - 3)")]
    // Fractions.
    [InlineData("1/pi + 1/ln(2)", "(pi + ln(2))/(pi*ln(2))")]
    [InlineData("(pi^2 - 1)/(pi - 1)", "pi + 1")]
    [InlineData("1/(1/pi)", "pi")]
    [InlineData("1/(pi + 1) - 1/(pi + 2)", "1/((pi + 1)*(pi + 2))")]
    // Coefficients with roots.
    [InlineData("sqrt(2)*pi*sqrt(3)", "sqrt(6)*pi")]
    [InlineData("(pi + sqrt(2))*(pi - sqrt(2))", "pi^2 - 2")]
    [InlineData("(sqrt(2) + sqrt(3) - sqrt(5 + 2sqrt(6)))*pi + 1", "1")]
    // The same function of equal numbers.
    [InlineData("ln(sqrt(2)*sqrt(2))", "ln(2)")]
    [InlineData("sin((pi + 1)^2)", "sin(pi^2 + 2pi + 1)")]
    [InlineData("cos(sin(1 + ln(2)))", "cos(sin(ln(2) + 1))")]
    [InlineData("sqrt(pi + 1)", "sqrt(1 + pi)")]
    public void Equal(string left, string right, string status = "proved") => Assert.Equal(status, Check(left, right));

    // Each pair is very close, or equal by a rule that algebra does not know.
    [Theory]
    [InlineData("ln(2)", "ln(2 + 10^(-99)*10^(-99)*10^(-99))", "refuted")]
    [InlineData("pi*(1 + 10^(-99)*10^(-99)*10^(-99))", "pi", "refuted")]
    [InlineData("sin(1)", "cos(1)", "refuted")]
    [InlineData("pi*sqrt(2)", "pi*(sqrt(2) + 10^(-99)*sqrt(3))", "refuted")]
    [InlineData("pi*(sqrt(2) + 10^(-99)*sqrt(3))", "pi*sqrt(2)", "refuted")]
    [InlineData("pi + 10^(-99)*sin(1)", "pi + 10^(-99)*cos(1)", "refuted")]
    [InlineData("ln(4)", "2ln(2)", "unknown")]
    [InlineData("sin(1)^2 + cos(1)^2", "1", "unknown")]
    [InlineData("sqrt(pi)*sqrt(pi)", "pi", "unknown")]
    [InlineData("sin(pi)", "0", "unknown")]
    // These have no value, so they are not equal to anything, not even to themselves.
    [InlineData("ln(-1)", "ln(-1)", "unknown")]
    [InlineData("0*(1/(pi - pi))", "0", "unknown")]
    [InlineData("(pi - pi)/(pi - pi)", "1", "unknown")]
    [InlineData("pi*ln(0) - pi*ln(0)", "0", "unknown")]
    public void NotShownEqual(string left, string right, string status) => Assert.Equal(status, Check(left, right));

    // 25 roots are too many for the bound, and 2^25 choices of signs.
    [Fact] public void ManyRoots() { var text = string.Join("+", Enumerable.Range(2, 25).Select(n => $"sqrt({n})")); Assert.Equal("proved", Check(text, text)); }

    // The same functions inside each other, 20 deep, with their arguments in another order.
    [Fact] public void FunctionsInsideEachOther() => Assert.Equal("proved", Check(string.Concat(Enumerable.Repeat("ln(1+", 20)) + "pi" + new string(')', 20), string.Concat(Enumerable.Repeat("ln(", 20)) + "pi" + string.Concat(Enumerable.Repeat("+1)", 20))));

    // Its coefficients have parts that occur very often. Counted each time, this would never end.
    [Fact] public void CoefficientsWithPartsInCommon() => Assert.Equal("proved", Check("(pi+sqrt(2)+sqrt(3))^30", "(sqrt(3)+pi+sqrt(2))^30"));

    [Fact] public void TooMuchWork() { var text = "(" + string.Join("+", Enumerable.Range(2, 20).Select(n => $"ln({n})")) + ")^20"; Assert.Equal("unknown", Check(text, "1*" + text + "*1 + 0*pi")); }

    // Two numbers without a bound of their own, and without a letter: these must not send the question round in circles.
    [Fact] public void AFractionThatIsTooLongForTheBound() => Assert.NotEqual(Sign.Zero, Decide.SignOf(Enumerable.Range(0, 15).Aggregate((Term)new Rational(1, 3), (x, _) => x * x) + new Rational(1, 7)));
    [Fact] public void ADifferenceOfLongFractions()
    {
        var x = Enumerable.Range(0, 14).Aggregate((Term)new Rational(1, 3), (y, _) => y * y);
        Assert.Contains(Decide.SignOf(x - x), new[] { Sign.Unknown, Sign.Zero });
    }
}
