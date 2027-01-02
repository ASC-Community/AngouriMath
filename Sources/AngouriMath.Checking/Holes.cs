//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;

namespace AngouriMath.Checking;

/// <summary>Finds where a term has no value, such as a = b for x/(a - b).</summary>
/// <remarks>
/// A term has no value where one of its parts has none: s/t for t = 0, ln(t) for t &lt;= 0, and sqrt(t) for t &lt; 0. The derivative of sqrt(t) by the rules divides by it, so it has none for t = 0 either.
/// If t is p/q with polynomials p and q in x and the letters, with fractions as coefficients, this is a condition, and <see cref="Given"/> can tell whether it can hold. A product is 0 where a factor is, and a root is where the number under it is.
/// Other parts are not looked at, such as s/t with t = a + sqrt(2). So this finds holes, and does not show that there are no others. <see cref="NotRead"/> has these parts.
/// </remarks>
internal sealed class Holes
{
    /// <summary>More are not looked at.</summary>
    public const int Most = 30;

    /// <summary>A fraction p/q with more terms than this is not read.</summary>
    private const int MostTerms = 50;

    private readonly Work work;
    private readonly Dictionary<Term, (PolynomialInNames, PolynomialInNames)?> known = new(ReferenceEqualityComparer.Instance);
    private readonly List<(PolynomialInNames Polynomial, Signs Signs, bool OnlyDerivative)> all = [];
    private readonly List<(Term Term, Signs Signs)> notRead = [];

    private Holes(Work work) => this.work = work;

    /// <summary>The term has no value where the polynomial has one of the signs. Or only its derivative by the rules has none. Nothing can be concluded from it if there was too much work.</summary>
    public static IReadOnlyList<(PolynomialInNames Polynomial, Signs Signs, bool OnlyDerivative)> Of(Term term, bool withDerivative, Work work)
        => In(term, withDerivative, work).all;

    /// <summary>What <see cref="Of"/> does not look at: the term has no value where one of these has one of its signs. Together with the others these are all places where it has none.</summary>
    public static IReadOnlyList<(Term Term, Signs Signs)> NotRead(Term term, Work work) => In(term, false, work).notRead;

    private static Holes In(Term term, bool withDerivative, Work work)
    {
        var holes = new Holes(work);
        var parts = LeftOut.Parts(term).ToList();
        work.Allows(parts.Count, 0);
        foreach (var part in parts)
            switch (part)
            {
                case Term.Quotient(_, var t): holes.AddZeros(t, false); break;
                // Such as ln|t|, which is ln(sqrt(t t)). A square is not below 0 either.
                case Term.Logarithm(Term.SquareRoot(var t)): holes.AddZeros(t, false); break;
                case Term.Logarithm(Term.Product(var t, var u)) when ReferenceEquals(t, u): holes.AddZeros(t, false); break;
                case Term.Logarithm(var t): holes.Add(t, Signs.AtMostZero); break;
                case Term.SquareRoot(Term.Product(var t, var u)) when ReferenceEquals(t, u): break;
                case Term.SquareRoot(var t): holes.Add(t, Signs.Negative); break;
            }
        // These come last, as the term itself can have no value there.
        if (withDerivative) foreach (var part in parts) if (part is Term.SquareRoot(var t)) holes.AddZeros(t, true);
        return holes;
    }

    /// <summary>The term as p/q with polynomials p and q: where it has a value, that is p/q. Null if it is not read as one.</summary>
    /// <remarks>p/q can have a value where the term has none, such as a^2 for 1/(1/a^2), and 0 for 0 (1/a). So this is never written in the place of the term, see <see cref="AsPolynomial"/>.</remarks>
    public static (PolynomialInNames P, PolynomialInNames Q)? AsFraction(Term term, Work work) => new Holes(work).Read(term);

    /// <summary>A polynomial with the same value as the term for all numbers. Null if there is a part that can have no value, or one that is not made of numbers, letters, sums, products and quotients by a number that is not 0.</summary>
    public static PolynomialInNames? AsPolynomial(Term term, Work work)
    {
        var known = new Dictionary<Term, PolynomialInNames?>(ReferenceEqualityComparer.Instance);
        return Read(term) is { } p && !work.TooMuch ? p : null;

        PolynomialInNames? Read(Term term) => known.TryGetValue(term, out var before) ? before : known[term] = term switch
        {
            Term.Constant(var c) => c,
            Term.Variable(var name) => PolynomialInNames.Letter(name),
            Term.Sum(var a, var b) => Read(a) is { } p && Read(b) is { } q ? Short(work.Plus(p, q)) : null,
            Term.Product(var a, var b) => Read(a) is { } p && Read(b) is { } q ? Short(work.Times(p, q)) : null,
            Term.Quotient(var a, Term.Constant { Value: { IsZero: false } c }) => Read(a) is { } p ? 1 / c * p : null,
            _ => null
        };

        static PolynomialInNames? Short(PolynomialInNames p) => p.Terms.Count > MostTerms ? null : p;
    }

    private void AddZeros(Term term, bool onlyDerivative)
    {
        var next = new Stack<Term>([term]);
        while (next.TryPop(out var t))
            switch (t)
            {
                case Term.Product(var a, var b): next.Push(a); if (!ReferenceEquals(a, b)) next.Push(b); break;
                case Term.Quotient(var a, _): next.Push(a); break;
                case Term.SquareRoot(var a): next.Push(a); break;
                default: Add(t, Signs.Zero, onlyDerivative); break;
            }
    }

    private void Add(Term term, Signs signs, bool onlyDerivative = false)
    {
        if (Read(term) is not var (p, q))
        {
            notRead.Add((term, signs));
            return;
        }
        // p/q has the sign of p q.
        if (signs != Signs.Zero) p = work.Times(p, q);
        // 2 a - 2 b is 0 where a - b is.
        if (!p.IsZero && all.FindIndex(one => !one.Polynomial.IsZero && one.OnlyDerivative == onlyDerivative && p.Over(one.Polynomial) is { Sign: > 0 }) is >= 0 and var k) all[k] = all[k] with { Signs = all[k].Signs | signs };
        else all.Add((p, signs, onlyDerivative));
    }

    // The term as p/q. Where q is 0, it has no value. So p = 0 alone says where t is 0 or has no value, and s/t has none there.
    private (PolynomialInNames P, PolynomialInNames Q)? Read(Term term)
    {
        if (known.TryGetValue(term, out var before)) return before;
        (PolynomialInNames P, PolynomialInNames Q)? read = term switch
        {
            Term.Constant(var c) => (c, 1),
            Term.Variable(var name) => (PolynomialInNames.Letter(name), 1),
            Term.Sum(var a, var b) => Read(a) is var (p, q) && Read(b) is var (r, s) ? q.Equals(s) ? (work.Plus(p, r), q) : (work.Plus(work.Times(p, s), work.Times(r, q)), work.Times(q, s)) : null,
            // 0 times anything is 0, or has no value.
            Term.Product(var a, var b) => (Read(a), Read(b)) switch { ({ P.IsZero: true }, _) or (_, { P.IsZero: true }) => (0, 1), (var (p, q), var (r, s)) => (work.Times(p, r), work.Times(q, s)), _ => null },
            Term.Quotient(var a, var b) => Read(a) is var (p, q) && Read(b) is var (r, s) && !r.IsZero ? (work.Times(p, s), work.Times(q, r)) : null,
            _ => null
        };
        // Sums of fractions become long soon.
        return known[term] = read is var (_, under) && RootsWithLetters.Number(under) is null && read.Value.P.Terms.Count + under.Terms.Count > MostTerms ? null : read;
    }
}
