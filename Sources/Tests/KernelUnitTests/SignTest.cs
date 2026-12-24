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
    [Fact] public void EqualNumbersInTwoFormsAreNotDecided() => Is(Sign.Unknown, (Sqrt(2) - 1) * (Sqrt(2) - 1) - (3 - 2 * Sqrt(2)));
    [Fact] public void Sqrt2Squared() => Is(Sign.Unknown, Sqrt(2) * Sqrt(2) - 2);
    [Fact] public void ExactRootsGiveAnExact0() => Is(Sign.Zero, Sqrt(new Rational(9, 4)) - new Rational(3, 2));
    [Fact] public void AProductWith0Is0IfTheOtherHasAValue() => Is(Sign.Zero, 0 * Sqrt(2));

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
    public void TheRootLiesBetweenItsEnds(int above, int below, int digits)
    {
        var x = new Rational(above, below);
        var root = Enclosure.Of(Sqrt(x), digits)!.Value;
        Assert.True((root.Low * root.Low - x).Sign < 0 && (root.High * root.High - x).Sign > 0);
        Assert.True(((root.High - root.Low) * new Rational(BigInteger.One << (digits - 3), 1) - root.High).Sign < 0, "The enclosure is too wide for its digits.");
    }

    // sqrt(a) sqrt(b) is sqrt(a b), and with few digits the enclosures are wide. So each corner of the product counts.
    // The square of a number is known exactly here, so an end can be compared with it without any rounding.
    [Theory, InlineData(1, 1), InlineData(1, -1), InlineData(-1, 1), InlineData(-1, -1)]
    public void ProductsAndQuotientsLieBetweenTheirEnds(int signOfX, int signOfY)
    {
        foreach (var a in new[] { 2, 3, 5, 7, 11, 1000003 })
            foreach (var b in new[] { 2, 3, 6, 7, 13, 999983 })
                foreach (var digits in new[] { 2, 3, 5, 20 })
                {
                    Term x = signOfX * Sqrt(a), y = signOfY * Sqrt(b);
                    Holds(Enclosure.Of(x * y, digits), signOfX * signOfY, a * (Rational)b);
                    Holds(Enclosure.Of(x / y, digits), signOfX * signOfY, new(a, b));
                    // x (y - 3) + 3 x is x y again, and with few digits y - 3 can have ends on both sides of 0.
                    Holds(Enclosure.Of(x * (y - 3) + 3 * x, digits), signOfX * signOfY, a * (Rational)b);
                }
    }

    // A product of two numbers whose enclosures both contain 0: t = sqrt(2) sqrt(2) - 2 + c, which is c.
    [Theory, InlineData(1, 1), InlineData(1, -1), InlineData(-1, 1), InlineData(-1, -1)]
    public void AProductOfTwoEnclosuresAround0(int c, int d)
    {
        var around = (int value) => Sqrt(1000003) * Sqrt(1000003) - 1000003 + value;
        var (x, y) = (Enclosure.Of(around(c), 6)!.Value, Enclosure.Of(around(d), 6)!.Value);
        Assert.True(x.Low.Sign < 0 && x.High.Sign > 0 && y.Low.Sign < 0 && y.High.Sign > 0, "The example has to be rough.");
        var product = Enclosure.Of(around(c) * around(d), 6)!.Value;
        foreach (var corner in new[] { x.Low * y.Low, x.Low * y.High, x.High * y.Low, x.High * y.High })
            Assert.True((product.Low - corner).Sign <= 0 && (corner - product.High).Sign <= 0);
    }

    // Low <= sign sqrt(square) <= High
    private static void Holds(Enclosure? found, int sign, Rational square)
    {
        if (found is not { } number) return;
        Assert.True(Signed(number.Low).CompareWith(sign * square) <= 0 && Signed(number.High).CompareWith(sign * square) >= 0, $"{sign} sqrt({square}) is not in {number}.");
        // t -> t |t| rises, so it keeps the order.
        static Rational Signed(Rational t) => t.Sign * t * t;
    }

    // It is the root of 0, but nothing here shows that the number below the root is not below 0.
    [Fact] public void ARootThatMayNotExistHasNoEnclosure() => Assert.Null(Enclosure.Of(Sqrt(Sqrt(2) * Sqrt(2) - 2), 64));
    [Fact] public void NothingFollowsFromARootThatMayNotExist() => Is(Sign.Unknown, 1 + Sqrt(Sqrt(2) * Sqrt(2) - 2));
    [Fact] public void AtLeastOneDigit() => Assert.Throws<ArgumentOutOfRangeException>(() => Enclosure.Of(Sqrt(2), 0));
    [Fact] public void ATermNestedTooDeeplyIsUnknown() => Is(Sign.Unknown, Enumerable.Range(0, 100_000).Aggregate((Term)1, (sum, _) => sum + 1));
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
    // Far smaller than the last binary digit of the finest enclosure would be, if digits were counted from the point.
    [Fact] public void ANumberSmallerThanAnyFixedStep() => Is(Sign.Positive, Tiny * Tiny * Tiny * Tiny * Tiny * Tiny * Sqrt(2));
}

file static class Comparing
{
    public static int CompareWith(this Rational a, Rational b) => (a - b).Sign;
}
