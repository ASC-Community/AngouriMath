//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

/// <summary>The algebra keeps a number as a product of powers, and multiplies out as little as it can.</summary>
public class LongerFormulasTest
{
    private static readonly Term x = X, a = Letter('a'), b = Letter('b'), c = Letter('c'), d = Letter('d');

    private static string Check(string letters, string left, string right)
        => (string)JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = "=", ["right"] = right, ["for_all"] = new JsonArray([.. letters.Prepend('x').Select(letter => (JsonNode)letter.ToString())]) }.ToJsonString()))!["status"]!;

    private static Term Power(Term term, int n) => Enumerable.Range(0, n).Aggregate((Term)1, (product, _) => product * term);

    // ---- what is proved

    [Fact] public void ManyPowersBelow()
        => Assert.Equal("proved", Check("a", string.Join("+", Enumerable.Range(1, 20).Select(k => $"1/a^{k}")), $"({string.Join("+", Enumerable.Range(0, 20).Select(k => $"a^{k}"))})/a^20"));

    [Theory]
    [InlineData("a", "(x+a)^90*(x-a)^90/((x+a)^89*(x-a)^89)", "x^2-a^2")]
    [InlineData("abc", "1/(a^9*b^9*c^9*(x+a)^9)+1/(a^9*b^9*c^8*(x+a)^9)+1/(a^9*b^8*c^9*(x+a)^9)+1/(a^8*b^9*c^9*(x+a)^9)", "(1+a+b+c)/(a^9*b^9*c^9*(x+a)^9)")]
    [InlineData("abc", "x/((a-b)^9*(b-c)^9*(c-x)^9)+x/((a-b)^8*(b-c)^9*(c-x)^9)+x/((a-b)^9*(b-c)^8*(c-x)^9)+x/((a-b)^9*(b-c)^9*(c-x)^8)", "x*(1+a-x)/((a-b)^9*(b-c)^9*(c-x)^9)")]
    // The same factor in another form: with another sign, size, order, or letter before it.
    [InlineData("a", "(a-x)^3/(x-a)^2", "a-x")]
    [InlineData("ab", "(2*a+2*b)^50/(3*b+3*a)^50", "(2/3)^50")]
    [InlineData("ab", "x^50*(a+b)^50/(x*a+x*b)^50", "1")]
    [InlineData("ab", "1/(a*x+a*b)^20+1/(a*x+a*b)^19", "(1+a*x+a*b)/(a^20*(x+b)^20)")]
    // Letters for functions.
    [InlineData("a", "sqrt(x)^90/x^44", "x")]
    [InlineData("a", "1/sqrt(x+a)^40+1/sqrt(x+a)^41", "(1+sqrt(x+a))/((x+a)^20*sqrt(x+a))")]
    [InlineData("a", "e^(50*a*x)/e^(49*a*x)", "e^(a*x)")]
    // The square of sqrt(x)/sqrt(2) is x/2 below the other root too.
    [InlineData("a", "sqrt(1 + (sqrt(x)/sqrt(2))^2)*sqrt(2)", "sqrt(2 + x)")]
    [InlineData("a", "sqrt(3 + (sqrt(a)*sqrt(x)/sqrt(2))^2)*sqrt(2)", "sqrt(6 + a*x)")]
    [InlineData("a", "sin(a*x)^30/((1+cos(a*x))^30*(1-cos(a*x))^30)", "1/sin(a*x)^30")]
    // No factor is 0 for every x here. The product is, when it is multiplied out: x^2 - x^2.
    [InlineData("a", "(abs(x)+x)*(abs(x)-x)", "0")]
    [InlineData("a", "(abs(x)+x)*(abs(x)-x)*(sqrt(a)+1)/(sqrt(a)+2)", "0")]
    public void Proved(string letters, string left, string right) => Assert.Equal("proved", Check(letters, left, right));

    // 455 products when it is multiplied out, and once with one of them wrong by 10^-90.
    [Theory]
    [InlineData("", "proved")]
    [InlineData("+10^(-90)*a^2*b^3*c^4*x^3", "refuted")]
    public void OneOf455(string wrong, string status)
        => Assert.Equal(status, Check("abc", "(a+b+c+x)^12+1/a^9", "(a+b)^12+(c+x)^12+" + string.Join("+", Enumerable.Range(1, 11).Select(k => $"{Choose(12, k)}*(a+b)^{k}*(c+x)^{12 - k}")) + "+1/a^9" + wrong));
    private static long Choose(int n, int k) => k == 0 ? 1 : Choose(n - 1, k - 1) * n / k;

    // From Rubi's files. It needs the rules for sines and those for signs. The first ones end with a step that is too heavy, and that is not done.
    // So it may not count against the second ones as if it had been done.
    [Fact] public void TheRulesForSignsHaveWorkLeft() => Assert.Equal("proved", (string)JsonNode.Parse(Claims.Check(new JsonObject
    {
        ["antiderivative"] = "-3/4*c^(5/2)*arctan(1-sqrt(2)*sqrt(d)*sqrt(c*sin(a+b*x))/(sqrt(c)*sqrt(d*cos(a+b*x))))/(b*sqrt(2)*sqrt(d))"
                             + "+3/4*c^(5/2)*arctan(1+sqrt(2)*sqrt(d)*sqrt(c*sin(a+b*x))/(sqrt(c)*sqrt(d*cos(a+b*x))))/(b*sqrt(2)*sqrt(d))"
                             + "+3/8*c^(5/2)*ln(sqrt(c)-sqrt(2)*sqrt(d)*sqrt(c*sin(a+b*x))/sqrt(d*cos(a+b*x))+sqrt(c)*tan(a+b*x))/(b*sqrt(2)*sqrt(d))"
                             + "-3/8*c^(5/2)*ln(sqrt(c)+sqrt(2)*sqrt(d)*sqrt(c*sin(a+b*x))/sqrt(d*cos(a+b*x))+sqrt(c)*tan(a+b*x))/(b*sqrt(2)*sqrt(d))-1/2*c*(c*sin(a+b*x))^(3/2)*sqrt(d*cos(a+b*x))/(b*d)",
        ["of"] = "(c*sin(a+b*x))^(5/2)/(d*cos(a+b*x))^(1/2)",
        ["for_all"] = new JsonArray("x", "a", "b", "c", "d")
    }.ToJsonString()))!["status"]!);

    // ---- the algebra by itself: a false claim is nearly always refuted before the algebra is asked. Each of these terms has a value for some numbers, and is not 0 for some.

    public static readonly TheoryData<string, Term> NotZero = new()
    {
        { "a factor above the line and below it, but not as often", (x - a) * (x + a) / (x - a) - (x - a) },
        { "a power too much", Power(x - a, 3) / Power(x - a, 2) - 1 },
        { "a power too few", Power(x - a, 2) / Power(x - a, 3) - 1 },
        { "an odd power of the opposite", Power(a - b, 3) / Power(b - a, 2) - (b - a) },
        { "below the line, an odd power of the opposite", 1 / Power(a - b, 3) - 1 / Power(b - a, 3) },
        { "another size", (2 * a + 2 * b) / (3 * a + 3 * b) - 1 },
        { "a size to a power", Power(2 * a + 2 * b, 3) - 2 * Power(a + b, 3) },
        { "a size to a power, below", 1 / Power(2 * a + 2 * b, 3) - 1 / (2 * Power(a + b, 3)) },
        { "a letter in all of it", (x * a + x * b) / (a + b) - 1 },
        { "a letter to another power", (x * x * a + x * b) / (x * a + b) - x * x },
        { "a letter in some of it", (x * a + b) / (a + b) - x },
        { "two fractions, and the lowest power of each factor", 1 / (a * b * b) + 1 / (a * a * b) - (a + b) / (a * a * b) },
        { "a factor that only one of three has", 1 / a + 1 / a + 1 / (a * b) - (2 + b) / (a * b) },
        { "a factor in the first two, and below the third", a * x + a * b + 1 / a - (x + b + 1) / a },
        { "a factor above in one and below in another", (x + a) * b + b / (x + a) - 2 * b },
        { "the last is not there", 1 / a + 1 / (a * a) + 1 / (a * a * a) - (a * a + a) / (a * a * a) },
        { "a product that is not multiplied out", (Sqrt(x * x) + x) * (Sqrt(x * x) + x) },
        { "a product of two sums", (Sqrt(x * x) + x) * (Sqrt(x * x) - a) },
        { "a root to an odd power", Power(Sqrt(x), 5) - x * x },
        { "a root to an odd power, below", 1 / Power(Sqrt(x), 5) - 1 / (x * x) },
        { "a root to an even power", Power(Sqrt(x), 6) - x * x },
        { "a coefficient with a root", (Sqrt(2) * x + a) / (Sqrt(3) * x + a) - 1 },
        { "two sizes with a root", (Sqrt(2) * x) / (Sqrt(3) * x) - 1 },
        { "the opposite angle", Sin(a - x) * a - Sin(x - a) * a },
        { "a power of e", Exp(a * x) / Exp(b * x) - Exp(a * x) },
        { "a power of e with one factor more", Exp(a) - Exp(a * b) },
        { "a power of e with one factor less", Exp(a * b) - Exp(a) },
        { "a power of e with another power in it", Exp(x) - Exp(x * x) },
        { "a power of e with another size in it", Exp(x) - Exp(2 * x) },
        { "a power of e to a power", Power(Exp(x) * x, 3) - Exp(x) * Power(x, 3) },
        { "an angle with one factor more", Sin(a) * x - Sin(a * b) * x },
        { "an angle with one factor less", Sin(a * b) * x - Sin(a) * x },
        { "an angle with another power in it", Cos(x) - Cos(x * x) },
        { "two angles with the same letters", Cos((x + a) * b) - Cos((x + a) * b * b) },
        { "a size in a logarithm", Exp(3 * Ln(2 * x)) - 2 * Power(x, 3) },
        { "one coefficient is 0, and only its enclosure shows it", (Sqrt(2) * Sqrt(3) - Sqrt(6)) * x + a },
        { "one of 286 is wrong", Power(a + b + c + x, 10) - Power(x + a + (b + c), 10) - new Rational(1, 1_000_000_000) * Power(a, 3) * Power(b, 3) * c * Power(x, 3) },
        { "two that are 1, and not one", (x - a) / (x - a) + (x - b) / (x - b) - 1 }
    };
    [Theory, MemberData(nameof(NotZero))]
    public void IsNotShownToBeZero(string why, Term term) => Assert.False(Algebra.ShowsZero(term, term), why);

    [Fact] public void IsShownToBeZero()
    {
        Assert.True(Algebra.ShowsZero((x - a) / (x - a) + (x - b) / (x - b) - 2));
        Assert.True(Algebra.ShowsZero(1 / Power(a - b, 3) + 1 / Power(b - a, 3)));
        Assert.True(Algebra.ShowsZero(a * x + a * b + 1 / a - (x * a * a + b * a * a + 1) / a));
        Assert.True(Algebra.ShowsZero(1 / Power(Sqrt(x), 5) - 1 / (x * x * Sqrt(x))));
        Assert.True(Algebra.ShowsZero((Sqrt(2) * x + a) / (Sqrt(8) * x + 2 * a) - new Rational(1, 2)));
        Assert.True(Algebra.ShowsZero(Sin(a - x) * a + Sin(x - a) * a));
    }

    // e^(n ln x) is x^n. For n = 10^30 that is more than an int, and more steps than can be done.
    [Fact] public void AVeryHighPowerFromALogarithm()
    {
        foreach (var n in new[] { BigInteger.One << 30, BigInteger.Pow(10, 12), -BigInteger.Pow(10, 12), BigInteger.Pow(10, 30), -BigInteger.Pow(10, 30) }.Select(n => new Rational(n, 1)))
        {
            Assert.False(Shows(Exp(n * Ln(x)) - 1));
            Assert.False(Shows(Exp(n * Ln(3 * x + a)) - x));
        }
        Assert.True(Shows(Exp(30 * Ln(3 * x)) - Power(3, 30) * Power(x, 30)));
        Assert.True(Shows(Exp(1000 * Ln(x)) - Power(x, 500) * Power(x, 500)));
        Assert.False(Shows(Exp(1001 * Ln(x)) - Power(x, 500) * Power(x, 501)));

        // The term itself tells that x is above 0.
        static bool Shows(Term term) => Algebra.ShowsZero(term, term);
    }

    // ---- no numbers for which it has a value

    // Whatever is asked, it does not fail on a division by 0.
    [Fact] public void DividedBy0()
    {
        foreach (var term in new[] { 1 / (a - a), x / (0 * a) - 1, 1 / ((a - a) * (a - a)) + 1, Exp(1 / (a - a)) - 1, Sin(1 / (a - a)) - x, Exp(-3 * Ln(a - a)) - 1, 1 / Sqrt(a - a) - x })
            Assert.False(Algebra.ShowsZero(term, term));
    }

    [Theory]
    [InlineData("a", "(x-x)/(x-x)", "1")]
    [InlineData("a", "(a-a)/(x*(a-a))", "1/x")]
    [InlineData("ab", "0/((a+b)^2-a^2-2*a*b-b^2)", "0")]
    [InlineData("a", "(x-a)/(x-a)", "1+0/(a-a)")]
    public void NoValue(string letters, string left, string right) => Assert.Equal("unknown", Check(letters, left, right));

    // ---- the limits

    // (x + a)^1000 is read, and (x + a)^1001 is not. Then nothing is shown.
    [Fact] public void TheHighestPower()
    {
        Term Even(int n) => n == 1 ? x + a : n % 2 == 0 ? Even(n / 2) * Even(n / 2) : Even(n - 1) * (x + a);
        Assert.True(Algebra.ShowsZero(Even(1000) / Even(999) - (x + a)));
        Assert.False(Algebra.ShowsZero(Even(1001) / Even(1000) - (x + a)));
        Assert.True(Algebra.ShowsZero(1 / Even(1000) - 1 / (Even(999) * (a + x))));
        Assert.False(Algebra.ShowsZero(1 / Even(1000) / (x + a) - 1 / (Even(999) * (a + x)) / (a + x)));
    }
    // (x + a)^(2^40): as an int its power would be 0 again after 32 steps.
    [Fact] public void APowerThatIsTooLargeForAnInt()
    {
        for (var steps = 28; steps < 70; steps += 3)
        {
            var power = Enumerable.Range(0, steps).Aggregate(x + a, (y, _) => y * y);
            Assert.False(Algebra.ShowsZero(power - 1));
            Assert.False(Algebra.ShowsZero(1 / power - 1));
        }
    }
    // The sizes 3^(2^k) get as long as they can.
    [Fact] public void ALongSize()
    {
        var power = Enumerable.Range(0, 40).Aggregate(3 * x, (y, _) => y * y);
        Assert.False(Algebra.ShowsZero(power - 1));
        Assert.False(Algebra.ShowsZero(1 / power - 1));
    }
    [Fact] public void MoreThan200Letters()
    {
        // Each product in (a^50 + b^50)(c^50 + d^50) has 100 letters, and with x^100 there are 200.
        var product = (Power(a, 50) + Power(b, 50)) * (Power(c, 50) + Power(d, 50));
        var other = (Power(d, 50) + Power(c, 50)) * Power(b, 50) + Power(a, 50) * Power(d, 50) + Power(a, 50) * Power(c, 50);
        Assert.True(Algebra.ShowsZero(product - other));
        Assert.True(Algebra.ShowsZero((Power(x, 100) + 1) * product - Power(x, 100) * other - other));
        Assert.False(Algebra.ShowsZero((Power(x, 101) + 1) * product - Power(x, 101) * other - other));
    }

    // (x^150 + k)^2 is not multiplied out, as x^300 is too long. So these are compared without a result, and that is work too:
    // there is only room for some thousands of powers of e before the next kind of letter begins.
    [Theory]
    [InlineData(100, true)]
    [InlineData(500, false)]
    [InlineData(5000, false)]
    public void ManyThatCannotBeCompared(int count, bool isShown)
    {
        var long_ = Power(x, 150);
        Term Sum(Func<Term, Term> function) => Enumerable.Range(1, count).Aggregate(a - a, (sum, k) => sum + 0 * function((long_ + k) * (long_ + k)));
        var (power, sine) = (Sum(Exp), Sum(argument => Sin(argument) * Sin(x)));
        Assert.Equal(isShown, Algebra.ShowsZero(power, power));
        Assert.Equal(isShown, Algebra.ShowsZero(sine, sine));
    }

    // Each root is compared with the products of two others, for sqrt(a x) = sqrt(a) sqrt(x).
    [Theory]
    [InlineData(20, true)]
    [InlineData(300, false)]
    public void ManyRoots(int count, bool isShown)
    {
        var term = Enumerable.Range(1, count).Aggregate(Sqrt(a * x) - Sqrt(a) * Sqrt(x), (sum, k) => sum + 0 * Sqrt(x + k));
        Assert.Equal(isShown, Algebra.ShowsZero(term, term));
    }

    // Many factors, that no two of the fractions have in common.
    [Fact] public void ManyFactors()
    {
        var sum = Enumerable.Range(1, 300).Aggregate((Term)0, (total, k) => total + 1 / (x + k * a));
        Assert.False(Algebra.ShowsZero(sum - 1));
        var product = Enumerable.Range(1, 300).Aggregate((Term)1, (total, k) => total * (x + k * a));
        Assert.True(Algebra.ShowsZero(product / product - 1));
    }

    [Fact] public void OnASmallStack()
    {
        var term = Enumerable.Range(0, 5_000).Aggregate(a, (y, k) => (y + k) * (x + k) / (b + k));
        var shown = true;
        var thread = new Thread(() => shown = Algebra.ShowsZero(term - 1, term), 1 << 18);
        thread.Start();
        thread.Join();
        Assert.False(shown);
    }
}
