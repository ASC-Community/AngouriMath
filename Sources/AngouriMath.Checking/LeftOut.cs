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
/// There are three parts. The first, by <see cref="RealValues"/>, is about all real numbers at once: a real value that only the engine has is never missed.
/// The others are about the terms: where f has a value, and F or its derivative has none. The second, by <see cref="Holes"/>, finds such numbers by the equations and inequalities that they satisfy, such as a = b.
/// The third tries some points. Together they can miss one, such as a = -sqrt(2) for F = e^(a x) e^(sqrt(2) x)/(a + sqrt(2)) and f = e^(a x) e^(sqrt(2) x).
/// The parts of the line are coarse. If an entity can have a value there that only the engine has, all of the part is named.
/// The claim is right all the same, as it says "for which ... have a value".
/// </remarks>
internal static class LeftOut
{
    private const Sort AnyReal = Sort.InBoth | Sort.OnlyEngine;

    public static List<string> Of(Translation translation, string? x, (Entity Entity, Term Term, string Name) left, (Entity Entity, Term Term, string Name) right, bool isAntiderivative, Given given, List<Given.Way> ways, List<Given.Way> named, Work work)
    {
        var names = Translation.NamesIn(left.Entity, right.Entity).Where(name => name != x).Order(StringComparer.Ordinal).ToList();
        if (x is not null) names.Insert(0, x);
        var parts = new Places(translation);
        var regions = new List<Dictionary<string, Sort>>();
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
            if (reason is null) regions.Add(region);
            else parts.Add(region, reason);
        }
        var all = parts.Texts;
        var holes = new List<Given>();
        Find(left, right);
        if (!isAntiderivative) Find(right, left);
        // That places are missing is said for all cases together.
        if (!work.TooMuch && ways.Select(way => Points(translation, x is not null, left, right, isAntiderivative, way, holes)).FirstOrDefault(point => point is not null) is { } example) all.Add(example);
        return all;

        // Where one side has no value, and the other can have one.
        void Find((Entity Entity, Term Term, string Name) one, (Entity Entity, Term Term, string Name) other)
        {
            if (work.TooMuch) return;
            var found = Holes.Of(one.Term, isAntiderivative, work);
            foreach (var (p, signs, onlyDerivative) in found.Take(Holes.Most))
            {
                // t < 0, and for each factor that it is 0.
                var open = new[] { new Condition(p, Signs.Negative) }.Concat(Given.Factors(p, work).Select(factor => new Condition(factor, Signs.Zero)))
                    .Where(one => signs.HasFlag(one.Signs) && given.And(one) is { } there && !IsNamed(there) && CanHaveValue(other, there)).ToList();
                // x < a and x = a
                if (open is [{ Signs: Signs.Negative }, var zero] && zero.Polynomial.Equals(p)) open = [new(p, Signs.AtMostZero)];
                // Then the polynomials can be wrong.
                if (work.TooMuch) return;
                foreach (var hole in open)
                {
                    holes.Add(Given.Of([.. given.Conditions, hole], work)!);
                    // For a/(b - b) it is always so.
                    var where = Given.Of([hole], work)!.Text;
                    all.Add($"{(where == "" ? "" : $"{where}: ")}{(onlyDerivative ? $"the derivative of {one.Name} by the rules" : one.Name)} has no value");
                }
            }
            if (found.Count > Holes.Most) all.Add($"{one.Name} has more than {Holes.Most} parts that can have no value, and not all of them were looked at");
        }

        // Then all of it is left out already: it is in a hole, in a way that is named, or in a part of the line.
        bool IsNamed(Given there) => holes.Exists(hole => hole.Contains(there)) || named.Count > 0 && there.Ways(true)?.TrueForAll(way => named.Exists(one => one.Text == way.Text)) == true || !regions.Exists(region => CanHold(there, translation, region));

        // It has none if it has a hole that is everywhere there. A value that only the engine has there is in the first part.
        bool CanHaveValue((Entity Entity, Term Term, string Name) side, Given there)
            => !Holes.Of(side.Term, false, work).Any(hole => there.And(new(hole.Polynomial, Signs.All & ~hole.Signs)) is null)
                && there.Ways(true)?.TrueForAll(way => IsNowhere(way.Put(side.Term))) != true;

        // Such as 1/(0 + 0 cos x).
        bool IsNowhere(Term term) => HasNoValue(term) || Holes.Of(term, false, work).Any(hole => hole.Polynomial.IsZero && hole.Signs.HasFlag(Signs.Zero));
    }

    /// <summary>Where an equation can hold for the engine only: both sides can have a real value, and for one of them the term has none. Parts where the answer is seen to be wrong come first.</summary>
    public static List<string> OnlyForTheEngine(Translation translation, Entity left, Entity right, List<Entity> answer)
    {
        var parts = new Places(translation);
        foreach (var region in Regions([.. Translation.NamesIn(left, right).OrderBy(name => translation.LetterOf(name) != 'x').ThenBy(name => name, StringComparer.Ordinal)]))
        {
            var values = new RealValues(translation, region);
            var (a, b) = (values.Of(left), values.Of(right));
            if (((a | b) & Sort.OnlyEngine) != 0 && (a & AnyReal) != 0 && (b & AnyReal) != 0) parts.Add(region, values.Reasons[0]);
        }
        parts.PutFirst(IsWrong);
        return parts.Texts;

        // Such as for x = 1 and a = 0 in a^x = 0, if 1 is not in the answer. The engine says so, and only the order depends on it.
        bool IsWrong(Dictionary<string, Sort> region) => new[] { (1, 1), (2, 1), (1, 2) }.Any(sizes =>
        {
            var name = region.Keys.First();
            Entity.Number.Complex? At(Entity e) => region.Aggregate((Entity?)e, (all, one) => all is null ? null : Translation.With(all, one.Key, (one.Key == name ? sizes.Item1 : sizes.Item2) * (one.Value == Sort.Negative ? -1 : one.Value == Sort.Zero ? 0 : 1))) is { } there ? Engine.Value(there) : null;
            return At(left) is Entity.Number.Real value && value == At(right) && At(MathS.Var(name)) is { } x && !answer.Exists(one => At(one) == x);
        });
    }

    /// <summary>Parts such as x &lt; 0, a = 0, by the reason why they are named.</summary>
    private sealed class Places(Translation translation)
    {
        private const int Most = 3;
        private readonly Dictionary<string, List<Dictionary<string, Sort>>> parts = [];

        public void Add(Dictionary<string, Sort> region, string reason)
            => (parts.TryGetValue(reason, out var list) ? list : parts[reason] = []).Add(region);

        /// <summary>Changes the order where not all of them are in the text.</summary>
        public void PutFirst(Func<Dictionary<string, Sort>, bool> isFirst)
        {
            foreach (var (reason, all) in parts.Where(part => part.Value.Count > Most).ToList())
                parts[reason] = [.. all.Where(isFirst).Take(Most).ToList() is var first ? first.Concat(all.Except(first)) : all];
        }

        // Without names there is one part, and it is everywhere.
        public List<string> Texts => [.. parts.Select(part => $"{string.Join("; ", part.Value.Take(Most).Select(TextOf))}{(part.Value.Count > Most ? $"; and {part.Value.Count - Most} more parts" : "")}: {part.Key}".TrimStart(':', ' '))];

        private string TextOf(Dictionary<string, Sort> region)
            => string.Join(", ", region.Where(pair => pair.Value != Sort.InBoth).Select(pair => $"{translation.LetterOf(pair.Key)} {(pair.Value == Sort.Negative ? "<" : pair.Value == Sort.Zero ? "=" : ">")} 0"));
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

    internal static readonly Fraction[] Numbers = [0, 1, -1, 2, -2, new(1, 2), new(-1, 2), 3, -3, new(1, 3), new(-1, 3), new(7, 2), new(-7, 2), new(1, 10), new(-1, 10), 10, -10, 100, -100];

    // A letter that the conditions give a value has that value in the terms, and is not a part of the point.
    private static string? Points(Translation translation, bool withX, (Entity Entity, Term Term, string Name) left, (Entity Entity, Term Term, string Name) right, bool isAntiderivative, Given.Way way, List<Given> holes)
    {
        var (names, l, r) = (way.Free(withX ? translation.Letters.Prepend('x') : translation.Letters), way.Put(left.Term), way.Put(right.Term));
        if (names.Count == 0 && !withX) return null;
        var points = names is ['x'] ? Numbers.Concat(Zeros([l, r])).Distinct().Select(x => new[] { x })
            : Numbers.Take(9).SelectMany(x => Numbers.Take(9).Select((_, row) => names.Skip(1).Select((_, k) => Numbers[(row + k * (row + 1)) % 9]).Prepend(x).ToArray()));
        // Not many of these fit conditions such as a > 5 and b < a. So others are tried too: the numbers at the ends, and those next to them.
        if (way.Others.Count > 0) points = points.Concat(Fitting(names, way));
        foreach (var point in points)
        {
            var at = names.Zip(point).ToDictionary(pair => pair.First, pair => pair.Second);
            if (!way.Holds(at) || holes.Exists(hole => IsIn(hole, at))) continue;
            if (HasValue(l, at, isAntiderivative) is not { } hasLeft || HasValue(r, at, false) is not { } hasRight || hasLeft == hasRight || isAntiderivative && !hasRight) continue;
            return $"{string.Join(", ", at.Select(pair => $"{pair.Key} = {pair.Value}"))}, and perhaps others: {(hasLeft ? left.Name : right.Name)} has a value there, and {(hasLeft ? right.Name : left.Name)}{(isAntiderivative ? " or its derivative by the rules" : "")} has none";
        }
        return null;

        bool IsIn(Given hole, Dictionary<char, Fraction> at)
        {
            var all = (withX ? translation.Letters.Prepend('x') : translation.Letters).ToDictionary(letter => letter, letter => way.At(letter, at));
            return !all.ContainsValue(null) && hole.Hold(letter => all[letter]!.Value);
        }
    }

    internal static IEnumerable<Fraction[]> Fitting(List<char> names, Given.Way way)
    {
        const int Tried = 5000, Found = 81;
        var numbers = way.Ends.SelectMany(end => new[] { end, end + 1, end - 1 }).Concat(Numbers.Take(9)).Distinct().ToList();
        var all = Math.Pow(numbers.Count, names.Count);
        // The steps are large, so that each letter gets many numbers.
        return Enumerable.Range(0, (int)Math.Min(all, Tried)).Select(k => names.Select((_, place) => numbers[(int)(Math.Floor(k * 7919L % all / Math.Pow(numbers.Count, place)) % numbers.Count)]).ToArray())
            .Where(point => way.Holds(names.Zip(point).ToDictionary(pair => pair.First, pair => pair.Second))).Take(Found);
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
        // Such as e^(3 ln(2)) - 8. The second one is asked only if the number is close to 0.
        Term.Quotient(_, var b) => Enclosure.Of(b, 256) is { } number && number.Low.Sign <= 0 && number.High.Sign >= 0 && (number.Low == number.High || Decide.SignOf(b) == Sign.Zero),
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
