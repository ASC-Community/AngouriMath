//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>
/// The number c + sqrt(r) or c - sqrt(r), with c and r fractions. For r below 0, sqrt(r) is i sqrt(-r), so these are
/// exactly the roots of the quadratic polynomials over the fractions, real and complex.
/// </summary>
/// <remarks>
/// It is stored so that equal numbers have equal parts: a square root that is a fraction is added to the centre, and r is
/// then 0. What remains has an irrational sqrt(r). Suppose two such numbers are equal, c + s = d + t with s and t their signed
/// roots. Then t = (c - d) + s, and squaring gives 2 (c - d) s = t^2 - s^2 - (c - d)^2, a fraction. As s is not a
/// fraction, c = d, and so s = t.
/// </remarks>
public readonly record struct QuadraticNumber
{
    /// <summary>c.</summary>
    public Rational Center { get; }
    /// <summary>r, which is 0 or not the square of a fraction.</summary>
    public Rational Radicand { get; }
    /// <summary>Whether the root is subtracted. False where r is 0.</summary>
    public bool HasMinus { get; }

    /// <summary>Whether this is a real number: the square root of a number below 0 is not.</summary>
    public bool IsReal => Radicand.Sign >= 0;

    private QuadraticNumber(Rational center, Rational radicand, bool minus)
    {
        if (radicand.ExactSquareRoot() is { } root) (Center, Radicand, HasMinus) = (minus ? center - root : center + root, 0, false);
        else (Center, Radicand, HasMinus) = (center, radicand, minus);
    }

    /// <summary>center + sqrt(radicand).</summary>
    public static QuadraticNumber Plus(Rational center, Rational radicand) => new(center, radicand, false);
    /// <summary>center - sqrt(radicand).</summary>
    public static QuadraticNumber Minus(Rational center, Rational radicand) => new(center, radicand, true);
    /// <summary>A fraction.</summary>
    public static implicit operator QuadraticNumber(Rational value) => new(value, 0, false);
    /// <summary>A whole number.</summary>
    public static implicit operator QuadraticNumber(int value) => new(value, 0, false);

    /// <summary>Such as "1/2 - sqrt(5/4)".</summary>
    public override string ToString() => Radicand.IsZero ? Center.ToString() : $"{Center} {(HasMinus ? "-" : "+")} sqrt({Radicand})";
}
