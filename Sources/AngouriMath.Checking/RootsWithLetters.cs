//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using static AngouriMath.Entity;

namespace AngouriMath.Checking;

/// <summary>Claims about all roots of a polynomial p that has other letters next to x, where the polynomial <paramref name="under"/> is not 0. All of it is about real numbers, or all of it about complex ones.</summary>
/// <remarks>
/// The engine writes sqrt(a) provided a >= 0, so there are two cases, each with a claim: with a >= 0 the roots are those in the answer, and with a &lt; 0 those without the condition.
/// It does not write all it assumes: b/a is the root of a x = b only for a that is not 0. So if a claim is not proved, it is tried with a condition more, and that is said.
/// For complex numbers there is no a >= 0, so a condition is only that a polynomial is 0, or that it is not.
/// </remarks>
internal sealed class RootsWithLetters(PolynomialInNames p, PolynomialInNames under, Translation translation, bool isComplex)
{
    private const int MostRoots = 40, MostConditions = 10, MostCases = 8;

    private readonly List<string> claims = [];
    // Where nothing is proved, such as "a = 0", and why.
    private readonly Dictionary<string, string> leftOut = [];

    /// <summary>When a condition of the answer holds: where all of a list hold. When it does not: where all of one of the other lists hold. Where a polynomial in Under is 0, it has no value.</summary>
    private sealed record Cases(List<Condition> Holds, List<List<Condition>> Fails, List<PolynomialInNames> Under);

    public Checked Check(List<Entity> answer)
    {
        var (roots, conditions) = (new List<(RootWithNames Number, Entity? Condition)>(), new Dictionary<Entity, Cases>());
        foreach (var (number, condition) in answer.Select(AnswerCheck.WithoutCondition))
        {
            var reader = new RootTranslation(translation);
            if (reader.Of(number) is not { } root) return AnswerCheck.NotChecked(reader.WhyNot!);
            if (!isComplex && Number(root.Radicand * root.Under) is { Sign: < 0 }) return AnswerCheck.NotChecked($"{number} is not a real number, and the claim is about real ones");
            roots.Add((root, condition));
            if (condition is null || conditions.ContainsKey(condition)) continue;
            if (Read(condition, reader) is not { } read) return AnswerCheck.NotChecked(reader.WhyNot ?? (isComplex ? $"the condition {condition} is not that two polynomials are equal, or not equal" : $"the condition {condition} does not compare two polynomials"));
            conditions[condition] = read;
        }
        if (roots.Count > MostRoots || conditions.Values.Sum(one => one.Holds.Count) > MostConditions) return AnswerCheck.NotChecked("it has too many numbers or conditions");

        List<Condition> always = [];
        if (Number(under) is null)
        {
            always.Add(new(under, Signs.NotZero));
            leftOut[Text(new(under, Signs.Zero))] = "the equation has no value";
        }
        foreach (var g in conditions.Values.SelectMany(one => one.Under))
        {
            always.Add(new(g, Signs.NotZero));
            leftOut.TryAdd(Text(new(g, Signs.Zero)), "a condition in the answer has no value");
        }
        // Each case is a list of what holds in it, and the conditions of the answer that are met.
        List<(List<Condition> Given, List<Entity> Met)> cases = [([], [])];
        foreach (var (condition, one) in conditions)
            cases = [.. cases.SelectMany(before => one.Fails.Select(fails => (before.Given.Concat(fails).ToList(), before.Met))
                .Prepend((before.Given.Concat(one.Holds).ToList(), [.. before.Met, condition])))];
        if (cases.Count > MostCases)
        {
            leftOut[string.Join(" or ", conditions.Keys.Select(one => $"not ({one})"))] = "it is not shown which roots there are";
            cases = [cases.Single(one => one.Met.Count == conditions.Count)];
        }

        Finding.Unknown? unknown = null;
        var isProved = false;
        foreach (var (all, met) in cases)
        {
            if (Together([.. always, .. all]) is not { } given) continue;
            var finding = Prove(given, [.. roots.Where(root => root.Condition is null || met.Contains(root.Condition)).Select(root => root.Number)]);
            if (finding is Finding.Refuted(var why)) return new(CheckStatus.Refuted, claims[^1] + Meaning, [], why);
            if (finding is not Finding.Unknown nothing) { isProved = true; continue; }
            unknown ??= nothing;
            if (cases.Count == 1) break;
            claims.RemoveAt(claims.Count - 1);
            leftOut.TryAdd(string.Join(" and ", given.Except(always).Select(Text)), "it is not shown which roots there are");
        }
        if (!isProved) return new(CheckStatus.NotChecked, string.Join("; and ", claims) + Meaning, [], unknown?.Reason ?? "the conditions exclude each other");
        return new(leftOut.Count == 0 ? CheckStatus.Proved : CheckStatus.ProvedInPart, string.Join("; and ", claims) + Meaning, [.. leftOut.Select(part => $"{part.Key}: {part.Value}")], "");
    }

    /// <summary>The same with one condition for a and -2a, and without those that hold for all numbers. Null if they exclude each other, such as a >= 0 and -a > 0.</summary>
    private static List<Condition>? Together(List<Condition> conditions)
    {
        var all = new List<Condition>();
        foreach (var one in conditions)
        {
            if (Number(one.Polynomial) is { } number)
            {
                if (!one.Signs.HasFlag(number.Sign < 0 ? Signs.Negative : number.IsZero ? Signs.Zero : Signs.Positive)) return null;
                continue;
            }
            var k = all.FindIndex(other => one.Polynomial.Over(other.Polynomial) is not null);
            if (k < 0) { all.Add(one); continue; }
            var isTurned = one.Polynomial.Over(all[k].Polynomial)!.Value.Sign < 0;
            var signs = !isTurned ? one.Signs : one.Signs & Signs.Zero | (one.Signs.HasFlag(Signs.Negative) ? Signs.Positive : Signs.None) | (one.Signs.HasFlag(Signs.Positive) ? Signs.Negative : Signs.None);
            all[k] = all[k] with { Signs = all[k].Signs & signs };
            if (all[k].Signs == Signs.None) return null;
        }
        return all;
    }

    private string Kind => isComplex ? "complex" : "real";

    private string Meaning => translation.Meaning is { Length: > 0 } meaning ? $". Here {meaning}" : "";

    /// <summary>Tries the claim as it is, then with a highest coefficient that is not 0, and then only where each number has a real value.</summary>
    private Finding Prove(List<Condition> given, List<RootWithNames> roots)
    {
        var highest = p.HighestCoefficient();
        (Condition Condition, string Why)[][] more =
        [
            [],
            [(new(highest, Signs.NotZero), $"{highest} is the highest coefficient of {p}")],
            [.. roots.SelectMany(root => new (Condition, string)[]
            {
                (new(root.Below, Signs.NotZero), $"{root} has no value"),
                (new(root.Under, Signs.NotZero), $"{root} has no value"),
                (new(root.Radicand * root.Under, Signs.AtLeastZero), $"{root} is not a real number")
            }.Take(isComplex ? 2 : 3))]
        ];
        var added = new List<(Condition Condition, string Why)>();
        Finding? finding = null;
        foreach (var step in more)
        {
            var before = added.Count;
            foreach (var one in step)
                if (Number(one.Condition.Polynomial) is null && !given.Concat(added.Select(other => other.Condition)).Any(other => Follows(one.Condition, other))) added.Add(one);
            if (finding is not null && added.Count == before) continue;
            finding = Check(added);
            if (finding is Finding.Proved) break;
        }
        // What is not needed is not said.
        if (finding is Finding.Proved)
            foreach (var one in added.ToList())
                if (added.Count > 1 && Check([.. added.Where(other => other != one)]) is Finding.Proved) added.Remove(one);

        var conditions = given.Concat(added.Select(one => one.Condition)).Select(Text).Distinct().ToList();
        var letters = translation.Letters.Order().ToList();
        claims.Add((letters.Count == 0 ? "" : $"for all {Kind} {string.Join(", ", letters)}{(conditions.Count == 0 ? "" : $" with {string.Join(" and ", conditions)}")}, ")
            + (roots.Count == 0 ? $"{p} = 0 has no {Kind} roots" : $"the {Kind} roots of {p} = 0 are exactly: {string.Join("; ", roots.Distinct())}"));
        if (finding is Finding.Proved)
            foreach (var (condition, why) in added) leftOut.TryAdd(Text(condition with { Signs = Signs.All & ~condition.Signs }), why);
        return finding!;

        Finding Check(List<(Condition Condition, string Why)> with) => ForNumbers(p, [.. given, .. with.Select(one => one.Condition)], roots);
    }

    /// <summary>Asks the kernel. The condition b = 0 is not one that it can use, so 0 is written for b first, which says the same.</summary>
    private Finding ForNumbers(PolynomialInNames p, List<Condition> conditions, List<RootWithNames> roots)
    {
        foreach (var equal in conditions.Where(one => one.Signs == Signs.Zero))
            foreach (var name in equal.Polynomial.Letters)
            {
                // The polynomial is c b + d, with a number c that is not 0, and with d without b. So b is -d/c.
                var d = Put(equal.Polynomial, name, 0);
                if ((equal.Polynomial - d).Over(PolynomialInNames.Letter(name)) is not { } c) continue;
                PolynomialInNames With(PolynomialInNames g) => Put(g, name, -1 / c * d);
                return Together([.. conditions.Where(one => one != equal).Select(one => one with { Polynomial = With(one.Polynomial) })]) is not { } others
                    ? new Finding.Unknown("the conditions exclude each other")
                    : ForNumbers(With(p), others, [.. roots.Select(root => new RootWithNames(With(root.Center), With(root.Factor), With(root.Radicand), With(root.Under), With(root.Below)))]);
            }
        if (p.IsZero || roots.Any(root => root.Below.IsZero || root.Under.IsZero)) return new Finding.Unknown("each number is a root, or one of those in the answer has no value");
        if (!isComplex) return RootSetWithNames.CheckReal(p, conditions, roots);
        return conditions.Find(one => one.Signs != Signs.NotZero) is { } other ? new Finding.Unknown($"the kernel has no condition such as {Text(other)} for complex numbers")
            : RootSetWithNames.Check(p, [.. conditions.Select(one => one.Polynomial)], roots);
    }

    private static PolynomialInNames Put(PolynomialInNames g, char name, PolynomialInNames value)
        => g.Terms.Aggregate((PolynomialInNames)0, (all, term) => all + term.Key.Aggregate((PolynomialInNames)term.Value, (product, letter) => product * (letter == name ? value : PolynomialInNames.Letter(letter))));

    /// <summary>Whether a holds wherever b does, as the polynomials differ by a number only.</summary>
    private static bool Follows(Condition a, Condition b)
        => a.Polynomial.Over(b.Polynomial) is { IsZero: false } k && (k.Sign > 0 || a.Signs == Signs.NotZero) && (b.Signs & ~a.Signs) == 0;

    private Cases? Read(Entity condition, RootTranslation reader)
    {
        switch (condition)
        {
            // It does not hold where a does not, and where a does and b does not.
            case Andf(var a, var b): return Read(a, reader) is { } one && Read(b, reader) is { } other
                ? new([.. one.Holds, .. other.Holds], [.. one.Fails, .. other.Fails.Select(fails => (List<Condition>)[.. one.Holds, .. fails])], [.. one.Under, .. other.Under]) : null;
            case Notf(var a): return Read(a, reader) is { Fails: [var fails] } not ? new(fails, [not.Holds], not.Under) : null;
            case Equalsf(var a, var b): return Compare(a, b, Signs.Zero);
            case Greaterf(var a, var b) when !isComplex: return Compare(a, b, Signs.Positive);
            case GreaterOrEqualf(var a, var b) when !isComplex: return Compare(a, b, Signs.AtLeastZero);
            case Lessf(var a, var b) when !isComplex: return Compare(a, b, Signs.Negative);
            case LessOrEqualf(var a, var b) when !isComplex: return Compare(a, b, Signs.AtMostZero);
            default: return null;
        }

        // Each side has to be a real number by itself. For a = -1 the difference of sqrt(a) and sqrt(a) is 0, but sqrt(a) >= sqrt(a) has no value.
        Cases? Compare(Entity a, Entity b, Signs signs)
        {
            if (reader.Of(a) is not { Factor.IsZero: true } || reader.Of(b) is not { Factor.IsZero: true } || reader.Of(a - b) is not { Factor.IsZero: true } number) return null;
            // n/q has the sign of n q.
            var g = number.Center * number.Below;
            List<PolynomialInNames> under = Number(number.Below) is null ? [number.Below] : [];
            // Such as a^2 + b^2 >= 0: then +sqrt(a^2 + b^2) and -sqrt(a^2 + b^2) are the real roots of x^2 = a^2 + b^2 for all numbers.
            return signs == Signs.AtLeastZero && RootSetWithNames.CheckReal(PolynomialInNames.Letter(PolynomialInNames.X) * PolynomialInNames.Letter(PolynomialInNames.X) - g, [], [new(0, 1, g, 1, 1), new(0, -1, g, 1, 1)]) is Finding.Proved
                ? new([], [], under) : new([new(g, signs)], [[new(g, Signs.All & ~signs)]], under);
        }
    }

    private static Kernel.Rational? Number(PolynomialInNames g) => g.Over(1);

    private static string Text(Condition condition) => $"{condition.Polynomial} {condition.Signs switch { Signs.Zero => "=", Signs.NotZero => "!=", Signs.Negative => "<", Signs.Positive => ">", Signs.AtMostZero => "<=", _ => ">=" }} 0";
}
