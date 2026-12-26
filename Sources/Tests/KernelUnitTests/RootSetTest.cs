//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using Xunit;
using static AngouriMath.Kernel.QuadraticNumber;

namespace AngouriMath.KernelTests;

public sealed class RootSetTest
{
    // Coefficients are written from the constant term up: -2 + 0 x + 1 x^2.
    private static readonly Polynomial XSquaredMinus2 = new(-2, 0, 1);

    private static void Proved(Polynomial p, params QuadraticNumber[] claimed) => Assert.IsType<Finding.Proved>(RootSet.CheckComplex(p, claimed));
    private static void Refuted(string reason, Polynomial p, params QuadraticNumber[] claimed) => Assert.Equal(new Finding.Refuted(reason), RootSet.CheckComplex(p, claimed));

    // ---- by hand

    [Fact] public void BothRootsOfXSquaredMinus2() => Proved(XSquaredMinus2, Plus(0, 2), Minus(0, 2));
    [Fact] public void OneRootIsNotAll() => Refuted("there are 2 different roots, and 1 are given", XSquaredMinus2, Plus(0, 2));
    [Fact] public void AWrongRoot() => Refuted("0 + sqrt(3) is not a root", XSquaredMinus2, Plus(0, 3), Minus(0, 3));

    // At sqrt(2) the polynomial x is 0 + 1 sqrt(2), and x^2 - 2x - 2 is 0 - 2 sqrt(2): the fraction in front is 0 and the value is not.
    [Fact] public void AValueWithAnIrrationalPartOnly() => Refuted("0 + sqrt(2) is not a root", new(0, 1), Plus(0, 2));
    [Fact] public void AValueWithAnIrrationalPartOnlyInAQuadratic() => Refuted("0 + sqrt(2) is not a root", new(-2, -2, 1), Plus(0, 2));

    // 3 +- sqrt(4) are the fractions 5 and 1.
    [Fact] public void ARootThatIsAFractionIsAddedToTheCenter() => Assert.Equal((5, 1), (Plus(3, 4), Minus(3, 4)));

    // x^2 + x + 1 = 0 at (-1 +- i sqrt(3)) / 2, which is -1/2 +- sqrt(-3/4).
    [Fact] public void ComplexRoots() => Proved(new(1, 1, 1), Plus(new Rational(-1, 2), new Rational(-3, 4)), Minus(new Rational(-1, 2), new Rational(-3, 4)));

    // (x - 1)^2 has one root, and so has (x - 1)^2 written as 1 - 2x + x^2 with 1 given twice, once as sqrt(1).
    [Fact] public void ADoubleRootIsOneRoot() => Proved(new(1, -2, 1), 1);
    [Fact] public void ANumberWrittenTwiceIsOneNumber() => Proved(new(1, -2, 1), 1, Plus(0, 1));
    [Fact] public void ANumberWrittenTwiceIsNotTwoRoots() => Refuted("there are 2 different roots, and 1 are given", new(-1, 0, 1), 1, Plus(0, 1));

    [Fact] public void AConstantHasNoRoots() => Proved(new(5));
    [Fact] public void AConstantHasNoRootsSoNoneCanBeGiven() => Refuted("0 is not a root", new(5), 0);
    [Fact] public void EveryNumberIsARootOfZero() => Refuted("every number is a root of the zero polynomial", new(0, 0), 0);

    // The equation that RootCheck was written for: v2 once answered { 1, sqrt(2), -sqrt(2) } and left out the complex pair.
    // x^5 - 2x^3 - x^2 + 2 = (x - 1)(x^2 + x + 1)(x^2 - 2)
    [Fact]
    public void TheAnswerThatWasTwoRootsShort()
    {
        var p = new Polynomial(2, 0, -1, -2, 0, 1);
        Refuted("there are 5 different roots, and 3 are given", p, 1, Plus(0, 2), Minus(0, 2));
        Proved(p, 1, Plus(0, 2), Minus(0, 2), Plus(new Rational(-1, 2), new Rational(-3, 4)), Minus(new Rational(-1, 2), new Rational(-3, 4)));
    }

    // ---- real roots

    private static void ProvedReal(Polynomial p, params QuadraticNumber[] claimed) => Assert.IsType<Finding.Proved>(RootSet.CheckReal(p, claimed));
    private static void RefutedReal(string reason, Polynomial p, params QuadraticNumber[] claimed) => Assert.Equal(new Finding.Refuted(reason), RootSet.CheckReal(p, claimed));

    // x^3 - 1 has the real root 1 and two others. Its sequence is x^3 - 1, 3x^2, 1: the signs are -, +, + on the left and +, +, + on the right.
    [Fact] public void TheRealRootOfXCubedMinus1() => ProvedReal(new(-1, 0, 0, 1), 1);
    [Fact] public void ARealRootIsMissing() => RefutedReal("there are 1 different real roots, and 0 are given", new(-1, 0, 0, 1));
    [Fact] public void XSquaredPlus1HasNoRealRoots() => ProvedReal(new(1, 0, 1));
    [Fact] public void IIsNotReal() => RefutedReal("0 + sqrt(-1) is not real", new(1, 0, 1), Plus(0, -1), Minus(0, -1));
    [Fact] public void AllComplexRootsAreNotAllReal() => Refuted("there are 3 different roots, and 1 are given", new(-1, 0, 0, 1), 1);
    [Fact] public void ADoubleRealRootIsOneRoot() => ProvedReal(new(1, -2, 1), 1);
    [Fact] public void AConstantHasNoRealRoots() => ProvedReal(new(-5));
    [Fact] public void EveryRealNumberIsARootOfZero() => RefutedReal("every real number is a root of the zero polynomial", new(), 0);
    [Fact] public void TheRootsOfZeroCannotBeCounted() => Assert.Throws<InvalidOperationException>(() => new Polynomial().CountDifferentRealRoots());

    // x^4 - 2 has the real roots +-2^(1/4), which are not of the form c +- sqrt(r). The count is right, so nothing that can be given is complete.
    [Fact] public void ASetThatCannotBeWrittenIsNotProved() => RefutedReal("there are 2 different real roots, and 0 are given", new(-2, 0, 0, 0, 1));

    // ---- real roots in intervals

    private static Interval In(Rational from, Rational to) => new(from, to);
    private static void ProvedIn(Polynomial p, params Interval[] claimed) => Assert.IsType<Finding.Proved>(RootSet.CheckRealIntervals(p, claimed));
    private static void RefutedIn(string reason, Polynomial p, params Interval[] claimed) => Assert.Equal(new Finding.Refuted(reason), RootSet.CheckRealIntervals(p, claimed));

    // x^3 - 2 at 1 is -1 and at 2 is 6, and it only rises. The root is the cube root of 2.
    [Fact] public void TheCubeRootOf2IsBetween1And2() => ProvedIn(new(-2, 0, 0, 1), In(1, 2));
    // x^5 - x - 1 has one real root, about 1.167, and no formula with roots for it.
    [Fact] public void ARootWithoutAFormula() => ProvedIn(new(-1, -1, 0, 0, 0, 1), In(1, 2));
    // x (x^2 - 2)
    [Fact] public void ExactRootsAndIntervalsTogether() => ProvedIn(new(0, -2, 0, 1), In(-2, -1), In(0, 0), In(1, 2));
    [Fact] public void ARootMissingFromTheIntervals() => RefutedIn("there are 3 different real roots, and 2 are given", new(0, -2, 0, 1), In(0, 0), In(1, 2));
    [Fact] public void AnIntervalWithoutARoot() => RefutedIn("(2, 3) holds 0 different roots", new(-2, 0, 0, 1), In(2, 3));
    [Fact] public void AnIntervalWithTwoRoots() => RefutedIn("(-2, 2) holds 2 different roots", new(-2, 0, 1), In(-2, 2));
    [Fact] public void ADoubleRootInAnIntervalIsOneRoot() => ProvedIn(new Polynomial(-2, 0, 0, 1) * new Polynomial(-2, 0, 0, 1), In(1, 2));
    [Fact] public void ARootAtTheStartIsNotInTheInterval() => RefutedIn("(1, 2) holds 0 different roots", new(-1, 1), In(1, 2));
    [Fact] public void ARootAtTheEndIsNotInTheInterval() => RefutedIn("(0, 1) holds 0 different roots", new(-1, 1), In(0, 1));
    [Fact] public void AnIntervalTheWrongWayRound() => RefutedIn("2 is above 1", new(-2, 0, 0, 1), In(2, 1));
    [Fact] public void AFractionThatIsNotARoot() => RefutedIn("5/4 is not a root", new(-2, 0, 0, 1), In(new(5, 4), new(5, 4)));
    // The same root of x^2 - 2 twice, in two ways: this must not count as both roots.
    [Fact] public void OneRootInTwoIntervals() => RefutedIn("(1, 2) and (5/4, 3) overlap", new(-2, 0, 1), In(1, 2), In(new(5, 4), 3));
    [Fact] public void OneRootInAnIntervalInsideAnother() => RefutedIn("(5/4, 2) and (1, 3) overlap", new(-2, 0, 1), In(new(5, 4), 2), In(1, 3));
    // Three things are wrong here. Whether two overlap is asked before any roots are counted: with hundreds of intervals from the root 0 on, counting took half a minute.
    [Fact] public void OverlapsComeBeforeCounts() => RefutedIn("(0, 2) and (0, 3) overlap", new(0, 2, -3, 1), In(5, 6), In(0, 2), In(0, 3));
    [Fact] public void AnIntervalTheWrongWayRoundNextToAnother() => RefutedIn("2 is above 1", new(-2, 0, 1), In(0, 5), In(2, 1));
    [Fact] public void OneRootAsANumberAndInAnInterval() => RefutedIn("1 and (0, 2) overlap", new(-1, 0, 1), In(1, 1), In(0, 2));
    [Fact] public void TwoIntervalsWithTheSameStart() => Assert.IsType<Finding.Refuted>(RootSet.CheckRealIntervals(new(-2, 0, 1), [In(1, 2), In(1, 3)]));
    [Fact] public void AnIntervalGivenTwiceIsOneRoot() => RefutedIn("there are 2 different real roots, and 1 are given", new(-2, 0, 1), In(1, 2), In(1, 2));
    // x (x - 1) (2x - 1): 1/2 is between two roots, and these are the ends of its interval.
    [Fact] public void AnIntervalBetweenTwoOtherRoots() => ProvedIn(new Polynomial(0, -1, 1) * new Polynomial(-1, 2), In(0, 0), In(0, 1), In(1, 1));
    // x^2 (x - 1)^3 (2x - 1)
    [Fact] public void AnIntervalBetweenTwoRootsThatAreMultiple() => ProvedIn(new Polynomial(0, 0, 1) * new Polynomial(-1, 1) * new Polynomial(-1, 1) * new Polynomial(-1, 1) * new Polynomial(-1, 2), In(0, 1), In(1, 1), In(0, 0));
    [Fact] public void ARootAtAnEndStillHasToBeGiven() => RefutedIn("there are 2 different real roots, and 1 are given", new(0, -1, 2), In(0, 1));
    // 3 x (x - 1): dividing both roots out leaves the constant 3.
    [Fact] public void NothingIsLeftBetweenTheOnlyRoots() => RefutedIn("(0, 1) holds 0 different roots", new(0, -3, 3), In(0, 1));
    // x (x - 2): the two intervals share the end 1, which is not a root.
    [Fact] public void IntervalsMayShareAnEnd() => ProvedIn(new(0, -2, 1), In(-1, 1), In(1, 3));
    [Fact] public void EveryRealNumberIsARootOfZeroInIntervalsToo() => RefutedIn("every real number is a root of the zero polynomial", new(), In(0, 1));
    // x - 1: an end that is a root, on either side, and ends the wrong way round or the same.
    [Theory, InlineData(1, 2), InlineData(0, 1), InlineData(3, 2), InlineData(2, 2)]
    public void CountingRefusesEndsThatDoNotMeetTheTheorem(int from, int to) => Assert.Throws<ArgumentException>(() => new Polynomial(-1, 1).CountDifferentRealRoots(from, to));
    // 1 + 2x + 3x^2 at 1/2 is 1 + 1 + 3/4.
    [Fact] public void TheValueAtAFraction() => Assert.Equal(new Rational(11, 4), new Polynomial(1, 2, 3).At(new(1, 2)));

    // ---- numbers with a square root, and intervals

    private static void ProvedBoth(Polynomial p, QuadraticNumber[] numbers, params Interval[] intervals) => Assert.IsType<Finding.Proved>(RootSet.CheckRealIntervals(p, intervals, numbers));
    private static void RefutedBoth(string reason, Polynomial p, QuadraticNumber[] numbers, params Interval[] intervals) => Assert.Equal(new Finding.Refuted(reason), RootSet.CheckRealIntervals(p, intervals, numbers));

    // (x^2 - 2)(x^3 - 2) has the roots +-sqrt(2), about 1.414, and the cube root of 2, about 1.26.
    private static readonly Polynomial SquareAndCube = XSquaredMinus2 * new Polynomial(-2, 0, 0, 1);

    [Fact] public void TwoSquareRootsAndACubeRoot() => ProvedBoth(SquareAndCube, [Plus(0, 2), Minus(0, 2)], In(1, new(7, 5)));
    [Fact] public void OnlyOneOfTheSquareRoots() => RefutedBoth("there are 3 different real roots, and 2 are given", SquareAndCube, [Plus(0, 2)], In(1, new(7, 5)));
    [Fact] public void TheSecondSquareRootByAnInterval() => ProvedBoth(SquareAndCube, [Plus(0, 2)], In(-2, -1), In(1, new(7, 5)));
    // The count alone would be right: two are given, and there are two.
    [Fact] public void OneRootAsASquareRootAndInAnInterval() => RefutedBoth("0 + sqrt(2) is in (1, 2), so a root is given twice", XSquaredMinus2, [Plus(0, 2)], In(1, 2));
    [Fact] public void TheOtherRootAsASquareRootAndInAnInterval() => RefutedBoth("0 - sqrt(2) is in (-2, -1), so a root is given twice", XSquaredMinus2, [Minus(0, 2)], In(-2, -1));
    [Fact] public void AnIntervalWithBoth() => RefutedBoth("(1, 2) holds 2 different roots", SquareAndCube, [Plus(0, 2), Minus(0, 2)], In(1, 2));
    // The cube root is in both intervals, and -sqrt(2) is missing. Three are given, and there are three.
    [Fact] public void TwoIntervalsWithOneRootNextToASquareRoot() => RefutedBoth("(1, 4/3) and (5/4, 7/5) overlap", SquareAndCube, [Plus(0, 2)], In(1, new(4, 3)), In(new(5, 4), new(7, 5)));
    [Fact] public void ASquareRootThatIsNotARoot() => RefutedBoth("0 + sqrt(3) is not a root", SquareAndCube, [Plus(0, 3), Minus(0, 2)], In(1, new(7, 5)));
    [Fact] public void IIsNotRealNextToAnIntervalEither() => RefutedBoth("0 + sqrt(-1) is not real", new(0, 1, 0, 1), [Plus(0, -1)], In(-1, 1));
    [Fact] public void ASquareRootGivenTwiceIsOneRoot() => RefutedBoth("there are 2 different real roots, and 1 are given", XSquaredMinus2, [Plus(0, 2), Plus(0, 2)]);
    // x (x^2 - 2): a fraction as a number is the end of an interval, is in one, or is the same as a single fraction.
    [Fact] public void AFractionAtTheEndOfAnInterval() => ProvedBoth(new(0, -2, 0, 1), [0], In(-2, 0), In(0, 2));
    [Fact] public void AFractionInAnInterval() => RefutedBoth("0 is in (-1, 1), so a root is given twice", new(0, -2, 0, 1), [0, Plus(0, 2)], In(-1, 1));
    [Fact] public void AFractionInBothWays() => RefutedBoth("0 is in 0, so a root is given twice", new(0, -2, 0, 1), [0, Plus(0, 2)], In(0, 0));
    [Fact] public void EveryRealNumberIsARootOfZeroForBothToo() => RefutedBoth("every real number is a root of the zero polynomial", new(), [Plus(0, 2)], In(0, 1));

    /// <summary>For c + sqrt(r) and c - sqrt(r), all c = i/3 and r = j/9, with q = k/6: is it above q? Doubles are exact enough for this, as different numbers are at least 0.001 apart.</summary>
    [Fact] public void AboveAFraction()
    {
        var asked = 0;
        foreach (var i in Enumerable.Range(-4, 9))
            foreach (var j in Enumerable.Range(0, 30))
                foreach (var k in Enumerable.Range(-30, 61))
                    foreach (var minus in new[] { false, true })
                    {
                        var (c, r, q) = (new Rational(i, 3), new Rational(j, 9), new Rational(k, 6));
                        var difference = i / 3.0 + (minus ? -1 : 1) * Math.Sqrt(j) / 3 - k / 6.0;
                        var x = minus ? Minus(c, r) : Plus(c, r);
                        Assert.True(x.IsAbove(q) == difference > 1e-6, $"{x} and {q}");
                        Assert.True(new Interval(q, q + 1).Contains(x) == (difference > 1e-6 && difference < 1 - 1e-6), $"{x} in ({q}, {q} + 1)");
                        Assert.Equal(Math.Abs(difference) < 1e-6, new Interval(q, q).Contains(x));
                        asked++;
                    }
        Assert.Equal(9 * 30 * 61 * 2, asked);
    }

    // sqrt(2) is between 1.41421356237309504880 and the next number with 20 digits after the point: 40 digits of its square decide it.
    [Fact] public void VeryNear()
    {
        var (below, step) = (new Rational(System.Numerics.BigInteger.Parse("141421356237309504880"), System.Numerics.BigInteger.Pow(10, 20)), new Rational(1, System.Numerics.BigInteger.Pow(10, 20)));
        Assert.Equal((true, false), (Plus(0, 2).IsAbove(below), Plus(0, 2).IsAbove(below + step)));
        Assert.Equal((false, true), (Minus(0, 2).IsAbove(-below), Minus(0, 2).IsAbove(-below - step)));
    }

    // ---- products of factors whose roots are known, as in Tests/Harnesses/RootCheck

    private static readonly (Polynomial Factor, QuadraticNumber[] Roots)[] Pool =
    [
        (new(-1, 1), [1]), (new(1, 1), [-1]), (new(-2, 1), [2]), (new(2, 1), [-2]), (new(-3, 1), [3]), (new(-1, 2), [new Rational(1, 2)]),
        (new(-2, 0, 1), [Plus(0, 2), Minus(0, 2)]), (new(-3, 0, 1), [Plus(0, 3), Minus(0, 3)]), (new(-5, 0, 1), [Plus(0, 5), Minus(0, 5)]),
        (new(1, 0, 1), [Plus(0, -1), Minus(0, -1)]), (new(2, 0, 1), [Plus(0, -2), Minus(0, -2)]),
        (new(1, 1, 1), [Plus(new Rational(-1, 2), new Rational(-3, 4)), Minus(new Rational(-1, 2), new Rational(-3, 4))]),
    ];

    /// <summary>Every product of one to four factors from the pool, repeated factors included.</summary>
    private static IEnumerable<(Polynomial, HashSet<QuadraticNumber>)> Products(int from = 0, int left = 4)
    {
        for (var k = from; left > 0 && k < Pool.Length; k++)
        {
            yield return (Pool[k].Factor, [.. Pool[k].Roots]);
            foreach (var (p, roots) in Products(k, left - 1)) yield return (Pool[k].Factor * p, [.. Pool[k].Roots, .. roots]);
        }
    }

    [Fact]
    public void AllProductsAndEveryDamagedAnswer()
    {
        var products = 0;
        foreach (var (p, roots) in Products())
        {
            products++;
            Assert.IsType<Finding.Proved>(RootSet.CheckComplex(p, roots));
            var real = roots.Where(r => r.IsReal).ToList();
            Assert.IsType<Finding.Proved>(RootSet.CheckReal(p, real));
            foreach (var root in real) Assert.IsType<Finding.Refuted>(RootSet.CheckReal(p, real.Where(r => r != root)));
            // The same real roots by intervals: each between two neighbouring multiples of 1/1000, or exactly.
            var intervals = real.Select(Around).ToList();
            Assert.IsType<Finding.Proved>(RootSet.CheckRealIntervals(p, intervals));
            foreach (var one in intervals) Assert.IsType<Finding.Refuted>(RootSet.CheckRealIntervals(p, intervals.Where(other => other != one)));
            // Every second one as a number, then one of them in both ways, also in place of another.
            var (numbers, others) = (real.Where((_, k) => k % 2 == 0).ToList(), intervals.Where((_, k) => k % 2 == 1).ToList());
            Assert.IsType<Finding.Proved>(RootSet.CheckRealIntervals(p, others, numbers));
            foreach (var one in numbers) Assert.IsType<Finding.Refuted>(RootSet.CheckRealIntervals(p, others, numbers.Where(other => other != one)));
            foreach (var one in numbers) Assert.IsType<Finding.Refuted>(RootSet.CheckRealIntervals(p, others.Append(Around(one)), numbers));
            foreach (var one in numbers) Assert.IsType<Finding.Refuted>(RootSet.CheckRealIntervals(p, others.Skip(1).Append(Around(one)), numbers));
            if (real.Count < roots.Count) Assert.IsType<Finding.Refuted>(RootSet.CheckReal(p, roots));
            foreach (var root in roots)
            {
                Assert.IsType<Finding.Refuted>(RootSet.CheckComplex(p, roots.Where(r => r != root)));
                // 7 + root is no root of any factor: all roots lie within 3 of 0.
                var moved = root.HasMinus ? Minus(root.Center + 7, root.Radicand) : Plus(root.Center + 7, root.Radicand);
                Assert.IsType<Finding.Refuted>(RootSet.CheckComplex(p, roots.Where(r => r != root).Append(moved)));
                Assert.IsType<Finding.Refuted>(RootSet.CheckComplex(p, roots.Append(moved)));
            }
        }
        Assert.Equal(1819, products);           // 12 + 78 + 364 + 1365 ways to choose 1 to 4 of 12 with repetition
    }

    // ---- the promise that makes the folder worth reading

    [Fact]
    public void TheKernelReferencesOnlyTheRuntime() =>
        Assert.All(typeof(RootSet).Assembly.GetReferencedAssemblies(), a => Assert.StartsWith("System.", a.Name));

    private static Interval Around(QuadraticNumber x)
    {
        if (x.Radicand.IsZero) return new(x.Center, x.Center);
        var approximation = (double)x.Center.Numerator / (double)x.Center.Denominator + (x.HasMinus ? -1 : 1) * Math.Sqrt((double)x.Radicand.Numerator / (double)x.Radicand.Denominator);
        var below = new System.Numerics.BigInteger(Math.Floor(approximation * 1000));
        return new(new(below, 1000), new(below + 1, 1000));
    }
}
