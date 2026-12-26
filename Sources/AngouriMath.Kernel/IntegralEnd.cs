//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//
namespace AngouriMath.Kernel;

/// <summary>An end of an integral: a number, or infinity, or -infinity.</summary>
public sealed record IntegralEnd
{
    private IntegralEnd(Term? number, int infinite) => (Number, Infinite) = (number, infinite);

    /// <summary>The number, without x, or null for infinity and -infinity.</summary>
    public Term? Number { get; }
    /// <summary>1 for infinity, -1 for -infinity, and 0 for a number.</summary>
    public int Infinite { get; }

    /// <summary>infinity, larger than each number.</summary>
    public static IntegralEnd Infinity { get; } = new(null, 1);
    /// <summary>-infinity, smaller than each number.</summary>
    public static IntegralEnd MinusInfinity { get; } = new(null, -1);

    /// <summary>A number.</summary>
    public static implicit operator IntegralEnd(Term number) => new(number ?? throw new ArgumentNullException(nameof(number)), 0);
    /// <summary>A fraction.</summary>
    public static implicit operator IntegralEnd(Rational number) => (Term)number;
    /// <summary>A whole number.</summary>
    public static implicit operator IntegralEnd(int number) => (Term)number;

    /// <summary>Such as "pi/2" or "-infinity".</summary>
    public override string ToString() => Number?.ToString() ?? (Infinite < 0 ? "-infinity" : "infinity");
}
