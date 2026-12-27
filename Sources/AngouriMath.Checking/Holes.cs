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
/// If t is a polynomial in x and the letters, this is a condition, and <see cref="Given"/> can tell whether it can hold. A product is 0 where a factor is, and a root is where the number under it is.
/// Other parts are not looked at, such as s/t with t = 2 x + sqrt(a). So this finds holes, and does not show that there are no others.
/// </remarks>
internal sealed class Holes
{
    /// <summary>More are not looked at.</summary>
    public const int Most = 30;

    private readonly Work work = new(1_000_000);
    private readonly Dictionary<Term, PolynomialInNames?> known = new(ReferenceEqualityComparer.Instance);
    private readonly List<(PolynomialInNames Polynomial, Signs Signs, bool OnlyDerivative)> all = [];

    private Holes() { }

    /// <summary>The term has no value where the polynomial has one of the signs. Or only its derivative by the rules has none. Null if this is too much work.</summary>
    public static IReadOnlyList<(PolynomialInNames Polynomial, Signs Signs, bool OnlyDerivative)>? Of(Term term, bool withDerivative)
    {
        var holes = new Holes();
        var parts = LeftOut.Parts(term).ToList();
        foreach (var part in parts)
            switch (part)
            {
                case Term.Quotient(_, var t): holes.AddZeros(t, false); break;
                // Such as ln|t|, which is ln(sqrt(t t)).
                case Term.Logarithm(Term.SquareRoot(var t)): holes.AddZeros(t, false); break;
                case Term.Logarithm(var t): holes.Add(t, Signs.AtMostZero); break;
                case Term.SquareRoot(Term.Product(var t, var u)) when ReferenceEquals(t, u): break;
                case Term.SquareRoot(var t): holes.Add(t, Signs.Negative); break;
            }
        // These come last, as the term itself can have no value there.
        if (withDerivative) foreach (var part in parts) if (part is Term.SquareRoot(var t)) holes.AddZeros(t, true);
        return holes.work.TooMuch ? null : holes.all;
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
        if (Read(term) is not { } p) return;
        // 2 a - 2 b is 0 where a - b is.
        if (!p.IsZero && all.FindIndex(one => !one.Polynomial.IsZero && one.OnlyDerivative == onlyDerivative && p.Over(one.Polynomial) is { Sign: > 0 }) is >= 0 and var k) all[k] = all[k] with { Signs = all[k].Signs | signs };
        else all.Add((p, signs, onlyDerivative));
    }

    private PolynomialInNames? Read(Term term)
    {
        if (known.TryGetValue(term, out var before)) return before;
        return known[term] = term switch
        {
            Term.Constant(var c) => c,
            Term.Variable(var name) => PolynomialInNames.Letter(name),
            Term.Sum(var a, var b) => Read(a) is { } p && Read(b) is { } q ? work.Plus(p, q) : null,
            // 0 times anything is 0, or has no value.
            Term.Product(var a, var b) => (Read(a), Read(b)) switch { ({ IsZero: true }, _) or (_, { IsZero: true }) => 0, ({ } p, { } q) => work.Times(p, q), _ => null },
            Term.Quotient(var a, Term.Constant(var c)) when !c.IsZero => Read(a) is { } p ? work.Times(1 / c, p) : null,
            _ => null
        };
    }
}
