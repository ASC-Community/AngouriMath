//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using AngouriMath.Kernel;
using Xunit;
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

public class SignTest
{
    private static readonly Term Tiny = new Rational(1, BigInteger.Pow(10, 300));

    private static void Is(Sign expected, Term term) => Assert.Equal(expected, Decide.SignOf(term));

    [Fact] public void Fractions() { Is(Sign.Positive, new Rational(1, 3)); Is(Sign.Negative, -2); Is(Sign.Zero, 0); }
    // 1.4142... + 1.7320... = 3.1462..., and the square root of 10 is 3.1622...
    [Fact] public void Sqrt2PlusSqrt3IsBelowSqrt10() => Is(Sign.Negative, Sqrt(2) + Sqrt(3) - Sqrt(10));
    [Fact] public void Sqrt2IsAbove141421356() => Is(Sign.Positive, Sqrt(2) - new Rational(141421356, 100000000));
    [Fact] public void Sqrt2IsBelow141421357() => Is(Sign.Negative, Sqrt(2) - new Rational(141421357, 100000000));

    // ---- small is not 0, and close to 0 is not 0

    [Fact] public void ATinyNumberIsPositive() => Is(Sign.Positive, Tiny * Tiny);
    [Fact] public void TheRootOfATinyNumberIsPositive() => Is(Sign.Positive, Sqrt(Tiny * 2));
    // sqrt(1 + t) - 1 is about t/2
    [Fact] public void ATinyDifference() => Is(Sign.Positive, Sqrt(1 + Tiny) - 1);
    // (sqrt(2) - 1)^2 = 3 - 2 sqrt(2)
    [Fact] public void EqualNumbersInTwoForms() => Is(Sign.Zero, (Sqrt(2) - 1) * (Sqrt(2) - 1) - (3 - 2 * Sqrt(2)));
    [Fact] public void Sqrt2Squared() => Is(Sign.Zero, Sqrt(2) * Sqrt(2) - 2);
    [Fact] public void ExactRootsGiveAnExact0() => Is(Sign.Zero, Sqrt(new Rational(9, 4)) - new Rational(3, 2));
    [Fact] public void AProductWith0Is0IfTheOtherHasAValue() => Is(Sign.Zero, 0 * Sqrt(2));

    // ---- 0, proved by a bound

    [Fact] public void Sqrt2TimesSqrt3IsSqrt6() => Is(Sign.Zero, Sqrt(2) * Sqrt(3) - Sqrt(6));
    // (sqrt(2) + sqrt(3))^2 = 5 + 2 sqrt(6)
    [Fact] public void ARootInsideARoot() => Is(Sign.Zero, Sqrt(2) + Sqrt(3) - Sqrt(5 + 2 * Sqrt(6)));
    [Fact] public void ARootInsideARootThatIsAlmostEqual() => Is(Sign.Positive, Sqrt(2) + Sqrt(3) - Sqrt(5 + 2 * Sqrt(6) - Tiny));
    [Fact] public void OneOverSqrt2IsHalfOfSqrt2() => Is(Sign.Zero, 1 / Sqrt(2) - Sqrt(2) / 2);
    // 1/(sqrt(2) + 1) = sqrt(2) - 1
    [Fact] public void AQuotient() => Is(Sign.Zero, 1 / (Sqrt(2) + 1) - Sqrt(2) + 1);
    [Fact] public void SmallFractionsAreNot0() => Is(Sign.Positive, Tiny * Sqrt(2) * Sqrt(2) - Tiny * new Rational(19, 10));
    [Fact] public void SmallFractionsThatAreEqual() => Is(Sign.Zero, Tiny * Sqrt(2) * Sqrt(2) - Tiny * 2);
    // The sum of the roots of 2 to 9 minus itself in another order: 8 roots, so 256 conjugates.
    [Fact] public void ManyRoots() => Is(Sign.Zero, Enumerable.Range(2, 8).Aggregate((Term)0, (sum, n) => sum + Sqrt(n)) - Enumerable.Range(2, 8).Reverse().Aggregate((Term)0, (sum, n) => sum + Sqrt(n)));
    // With 30 roots the bound is out of reach. Algebra shows that it is 0, with a letter for each root.
    [Fact] public void ZeroTimesTooManyRootsIsStill0() => Is(Sign.Zero, 0 * Enumerable.Range(2, 30).Aggregate((Term)0, (sum, n) => sum + Sqrt(n)));
    [Fact] public void TooManyRootsForTheBound() => Is(Sign.Zero, Enumerable.Range(2, 30).Aggregate((Term)0, (sum, n) => sum + Sqrt(n)) - Enumerable.Range(2, 30).Reverse().Aggregate((Term)0, (sum, n) => sum + Sqrt(n)));

    // The root of 4 n is twice the root of n, but not by algebra alone.
    [Fact] public void TooManyRootsAndNotEqualByAlgebra() => Is(Sign.Unknown, Enumerable.Range(2, 30).Aggregate((Term)0, (sum, n) => sum + Sqrt(4 * n)) - Enumerable.Range(2, 30).Aggregate((Term)0, (sum, n) => sum + 2 * Sqrt(n)));

    // ---- the bound itself, worked out by hand: (2^n - 1) (bits of u) + (bits of l), for n different roots

    private static void Bound(int expected, Term term) => Assert.Equal(expected, ZeroBound.Digits(term, 1000));

    [Fact] public void BoundOfAFraction() => Bound(0 + 3, new Rational(3, 7));                              // l = 7
    [Fact] public void BoundOfARoot() => Bound(2 + 1, Sqrt(2));                                             // u = 2, l = 1
    [Fact] public void BoundOfASum() => Bound(5 + 3, Sqrt(2) + new Rational(5, 7));                         // u = 2*7 + 5*1 = 19, l = 7
    [Fact] public void BoundOfAProduct() => Bound(4 + 3, Sqrt(2) * new Rational(5, 7));                     // u = 2*5 = 10, l = 7
    [Fact] public void BoundOfAQuotient() => Bound(4 + 3, Sqrt(2) / new Rational(5, 7));                    // u = 2*7 = 14, l = 5
    [Fact] public void BoundOfTheRootOfAFractionAbove1() => Bound(3 + 2, Sqrt(new Rational(5, 3)));         // u = 4, above the root of 15, and l = 3
    [Fact] public void BoundOfTheRootOfAFractionBelow1() => Bound(2 + 3, Sqrt(new Rational(3, 5)));         // u = 3, l = 4
    [Fact] public void BoundWithTwoRoots() => Bound(3 * 3 + 1, Sqrt(2) + Sqrt(3));                          // u = 2 + 2 = 4, l = 1
    // Two roots count as two if what is under them is written in another way, wherever the difference is.
    [Fact] public void RootsThatDifferInOnePart()
    {
        Term one = 1, two = 2;
        Bound(3 * 3 + 1, Sqrt(one + 1) + Sqrt(one + 2));      // u = 2 + 2 = 4, l = 1
        Bound(3 * 3 + 1, Sqrt(one + 1) + Sqrt(two + 1));
        Bound(3 * 3 + 1, Sqrt(one * 2) + Sqrt(one * 3));
        Bound(3 * 3 + 1, Sqrt(two * 1) + Sqrt((Term)3 * 1));
        Bound(3 * 3 + 1, Sqrt(one * 2) + Sqrt(one + 2));
        Bound(3 * 3 + 1, Sqrt(two / 1) + Sqrt((Term)3 / 1));
        Bound(3 * 3 + 1, Sqrt(two / 1) + Sqrt(two * 1));
        Bound(3 * 4 + 2, Sqrt(two / 1) + Sqrt(two / 3));      // u = 2*3 + 2*1 = 8, l = 3
        Bound(15 * 3 + 1, Sqrt(Sqrt(2)) + Sqrt(Sqrt(3)));     // four roots: those of 2 and 3, and the roots of these
    }
    [Fact] public void ARootThatOccursTwiceCountsOnce() => Bound(4 + 1, Sqrt(2) * Sqrt(2) + Sqrt(2) * Sqrt(2));   // u = 4 + 4 = 8, l = 1
    [Fact] public void NoBoundAboveTheLimit() { Assert.Equal(10, ZeroBound.Digits(Sqrt(2) + Sqrt(3), 10)); Assert.Null(ZeroBound.Digits(Sqrt(2) + Sqrt(3), 9)); }

    // With 64 bits the enclosures are [0, 2^-32] and [-2^-32, 0], and the bound is 2^-35. So one end is always within the bound.
    [Fact] public void BothEndsHaveToBeWithinTheBound()
    {
        BigInteger n = (BigInteger.One << 32) + 1;
        Is(Sign.Positive, Sqrt((Rational)(n * n + 1)) - (Rational)n);
        Is(Sign.Negative, Sqrt((Rational)(n * n - 1)) - (Rational)n);
    }

    // ---- numbers that are close to their bound, and not 0

    // 99^2 = 9801 and 2 * 70^2 = 9800, so this is about 0.0000722. Its bound is 1/(239 * 70), about 0.0000598.
    [Fact] public void AFractionCloseToSqrt2() => Is(Sign.Positive, new Rational(99, 70) - Sqrt(2));

    // (sqrt(2) - 1)^k is 2^(-1.27 k), and its bound is about 2^(-1.58 k).
    [Theory, InlineData(10), InlineData(100), InlineData(700)]
    public void APowerOfSqrt2Less1(int k) => Is(Sign.Positive, Enumerable.Repeat(Sqrt(2) - 1, k).Aggregate((a, b) => a * b));
    // The same power written as p - q sqrt(2), the difference of two large numbers. For 30 and 115 its first enclosure, of 64 or 256
    // bits, contains 0 and is already narrower than the square root of the bound.
    [Theory, InlineData(10), InlineData(30), InlineData(100), InlineData(115), InlineData(700)]
    public void APowerOfSqrt2Less1MultipliedOut(int k)
    {
        // (p - q s)(s - 1) = (-p - 2 q) + (p + q) s for s = sqrt(2)
        var (p, q) = (BigInteger.One, BigInteger.Zero);
        for (var i = 0; i < k; i++) (p, q) = (-p - 2 * q, -p - q);
        Is(Sign.Positive, (Rational)p - (Rational)q * Sqrt(2));
    }

    // ---- no value

    [Fact] public void ADivisionBy0() => Is(Sign.Unknown, (Term)1 / 0);
    [Fact] public void ADivisionBySomethingThatMayBe0() => Is(Sign.Unknown, 1 / (Sqrt(2) * Sqrt(2) - 2));
    [Fact] public void TheRootOfANegativeNumber() => Is(Sign.Unknown, Sqrt(-1));
    [Fact] public void ZeroTimesSomethingWithoutAValue() => Is(Sign.Unknown, 0 * Sqrt(-1));
    [Fact] public void TheRootOf0() => Is(Sign.Zero, Sqrt(0));

    // ---- each operation, with ends on both sides of 0

    [Fact] public void QuotientsOfNegativeNumbers() { Is(Sign.Positive, (Term)(-1) / (0 - Sqrt(2)) - new Rational(7, 10)); Is(Sign.Negative, 1 / (0 - Sqrt(2)) + new Rational(7, 10)); }

    // The ends squared are at most and at least the number: this checks an enclosure without any other arithmetic than fractions.
    [Theory, InlineData(2, 1, 8), InlineData(2, 1, 64), InlineData(1, 3, 20), InlineData(999999, 1000000, 10), InlineData(1, 1000003, 10), InlineData(123456789, 1, 5)]
    public void TheRootLiesBetweenItsEnds(int above, int below, int bits)
    {
        var x = new Rational(above, below);
        var root = Enclosure.Of(Sqrt(x), bits)!.Value;
        Assert.True(root.Low * root.Low < x && x < root.High * root.High);
        Assert.True((root.High - root.Low) * (BigInteger.One << (bits - 3)) < root.High, "The enclosure is too wide for its bits.");
    }

    // sqrt(a) sqrt(b) is sqrt(a b), and with few bits the enclosures are wide. So each corner of the product counts.
    // The square of a number is known exactly here, so an end can be compared with it without any rounding.
    [Theory, InlineData(1, 1), InlineData(1, -1), InlineData(-1, 1), InlineData(-1, -1)]
    public void ProductsAndQuotientsLieBetweenTheirEnds(int signOfX, int signOfY)
    {
        foreach (var a in new[] { 2, 3, 5, 7, 11, 1000003 })
            foreach (var b in new[] { 2, 3, 6, 7, 13, 999983 })
                foreach (var bits in new[] { 2, 3, 5, 20 })
                {
                    Term x = signOfX * Sqrt(a), y = signOfY * Sqrt(b);
                    Holds(Enclosure.Of(x * y, bits), signOfX * signOfY, a * (Rational)b);
                    Holds(Enclosure.Of(x / y, bits), signOfX * signOfY, new(a, b));
                    // x (y - 3) + 3 x is x y again, and with few bits y - 3 can have ends on both sides of 0.
                    Holds(Enclosure.Of(x * (y - 3) + 3 * x, bits), signOfX * signOfY, a * (Rational)b);
                }
    }

    // A product of two numbers whose enclosures both contain 0: t = sqrt(2) sqrt(2) - 2 + c, which is c.
    [Theory, InlineData(1, 1), InlineData(1, -1), InlineData(-1, 1), InlineData(-1, -1)]
    public void AProductOfTwoEnclosuresAround0(int c, int d)
    {
        var around = (int value) => Sqrt(1000003) * Sqrt(1000003) - 1000003 + value;
        var (x, y) = (Enclosure.Of(around(c), 6)!.Value, Enclosure.Of(around(d), 6)!.Value);
        Assert.True(x.Low < 0 && x.High > 0 && y.Low < 0 && y.High > 0, "The example has to be rough.");
        var product = Enclosure.Of(around(c) * around(d), 6)!.Value;
        foreach (var corner in new[] { x.Low * y.Low, x.Low * y.High, x.High * y.Low, x.High * y.High })
            Assert.True(product.Low <= corner && corner <= product.High);
    }

    // Low <= sign sqrt(square) <= High
    private static void Holds(Enclosure? found, int sign, Rational square)
    {
        if (found is not { } number) return;
        Assert.True(Signed(number.Low) <= sign * square && Signed(number.High) >= sign * square, $"{sign} sqrt({square}) is not in {number}.");
        // t -> t |t| rises, so it keeps the order.
        static Rational Signed(Rational t) => t.Sign * t * t;
    }

    // It is the root of 0, but nothing here shows that the number below the root is not below 0.
    [Fact] public void ARootThatMayNotExistHasNoEnclosure() => Assert.Null(Enclosure.Of(Sqrt(Sqrt(2) * Sqrt(2) - 2), 64));
    [Fact] public void NothingFollowsFromARootThatMayNotExist() => Is(Sign.Unknown, 1 + Sqrt(Sqrt(2) * Sqrt(2) - 2));
    [Fact] public void TheRootOfATermNestedTooDeeplyIsUnknown()
    {
        var sign = Sign.Zero;
        var thread = new Thread(() => sign = Decide.SignOf(Sqrt(Enumerable.Range(0, 100_000).Aggregate((Term)1, (sum, _) => sum + 1))), 256 * 1024);
        thread.Start();
        thread.Join();
        Assert.Equal(Sign.Unknown, sign);
    }
    [Fact] public void AtLeastOneBit() => Assert.Throws<ArgumentOutOfRangeException>(() => Enclosure.Of(Sqrt(2), 0));
    [Fact] public void ATermNestedTooDeeplyIsUnknown() => Is(Sign.Unknown, Enumerable.Range(0, 100_000).Aggregate((Term)1, (sum, _) => sum + 1));
    // x + x, that plus itself, and so on 200 times: 2^200 parts, but only 200 different ones.
    [Fact] public void APartThatOccursOftenIsWorkedOutOnce() => Assert.NotNull(Enclosure.Of(Enumerable.Range(0, 200).Aggregate(Sqrt(2), (x, _) => x + x), 64));
    [Fact] public void ItsBoundToo() => Is(Sign.Zero, Enumerable.Range(0, 200).Aggregate(Sqrt(2) * Sqrt(2) - 2, (x, _) => x + x));
    // On a small stack the answer may be unknown, but the program goes on.
    [Fact] public void OnASmallStack()
    {
        var sign = Sign.Zero;
        var thread = new Thread(() => sign = Decide.SignOf(Enumerable.Range(0, 900).Aggregate(Sqrt(2), (sum, _) => sum + 1)), 256 * 1024);
        thread.Start();
        thread.Join();
        Assert.True(sign is Sign.Positive or Sign.Unknown);
    }
    [Fact] public void ALongSumIsDecided() => Is(Sign.Positive, Enumerable.Range(0, 900).Aggregate((Term)1, (sum, _) => sum + 1));
    // Far smaller than the last bit of the finest enclosure would be, if bits were counted from the point.
    [Fact] public void ANumberSmallerThanAnyFixedStep() => Is(Sign.Positive, Tiny * Tiny * Tiny * Tiny * Tiny * Tiny * Sqrt(2));
}
