//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>The numbers between two fractions, or one single fraction if both are the same.</summary>
public readonly record struct Interval(Rational From, Rational To)
{
    /// <summary>Whether x is in it. The ends of an interval are not.</summary>
    public bool Contains(Rational x) => From == To ? x == From : From < x && x < To;

    /// <summary>The same for a real number with a square root.</summary>
    public bool Contains(QuadraticNumber x) => From == To ? x == From : x.IsAbove(From) && !x.IsAbove(To) && x != To;

    /// <summary>Whether some number is in both.</summary>
    public bool Overlaps(Interval other)
        => From == To ? other.Contains(From)
         : other.From == other.To ? Contains(other.From)
         // The larger start is below the smaller end, so all numbers between those two are in both.
         : other.From < To && From < other.To;

    /// <summary>Such as "(1, 2)" or "3".</summary>
    public override string ToString() => From == To ? $"{From}" : $"({From}, {To})";
}
