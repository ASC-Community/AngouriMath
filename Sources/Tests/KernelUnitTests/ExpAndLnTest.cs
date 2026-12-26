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

public class ExpAndLnTest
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

    [Fact] public void E() => Begins("2.71828182845904523536028747135266249", Exp(1));
    [Fact] public void EToMinus1() => Begins("0.36787944117144232159552377016146086", Exp(-1));
    [Fact] public void RootOfE() => Begins("1.64872127070012814684865078781416357", Exp(new Rational(1, 2)));
    [Fact] public void Ln2() => Begins("0.69314718055994530941723212145817656", Ln(2));
    [Fact] public void Ln10() => Begins("2.30258509299404568401799145468436420", Ln(10));
    [Fact] public void LnOfLargeAndSmall() { Is(Sign.Zero, Ln(1)); Begins("690.77552789821370520539743640530926228", Ln(1 / Tiny)); Is(Sign.Negative, Ln(Tiny)); }

    // ---- each rounding goes the right way. With few digits a step that is rounded the wrong way shows.

    private static readonly Rational[] Exponents = [.. from q in Enumerable.Range(1, 12) from p in Enumerable.Range(0, 60) select new Rational(p, q)];

    private static void AtMost(Rational a, Rational b, string about) => Assert.True((a - b).Sign <= 0, about);

    [Fact] public void EToXWithFewDigits()
    {
        foreach (var x in Exponents)
        {
            var (below, above) = (Enclosure.ExpOfPositive(x, 200, up: false), Enclosure.ExpOfPositive(x, 200, up: true));
            for (var digits = 1; digits <= 40; digits += 3)
            {
                AtMost(Enclosure.ExpOfPositive(x, digits, up: false), below, $"{x} with {digits}");
                AtMost(above, Enclosure.ExpOfPositive(x, digits, up: true), $"{x} with {digits}");
                var inverse = Enclosure.Exp(-x, digits)!.Value;
                AtMost(inverse.Low, 1 / above, $"-{x} with {digits}");
                AtMost(1 / below, inverse.High, $"-{x} with {digits}");
            }
        }
    }

    // For x = 2^-20 and 20 binary digits, the terms 1 and x are exact and x^2/2 is far below the last digit. But e^x is above 1 + x.
    [Fact] public void WhatFollowsTheLastTermIsNotForgotten()
    {
        var x = new Rational(1, 1 << 20);
        Assert.Equal(1 + x, Enclosure.ExpOfPositive(x, 10, up: false));
        Assert.Equal(1 + 2 * x, Enclosure.ExpOfPositive(x, 10, up: true));
    }

    // e^16000 is a number of 64 digits with 23,000 zeros at the end. With these zeros in each step it takes more than five times as long, and twice the memory. Only the memory does not depend on the computer.
    [Fact] public void ZerosAreLeftOutOnTheWay()
    {
        foreach (var up in new[] { false, true })
        {
            _ = Enclosure.ExpOfPositive(16_000, 64, up);
            var before = GC.GetAllocatedBytesForCurrentThread();
            var power = Enclosure.ExpOfPositive(16_000, 64, up);
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(23_084, power.Numerator.GetBitLength());
            Assert.True(bytes < 14_000, $"{bytes} bytes");
        }
    }

    [Fact] public void LnFromPoorGuesses()
    {
        foreach (var x in new Rational[] { 2, 10, new(1, 3), new(11, 10) })
        {
            var ln = Enclosure.Of(Ln(x), 200)!.Value;
            var found = 0;
            foreach (var digits in new[] { 6, 8, 12, 20 })
                for (var off = -150; off <= 150; off++)
                    if (Enclosure.Ln(x, ln.Low + new Rational(off, 401), digits) is { } e)
                    {
                        found++;
                        AtMost(e.Low, ln.Low, $"ln {x} from {off} with {digits}");
                        AtMost(ln.High, e.High, $"ln {x} from {off} with {digits}");
                    }
            Assert.True(found > 300, $"ln {x}: {found}");
        }
    }

    // ---- exact, close, and too large

    [Fact] public void EToThe0Is1() => Is(Sign.Zero, Exp(0) - 1);
    // 2.718281828 < e < 2.718281829
    [Fact] public void EBetweenFractions() { Is(Sign.Positive, Exp(1) - new Rational(2718281828, 1000000000)); Is(Sign.Negative, Exp(1) - new Rational(2718281829, 1000000000)); }
    // e^x > 1 + x for each x that is not 0, here by about x^2/2 = 10^-600 / 2
    [Fact] public void EToATinyNumber() { Is(Sign.Positive, Exp(Tiny) - 1 - Tiny); Is(Sign.Negative, Ln(1 + Tiny) - Tiny); Is(Sign.Positive, Ln(1 + Tiny)); }
    [Fact] public void LargeExponents() { Is(Sign.Positive, Exp(-16000)); Is(Sign.Unknown, Exp(17000)); Is(Sign.Unknown, Exp(-17000)); }
    [Fact] public void ProductsOfLargePowers() { Is(Sign.Positive, Exp(10000) * Exp(10000)); Is(Sign.Unknown, Exp(12000) * Exp(12000)); Is(Sign.Unknown, 1 / Exp(12000) / Exp(12000)); }

    [Fact] public void Ln4IsTwiceLn2() => Is(Sign.Zero, Ln(4) - 2 * Ln(2));
    [Fact] public void EToLn2Is2() => Is(Sign.Zero, Exp(Ln(2)) - 2);
    [Fact] public void EToLn2AlmostEqual() => Is(Sign.Negative, Exp(Ln(2)) - 2 - Tiny);

    [Fact] public void LnOf0AndBelowHasNoValue() { Is(Sign.Unknown, Ln(0)); Is(Sign.Unknown, Ln(-1)); Is(Sign.Unknown, Ln(Sqrt(2) * Sqrt(2) - 2)); }
}
