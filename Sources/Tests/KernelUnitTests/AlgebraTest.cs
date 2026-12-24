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
    [InlineData("(e + pi)*(e - pi)", "e^2 - pi^2")]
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
    [InlineData("sin(1)^2 + cos(1)^2", "1", "unknown")]
    [InlineData("sin(pi)", "0", "unknown")]
    // These have no value, so they are not equal to anything, not even to themselves.
    [InlineData("ln(-1)", "ln(-1)", "unknown")]
    [InlineData("0*(1/(pi - pi))", "0", "unknown")]
    [InlineData("(pi - pi)/(pi - pi)", "1", "unknown")]
    [InlineData("pi*ln(0) - pi*ln(0)", "0", "unknown")]
    public void NotShownEqual(string left, string right, string status) => Assert.Equal(status, Check(left, right));

    // 25 roots are too many for the bound, and 2^25 choices of signs.
    [Fact] public void ManyRoots() { var text = string.Join("+", Enumerable.Range(2, 25).Select(n => $"sqrt({n})")); Assert.Equal("proved", Check(text, text)); }

    // ---- rules for ln

    [Theory]
    [InlineData("ln(4)", "2ln(2)")]
    [InlineData("ln(12)", "2ln(2) + ln(3)")]
    [InlineData("ln(2/9)", "ln(2) - 2ln(3)")]
    [InlineData("ln(1)", "0")]
    [InlineData("ln(8)/ln(2)", "3")]
    [InlineData("ln(9)/ln(3)", "ln(4)/ln(2)")]
    [InlineData("ln(10007*10009) - ln(10009*10007)", "0")]
    [InlineData("ln(2*9973*10007)", "ln(2) + ln(9973) + ln(10007)")]
    [InlineData("ln(2pi)", "ln(2) + ln(pi)")]
    [InlineData("ln(pi/3)", "ln(pi) - ln(3)")]
    [InlineData("ln(pi^3)", "3ln(pi)")]
    [InlineData("ln(sqrt(2))", "ln(2)/2")]
    [InlineData("ln(sqrt(pi*ln(3)))", "(ln(pi) + ln(ln(3)))/2")]
    [InlineData("ln(1/(sqrt(2) + 1))", "-ln(sqrt(2) + 1)")]
    [InlineData("ln(e)", "1")]
    [InlineData("ln(e^(pi + 1))", "pi + 1")]
    [InlineData("ln(2^(1/3))", "ln(2)/3")]
    [InlineData("sin(ln(4))", "sin(2ln(2))")]
    public void RulesForLn(string left, string right) => Assert.Equal("proved", Check(left, right));

    [Theory]
    // Both parts are below 0. The product is not, so its ln has a value, but those of the parts have none.
    [InlineData("ln((-2)*(-pi))", "ln(2pi)", "proved")]
    [InlineData("ln((-pi)/(-2))", "ln(pi) - ln(2)", "proved")]
    [InlineData("ln((-2)*(-pi))", "ln(-2) + ln(-pi)", "unknown")]
    [InlineData("ln((-pi)/(-2))", "ln(-pi) - ln(-2)", "unknown")]
    [InlineData("ln((-pi)*(-pi))", "2ln(-pi)", "unknown")]
    [InlineData("ln((-ln(3))*(-pi))", "ln((-pi)*(-ln(3)))", "proved")]
    // ln(4) is 2 ln(2), but the rules look only at how the number inside is written.
    [InlineData("ln(ln(4))", "ln(2) + ln(ln(2))", "unknown")]
    // Nothing above 10,000 is looked for as a divisor.
    [InlineData("ln(10007*10009)", "ln(10007) + ln(10009)", "unknown")]
    [InlineData("ln(-2)", "ln(2)", "unknown")]
    // Close, but not equal.
    [InlineData("ln(4)", "2ln(2 + 10^(-99))", "refuted")]
    [InlineData("ln(4 + 10^(-99))", "2ln(2)", "refuted")]
    [InlineData("pi + 10^(-99)*ln(10007)", "pi + 10^(-99)*ln(10009)", "refuted")]
    [InlineData("ln(2^(1/3)) + 10^(-99)", "ln(2)/3", "refuted")]
    public void WhereTheRulesForLnEnd(string left, string right, string status) => Assert.Equal(status, Check(left, right));

    // ---- rules for powers of e and for roots

    [Theory]
    [InlineData("e^2", "e*e")]
    [InlineData("exp(pi)*exp(ln(3))", "3exp(pi)")]
    [InlineData("exp(1/3)*exp(1/2)", "exp(5/6)")]
    [InlineData("exp(pi)*exp(-pi)", "1")]
    [InlineData("exp(2) - 1", "(e - 1)*(e + 1)")]
    [InlineData("1/exp(pi)", "exp(-pi)")]
    [InlineData("exp((pi + 1)^2)", "exp(pi^2)*exp(2pi)*e")]
    [InlineData("e^(ln(2))", "2")]
    [InlineData("e^(-ln(2))", "1/2")]
    [InlineData("e^(2ln(pi) + 1)", "e*pi^2")]
    [InlineData("e^(ln(pi)/pi)", "pi^(1/pi)")]
    [InlineData("2^(1/3)*2^(2/3)", "2")]
    [InlineData("2^(1/3)*4^(1/3)", "2")]
    [InlineData("(2^(1/3))^3", "2")]
    [InlineData("54^(1/3)", "3*2^(1/3)")]
    [InlineData("4^(1/3)", "2^(2/3)")]
    [InlineData("8^(1/6)", "sqrt(2)")]
    [InlineData("2^(-1/6)*pi", "pi*2^(1/3)/sqrt(2)")]
    [InlineData("(2^(1/3) - 1)*(4^(1/3) + 2^(1/3) + 1)", "1")]
    [InlineData("sqrt(sqrt(3))", "3^(1/4)")]
    [InlineData("2^(5/12)", "2^(2/3)/2^(1/4)")]
    [InlineData("pi*5^(3/8)", "pi*sqrt(sqrt(5))*sqrt(sqrt(sqrt(5)))")]
    [InlineData("7^(1/32)*7^(1/32)", "7^(1/16)")]
    [InlineData("2^pi*3^pi", "6^pi")]
    [InlineData("(exp(2) + 1)^4*(exp(2) + 1)^(-13/3)", "(exp(2) + 1)^(-1/3)")]
    [InlineData("sqrt(pi)*sqrt(pi)", "pi")]
    [InlineData("sqrt(4pi)", "2sqrt(pi)")]
    [InlineData("sqrt(2pi)", "sqrt(2)*sqrt(pi)")]
    [InlineData("pi/sqrt(pi)", "sqrt(pi)")]
    [InlineData("sqrt(exp(2))", "e")]
    [InlineData("sqrt((1 - pi)*(1 - pi))", "pi - 1")]
    [InlineData("(sqrt(pi) + 1)*(sqrt(pi) - 1)", "pi - 1")]
    [InlineData("ln(sqrt(pi)*sqrt(pi))", "ln(pi)")]
    [InlineData("e^(ln((1 - pi)*(2 - pi)))", "(pi - 1)*(pi - 2)")]
    [InlineData("e^(ln((1 - pi)*(1 - sqrt(2)))/2)*sqrt(pi - 1)", "(pi - 1)*sqrt(sqrt(2) - 1)")]
    public void RulesForPowersOfE(string left, string right) => Assert.Equal("proved", Check(left, right));

    [Theory]
    // The root of a square is not below 0.
    [InlineData("sqrt((1 - pi)*(1 - pi))", "1 - pi", "refuted")]
    [InlineData("10^(-99)*sqrt((1 - pi)*(1 - pi))", "10^(-99)*(1 - pi)", "refuted")]
    [InlineData("10^(-99)*e^(ln((1 - pi)*(-1)))", "10^(-99)*(1 - pi)", "refuted")]
    [InlineData("pi + 10^(-99)*2^(1/3)", "pi + 10^(-99)*2^(2/3)", "refuted")]
    [InlineData("pi + 10^(-99)*exp(1/3)", "pi + 10^(-99)*exp(1/2)", "refuted")]
    [InlineData("exp(pi)*exp(ln(2))", "exp(pi)*(2 + 10^(-99))", "refuted")]
    [InlineData("1 + 10^(-99)*pi*exp(1/3)*exp(1/2)", "1 + 10^(-99)*ln(3)*exp(1/6)*exp(2/3)", "refuted")]
    [InlineData("1 + 10^(-99)*pi*2^(5/6)", "1 + 10^(-99)*pi*2^(7/12)", "refuted")]
    [InlineData("1 + 10^(-99)*10^(-99)*e^(101ln(pi))", "1 + 10^(-99)*10^(-99)*e^(102ln(pi))", "refuted")]
    [InlineData("1 + 10^(-99)*sin(1 - pi)", "1 + 10^(-99)*sin(pi - 1)", "refuted")]
    // The number under the root is the square of -10^(-40), and 64 binary digits do not show that this is below 0.
    [InlineData("1 + 10^(-99)*sqrt((pi - pi - 10^(-40))*(pi - pi - 10^(-40)))", "1 + 10^(-99)*(pi - pi - 10^(-40))", "refuted")]
    // No value.
    [InlineData("e^(ln(-2))", "-2", "unknown")]
    [InlineData("sqrt(-pi)*sqrt(-pi)", "-pi", "unknown")]
    [InlineData("0^pi*0", "0", "unknown")]
    [InlineData("(-8)^(1/3)", "-2", "unknown")]
    // 0 cannot be told from a small number, so the root of it stays a letter.
    [InlineData("sqrt(pi - pi)", "0", "unknown")]
    public void WhereTheRulesForPowersEnd(string left, string right, string status) => Assert.Equal(status, Check(left, right));

    // x = e^(1/2^30), and that times itself 30 times over is e. There are 2^30 parts, but only 30 different ones.
    [Fact] public void LnOfAPartThatOccursOften() => Assert.Equal(Sign.Zero, Decide.SignOf(Ln(Enumerable.Range(0, 30).Aggregate(Exp(new Rational(1, 1 << 30)), (x, _) => x * x)) - 1));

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
