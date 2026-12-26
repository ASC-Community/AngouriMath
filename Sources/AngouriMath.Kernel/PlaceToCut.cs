//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel;

/// <summary>Finds the number where an integral has to be cut. Nothing relies on it: with another number the proof is not found, but none is wrong.</summary>
internal static class PlaceToCut
{
    /// <summary>A fraction, or one times pi, or one divided by pi, or the root of one, that is short and in the enclosure or close to it. There can be two of them, or none.</summary>
    /// <remarks>Next to the number that is looked for, a part has to be cut once or twice more until something is shown, and where 1 - cos x is 0 far more often.
    /// So the last part need not have that number in it. The further away the number is, the shorter it has to be.
    /// e^(1/x) has no enclosure for x up to 1/8192. So the place there is 1/8192, and that is precise, but 0 is meant. So the second number is a very short one, such as 0, 3/2 or pi, up to 1/4096 away.</remarks>
    public static IEnumerable<Term> In(Enclosure place)
    {
        var width = place.High - place.Low;
        foreach (var (margin, factor) in (width - new Rational(1, 1 << 30)).Sign < 0 ? new[] { (4 * width, 2), (new Rational(1, 4096), 1) } : [(new(1, 32), 2), (new(1, 256), 2)])
        {
            var (low, high) = (place.Low - margin, place.High + margin);
            if ((low * high).Sign <= 0)
            {
                yield return 0;
                yield break;
            }
            var pi = Enclosure.Of(Term.Pi, 320)!.Value.Low;
            var (side, below, above) = low.Sign > 0 ? (1, low, high) : (-1, high, low);
            var (fraction, inPi, overPi, square) = (Simplest(low, high), Simplest(low / pi, high / pi), Simplest(low * pi, high * pi), Simplest(below * below, above * above));
            var (bits, number) = new[] { (Bits(fraction), (Term)fraction), (Bits(inPi), inPi == 1 ? Term.Pi : inPi * Term.Pi), (Bits(overPi), overPi / Term.Pi), (Bits(square), side * Term.Sqrt(square)) }.MinBy(found => found.Item1);
            if (3 * bits <= factor * ((high - low).Denominator.GetBitLength() - (high - low).Numerator.GetBitLength()) + 3) yield return number;
        }

        static long Bits(Rational x) => x.Numerator.GetBitLength() + x.Denominator.GetBitLength();
    }

    /// <summary>The fraction from low to high with the smallest denominator, by continued fractions.</summary>
    /// <remarks>It is a loop, as there can be some 200 steps: too many calls for a small stack.</remarks>
    private static Rational Simplest(Rational low, Rational high)
    {
        var wholes = new Stack<BigInteger>();
        while (true)
        {
            var whole = Enclosure.Floor(low);
            if (low == whole || (high - whole - 1).Sign >= 0) return wholes.Aggregate(low == whole ? low : whole + 1, (x, before) => before + 1 / x);
            wholes.Push(whole);
            (low, high) = (1 / (high - whole), 1 / (low - whole));
        }
    }
}
