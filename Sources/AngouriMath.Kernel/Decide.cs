//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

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
    /// An enclosure with both ends above 0 proves that the number is. One that contains 0 proves nothing, however narrow it is: only
    /// the enclosure [0, 0] proves that a number is 0. So sqrt(2) sqrt(2) - 2 is unknown here.
    /// </remarks>
    public static Sign SignOf(Term term)
    {
        for (var digits = 64; digits <= 4096; digits *= 4)
            if (Enclosure.Of(term, digits) is { } number)
            {
                if (number.Low.Sign > 0) return Sign.Positive;
                if (number.High.Sign < 0) return Sign.Negative;
                if (number.Low.IsZero && number.High.IsZero) return Sign.Zero;
            }
        return Sign.Unknown;
    }
}
