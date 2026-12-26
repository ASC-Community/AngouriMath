//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>p/q for two polynomials, where q is not the polynomial 0. For each x it has a value exactly if q(x) is not 0.</summary>
/// <remarks>
/// Nothing is cancelled: x/x has no value for x = 0, and so it is not the same as 1. The same holds for what is built from two of them: it has a value exactly
/// if both have one and there is no division by 0. So 1/(1/x) is x^2/x.
/// </remarks>
public sealed record PolynomialQuotient(Polynomial P, Polynomial Q)
{
    /// <summary>p/q + r/s = (p s + r q)/(q s), and q s is not 0 exactly if both q and s are not.</summary>
    public static PolynomialQuotient operator +(PolynomialQuotient a, PolynomialQuotient b) => new(a.P * b.Q + b.P * a.Q, a.Q * b.Q);

    /// <summary>The difference, a + (-1) b.</summary>
    public static PolynomialQuotient operator -(PolynomialQuotient a, PolynomialQuotient b) => a + new PolynomialQuotient(b.P * new Polynomial(-1), b.Q);

    /// <summary>p/q r/s = (p r)/(q s).</summary>
    public static PolynomialQuotient operator *(PolynomialQuotient a, PolynomialQuotient b) => new(a.P * b.P, a.Q * b.Q);

    /// <summary>(p/q)/(r/s) = (p s s)/(q r s). It needs that q, s and also r are not 0. If q r s is a number, p s s is divided by it.</summary>
    /// <exception cref="DivideByZeroException">r is the polynomial 0.</exception>
    public static PolynomialQuotient operator /(PolynomialQuotient a, PolynomialQuotient b)
    {
        if (b.P.IsZero) throw new DivideByZeroException();
        var (p, q) = (a.P * b.Q * b.Q, a.Q * b.P * b.Q);
        return q.Degree > 0 ? new(p, q) : new(p * new Polynomial(1 / q.At(0)), new(1));
    }

    /// <summary>Such as "(x + 1)/(x^2 - 2)" or "1/x", or only p if q is 1.</summary>
    public override string ToString()
    {
        var (p, q) = ($"{P}", $"{Q}");
        return q == "1" ? p : $"{(p.Contains(' ') ? $"({p})" : p)}/{(q.IndexOfAny([' ', '*', '/', '-']) >= 0 ? $"({q})" : q)}";
    }
}
