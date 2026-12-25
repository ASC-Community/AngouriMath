//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

public readonly partial record struct Enclosure
{
    /// <summary>An enclosure of arctan x, or null if none is found.</summary>
    private static Enclosure? Arctan(Rational x, int bits)
    {
        if (x.IsZero) return new(0, 0);
        // arctan(-x) = -arctan x
        if (x.Sign < 0) return Arctan(-x, bits) is { } opposite ? new(-opposite.High, -opposite.Low) : null;
        return Arctan(x, GuessedArctan(x, bits), bits);
    }

    /// <summary>An enclosure of arctan x around the guess, for x at least 0. With a poor guess it is wide, or null, but never wrong.</summary>
    /// <remarks>
    /// Let t = arctan x. Then t is in [0, pi/2), and sin t = x cos t with cos t above 0. So for each b
    ///   sin(b - t) = sin b cos t - cos b sin t = cos t (sin b - x cos b).
    /// For b from -1 to 3, b - t is above -1 - pi/2 and at most 3, so it is between -pi and pi. There, sin(b - t) has the sign of b - t.
    /// A guess is near a number from 0 to pi/2, and -1 and 3 leave room for its error.
    /// So if sin a - x cos a &lt;= 0, then a &lt;= arctan x, and if sin b - x cos b &gt;= 0, then arctan x &lt;= b.
    /// </remarks>
    internal static Enclosure? Arctan(Rational x, Rational guess, int bits)
    {
        for (var margin = PowerOf2(4 - bits); margin < 1; margin *= 16)
        {
            var (a, b) = (guess - margin, guess + margin);
            if (a < -1 || b > 3) return null;
            var ((sinA, cosA), (sinB, cosB)) = (SinAndCos(a, bits)!.Value, SinAndCos(b, bits)!.Value);
            if (sinA.High <= x * cosA.Low && sinB.Low >= x * cosB.High) return new(a, b);
        }
        return null;
    }

    // arctan x = y + arctan u for u = (x cos y - sin y)/(cos y + x sin y). As arctan u is about u, y + u has about three times as many right bits as y.
    private static Rational GuessedArctan(Rational x, int bits)
    {
        var y = new Rational(4, 5);
        // At the start 4/5 may have none right, and later rounds never quite make up for it: they reach at least 7/8 of what is counted.
        for (var right = 1; 7 * right < 8 * bits; right *= 3)
        {
            var work = Math.Min(3 * right, bits) + 30;
            var (sin, cos) = SinAndCos(y, work)!.Value;
            y = RoundedDown(y + (x * cos.Low - sin.Low) / (cos.Low + x * sin.Low), work);
        }
        return y;
    }
}
