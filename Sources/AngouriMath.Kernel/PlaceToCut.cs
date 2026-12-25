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
    /// <summary>A fraction, or one times pi, or the root of one, that is short and in the enclosure or close to it. Null if there is none.</summary>
    /// <remarks>Next to the number that is looked for, a part has to be cut once or twice more until something is shown. So the last part need not have that number in it.</remarks>
    public static Term? In(Enclosure place)
    {
        const int MostBits = 24;
        var width = place.High - place.Low;
        var (low, high) = (place.Low - 4 * width, place.High + 4 * width);
        if ((low * high).Sign <= 0) return 0;
        var pi = Enclosure.Of(Term.Pi, 320)!.Value.Low;
        var side = low.Sign;
        var (inPi, below, above) = (Simplest(low / pi, high / pi), side > 0 ? low : high, side > 0 ? high : low);
        var (fraction, square) = (Simplest(low, high), Simplest(below * below, above * above));
        return new[] { (fraction, (Term)fraction), (inPi, inPi == 1 ? Term.Pi : inPi * Term.Pi), (square, side * Term.Sqrt(square)) }
            .Where(found => Bits(found.Item1) <= MostBits).OrderBy(found => Bits(found.Item1)).Select(found => found.Item2).FirstOrDefault();

        static long Bits(Rational x) => x.Numerator.GetBitLength() + x.Denominator.GetBitLength();
    }

    /// <summary>The fraction from low to high with the smallest denominator, by continued fractions.</summary>
    private static Rational Simplest(Rational low, Rational high)
    {
        var whole = Enclosure.Floor(low);
        return low == whole ? low : (high - whole - 1).Sign >= 0 ? whole + 1 : whole + 1 / Simplest(1 / (high - whole), 1 / (low - whole));
    }
}
