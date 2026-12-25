//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Numerics;

namespace AngouriMath.Kernel;

/// <summary>An exact fraction, always in lowest terms with a positive denominator.</summary>
public readonly record struct Rational
{
    private readonly BigInteger denominator;

    /// <summary>The numerator, which carries the sign.</summary>
    public BigInteger Numerator { get; }

    /// <summary>The denominator, at least 1. (A default value has 0 stored and is the number 0/1.)</summary>
    public BigInteger Denominator => denominator.IsZero ? BigInteger.One : denominator;

    /// <summary>The fraction numerator/denominator.</summary>
    /// <exception cref="DivideByZeroException">The denominator is 0.</exception>
    public Rational(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.IsZero) throw new DivideByZeroException();
        // The ends of enclosures have a power of 2 as denominator. Then only zeros at the end of both can be left out, which is much faster.
        if (denominator.IsPowerOfTwo && !numerator.IsZero)
        {
            var zeros = (int)BigInteger.Min(BigInteger.TrailingZeroCount(numerator), BigInteger.TrailingZeroCount(denominator));
            Numerator = numerator >> zeros;
            this.denominator = denominator >> zeros;
            return;
        }
        var common = BigInteger.GreatestCommonDivisor(numerator, denominator) * denominator.Sign;
        Numerator = numerator / common;
        this.denominator = denominator / common;
    }

    /// <summary>A whole number is a fraction.</summary>
    public static implicit operator Rational(BigInteger value) => new(value, BigInteger.One);
    /// <summary>A whole number is a fraction.</summary>
    public static implicit operator Rational(int value) => new(value, BigInteger.One);

    /// <summary>-1, 0 or 1.</summary>
    public int Sign => Numerator.Sign;
    /// <summary>Whether this is 0.</summary>
    public bool IsZero => Numerator.IsZero;

    /// <summary>The sum.</summary>
    public static Rational operator +(Rational a, Rational b) => new(a.Numerator * b.Denominator + b.Numerator * a.Denominator, a.Denominator * b.Denominator);
    /// <summary>The number with the other sign.</summary>
    public static Rational operator -(Rational a) => new(-a.Numerator, a.Denominator);
    /// <summary>The difference.</summary>
    public static Rational operator -(Rational a, Rational b) => a + -b;
    /// <summary>The product.</summary>
    public static Rational operator *(Rational a, Rational b) => new(a.Numerator * b.Numerator, a.Denominator * b.Denominator);
    /// <summary>The quotient.</summary>
    /// <exception cref="DivideByZeroException">The divisor is 0.</exception>
    public static Rational operator /(Rational a, Rational b) => new(a.Numerator * b.Denominator, a.Denominator * b.Numerator);

    /// <summary>Whether a is less than b. Both denominators are above 0, so multiplying by them keeps the order.</summary>
    public static bool operator <(Rational a, Rational b) => a.Numerator * b.Denominator < b.Numerator * a.Denominator;
    /// <summary>Whether a is greater than b.</summary>
    public static bool operator >(Rational a, Rational b) => b < a;
    /// <summary>Whether a is at most b.</summary>
    public static bool operator <=(Rational a, Rational b) => !(b < a);
    /// <summary>Whether a is at least b.</summary>
    public static bool operator >=(Rational a, Rational b) => !(a < b);

    /// <summary>Equal fractions have equal parts, because both are in lowest terms.</summary>
    public bool Equals(Rational other) => Numerator == other.Numerator && Denominator == other.Denominator;
    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Numerator, Denominator);

    /// <summary>
    /// The square root, at least 0, if it is a fraction; else null. A fraction in lowest terms is the square of a
    /// fraction exactly if its numerator and its denominator are squares of whole numbers.
    /// </summary>
    public Rational? ExactSquareRoot()
        => WholeSquareRoot(Numerator) is { } n && WholeSquareRoot(Denominator) is { } d ? new Rational(n, d) : null;

    private static BigInteger? WholeSquareRoot(BigInteger n) => n.Sign >= 0 && FloorSquareRoot(n) is var r && r * r == n ? r : null;

    /// <summary>The largest whole r with r^2 at most n, for n at least 0, by Newton's method.</summary>
    /// <remarks>
    /// Start above the root. The mean of r and n/r is never below the root, so each step rounded down is at least the wanted number. While
    /// r is above that number the step goes down, so where it does not, r is the wanted number.
    /// </remarks>
    internal static BigInteger FloorSquareRoot(BigInteger n)
    {
        if (n.IsZero) return n;
        var r = BigInteger.One << (int)((n.GetBitLength() + 1) / 2);
        while ((r + n / r) / 2 is var next && next < r) r = next;
        return r;
    }

    /// <summary>Such as "-3/4" or "5".</summary>
    public override string ToString() => Numerator.ToString(CultureInfo.InvariantCulture) + (Denominator.IsOne ? "" : "/" + Denominator.ToString(CultureInfo.InvariantCulture));
}
