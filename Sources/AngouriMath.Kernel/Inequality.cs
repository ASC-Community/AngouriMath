//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>A real number: the one root of a polynomial in an interval. Without a polynomial, it is the one x in the interval for which the two sides of an inequality are equal or one of them has no value.</summary>
/// <remarks>If the two sides are equal wherever both have a value, it is the one x for which one has none.</remarks>
/// <param name="Of">The polynomial, with simple roots.</param>
/// <param name="Place">The interval.</param>
/// <param name="Name">What the reader sees.</param>
public sealed record End(Polynomial? Of, Interval Place, string Name)
{
    /// <summary>c + sqrt(r) and c - sqrt(r), for r at least 0, are the roots of (x - c)^2 - r. One lies above c, by less than r + 1, and the other one as far below. A fraction c is the root of x - c.</summary>
    public static End At(QuadraticNumber x)
    {
        var (c, r) = (x.Center, x.Radicand);
        if (r.Sign < 0) throw new ArgumentException("The number has to be real.");
        return r.IsZero ? new(new(-c, 1), new(c - 1, c + 1), $"{x}") : new(new(c * c - r, -2 * c, 1), x.HasMinus ? new(c - r - 1, c) : new(c, c + r + 1), $"{x}");
    }
}

/// <summary>All real numbers between two ends, with the ends that are said to be in it. No end is infinity, or -infinity.</summary>
public sealed record Piece(End? From, bool HasFrom, End? To, bool HasTo);

/// <summary>Checks an inequality of two quotients of polynomials for every real x, and a claimed set of all its solutions.</summary>
/// <remarks>
/// Theorem. Let f = left - right = p/q, and let h be a polynomial that is not 0 and is 0 at each root of p and of q, except that p may be the polynomial 0. Let h have k different real roots,
/// and let s0 &lt; s1 &lt; ... &lt; sk be numbers at which h has values that are not 0, each with another sign than the one before.
/// Then there is exactly one root of h between each two neighbours, and there are no others. Between two neighbouring roots, below the first one and above the last one,
/// f has a value at each x and keeps its sign, or is 0 at each x.
/// Proof. h is continuous, so it has a root between two neighbours. These are k roots, and there are no more. Where h has no root, q is not 0, and p is not 0 either
/// or is the polynomial 0. A continuous function without a root keeps its sign.
///
/// So the line falls into 2k + 1 parts: numbers next to s0, the first root, numbers next to s1, and so on. If h is also 0 at each end of the claimed pieces, each part is in
/// the set as a whole or not at all, and one look at each part decides the claim.
/// </remarks>
public static class Inequality
{
    /// <summary>Whether left - right has one of these signs for every real x for which both sides have a value.</summary>
    public static Finding HoldsForEveryX(PolynomialQuotient left, PolynomialQuotient right, Sign[] signs) => Check(left - right, signs, null);

    /// <summary>Whether the real x for which both sides have a value and left - right has one of these signs are exactly the numbers in the pieces.</summary>
    public static Finding HasSolutions(PolynomialQuotient left, PolynomialQuotient right, Sign[] signs, IReadOnlyList<Piece> pieces) => Check(left - right, signs, pieces);

    private static Finding Check(PolynomialQuotient f, Sign[] signs, IReadOnlyList<Piece>? pieces)
    {
        var tooLong = new Finding.Unknown("checking this would take too long: the degree is too high for numbers of this length");
        var work = new Work(2_000_000);
        if (IsTooLong(f.Q) || !f.P.IsZero && IsTooLong(f.P)) return tooLong;
        // The roots of q, and those of p q.
        var poles = f.Q.WithSimpleRoots();
        var zeros = f.P.IsZero ? poles : poles * f.P.WithSimpleRoots();
        if (IsTooLong(zeros)) return tooLong;
        var h = zeros = zeros.WithSimpleRoots();
        var ends = (pieces ?? []).SelectMany(piece => new[] { piece.From, piece.To }).OfType<End>().Distinct().ToList();
        foreach (var end in ends)
        {
            if (end.Of is not { } its || h.Remainder(its).IsZero) continue;
            h *= its;
            if (IsTooLong(h)) return tooLong;
        }
        var tooClose = new Finding.Unknown("the points where a sign can change are too close to each other to be told apart in a short time");
        if (Separation.Of(h) is not { } s) return tooClose;
        if (s.Concat(ends.SelectMany(end => new[] { end.Place.From, end.Place.To })).Any(IsLong)) return tooLong;
        if (!Separates(s, h)) return tooClose;

        // The parts have the numbers 0 to 2k. Part 2i has s[i] in it, and part 2i - 1 is the root of h between s[i - 1] and s[i].
        var place = new Dictionary<End, int>();
        var limits = f.P.IsZero ? "one side has no value" : "the two sides are equal or one has no value";
        foreach (var end in ends)
        {
            var parts = Enumerable.Range(1, s.Count - 1).Where(i => IsIn(end, s[i - 1], s[i])).Select(i => 2 * i - 1).ToList();
            if (parts is not [var only]) return new Finding.Unknown($"{end.Name} as an end has to hold exactly one x for which {limits}, and it holds {parts.Count}");
            place[end] = only;
        }
        foreach (var piece in pieces ?? [])
            if (From(piece) > To(piece) || From(piece) == To(piece) && !(piece.HasFrom && piece.HasTo)) return new Finding.Unknown($"{piece.From?.Name} is not below {piece.To?.Name}");

        // Parts with a fraction in them come first, as an example is easier to read then.
        foreach (var part in Enumerable.Range(0, 2 * s.Count - 1).OrderBy(part => part % 2))
        {
            var sign = SignOn(part);
            var isIn = pieces?.Any(piece => From(piece) < part && part < To(piece) || piece.HasFrom && From(piece) == part || piece.HasTo && To(piece) == part);
            // Without a set, the claim is that all x with a value are solutions.
            if (isIn is null ? sign is not { } value || signs.Contains(value) : isIn == (sign is { } its && signs.Contains(its))) continue;
            var what = sign switch { null => "a side has no value", Sign.Zero => "the two sides are equal", Sign.Positive => "the left side is larger", _ => "the right side is larger" };
            return new Finding.Refuted($"for {Example(part)} {what}{isIn switch { null => "", true => ", and this x is in the set", false => ", and this x is not in the set" }}");
        }
        return new Finding.Proved();

        // Counting roots, and finding a common divisor, takes about the square of the degree in products, of numbers that are up to twice the degree times as long. The limit is two or three seconds.
        bool IsTooLong(Polynomial p) => !work.Allows(5.0 * p.Degree * p.Degree, 2.0 * p.Degree * Work.Length(p));
        // Each of these numbers is put into some polynomials, for some times.
        bool IsLong(Rational x) => !work.Allows(10.0 * h.Degree, h.Degree * Work.Length([x]) + Work.Length(h));

        int From(Piece piece) => piece.From is { } end ? place[end] : -1;
        int To(Piece piece) => piece.To is { } end ? place[end] : 2 * s.Count - 1;

        // The sign of f on a part, or null if it has no value there.
        Sign? SignOn(int part)
        {
            var i = (part + 1) / 2;
            if (part % 2 == 1)
            {
                if (HasRoot(poles, s[i - 1], s[i])) return null;
                // It is a root of p q and not one of q.
                if (HasRoot(zeros, s[i - 1], s[i])) return Sign.Zero;
                // It is only an end of a piece. Then the sign is the same as at s[i].
            }
            return (f.P.At(s[i]).Sign * f.Q.At(s[i]).Sign) switch { > 0 => Sign.Positive, < 0 => Sign.Negative, _ => Sign.Zero };
        }

        // Whether the end is between a and b, which are neighbours in s. Its polynomial has at most one root there, and that is a simple one. If that is an end of the place, it is not in the place.
        bool IsIn(End end, Rational a, Rational b)
        {
            var (from, to) = (Larger(a, end.Place.From), -Larger(-b, -end.Place.To));
            return (to - from).Sign > 0 && HasRoot(end.Of ?? zeros, from, to);
        }

        string Example(int part)
        {
            if (part % 2 == 0) return $"x = {s[part / 2]}";
            if (ends.Find(end => place[end] == part && end.Of is not null) is { } end) return $"x = {end.Name}";
            var (a, b) = (s[part / 2], s[part / 2 + 1]);
            var (from, to) = Separation.Near(a, b, zeros);
            if (from == to && zeros.At(from).IsZero && new Interval(a, b).Contains(from)) return $"x = {from}";
            (from, to) = (Larger(a, from), -Larger(-b, -to));
            return $"one x in {((to - from).Sign > 0 && HasRoot(zeros, from, to) ? new Interval(from, to) : new Interval(a, b))}";
        }
    }

    // For a polynomial with at most one root from a to b, that is a simple one: between a and b it changes its sign there. If it is a or b, there is none between them.
    private static bool HasRoot(Polynomial p, Rational a, Rational b) => p.At(a).Sign * p.At(b).Sign < 0;

    // The hypotheses of the theorem about s. That h is not 0 at s0 follows, as h has another sign at s1, or no root.
    internal static bool Separates(IReadOnlyList<Rational> s, Polynomial h)
        => s.Count == h.CountDifferentRealRoots() + 1 && s.Zip(s.Skip(1)).All(two => (two.Second - two.First).Sign > 0 && HasRoot(h, two.First, two.Second));

    private static Rational Larger(Rational a, Rational b) => (a - b).Sign > 0 ? a : b;
}
