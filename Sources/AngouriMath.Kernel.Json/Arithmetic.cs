//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel.Json;

/// <summary>Polynomials in x.</summary>
internal sealed class PolynomialArithmetic : IArithmetic<Polynomial>
{
    private const int HighestDegree = 100;

    public Polynomial Number(Rational value) => new(value);
    public Polynomial Name(string name, Polynomial? argument) => name == "x" && argument is null ? new(0, 1) : throw new NotReadException($"'{name}' is not known here: a polynomial has the unknown x and fractions");
    public Polynomial Add(Polynomial a, Polynomial b) => a + b;
    public Polynomial Multiply(Polynomial a, Polynomial b)
        => !a.IsZero && !b.IsZero && a.Degree + b.Degree > HighestDegree ? throw new NotReadException($"the degree is above {HighestDegree}") : a * b;
    public Polynomial Divide(Polynomial a, Polynomial b)
        => b.IsZero ? throw new NotReadException("a division by 0")
         : b.Degree > 0 ? throw new NotReadException("a division by something with x is not a polynomial")
         : a * new Polynomial(1 / b.At(0));
    // x^0 is the polynomial 1.
    public Polynomial? SpecialPower(Polynomial value, int power) => power > 0 ? null : value.IsZero ? throw new NotReadException("0^0 has no value") : Number(1);
    public long Size(Polynomial value) => value.Coefficients.Select(Length.Of).DefaultIfEmpty().Max();
}

/// <summary>The number Fraction + Factor * sqrt(Radicand), where Radicand is 0 or not the square of a fraction.</summary>
/// <remarks>A <see cref="QuadraticNumber"/> can only be compared. While a text is read, numbers have to be added and multiplied, and that is done here.</remarks>
internal sealed record Surd(Rational Fraction, Rational Factor, Rational Radicand)
{
    public QuadraticNumber Number => Factor.Sign < 0 ? QuadraticNumber.Minus(Fraction, Factor * Factor * Radicand) : QuadraticNumber.Plus(Fraction, Factor * Factor * Radicand);
}

/// <summary>Numbers with one square root.</summary>
internal sealed class SurdArithmetic : IArithmetic<Surd>
{
    public Surd Number(Rational value) => new(value, 0, 0);

    public Surd Name(string name, Surd? argument) => (name, argument) switch
    {
        ("i", null) => new(0, 1, -1),
        ("sqrt", { Factor.IsZero: true } a) => a.Fraction.ExactSquareRoot() is { } root ? Number(root) : new(0, 1, a.Fraction),
        ("sqrt", not null) => throw new NotReadException("a square root inside a square root cannot be stated yet: give the root as an interval"),
        _ => throw new NotReadException($"'{name}' is not known here: a root is written with fractions, sqrt and i, or as an interval (a, b)")
    };

    public Surd Add(Surd a, Surd b)
    {
        (a, b) = SameRadicand(a, b);
        return Of(a.Fraction + b.Fraction, a.Factor + b.Factor, a.Radicand);
    }

    public Surd Multiply(Surd a, Surd b)
    {
        // sqrt(q) sqrt(r) = sqrt(q r), with a minus sign if both are below 0: i sqrt(2) times i sqrt(3) is -sqrt(6).
        if (a.Fraction.IsZero && b.Fraction.IsZero && !a.Factor.IsZero && !b.Factor.IsZero)
            return Multiply(Number(a.Factor * b.Factor * (a.Radicand.Sign < 0 && b.Radicand.Sign < 0 ? -1 : 1)), Name("sqrt", Number(a.Radicand * b.Radicand)));
        // sqrt(r) sqrt(r) = r, also for r below 0.
        (a, b) = SameRadicand(a, b);
        return Of(a.Fraction * b.Fraction + a.Factor * b.Factor * a.Radicand, a.Fraction * b.Factor + a.Factor * b.Fraction, a.Radicand);
    }

    // 1/(c + k s) = (c - k s)/(c^2 - k^2 r) with s = sqrt(r). The bottom is 0 only for the number 0, as s is not a fraction.
    public Surd Divide(Surd a, Surd b)
    {
        var bottom = b.Fraction * b.Fraction - b.Factor * b.Factor * b.Radicand;
        return bottom.IsZero ? throw new NotReadException("a division by 0") : Multiply(a, Of(b.Fraction / bottom, -b.Factor / bottom, b.Radicand));
    }

    public Surd? SpecialPower(Surd value, int power) => power > 0 ? null : value.Number == 0 ? throw new NotReadException("0^0 has no value") : Number(1);

    public long Size(Surd value) => new[] { value.Fraction, value.Factor, value.Radicand }.Max(Length.Of);

    private static Surd Of(Rational fraction, Rational factor, Rational radicand) => factor.IsZero ? new(fraction, 0, 0) : new(fraction, factor, radicand);

    /// <summary>The same two numbers with one radicand: sqrt(8) is 2 sqrt(2), as 8/2 is the square of 2.</summary>
    private static (Surd, Surd) SameRadicand(Surd a, Surd b)
    {
        if (a.Factor.IsZero) return (a with { Radicand = b.Radicand }, b);
        if (b.Factor.IsZero) return (a, b with { Radicand = a.Radicand });
        // sqrt(q r) = sqrt(q) sqrt(r) for q above 0. As q is a square here, it is.
        return (b.Radicand / a.Radicand).ExactSquareRoot() is { } scale
            ? (a, new(b.Fraction, b.Factor * scale, a.Radicand))
            : throw new NotReadException("two different square roots in one number cannot be stated yet: give the root as an interval");
    }
}

internal static class Length
{
    /// <summary>The bits of the numerator, or of the denominator if that is longer.</summary>
    public static long Of(Rational value) => Math.Max(value.Numerator.GetBitLength(), value.Denominator.GetBitLength());

    /// <summary>The bits of the longest one, or of the common denominator of all if that is longer.</summary>
    public static long Of(IEnumerable<Rational> values)
        => Math.Max(values.Max(Of), values.Aggregate(BigInteger.One, (all, c) => all / BigInteger.GreatestCommonDivisor(all, c.Denominator) * c.Denominator).GetBitLength());
}
