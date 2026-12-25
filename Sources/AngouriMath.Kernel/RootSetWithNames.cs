//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel;

/// <summary>The number (center + factor sqrt(radicand/under))/below, where all five are polynomials in names, without x.</summary>
/// <remarks>sqrt is the usual square root. It has no value where a polynomial below a line is 0.</remarks>
public sealed record RootWithNames(PolynomialInNames Center, PolynomialInNames Factor, PolynomialInNames Radicand, PolynomialInNames Under, PolynomialInNames Below)
{
    /// <summary>above/below, without a square root.</summary>
    public RootWithNames(PolynomialInNames above, PolynomialInNames below) : this(above, 0, 0, 1, below) { }

    /// <summary>The five polynomials.</summary>
    public IEnumerable<PolynomialInNames> Parts => [Center, Factor, Radicand, Under, Below];

    internal bool HasSquareRoot => !(Factor * Radicand).IsZero;

    /// <summary>Whether the other is this one with the opposite sign before the square root.</summary>
    internal bool IsPartnerOf(RootWithNames other)
        => (Radicand * other.Under - other.Radicand * Under).IsZero && (Center * other.Below - other.Center * Below).IsZero && (Factor * other.Below + other.Factor * Below).IsZero;

    /// <summary>A polynomial in x that is 0 at this number and, if it has a square root, at its partner, and nowhere else.</summary>
    internal PolynomialInNames Equation()
    {
        var line = Below * PolynomialInNames.Letter(PolynomialInNames.X) - Center;
        return HasSquareRoot ? line * line * Under - Factor * Factor * Radicand : line;
    }

    /// <summary>The number where the names are numbers, and null where it has no value.</summary>
    internal QuadraticNumber? At(Func<PolynomialInNames, Rational> value)
    {
        if (value(Under).IsZero || value(Below).IsZero) return null;
        var (c, d, r) = (value(Center) / value(Below), value(Factor) / value(Below), value(Radicand) / value(Under));
        return d.Sign < 0 ? QuadraticNumber.Less(c, d * d * r) : QuadraticNumber.Plus(c, d * d * r);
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
    private const int MostExamples = 250, MostProducts = 1_000_000;

    // About three seconds for all examples together.
    private const long MostWork = 200_000_000_000;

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
    /// <exception cref="ArgumentException">x is in a claimed number or in a condition.</exception>
    public static Finding Check(PolynomialInNames p, IReadOnlyCollection<PolynomialInNames> notZero, IReadOnlyCollection<RootWithNames> claimed)
    {
        var names = claimed.SelectMany(root => root.Parts).Concat(notZero).SelectMany(part => part.Letters).ToHashSet();
        if (names.Contains(PolynomialInNames.X)) throw new ArgumentException("The roots and the conditions may not depend on x.");
        if (IsProved(p, notZero, claimed)) return new Finding.Proved();
        return WhyNot(p, notZero, claimed, [.. names.Union(p.Letters).Where(letter => letter != PolynomialInNames.X).Order()]) is { } reason ? new Finding.Refuted(reason) : new Finding.Unknown();
    }

    private static bool IsProved(PolynomialInNames p, IReadOnlyCollection<PolynomialInNames> notZero, IReadOnlyCollection<RootWithNames> claimed)
    {
        if (!claimed.SelectMany(root => new[] { root.Below, root.Under }).Append(p.HighestCoefficient()).All(g => IsNotZero(g, notZero))) return false;
        if (!claimed.All(root => !root.HasSquareRoot || claimed.Any(root.IsPartnerOf))) return false;

        // Two polynomials that differ by a factor that is not 0 have the same roots, and one of them is enough.
        var different = new List<PolynomialInNames>();
        foreach (var f in claimed.Select(root => root.Equation()))
            if (!different.Any(g => (f * g.HighestCoefficient() - g * f.HighestCoefficient()).IsZero)) different.Add(f);

        if (HowOften(different, 1, p, letter => letter == PolynomialInNames.X ? new(0, 1) : new(letter * letter)) is not { } more) return false;
        var (left, right, work) = (p.HighestCoefficient(), p, 0L);
        foreach (var f in different.Concat(Repeated(different, more)))
        {
            if ((work += (long)(left.Terms.Count + right.Terms.Count) * f.Terms.Count) > MostProducts) return false;
            (left, right) = (left * f, right * f.HighestCoefficient());
        }
        return (left - right).IsZero;
    }

    /// <summary>Whether g is a number that is not 0 times a product of conditions.</summary>
    private static bool IsNotZero(PolynomialInNames g, IReadOnlyCollection<PolynomialInNames> notZero)
        => HowOften(notZero, 0, g, letter => new(letter * letter, letter)) is { } times
           && g.Over(Repeated(notZero, times).Aggregate((PolynomialInNames)1, (product, f) => product * f)) is { IsZero: false };

    private static IEnumerable<PolynomialInNames> Repeated(IEnumerable<PolynomialInNames> factors, List<int> times) => factors.Zip(times, Enumerable.Repeat).SelectMany(same => same);

    /// <summary>How often each factor has to be taken, more than <paramref name="atLeast"/> times, so that the product is p times a number. Null if that is not found.</summary>
    /// <remarks>This is a guess, made where the letters have these values. Nothing depends on it: the product is then worked out with the names.</remarks>
    private static List<int>? HowOften(IReadOnlyCollection<PolynomialInNames> factors, int atLeast, PolynomialInNames p, Func<char, Polynomial> values)
    {
        var (whole, product, more) = (p.At(values), new Polynomial(1), new List<int>());
        if (atLeast > 0) product = factors.Aggregate(product, (all, f) => all * f.At(values));
        if (whole.IsZero || product.IsZero) return null;
        foreach (var f in factors)
        {
            more.Add(0);
            // For as long as the product still divides p.
            for (; product * f.At(values) is { IsZero: false } next && next.Degree > product.Degree && whole.Remainder(next).IsZero; more[^1]++) product = next;
        }
        return product.Degree == whole.Degree && whole.Remainder(product).IsZero ? more : null;
    }

    /// <summary>Small numbers for the names for which the claim is false, and why it is. Null if none are found.</summary>
    private static string? WhyNot(PolynomialInNames p, IReadOnlyCollection<PolynomialInNames> notZero, IReadOnlyCollection<RootWithNames> claimed, List<char> names)
    {
        var work = 0L;
        foreach (var numbers in Points(names.Count).Take(MostExamples).Where(numbers => notZero.All(g => !Value(g, numbers).IsZero)))
        {
            var example = names.Count == 0 ? "" : $"for {string.Join(", ", names.Zip(numbers, (name, number) => $"{name} = {number}"))}: ";
            var roots = claimed.Select(root => (Text: root, Number: root.At(part => Value(part, numbers)))).ToList();
            if (roots.Find(root => root.Number is null).Text is { } without) return $"{example}{without} has no value";
            var q = With(p, numbers);
            if (!q.IsZero && (long)q.Degree * q.Degree * Length(q) is var size && (work += size * size) > MostWork) return null;
            if (RootSet.Check(q, roots.Select(root => root.Number!.Value)) is Finding.Refuted(var reason)) return example + reason;
        }
        return null;

        Polynomial With(PolynomialInNames part, int[] numbers) => part.At(letter => letter == PolynomialInNames.X ? new(0, 1) : new(numbers[names.IndexOf(letter)]));
        Rational Value(PolynomialInNames part, int[] numbers) => With(part, numbers).At(0);
    }

    /// <summary>The binary digits of the numbers, once they have one denominator.</summary>
    private static long Length(Polynomial q)
        => q.Coefficients.Max(c => c.Numerator.GetBitLength()) + q.Coefficients.Aggregate(BigInteger.One, (all, c) => all / BigInteger.GreatestCommonDivisor(all, c.Denominator) * c.Denominator).GetBitLength();

    /// <summary>So many numbers from 0, 1, -1, 2, -2, ..., in all ways: first those with 0 only, then all others up to 1, then up to -1, ...</summary>
    private static IEnumerable<int[]> Points(int count)
    {
        for (var last = 0; last == 0 || count > 0; last++)
            foreach (var places in Enumerable.Range(0, count).Aggregate((IEnumerable<int[]>)[[]], (all, _) => all.SelectMany(point => Enumerable.Range(0, last + 1).Select(place => (int[])[.. point, place]))))
                if (places.Append(0).Max() == last) yield return [.. places.Select(place => place % 2 == 0 ? -place / 2 : (place + 1) / 2)];
    }
}
