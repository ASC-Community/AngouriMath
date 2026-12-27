//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>The signs that a real number can have, as far as is known. One sign alone is the sign of the number.</summary>
[Flags]
public enum Signs
{
    /// <summary>None at all: the conditions exclude each other.</summary>
    None = 0,
    /// <summary>Below 0.</summary>
    Negative = 1,
    /// <summary>0.</summary>
    Zero = 2,
    /// <summary>Above 0.</summary>
    Positive = 4,
    /// <summary>Not 0.</summary>
    NotZero = Negative | Positive,
    /// <summary>At least 0.</summary>
    AtLeastZero = Zero | Positive,
    /// <summary>At most 0.</summary>
    AtMostZero = Negative | Zero,
    /// <summary>Nothing is known.</summary>
    All = Negative | Zero | Positive
}

/// <summary>What is given about the names: this polynomial in them has one of these signs.</summary>
public sealed record Condition(PolynomialInNames Polynomial, Signs Signs);

/// <summary>Finds which signs polynomials in names can have, where the names are real numbers for which all conditions hold.</summary>
internal sealed class SignsWithNames
{
    private readonly List<(PolynomialInNames Factor, Signs Signs)> given;
    private readonly List<(char Name, PolynomialInNames Value)> changes = [];
    private readonly Work work;

    /// <remarks>
    /// A condition such as a - b > 0 is used to change a name: let a stand for a - b from now on, and write a + b where a was. Then the condition is a > 0.
    /// This goes for every condition c a + d > 0 with a number c that is not 0 and with d without a. The new a is c a + d, and the old one is (a - d)/c.
    /// </remarks>
    public SignsWithNames(IEnumerable<Condition> conditions, Work work)
    {
        this.work = work;
        var all = conditions.ToList();
        for (var k = 0; k < all.Count; k++)
        {
            var g = all[k].Polynomial;
            foreach (var name in g.Letters)
            {
                var letter = PolynomialInNames.Letter(name);
                // A name that has a condition of its own is not changed again.
                if (g.Coefficient(name, 1).Over(1) is not { } c || !(g - c * letter).Equals(g.Coefficient(name, 0)) || all.Any(one => one.Polynomial.Equals(letter))) continue;
                var value = 1 / c * (letter - g.Coefficient(name, 0));
                changes.Add((name, value));
                all = [.. all.Select(one => one with { Polynomial = one.Polynomial.With(name, value, work) })];
                break;
            }
        }
        // Of a and -2a only a is kept. The longest products come first, as a b > 0 says more than what is known of a and of b.
        given = [.. all.Where(one => one.Polynomial.Letters.Any())
            .Select(one => (Factor: 1 / one.Polynomial.OneCoefficient * one.Polynomial, Signs: Times(one.Signs, Of(one.Polynomial.OneCoefficient))))
            .GroupBy(one => one.Factor, one => one.Signs, (factor, signs) => (Factor: factor, Signs: signs.Aggregate((a, b) => a & b)))
            .OrderByDescending(one => one.Factor.Terms.Keys.Max(letters => letters.Length))];
    }

    /// <summary>The signs that g can have. Each step finds signs that are possible, and g has one that all of them allow.</summary>
    public Signs Of(PolynomialInNames g) => Find(changes.Aggregate(g, (all, change) => all.With(change.Name, change.Value, work)));

    private Signs Find(PolynomialInNames g)
    {
        // Then no factor is found any more, and this would not end.
        if (work.TooMuch) return Signs.All;
        if (g.IsZero) return Signs.Zero;
        // Each polynomial of a condition, and each name, is taken out as often as it is a factor. Two equal factors are a square.
        var factors = Signs.Positive;
        foreach (var (factor, signs) in given.Concat(g.Letters.Select(name => (PolynomialInNames.Letter(name), Signs.All))))
        {
            var times = 0;
            for (; g.DividedBy(factor, work) is { } quotient; times++) g = quotient;
            if (times > 0) factors = Times(factors, times % 2 == 0 ? Square(signs) : signs);
        }
        if (g.Over(1) is { } number) return Times(factors, Of(number));
        var sum = g.Terms.Aggregate(Signs.Zero, (all, term) => Plus(all, Find(PolynomialInNames.Term(term.Key, term.Value))));
        return Times(factors, sum & BySquare(g));
    }

    /// <summary>For g = a v^2 + b v + c with a name v: 4 a g = (2 a v + b)^2 + d with d = 4 a c - b^2.</summary>
    /// <remarks>
    /// Let d be above 0. Then 4 a g is, so neither a nor g is 0, and they have the same sign.
    /// Let d be at least 0, and a not 0. Then 4 a g is at least 0, so g is 0 or has the sign of a.
    /// </remarks>
    private Signs BySquare(PolynomialInNames g)
    {
        var found = Signs.All;
        foreach (var name in g.Letters.Where(name => g.Terms.Keys.Max(letters => letters.Count(letter => letter == name)) == 2))
        {
            var (a, b, c) = (g.Coefficient(name, 2), g.Coefficient(name, 1), g.Coefficient(name, 0));
            var d = Find(work.Plus(4 * work.Times(a, c), -1 * work.Times(b, b)));
            if (d.HasFlag(Signs.Negative)) continue;
            var signs = Find(a);
            if (!d.HasFlag(Signs.Zero)) found &= signs & Signs.NotZero;
            else if (!signs.HasFlag(Signs.Zero)) found &= signs | Signs.Zero;
        }
        return found;
    }

    /// <summary>The sign of a number.</summary>
    internal static Signs Of(Rational number) => number.Sign < 0 ? Signs.Negative : number.IsZero ? Signs.Zero : Signs.Positive;

    // Each sign that is possible for a with each that is possible for b.
    internal static Signs Times(Signs a, Signs b) => Pairs(a, b, (s, t) => Of(s * t));
    private static Signs Plus(Signs a, Signs b) => Pairs(a, b, (s, t) => s * t < 0 ? Signs.All : Of(s + t));
    private static Signs Square(Signs a) => Pairs(a, a, (s, t) => s == t ? Of(s * t) : Signs.None);

    private static Signs Pairs(Signs a, Signs b, Func<int, int, Signs> both)
    {
        int[] signs = [-1, 0, 1];
        return signs.Where(s => a.HasFlag(Of(s))).SelectMany(s => signs.Where(t => b.HasFlag(Of(t))).Select(t => both(s, t))).Aggregate(Signs.None, (all, one) => all | one);
    }
}
