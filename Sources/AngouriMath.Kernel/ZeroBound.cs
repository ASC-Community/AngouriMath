//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>How close to 0 a number can be without being 0.</summary>
/// <remarks>
/// Theorem (Burnikel, Funke, Mehlhorn, Schirra and Schmitt, "A separation bound for real algebraic expressions", 2001).
/// Write the number as U/L, where U and L are made from whole numbers with + * and square roots only. Let all conjugates of U be at
/// most u in size and let L be at most l, with u and l at least 1. If there are n different square roots, then U has at most
/// D = 2^n conjugates. If U is not 0, the product of its conjugates is a whole number that is not 0, so at least 1 in size. Hence U is
/// at least 1/u^(D - 1) in size, and the number at least 1/(u^(D - 1) l).
/// </remarks>
internal static class ZeroBound
{
    /// <summary>A whole number b such that the term's value is 0 if it is less than 2^-b in size. Null if b would be above the limit.</summary>
    /// <remarks>The term has to have a value.</remarks>
    public static int? Digits(Term term, int limit)
    {
        var roots = new HashSet<Term>();
        if (Parts(term, roots, limit, 0, new(ReferenceEqualityComparer.Instance)) is not var (u, l) || roots.Count > 20) return null;
        var digits = ((1L << roots.Count) - 1) * u.GetBitLength() + l.GetBitLength();
        return digits <= limit ? (int)digits : null;
    }

    // A part that occurs more than once is worked out once.
    private static (BigInteger U, BigInteger L)? Parts(Term term, HashSet<Term> roots, int limit, int depth, Dictionary<Term, (BigInteger U, BigInteger L)?> known)
    {
        if (depth > 1000 || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(term, out var result)) known[term] = result = Worked(term, roots, limit, depth, known);
        return result;
    }

    /// <summary>u and l, for each way to build a term. Null if they have more binary digits than the limit.</summary>
    private static (BigInteger U, BigInteger L)? Worked(Term term, HashSet<Term> roots, int limit, int depth, Dictionary<Term, (BigInteger U, BigInteger L)?> known)
    {
        (BigInteger U, BigInteger L) result;
        switch (term)
        {
            case Term.Constant(var value): result = (BigInteger.Abs(value.Numerator), value.Denominator); break;
            // U1/L1 + U2/L2 = (U1 L2 + U2 L1)/(L1 L2)
            case Term.Sum(var a, var b):
                if (Both(a, b) is not var (p, q)) return null;
                result = (p.U * q.L + q.U * p.L, p.L * q.L);
                break;
            case Term.Product(var a, var b):
                if (Both(a, b) is not var (r, s)) return null;
                result = (r.U * s.U, r.L * s.L);
                break;
            // (U1/L1)/(U2/L2) = (U1 L2)/(L1 U2)
            case Term.Quotient(var a, var b):
                if (Both(a, b) is not var (v, w)) return null;
                result = (v.U * w.L, v.L * w.U);
                break;
            // The root of U/L is, but for signs, the root of U L over L, and also U over the root of U L. Take the one with smaller parts.
            // (Where a root is 0, the second is 0/0. Then take 0/1 for that root: all rules rise with u and l, so the bound found here is still one.)
            case Term.SquareRoot(var a):
                if (Parts(a, roots, limit, depth + 1, known) is not var (x, y)) return null;
                // Only now, as this goes through all of the term, and it is known not to be nested too deeply.
                roots.Add(term);
                result = x >= y ? (RootAbove(x * y), y) : (x, RootAbove(x * y));
                break;
            // There is no such bound for these.
            case Term.Exponential or Term.Logarithm or Term.CircleNumber or Term.Sine or Term.Cosine: return null;
            default: throw new InvalidOperationException($"A term of an unknown kind: {term}.");
        }
        result = (BigInteger.Max(result.U, 1), BigInteger.Max(result.L, 1));
        return result.U.GetBitLength() <= limit && result.L.GetBitLength() <= limit ? result : null;

        ((BigInteger U, BigInteger L), (BigInteger U, BigInteger L))? Both(Term a, Term b)
            => Parts(a, roots, limit, depth + 1, known) is { } first && Parts(b, roots, limit, depth + 1, known) is { } second ? (first, second) : null;
    }

    private static BigInteger RootAbove(BigInteger n) => Rational.FloorSquareRoot(n) + 1;
}
