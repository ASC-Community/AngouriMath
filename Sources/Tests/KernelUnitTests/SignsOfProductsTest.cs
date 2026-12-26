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

/// <summary>If ln(u/v) is a part of a claim, u/v is above 0 for each point that the claim is about. The signs of u and v can be unknown.</summary>
public class SignsOfProductsTest
{
    private static readonly Term x = X, a = Letter('a'), b = Letter('b'), c = Letter('c');

    private static string Ask(string first, string left, string second, string right)
    {
        var request = new JsonObject { [first] = left, [second] = right, ["for_all"] = new JsonArray("x", "a", "b", "c") };
        if (first == "left") request["relation"] = "=";
        return (string)JsonNode.Parse(Claims.Check(request.ToJsonString()))!["status"]!;
    }

    // ---- what is proved

    [Theory]
    // u/v is above 0, and both signs are possible.
    [InlineData("e^ln(x/a)", "x/a")]
    [InlineData("(x/a)^(3/2)", "x*(x/a)^(1/2)/a")]
    [InlineData("(a*x)^(4/3)", "a*x*(a*x)^(1/3)")]
    [InlineData("1/(a*x)^(2/3)", "(a*x)^(1/3)/(a*x)")]
    [InlineData("(a*x)^(1+b)", "a*x*(a*x)^b")]
    // Here |x| is written as e^(ln(x^2)/2).
    [InlineData("ln(a*x)+e^(ln(x^2)/2)*a", "ln(a*x)+e^(ln(a^2)/2)*x")]
    [InlineData("ln(x/a)+e^(ln(a^2*x^2)/2)", "ln(x/a)+a*x")]
    [InlineData("ln(a*b)+ln(b*c)+e^(ln(a^2*c^2)/2)", "ln(a*b)+ln(b*c)+a*c")]
    [InlineData("ln(a*b)+ln(b*c)+ln(c*x)+e^(ln(a^2*c^2)/2)*b*x", "ln(a*b)+ln(b*c)+ln(c*x)+a*e^(ln(b^2*x^2)/2)*c")]
    [InlineData("ln(a^3*x)+e^(ln(a^2*x^2)/2)", "ln(a^3*x)+a*x")]
    [InlineData("ln(a*x)+abs(a*x)", "ln(a*x)+a*x")]
    [InlineData("(a*x)^(1/b)*(a*x)^(1/b)*abs(a*x)", "a*x*(a*x)^(2/b)")]
    [InlineData("(a*x)^(1/(b+2))*abs(a*x)", "a*x*(a*x)^(1/(b+2))")]
    [InlineData("ln(2*x+2*a)+0*sqrt(x)", "ln(2)+ln(x+a)")]
    [InlineData("ln(c-a^2*c*x^2)+ln(1-a^2*x^2)+abs(c)", "ln(c-a^2*c*x^2)+ln(1-a^2*x^2)+c")]
    // The hyperbolic arctangent: 1 + ax and 1 - ax are above 0, as their quotient is, and their sum.
    [InlineData("e^(ln((1+a*x)/(1-a*x))/2)", "sqrt(1-a^2*x^2)/(1-a*x)")]
    [InlineData("e^(3*(ln((1+a*x)/(1-a*x))/2))", "(1+a*x)^2/((1-a*x)*sqrt(1-a^2*x^2))")]
    [InlineData("ln((1+a*x)/(1-a*x))", "ln(1+a*x)-ln(1-a*x)+0*sqrt(1-a*x)")]
    [InlineData("sqrt((1+x)/(1-x))*sqrt((1-x)^2)", "sqrt((1+x)/(1-x))*(1-x)")]
    // The hyperbolic arccotangent: 1 + ax and ax - 1 are both above 0, or both below 0.
    [InlineData("e^(2*(ln((1+a*x)/(a*x-1))/2))", "(1+a*x)/(a*x-1)")]
    [InlineData("e^(ln((1+a*x)/(a*x-1))/2)", "a*x*sqrt(1-1/(a^2*x^2))/(a*x-1)")]
    [InlineData("ln((1+x)/(x-1))+e^(ln(x^2)/2)*(x-1)", "ln((1+x)/(x-1))+x*e^(ln((x-1)^2)/2)")]
    // |x| is x, and that is known only after both logarithms were read.
    [InlineData("ln(1+x)", "ln(1+abs(x))+0*sqrt(x)")]
    [InlineData("ln(x+sqrt(2))*x", "ln(e^(x*ln(x+sqrt(2+x-x))))")]
    public void Proved(string left, string right)
    {
        Assert.Equal("proved", Ask("left", left, "right", right));
        Assert.Equal("proved", Ask("left", right, "right", left));
        Assert.Equal("refuted", Ask("left", left, "right", $"({right})*(1+10^(-60))"));
    }

    [Theory]
    [InlineData("-ln(1-a*x)/a", "e^(ln((1+a*x)/(1-a*x))/2)/sqrt(1-a^2*x^2)")]
    [InlineData("c^2/(a^2*x)+c^2*x", "e^(2*(ln((1+a*x)/(a*x-1))/2))*(c-c/(a*x))^2")]
    [InlineData("3/4*(b*x)^(4/3)/b", "(b*x)^(1/3)")]
    public void Antiderivatives(string F, string f)
    {
        Assert.Equal("proved", Ask("antiderivative", F, "of", f));
        Assert.Equal("refuted", Ask("antiderivative", F + "+10^(-60)*x", "of", f));
    }

    // ---- the algebra by itself, as a false claim is nearly always refuted before the algebra is asked

    // Both are |term|. The first has no value if the term is 0.
    private static Term Abs(Term term) => Exp(Ln(term * term) / 2);
    private static Term RootOfSquare(Term term) => Sqrt(term * term);

    // Each of the first terms is not 0 for some point for which both have a value.
    public static readonly TheoryData<string, Term, Term> NotZero = new()
    {
        { "both can be below 0", Abs(x) - x, Ln(a * x) },
        { "both can be below 0, for the quotient", Abs(a) - a, Ln(x / a) },
        { "the sign is that of a, not the opposite one", Abs(x) * a + Abs(a) * x, Ln(a * x) },
        { "a x is below 0", Abs(a * x) - a * x, Ln(-1 * a * x) },
        { "a root of the quotient, where a is below 0", Exp(Ln(x / a) / 2) * a - Sqrt(a * x), Ln(x / a) },
        { "a root of the product, where a is below 0", Sqrt(a * x) - a * Sqrt(x / a), Ln(a * x) },
        { "an odd whole power", Exp(3 * Ln(Abs(x))) - x * x * x, Ln(a * x) },
        { "an even power tells nothing", Abs(x) - x, Ln(a * a * x * x) },
        { "an even power below the line tells nothing", Abs(x) - x, Ln(a * x / (a * a * a * x)) },
        { "a square does not count, and the rest is a x", Abs(x) - x, Ln(a * a * a * x) },
        { "a third number", Abs(a * c) - a * c, Ln(a * b) + Ln(b * c * x) },
        { "a chain with one sign turned", Abs(a * c) - a * c, Ln(a * b) + Ln(-1 * b * c) },
        // Here the product is only at least 0.
        { "a = 0, and x below 0", RootOfSquare(x) - x, Sqrt(a * x) + Sqrt(a) },
        { "a = 0, and x below 0, with the square", RootOfSquare(x) - x, Sqrt(a * a * x) },
        { "a = 0, and b c below 0", RootOfSquare(b * c) - b * c, Sqrt(a * b) * Sqrt(a * c) },
        { "x = 0, and a below 0", RootOfSquare(a) - a, Sqrt(a * x) + Ln(x + 1) + Sqrt(x) },
        { "a = 0, and x below 0, with arctangents of them", RootOfSquare(x) - x, Sqrt(a * x) + Sqrt(a) + Sqrt(Arctan(a) * Arctan(a)) + Sqrt(Arctan(x) * Arctan(x)) },
        { "x = 0 in a quotient", RootOfSquare(a) - a, Sqrt(x / a) + Sqrt(x) },
        // The root of 0 has a value for each a and x. So it tells nothing about them.
        { "0 times x (x + 17) in a root, and x = -17", RootOfSquare(x) - x, Sqrt(0 * x * (x + 17)) + Sqrt(x * (x + 17) * (x + 17)) },
        { "0 times a in a root", Abs(a) - a, Sqrt(0 * a) },
        { "0 times a in a root, with other parts", Abs(a) - a, Sqrt(0 * a) + Sqrt(x) + Ln(x) },
        { "a difference that is 0 in a root", Abs(a) - a, Sqrt((b * x - x * b) * a) },
        { "0 over a in a root", Abs(a) - a, Sqrt(0 / a) },
        { "a number that is 0 for a = 0 and for x = 0, and one of both", RootOfSquare(a) - a, Sqrt(0 * a * x) + Sqrt(a * x * x) + Sqrt(a * a * x) },
        // 1/(u/v + 1) is v/(u + v).
        { "for the arccotangent x - 1 can be below 0", Abs(x - 1) - (x - 1), Ln((1 + x) / (x - 1)) },
        { "for the arccotangent x can be below 0", Abs(x) - x, Ln((1 + x) / (x - 1)) },
        { "the sum is a, and a can be below 0", Abs(a - x) - (a - x), Ln((a + x) / (a - x)) },
        { "a root is at least 0, and not at least 1", Abs(x - 1) - (x - 1), Sqrt(x) },
        { "a root of a quotient is at least 0, and not at least 1", Abs(a - x) * x - (a - x) * x, Sqrt(a / x) },
        { "a logarithm tells that x is above 0, and not above 1", Abs(x - 1) - (x - 1), Ln(x) },
        // What is taken out has to be put back.
        { "a power taken out once too often", Exp(3 * Ln(a * x)) - a * x * a * x, Ln(a * x) },
        { "a power below the line", Exp(-1 * Ln(a * x)) - a * x, Ln(a * x) },
        { "a half", Exp(Ln(a * x) / 2) - a * x, Ln(a * x) },
        { "a half and a whole one", Exp(3 * Ln(a * x) / 2) - a * x, Ln(a * x) },
        { "the size of a number above 0", Exp(Ln(2 * a * x)) - a * x, Ln(2 * a * x) },
        { "the size in 1/(u/v + 1)", Exp(Ln(1 - x)) - (1 - x) / 2, Ln((1 + x) / (1 - x)) },
        // The quotient of the two numbers above 0 is 2.
        { "a number and a square", Exp(Ln(2 * Exp(x) + 2) - Ln(Exp(x) + 1) + Ln(a * a)) - a * a, Ln(2 * Exp(x) + 2) + Ln(Exp(x) + 1) },
        { "a half that is lost", Exp(Ln(a * x) / 2) - 1, Ln(a * x) },
        { "a half that is lost beside a whole one", Exp(3 * Ln(a * x) / 2) - a * x, Ln(a * x) },
        { "the size in a logarithm", Ln(2 * x + 2 * a) - Ln(x + a), Sqrt(x) },
        { "the size in a power of e", Exp(Ln(2 * x + 2 * a) / 2) - Sqrt(x + a), Ln(x + a) },
        { "the root of the same number twice", Sqrt(a * x) - a, Sqrt(a) + Sqrt(x) },
        { "the root of the other number twice", Sqrt(a * x) - x, Sqrt(a) + Sqrt(x) },
        { "a root of 1/a^2", Sqrt(1 / (a * a * x * x)) - a * x, Ln(a * x) }
    };
    [Theory, MemberData(nameof(NotZero))]
    public void IsNotShownToBeZero(string why, Term term, Term other)
    {
        Assert.False(Algebra.ShowsZero(term, other), why);
        Assert.False(Algebra.ShowsZero(term + 0 * other, term), why);
    }

    // For x = -17 all of it has a value, and the two sides are 17 and -17. The kernel tries no x like that, so only the algebra can refuse it.
    [Theory]
    [InlineData("left", "0*sqrt(0*x*(x+17))+0*sqrt(x*(x+17)^2)+abs(x)", "right", "x")]
    [InlineData("left", "0*sqrt(0*x*(x+17))+sqrt(x*(x+17)^2)*abs(x)", "right", "x*sqrt(x*(x+17)^2)")]
    [InlineData("left", "0*sqrt((a-a)*x*(x+17))+0*sqrt(x*(x+17)^2)+abs(x)", "right", "x")]
    [InlineData("antiderivative", "x^2/2", "of", "0*sqrt(0*x*(x+17))+0*sqrt(x*(x+17)^2)+abs(x)")]
    [InlineData("left", "1+(1/10^100)^20*(e^(ln(b^2)/2)+0*sqrt(0*b))", "right", "1+(1/10^100)^20*b")]
    public void ARootOf0(string first, string left, string second, string right) => Assert.Equal("unknown", Ask(first, left, second, right));

    // The same, where the claim is true: so it is the sign that is missing above, and not something else.
    [Fact] public void IsShownToBeZero()
    {
        Assert.True(Algebra.ShowsZero(Abs(x) * a - Abs(a) * x, Ln(a * x)));
        Assert.True(Algebra.ShowsZero(Abs(a * x) + a * x, Ln(-1 * a * x)));
        Assert.True(Algebra.ShowsZero(Exp(Ln(x / a) / 2) * RootOfSquare(a) - Sqrt(a * x), Ln(x / a)));
        Assert.True(Algebra.ShowsZero(Exp(3 * Ln(Abs(x))) - x * x * Abs(x), Ln(a * x)));
        Assert.True(Algebra.ShowsZero(Abs(x) * a - Abs(a) * x, Ln(a * a * a * x)));
        Assert.True(Algebra.ShowsZero(Abs(x) - x, Ln(x * x * x)));
        Assert.True(Algebra.ShowsZero(Abs(x) + x, Ln(-1 / (x * x * x))));
        Assert.True(Algebra.ShowsZero(Abs(a) - a, Ln(a * a * a * x * x * x) + Ln(x)));
        Assert.True(Algebra.ShowsZero(Abs(a) - a, Ln(a * a * a * a * a)));
        Assert.False(Algebra.ShowsZero(Abs(a) - a * a * a, Ln(a * a * a * a * a)));
        Assert.True(Algebra.ShowsZero(Abs(x) - x, Sqrt(a * x) + Ln(a) + Ln(x * x)));
        Assert.True(Algebra.ShowsZero(Abs(a * c) + a * c, Ln(a * b) + Ln(-1 * b * c)));
        Assert.True(Algebra.ShowsZero(Abs(x) - x, Ln(a * x) + Ln(a)));
        Assert.True(Algebra.ShowsZero(Abs(1 - x) - (1 - x), Ln((1 + x) / (1 - x))));
        Assert.True(Algebra.ShowsZero(Abs(a - x) * a - Abs(a) * (a - x), Ln((a + x) / (a - x))));
        Assert.True(Algebra.ShowsZero(Exp(Ln(1 - x)) - (1 - x), Ln((1 + x) / (1 - x))));
        Assert.True(Algebra.ShowsZero(Sqrt(1 / (a * a * x * x)) - 1 / (a * x), Ln(a * x)));
        Assert.True(Algebra.ShowsZero(Abs(x) - x, Sqrt(2 * x) + Ln(x * x)));
        Assert.True(Algebra.ShowsZero(Sqrt(a * x) - Sqrt(a) * Sqrt(x), Sqrt(0 * a * x)));
        Assert.True(Algebra.ShowsZero(Ln(2 * x + 2 * a) - Ln(2) - Ln(x + a), Sqrt(x)));
    }

    // The logarithm of |x| is there, so x is not 0. It does not tell its sign, and e^(ln |x|) is not written with itself.
    [Fact] public void ThePowerItself()
    {
        Assert.True(Algebra.ShowsZero(Exp(3 * Ln(Abs(x))) - x * x * Abs(x), Ln(Abs(x))));
        Assert.False(Algebra.ShowsZero(Abs(x) - x, Ln(Abs(x))));
        Assert.False(Algebra.ShowsZero(Abs(x) - x, Ln(Abs(x) * a) + Ln(a)));
        // ln |2 e^x + 2| and ln |e^x + 1| are two letters, as a sum with a power of e in it is not taken apart.
        Assert.False(Algebra.ShowsZero(Exp(Ln(2 * Exp(x) + 2)) - Exp(x) - 1, Ln((2 * Exp(x) + 2) / x) + Ln((Exp(x) + 1) / x)));
        Assert.True(Algebra.ShowsZero(Exp(Ln(2 * Exp(x) + 2)) - 2 * Exp(x) - 2, Ln((2 * Exp(x) + 2) / x) + Ln((Exp(x) + 1) / x)));
    }

    // ---- the limits

    // Up to 100 squares are taken away. (a x)^203 is above 0 only if a x is, but this is not found.
    [Theory]
    [InlineData(201, true)]
    [InlineData(203, false)]
    public void ManySquares(int n, bool shown)
        => Assert.Equal(shown, Algebra.ShowsZero(Abs(a * x) - a * x, Ln(Enumerable.Range(0, n).Aggregate((Term)1, (product, _) => product * a * x))));

    // (a^3 x)^100 is above 0, and its logarithm has a letter 300 times. That is a square more than 100 times, so it is left as it is.
    [Fact] public void AHighPower()
    {
        var power = Enumerable.Range(0, 100).Aggregate((Term)1, (product, _) => product * a * a * a * x);
        Assert.False(Algebra.ShowsZero(Abs(x) - x, Ln(power)));
        Assert.False(Algebra.ShowsZero(Abs(x) - x, Ln(power * a)));
        Assert.True(Algebra.ShowsZero(Abs(a) - a, Ln(a * a * a) + Ln(power * x * x)));
        Assert.True(Algebra.ShowsZero(Exp(Ln(power)) - power, Ln(power)));
    }

    // Each logarithm tells a sign, and each of these is compared with the others.
    [Theory]
    [InlineData(5, true)]
    [InlineData(300, false)]
    [InlineData(3000, false)]
    public void ManySigns(int count, bool isShown)
    {
        var term = Enumerable.Range(1, count).Aggregate(Abs(x) * a - Abs(a) * x, (sum, k) => sum + 0 * Ln((x + k) * (a + k)));
        Assert.Equal(isShown, Algebra.ShowsZero(term, Ln(a * x)));
    }

    // The simpler forms of so many roots take more work than there is. Without them it is shown.
    [Fact] public void ManyRoots()
    {
        Term Sum(int count, Func<Term, Term> f) => Enumerable.Range(1, count).Aggregate((Term)0, (sum, k) => sum + f(k / (x * x + k)));
        Assert.True(Algebra.ShowsZero(Exp(Ln(x * x)) - x * x, Sum(12, Sqrt)));
        Assert.True(Algebra.ShowsZero(Exp(Ln(x * x)) - x * x, Sum(24, Ln)));
    }

    // 1/a^2 is not asked for where the claim has no root, as a long list takes much work.
    [Fact] public void ALongSum()
    {
        var sum = "abcdfghjklmnopqrstuvwyzABCDFGHJKLMNOPQRSTUVWYZ".Aggregate(x, (y, name) => y + Letter(name));
        Assert.True(Algebra.ShowsZero(Exp(Ln(x * x)) - x * x, Ln(sum)));
    }

    [Fact] public void OnASmallStack()
    {
        var term = Enumerable.Range(1, 3_000).Aggregate(a * x, (y, k) => Ln(y * (x + k)));
        var shown = true;
        var thread = new Thread(() => shown = Algebra.ShowsZero(Abs(x) - x, term), 1 << 18);
        thread.Start();
        thread.Join();
        Assert.False(shown);
    }
}
