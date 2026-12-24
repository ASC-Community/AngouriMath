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

public class SinAndCosTest
{
    private static readonly Term Tiny = new Rational(1, BigInteger.Pow(10, 300));

    private static void Is(Sign expected, Term term) => Assert.Equal(expected, Decide.SignOf(term));

    /// <summary>The enclosure holds a number that begins with these digits, and is at most 2^-(digits - 20) wide.</summary>
    private static void Begins(string number, Term term)
    {
        var scale = BigInteger.Pow(10, number.Length - number.IndexOf('.') - 1);
        var from = new Rational(BigInteger.Parse(number.Replace(".", "")), scale);
        foreach (var digits in new[] { 64, 100, 256, 1000 })
        {
            var e = Enclosure.Of(term, digits)!.Value;
            Assert.True((e.High - from).Sign >= 0 && (e.Low - from - new Rational(1, scale)).Sign <= 0, $"{digits}: {e}");
            Assert.True(((e.High - e.Low) * (BigInteger.One << (digits - 20)) - 1).Sign < 0, $"{digits}: {e}");
        }
    }

    [Fact] public void PiBegins() => Begins("3.14159265358979323846264338327950288", Pi);
    [Fact] public void Sin1() => Begins("0.84147098480789650665250232163029899", Sin(1));
    [Fact] public void Cos1() => Begins("0.54030230586813971740093660744297660", Cos(1));
    [Fact] public void SinOfMinus1() => Begins("0.84147098480789650665250232163029899", -1 * Sin(-1));
    [Fact] public void SinOf1000000() => Is(Sign.Negative, Sin(1000000));

    [Fact] public void At0() { Is(Sign.Zero, Sin(0)); Is(Sign.Zero, Cos(0) - 1); }
    // 22/7 is above pi, and 355/113 is above it by less than 0.0000003.
    [Fact] public void PiBetweenFractions() { Is(Sign.Positive, new Rational(22, 7) - Pi); Is(Sign.Positive, new Rational(355, 113) - Pi); Is(Sign.Negative, new Rational(333, 106) - Pi); }
    // 0 < x - sin x < x^3/6 for x above 0
    [Fact] public void SinOfATinyNumber() { Is(Sign.Positive, Tiny - Sin(Tiny)); Is(Sign.Positive, Sin(Tiny)); Is(Sign.Positive, 1 - Cos(Tiny)); }
    [Fact] public void NextToPi() { Is(Sign.Positive, Sin(Pi - Tiny)); Is(Sign.Negative, Sin(Pi + Tiny)); }

    // Nothing here proves that a number with sin is 0, so numbers that are 0 stay unknown.
    [Fact] public void SinOfPiIsNotDecided() => Is(Sign.Unknown, Sin(Pi));
    [Fact] public void TanOfHalfPiHasNoValue() => Is(Sign.Unknown, Sin(Pi / 2) / Cos(Pi / 2));
    [Fact] public void ALargeAngle() => Assert.NotEqual(Sign.Unknown, Decide.SignOf(Sin((Rational)BigInteger.Pow(10, 300))));
    [Fact] public void ATooLargeAngle() => Is(Sign.Unknown, Sin((Rational)(BigInteger.One << 1100)));

    // ---- each rounding goes the right way. With few digits a step that is rounded the wrong way shows.

    private static void Holds(Enclosure rough, Enclosure fine, string about) => Assert.True((rough.Low - fine.Low).Sign <= 0 && (rough.High - fine.High).Sign >= 0, about);

    [Fact] public void WithFewDigits()
    {
        foreach (var x in from q in Enumerable.Range(1, 9) from p in Enumerable.Range(-60, 121) select new Rational(p, q))
        {
            var fine = Enclosure.SinAndCos(x, 200)!.Value;
            for (var digits = 1; digits <= 40; digits += 3)
            {
                var rough = Enclosure.SinAndCos(x, digits)!.Value;
                Holds(rough.Sin, fine.Sin, $"sin {x} with {digits}");
                Holds(rough.Cos, fine.Cos, $"cos {x} with {digits}");
            }
        }
    }

    [Fact] public void PiFromPoorGuesses()
    {
        var pi = Enclosure.Of(Pi, 200)!.Value;
        var found = 0;
        foreach (var digits in new[] { 6, 8, 12, 20 })
            for (var off = -150; off <= 150; off++)
                if (Enclosure.PiNear(pi.Low + new Rational(off, 401), digits) is { } e)
                {
                    found++;
                    Holds(e, pi, $"pi from {off} with {digits}");
                }
        Assert.True(found > 300, $"{found}");
    }

    // Guesses that are off by almost exactly the margin, so that sin at one end is too close to 0 for these digits.
    [Fact] public void PiFromGuessesAtTheEdge()
    {
        var pi = Enclosure.Of(Pi, 200)!.Value;
        foreach (var digits in new[] { 6, 8, 12 })
            for (var margin = new Rational(16, 1 << digits); (margin - 1).Sign < 0; margin *= 16)
                for (var off = -300; off <= 300; off++)
                    foreach (var (side, step) in new[] { (-1, 100), (1, 100), (-1, 20_000), (1, 20_000) })
                        if (Enclosure.PiNear(pi.Low + side * margin + new Rational(off, step << digits), digits) is { } e)
                            Holds(e, pi, $"pi, {side} times {margin} and {off}/{step} off, with {digits}");
    }

    // sin goes from above to below 0 at -pi and 3 pi too.
    [Fact] public void OtherNumbersWithSin0AreNotPi()
    {
        var pi = Enclosure.Of(Pi, 200)!.Value.Low;
        foreach (var digits in new[] { 20, 64 })
        {
            Assert.NotNull(Enclosure.PiNear(pi, digits));
            Assert.Null(Enclosure.PiNear(-pi, digits));
            Assert.Null(Enclosure.PiNear(3 * pi, digits));
        }
    }

    // The bound that proves a number with roots to be 0 says nothing about sin.
    [Fact] public void SinOf1AndMinus1IsNotDecided() => Is(Sign.Unknown, Sin(1) + Sin(-1));

    // An angle that is known only roughly: sin and cos of each number in it are in the result.
    [Fact] public void OfARoughAngle()
    {
        // Each term is exactly x, and its enclosure with few digits is wide.
        foreach (var x in from q in Enumerable.Range(1, 9) from p in Enumerable.Range(-20, 41) select new Rational(p, q))
        {
            var term = Sqrt(2) * Sqrt(2) * x / 2;
            var fine = Enclosure.SinAndCos(x, 200)!.Value;
            foreach (var digits in new[] { 3, 5, 8 })
            {
                Holds(Enclosure.Of(Sin(term), digits)!.Value, fine.Sin, $"sin {x} with {digits}");
                Holds(Enclosure.Of(Cos(term), digits)!.Value, fine.Cos, $"cos {x} with {digits}");
            }
        }
    }
}
