//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using Xunit;
using static AngouriMath.Kernel.PolynomialInNames;

namespace AngouriMath.KernelTests;

public sealed class RootSetWithNamesTest
{
    private static readonly PolynomialInNames x = Letter('x'), a = Letter('a'), b = Letter('b'), c = Letter('c'), d = Letter('d');

    /// <summary>above/below, and (center + factor sqrt(radicand/under))/below.</summary>
    private static RootWithNames Is(PolynomialInNames above, PolynomialInNames? below = null) => new(above, below ?? 1);
    private static RootWithNames Sqrt(PolynomialInNames radicand, PolynomialInNames? factor = null, PolynomialInNames? center = null, PolynomialInNames? under = null, PolynomialInNames? below = null)
        => new(center ?? 0, factor ?? 1, radicand, under ?? 1, below ?? 1);
    private static RootWithNames[] Both(PolynomialInNames radicand, PolynomialInNames? center = null, PolynomialInNames? under = null, PolynomialInNames? below = null)
        => [Sqrt(radicand, 1, center, under, below), Sqrt(radicand, -1, center, under, below)];

    private static void Proved(PolynomialInNames p, PolynomialInNames[] notZero, params RootWithNames[] claimed) => Assert.IsType<Finding.Proved>(RootSetWithNames.Check(p, notZero, claimed));
    private static void Refuted(string reason, PolynomialInNames p, PolynomialInNames[] notZero, params RootWithNames[] claimed) => Assert.Equal(new Finding.Refuted(reason), RootSetWithNames.Check(p, notZero, claimed));
    private static void Unknown(PolynomialInNames p, PolynomialInNames[] notZero, params RootWithNames[] claimed) => Assert.IsType<Finding.Unknown>(RootSetWithNames.Check(p, notZero, claimed));
    private const string NotFound = "no proof was found, and no numbers for the names that show it to be false", Stopped = "the work was stopped before a proof was found, or numbers for the names that show it to be false";

    // ---- by hand

    [Fact] public void TheRootOfXMinusA() => Proved(x - a, [], Is(a));
    [Fact] public void TheRootsOfXSquaredMinusA() => Proved(x * x - a, [], Both(a));
    [Fact] public void AWrongSign() => Refuted("for a = 1: 0 + sqrt(-1) is not a root", x * x - a, [], Both(-1 * a));
    [Fact] public void AWrongSignWithoutARoot() => Refuted("for a = 1: -1 is not a root", x - a, [], Is(-1 * a));
    // For a = 0 the one number 0 is right, so this needs a second example.
    [Fact] public void OneRootOfAPair() => Refuted("for a = 1: there are 2 different roots, and 1 are given", x * x - a, [], Sqrt(a));

    // a x - b: b/a, where a is not 0. For a = b = 0 every number is a root.
    [Fact] public void AXMinusB() => Proved(a * x - b, [a], Is(b, a));
    [Fact] public void AXMinusBWithoutItsCondition() => Refuted("for a = 0, b = 0: b/a has no value", a * x - b, [], Is(b, a));
    [Fact] public void AXMinusBWithTheWrongCondition() => Refuted("for a = 0, b = 1: b/a has no value", a * x - b, [b], Is(b, a));

    // a x^2 + b x + c, in two ways: (-b +- sqrt(b^2 - 4ac))/(2a) and -b/(2a) +- sqrt(b^2/(4a^2) - c/a), which is (-b +- 2a sqrt((b^2 - 4ac)/(4a^2)))/(2a).
    private static readonly PolynomialInNames Quadratic = a * x * x + b * x + c, Discriminant = b * b - 4 * a * c;
    [Fact] public void TheQuadraticFormula() => Proved(Quadratic, [a], Both(Discriminant, center: -1 * b, below: 2 * a));
    [Fact] public void TheQuadraticFormulaWithAFractionUnderTheRoot() => Proved(Quadratic, [a],
        Sqrt(Discriminant, 2 * a, -1 * b, 4 * a * a, 2 * a), Sqrt(Discriminant, -2 * a, -1 * b, 4 * a * a, 2 * a));
    [Fact] public void TheQuadraticFormulaWithoutItsCondition() => Refuted("for a = 0, b = 0, c = 0: (-b + sqrt(-4*a*c + b^2))/(2*a) has no value", Quadratic, [], Both(Discriminant, center: -1 * b, below: 2 * a));
    [Fact] public void TheQuadraticFormulaWithAWrongSign() => Refuted("for a = 1, b = 0, c = 1: 1 is not a root", Quadratic, [a], Both(b * b + 4 * a * c, center: -1 * b, below: 2 * a));
    [Fact] public void TheQuadraticFormulaDividedByAOnly() => Refuted("for a = 1, b = 0, c = 1: 0 + sqrt(-4) is not a root", Quadratic, [a], Both(Discriminant, center: -1 * b, below: a));

    // x^4 - a^4 = (x - a)(x + a)(x^2 + a^2), and i a and -i a are the two square roots of -a^2.
    [Fact] public void XToThe4MinusAToThe4() => Proved(x * x * x * x - a * a * a * a, [], [Is(a), Is(-1 * a), .. Both(-1 * a * a)]);
    [Fact] public void ITimesA() => Proved(x * x + a * a, [], Sqrt(-1, a), Sqrt(-1, -1 * a));

    [Fact] public void ARootTwiceInThePolynomial() => Proved((x - a) * (x - a) * (x - b), [], Is(a), Is(b));
    [Fact] public void ARootTooFew() => Refuted("for a = 0, b = 1: there are 2 different roots, and 1 are given", (x - a) * (x - a) * (x - b), [], Is(a));
    [Fact] public void ARootTooMany() => Refuted("for a = 1: 0 is not a root", x - a, [], Is(a), Is(0));

    // sqrt(a^2) is a or -a, and which one depends on a. Both together are both.
    [Fact] public void XSquaredMinusASquared() => Proved(x * x - a * a, [], Is(a), Is(-1 * a));
    [Fact] public void XSquaredMinusASquaredWithRoots() => Proved(x * x - a * a, [], Both(a * a));
    [Fact] public void TheRootOfASquareIsNotAlwaysA() => Refuted("for a = -1: 1 is not a root", x - a, [], Sqrt(a * a));

    // ---- which number a square root is

    // sqrt(-1) sqrt(a) and sqrt(-a) are different for a below 0. As a pair they are the same two numbers, but here each has its partner missing.
    [Fact] public void APairOfTwoDifferentRoots() => Refuted("for a = 0, b = 1: -1 is not a root", x * x - a, [], Sqrt(a), Sqrt(b, -1));
    [Fact] public void TheSameRootTwiceIsNoPair() => Refuted("for a = 1: there are 2 different roots, and 1 are given", x * x - a, [], Sqrt(a), Sqrt(4 * a, 1, below: 2));
    // 1/sqrt(a) is sqrt(a)/a and also sqrt(1/a) but for a below 0: there 1/i = -i, and sqrt(1/-1) = i.
    [Fact] public void OneOverA() => Proved(a * x * x - 1, [a], Both(1, under: a));
    [Fact] public void OneOverANeedsItsCondition() => Refuted("for a = 0: sqrt(1/a) has no value", a * x * x - 1, [], Both(1, under: a));
    [Fact] public void APartnerMayBeWrittenInAnotherWay() => Proved(4 * (x - a) * (x - a) - b, [], Sqrt(b, 1, 2 * a, 1, 2), Sqrt(3 * b, 2, -4 * a, 3, -4));
    // The center of the first is a, and of the second -a.
    [Fact] public void ThePartnerHasTheSameCenter() => Refuted("for a = 1, b = 0: -1 is not a root", (x - a) * (x - a) - b, [], Sqrt(b, 1, a), Sqrt(b, -1, -1 * a));
    [Fact] public void ThePartnerHasTheSameFactor() => Refuted("for a = 1: -2 is not a root", x * x - a, [], Sqrt(a), Sqrt(a, -2));
    // Two of four roots, one of each pair. The polynomials of both are factors, so only the look for the partner shows that two are missing.
    [Fact] public void HalfOfTwoPairsWithDifferentRoots() => Refuted("for a = 0, b = 1: there are 3 different roots, and 2 are given", (x * x - a) * (x * x - b), [], Sqrt(a), Sqrt(b, -1));
    [Fact] public void HalfOfTwoPairsWithDifferentCenters() => Refuted("for a = 1, b = 1: there are 4 different roots, and 2 are given",
        ((x - a) * (x - a) - b) * ((x - 2 * a) * (x - 2 * a) - b), [], Sqrt(b, 1, a), Sqrt(b, -1, 2 * a));
    [Fact] public void HalfOfTwoPairsWithDifferentFactors() => Refuted("for a = 1: there are 4 different roots, and 2 are given", (x * x - a) * (x * x - 4 * a), [], Sqrt(a), Sqrt(a, -2));
    [Fact] public void TheRootOf0IsNoRoot() => Proved(x - a, [], Sqrt(0, b, a));
    [Fact] public void NoTimesARoot() => Proved(x - a, [], Sqrt(b, 0, a));
    [Fact] public void NoTimesARootStillNeedsItToHaveAValue() => Refuted("for a = 0, b = 0: a has no value", x - a, [], Sqrt(1, 0, a, b));

    // ---- true for most values

    [Fact] public void TheHighestCoefficientIs0() => Refuted("for a = 3, b = 0: every number is a root of the zero polynomial", (a - 3) * (x - b), [], Is(b));
    [Fact] public void TheHighestCoefficientIsNot0() => Proved((a - 3) * (x - b), [a - 3], Is(b));
    // For a = 0 this is x, with one root. The other is -1/a, which has no value there.
    [Fact] public void ARootIsLost() => Refuted("for a = 0: -1/a has no value", a * x * x + x, [], Is(0), Is(-1, a));
    [Fact] public void TheOtherRootIsNotLost() => Proved(a * x * x + x, [a], Is(0), Is(-1, a));

    // ---- polynomials without x, and no roots

    [Fact] public void ANumberHasNoRoots() => Proved(5, []);
    [Fact] public void ANameThatIsNot0HasNoRoots() => Proved(a, [a]);
    [Fact] public void ANameMayBe0() => Refuted("for a = 0: every number is a root of the zero polynomial", a, []);
    [Fact] public void ANumberHasNoRootsSoNoneCanBeGiven() => Refuted("for a = 1: 1 is not a root", a, [a], Is(a));
    [Fact] public void EveryNumberIsARootOf0() => Refuted("every number is a root of the zero polynomial", 0, []);
    [Fact] public void NoRootsAreGiven() => Refuted("for a = 0: there are 1 different roots, and 0 are given", x - a, []);
    [Fact] public void WithoutNames() => Proved(x * x - 2, [], Both(2));
    [Fact] public void WithoutNamesAndRefuted() => Refuted("0 + sqrt(3) is not a root", x * x - 2, [], Both(3));

    // ---- which polynomials are not 0

    // 6 a^2 (a - b) is 6 times a, a and a - b.
    [Fact] public void AProductOfConditions() => Proved(6 * a * a * (a - b) * x - c, [a, 2 * a - 2 * b], Is(c, 6 * a * a * (a - b)));
    [Fact] public void AConditionThatIsNotEnough() => Refuted("for a = 1, b = 1, c = 0: c/(a^2 - a*b) has no value", a * (a - b) * x - c, [a], Is(c, a * (a - b)));
    [Fact] public void AConditionThatIsNever0() => Proved(x - a, [5, 0], Is(a));
    [Fact] public void ASum() => Refuted("for a = 1, b = -1: every number is a root of the zero polynomial", (a + b) * (x - 1), [a, b], Is(1));
    // True, as a b is not 0 only where a is not. But a is not a product of the conditions.
    [Fact] public void AFactorOfAConditionIsUnknown() => Assert.Equal(new Finding.Unknown(NotFound), RootSetWithNames.Check(a * x - 1, [a * b], [Is(1, a)]));
    // a^2 + b^2 + 1 is never 0 for real numbers. For b = 0 and a = i it is, and the examples are whole numbers.
    [Fact] public void ZeroForComplexNumbersOnlyIsUnknown() => Unknown((a * a + b * b + 1) * (x - 1), [], Is(1));

    // ---- the same root in two ways

    [Fact] public void ARootWrittenTwice() => Proved(x - a, [], Is(a), Is(a));
    [Fact] public void ARootWrittenInTwoWays() => Proved(x - a, [b], Is(a), Is(a * b, b));
    [Fact] public void ARootWithoutAValueIsNoRoot() => Refuted("for a = 0, b = 0: a*b/b has no value", x - a, [], Is(a * b, b));
    [Fact] public void ARootAndItsPairIsUnknown() => Unknown(x * x - a * a, [], [Is(a), Is(-1 * a), .. Both(a * a)]);

    // ---- the numbers that are used to guess prove nothing

    // How often a factor is taken is found at a = 97^2 = 9409. There a is the root.
    [Fact] public void RightWhereItIsGuessed() => Refuted("for a = 0: 0 is not a root", x - 97 * 97, [], Is(a));

    // ---- a limit on the work

    // (x - 1) ... (x - 10), and each root k is written as k (a + k b + k^2 c + ...)/(a + k b + k^2 c + ...). The product of all these has too many terms.
    [Theory, InlineData(4, true), InlineData(10, false)]
    public void TooManyTerms(int count, bool proved)
    {
        PolynomialInNames p = 1;
        var (roots, notZero) = (new List<RootWithNames>(), new List<PolynomialInNames>());
        for (var k = 1; k <= count; k++)
        {
            p *= x - k;
            notZero.Add(a + k * (b + k * (c + k * (d + k * (Letter('m') + k * (Letter('n') + k * Letter('p')))))));
            roots.Add(Is(k * notZero[^1], notZero[^1]));
        }
        Assert.Equal(proved ? typeof(Finding.Proved) : typeof(Finding.Unknown), RootSetWithNames.Check(p, notZero, roots).GetType());
    }

    // False for a = 60 only, which is the 120th number of 0, 1, -1, 2, -2, ...
    [Fact] public void ManyExamplesAreTried() => Refuted("for a = 60: every number is a root of the zero polynomial", (a - 60) * x, [], Is(0));
    // False for a = 200 only.
    [Fact] public void NotAllNumbersAreTried() => Unknown((a - 200) * x, [], Is(0));
    // Equal roots are looked at once, so different ones may not be taken for equal.
    [Fact] public void EqualPolynomials()
    {
        Assert.True((a + b).Equals(b + a));
        Assert.False(a.Equals(2 * a));
        Assert.False(a.Equals(a + b));
        Assert.False((a + b).Equals(a));
    }
    [Fact] public void RootsThatDifferByAFactor()
    {
        Refuted("for a = 1: 2 is not a root", x - a, [], Is(a), Is(2 * a));
        Refuted("for a = 1: 2 is not a root", x - a, [], Is(2 * a, 2), Is(2 * a));
        Refuted("for a = 1: 0 + sqrt(2) is not a root", x * x - a, [], [.. Both(2 * a, under: 2), .. Both(2 * a)]);
        Refuted("for a = 1: 3 is not a root", (x - a) * (x - a) - a, [], [.. Both(a, a), .. Both(a, 2 * a)]);
    }
    // The root 1, 40 times as (k g)/(k g). Then each time with another g of 171 terms, and last 1 and -1 as g sqrt(1)/g and -g sqrt(1)/g.
    // The last two are true, but not proved, as a^2 + 1 may be 0.
    [Fact] public void ManyEqualRoots() => Proved(x - 1, [Sum(0)], [.. Enumerable.Range(1, 40).Select(k => Is(k * Sum(0), k * Sum(0)))]);
    [Fact] public void ManyDifferentRoots() => Stops((a * a + 1) * (x - 1), g => [Is(g, g)]);
    [Fact] public void ManyDifferentPairs() => Stops((a * a + 1) * (x * x - 1), g => [Sqrt(1, g, below: g), Sqrt(1, -1 * g, below: g)]);
    // Here the limit is passed while values are worked out. Some are 0 then that are not, and that refutes nothing.
    [Fact] public void ManyDifferentRootsWithoutConditions() => Stops(x - 1, g => [Is(g, g)], k => Enumerable.Repeat(a * a + new Rational(1, k + 3) * b * b + new Rational(1, 7), 17).Aggregate((PolynomialInNames)1, (product, f) => product * f), withConditions: false);
    private static void Stops(PolynomialInNames p, Func<PolynomialInNames, RootWithNames[]> roots, Func<int, PolynomialInNames>? sum = null, bool withConditions = true)
    {
        var sums = Enumerable.Range(0, 40).Select(sum ?? Sum).ToList();
        var time = System.Diagnostics.Stopwatch.StartNew();
        Assert.Equal(new Finding.Unknown(Stopped), RootSetWithNames.Check(p, withConditions ? sums : [], [.. sums.SelectMany(roots)]));
        Assert.True(time.Elapsed < TimeSpan.FromSeconds(60), $"{time.Elapsed}");
    }
    private static PolynomialInNames Sum(int k) => Enumerable.Repeat(a + new Rational(1, k + 3) * b + 1, 17).Aggregate((PolynomialInNames)1, (product, f) => product * f);
    [Fact] public void WithoutNamesThereIsOneExample() => Unknown(x * x - 1, [], [Is(1), Is(-1), .. Both(1)]);

    // The roots of (x - 1/below) (x - 2/below) ... (x - 36/below) (a - last) are 1/below, ..., 36/below. That is false for a = last only. With a high degree or long numbers fewer examples are tried.
    [Theory, InlineData(1, 0, true), InlineData(10, 0, false), InlineData(1, 60, false)]
    public void ALongSearchStops(int last, int powerBelow, bool refuted)
    {
        var roots = Enumerable.Range(1, 36).Select(k => new Rational(k, System.Numerics.BigInteger.Pow(7, powerBelow))).ToList();
        var p = roots.Aggregate(a - last, (product, root) => product * (x - root));
        Assert.Equal(refuted ? typeof(Finding.Refuted) : typeof(Finding.Unknown), RootSetWithNames.Check(p, [], [.. roots.Select(root => Is(root))]).GetType());
    }

    // ---- x is not a name

    [Fact] public void XIsNotARoot() => Assert.Throws<ArgumentException>(() => RootSetWithNames.Check(x - a, [], [Is(x)]));
    [Fact] public void XIsNotUnderARoot() => Assert.Throws<ArgumentException>(() => RootSetWithNames.Check(x - a, [], Both(1, under: x)));
    [Fact] public void XIsNotInACondition() => Assert.Throws<ArgumentException>(() => RootSetWithNames.Check(x - a, [x], [Is(a)]));
    // Nothing is claimed then: every solution set would be right.
    [Fact] public void ZeroIsNotNotZero() => Assert.Throws<ArgumentException>(() => RootSetWithNames.Check(x - a, [a, b - b], [Is(a)]));
    [Fact] public void ADigitIsNotAName() => Assert.Throws<ArgumentException>(() => Letter('1'));


    // ---- polynomials

    [Fact] public void ProductsInAnyOrderAreEqual() => Assert.True(((a + b) * (a - b) * x - x * (a * a - b * b)).IsZero);
    [Fact] public void DifferentPolynomialsAreNotEqual() => Assert.False((a * b - a - b).IsZero);
    // (x + 2)^2 b/3 at b = 6 is 2x^2 + 8x + 8.
    [Fact] public void NumbersForNames() => Assert.Equal([8, 8, 2], (new Rational(1, 3) * b * (x + 2) * (x + 2)).At(letter => letter == 'x' ? new(0, 1) : new(6)).Coefficients);
    [Fact] public void TheHighestCoefficient() => Assert.True((((a + 1) * x * x + b * x * x + c * x).HighestCoefficient() - (a + b + 1)).IsZero);
    [Fact] public void AMultiple() => Assert.Equal((new Rational(3, 2), null, null, (Rational)0), ((3 * a - 6).Over(2 * a - 4), (3 * a - 5).Over(2 * a - 4), (a + b).Over(a), ((PolynomialInNames)0).Over(a)));
    [Theory]
    [InlineData("-1/2*b*x^3 + x + a^2*b - 5")]
    public void Text(string text) => Assert.Equal(text, $"{x + a * a * b - 5 - new Rational(1, 2) * b * x * x * x}");
    [Fact] public void TextOf0() => Assert.Equal("0", $"{a - a}");
    [Fact] public void TextOfRoots() => Assert.Equal(["(a + b*sqrt(2))/c", "b*sqrt(2)", "-3*sqrt(a/b)", "a - sqrt(2)", "0/a", "0", "a + (-b)*sqrt(2/(a*b))", "(a - 1/3*sqrt(2))/(a^2)"],
        new[] { Sqrt(2, b, a, 1, c), Sqrt(2, b), Sqrt(a, -3, 0, b), Sqrt(2, -1, a), Is(0, a), Is(0), Sqrt(2, -1 * b, a, a * b), Sqrt(2, new Rational(-1, 3), a, 1, a * a) }.Select(root => $"{root}"));
}
