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
    /// <summary>Such as "(1, 2)" or "3".</summary>
    public override string ToString() => From == To ? $"{From}" : $"({From}, {To})";
}
