//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using AngouriMath.Kernel;
using static AngouriMath.Entity;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    private const int MostParts = 16;
    /// <summary>The work for the conditions and for the places without a value, of all cases together. It takes some seconds. If there is more, it is not <see cref="CheckStatus.Proved"/>.</summary>
    internal const int MostWork = 5_000_000;

    // If the conditions say what x is, it is in none of the terms any more. The kernel names a number for it all the same, and that is not the right one.
    private static string WithTheRightX(string reason, Given.Way way)
    {
        if (way.Values.Find(value => value.Letter == 'x') is not { Text: { } text, Value: var value }) return reason;
        // The kernel gives the numbers in words only, as "for x = 2, a = 1/2 f is larger". A test holds on to these words.
        var at = Regex.Matches(reason, @"([a-zA-Z]) = (-?\d+)/?(\d*)").ToDictionary(one => one.Groups[1].Value[0], one => new Kernel.Rational(BigInteger.Parse(one.Groups[2].Value, CultureInfo.InvariantCulture), one.Groups[3].Value is "" ? 1 : BigInteger.Parse(one.Groups[3].Value, CultureInfo.InvariantCulture)));
        return new Regex("x = [^ ,]+").Replace(reason, $"x = {way.At('x', at)?.ToString() ?? (LeftOut.Parts(value).Any(part => part is Term.Variable) ? $"{LeftOut.With(way.Put(value), letter => at[letter], [])}" : text)}", 1);
    }

    /// <summary>What an entity is where all of the conditions given hold. If there is no value, it has none there. If there is a reason, it is not known what it is.</summary>
    /// <param name="Value">One of the cases, without its condition.</param><param name="Given">The conditions.</param><param name="Dropped">Conditions that are not used. The claim is made without them.</param><param name="WhyNot">The reason.</param>
    private sealed record Case(Entity? Value, List<Condition> Given, List<Entity> Dropped, string WhyNot = "");

    /// <summary>One claim for each case of an answer, such as "arctan(x/sqrt(a))/sqrt(a) provided a > 0, -1/x provided a = 0".</summary>
    /// <remarks>
    /// A piecewise is the first of its cases whose condition holds. So each case is given its condition, and that none of the conditions before it holds. "e provided c" has one case.
    /// The engine is not asked about a condition, and it is not believed that these are all cases: the part where no condition holds is looked at too.
    ///
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, take real numbers for the letters for which the engine has a real value for all that is compared. Then one of the claims is about these numbers.
    /// Proof. All numbers are cut into parts: where a condition holds, where it does not, and where it has a division by 0. A part is left away only in one of these cases:
    /// - There are no numbers in it. <see cref="Given.Of"/> shows that. If it is not shown, the kernel finds no example, and then the part is named.
    /// - The engine has no real value in it for one of the two sides: <see cref="LeftOut.CanBeReal"/>. If the other side can have one, the part is named. For an antiderivative only f counts here.
    /// Theorem. If the status is <see cref="CheckStatus.Refuted"/>, one of the claims is false for the numbers in the reason. Proof. The kernel shows that the conditions hold for them. So the engine has this case there.
    ///
    /// The conditions of an antiderivative are not used if x is in them. A claim about F' at each x of a case would say nothing about F at the x where the next case begins, and F can jump there.
    /// </remarks>
    private static Checked InCases(string x, (Entity Entity, string Name) left, (Entity Entity, string Name) right, bool isAntiderivative, Func<string, Term, Term, string> claimOf, Func<Term, Term, string, Given.Way, Finding> ask)
    {
        Translation New() => new(x, left.Entity, right.Entity);
        return InLetters(InCases(New, x, left, right, isAntiderivative, claimOf, ask, new Work(MostWork)), New());
    }

    /// <summary>The same with letters that are given, and without their meaning.</summary>
    /// <param name="New">Each part has its own translation, as one that has refused something refuses all that follows. The letters are the same in all of them.</param><param name="x">The name of the x of the kernel. Null if the claim is about the other letters only.</param>
    /// <param name="left">One side.</param><param name="right">The other side.</param><param name="isAntiderivative">Whether the left side is F, and the right one f.</param>
    /// <param name="claimOf">The text of the claim for some numbers.</param><param name="ask">The question to the kernel.</param><param name="work">What is counted.</param>
    private static Checked InCases(Func<Translation> New, string? x, (Entity Entity, string Name) left, (Entity Entity, string Name) right, bool isAntiderivative, Func<string, Term, Term, string> claimOf, Func<Term, Term, string, Given.Way, Finding> ask, Work work)
    {
        var (proved, open, leftOut) = (new List<string>(), new List<(string Where, Checked Result)>(), new List<string>());
        foreach (var (s, given1, dropped1, why1) in CasesOf(left.Entity, [], work, Read))
            foreach (var (t, given2, dropped2, why2) in CasesOf(right.Entity, [], work, Read))
            {
                if (Given.Of([.. given1, .. given2], work) is not { } given) continue;
                var (where, translation) = (given.Text == "" ? "" : $"with {given.Text}: ", New());
                // If it is not known what a side is, or if it cannot be read, it can have a value.
                bool HasValue(Entity? e, string why) => e is null ? why != "" : where == "" || New() is var its && (its.Of(e) is null || LeftOut.CanBeReal(e, its, given));
                var (hasS, hasT) = (HasValue(s, why1), HasValue(t, why2));
                // Such as a = 0 and b = 0 for f = 1/(a x^2 + b): an antiderivative does not have to say anything there.
                if (!hasT && (isAntiderivative || !hasS)) continue;
                if (!hasS || !hasT)
                {
                    // Not for a^2 = 2 and a^3 != 2 a, as there are no such numbers.
                    if (given.Ways(true) is not []) leftOut.Add($"{where}{(hasS ? right.Name : left.Name)} has no value");
                }
                else if (s is null || t is null) open.Add((where, NotChecked(s is null ? why1 : why2)));
                else if (translation.Of(s) is not { } termOfS || translation.Of(t) is not { } termOfT) open.Add((where, NotChecked(translation.WhyNot!)));
                else if (given.Ways(false) is not { } ways) open.Add((where, NotChecked("it is not shown for which numbers this holds")));
                else
                {
                    // Such as a = sqrt(2) and b = sqrt(2) for 1/(a b - 2): there is nothing to ask then.
                    bool HasNone(Term side, Given.Way way) => way.Values.Count > 0 && LeftOut.HasNoValue(way.Put(side));
                    var nowhere = ways.FindAll(way => HasNone(termOfS, way) ? !HasNone(termOfT, way) : !isAntiderivative && HasNone(termOfT, way));
                    leftOut.AddRange(nowhere.Select(way => $"with {way.Text}: {(HasNone(termOfS, way) ? left.Name : right.Name)} has no value"));
                    ways = [.. ways.Except(nowhere)];
                    // The same for all ways.
                    var missing = new Lazy<List<string>>(() => LeftOut.Of(translation, x, (s, termOfS, left.Name), (t, termOfT, right.Name), isAntiderivative, given, ways, nowhere, work));
                    foreach (var way in ways)
                    {
                        var (free, l, r, with) = (way.Free(x is null ? translation.Letters : translation.Letters.Prepend('x')), way.Put(termOfS), way.Put(termOfT), way.Text == "" ? "" : $"with {way.Text}");
                        var result = WithoutMeaning(ask(l, r, string.Concat(free.Where(letter => letter != 'x')), way), claimOf(free.Count == 0 ? way.Text : $"every real {string.Join(", ", free)} {with}".TrimEnd(), l, r), translation,
                            [.. dropped1, .. dropped2], () => [.. missing.Value]);
                        if (result.Status == CheckStatus.Refuted) return result with { Reason = WithTheRightX(result.Reason, x is null ? way with { Values = [('x', l, $"{l}")] } : way) };
                        if (result.Status < CheckStatus.ProvedInPart) { open.Add((with == "" ? "" : $"{with}: ", result)); continue; }
                        proved.Add(result.Claim);
                        leftOut.AddRange(result.LeftOut.Select(part => where + part));
                    }
                }
            }
        if (proved.Count == 0 && open.Count == 0) return NotChecked("there are no numbers for which the conditions hold and all of it has a value");
        if (work.TooMuch) leftOut.Add("not all places without a value were looked at");
        var first = proved.Count > 0 ? null : open.MinBy(part => part.Result.Status).Result;
        leftOut.AddRange(open.Where(part => part.Result != first).Select(part => $"{part.Where}{(part.Result.Status == CheckStatus.CheckedByNumbers ? "compared by numbers only" : "nothing is shown")}, as {part.Result.Reason}"));
        return first is null ? new(leftOut.Count == 0 ? CheckStatus.Proved : CheckStatus.ProvedInPart, string.Join("; and ", proved), [.. leftOut.Distinct()], "") : first with { LeftOut = [.. leftOut.Concat(first.LeftOut).Distinct()] };

        RootsWithLetters.Cases? Read(Entity condition, out string whyNot)
        {
            var read = RootsWithLetters.Read(condition, new(New()), work);
            var hasX = isAntiderivative && read is not null && read.Holds.Concat(read.Fails.SelectMany(fail => fail)).Select(one => one.Polynomial).Concat(read.Under).Any(p => p.Letters.Contains('x'));
            whyNot = $"the condition {Translation.Text(condition)} {(hasX ? $"is about {x}" : "does not compare two polynomials")}";
            return hasX ? null : read;
        }
    }

    // When a condition holds, or null and why it is not known.
    private delegate RootsWithLetters.Cases? ReadCondition(Entity condition, out string whyNot);

    /// <summary>The cases of an entity, one after another. Together they are about all numbers for which the given conditions hold.</summary>
    private static IEnumerable<Case> CasesOf(Entity e, List<Condition> given, Work work, ReadCondition read)
    {
        if (e is not (Providedf or Piecewise)) { yield return new(e, given, []); yield break; }
        // The parts in which none of the conditions so far holds.
        List<List<Condition>> parts = [given];
        foreach (var (value, condition) in e is Piecewise all ? all.Cases : [(Providedf)e])
        {
            // Without its condition an answer says more. So if that is proved, the answer is right where the condition holds. A piecewise is another case there.
            if (read(condition, out var whyNot) is not { } its)
            {
                foreach (var part in parts)
                    if (e is Piecewise) yield return new(null, part, [], whyNot);
                    else foreach (var one in CasesOf(value, part, work, read)) yield return one with { Dropped = [condition, .. one.Dropped] };
                yield break;
            }
            List<Condition> hasValue = [.. its.Under.Select(under => new Condition(under, Signs.NotZero))];
            foreach (var part in parts)
            {
                foreach (var inside in CasesOf(value, [.. part, .. hasValue, .. its.Holds], work, read)) yield return inside;
                foreach (var under in its.Under) yield return new(null, [.. part, new(under, Signs.Zero)], [], $"the condition {Translation.Text(condition)} has a division by 0");
            }
            parts = [.. parts.SelectMany(part => its.Fails.Select(fail => (List<Condition>)[.. part, .. hasValue, .. fail])).Where(part => Given.Of(part, work) is not null)];
            if (parts.Count <= MostParts) continue;
            yield return new(null, given, [], $"it has more than {MostParts} parts");
            yield break;
        }
        foreach (var part in parts) yield return new(null, part, []);
    }
}
