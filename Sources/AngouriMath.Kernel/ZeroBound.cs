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
        var all = new ZeroBound(limit);
        var bounds = all.Of(term, 0);
        parts = all.known.Count;
        if (bounds is not var (u, l, _) || all.roots.Count > 20) return null;
        var bits = ((1L << all.roots.Count) - 1) * u.GetBitLength() + l.GetBitLength();
        return bits <= limit ? (int)bits : null;
    }

    /// <summary>u and l of a part, and its number: equal parts have the same number.</summary>
    private readonly record struct Bounds(BigInteger U, BigInteger L, int Number);

    private readonly int limit;
    private readonly Dictionary<Term, Bounds?> known = new(ReferenceEqualityComparer.Instance);
    // How a part is written: what it is, its value if it is a fraction, and the numbers of its own parts.
    private readonly Dictionary<(Type, Rational, int, int), int> numbers = [];
    // The numbers of the parts under a root. So equal roots are counted once.
    private readonly HashSet<int> roots = [];

    private ZeroBound(int limit) => this.limit = limit;

    // A part that occurs more than once is worked out once.
    private Bounds? Of(Term term, int depth)
    {
        if (depth > 1000 || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(term, out var result)) known[term] = result = Compute(term, depth);
        return result;
    }

    private Bounds? Compute(Term term, int depth)
    {
        switch (term)
        {
            case Term.Constant(var value): return Result(BigInteger.Abs(value.Numerator), value.Denominator, value);
            // U1/L1 + U2/L2 = (U1 L2 + U2 L1)/(L1 L2)
            case Term.Sum(var a, var b): return Of(a, depth + 1) is { } p && Of(b, depth + 1) is { } q ? Result(p.U * q.L + q.U * p.L, p.L * q.L, 0, p.Number, q.Number) : null;
            case Term.Product(var a, var b): return Of(a, depth + 1) is { } r && Of(b, depth + 1) is { } s ? Result(r.U * s.U, r.L * s.L, 0, r.Number, s.Number) : null;
            // (U1/L1)/(U2/L2) = (U1 L2)/(L1 U2)
            case Term.Quotient(var a, var b): return Of(a, depth + 1) is { } v && Of(b, depth + 1) is { } w ? Result(v.U * w.L, v.L * w.U, 0, v.Number, w.Number) : null;
            // The root of U/L is, but for signs, the root of U L over L, and also U over the root of U L. Take the one with smaller parts.
            // If the root is 0, the second is 0/0. Then U = 0 and L = 1 describe it, and u and l are at least that. So the bound still holds.
            case Term.SquareRoot(var a):
                if (Of(a, depth + 1) is not var (x, y, under)) return null;
                roots.Add(under);
                return x >= y ? Result(RootAbove(x * y), y, 0, under) : Result(x, RootAbove(x * y), 0, under);
            // There is no such bound for these.
            case Term.Variable or Term.Exponential or Term.Logarithm or Term.CircleNumber or Term.Sine or Term.Cosine or Term.Arctangent: return null;
            default: throw new InvalidOperationException($"A term of an unknown kind: {term}.");
        }

        // Null if u or l has more bits than the limit.
        Bounds? Result(BigInteger u, BigInteger l, Rational value, int first = 0, int second = 0)
        {
            var written = (term.GetType(), value, first, second);
            if (!numbers.TryGetValue(written, out var number)) numbers[written] = number = numbers.Count;
            return u.GetBitLength() <= limit && l.GetBitLength() <= limit ? new(BigInteger.Max(u, 1), BigInteger.Max(l, 1), number) : null;
        }
    }

    private static BigInteger RootAbove(BigInteger n) => Rational.FloorSquareRoot(n) + 1;
}
