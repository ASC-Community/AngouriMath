//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>The number (center + factor sqrt(radicand/under))/below, where all five are polynomials in names, without x.</summary>
/// <remarks>sqrt is the usual square root. It has no value where a polynomial below a line is 0.</remarks>
public sealed record RootWithNames(PolynomialInNames Center, PolynomialInNames Factor, PolynomialInNames Radicand, PolynomialInNames Under, PolynomialInNames Below)
{
    /// <summary>above/below, without a square root.</summary>
    public RootWithNames(PolynomialInNames above, PolynomialInNames below) : this(above, 0, 0, 1, below) { }

    /// <summary>The five polynomials.</summary>
    public IEnumerable<PolynomialInNames> Parts => [Center, Factor, Radicand, Under, Below];

    internal bool HasSquareRoot => !Factor.IsZero && !Radicand.IsZero;

    /// <summary>The same number, in a way that is equal for (2a)/(2b) and a/b.</summary>
    internal RootWithNames WithoutFactors()
    {
        var (q, t) = (1 / Below.OneCoefficient, 1 / Under.OneCoefficient);
        return new(q * Center, q * Factor, t * Radicand, t * Under, q * Below);
    }

    /// <summary>Whether the other is this one with the opposite sign before the square root.</summary>
    internal bool IsPartnerOf(RootWithNames other, Work work)
        => (work.Times(Radicand, other.Under) - work.Times(other.Radicand, Under)).IsZero
           && (work.Times(Center, other.Below) - work.Times(other.Center, Below)).IsZero
           && (work.Times(Factor, other.Below) + work.Times(other.Factor, Below)).IsZero;

    /// <summary>A polynomial in x that is 0 at this number and, if it has a square root, at its partner, and nowhere else.</summary>
    internal PolynomialInNames Equation(Work work)
    {
        var line = Below * PolynomialInNames.Letter(PolynomialInNames.X) - Center;
        return HasSquareRoot ? work.Times(work.Times(line, line), Under) - work.Times(work.Times(Factor, Factor), Radicand) : line;
    }

    /// <summary>The number where the names are numbers, and null where it has no value.</summary>
    internal QuadraticNumber? At(Func<PolynomialInNames, Rational> value)
    {
        if (value(Under).IsZero || value(Below).IsZero) return null;
        var (c, d, r) = (value(Center) / value(Below), value(Factor) / value(Below), value(Radicand) / value(Under));
        return d.Sign < 0 ? QuadraticNumber.Minus(c, d * d * r) : QuadraticNumber.Plus(c, d * d * r);
    }

    /// <summary>Such as "(-b + sqrt(b^2 - 4*a*c))/(2*a)".</summary>
    public override string ToString()
    {
        var (text, root) = (Center.IsZero && !Factor.IsZero ? "" : $"{Center}", $"sqrt({(Under.Over(1) == 1 ? Radicand : $"{InBrackets(Radicand)}/{InBrackets(Under)}")})");
        if (Factor.Over(1) is not { } number) text += $"{(text == "" ? "" : " + ")}{InBrackets(Factor)}*{root}";
        else if (!number.IsZero) text += (text, number.Sign) switch { ("", < 0) => "-", ("", _) => "", (_, < 0) => " - ", _ => " + " } + (number * number == 1 ? "" : $"{(number.Sign < 0 ? -number : number)}*") + root;
        return Below.Over(1) == 1 ? text : $"{(Center.Terms.Count + Factor.Terms.Count > 1 ? $"({text})" : text)}/{InBrackets(Below)}";
    }

    private static string InBrackets(PolynomialInNames p) => $"{p}".All(char.IsAsciiLetterOrDigit) ? $"{p}" : $"({p})";
}

/// <summary>Checks a claimed solution set of p(x) = 0 where p has names in its coefficients.</summary>
public static class RootSetWithNames
{
    private const int MostExamples = 250;

    // In microseconds, once for the proof and once for the examples.
    private const double MostWork = 2_000_000;

    /// <summary>
    /// Whether the claimed numbers are roots of p, and all of them, for all complex values of the names for which no polynomial in
    /// <paramref name="notZero"/> is 0. For some values two of the numbers may be equal: they are a set.
    /// </summary>
    /// <remarks>
    /// Theorem. Each claimed number is the root of a polynomial q x - n, or it is one of the two roots of (q x - n)^2 t - m^2 r, and then
    /// both are claimed. Let f1, ..., fk be these polynomials, and l and l1, ..., lk the highest coefficients of p and of them. Let whole
    /// numbers m1, ..., mk of at least 1 exist with
    ///     l f1^m1 ... fk^mk = p l1^m1 ... lk^mk.
    /// Then where l and all q and t are not 0, the claim is true: l1, ..., lk are not 0 there, so p is 0 exactly where one of the fi is.
    ///
    /// A claim is refuted by numbers for the names for which <see cref="RootSet"/> refutes it, or one of the claimed numbers has no value.
    /// </remarks>
    /// <exception cref="ArgumentException">x is in a claimed number or in a condition, or a condition is that 0 is not 0. All other conditions are true together for some values.</exception>
    public static Finding Check(PolynomialInNames p, IReadOnlyCollection<PolynomialInNames> notZero, IReadOnlyCollection<RootWithNames> claimed)
    {
        var names = claimed.SelectMany(root => root.Parts).Concat(notZero).SelectMany(part => part.Letters).ToHashSet();
        if (names.Contains(PolynomialInNames.X)) throw new ArgumentException("The roots and the conditions may not depend on x.");
        if (notZero.Any(g => g.IsZero)) throw new ArgumentException("A condition is that 0 is not 0, so nothing is claimed.");
        var different = claimed.DistinctBy(root => root.WithoutFactors()).ToList();
        var (proof, search) = (new Work(MostWork), new Work(MostWork));
        // With too much work some products are 0 that are not. So this is asked last.
        if (IsProved(p, notZero, different, proof) && !proof.TooMuch) return new Finding.Proved();
        if (WhyNot(p, notZero, different, [.. names.Union(p.Letters).Where(letter => letter != PolynomialInNames.X).Order()], search) is { } reason) return new Finding.Refuted(reason);
        return new Finding.Unknown(proof.TooMuch || search.TooMuch
            ? "the work was stopped before a proof was found, or numbers for the names that show it to be false"
            : "no proof was found, and no numbers for the names that show it to be false");
    }

    private static bool IsProved(PolynomialInNames p, IReadOnlyCollection<PolynomialInNames> notZero, IReadOnlyCollection<RootWithNames> claimed, Work work)
    {
        var onALine = new Values(letter => new(letter * letter, letter), work);
        foreach (var g in claimed.SelectMany(root => new[] { root.Below, root.Under }).Append(p.HighestCoefficient()).DistinctBy(g => g * (1 / g.OneCoefficient)))
            if (!IsNotZero(g, notZero, onALine, work)) return false;
        if (!claimed.All(root => !root.HasSquareRoot || claimed.Any(other => root.IsPartnerOf(other, work)))) return false;

        // Two polynomials that differ by a factor that is not 0 have the same roots, and one of them is enough.
        var different = new List<PolynomialInNames>();
        foreach (var f in claimed.Select(root => root.Equation(work)))
            if (!different.Any(g => (work.Times(f, g.HighestCoefficient()) - work.Times(g, f.HighestCoefficient())).IsZero)) different.Add(f);

        var withNumbers = new Values(letter => letter == PolynomialInNames.X ? new(0, 1) : new(letter * letter), work);
        if (HowOften(different, 1, p, withNumbers, work) is not { } more) return false;
        var (left, right) = (p.HighestCoefficient(), p);
        foreach (var f in different.Concat(Repeated(different, more))) (left, right) = (work.Times(left, f), work.Times(right, f.HighestCoefficient()));
        return (left - right).IsZero;
    }

    /// <summary>Whether g is a number that is not 0 times a product of conditions.</summary>
    private static bool IsNotZero(PolynomialInNames g, IReadOnlyCollection<PolynomialInNames> notZero, Values onALine, Work work)
        => HowOften(notZero, 0, g, onALine, work) is { } times
           && Repeated(notZero, times).Aggregate((PolynomialInNames)1, work.Times) is { IsZero: false } product && g.Over(product) is { IsZero: false };

    private static IEnumerable<PolynomialInNames> Repeated(IEnumerable<PolynomialInNames> factors, List<int> times) => factors.Zip(times, Enumerable.Repeat).SelectMany(same => same);

    /// <summary>How often each factor has to be taken, more than <paramref name="atLeast"/> times, so that the product is p times a number. Null if that is not found.</summary>
    /// <remarks>This is a guess, made where the letters have these values. Nothing depends on it: the product is then worked out with the names.</remarks>
    private static List<int>? HowOften(IReadOnlyCollection<PolynomialInNames> factors, int atLeast, PolynomialInNames p, Values values, Work work)
    {
        var (whole, product, more) = (values.Of(p), new Polynomial(1), new List<int>());
        if (atLeast > 0) product = factors.Aggregate(product, (all, f) => work.Times(all, values.Of(f)));
        if (whole.IsZero || product.IsZero) return null;
        foreach (var f in factors)
        {
            more.Add(0);
            // For as long as the product still divides p.
            for (; work.Times(product, values.Of(f)) is { IsZero: false } next && next.Degree > product.Degree && whole.Remainder(next, work).IsZero; more[^1]++) product = next;
        }
        return product.Degree == whole.Degree && whole.Remainder(product, work).IsZero ? more : null;
    }

    /// <summary>Small numbers for the names for which the claim is false, and why it is. Null if none are found.</summary>
    private static string? WhyNot(PolynomialInNames p, IReadOnlyCollection<PolynomialInNames> notZero, IReadOnlyCollection<RootWithNames> claimed, List<char> names, Work work)
    {
        foreach (var numbers in Points(names.Count).Take(MostExamples).TakeWhile(_ => !work.TooMuch))
        {
            var at = new Values(letter => letter == PolynomialInNames.X ? new(0, 1) : new(numbers[names.IndexOf(letter)]), work);
            if (notZero.Any(g => at.Of(g).IsZero)) continue;
            var roots = claimed.Select(root => (Text: root, Number: root.At(part => at.Of(part).At(0)))).ToList();
            var q = at.Of(p);
            if (work.TooMuch) return null;

            var example = names.Count == 0 ? "" : $"for {string.Join(", ", names.Zip(numbers, (name, number) => $"{name} = {number}"))}: ";
            if (roots.Find(root => root.Number is null).Text is { } without) return $"{example}{without} has no value";
            // The check without names has no limit of its own. It divides by the highest coefficient first, and then its numbers get up to twice the degree times as many bits.
            double size = q.Coefficients.Count;
            if (!q.IsZero && !work.Allows(size * size, 2 * size * Work.Length(q.Coefficients.Select(c => c / q.Coefficients[^1])))) return null;
            foreach (var root in roots)
                if (!work.Allows(8 * size, size * Work.Length([root.Number!.Value.Center, root.Number.Value.Radicand]) + Work.Length(q))) return null;
            if (RootSet.CheckComplex(q, roots.Select(root => root.Number!.Value)) is Finding.Refuted(var reason)) return example + reason;
        }
        return null;
    }

    /// <summary>So many numbers from 0, 1, -1, 2, -2, ..., in all ways: first those with 0 only, then all others up to 1, then up to -1, ...</summary>
    private static IEnumerable<int[]> Points(int count)
    {
        for (var last = 0; last == 0 || count > 0; last++)
            foreach (var places in Enumerable.Range(0, count).Aggregate((IEnumerable<int[]>)[[]], (all, _) => all.SelectMany(point => Enumerable.Range(0, last + 1).Select(place => (int[])[.. point, place]))))
                if (places.Append(0).Max() == last) yield return [.. places.Select(place => place % 2 == 0 ? -place / 2 : (place + 1) / 2)];
    }
}
