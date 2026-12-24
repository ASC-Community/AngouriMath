//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel;

/// <summary>What is proved about the sign of a number.</summary>
public enum Sign
{
    /// <summary>Nothing is proved: not that it is 0, and not that it has a value.</summary>
    Unknown,
    /// <summary>It has a value, below 0.</summary>
    Negative,
    /// <summary>It has a value, and that is 0.</summary>
    Zero,
    /// <summary>It has a value, above 0.</summary>
    Positive
}

/// <summary>Decides statements about numbers.</summary>
public static class Decide
{
    /// <summary>The sign of a number, from finer and finer enclosures.</summary>
    /// <remarks>
    /// An enclosure with both ends above 0 proves that the number is. One that contains 0 proves nothing by itself, however narrow it
    /// is. It proves that the number is 0 if it lies within the number's own <see cref="ZeroBound"/>. A number that has no such bound
    /// is 0 if <see cref="Algebra"/> shows so. The enclosure is needed there too, as it proves that the number has a value.
    /// </remarks>
    public static Sign SignOf(Term term)
    {
        const int First = 64, Last = 16384, LastWithoutBound = 4096;
        var bound = ZeroBound.Digits(term, Last - First);
        var askAlgebra = bound is null;
        for (var digits = First; digits <= (bound is null ? LastWithoutBound : Last); digits *= 4)
            if (Enclosure.Of(term, digits) is { } number)
            {
                if (number.Low.Sign > 0) return Sign.Positive;
                if (number.High.Sign < 0) return Sign.Negative;
                if (number.Low.IsZero && number.High.IsZero) return Sign.Zero;
                if (bound is { } b && IsWithin(number.Low) && IsWithin(number.High)) return Sign.Zero;
                if (askAlgebra && Algebra.ShowsZero(term)) return Sign.Zero;
                askAlgebra = false;

                bool IsWithin(Rational end) => (end * end * (BigInteger.One << (2 * b)) - 1).Sign < 0;
            }
        return Sign.Unknown;
    }
}
