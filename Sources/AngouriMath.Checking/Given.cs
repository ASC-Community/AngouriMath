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
/// - A product is 0 exactly if one of its letters is.
/// - m b + C, with a number m other than 0, is 0 exactly for b = -C/m. And A b^2 + B b + C, with a number A other than 0, exactly for b = (-B + s)/(2 A) with s^2 = B^2 - 4 A C.
/// </remarks>
internal sealed class Given
{
    private const int MostTried = 200;

    private readonly Dictionary<Entity, Sort?> signs = new(ReferenceEqualityComparer.Instance);

    private Given(List<Condition> conditions) => Conditions = conditions;

    public List<Condition> Conditions { get; }

    /// <summary>Such as "a > 0 and b != 0". Empty if there is no condition.</summary>
    public string Text => string.Join(" and ", Conditions.Select(TextOf));

    private static string TextOf(Condition condition) => Sides(condition) is var (left, relation, right) ? $"{left} {relation} {right}" : "";

    // a - 3 > 0 is a > 3. The kernel finds an example for a > 3 and a < 5 only if it is written like this.
    private static (PolynomialInNames Left, string Relation, PolynomialInNames Right) Sides(Condition condition)
    {
        var (left, right, signs) = (condition.Polynomial, (PolynomialInNames)0, condition.Signs);
        if (Linear(left) is var (letter, value, m)) (left, right, signs) = (PolynomialInNames.Letter(letter), value, m.Sign > 0 ? signs : Turned(signs));
        return (left, signs switch { Signs.Zero => "=", Signs.NotZero => "!=", Signs.Negative => "<", Signs.Positive => ">", Signs.AtMostZero => "<=", _ => ">=" }, right);
    }

    /// <summary>All of the conditions together. Null if they never hold.</summary>
    public static Given? Of(IEnumerable<Condition> conditions)
    {
        if (RootsWithLetters.Together([.. conditions.Select(Shorter)]) is not { } all || all.Exists(IsNever)) return null;
        var given = new Given(all);
        var letters = all.SelectMany(one => one.Polynomial.Letters).Distinct().ToList();
        return letters.Count is 0 or > 6 || Regions(letters).Any(given.CanHold) ? given : null;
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

    private static Signs Turned(Signs signs)
        => signs & Signs.Zero | (signs.HasFlag(Signs.Negative) ? Signs.Positive : Signs.None) | (signs.HasFlag(Signs.Positive) ? Signs.Negative : Signs.None);

    // Such as 2 a b - a^2 - b^2 > 0. The kernel shows it.
    private static bool IsNever(Condition condition) => condition.Signs == Signs.Zero
        ? RootsWithLetters.IsAlways(condition.Polynomial, Signs.Positive) || RootsWithLetters.IsAlways(condition.Polynomial, Signs.Negative)
        : RootsWithLetters.IsAlways(condition.Polynomial, Signs.All & ~condition.Signs);

    private static IEnumerable<Func<char, Sort>> Regions(List<char> letters)
        => letters.Aggregate((IEnumerable<string>)[""], (all, _) => all.SelectMany(one => new[] { one + "-", one + "0", one + "+" }))
            .Select(one => (Func<char, Sort>)(letter => one[letters.IndexOf(letter)] switch { '-' => Sort.Negative, '0' => Sort.Zero, _ => Sort.Positive }));

    /// <summary>False if the conditions hold for no numbers with these signs. A sum of numbers above 0 is above 0, and so on. If it is not known, this is true.</summary>
    public bool CanHold(Func<char, Sort> signOf) => Conditions.TrueForAll(one => ((Sort)one.Signs & one.Polynomial.Terms.Aggregate(Sort.Zero, (sum, term) =>
        RealValues.All(sum, term.Key.Aggregate(term.Value.Sign > 0 ? Sort.Positive : Sort.Negative, (product, letter) => RealValues.All(product, signOf(letter), RealValues.Product)), RealValues.Sum))) != Sort.None);

    /// <summary>Whether they hold for these numbers.</summary>
    public bool Hold(Func<char, Fraction> at) => Conditions.TrueForAll(one => one.Signs.HasFlag(one.Polynomial.At(letter => new(at(letter))).At(0).Sign switch { < 0 => Signs.Negative, 0 => Signs.Zero, _ => Signs.Positive }));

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

        /// <summary>The other conditions, as the kernel gets them.</summary>
        public TermCondition[] Terms => [.. Others.Select(Sides).Select(one => new TermCondition(Put(TermOf(one.Left)), one.Relation, Put(TermOf(one.Right))))];

        /// <summary>Such as "b > 0 and a = 0".</summary>
        public string Text => string.Join(" and ", Others.Select(TextOf).Concat(Values.Select(one => $"{one.Letter} = {one.Text}")));
    }

    /// <summary>All ways in which the conditions can hold. Null if there is an equation that is not solved.</summary>
    public List<Way>? Ways() => Ways(Conditions, new Work(1_000_000));

    private static List<Way>? Ways(List<Condition> conditions, Work work)
    {
        // Then some polynomials are 0 that are not.
        if (work.TooMuch) return null;
        if (Of(conditions) is not { Conditions: var all }) return [];
        if (all.Find(one => one.Signs == Signs.Zero) is not { Polynomial: var g } equal) return [new(all, [])];
        var others = all.Where(one => one != equal).ToList();
        if (g.Terms.Count == 1)
        {
            var parts = g.Letters.Select(letter => With(letter, 0)).ToList();
            return parts.Contains(null) ? null : [.. parts.SelectMany(part => part!)];
        }
        if (Linear(g) is var (b, value, _)) return With(b, value);
        foreach (var letter in g.Letters)
        {
            if (g.Terms.Keys.Any(term => term.Count(one => one == letter) > 2) || RootsWithLetters.Number(Coefficient(g, letter, 2)) is not { IsZero: false } a) continue;
            var (m, c) = (Coefficient(g, letter, 1), Coefficient(g, letter, 0));
            var d = work.Plus(work.Times(m, m), work.Times(-4 * a, c));
            if (work.TooMuch) return null;
            if (d.IsZero) return With(letter, -1 / (2 * a) * m);
            if (RootsWithLetters.Number(d) is not { } s || RootsWithLetters.Number(m) is not { } n) continue;
            var (center, size) = (-n / (2 * a), s / (4 * a * a));
            if (s.Sign < 0) return [];
            if (size.ExactSquareRoot() is { } root) return With(letter, center - root) is { } one && With(letter, center + root) is { } other ? [.. one, .. other] : null;
            return [.. new[] { -1, 1 }.Select(sign => new Way(others, [(letter, center.IsZero && sign > 0 ? Term.Sqrt(size) : center + sign * Term.Sqrt(size), $"{(center.IsZero ? sign < 0 ? "-" : "" : $"{center} {(sign < 0 ? "-" : "+")} ")}sqrt({size})")]))
                // A condition with this letter only can be decided.
                .Where(way => !others.Exists(other => Decide.SignOf(way.Put(TermOf(other.Polynomial))) is var sign && sign != Sign.Unknown && !other.Signs.HasFlag(sign switch { Sign.Negative => Signs.Negative, Sign.Zero => Signs.Zero, _ => Signs.Positive })))];
        }
        return null;

        List<Way>? With(char letter, PolynomialInNames value)
            => Ways([.. others.Select(one => one with { Polynomial = RootsWithLetters.Put(one.Polynomial, letter, value, work) })], work)?.Select(way => way with { Values = [(letter, TermOf(value), $"{value}"), .. way.Values] }).ToList();
    }

    // For g = m (letter - value) with a number m: the letter, the value and m.
    private static (char Letter, PolynomialInNames Value, Fraction Factor)? Linear(PolynomialInNames g)
    {
        foreach (var letter in g.Letters)
            if (g.Terms.Keys.All(term => term.Count(one => one == letter) < 2) && RootsWithLetters.Number(Coefficient(g, letter, 1)) is { } m) return (letter, -1 / m * Coefficient(g, letter, 0), m);
        return null;
    }

    // What this power of the letter is multiplied by.
    private static PolynomialInNames Coefficient(PolynomialInNames g, char letter, int power)
        => g.Terms.Where(term => term.Key.Count(one => one == letter) == power).Aggregate((PolynomialInNames)0, (sum, term) => sum + term.Key.Where(one => one != letter).Aggregate((PolynomialInNames)term.Value, (product, one) => product * PolynomialInNames.Letter(one)));

    private static Term TermOf(PolynomialInNames g)
        => g.IsZero ? 0 : g.Terms.Select(term => term.Key.Select(Term.Letter).Aggregate(term.Value == 1 && term.Key != "" ? null : (Term?)term.Value, (product, letter) => product is null ? letter : product * letter)!).Aggregate((sum, term) => sum + term);
}
