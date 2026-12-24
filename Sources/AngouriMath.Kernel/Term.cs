//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>A real number, written with fractions, + * /, square roots, e^x, ln x, pi, sin x and cos x.</summary>
/// <remarks>It may have no value: a division by 0, the square root of a number below 0, and ln x for x at most 0 have none.</remarks>
public abstract record Term
{
    private Term() { }

    /// <summary>A fraction.</summary>
    public sealed record Constant(Rational Value) : Term;
    /// <summary>a + b.</summary>
    public sealed record Sum(Term A, Term B) : Term;
    /// <summary>a b.</summary>
    public sealed record Product(Term A, Term B) : Term;
    /// <summary>a / b.</summary>
    public sealed record Quotient(Term A, Term B) : Term;
    /// <summary>The square root of a, at least 0.</summary>
    public sealed record SquareRoot(Term A) : Term;

    /// <summary>e^a.</summary>
    public sealed record Exponential(Term A) : Term;
    /// <summary>ln a, for a above 0.</summary>
    public sealed record Logarithm(Term A) : Term;
    /// <summary>pi.</summary>
    public sealed record CircleNumber : Term;
    /// <summary>sin a, with a in radians.</summary>
    public sealed record Sine(Term A) : Term;
    /// <summary>cos a, with a in radians.</summary>
    public sealed record Cosine(Term A) : Term;

    /// <summary>A fraction.</summary>
    public static implicit operator Term(Rational value) => new Constant(value);
    /// <summary>A whole number.</summary>
    public static implicit operator Term(int value) => new Constant(value);
    /// <summary>The sum.</summary>
    public static Term operator +(Term a, Term b) => new Sum(a, b);
    /// <summary>The difference, a + (-1) b.</summary>
    public static Term operator -(Term a, Term b) => new Sum(a, new Product(-1, b));
    /// <summary>The product.</summary>
    public static Term operator *(Term a, Term b) => new Product(a, b);
    /// <summary>The quotient.</summary>
    public static Term operator /(Term a, Term b) => new Quotient(a, b);
    /// <summary>The square root, at least 0.</summary>
    public static Term Sqrt(Term a) => new SquareRoot(a);
    /// <summary>e^a.</summary>
    public static Term Exp(Term a) => new Exponential(a);
    /// <summary>ln a, for a above 0.</summary>
    public static Term Ln(Term a) => new Logarithm(a);
    /// <summary>pi.</summary>
    public static Term Pi { get; } = new CircleNumber();
    /// <summary>sin a, with a in radians.</summary>
    public static Term Sin(Term a) => new Sine(a);
    /// <summary>cos a, with a in radians.</summary>
    public static Term Cos(Term a) => new Cosine(a);
}
