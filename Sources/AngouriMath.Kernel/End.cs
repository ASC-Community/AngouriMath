//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//
namespace AngouriMath.Kernel;

/// <summary>An end of an integral: a number, or infinity, or -infinity.</summary>
public readonly record struct End
{
    /// <summary>The number, without x, or null for infinity and -infinity.</summary>
    public Term? Number { get; private init; }
    /// <summary>1 for infinity, -1 for -infinity, and 0 for a number.</summary>
    public int Infinite { get; private init; }

    /// <summary>infinity, larger than each number.</summary>
    public static End Infinity { get; } = new() { Infinite = 1 };
    /// <summary>-infinity, smaller than each number.</summary>
    public static End MinusInfinity { get; } = new() { Infinite = -1 };

    /// <summary>A number.</summary>
    public static implicit operator End(Term number) => new() { Number = number };
    /// <summary>A fraction.</summary>
    public static implicit operator End(Rational number) => new() { Number = number };
    /// <summary>A whole number.</summary>
    public static implicit operator End(int number) => new() { Number = number };

    /// <summary>Such as "pi/2" or "-infinity".</summary>
    public override string ToString() => Number?.ToString() ?? (Infinite < 0 ? "-infinity" : "infinity");
}
