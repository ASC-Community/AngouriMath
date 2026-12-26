//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>Checks the claim that f has no integral from a to b, because it has a pole there.</summary>
public static class IntegralWithPole
{
    /// <summary>Whether f has no integral from a to b, also no improper one, as |f| is at least k/|x - c| near c for some k above 0, wherever f has a value.</summary>
    /// <remarks>
    /// The integral is that of <see cref="DefiniteIntegral"/>: f has a value for all x from a to b but finitely many. These and the ends cut the line into pieces, and for each piece the integral from u to v
    /// has a limit if u goes to one end and v to the other. If any of this is not so, there is no integral.
    /// Theorem. Let c be from a to b, and a not b. Let f = p/q and q not 0 wherever f has a value. Let p_1, p_2, ... be the derivatives of p by the rules, and q_1, q_2, ... those of q.
    /// For some n of at least 0, let p, ..., p_n and q, ..., q_(n + 1) have a value for x = c. Let q, ..., q_n be 0 there, and p_n not. Then f has no integral from a to b.
    /// Proof. By <see cref="Derivative"/>, q has n + 1 derivatives at c, and all but the last are 0. So by Taylor's theorem |q(x)| is at most M |x - c|^(n + 1) near c, for some M above 0.
    /// In the same way p has n derivatives at c. They, or p itself, are not all 0. So |p(x)| is at least m |x - c|^n near c, for some m above 0. (For n = 0 this is only that p is continuous.)
    /// So |f(x)| is at least k/|x - c| with k = m/M, for each x near c for which f has a value.
    /// If f has no value for infinitely many x, there is no integral. If not, f has a value for each x from c to some d, but not for c, as q is 0 there. So c is the end of a piece.
    /// Between c and d f is continuous and not 0, so it keeps its sign. The integral from u to d is at least k ln(|d - c|/|u - c|) in size. If u goes to c, this has no limit.
    /// </remarks>
    /// <param name="f">The term with x in it.</param><param name="from">The start, a.</param><param name="to">The end, b.</param><param name="c">The pole, without x.</param>
    public static Finding HasNoIntegral(Term f, IntegralEnd from, IntegralEnd to, Term c)
    {
        const int MostParts = 1000, MostWork = 50_000;
        // Any number beyond c can stand for infinity: c is the end of a piece all the same, and that is all that the proof needs.
        var (a, b) = (from.Number ?? c + from.Infinite, to.Number ?? c + to.Infinite);
        // The product is at least 0 exactly if c is between a and b, or one of them.
        if (Decide.SignOf(b - a) is not (Sign.Positive or Sign.Negative) || Decide.SignOf((c - a) * (b - c)) is not (Sign.Positive or Sign.Zero))
            return new Finding.Unknown("it is not shown that the pole is from a to b, and that a and b differ");
        if (AsQuotient(f, new(ReferenceEqualityComparer.Instance)) is not var (p, q)) return new Finding.Unknown("f is nested too deeply");
        var (pole, derivatives, work) = (Enclosure.Of(c, 1024), new Dictionary<Term, Term?>(ReferenceEqualityComparer.Instance), 0);
        while (derivatives.Count <= MostParts)
        {
            if (!IsZero(q)) return new Finding.Unknown($"f is read as p/q, and it is not shown that q is 0 at the pole{(derivatives.Count == 0 ? "" : " to a higher order than p")}");
            if (Derivative.Of(q, derivatives) is not { } slope || At(slope) is null || At(p) is not { } value) return new Finding.Unknown("f is read as p/q, and it is not shown that p and the derivative of q have a value at the pole");
            if (value.Low.Sign * value.High.Sign > 0) return new Finding.Proved();
            if (Derivative.Of(p, derivatives) is not { } next) break;
            (p, q) = (next, slope);
        }
        return new Finding.Unknown("f is read as p/q, and both are 0 to a high order at the pole, or have too many parts");

        // The value for x = c.
        Enclosure? At(Term t) => Enclosure.Of(t, 1024, pole);

        // The algebra can take a second. So it is asked only if it is needed, and not after too much work.
        bool IsZero(Term t)
        {
            if (work > MostWork || At(t) is not { } y || y.Low.Sign * y.High.Sign > 0) return false;
            var number = t.At(c, out var steps, MostWork);
            work += steps;
            return (work <= MostWork || number is Term.Constant) && Decide.SignOf(number) == Sign.Zero;
        }
    }

    /// <summary>Terms p and q without a quotient, but for those inside of a function. Wherever f has a value, p and q have one, q is not 0, and f = p/q. Null if f is nested too deeply.</summary>
    private static (Term P, Term Q)? AsQuotient(Term f, Dictionary<Term, (Term, Term)?> known)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(f, out var result)) known[f] = result = f switch
        {
            Term.Sum(var a, var b) => AsQuotient(a, known) is var (p, q) && AsQuotient(b, known) is var (r, s) ? (Times(p, s) + Times(r, q), Times(q, s)) : null,
            Term.Product(var a, var b) => AsQuotient(a, known) is var (p, q) && AsQuotient(b, known) is var (r, s) ? (Times(p, r), Times(q, s)) : null,
            Term.Quotient(var a, var b) => AsQuotient(a, known) is var (p, q) && AsQuotient(b, known) is var (r, s) ? (Times(p, s), Times(q, r)) : null,
            _ => (f, 1)
        };
        return result;

        static Term Times(Term a, Term b) => a is Term.Constant { Value: var x } && x == 1 ? b : b is Term.Constant { Value: var y } && y == 1 ? a : a * b;
    }
}
