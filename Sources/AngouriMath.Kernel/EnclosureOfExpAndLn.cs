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
    /// <summary>Beyond e^16384 and e^-16384 nothing is shown: the numbers would be too long.</summary>
    private const int LargestExponent = 1 << 14;

    /// <summary>An enclosure of e^x, or null if x is too large.</summary>
    internal static Enclosure? Exp(Rational x, int digits)
    {
        if ((x - LargestExponent).Sign > 0 || (x + LargestExponent).Sign < 0) return null;
        // e^x = 1/e^-x
        return x.Sign >= 0
            ? new(ExpOfPositive(x, digits, up: false), ExpOfPositive(x, digits, up: true))
            : Rounded(1 / ExpOfPositive(-x, digits, up: true), 1 / ExpOfPositive(-x, digits, up: false), digits);
    }

    /// <summary>A number close to e^x for x at least 0: at most e^x, or at least e^x if it is rounded up.</summary>
    /// <remarks>
    /// e^x = (e^y)^(2^s) for y = x/2^s, and e^y = 1 + y + y^2/2 + y^3/6 + ... All of this rises with y and with each term, so if every
    /// step is rounded down the result is too small, and if every step is rounded up it is too large. With y at most 1/2, each term is
    /// at most half of the one before. So all terms after one are together at most as large as that one.
    /// </remarks>
    internal static Rational ExpOfPositive(Rational x, int digits, bool up)
    {
        // Halving more often leaves fewer terms. Each squaring can double the error, so each takes one more digit.
        var s = Math.Max(0, Size(x) + 2 + (int)Rational.FloorSquareRoot(digits));
        var work = digits + s + 10;
        // Whole numbers stand for multiples of 1/2^work.
        BigInteger one = BigInteger.One << work, sum = one, term = one;
        var y = up ? -Floor(-x * PowerOf2(work - s)) : Floor(x * PowerOf2(work - s));
        for (var n = 1; term > 1; n++)
        {
            // term y/n, and just below one more if it is to be rounded up
            term = (term * y + (up ? n * one - 1 : 0) >> work) / n;
            sum += term;
        }
        if (up) sum += term;
        // The power is sum 2^k. Without its zeros at the end, sum has at most as many digits as the work, also where the power is as large as e^16384.
        var k = -work;
        for (; s > 0; s--)
        {
            sum *= sum;
            var rest = Math.Max(0, (int)sum.GetBitLength() - work);
            (sum, k) = (up ? -(-sum >> rest) : sum >> rest, 2 * k + rest);
        }
        return sum * PowerOf2(k);
    }

    /// <summary>An enclosure of ln x for x above 0, or null if none is found.</summary>
    private static Enclosure? Ln(Rational x, int digits) => x == 1 ? new(0, 0) : Ln(x, GuessedLn(x, digits), digits);

    /// <summary>An enclosure of ln x around the guess. With a poor guess it is wide, or null, but never wrong.</summary>
    /// <remarks>e^a rises with a. So if e^a &lt;= x &lt;= e^b, then a &lt;= ln x &lt;= b.</remarks>
    internal static Enclosure? Ln(Rational x, Rational guess, int digits)
    {
        for (var margin = PowerOf2(4 - digits); (margin - 1).Sign < 0; margin *= 16)
            if (Exp(guess - margin, digits) is { } below && Exp(guess + margin, digits) is { } above)
            {
                if ((below.High - x).Sign <= 0 && (x - above.Low).Sign <= 0) return new(guess - margin, guess + margin);
            }
            else return null;
        return null;
    }

    // Halley's method for e^y = x: y + 2 (x - e^y)/(x + e^y) has about three times as many right digits as y. ln 2 is about 0.693147.
    private static Rational GuessedLn(Rational x, int digits)
    {
        Rational y = new(693147 * (BigInteger)Size(x), 1000000);
        for (var right = 1; right < 3 * digits; right *= 3)
        {
            var work = Math.Min(3 * right, digits) + 30;
            if (Exp(y, work) is not { } e) break;
            y = RoundedDown(y + 2 * (x - e.Low) / (x + e.Low), work);
        }
        return y;
    }

    private static Enclosure Sum(Enclosure a, Enclosure b, int digits) => Rounded(a.Low + b.Low, a.High + b.High, digits);
}
