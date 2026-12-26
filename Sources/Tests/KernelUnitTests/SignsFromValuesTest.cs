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

// If sqrt(a) is a part of a claim, a is at least 0 for each x that the claim is about. If ln a is, a is above 0.
public class SignsFromValuesTest
{
    private static string? Ask(string first, string a, string second, string b)
    {
        var request = new JsonObject { [first] = a, [second] = b, ["for_all"] = "x" };
        if (first == "left") request["relation"] = "=";
        return (string?)JsonNode.Parse(Claims.Check(request.ToJsonString()))!["status"];
    }
    private static string? Check(string left, string right) => Ask("left", left, "right", right);
    private static string? CheckF(string F, string f) => Ask("antiderivative", F, "of", f);

    // For every x that the kernel tries, this is above 0. So no example shows that the root of its square is not this.
    private const string Far = "(x + 10^7)";

    [Fact] public void TheLogarithm() => Assert.Equal(
        """{"status":"proved","claim":"for every real x for which both sides have a value: exp(ln(x)) = x"}""",
        Claims.Check("""{"left": "exp(ln(x))", "relation": "=", "right": "x", "for_all": "x"}"""));

    // The logarithm is in the claim only since x^(1/3) is read as e^((ln x)/3).
    [Fact] public void TheLogarithmInAPower() => Assert.Equal(
        """{"status":"proved","claim":"for every real x for which both sides have a value: exp(1/3*ln(x)) + sqrt(x*x) = exp(1/3*ln(x)) + x. Here a^b is exp(b*ln(a)) where b is not a whole number that is written out, so a has to be above 0"}""",
        Claims.Check("""{"left": "x^(1/3) + sqrt(x^2)", "relation": "=", "right": "x^(1/3) + x", "for_all": "x"}"""));

    // ---- true for every x for which both sides have a value

    [Theory]
    // Powers.
    [InlineData("x^(1/3)*x^(1/3)*x^(1/3)", "x")]
    [InlineData("x^(1/3)*sqrt(x)", "x^(5/6)")]
    [InlineData("x^(4/3)", "x*x^(1/3)")]
    [InlineData("1/x^(2/3)", "x^(1/3)/x")]
    [InlineData("x^(1/4)", "sqrt(sqrt(x))")]
    [InlineData("x^(3/4)", "sqrt(x)*sqrt(sqrt(x))")]
    [InlineData("(-x)^(1/3)*(-x)^(1/3)*(-x)^(1/3)", "-x")]
    [InlineData("(-x)^(5/2)", "x^2*(-x)^(1/3)*(-x)^(1/6)")]
    [InlineData("(x*(x + 1))^(1/3)*x^(1/3)*x^(1/3)", "x*(x + 1)^(1/3)")]
    [InlineData("(x^2 + x)^(4/3)*sqrt(x)*sqrt(x + 1)", "(x^2 + x)*(x^2 + x)^(1/3)*sqrt(x)*sqrt(x + 1)")]
    // An even power needs no sign.
    [InlineData("e^ln(x^2)", "x^2")]
    [InlineData("(x^2)^(1/3)*(x^2)^(1/3)*(x^2)^(1/3)", "x^2")]
    [InlineData("(x^2)^(-4/3)", "(x^2)^(2/3)/x^4")]
    // The rules write the cosine as 1/sqrt(1 + x). That root is not in the claim, and 1 + x is 4 + 4x over 4.
    [InlineData("cos(arctan(sqrt(x)))*sqrt(4 + 4x) + 0*sqrt(1 + cos(arctan(sqrt(x))))", "2")]
    // Numbers taken out of a root.
    [InlineData("sqrt(4x)", "2sqrt(x)")]
    [InlineData("sqrt(8x)", "2sqrt(2)*sqrt(x)")]
    [InlineData("sqrt(-4x)", "2sqrt(-x)")]
    [InlineData("sqrt(x/7)", "sqrt(7)*sqrt(x)/7")]
    [InlineData("sqrt(4pi*x)", "2sqrt(pi)*sqrt(x)")]
    [InlineData("sqrt(2x + 2)", "sqrt(2)*sqrt(x + 1)")]
    [InlineData("sqrt(1 - (sqrt(2/11)*sqrt(3 + 5x))^2)", "sqrt(5/11)*sqrt(1 - 2x)")]
    // Products of roots.
    [InlineData("sqrt(x)*sqrt(x + 1)", "sqrt(x^2 + x)")]
    [InlineData("sqrt(x)*sqrt(x^2 + x)", "x*sqrt(x + 1)")]
    [InlineData("sqrt(1 - x)*sqrt(1 + x)", "sqrt(1 - x^2)")]
    [InlineData("sqrt(x/(x + 1))", "sqrt(x)/sqrt(x + 1)")]
    [InlineData("sqrt(1/x)", "1/sqrt(x)")]
    [InlineData("sqrt((x - 1)*(x - 2))", "sqrt(x - 1)*sqrt(x - 2)")]    // for x at least 2
    [InlineData("sqrt((x - 1)*(x - 2))", "sqrt(1 - x)*sqrt(2 - x)")]    // for x at most 1
    [InlineData("(1 + 1/x)^(2/3)*sqrt(1/(x + 3))*((1 + 1/x)^(2/3)*sqrt(1/(x + 3)))", "(x + 1)/x*(1 + 1/x)^(1/3)/(x + 3)")]    // x + 3 comes below first, and x after that
    [InlineData("sqrt(x*(1 + sqrt(x)))", "sqrt(x)*sqrt(1 + sqrt(x))")]
    [InlineData("sqrt(6x*(x + 1)*(x + 2))", "sqrt(2x)*sqrt(3)*sqrt((x + 1)*(x + 2))")]
    // The root of a square, where the sign follows from another part.
    [InlineData("sqrt(x^2) + ln(x)", "x + ln(x)")]
    [InlineData("sqrt(x^2) + sqrt(x)", "x + sqrt(x)")]
    [InlineData("sqrt(x^2) + sqrt(-x)", "sqrt(-x) - x")]
    [InlineData("sqrt(x^2)/ln(3x)", "x/ln(3x)")]
    [InlineData("arctan(sqrt(x^2)*x^(1/3))", "arctan(x^(4/3))")]
    [InlineData("ln(1 + arctan(sqrt(x^2)*x^(1/3)))", "ln(1 + arctan(x^(4/3)))")]
    [InlineData("ln((x - 1)*(x - 2))", "ln(x - 1) + ln(x - 2)")]
    [InlineData("sin(sqrt(4x))", "2sin(sqrt(x))*cos(sqrt(x))")]
    public void Proved(string left, string right)
    {
        Assert.Equal("proved", Check(left, right));
        Assert.Equal("proved", Check(right, left));
        Assert.Equal("refuted", Check(left, $"({right}) + 10^(-60)"));
        Assert.Equal("refuted", Check($"({left})*(1 + 10^(-60))", right));
    }

    [Theory]
    [InlineData("3x^(4/3)/4", "x^(1/3)")]
    [InlineData("6x^(5/6)/5", "sqrt(x)/x^(2/3)")]
    [InlineData("2(4x)^(3/2)/3", "8sqrt(x)")]
    [InlineData("arcsin(x) + sqrt(1 - x)*sqrt(1 + x)", "sqrt(1 - x)/sqrt(1 + x)")]
    [InlineData("arcsin(sqrt(2/11)*sqrt(3 + 5x))", "sqrt(5/2)/(sqrt(1 - 2x)*sqrt(3 + 5x))")]
    [InlineData("arcsin(1 - 2x)", "-1/(sqrt(x)*sqrt(1 - x))")]
    [InlineData("2/5*arcsin(sin(x)*sqrt(5/2))/sqrt(5) + sin(x)/(10sqrt(2 - 5sin(x)^2))", "cos(x)*cos(2x)/(2 - 5sin(x)^2)^(3/2)")]
    [InlineData("3ln(1 + x^(1/3))", "1/(x^(2/3)*(1 + x^(1/3)))")]
    [InlineData("(x^2 + 1)^(4/3)*3/8", "x*(x^2 + 1)^(1/3)")]
    public void Antiderivatives(string F, string f)
    {
        Assert.Equal("proved", CheckF(F, f));
        Assert.Equal("refuted", CheckF($"{F} + 10^(-60)*x", f));
    }

    // ---- a sign is needed. The other part tells it, or does not

    [Theory]
    [InlineData("ln({0})", "proved")]
    [InlineData("sqrt({0})", "proved")]
    [InlineData("ln({0}/5)", "proved")]
    [InlineData("{0}^(1/3)", "proved")]
    [InlineData("{0}^x", "proved")]              // read as e^(x ln a), and the claim says so
    [InlineData("sqrt(2*{0})", "proved")]
    [InlineData("ln({0} + 5)", "unknown")]
    [InlineData("ln({0} - 5)", "unknown")]       // it is above 5, but sums are not looked at
    [InlineData("sqrt({0} + 1)", "unknown")]
    [InlineData("sqrt({0}^2)", "unknown")]
    [InlineData("ln({0}^2)", "unknown")]
    [InlineData("ln(abs({0}))", "unknown")]
    [InlineData("sqrt({0}^2*({0} + 5))", "unknown")]
    [InlineData("{0}^(4/2)", "unknown")]         // a whole power
    [InlineData("{0}^(-3)", "unknown")]
    [InlineData("({0}^2)^(1/3)", "unknown")]
    [InlineData("1/{0}", "unknown")]
    [InlineData("1/{0}^2", "unknown")]
    [InlineData("1/sqrt({0}^2)", "unknown")]
    [InlineData("e^{0}", "unknown")]
    [InlineData("arctan({0})", "unknown")]
    public void BesideAnotherPart(string part, string status)
    {
        part = string.Format(part, Far);
        Assert.Equal(status, Check($"sqrt({Far}^2) + 0*{part}", Far));
        Assert.Equal(status, Check($"sqrt({Far}^2)", $"{Far} + 0*{part}"));
        Assert.Equal(status, Check($"0*sin({part}) + e^(ln({Far}^2)/2)", Far));
        Assert.Equal(status, Check($"(abs({Far}) + {part})/{Far}", $"{part}/{Far} + 1"));
        Assert.Equal(status, CheckF($"sqrt({Far}^2) + 0*{part}", "1"));
        Assert.Equal(status, CheckF($"sqrt({Far}^2)", $"1 + 0*{part}"));
    }

    // F has a value for x above 0 only, and F' = 1/x has one below 0 too.
    [Fact] public void TheSignFollowsFromF()
    {
        Assert.Equal("proved", CheckF($"ln{Far}", $"1/abs({Far})"));
        Assert.Equal("unknown", Check($"1/{Far}", $"1/abs({Far})"));
        Assert.Equal("proved", CheckF("ln(-x)", "-1/abs(x)"));
        Assert.Equal("unknown", CheckF($"ln(abs({Far}))", $"1/abs({Far})"));
    }

    [Theory]
    [InlineData($"sqrt({Far}^2*(x^2 + 1))", $"{Far}*sqrt(x^2 + 1)")]
    [InlineData($"sqrt({Far}*({Far} + 1))/sqrt({Far}/({Far} + 1))", $"{Far} + 1")]
    [InlineData($"sqrt({Far}*({Far} + 1))", $"sqrt({Far})*sqrt(abs({Far} + 1)) + 0*abs({Far})")]
    [InlineData($"({Far}^2)^(1/6)*({Far}^2)^(1/6)*({Far}^2)^(1/6)", Far)]
    [InlineData($"e^(3ln({Far}^2)/2)", $"{Far}^3")]
    [InlineData($"e^ln(abs({Far}))", Far)]
    [InlineData($"sqrt({Far}^2.0)", Far)]    // a whole power, and not e^(2 ln a), which would tell a sign
    [InlineData($"sqrt({Far}^(4/2))", Far)]
    [InlineData($"ln({Far}^2) + sqrt(({Far} + 3)^2)", $"ln({Far}^2) + {Far} + 3")]
    [InlineData($"sqrt({Far}^2) + ln(-{Far}^2*(3 - {Far}))", $"{Far} + ln(-{Far}^2*(3 - {Far}))")]
    public void FalseOrNotShown(string left, string right) => Assert.Equal("unknown", Check(left, right));

    // The left side has a value for x = 3/8 and for x from 1 on. So 3/8 has no other such x close to it. There abs(x - 1) is 5/8. For every other x the claim is true.
    [Theory]
    [InlineData("sqrt((8x - 3)^2*(x - 1)) + abs(x - 1)", "sqrt((8x - 3)^2*(x - 1)) + x - 1")]
    [InlineData("sqrt((8x - 3)^2*(x - 1))*(x - 1) + sqrt((x - 1)^2)", "sqrt((8x - 3)^2*(x - 1))*abs(x - 1) + x - 1")]
    [InlineData("sqrt(-(8x - 3)^2*(1 - x)) + e^(ln((x - 1)^2)/2)", "sqrt((8x - 3)^2*(x - 1)) + x - 1")]
    [InlineData("0*sqrt((8x - 3)^4*(x - 1)^3) + abs(x - 1)", "x - 1")]
    public void FalseForOneX(string left, string right)
    {
        Assert.Equal("unknown", Check(left, right));
        Assert.Equal("refuted", Check(left.Replace("8x - 3", "2x - 1"), right.Replace("8x - 3", "2x - 1")));
    }

    // 0 is a number that is at least 0.
    [Theory]
    [InlineData("sqrt(-x^2)", "0*x + 1", "refuted")]
    [InlineData("sqrt(x)*sqrt(-x)", "1", "refuted")]
    [InlineData("sqrt(x)/sqrt(x)", "1", "proved")]
    [InlineData("sqrt(x)*sqrt(-x) + sqrt(x^2)", "x + sqrt(x)*sqrt(-x)", "proved")]
    [InlineData("sqrt(x)*sqrt(-x) + cos(x)", "sqrt(x)*sqrt(-x)", "refuted")]
    [InlineData("sqrt(-x^2) + sqrt((x - 1)^2)", "sqrt(-x^2) + x - 1", "refuted")]
    [InlineData("sqrt(-x^2)", "0", "unknown")]
    [InlineData("sqrt(x)*sqrt(-x)", "0", "unknown")]
    public void ForNoXButZero(string left, string right, string status) => Assert.Equal(status, Check(left, right));

    // Wrong for each x, by so little that no example shows it.
    [Theory]
    [InlineData("sqrt(4x)", "4sqrt(x)")]
    [InlineData("sqrt(x/2)", "2sqrt(x)/2")]
    [InlineData("sqrt(-4x)", "-2sqrt(-x)")]
    [InlineData("sqrt(4pi*x)", "sqrt(pi)*sqrt(x)")]
    [InlineData("sqrt(x*(x + 1))", "2sqrt(x)*sqrt(x + 1)")]
    [InlineData("sqrt(x + 1)", "sqrt(x) + 1")]
    [InlineData("sqrt(x + 2)", "sqrt(x)*sqrt(x + 1)")]
    [InlineData("x^(1/3)*x^(1/3)", "x")]
    [InlineData("x^(4/3)", "x^(1/3)")]
    [InlineData("x^(1/4)", "sqrt(x)")]
    [InlineData("x^(3/4)", "sqrt(sqrt(x))")]
    [InlineData("(-x)^(1/3)*(-x)^(1/3)*(-x)^(1/3)", "x")]
    [InlineData("(x^2)^(1/3)*(x^2)^(1/3)*(x^2)^(1/3)", "x")]
    [InlineData("1/(sqrt(x)*sqrt(x))", "1/x^2")]
    [InlineData("(1 + 1/x)^(2/3)*sqrt(1/(x + 3))*((1 + 1/x)^(2/3)*sqrt(1/(x + 3)))", "(x + 1)*(1 + 1/x)^(1/3)/(x + 3)")]
    [InlineData("(1 + 1/x)^(2/3)*sqrt(1/(x + 3))*((1 + 1/x)^(2/3)*sqrt(1/(x + 3)))", "(x + 1)/x*(1 + 1/x)^(1/3)")]
    [InlineData("sqrt(1/x)*sqrt(1/x)*sqrt(x + 1)", "x*sqrt(x + 1)")]
    public void FalseByVeryLittle(string left, string right)
    {
        const string Tiny = "10^(-99)*10^(-99)*10^(-99)*10^(-99)";
        Assert.Equal("refuted", Check(left, right));
        Assert.Equal("unknown", Check($"1 + {Tiny}*({left})", $"1 + {Tiny}*({right})"));
    }

    // ---- true, but not shown

    [Theory]
    [InlineData("sqrt(x^4)", "x^2")]
    [InlineData("sqrt(x^3)", "x*sqrt(x)")]
    [InlineData("sqrt(x^2) + ln(x - 5)", "x + ln(x - 5)")]
    [InlineData("e^(3ln(x^2)/2)", "x^2*abs(x)")]
    [InlineData("ln(x^2 - 1)", "ln(x + 1) + ln(x - 1)")]
    public void WhereTheRulesEnd(string left, string right) => Assert.Equal("unknown", Check(left, right));

    // ---- it ends

    // A polynomial can have a term that is 0 times a product. No number k is something above 0 divided by that.
    [Fact] public void ZeroTimesALetter()
        => Assert.Equal("refuted", Check("ln(0 - x)", "ln(0*x*e - x*(sqrt(1 + (x + e)^2)*cos(arctan(x + e)))^2) + 10^(-90)"));

    // To see whether (x^2)^(1/3) to the power 4 has a simpler form, the kernel looks for the sign of x, and meets the same power again.
    [Fact] public void ARootThatHasThePowerInIt()
        => Assert.Equal("proved", Check("sqrt(1 + x + (x^2)^(1/3))*(x^2)^(1/3)*(x^2)^(1/3)", "sqrt(1 + x + (x^2)^(1/3))*(x^4)^(1/3)"));

    // Each of the three roots is each of the others times a number.
    [Fact] public void RootsThatAreWrittenWithEachOther()
        => Assert.Equal("proved", Check("sqrt(12x) + sqrt(8x) + sqrt(4x)", "(1 + sqrt(2) + sqrt(3))*2sqrt(x)"));

    [Theory]
    [InlineData(1_000)]
    [InlineData(2_000)]
    [InlineData(3_000)]
    [InlineData(4_000)]
    [InlineData(5_000)]
    [InlineData(20_000)]
    public void OnASmallStack(int depth)
    {
        var left = Sqrt(X);
        for (var k = 0; k < depth; k++) left += 1;
        Finding? finding = null;
        var thread = new Thread(() => finding = ForEveryX.AreEqual(left + Sqrt(X * X * X * X), left + X * X), 1 << 20);
        thread.Start();
        thread.Join();
        Assert.IsType<Finding.Unknown>(finding);
    }
}
