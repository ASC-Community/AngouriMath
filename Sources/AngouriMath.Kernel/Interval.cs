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
    public bool Contains(Rational x) => From == To ? x == From : (x - From).Sign > 0 && (To - x).Sign > 0;

    /// <summary>Whether some number is in both.</summary>
    public bool Overlaps(Interval other)
        => From == To ? other.Contains(From)
         : other.From == other.To ? Contains(other.From)
         // The larger start is below the smaller end, so all numbers between those two are in both.
         : (To - other.From).Sign > 0 && (other.To - From).Sign > 0;

    /// <summary>Such as "(1, 2)" or "3".</summary>
    public override string ToString() => From == To ? $"{From}" : $"({From}, {To})";
}
