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
/// Write the number as U/L, where U and L are made from whole numbers with + * and square roots only. Changing the signs of the roots in U
/// in all ways gives its conjugates. Let each of them be at most u in absolute value, and L at most l, with u and l at least 1. If there are
/// n different square roots, there are at most D = 2^n conjugates. If U is not 0, their product is a whole number that is not 0, so at least 1
/// in absolute value. Hence that of U is at least 1/u^(D - 1), and that of the number at least 1/(u^(D - 1) l).
/// </remarks>
internal sealed class ZeroBound
{
    /// <summary>A whole number b such that the term's value is 0 if it is between -2^-b and 2^-b. Null if b would be above the limit.</summary>
    /// <remarks>The term has to have a value.</remarks>
    public static int? Digits(Term term, int limit) => Digits(term, limit, out _);

    /// <summary>The same, and how many different parts the term has.</summary>
    public static int? Digits(Term term, int limit, out int parts)
    {
        var (roots, known) = (new HashSet<int>(), new Dictionary<Term, (BigInteger U, BigInteger L, int Number)?>(ReferenceEqualityComparer.Instance));
        var bounds = Parts(term, roots, limit, 0, known, []);
        parts = known.Count;
        if (bounds is not var (u, l, _) || roots.Count > 20) return null;
        var digits = ((1L << roots.Count) - 1) * u.GetBitLength() + l.GetBitLength();
        return digits <= limit ? (int)digits : null;
    }

    // A part that occurs more than once is worked out once. Equal parts get the same number, and so equal roots are counted once.
    private static (BigInteger U, BigInteger L, int Number)? Parts(Term term, HashSet<int> roots, int limit, int depth, Dictionary<Term, (BigInteger U, BigInteger L, int Number)?> known, Dictionary<(Type, Rational, int, int), int> numbers)
    {
        if (depth > 1000 || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(term, out var result)) known[term] = result = Worked(term, roots, limit, depth, known, numbers);
        return result;
    }

    /// <summary>u and l, for each way to build a term. Null if they have more binary digits than the limit.</summary>
    private static (BigInteger U, BigInteger L, int Number)? Worked(Term term, HashSet<int> roots, int limit, int depth, Dictionary<Term, (BigInteger U, BigInteger L, int Number)?> known, Dictionary<(Type, Rational, int, int), int> numbers)
    {
        (BigInteger U, BigInteger L) result;
        (Type, Rational, int, int) written;
        switch (term)
        {
            case Term.Constant(var value): (result, written) = ((BigInteger.Abs(value.Numerator), value.Denominator), (typeof(Term.Constant), value, 0, 0)); break;
            // U1/L1 + U2/L2 = (U1 L2 + U2 L1)/(L1 L2)
            case Term.Sum(var a, var b):
                if (Both(a, b) is not var (p, q)) return null;
                (result, written) = ((p.U * q.L + q.U * p.L, p.L * q.L), (typeof(Term.Sum), 0, p.Number, q.Number));
                break;
            case Term.Product(var a, var b):
                if (Both(a, b) is not var (r, s)) return null;
                (result, written) = ((r.U * s.U, r.L * s.L), (typeof(Term.Product), 0, r.Number, s.Number));
                break;
            // (U1/L1)/(U2/L2) = (U1 L2)/(L1 U2)
            case Term.Quotient(var a, var b):
                if (Both(a, b) is not var (v, w)) return null;
                (result, written) = ((v.U * w.L, v.L * w.U), (typeof(Term.Quotient), 0, v.Number, w.Number));
                break;
            // The root of U/L is, but for signs, the root of U L over L, and also U over the root of U L. Take the one with smaller parts.
            // If the root is 0, the second is 0/0. Then U = 0 and L = 1 describe it, and u and l are at least that. So the bound still holds.
            case Term.SquareRoot(var a):
                if (Parts(a, roots, limit, depth + 1, known, numbers) is not var (x, y, under)) return null;
                roots.Add(under);
                (result, written) = (x >= y ? (RootAbove(x * y), y) : (x, RootAbove(x * y)), (typeof(Term.SquareRoot), 0, under, 0));
                break;
            // There is no such bound for these.
            case Term.Exponential or Term.Logarithm or Term.CircleNumber or Term.Sine or Term.Cosine: return null;
            default: throw new InvalidOperationException($"A term of an unknown kind: {term}.");
        }
        result = (BigInteger.Max(result.U, 1), BigInteger.Max(result.L, 1));
        if (!numbers.TryGetValue(written, out var number)) numbers[written] = number = numbers.Count;
        return result.U.GetBitLength() <= limit && result.L.GetBitLength() <= limit ? (result.U, result.L, number) : null;

        ((BigInteger U, BigInteger L, int Number), (BigInteger U, BigInteger L, int Number))? Both(Term a, Term b)
            => Parts(a, roots, limit, depth + 1, known, numbers) is { } first && Parts(b, roots, limit, depth + 1, known, numbers) is { } second ? (first, second) : null;
    }

    private static BigInteger RootAbove(BigInteger n) => Rational.FloorSquareRoot(n) + 1;
}
