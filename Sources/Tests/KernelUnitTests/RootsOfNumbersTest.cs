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

/// <summary>The coefficients of the algebra are fractions. The root of a number is a power of e: sqrt(2) = e^((ln 2)/2).</summary>
public class RootsOfNumbersTest
{
    private static string Ask(string first, string left, string second, string right, string letters = "xab")
    {
        var request = new JsonObject { [first] = left, [second] = right, ["for_all"] = new JsonArray([.. letters.Select(letter => (JsonNode)letter.ToString())]) };
        if (first == "left") request["relation"] = "=";
        return (string)JsonNode.Parse(Claims.Check(request.ToJsonString()))!["status"]!;
    }

    // Each claim as it is, and with a difference that no enclosure sees, so that the algebra has to refuse it.
    [Theory]
    [InlineData("sqrt(2)*x*sqrt(6)", "sqrt(3)*2*x", "sqrt(3)*x")]
    [InlineData("x/(sqrt(3)-sqrt(2))", "x*(sqrt(3)+sqrt(2))", "x*(sqrt(3)-sqrt(2))")]
    [InlineData("(x+sqrt(2))^4*(x-sqrt(2))^4", "(x^2-2)^4", "(x^2+2)^4")]
    [InlineData("8^(1/6)*sqrt(x)", "sqrt(2*x)", "sqrt(3*x)")]
    [InlineData("sqrt(1/2+a^2/2)", "sqrt(1+a^2)/sqrt(2)", "sqrt(1+a^2)*sqrt(2)")]
    // The sine of x + k pi/12 has roots of numbers in it, and so has a product of two of them.
    [InlineData("sqrt(2)*sin(x+pi/4)", "sin(x)+cos(x)", "sin(x)-cos(x)")]
    [InlineData("4*sin(x+pi/12)", "(sqrt(6)+sqrt(2))*sin(x)+(sqrt(6)-sqrt(2))*cos(x)", "(sqrt(6)-sqrt(2))*sin(x)+(sqrt(6)+sqrt(2))*cos(x)")]
    [InlineData("2*sin(x+pi/3)*sin(a)", "cos(x-a+pi/3)-cos(x+a+pi/3)", "cos(x-a+pi/3)+cos(x+a+pi/3)")]
    [InlineData("2*sin(x+pi/4)*cos(a+pi/12)", "sin(x+a+pi/3)+sin(x-a+pi/6)", "sin(x+a+pi/3)-sin(x-a+pi/6)")]
    [InlineData("4*cos(x+pi/8)^2", "2+sqrt(2)*(cos(2*x)-sin(2*x))", "2+sqrt(2)*(cos(2*x)+sin(2*x))")]
    [InlineData("sin(x+pi/3)^2+sin(x)^2+sin(x-pi/3)^2", "3/2", "1/2")]
    // Below the line there is the square of 1 + sqrt(1 - x^2), and that has to be worked out before pi/2 is seen in the angle.
    [InlineData("sin(x*(sin(arcsin(x))^2+cos(arcsin(x))^2)+pi/2)", "cos(x)", "sin(x)")]
    [InlineData("x*arctan(tan(sqrt(2)))", "x*sqrt(2)", "x*sqrt(3)")]
    [InlineData("x*arctan(tan(sqrt(2)-pi/3))", "x*(sqrt(2)-pi/3)", "x*(sqrt(2)+pi/3)")]
    // sqrt(10007^2), where 10007 is a prime.
    [InlineData("x*sqrt(100140049)", "10007*x", "10009*x")]
    [InlineData("x*arccos(10007/sqrt(10007^2+10009^2))", "x*arctan(10009/10007)", "x*arctan(10007/10009)")]
    // To compare the exponents, sin(pi/8)^2 is worked out, and that brings a sqrt(2). It has to be the same as the one on the right.
    [InlineData("e^(sin(pi/8)^2*x)", "e^((2-sqrt(2))/4*x)", "e^((2+sqrt(2))/4*x)")]
    // The square of the first part is e^(ln 2 + 2/x). The exponent gets one denominator, and the 2 is still taken out of it.
    [InlineData("(sqrt(2)*e^(1/x)+1)^2", "2*e^(2/x)+2*sqrt(2)*e^(1/x)+1", "2*e^(2/x)+sqrt(2)*e^(1/x)+1")]
    // Equal numbers have the same logarithm, also where one has a denominator and the other has none.
    [InlineData("ln((x^2-1)/(x-1)+2)", "ln(x+3)", "ln(x+4)")]
    [InlineData("ln((x+1)^2+5/2)", "ln(((x^2-1)/(x-1))^2+5/2)", "ln(((x^2-1)/(x+1))^2+5/2)")]
    [InlineData("ln((1-x^2)/(x-1)+4)", "ln(3-x)", "ln(4-x)")]
    // cos(arcsin(x)) is the root itself here, and not a quotient that is equal to it.
    [InlineData("ln(x*(sin(arcsin(x))^2+cos(arcsin(x))^2)+2)", "ln(x+2)", "ln(x+3)")]
    [InlineData("ln(cos(arcsin(x))+2)", "ln(sqrt(1-x^2)+2)", "ln(sqrt(1+x^2)+2)")]
    // The sum of these arctangents and pi is 0. The arguments are compared before anything is split.
    [InlineData("x*ln(2+arctan(1/2)+arctan(1/3)-pi/4)", "x*ln(2)", "x*ln(3)")]
    [InlineData("cos(x+arctan(e)+arctan(1/e)-pi/2)", "cos(x)", "sin(x)")]
    [InlineData("x*arctan(tan(cos(1)))", "x*cos(1)", "x*sin(1)")]
    public void Equal(string left, string right, string other)
    {
        Assert.Equal("proved", Ask("left", left, "right", right));
        const string Tiny = "10^(-99)*10^(-99)*10^(-99)*10^(-99)";
        Assert.Equal("proved", Ask("left", $"1+{Tiny}*({left})", "right", $"1+{Tiny}*({right})"));
        Assert.Equal("unknown", Ask("left", $"1+{Tiny}*({left})", "right", $"1+{Tiny}*({other})"));
    }

    [Theory]
    [InlineData("xabfu", "arctan(sqrt(a)*tan(u+f*x)/sqrt(a+b+b*tan(u+f*x)^2))/(a^(5/2)*f)-1/3*b*(5*a+3*b)*tan(u+f*x)/(a^2*(a+b)^2*f*sqrt(a+b+b*tan(u+f*x)^2))-1/3*b*tan(u+f*x)/(a*(a+b)*f*(a+b+b*tan(u+f*x)^2)^(3/2))", "1/(a+b*(1/cos(u+f*x))^2)^(5/2)")]
    [InlineData("xan", "-1/32*a^5*(x-sqrt(a+x^2))^(-5+n)/(5-n)-5/32*a^4*(x-sqrt(a+x^2))^(-3+n)/(3-n)-5/16*a^3*(x-sqrt(a+x^2))^(-1+n)/(1-n)+5/16*a^2*(x-sqrt(a+x^2))^(1+n)/(1+n)+5/32*a*(x-sqrt(a+x^2))^(3+n)/(3+n)+1/32*(x-sqrt(a+x^2))^(5+n)/(5+n)", "(a+x^2)^2*(x-sqrt(a+x^2))^n")]
    // There are many roots here to compare, and that must not take all of the work.
    [InlineData("xabcdu", "(ln((1+1/2*(b*d-2*a*u+(2*c*d-b*u)*x)/(sqrt(c*d^2-b*d*u+a*u^2)*sqrt(a+b*x+c*x^2)))/(1-(1/2*(b*d-2*a*u+(2*c*d-b*u)*x)/(sqrt(c*d^2-b*d*u+a*u^2)*sqrt(a+b*x+c*x^2)))))/2)/sqrt(c*d^2-b*d*u+a*u^2)", "1/((d+u*x)*sqrt(a+b*x+c*x^2))")]
    public void LongAntiderivatives(string letters, string antiderivative, string of) => Assert.Equal("proved", Ask("antiderivative", antiderivative, "of", of, letters));

    // sqrt(5 + 2 sqrt(6)) = sqrt(3) + sqrt(2), as 5^2 - 24 is the square of 1. And (sqrt(2) + 1) (sqrt(2) - 1) = 2 - 1.
    [Theory]
    [InlineData("sqrt(5+2*sqrt(6))", "sqrt(3)+sqrt(2)", "sqrt(3)-sqrt(2)")]
    [InlineData("sqrt(5-2*sqrt(6))", "sqrt(3)-sqrt(2)", "sqrt(2)-sqrt(3)")]
    [InlineData("sqrt(2+sqrt(3))*sqrt(2-sqrt(3))", "1", "-1")]
    [InlineData("sqrt(3-sqrt(5))", "(sqrt(10)-sqrt(2))/2", "(sqrt(10)+sqrt(2))/2")]
    [InlineData("sqrt(sqrt(5)+3)", "(sqrt(10)+sqrt(2))/2", "(sqrt(10)-sqrt(2))/2")]
    [InlineData("sqrt(2/(3+sqrt(5)))", "(sqrt(5)-1)/2", "(sqrt(5)+1)/2")]
    [InlineData("sqrt(1/5*(9-4*sqrt(5)))", "1-2/sqrt(5)", "2/sqrt(5)-1")]
    [InlineData("sqrt(sqrt(17+12*sqrt(2)))", "1+sqrt(2)", "2-sqrt(2)")]
    [InlineData("sqrt(sqrt(2)-1)*sqrt(sqrt(2)+1)", "1", "-1")]
    [InlineData("sqrt(3+sqrt(7))*sqrt(3-sqrt(7))", "sqrt(2)", "-sqrt(2)")]
    [InlineData("sqrt(3+sqrt(3))", "3^(1/4)*sqrt(1+sqrt(3))", "3^(1/4)*sqrt(sqrt(3)-1)")]
    [InlineData("1/sqrt((1+sqrt(5))/2)", "sqrt((sqrt(5)-1)/2)", "sqrt((sqrt(5)+1)/2)")]
    [InlineData("ln((3-sqrt(5))/2)", "2*ln((sqrt(5)-1)/2)", "2*ln((sqrt(5)+1)/2)")]
    // sqrt(4/3) + 1 = (2 + sqrt(3))/sqrt(3), and 2 + sqrt(3) is the square of sqrt(3/2) + sqrt(1/2).
    [InlineData("ln(sqrt(4/3)+1)", "2*ln(1+sqrt(3))-ln(12)/2", "2*ln(sqrt(3)-1)-ln(12)/2")]
    // Equal numbers have the same logarithm, also where the first is split into ln(10 + 6 sqrt(2)) - 2 ln(1 + sqrt(2)).
    [InlineData("sqrt(1/(1+sqrt(2))^2+3)", "sqrt((sqrt(2)-1)^2+3)", "sqrt((sqrt(2)+1)^2+3)")]
    // The left side is read as sqrt(10) (sqrt(7)/7 + 1).
    [InlineData("ln(sqrt(10)/sqrt(7)+sqrt(10))", "ln(sqrt(10/7)+sqrt(10))", "ln(sqrt(10)-sqrt(10/7))")]
    [InlineData("ln(sqrt(6)-sqrt(2))", "ln(2)*3/2-ln(1+sqrt(3))", "ln(2)*3/2+ln(1+sqrt(3))")]
    public void RootsInRoots(string left, string right, string other)
    {
        Assert.Equal("proved", Ask("left", $"x*{left}", "right", $"x*({right})"));
        const string Tiny = "10^(-99)*10^(-99)*10^(-99)*10^(-99)";
        Assert.Equal("proved", Ask("left", $"1+x*{Tiny}*{left}", "right", $"1+x*{Tiny}*({right})"));
        Assert.Equal("unknown", Ask("left", $"1+x*{Tiny}*{left}", "right", $"1+x*{Tiny}*({other})"));
    }

    [Theory]
    // The sign of the second part is that of x.
    [InlineData("1+10^(-99)*10^(-99)*sqrt(5+2*sqrt(6)*abs(x)/x)", "1+10^(-99)*10^(-99)*(sqrt(3)+sqrt(2))")]
    // Let t = 10^(-60). The second part is so small that no enclosure shows its sign. Its square is 1 - (1 - t)^2, and without the sign the root would be sqrt((1 + (1 - t))/2).
    [InlineData("1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*sqrt(1+sqrt(2*10^(-60)-10^(-60)*10^(-60)))", "1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*sqrt(1-10^(-60)/2)")]
    [InlineData("1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*sqrt(1-sqrt(2*10^(-60)-10^(-60)*10^(-60)))", "1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*sqrt(1-10^(-60)/2)")]
    // The rule for p + q is not for three parts.
    [InlineData("1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*ln(sqrt(2)+sqrt(3)+sqrt(5))", "1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*ln(sqrt(2)+sqrt(3))")]
    [InlineData("1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*ln(sqrt(2)+sqrt(3)+sqrt(5))", "1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*ln(sqrt(2)+sqrt(5))")]
    [InlineData("1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*ln(sqrt(2)+sqrt(3)+sqrt(5))", "1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*ln(sqrt(3)+sqrt(5))")]
    public void OtherRootsInRoots(string left, string right) => Assert.Equal("unknown", Ask("left", left, "right", right));

    [Theory]
    [InlineData("sqrt(2*sqrt(2)+2)*ln((x^2+sqrt(2*sqrt(2)-2)*x+sqrt(2))/(x^2-sqrt(2*sqrt(2)-2)*x+sqrt(2)))/(8*sqrt(2))+sqrt(2*sqrt(2)-2)*arctan(sqrt(2*sqrt(2)+2)*x/(sqrt(2)-x^2))/(4*sqrt(2))", "1/(x^4+2*x^2+2)")]
    [InlineData("sqrt(2*sqrt(2)+2)*ln((x^2+sqrt(2*sqrt(2)-2)*x+sqrt(2))/(x^2-sqrt(2*sqrt(2)-2)*x+sqrt(2)))/(8*sqrt(2))+sqrt(2*sqrt(2)-2)*(arctan((2*x+sqrt(2*sqrt(2)-2))/sqrt(2*sqrt(2)+2))+arctan((2*x-sqrt(2*sqrt(2)-2))/sqrt(2*sqrt(2)+2)))/(4*sqrt(2))", "1/(x^4+2*x^2+2)")]
    public void AntiderivativesWithTheseRoots(string antiderivative, string of) => Assert.Equal("proved", Ask("antiderivative", antiderivative, "of", of));

    // Without letters the bound for numbers with roots decides, and it needs no rule for them.
    [Theory]
    [InlineData("sqrt(2-sqrt(3))*sqrt(2+sqrt(3))", "1")]
    [InlineData("sqrt(sqrt(5)+2)*sqrt(sqrt(5)-2)", "1")]
    [InlineData("sqrt(3+sqrt(7))*sqrt(3-sqrt(7))", "sqrt(2)")]
    public void RootsInRootsWithoutLetters(string left, string right)
        => Assert.Equal("proved", (string?)JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = "=", ["right"] = right }.ToJsonString()))!["status"]);

    // arctan(sqrt(3)) - pi/3 is 0, and 1 over it is not: it has no value.
    [Fact] public void OneOver0IsNot0()
    {
        var zero = Arctan(Sqrt(3)) - Pi / 3;
        Assert.True(Algebra.ShowsZero(zero));
        Assert.False(Algebra.ShowsZero(1 / zero));
        Assert.False(Algebra.ShowsZero((X + 1) / zero));
    }

    // Beside arctangents a power of e is made a number again, as sqrt(2) is. Here its exponent has a cosine or a denominator, and the kernel does not do it.
    [Theory]
    [InlineData("ln(e^(cos(x))+(arctan(2)+arctan(1/2)-pi/2))+ln(x^2)", "cos(x)+ln(x^2)")]
    [InlineData("ln(e^(1/x)+(arctan(2)+arctan(1/2)-pi/2))+ln(x^2)", "1/x+ln(x^2)")]
    [InlineData("ln(e^(e^(cos(x)))+(arctan(2)+arctan(1/2)-pi/2))+ln(x^2)", "e^(cos(x))+ln(x^2)")]
    // The exponent has no denominator itself, but the one in it has.
    [InlineData("ln(e^(e^(1/x))+(arctan(2)+arctan(1/2)-pi/2))+ln(x^2)", "e^(1/x)+ln(x^2)")]
    public void OtherPowersBesideArctangents(string left, string right) => Assert.Equal("unknown", Ask("left", left, "right", right));

    // arctan(tan 2) = 2 - pi. A power of e is made a number again there, and e^(1/ln 2) is not e^(ln 2) = 2.
    [Fact] public void ADenominatorInAnExponent()
    {
        var two = Arctan(Sin(2) / Cos(2)) + Pi;
        Assert.True(Algebra.ShowsZero(two - Exp(Ln(2))));
        Assert.False(Algebra.ShowsZero(two - Exp(1 / Ln(2))));
        const string Tiny = "1+10^(-99)*10^(-99)*10^(-99)*10^(-99)*x*", Left = $"{Tiny}(arctan(tan(2))+pi)", Right = $"{Tiny}e^";
        Assert.Equal("proved", Ask("left", Left, "right", Right + "ln(2)"));
        Assert.Equal("unknown", Ask("left", Left, "right", Right + "(1/ln(2))"));
    }

    // An enclosure shows that the second angle is not 0. For the first one, the sine is looked at too, by an algebra of its own, and its steps count.
    [Fact] public void TheStepsForAnAngleAreCounted()
    {
        var angle = 44 * Arctan(new Rational(1, 57)) + 7 * Arctan(new Rational(1, 239)) - 12 * Arctan(new Rational(1, 682)) + 24 * Arctan(new Rational(1, 12943)) - Pi / 4;
        Assert.True(Algebra.ShowsZero(angle, null, out var steps));
        Assert.False(Algebra.ShowsZero(angle + new Rational(1, 1000), null, out var without));
        Assert.True(steps > without + 1000, $"{steps} and {without}");
    }
}
