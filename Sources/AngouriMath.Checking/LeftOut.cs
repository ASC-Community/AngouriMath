//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using static AngouriMath.Entity;
using Fraction = AngouriMath.Kernel.Rational;

namespace AngouriMath.Checking;

/// <summary>Finds real numbers that a claim does not cover, though the engine has a value there.</summary>
/// <remarks>
/// There are two parts. The first, by <see cref="RealValues"/>, is about all real numbers at once: a real value that only the engine has is never missed.
/// The second is about the terms: where f has a value, and F or its derivative has none. There it only tries some points, so it can miss one.
/// The parts of the line are coarse. If an entity can have a value there that only the engine has, all of the part is named.
/// The claim is right all the same, as it says "for which ... have a value".
/// </remarks>
internal static class LeftOut
{
    private const Sort AnyReal = Sort.InBoth | Sort.OnlyEngine;

    public static List<string> Of(Translation translation, string x, (Entity Entity, Term Term, string Name) left, (Entity Entity, Term Term, string Name) right, bool isAntiderivative, Given given)
    {
        var names = Translation.NamesIn(left.Entity, right.Entity).Where(name => name != x).Order(StringComparer.Ordinal).Prepend(x).ToList();
        var parts = new Dictionary<string, List<string>>();
        foreach (var region in Regions(names).Where(region => CanHold(given, translation, region)))
        {
            var values = new RealValues(translation, region, given);
            var (a, b) = (values.Of(left.Entity), values.Of(right.Entity));
            // An antiderivative does not have to say anything where f has no value.
            if (((isAntiderivative ? b : a | b) & AnyReal) == 0) continue;
            // The first reason is the innermost one, and most others follow from it.
            var reason = ((a | b) & Sort.OnlyEngine) != 0 ? values.Reasons[0]
                : (a & Sort.InBoth) == 0 ? $"{left.Name} has no real value"
                : (b & Sort.InBoth) == 0 ? $"{right.Name} has no real value"
                : null;
            if (reason is null) continue;
            var where = string.Join(", ", region.Where(pair => pair.Value != Sort.InBoth).Select(pair => $"{translation.LetterOf(pair.Key)} {(pair.Value == Sort.Negative ? "<" : pair.Value == Sort.Zero ? "=" : ">")} 0"));
            (parts.TryGetValue(reason, out var list) ? list : parts[reason] = []).Add(where);
        }
        var all = parts.Select(part => $"{(part.Value.Count > 3 ? $"{string.Join("; ", part.Value.Take(3))}; and {part.Value.Count - 3} more parts" : string.Join("; ", part.Value))}: {part.Key}").ToList();
        if (Points(translation, left, right, isAntiderivative, given) is { } point) all.Add(point);
        return all;
    }

    /// <summary>Whether the engine can have a real value for an entity where the conditions hold.</summary>
    public static bool CanBeReal(Entity e, Translation translation, Given given)
        => Regions([.. Translation.NamesIn(e)]).Any(region => CanHold(given, translation, region) && (new RealValues(translation, region, given).Of(e) & AnyReal) != 0);

    // A letter without a sign here can have any.
    private static bool CanHold(Given given, Translation translation, Dictionary<string, Sort> region)
        => given.CanHold(letter => region.Where(pair => translation.LetterOf(pair.Key) == letter).Select(pair => pair.Value).FirstOrDefault(Sort.InBoth));

    // Each variable is below 0, 0, or above 0. For more than four of them this would be too many parts, so the others can be anything.
    private static IEnumerable<Dictionary<string, Sort>> Regions(IReadOnlyList<string> names)
    {
        IEnumerable<Dictionary<string, Sort>> all = [[]];
        for (var k = 0; k < names.Count; k++)
        {
            var name = names[k];
            Sort[] sorts = k < 4 ? [Sort.Negative, Sort.Zero, Sort.Positive] : [Sort.InBoth];
            all = all.SelectMany(region => sorts.Select(sort => new Dictionary<string, Sort>(region) { [name] = sort })).ToList();
        }
        return all;
    }

    private static readonly Fraction[] Numbers = [0, 1, -1, 2, -2, new(1, 2), new(-1, 2), 3, -3, new(1, 3), new(-1, 3), new(7, 2), new(-7, 2), new(1, 10), new(-1, 10), 10, -10, 100, -100];

    private static string? Points(Translation translation, (Entity Entity, Term Term, string Name) left, (Entity Entity, Term Term, string Name) right, bool isAntiderivative, Given given)
    {
        var letters = translation.Letters;
        var points = letters == "" ? Numbers.Concat(Zeros([left.Term, right.Term])).Distinct().Select(x => new[] { x })
            : Numbers.Take(9).SelectMany(x => Numbers.Take(9).Select((_, row) => letters.Select((_, k) => Numbers[(row + k * (row + 1)) % 9]).Prepend(x).ToArray()));
        foreach (var point in points)
        {
            var at = letters.Prepend('x').Zip(point).ToDictionary(pair => pair.First, pair => pair.Second);
            if (!given.Hold(letter => at.GetValueOrDefault(letter))) continue;
            if (HasValue(left.Term, at, isAntiderivative) is not { } hasLeft || HasValue(right.Term, at, false) is not { } hasRight || hasLeft == hasRight || isAntiderivative && !hasRight) continue;
            return $"{string.Join(", ", at.Select(pair => $"{pair.Key} = {pair.Value}"))}, and perhaps others: {(hasLeft ? left.Name : right.Name)} has a value there, and {(hasLeft ? right.Name : left.Name)}{(isAntiderivative ? " or its derivative by the rules" : "")} has none";
        }
        return null;
    }

    // The derivative by the rules has the parts of the term in it, and divides by each square root. So it has a value where the term has one and no root is 0.
    // Null if neither is sure: that no number is found does not say that there is none.
    private static bool? HasValue(Term term, Dictionary<char, Fraction> at, bool withDerivative)
    {
        var there = With(term, name => at[name], []);
        var roots = withDerivative ? Parts(there).OfType<Term.SquareRoot>().Select(root => Enclosure.Of(root, 1024)).ToList() : [];
        if ((Enclosure.Of(there, 64) ?? Enclosure.Of(there, 1024)) is not null && roots.All(root => root?.Low.Sign > 0)) return true;
        return HasNoValue(there) || roots.Any(root => root is { Low.IsZero: true, High.IsZero: true }) ? false : null;
    }

    /// <summary>Whether it is sure that a term without letters has no value: a part of it is a division by 0, a root of a number below 0, or a logarithm of one that is not above 0.</summary>
    internal static bool HasNoValue(Term term) => Parts(term).Any(part => part switch
    {
        Term.Quotient(_, var b) => Enclosure.Of(b, 256) is { Low.IsZero: true, High.IsZero: true },
        Term.SquareRoot(var a) => Enclosure.Of(a, 256)?.High.Sign < 0,
        Term.Logarithm(var a) => Enclosure.Of(a, 256)?.High.Sign <= 0,
        _ => false
    });

    /// <summary>Fractions x where a denominator, a radicand, or what is in a logarithm is 0. These are found if it is a polynomial in x of degree 1 or 2, and only if they are fractions.</summary>
    private static IEnumerable<Fraction> Zeros(Term[] terms)
    {
        foreach (var part in terms.SelectMany(Parts))
        {
            if (part switch { Term.Quotient(_, var under) => under, Term.SquareRoot(var under) => under, Term.Logarithm(var under) => under, _ => null } is not { } t) continue;
            if (At(0) is not { } p || At(1) is not { } q || At(2) is not { } r || At(3) is not { } s) continue;
            // p + b x + a x^2, if s fits too.
            var a = (r - 2 * q + p) / 2;
            var b = q - p - a;
            if (!(p + 3 * b + 9 * a - s).IsZero) continue;
            if (a.IsZero) { if (!b.IsZero) yield return -p / b; }
            else if ((b * b - 4 * a * p).ExactSquareRoot() is { } root) { yield return (-b + root) / (2 * a); yield return (-b - root) / (2 * a); }

            Fraction? At(int x) => Enclosure.Of(t, 64, x) is { } number && number.Low == number.High ? number.Low : null;
        }
    }

    internal static IEnumerable<Term> Parts(Term term)
    {
        var (seen, next) = (new HashSet<Term>(ReferenceEqualityComparer.Instance), new Stack<Term>([term]));
        while (next.TryPop(out var part))
            if (seen.Add(part))
                foreach (var inside in Inside(part)) next.Push(inside);
        return seen;
    }

    private static Term[] Inside(Term term) => term switch
    {
        Term.Sum(var a, var b) => [a, b],
        Term.Product(var a, var b) => [a, b],
        Term.Quotient(var a, var b) => [a, b],
        Term.SquareRoot(var a) => [a],
        Term.Exponential(var a) => [a],
        Term.Logarithm(var a) => [a],
        Term.Sine(var a) => [a],
        Term.Cosine(var a) => [a],
        Term.Arctangent(var a) => [a],
        _ => []
    };

    /// <summary>The term with numbers in the place of the letters. Each new part can be written in another way.</summary>
    internal static Term With(Term term, Func<char, Term> at, Dictionary<Term, Term> known, Func<Term, Term>? written = null)
    {
        if (known.TryGetValue(term, out var before)) return before;
        var inside = Inside(term).Select(part => With(part, at, known, written)).ToArray();
        Term there = term switch
        {
            Term.Variable(var name) => at(name),
            Term.Sum => inside[0] + inside[1],
            Term.Product => inside[0] * inside[1],
            Term.Quotient => inside[0] / inside[1],
            Term.SquareRoot => Term.Sqrt(inside[0]),
            Term.Exponential => Term.Exp(inside[0]),
            Term.Logarithm => Term.Ln(inside[0]),
            Term.Sine => Term.Sin(inside[0]),
            Term.Cosine => Term.Cos(inside[0]),
            Term.Arctangent => Term.Arctan(inside[0]),
            _ => term
        };
        return known[term] = written is null ? there : written(there);
    }
}
