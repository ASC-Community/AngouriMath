//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using AngouriMath.Kernel;
using static AngouriMath.Entity;

namespace AngouriMath.Checking;

/// <summary>Claims about all roots of a polynomial p that has other letters next to x, where the polynomial <paramref name="under"/> is not 0 and <paramref name="inRoot"/> is at least 0. All of it is about real numbers, or all of it about complex ones.</summary>
/// <remarks>
/// The engine writes sqrt(a) provided a >= 0, so there are two cases, each with a claim: with a >= 0 the roots are those in the answer, and with a &lt; 0 those without the condition.
/// It does not write all it assumes: b/a is the root of a x = b only for a that is not 0. So if a claim is not proved, it is tried with a condition more, and that is said.
/// For complex numbers there is no a >= 0, so a condition is only that a polynomial is 0, or that it is not.
/// </remarks>
internal sealed class RootsWithLetters(PolynomialInNames p, PolynomialInNames under, PolynomialInNames inRoot, Translation translation, bool isComplex)
{
    private const int MostRoots = 40, MostConditions = 10, MostCases = 8;
    // It holds for no numbers.
    private static readonly Condition Never = new(1, Signs.Zero);

    // In microseconds, for all that is written in the place of letters. A power such as a^99 with a sum for a can have millions of terms.
    private readonly Work work = new(1_000_000);
    private readonly List<string> claims = [];
    // Where nothing is proved, such as "a = 0", and why.
    private readonly Dictionary<string, string> leftOut = [];

    /// <summary>When a condition of the answer holds: where all of a list hold. When it does not: where all of one of the other lists hold. Where a polynomial in Under is 0, it has no value.</summary>
    internal sealed record Cases(List<Condition> Holds, List<List<Condition>> Fails, List<PolynomialInNames> Under);

    public Checked Check(List<Entity> answer)
    {
        var (roots, conditions, forConditions) = (new List<(RootWithNames Number, Entity? Condition)>(), new Dictionary<Entity, Cases>(), new Work(AnswerCheck.MostWork));
        foreach (var (number, condition) in answer.Select(AnswerCheck.WithoutCondition))
        {
            var reader = new RootTranslation(translation);
            if (reader.Of(number) is not { } root) return AnswerCheck.NotChecked(reader.WhyNot!);
            if (!isComplex && Number(root.Radicand * root.Under) is { Sign: < 0 }) return AnswerCheck.NotChecked($"{Translation.Text(number)} is not a real number, and the claim is about real ones");
            roots.Add((root, condition));
            if (condition is null || conditions.ContainsKey(condition)) continue;
            if (Read(condition, reader, forConditions, isComplex) is not { } read) return AnswerCheck.NotChecked(reader.WhyNot ?? $"the condition {Translation.Text(condition)} {(isComplex ? "is not that two polynomials are equal, or not equal" : "does not compare two polynomials")}");
            conditions[condition] = read;
        }
        if (roots.Count > MostRoots || conditions.Values.Sum(one => one.Holds.Count) > MostConditions) return AnswerCheck.NotChecked("it has too many numbers or conditions");

        List<Condition> always = [];
        if (Number(under) is null)
        {
            always.Add(new(under, Signs.NotZero));
            leftOut[Text(new(under, Signs.Zero))] = "the equation has no value";
        }
        if (!IsAlways(inRoot, Signs.AtLeastZero, forConditions))
        {
            always.Add(new(inRoot, Signs.AtLeastZero));
            leftOut[Text(new(inRoot, Signs.Negative))] = "the sides of the equation are not real numbers";
        }
        foreach (var g in conditions.Values.SelectMany(one => one.Under))
        {
            always.Add(new(g, Signs.NotZero));
            leftOut.TryAdd(Text(new(g, Signs.Zero)), "a condition in the answer has no value");
        }
        // Each case is a list of what holds in it, and the conditions of the answer that are met. Those in which the conditions exclude each other are left away.
        List<(List<Condition> Given, List<Entity> Met)> cases = [([], [])];
        foreach (var (condition, one) in conditions)
            cases = [.. cases.SelectMany(before => one.Fails.Select(fails => (Given: before.Given.Concat(fails).ToList(), before.Met))
                .Prepend((Given: before.Given.Concat(one.Holds).ToList(), [.. before.Met, condition])).Where(next => WithoutEquations([.. always, .. next.Given]) is not null))];
        if (cases.Count > MostCases)
        {
            leftOut[string.Join(" or ", conditions.Values.Where(one => one.Holds.Count > 0).Select(one => $"not ({string.Join(" and ", one.Holds.Select(Text))})"))] = "it is not shown which roots there are";
            cases = [(conditions.Values.SelectMany(one => one.Holds).ToList(), [.. conditions.Keys])];
            if (WithoutEquations([.. always, .. cases[0].Given]) is null) return AnswerCheck.NotChecked($"with its conditions there are more than {MostCases} cases");
        }

        (string Claim, string Why)? unknown = null;
        var isProved = false;
        foreach (var (all, met) in cases)
        {
            if (Together([.. always, .. all]) is not { } given) continue;
            var finding = Prove(given, [.. roots.Where(root => root.Condition is null || met.Contains(root.Condition)).Select(root => root.Number)]);
            if (finding is Finding.Refuted(var why)) return new(CheckStatus.Refuted, claims[^1], [], why);
            if (finding is not Finding.Unknown nothing) { isProved = true; continue; }
            unknown ??= (claims[^1], nothing.Reason);
            claims.RemoveAt(claims.Count - 1);
            leftOut.TryAdd(string.Join(" and ", given.Except(always).Select(Text)), "it is not shown which roots there are");
        }
        if (!isProved) return unknown is var (claim, whyNot) ? new(CheckStatus.NotChecked, claim, [], whyNot) : AnswerCheck.NotChecked("the conditions exclude each other");
        return new(leftOut.Count == 0 ? CheckStatus.Proved : CheckStatus.ProvedInPart, string.Join("; and ", claims), [.. leftOut.Select(part => $"{part.Key}: {part.Value}")], "");
    }

    /// <summary>The same with one condition for a and -2a, and without those that hold for all numbers. Null if they exclude each other, such as a >= 0 and -a > 0.</summary>
    internal static List<Condition>? Together(List<Condition> conditions)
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
        if (WithoutEquations(conditions) is not var (others, values)) return new Finding.Unknown("the conditions exclude each other");
        foreach (var (name, value) in values)
        {
            PolynomialInNames With(PolynomialInNames g) => Put(g, name, value, work);
            (p, roots) = (With(p), [.. roots.Select(root => new RootWithNames(With(root.Center), With(root.Factor), With(root.Radicand), With(root.Under), With(root.Below)))]);
        }
        // Then some polynomials are 0 that are not, and a case can be missing. So nothing is proved from here on: the work is counted for all cases together, and they are made first.
        if (work.TooMuch) return new Finding.Unknown("it is too long");
        if (p.IsZero || roots.Any(root => root.Below.IsZero || root.Under.IsZero)) return new Finding.Unknown("each number is a root, or one of those in the answer has no value");
        if (!isComplex) return WithAllLetters(RootSetWithNames.CheckReal(p, others, roots), values);
        return others.Find(one => one.Signs != Signs.NotZero) is { } other ? new Finding.Unknown($"the kernel has no condition such as {Text(other)} for complex numbers")
            : WithAllLetters(RootSetWithNames.Check(p, [.. others.Select(one => one.Polynomial)], roots), values);
    }

    /// <summary>The conditions without those that say what a letter is, such as a = c^2, and these letters with their values, in which later ones can be. Null if the conditions exclude each other.</summary>
    private (List<Condition> Others, List<(char Name, PolynomialInNames Value)> Values)? WithoutEquations(List<Condition> conditions)
    {
        var values = new List<(char, PolynomialInNames)>();
        while (true)
        {
            if (Together(conditions) is not { } all) return null;
            conditions = all;
            if (Next() is not var (equal, name, value)) return (conditions, values);
            conditions = [.. conditions.Where(one => one != equal).Select(one => one with { Polynomial = Put(one.Polynomial, name, value, work) })];
            values.Add((name, value));
        }

        (Condition, char, PolynomialInNames)? Next()
        {
            foreach (var equal in conditions.Where(one => one.Signs == Signs.Zero))
                foreach (var name in equal.Polynomial.Letters)
                {
                    // The polynomial is c b + d, with a number c that is not 0, and with d without b. So b is -d/c.
                    var d = Put(equal.Polynomial, name, 0, work);
                    if ((equal.Polynomial - d).Over(PolynomialInNames.Letter(name)) is { } c) return (equal, name, -1 / c * d);
                }
            return null;
        }
    }

    internal static PolynomialInNames Put(PolynomialInNames g, char name, PolynomialInNames value, Work work)
        => g.Terms.Aggregate((PolynomialInNames)0, (all, term) => work.Plus(all, term.Key.Aggregate((PolynomialInNames)term.Value, (product, letter) => work.Times(product, letter == name ? value : PolynomialInNames.Letter(letter)))));

    /// <summary>A refutation with a number for each letter of the claim. The kernel gives one only for those that it got: not for a letter that was replaced, nor for one that is in no polynomial any more. The latter can be any number.</summary>
    private Finding WithAllLetters(Finding finding, List<(char Name, PolynomialInNames Value)> values)
    {
        if (finding is not Finding.Refuted(var why) || translation.Letters == "") return finding;
        // The kernel says it in words only, as "for a = 1, b = 1/2: ...". A test holds on to these words.
        var end = why.StartsWith("for ", StringComparison.Ordinal) ? why.IndexOf(": ", StringComparison.Ordinal) : -1;
        var at = translation.Letters.ToDictionary(letter => letter, _ => (Kernel.Rational)0);
        if (end > 0)
            foreach (var one in why[4..end].Split(", "))
                at[one[0]] = one[4..].Split('/') is [var above, var below] ? new(BigInteger.Parse(above, CultureInfo.InvariantCulture), BigInteger.Parse(below, CultureInfo.InvariantCulture)) : new(BigInteger.Parse(one[4..], CultureInfo.InvariantCulture), 1);
        foreach (var (name, value) in Enumerable.Reverse(values)) at[name] = value.At(letter => new(at[letter])).At(0);
        return new Finding.Refuted($"for {string.Join(", ", at.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} = {pair.Value}"))}: {(end > 0 ? why[(end + 2)..] : why)}");
    }

    /// <summary>Whether a holds wherever b does, as the polynomials differ by a number only.</summary>
    private static bool Follows(Condition a, Condition b)
        => a.Polynomial.Over(b.Polynomial) is { IsZero: false } k && (k.Sign > 0 || a.Signs == Signs.NotZero) && (b.Signs & ~a.Signs) == 0;

    /// <summary>When a condition holds. Null if it does not compare fractions of polynomials.</summary>
    internal static Cases? Read(Entity condition, RootTranslation reader, Work work, bool isComplex = false)
    {
        switch (condition)
        {
            // It does not hold where a does not, and where a does and b does not.
            case Andf(var a, var b): return Read(a, reader, work, isComplex) is { } one && Read(b, reader, work, isComplex) is { } other
                ? new([.. one.Holds, .. other.Holds], [.. one.Fails, .. other.Fails.Select(fails => (List<Condition>)[.. one.Holds, .. fails])], [.. one.Under, .. other.Under]) : null;
            case Notf(var a): return Read(a, reader, work, isComplex) switch
            {
                { Fails: [] } always => new([Never], [[]], always.Under),
                { Fails: [var fails] } not => new(fails, [not.Holds], not.Under),
                _ => null
            };
            case Entity.Boolean(var holds): return holds ? new([], [], []) : new([Never], [[]], []);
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
            return !isComplex && IsAlways(g, signs, work) ? new([], [], under) : !isComplex && IsAlways(g, Signs.All & ~signs, work) ? new([Never], [[]], under) : new([new(g, signs)], [[new(g, Signs.All & ~signs)]], under);
        }
    }

    // What the kernel has said to IsAlways, for each question with its work.
    private static readonly ConditionalWeakTable<Work, Dictionary<(PolynomialInNames, Signs), bool>> Known = [];

    /// <summary>Whether it is shown that g has one of these signs for all real numbers. If there was too much work, it is not.</summary>
    /// <remarks>
    /// Such as a^2 + b^2 >= 0: then +sqrt(a^2 + b^2) and -sqrt(a^2 + b^2) are the real roots of x^2 = a^2 + b^2 for all numbers. And a^2 + 1 > 0, as x^2 = -a^2 - 1 has none.
    /// Here x is a new letter. If it is in g already, nothing is shown.
    /// </remarks>
    internal static bool IsAlways(PolynomialInNames g, Signs signs, Work work)
    {
        if (signs is Signs.Zero or Signs.NotZero || g.Letters.Contains(PolynomialInNames.X)) return false;
        // For most questions one of a few small numbers has another sign. The kernel can take a second to find that.
        var letters = g.Letters.ToList();
        if (!work.Allows(9 * g.Terms.Keys.Sum(term => term.Length + 1.0), 0)
            || Enumerable.Range(0, 9).Any(row => !Given.Hold([new(g, signs)], letter => LeftOut.Numbers[row * (letters.IndexOf(letter) + 1) % 9]))) return false;
        // The same is asked again for many places. That is remembered for one question only, as each has its own work.
        var known = Known.GetOrCreateValue(work);
        if (known.TryGetValue((g, signs), out var before)) return before;
        var (size, x) = (signs.HasFlag(Signs.Negative) ? -1 * g : g, PolynomialInNames.Letter(PolynomialInNames.X));
        return known[(g, signs)] = signs.HasFlag(Signs.Zero) && IsProved(x * x - size, new(0, 1, size, 1, 1), new(0, -1, size, 1, 1)) || IsProved(x * x + size);

        bool IsProved(PolynomialInNames p, params RootWithNames[] claimed)
        {
            var (finding, more) = (RootSetWithNames.CheckReal(p, [], claimed), Math.Pow(4.5, letters.Count));
            // About the microseconds that it took, measured with one to eight letters. After about 0.8 seconds the kernel stops by itself.
            work.Allows(Math.Min(finding switch { Finding.Proved => 20 * more, Finding.Refuted => 80 * more, _ => 100_000 + 80 * more }, 800_000), 0);
            return finding is Finding.Proved;
        }
    }

    internal static Kernel.Rational? Number(PolynomialInNames g) => g.Over(1);

    private static string Text(Condition condition) => $"{condition.Polynomial} {condition.Signs switch { Signs.Zero => "=", Signs.NotZero => "!=", Signs.Negative => "<", Signs.Positive => ">", Signs.AtMostZero => "<=", _ => ">=" }} 0";
}
