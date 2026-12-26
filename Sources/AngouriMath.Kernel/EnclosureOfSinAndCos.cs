//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel;

public readonly partial record struct Enclosure
{
    /// <summary>Beyond 2^256 nothing is shown: sin and cos would take too long.</summary>
    private const int LargestSizeOfAngle = 256;

    /// <summary>Two whole numbers, Low at most High, that stand for the numbers from Low/2^work to High/2^work.</summary>
    /// <remarks>An enclosure with whole numbers and one common denominator, as that is faster in a loop.</remarks>
    private readonly record struct ScaledInterval(BigInteger Low, BigInteger High)
    {
        public static ScaledInterval operator +(ScaledInterval a, ScaledInterval b) => new(a.Low + b.Low, a.High + b.High);
        public static ScaledInterval operator -(ScaledInterval a, ScaledInterval b) => new(a.Low - b.High, a.High - b.Low);
        /// <summary>The largest absolute value of a number in it.</summary>
        public BigInteger Largest => BigInteger.Max(BigInteger.Abs(Low), BigInteger.Abs(High));

        /// <summary>The product, divided by n. It is largest and smallest where both are at an end.</summary>
        public static ScaledInterval Product(ScaledInterval a, ScaledInterval b, int work, int n = 1)
        {
            BigInteger[] corners = [a.Low * b.Low, a.Low * b.High, a.High * b.Low, a.High * b.High];
            return new(Down(corners.Min()), -Down(-corners.Max()));

            BigInteger Down(BigInteger x) => Floor(new Rational(x >> work, n));
        }
    }

    /// <summary>Enclosures of sin x and cos x, or null if x is too large.</summary>
    /// <remarks>
    /// With y = x/2^s: sin y = y - y^3/6 + ... and cos y = 1 - y^2/2 + ... With y from -1/2 to 1/2, each term y^n/n! has at most half
    /// the absolute value of the one before, so all terms after one are together at most as far from 0 as that one. Then s times:
    /// sin 2y = 2 sin y cos y and cos 2y = cos^2 y - sin^2 y.
    /// </remarks>
    internal static (Enclosure Sin, Enclosure Cos)? SinAndCos(Rational x, int bits)
    {
        if (Size(x) > LargestSizeOfAngle) return null;
        // Until y is at most 1/2, and then some more times, as that leaves fewer terms. Each doubling makes the error up to four times as large, so each
        // takes two more bits.
        var s = Math.Max(0, Size(x) + 2 + (int)Rational.FloorSquareRoot(bits));
        var work = bits + 2 * s + 10;
        ScaledInterval y = new(Floor(x * PowerOf2(work - s)), -Floor(-x * PowerOf2(work - s)));
        ScaledInterval one = new(BigInteger.One << work, BigInteger.One << work), sin = default, cos = one, term = one;
        for (var n = 1; term.Largest > 1; n++)
        {
            term = ScaledInterval.Product(term, y, work, n);
            (sin, cos) = (n % 4) switch { 1 => (sin + term, cos), 2 => (sin, cos - term), 3 => (sin - term, cos), _ => (sin, cos + term) };
        }
        ScaledInterval rest = new(-term.Largest, term.Largest);
        (sin, cos) = (sin + rest, cos + rest);
        for (; s > 0; s--)
        {
            var half = ScaledInterval.Product(sin, cos, work);
            (sin, cos) = (half + half, ScaledInterval.Product(cos, cos, work) - ScaledInterval.Product(sin, sin, work));
        }
        return (From(sin), From(cos));

        Enclosure From(ScaledInterval a) => Rounded(new(a.Low, one.Low), new(a.High, one.Low), bits);
    }

    /// <summary>An enclosure of pi around the guess. With a poor guess it is wide, or null, but never wrong.</summary>
    /// <remarks>sin falls from 2 to 4, and pi is where it is 0. So if sin a &gt; 0 &gt; sin b with a and b in [2, 4], then a &lt; pi &lt; b.</remarks>
    internal static Enclosure? PiNear(Rational guess, int bits)
    {
        for (var margin = PowerOf2(4 - bits); margin < 1; margin *= 16)
        {
            var (a, b) = (guess - margin, guess + margin);
            if (a < 2 || b > 4) return null;
            if (SinAndCos(a, bits)!.Value.Sin.Low > 0 && SinAndCos(b, bits)!.Value.Sin.High < 0) return new(a, b);
        }
        return null;
    }

    // y + sin y has about three times as many right bits of pi as y.
    private static Rational GuessedPi(int bits)
    {
        Rational y = 3;
        for (var right = 2; right < 3 * bits; right *= 3)
        {
            var work = Math.Min(3 * right, bits) + 30;
            y = RoundedDown(y + SinAndCos(y, work)!.Value.Sin.Low, work);
        }
        return y;
    }

    // The slope of sin and cos is from -1 to 1, so over an angle of this width they change by at most the width. For a width of 2 that says no more than
    // that they are from -1 to 1. That is right for every angle and takes no time.
    private static Enclosure? OfAngle(Enclosure angle, int bits, bool cosine)
    {
        var width = angle.High - angle.Low;
        if (width >= 2) return new(-1, 1);
        if (SinAndCos(angle.Low, bits) is not var (sin, cos)) return null;
        var atLow = cosine ? cos : sin;
        return Rounded(atLow.Low - width, atLow.High + width, bits);
    }
}
