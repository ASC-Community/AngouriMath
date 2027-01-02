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

/// <summary>Conditions on the letters that all hold, such as a &gt; 0 and b != 0. Each compares a polynomial with 0.</summary>
/// <remarks>
/// There are numbers for which they hold as far as anyone knows: <see cref="Of"/> gives null if it is shown that there are none.
/// Each step below changes nothing about the real numbers for which the conditions hold:
/// - c a^n has the sign of c a for an odd n, and that of c for an even one, but for a = 0. So a^2 &gt; 0 is a != 0, and a^2 = 0 is a = 0.
/// - A product is 0 exactly if one of its factors is. So a x + a = 0 is a = 0 or x = -1, and a^2 = 4 b^2 is a = 2 b or a = -2 b.
/// - m b + C, with a number m other than 0, is 0 exactly for b = -C/m. And A b^2 + B b + C, with a number A other than 0, exactly for b = c + s with c = -B/(2 A) and s^2 = c^2 - C/A.
/// </remarks>
internal sealed class Given
{
    private const int MostTried = 200;

    private readonly Dictionary<Entity, Sort?> signs = new(ReferenceEqualityComparer.Instance);

    // All of the work is counted here, together with that for other conditions.
    private readonly Work work;

    private Given(List<Condition> conditions, Work work) => (Conditions, this.work) = (conditions, work);

    public List<Condition> Conditions { get; }

    /// <summary>Such as "a > 0 and b != 0". Empty if there is no condition.</summary>
    public string Text => string.Join(" and ", Conditions.Select(TextOf));

    private static string TextOf(Condition condition) => Sides(condition) is var (left, relation, right) ? $"{left} {relation} {right}" : "";

    // a - 3 > 0 is a > 3. The kernel finds an example for a > 3 and a < 5 only if it is written like this.
    private static (PolynomialInNames Left, string Relation, PolynomialInNames Right) Sides(Condition condition)
    {
        var (left, right, signs) = (condition.Polynomial, (PolynomialInNames)0, condition.Signs);
        // "x = a" is easier to read than "a = x".
        if ((Linear(left, PolynomialInNames.X) ?? Linear(left)) is var (letter, value, m)) (left, right, signs) = (PolynomialInNames.Letter(letter), value, m.Sign > 0 ? signs : Turned(signs));
        return (left, signs switch { Signs.Zero => "=", Signs.NotZero => "!=", Signs.Negative => "<", Signs.Positive => ">", Signs.AtMostZero => "<=", _ => ">=" }, right);
    }

    /// <summary>These, and another one. Null if they never hold together. This is only for the places that are named, and looks further than <see cref="Of"/>. If it were wrong, a place would not be named, but no part of the claim would be left away.</summary>
    public Given? And(Condition other) => Of([.. Conditions, other], work) is { } both && both.Ways(true) is not [] ? both : null;

    /// <summary>All of the conditions together. Null if they never hold. If there was too much work, nothing is shown about them.</summary>
    public static Given? Of(IEnumerable<Condition> conditions, Work work)
        => RootsWithLetters.Together([.. conditions.Select(Shorter)]) is { } all && !all.Exists(one => IsNever(one, work)) && new Given(all, work) is var given && given.CanHold() ? given : null;

    // Conditions that follow, with more to see from the signs. If these never hold, the given ones do not either.
    // - What remains if another condition is divided by an equation. So (a b - 1)^2 != 0 and a b - 1 = 0 give 0 != 0, and a^2 - 4 > 0 and a^2 + b^2 - 2 = 0 give -b^2 - 2 > 0.
    // - With a number A above 0, A ((x - c)^2 - s) is 0 only if s >= 0, and below 0 only if s > 0. So x^2 - a x + a^2 = 0 gives -3/4 a^2 >= 0.
    // - A letter with an end is counted from there: a b - 1 = 0 is a b + a + b = 0 for a > 1 and b > 1.
    private static List<Condition> WhatFollows(List<Condition> all, Work work)
    {
        var more = all.ToList();
        foreach (var one in all)
        {
            if (one.Signs == Signs.Zero)
                foreach (var other in all.Where(other => other != one))
                    more.AddRange(one.Polynomial.Terms.Keys.Where(key => key != "").Select(key => other with { Polynomial = Remainder(other.Polynomial, one.Polynomial, key, work) }));
            foreach (var letter in one.Polynomial.Letters)
                if (Square(one.Polynomial, letter, work) is var (_, size, factor))
                {
                    if (one.Signs == Signs.Zero) more.Add(new(size, Signs.AtLeastZero));
                    else if (one.Signs == (factor.Sign > 0 ? Signs.Negative : Signs.Positive)) more.Add(new(size, Signs.Positive));
                }
        }
        var ends = all.Select(one => Linear(one.Polynomial)).OfType<(char Letter, PolynomialInNames End, Fraction)>().Where(one => RootsWithLetters.Number(one.End) is not null);
        foreach (var (letter, end, _) in ends.DistinctBy(one => one.Letter))
            more = [.. more.Select(one => one with { Polynomial = RootsWithLetters.Put(one.Polynomial, letter, work.Plus(PolynomialInNames.Letter(letter), end), work) })];
        return work.TooMuch ? all : more;
    }

    // g minus multiples of p, so that the term of p with these letters does not divide a term any more. It can go on without end if this is not the highest term, so there are only some steps.
    private static PolynomialInNames Remainder(PolynomialInNames g, PolynomialInNames p, string key, Work work)
    {
        for (var step = 0; step < 6; step++)
        {
            if (g.Terms.Keys.Select(all => (all, Without(all, key))).FirstOrDefault(one => one.Item2 is not null) is not (var letters, { } rest)) return g;
            g = work.Plus(g, work.Times(Product(-g.Terms[letters] / p.Terms[key], rest), p));
        }
        return g;
    }

    // "ab" for "aab" without "a". Null if it is not in it.
    private static string? Without(string letters, string key)
    {
        foreach (var letter in key)
            if (letters.IndexOf(letter) is >= 0 and var at) letters = letters.Remove(at, 1);
            else return null;
        return letters;
    }

    private static Condition Shorter(Condition condition)
    {
        if (condition.Polynomial.Terms.Count != 1) return condition;
        var (letters, c) = condition.Polynomial.Terms.First();
        if (letters.Distinct().ToList() is not [var a]) return condition;
        var signs = c.Sign > 0 ? condition.Signs : Turned(condition.Signs);
        if (letters.Length % 2 == 0)
            signs = (signs.HasFlag(Signs.Zero) ? Signs.Zero : Signs.None) | (signs.HasFlag(Signs.Positive) ? Signs.NotZero : Signs.None);
        // All numbers, or none: 1 is above 0.
        return signs is Signs.All or Signs.None ? new(1, signs == Signs.All ? Signs.Positive : Signs.Zero) : new(PolynomialInNames.Letter(a), signs);
    }

    internal static Signs Turned(Signs signs)
        => signs & Signs.Zero | (signs.HasFlag(Signs.Negative) ? Signs.Positive : Signs.None) | (signs.HasFlag(Signs.Positive) ? Signs.Negative : Signs.None);

    // Such as 2 a b - a^2 - b^2 > 0. The kernel shows it. It has another use for x, so that is called e here. No letter is.
    private static bool IsNever(Condition condition, Work work)
    {
        // The kernel does not show that a polynomial is always 0. It is not asked.
        if (condition.Signs == Signs.NotZero) return false;
        var g = condition.Polynomial;
        if (g.Letters.Contains(PolynomialInNames.X)) g = RootsWithLetters.Put(g, PolynomialInNames.X, PolynomialInNames.Letter('e'), work);
        return condition.Signs == Signs.Zero ? RootsWithLetters.IsAlways(g, Signs.Positive, work) || RootsWithLetters.IsAlways(g, Signs.Negative, work) : RootsWithLetters.IsAlways(g, Signs.All & ~condition.Signs, work);
    }

    private static IEnumerable<Func<char, Sort>> Regions(List<char> letters)
        => letters.Aggregate((IEnumerable<string>)[""], (all, _) => all.SelectMany(one => new[] { one + "-", one + "0", one + "+" }))
            .Select(one => (Func<char, Sort>)(letter => one[letters.IndexOf(letter)] switch { '-' => Sort.Negative, '0' => Sort.Zero, _ => Sort.Positive }));

    // For more than six letters there are too many signs to try.
    private bool CanHold()
    {
        var letters = Conditions.SelectMany(one => one.Polynomial.Letters).Distinct().ToList();
        return letters.Count is 0 or > 6 || !work.Allows(Math.Pow(3, letters.Count) * Conditions.Sum(one => one.Polynomial.Terms.Count), 0) || Regions(letters).Any(CanHold);
    }

    /// <summary>False if the conditions hold for no numbers with these signs. A sum of numbers above 0 is above 0, and so on. If it is not known, this is true.</summary>
    public bool CanHold(Func<char, Sort> signOf) => Conditions.TrueForAll(one => ((Sort)one.Signs & one.Polynomial.Terms.Aggregate(Sort.Zero, (sum, term) =>
        RealValues.All(sum, term.Key.Aggregate(term.Value.Sign > 0 ? Sort.Positive : Sort.Negative, (product, letter) => RealValues.All(product, signOf(letter), RealValues.Product)), RealValues.Sum))) != Sort.None);

    /// <summary>Whether they hold for these numbers.</summary>
    public bool Hold(Func<char, Fraction> at) => Hold(Conditions, at);

    internal static bool Hold(List<Condition> conditions, Func<char, Fraction> at) => conditions.TrueForAll(one => one.Signs.HasFlag(one.Polynomial.At(letter => new(at(letter))).At(0).Sign switch { < 0 => Signs.Negative, 0 => Signs.Zero, _ => Signs.Positive }));

    /// <summary>Whether this holds wherever the other does, as each condition here is one there, or a weaker one.</summary>
    public bool Contains(Given other) => Conditions.TrueForAll(one => other.Conditions.Exists(there => there.Polynomial.Equals(one.Polynomial) && (there.Signs & ~one.Signs) == 0));

    /// <summary>The same numbers without the conditions that follow from the others, or null if it is seen that there are none: a &lt; -9 for a &lt; 0 and a^2 + 9 a > 0. The kernel finds an example for it more often.</summary>
    public Given? Shorter()
    {
        var all = this;
        // The longest first, as a < 0 also follows from a^2 + 9 a < 0.
        foreach (var one in Conditions.Where(one => one.Signs != Signs.Zero).OrderByDescending(one => one.Polynomial.Terms.Keys.Max(letters => letters.Length)))
        {
            if (all.Conditions.Count == 1 || Of([.. all.Conditions.Where(other => other != one)], work) is not { } rest) continue;
            var possible = rest.SignsOf(one.Polynomial);
            if ((possible & one.Signs) == Signs.None) return null;
            if ((possible & ~one.Signs) == Signs.None) { all = rest; continue; }
            if (Factors(one.Polynomial, work) is not { Length: > 1 } factors || one.Polynomial.Over(factors.Aggregate(work.Times)) is not { } k) continue;
            // If all of its factors but one have a known sign, it is a condition on that one.
            var signs = factors.Select(rest.SignsOf).ToList();
            if (signs.FindAll(its => its is not (Signs.Positive or Signs.Negative)) is not [var left] || work.TooMuch) continue;
            var isTurned = signs.Count(its => its == Signs.Negative) % 2 != (k.Sign < 0 ? 1 : 0);
            if (Of([.. rest.Conditions, new(factors[signs.IndexOf(left)], isTurned ? Turned(one.Signs) : one.Signs)], work) is not { } simpler) return null;
            all = simpler;
        }
        return all;
    }

    /// <summary>All signs that a polynomial has for some of the numbers, and perhaps more. After too much work nothing is known.</summary>
    /// <remarks>
    /// - A sign is left away if it is shown that it does not go together with the conditions.
    /// - If one condition is about q, and p = t q + d with numbers t and d, the signs of q give those of p: a + 1 is above 0 for a - 2 > 0.
    /// - A product has the sign that its factors give it.
    /// </remarks>
    public Signs SignsOf(PolynomialInNames p)
    {
        var all = new[] { Signs.Negative, Signs.Zero, Signs.Positive }.Where(sign => Of([.. Conditions, new(p, sign)], work) is not null).Aggregate(Signs.None, (all, one) => all | one);
        foreach (var (q, its) in Conditions)
        {
            var (key, c) = q.Terms.FirstOrDefault(term => term.Key != "");
            if (key is null || !p.Terms.TryGetValue(key, out var above)) continue;
            var t = above / c;
            if (RootsWithLetters.Number(p - t * q) is { } d) all &= (Signs)RealValues.All((Sort)(t.Sign > 0 ? its : Turned(its)), SortOf(d), RealValues.Sum);
        }
        var factors = Factors(p, work);
        if (factors.Length > 1 && p.Over(factors.Aggregate(work.Times)) is { } k) all &= (Signs)factors.Aggregate(SortOf(k), (all, factor) => RealValues.All(all, (Sort)SignsOf(factor), RealValues.Product));
        return work.TooMuch ? Signs.All : all;

        static Sort SortOf(Fraction number) => number.Sign < 0 ? Sort.Negative : number.IsZero ? Sort.Zero : Sort.Positive;
    }

    /// <summary>The signs that an entity can have where the conditions hold. Null if they say nothing about it.</summary>
    public Sort? SignsOf(Entity e, Translation translation)
    {
        if (Conditions.Count == 0 || e is not (Sumf or Minusf or Mulf or Divf)) return null;
        if (signs.TryGetValue(e, out var known)) return known;
        if (signs.Count == MostTried || new RootTranslation(translation).Of(e) is not { Factor.IsZero: true, Below: var below } number || RootsWithLetters.Number(below) is null) return signs[e] = null;
        var p = number.Center * below;
        foreach (var one in Conditions)
            // Both enumerations have the same three first members.
            if (p.Over(one.Polynomial) is { IsZero: false } k) return signs[e] = (Sort)(k.Sign > 0 ? one.Signs : Turned(one.Signs));
        return signs[e] = null;
    }

    /// <summary>The conditions without equations, and what the letters are by these. A value can have letters in it that come later.</summary>
    public sealed record Way(List<Condition> Others, List<(char Letter, Term Value, string Text)> Values)
    {
        /// <summary>A term with these values in it.</summary>
        public Term Put(Term term) => Values.Aggregate(term, (all, one) => LeftOut.With(all, letter => letter == one.Letter ? one.Value : Term.Letter(letter), []));

        /// <summary>The letters that can still be any number.</summary>
        public List<char> Free(IEnumerable<char> letters) => [.. letters.Where(letter => !Values.Exists(value => value.Letter == letter))];

        /// <summary>Whether it is sure that the other conditions hold for these numbers. There can be a letter in them that is a root.</summary>
        public bool Holds(IReadOnlyDictionary<char, Fraction> at) => Others.TrueForAll(one => one.Polynomial.Letters.All(at.ContainsKey) ? Hold([one], letter => at[letter])
            : Enclosure.Of(LeftOut.With(Put(TermOf(one.Polynomial)), name => at[name], []), 64) is { } number && (number.Low.Sign > 0 && one.Signs.HasFlag(Signs.Positive) || number.High.Sign < 0 && one.Signs.HasFlag(Signs.Negative)));

        /// <summary>What a letter is if the free ones are these numbers. Null if it is not a fraction.</summary>
        public Fraction? At(char letter, IReadOnlyDictionary<char, Fraction> at)
            => Enclosure.Of(LeftOut.With(Put(Term.Letter(letter)), name => at[name], []), 64) is { } number && number.Low == number.High ? number.Low : null;

        /// <summary>The numbers that single letters are compared with: 3 for a - 3 > 0.</summary>
        public IEnumerable<Fraction> Ends => Others.Select(one => Linear(one.Polynomial) is var (_, value, _) ? RootsWithLetters.Number(value) : null).OfType<Fraction>();

        /// <summary>The other conditions, as the kernel gets them.</summary>
        public TermCondition[] Terms => [.. Others.Select(Sides).Select(one => new TermCondition(Put(TermOf(one.Left)), one.Relation, Put(TermOf(one.Right))))];

        /// <summary>Such as "b > 0 and a = 0".</summary>
        public string Text => string.Join(" and ", Others.Select(TextOf).Concat(Values.Select(one => $"{one.Letter} = {one.Text}")));
    }

    /// <summary>All ways in which the conditions can hold. Null if there is an equation that is not solved.</summary>
    /// <param name="further">Whether those are left away that <see cref="WhatFollows"/> excludes. Not for a claim.</param>
    public List<Way>? Ways(bool further) => further || Conditions.Exists(one => one.Signs == Signs.Zero) ? Ways(Conditions, further, work) : [new(Conditions, [])];

    private static List<Way>? Ways(List<Condition> conditions, bool further, Work work)
    {
        // Then some polynomials are 0 that are not.
        if (work.TooMuch) return null;
        if (Of(conditions, work) is not { Conditions: var all } || further && !new Given(WhatFollows(all, work), work).CanHold()) return [];
        var equations = all.Where(one => one.Signs == Signs.Zero).ToList();
        if (equations.Count == 0) return [new(all, [])];
        // First those that give a letter as a polynomial, as that can be put into the others.
        foreach (var equal in equations)
            if (Linear(equal.Polynomial) is var (letter, value, _)) return With(equal, letter, value);
        foreach (var equal in equations)
            if (Factors(equal.Polynomial, work) is var factors && factors[0] != equal.Polynomial)
            {
                var parts = factors.Select(factor => Ways([.. all.Where(one => one != equal), new(factor, Signs.Zero)], further, work)).ToList();
                return parts.Contains(null) ? null : [.. parts.SelectMany(part => part!)];
            }
        foreach (var equal in equations)
            if (Roots(equal.Polynomial, work) is var (letter, center, size)) return size.Sign < 0 ? [] : WithRoots(equal, letter, center, size);
        return null;

        List<Way>? With(Condition equal, char letter, PolynomialInNames value)
            => Ways([.. all.Where(one => one != equal).Select(one => one with { Polynomial = RootsWithLetters.Put(one.Polynomial, letter, value, work) })], further, work)?.Select(way => way with { Values = [(letter, TermOf(value), $"{value}"), .. way.Values] }).ToList();

        // center - sqrt(size) and center + sqrt(size) are no fractions, so they are not put into the other conditions. Those that say nothing about this letter are solved, and the rest is decided if there is no letter left.
        List<Way>? WithRoots(Condition equal, char letter, PolynomialInNames center, Fraction size)
        {
            if (Ways([.. all.Where(one => !one.Polynomial.Letters.Contains(letter))], further, work) is not { } rest) return null;
            var (ways, root) = (new List<Way>(), Term.Sqrt(size));
            foreach (var sign in new[] { -1, 1 })
                foreach (var way in rest)
                {
                    var text = $"{(center.IsZero ? sign < 0 ? "-" : "" : $"{center} {(sign < 0 ? "-" : "+")} ")}sqrt({size})";
                    var next = new Way([.. all.Where(one => one != equal && one.Polynomial.Letters.Contains(letter)), .. way.Others], [(letter, center.IsZero ? sign > 0 ? root : -1 * root : TermOf(center) + sign * root, text), .. way.Values]);
                    var signs = next.Others.Select(one => (Condition: one, Sign: Decide.SignOf(next.Put(TermOf(one.Polynomial))))).ToList();
                    if (signs.Exists(one => one.Sign != Sign.Unknown && !one.Condition.Signs.HasFlag(one.Sign switch { Sign.Negative => Signs.Negative, Sign.Zero => Signs.Zero, _ => Signs.Positive }))) continue;
                    // Such as a b = 1 for a = sqrt(2).
                    if (signs.Exists(one => one.Sign == Sign.Unknown && one.Condition.Signs == Signs.Zero)) return null;
                    ways.Add(next with { Others = [.. signs.Where(one => one.Sign == Sign.Unknown).Select(one => one.Condition)] });
                }
            return ways;
        }
    }

    /// <summary>Polynomials of which one is 0 exactly where p is: x + a and x - a for x^2 - a^2, a and x + 1 for a x + a, and a + b and a - 3 for a^2 + a b - 3 a - 3 b. If there are none to be found, it is p.</summary>
    public static PolynomialInNames[] Factors(PolynomialInNames p, Work work)
    {
        // Such as 2 a.
        if (p.IsZero || p.Terms.Count == 1 && p.Terms.First().Key.Length < 2) return [p];
        if (p.Letters.Where(letter => p.Terms.Keys.All(term => term.Contains(letter))).ToList() is [var a, ..])
            return [PolynomialInNames.Letter(a), .. Factors(Less(p, a), work)];
        if (Linear(p) is null)
            foreach (var letter in XLast(p))
                if (Square(p, letter, work) is var (center, size, _) && (size.IsZero ? size : RootOfSquare(size, work)) is { } root && PolynomialInNames.Letter(letter) - center is var middle) return root.IsZero ? [middle] : [middle + root, middle - root];
        return [p];
    }

    // 2 a for 4 a^2. Null if it is not one term with a root.
    private static PolynomialInNames? SquareRoot(PolynomialInNames size)
        => size.IsZero ? size : size.Terms.Count == 1 && size.Terms.First() is var (letters, c) && letters.GroupBy(letter => letter).All(same => same.Count() % 2 == 0) && c.ExactSquareRoot() is { } root
            ? Product(root, letters.Where((_, k) => k % 2 == 0)) : null;

    /// <summary>A polynomial r with r^2 = p, such as 2 a - 2 b for 4 a^2 - 8 a b + 4 b^2. Null if none is found.</summary>
    public static PolynomialInNames? RootOfSquare(PolynomialInNames p, Work work)
        => p.Terms.Count < 2 ? SquareRoot(p) : p.Letters.Select(letter => Square(p, letter, work) is var (center, size, factor) && size.IsZero && factor.ExactSquareRoot() is { } root ? root * (PolynomialInNames.Letter(letter) - center) : null).FirstOrDefault(root => root is not null);

    // The letter is center - sqrt(size) or center + sqrt(size) exactly where g is 0.
    private static (char Letter, PolynomialInNames Center, Fraction Size)? Roots(PolynomialInNames g, Work work)
    {
        foreach (var letter in XLast(g))
            if (Square(g, letter, work) is var (center, size, _) && RootsWithLetters.Number(size) is { } number) return (letter, center, number);
        return null;
    }

    // For g = factor ((letter - center)^2 - size) with a number as factor.
    private static (PolynomialInNames Center, PolynomialInNames Size, Fraction Factor)? Square(PolynomialInNames g, char letter, Work work)
    {
        if (g.Terms.Keys.Any(term => term.Count(one => one == letter) > 2) || RootsWithLetters.Number(Coefficient(g, letter, 2)) is not { IsZero: false } a) return null;
        var center = work.Times(-1 / (2 * a), Coefficient(g, letter, 1));
        var size = work.Plus(work.Times(center, center), work.Times(-1 / a, Coefficient(g, letter, 0)));
        return work.TooMuch ? null : (center, size, a);
    }

    // The kernel knows most about x. So another letter is written by x, and not x by that one.
    private static IEnumerable<char> XLast(PolynomialInNames g) => g.Letters.OrderBy(letter => letter == PolynomialInNames.X);

    // For g = m (letter - value) with a number m: the letter, the value and m.
    private static (char Letter, PolynomialInNames Value, Fraction Factor)? Linear(PolynomialInNames g) => XLast(g).Select(letter => Linear(g, letter)).FirstOrDefault(one => one is not null);

    private static (char Letter, PolynomialInNames Value, Fraction Factor)? Linear(PolynomialInNames g, char letter)
        => g.Terms.Keys.All(term => term.Count(one => one == letter) < 2) && RootsWithLetters.Number(Coefficient(g, letter, 1)) is { IsZero: false } m ? (letter, -1 / m * Coefficient(g, letter, 0), m) : null;

    // What this power of the letter is multiplied by.
    internal static PolynomialInNames Coefficient(PolynomialInNames g, char letter, int power)
        => g.Terms.Where(term => term.Key.Count(one => one == letter) == power).Aggregate((PolynomialInNames)0, (sum, term) => sum + Product(term.Value, term.Key.Where(one => one != letter)));

    /// <summary>The polynomial divided by a letter that is in each of its terms.</summary>
    internal static PolynomialInNames Less(PolynomialInNames g, char letter)
        => g.Terms.Aggregate((PolynomialInNames)0, (sum, term) => sum + Product(term.Value, term.Key.Remove(term.Key.IndexOf(letter), 1)));

    private static PolynomialInNames Product(Fraction number, IEnumerable<char> letters) => letters.Aggregate((PolynomialInNames)number, (product, letter) => product * PolynomialInNames.Letter(letter));

    internal static Term TermOf(PolynomialInNames g)
        => g.IsZero ? 0 : g.Terms.Select(term => term.Key.Select(Term.Letter).Aggregate(term.Value == 1 && term.Key != "" ? null : (Term?)term.Value, (product, letter) => product is null ? letter : product * letter)!).Aggregate((sum, term) => sum + term);
}
