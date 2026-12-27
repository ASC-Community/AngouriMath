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

/// <summary>The root of a product is the product of the roots, for any number of factors that are known to be at least 0, and for their whole powers.</summary>
public class RootsOfLongerProductsTest
{
    // The conditions are separated by ;
    private static string Ask(string left, string right, string conditions, string first = "left", string second = "right")
    {
        var request = new JsonObject { [first] = left, [second] = right, ["for_all"] = new JsonArray("x", "a", "b", "c") };
        if (first == "left") request["relation"] = "=";
        if (conditions != "") request["if"] = new JsonArray([.. conditions.Split(';').Select(one => (JsonNode)one.Trim())]);
        return (string)JsonNode.Parse(Claims.Check(request.ToJsonString()))!["status"]!;
    }

    // ---- what is proved

    [Theory]
    // The signs of both are known.
    [InlineData("sqrt((a*b)^2)", "a*b", "a > 0; b > 0")]
    [InlineData("sqrt((a*b)^2)", "a*b", "a >= 0; b >= 0")]
    [InlineData("sqrt((a*b)^2)", "a*b", "a < 0; b < 0")]
    [InlineData("sqrt((a*b)^2)", "-a*b", "a < 0; b > 0")]
    [InlineData("sqrt((a*b)^2)", "-a*b", "a >= 0; b <= 0")]
    [InlineData("sqrt((a/b)^2)", "a/b", "a > 0; b > 0")]
    [InlineData("sqrt((a/b)^2)", "-a/b", "a >= 0; b < 0")]
    [InlineData("sqrt((a/b)^2)", "a/b", "a <= 0; b <= 0")]
    [InlineData("sqrt((a*b*c)^2)", "a*b*c", "a > 0; b > 0; c > 0")]
    [InlineData("sqrt((a*b*c)^2)", "-a*b*c", "a < 0; b < 0; c < 0")]
    [InlineData("sqrt((a-b)^2*c^2)", "(a-b)*c", "a > b; c > 0")]
    [InlineData("b*abs(a/b)", "a", "a >= 0; b > 0")]
    [InlineData("a*sqrt((b/a)^2)", "b", "a > 0; b >= 0")]
    // The sign of one is known, and the other has a root.
    [InlineData("sqrt(a^2*b)", "a*sqrt(b)", "a >= 0; b >= 0")]
    [InlineData("sqrt(a^2*b)", "a*sqrt(b)", "a >= 0")]
    [InlineData("sqrt(a^2*b)", "-a*sqrt(b)", "a <= 0")]
    [InlineData("sqrt(b/a^2)", "sqrt(b)/a", "a > 0")]
    [InlineData("sqrt(8*a^3*b^2)", "2*a*b*sqrt(2*a)", "a > 0; b > 0")]
    [InlineData("sqrt(a^5*b^3)", "a^2*b*sqrt(a*b)", "a > 0; b > 0")]
    // Nothing is known but that both sides have a value.
    [InlineData("sqrt(a*b*c)", "sqrt(a)*sqrt(b)*sqrt(c)", "")]
    [InlineData("sqrt(a*b/c)", "sqrt(a)*sqrt(b)/sqrt(c)", "")]
    [InlineData("sqrt(a^2*b^2*c^2)", "abs(a)*abs(b)*abs(c)", "")]
    [InlineData("sqrt(a^2*b*c)", "abs(a)*sqrt(b)*sqrt(c)", "")]
    [InlineData("sqrt(a^3)", "a*sqrt(a)", "")]
    [InlineData("sqrt(a^3/b^3)", "a/b*sqrt(a/b)", "")]
    [InlineData("sqrt(b^3/a^3)", "b/a/sqrt(a/b)", "")]
    [InlineData("sqrt((1-x)*(1+x)*a)", "sqrt(1-x)*sqrt(1+x)*sqrt(a)", "")]
    // What is left is a product of two that has to be multiplied out.
    [InlineData("sqrt(a^2*b*(1-x^2))", "a*sqrt(b)*sqrt(1-x)*sqrt(1+x)", "a > 0")]
    [InlineData("sqrt(a^2*b^2*(1-x^2))", "a*b*sqrt(1-x)*sqrt(1+x)", "a > 0; b > 0")]
    // Only the sign of a product is known, and c is beside it.
    [InlineData("sqrt((a*b*c)^2)", "a*b*c", "a*b > 0; c > 0")]
    [InlineData("sqrt((a*b*c)^2)", "-a*b*c", "a*b < 0; c >= 0")]
    [InlineData("sqrt((a/b*c)^2)", "a/b*c", "a/b > 0; c > 0")]
    [InlineData("sqrt((b/a*c)^2)", "b/a*c", "a/b > 0; c > 0")]
    // The root of p^4 is p^2, whatever the sign of p is.
    [InlineData("sqrt(a^4)", "a^2", "")]
    [InlineData("sqrt(1/a^4)", "1/a^2", "")]
    [InlineData("sqrt(a^8*b^4)", "a^4*b^2", "")]
    [InlineData("sqrt((a-b)^4)", "(a-b)^2", "")]
    [InlineData("sqrt(b/a^4)", "sqrt(b)/a^2", "")]
    [InlineData("sqrt(a^6)", "abs(a)^3", "")]
    [InlineData("sqrt(a^5)", "a^2*sqrt(a)", "")]
    [InlineData("sqrt((e^a+1)^4)", "(e^a+1)^2", "")]
    [InlineData("sqrt((b+e^a)^4)", "(b+e^a)^2", "")]
    [InlineData("sqrt(sin(a)^4)", "sin(a)^2", "")]
    [InlineData("sqrt(cos(a)^2*sin(a)^2*b)", "cos(a)*sin(a)*sqrt(b)", "cos(a) > 0; sin(a) >= 0")]
    // a b is taken out once, and not as often as a or b is there.
    [InlineData("sqrt(a*b)*sqrt(c)*abs(a)", "sqrt(a^3*b*c)", "")]
    [InlineData("1/sqrt(a*b)*sqrt(c)/abs(a)", "sqrt(c/(a^3*b))", "")]
    [InlineData("sqrt(a*b)*abs(b)*sqrt(c)/sqrt(a)", "sqrt(a*b)*sqrt(b^2*c/a)", "")]
    // a^2/b^2 is (a b)^2/b^4.
    [InlineData("sqrt((a/b)^2)", "a/b", "a*b >= 0; b != 0")]
    [InlineData("sqrt((a/b)^2)", "a/b", "a*b >= 0")]
    [InlineData("b*sqrt((a/b)^2)", "a", "a*b >= 0; b > 0")]
    [InlineData("sqrt((a/b)^2)", "-a/b", "a*b <= 0")]
    [InlineData("sqrt(a/b)*b", "sqrt(a*b)", "b > 0")]
    // Powers of e.
    [InlineData("sqrt(e^a)", "e^(a/2)", "")]
    [InlineData("sqrt(e^(-a))", "1/e^(a/2)", "")]
    [InlineData("sqrt((e^a)^2)", "e^a", "")]
    [InlineData("sqrt(9*e^(2*a*b))", "3*e^(a*b)", "")]
    [InlineData("sqrt(e^(1/a))", "e^(1/(2*a))", "")]
    [InlineData("sqrt(a*e^a)", "sqrt(a)*e^(a/2)", "")]
    [InlineData("sqrt(a*e^a)", "sqrt(a)*e^(a/2)", "a > 0")]
    [InlineData("sqrt(a^2*e^b)", "a*e^(b/2)", "a >= 0")]
    [InlineData("sqrt(a^2*e^b)", "abs(a)*e^(b/2)", "")]
    [InlineData("sqrt(e^a/b^2)", "-e^(a/2)/b", "b < 0")]
    [InlineData("sqrt(e^a+a*e^a)", "e^(a/2)*sqrt(1+a)", "")]
    [InlineData("sqrt(e^(a+b)*e^(a-b))", "e^a", "")]
    // Roots under a root.
    [InlineData("sqrt(sqrt(a^4))", "a", "a >= 0")]
    [InlineData("sqrt(sqrt(a^4))", "abs(a)", "")]
    [InlineData("sqrt(sqrt(a^4*b^4))", "a*b", "a > 0; b > 0")]
    [InlineData("sqrt(sqrt(e^a))", "e^(a/4)", "")]
    [InlineData("sqrt(sqrt(a^2)*b)", "sqrt(a)*sqrt(b)", "a > 0")]
    // Here other functions have to be read again too, once the root has its new form.
    [InlineData("arcsinh((a+3)/(x-2))-sqrt((x^2)^2)", "ln((a+3)+sqrt((a+3)^2+(x-2)^2))-ln(x-2)-x^2", "")]
    public void Proved(string left, string right, string conditions)
    {
        Assert.Equal("proved", Ask(left, right, conditions));
        Assert.Equal("proved", Ask(right, left, conditions));
        Assert.Equal("refuted", Ask(left, $"({right})*(1 + 10^(-60)) + 10^(-90)", conditions));
    }

    [Theory]
    [InlineData("a*b*x^2/2", "sqrt((a*b*x)^2)", "a > 0; b > 0; x > 0")]
    [InlineData("2*e^(x/2)", "sqrt(e^x)", "")]
    [InlineData("2*a*e^(x/2)", "sqrt(a^2*e^x)", "a > 0")]
    public void Antiderivatives(string F, string f, string conditions) => Assert.Equal("proved", Ask(F, f, conditions, "antiderivative", "of"));

    // ---- what is false

    [Theory]
    // A sign that is not known, or that is the other one.
    [InlineData("sqrt((a*b)^2)", "a*b", "")]
    [InlineData("sqrt((a*b)^2)", "a*b", "a > 0")]
    [InlineData("sqrt((a*b)^2)", "a*b", "a > 0; b != 0")]
    [InlineData("sqrt((a*b)^2)", "a*b", "a > 0; b < 0")]
    [InlineData("sqrt((a*b)^2)", "-a*b", "a < 0; b < 0")]
    [InlineData("sqrt((a/b)^2)", "a/b", "b > 0")]
    [InlineData("sqrt((a/b)^2)", "a/b", "a*b != 0")]
    [InlineData("sqrt((a/b)^2)", "a/b", "a*b <= 0; b != 0")]
    [InlineData("sqrt((a/b)^2)", "a/b", "a*b^2 >= 0; b != 0")]
    [InlineData("sqrt(a^2*b)", "a*sqrt(b)", "b >= 0")]
    [InlineData("sqrt(a^2*b)", "a*sqrt(b)", "")]
    [InlineData("sqrt(b/a^2)", "sqrt(b)/a", "a != 0")]
    [InlineData("sqrt((a*b*c)^2)", "a*b*c", "a*b > 0")]
    [InlineData("sqrt((a*b*c)^2)", "a*b*c", "a > 0; b > 0")]
    [InlineData("sqrt(a^2*b^2*c^2)", "abs(a)*abs(b)*c", "")]
    // The product has a value for a, b < 0 too, and |a| |b| is a b then.
    [InlineData("sqrt(a^3*b^3)", "abs(a)*b*sqrt(a*b)", "")]
    [InlineData("sqrt(a^3*b)", "a*sqrt(a*b)", "")]
    [InlineData("sqrt(a/b)*b", "sqrt(a*b)", "")]
    // Not a fourth power, and a wrong power.
    [InlineData("sqrt(a^6)", "a^3", "")]
    [InlineData("sqrt(a^2)", "a", "")]
    [InlineData("sqrt(1/a^2)", "1/a", "")]
    [InlineData("sqrt(1/a^6)", "1/a^3", "")]
    [InlineData("sqrt(a^4)", "a", "a > 0")]
    [InlineData("sqrt(a^4*b^2)", "a^2*b", "")]
    [InlineData("sqrt(a^3)", "a", "")]
    [InlineData("sqrt(a*b*c)", "sqrt(a)*sqrt(b)*c", "")]
    // Powers of e.
    [InlineData("sqrt(e^a)", "e^a", "")]
    [InlineData("sqrt(e^a)", "-e^(a/2)", "")]
    [InlineData("sqrt(a^2*e^a)", "a*e^(a/2)", "")]
    [InlineData("sqrt(a*e^a)", "a*e^(a/2)", "a > 0")]
    [InlineData("sqrt((e^a-1)^2)", "e^a-1", "")]
    [InlineData("sqrt(sqrt(a^4))", "a", "")]
    [InlineData("sqrt(sin(a)^2*b)", "sin(a)*sqrt(b)", "")]
    // What is 0 tells no sign.
    [InlineData("sqrt((a*b)^2) + 0*sqrt(0*a*b)", "a*b", "a > 0")]
    [InlineData("sqrt((a*b)^2) + 0*sqrt((a-a)*b)", "a*b", "a >= 0")]
    [InlineData("sqrt((a*b)^2) + 0*sqrt(b^2)", "a*b", "a >= 0; 0*b >= 0")]
    [InlineData("sqrt(a^2*b^2*c) + 0*sqrt(b^3*b)", "a*b*sqrt(c)", "a >= 0")]
    public void False(string left, string right, string conditions)
    {
        Assert.Equal("refuted", Ask(left, right, conditions));
        // Here no example shows that the sides differ, so the algebra is asked.
        const string Tiny = "10^(-99)*10^(-99)*10^(-99)*10^(-99)";
        Assert.Equal("unknown", Ask($"1 + {Tiny}*({left})", $"1 + {Tiny}*({right})", conditions));
    }

    [Theory]
    // Only one side has a value where a and b are below 0. So the claim is about nothing.
    [InlineData("sqrt(a*b)", "sqrt(a)*sqrt(b)", "a < 0; b < 0")]
    [InlineData("sqrt(a*b*c)", "sqrt(a)*sqrt(b)*sqrt(c)", "a < 0; b < 0; c > 0")]
    // True, but not shown: nothing says that these are at least 0.
    [InlineData("sqrt((a^2+1)^2)", "a^2+1", "")]
    [InlineData("sqrt((e^a+1)^2)", "e^a+1", "")]
    [InlineData("sqrt((a^2-b^2)^2)", "a^2-b^2", "a > b; b > 0")]
    // a b is taken out twice, and then c^2 is left.
    [InlineData("sqrt(a*b)*sqrt(b*c)*sqrt(a*c)", "sqrt(a^2*b^2*c^2)", "")]
    [InlineData("sqrt(sqrt(a*b)*sqrt(b))", "sqrt(sqrt(a))*sqrt(b)", "")]
    [InlineData("sqrt(e^sqrt(a))*sqrt(a/e^sqrt(a))*sqrt(b)", "sqrt(a*b)", "")]
    // Here sqrt(a) is written with the first root of the left side, and that one's square with sqrt(a). The limit on the work ends this.
    [InlineData("sqrt(sqrt(a)*sqrt(b)*sqrt(c))+sqrt(a/(sqrt(a)*sqrt(b)*sqrt(c)))+sqrt(b/(sqrt(a)*sqrt(b)*sqrt(c)))", "sqrt(sqrt(c)*sqrt(b)*sqrt(a))+sqrt(a/(sqrt(b)*sqrt(c)*sqrt(a)))+sqrt(b/(sqrt(c)*sqrt(b)*sqrt(a)))", "")]
    // The sign of a follows from the two only together.
    [InlineData("sqrt(a^2*b)", "a*sqrt(b)", "a/b >= 0")]
    public void Unknown(string left, string right, string conditions) => Assert.Equal("unknown", Ask(left, right, conditions));

    // ---- the algebra alone

    [Fact] public void ShowsZero()
    {
        var (a, b, c) = (Letter('a'), Letter('b'), Letter('c'));
        var root = Sqrt(a * a * b * b);
        Assert.True(Algebra.ShowsZero(root - a * b, Sqrt(a) + Sqrt(b)));
        Assert.True(Algebra.ShowsZero(root - a * b, Sqrt(a) + Ln(b)));
        Assert.True(Algebra.ShowsZero(root + a * b, Sqrt(a) + Sqrt(-1 * b)));
        Assert.False(Algebra.ShowsZero(root - a * b, Sqrt(a) + Sqrt(-1 * b)));
        Assert.False(Algebra.ShowsZero(root - a * b, Sqrt(a)));
        Assert.False(Algebra.ShowsZero(root - a * b, Sqrt(a) + Sqrt(b * b)));
        Assert.False(Algebra.ShowsZero(root - a * b, Sqrt(a) + Sqrt(b * b * b * b)));
        Assert.False(Algebra.ShowsZero(root - a * b, Sqrt(a * c) + Sqrt(b * c)));
        Assert.False(Algebra.ShowsZero(root - a * b, Sqrt(a) + Sqrt(0 * b)));
        Assert.False(Algebra.ShowsZero(root - a * b, Sqrt(a) + Sqrt(b * Exp(c) - b * Exp(c))));
        // That a e^c is at least 0 is not used for a alone.
        Assert.False(Algebra.ShowsZero(root - a * b, Sqrt(a * Exp(c)) + Sqrt(b)));
        // The size -1 of the second factor is taken out as often as the factor.
        Assert.True(Algebra.ShowsZero(Sqrt(a * b * b * b * c) - Sqrt(-1 * a) * b * Sqrt(-1 * b) * -1 * Sqrt(c), 0));
        Assert.False(Algebra.ShowsZero(Sqrt(a * b * b * b * c) - Sqrt(-1 * a) * b * Sqrt(-1 * b) * Sqrt(c), 0));
    }

    // Each of these has a simpler form with another one, and none of them is written with itself.
    [Theory]
    [InlineData("e^(ln(x/a)/2)*abs(a)", "sqrt(a*x)")]
    [InlineData("e^(ln(x/a)/2)", "sqrt(a*x)/abs(a)")]
    [InlineData("sqrt(e^sqrt(a))*sqrt(a/e^sqrt(a))", "sqrt(a)")]
    [InlineData("sqrt(sqrt(a^2)*sqrt(b^2))", "sqrt(sqrt(a^2*b^2))")]
    public void RootsThatDependOnEachOther(string left, string right) => Assert.Equal("proved", Ask(left, right, ""));

    // An answer of the engine. With sqrt(c - c/(a x)) taken apart it takes too much work, so it is first looked at without that.
    [Fact] public void WhatIsShownWithoutItStaysSo() => Assert.Equal("proved", Ask(
        "(-2)*c*(-1/c*1/sqrt(c-c/(a*x))+1/c*ln(abs(((-2)*sqrt(c-c/(a*x))-sqrt(-(-4)*c))/((-2)*sqrt(c-c/(a*x))+sqrt(-(-4)*c))))/sqrt(-(-4)*c))/a+a*(1/a*(-2)*c*(-1/c*1/sqrt(c-c/(a*x))+1/c*ln(abs(((-2)*sqrt(c-c/(a*x))-sqrt(-(-4)*c))/((-2)*sqrt(c-c/(a*x))+sqrt(-(-4)*c))))/sqrt(-(-4)*c))/a+(-1)/a*2*c*((-2)*sqrt(c-c/(a*x))/(-sqrt(c-c/(a*x))*sqrt(c-c/(a*x))+c)+(-2)*ln(abs(((-2)*sqrt(c-c/(a*x))-sqrt(-(-4)*c))/((-2)*sqrt(c-c/(a*x))+sqrt(-(-4)*c))))/sqrt(-(-4)*c))/((-4)*c)/a)+0",
        "e^(2*(ln((1+a*x)/(1-(a*x)))/2))/sqrt(c-c/(a*x))", "", "antiderivative", "of"));
}
