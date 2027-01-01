//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>Claims about the solutions of an equation with other letters than x that is not one between polynomials, such as sqrt(x) = a.</summary>
    /// <remarks>
    /// A solution is a real number for which both sides have a real value, and these are equal, as in <see cref="Solutions"/>. Here the numbers are terms with letters, each with a condition.
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, take any real numbers for the letters. Then the numbers of the answer whose conditions hold are the solutions.
    /// If it is <see cref="CheckStatus.ProvedInPart"/>, this holds where nothing in <see cref="Checked.LeftOut"/> is the case. If it is <see cref="CheckStatus.Refuted"/>, the answer is wrong for the numbers in the reason.
    /// Proof.
    /// - Each number. The kernel gets both sides with the number in the place of x, and shows that they are equal wherever the condition holds and both have a value. Where a side has none, the number is no solution: <see cref="InCases(Func{Translation}, string, ValueTuple{Entity, string}, ValueTuple{Entity, string}, bool, Func{string, Term, Term, string}, Func{Term, Term, string, Given.Way, Finding}, Work)"/> reads the condition, and names such places. It looks at polynomials only, and <see cref="WithoutValue"/> at the rest.
    /// - No other number. Each solution is a <see cref="CandidatesWithLetters">candidate</see>. For each of these the letters are cut into parts, see <see cref="WhereNotShown"/>: in one part a number of the answer is shown to be the same, in others it is shown to be no solution, and the rest is named.
    /// - Refuted. Either the kernel has numbers for which a number of the answer is no solution, or some numbers are put in the place of the letters, and <see cref="Solutions"/> refutes the answer to that equation.
    /// </remarks>
    private sealed class SolutionsWithLetters(Entity left, Entity right, Variable x, Func<Translation> New)
    {
        private const int MostNumbers = 40, MostOpen = 16, MostPlaces = 5, MostRows = 12;

        // One number of the answer, and when its condition holds.
        private sealed record One(Term Term, RootsWithLetters.Cases When);

        // For all that is asked.
        private readonly Work work = new(MostWork);
        private readonly Translation translation = New();
        private Term l = 0, r = 0;

        public Checked Check(List<Entity> answer)
        {
            if (translation.Of(left) is not { } termOfLeft || translation.Of(right) is not { } termOfRight) return NotChecked(translation.WhyNot!);
            if (answer.Count > MostNumbers) return NotChecked($"it has more than {MostNumbers} numbers");
            (l, r) = (termOfLeft, termOfRight);
            var numbers = new List<One>();
            var (shown, leftOut, whyNoNumber) = (new List<string>(), new List<string>(), "");
            foreach (var (number, condition) in answer.Select(WithoutCondition))
            {
                var its = New();
                var term = its.Of(number);
                // If a condition cannot be read, the claim is made without it, and says so.
                var when = condition is null ? null : RootsWithLetters.Read(condition, new(New()), work);
                // Such as a^2 < 0: then the number is never in the answer.
                if (when is not null && Given.Of(Holding(when), work) is null) continue;
                if (term is not null) numbers.Add(new(term, when ?? new([], [], [])));
                var result = term is null ? NotChecked(its.WhyNot!) : IsSolution(number, condition);
                if (result.Status == CheckStatus.Refuted) return result with { Claim = $"a real solution of {l} = {r} is: {result.Claim}" };
                if (result.Status >= CheckStatus.ProvedInPart) { shown.Add(result.Claim); leftOut.AddRange(result.LeftOut.Concat(WithoutValue(numbers[^1]))); continue; }
                if (whyNoNumber == "") whyNoNumber = result.Reason;
                leftOut.Add($"whether {translation.TextOf(number)} is a solution: {result.Reason}");
            }
            var (others, whyNotAll) = WhereNotAll(numbers);
            var equation = $"{l} = {r}";
            var isEmpty = numbers.Count == 0 && whyNoNumber == "";
            var isShown = shown.Count > 0 || isEmpty && whyNotAll is null && others.Count == 0;
            var claim = whyNotAll is not null ? $"real solutions of {equation} are: {string.Join("; ", shown)}"
                : isEmpty ? $"{equation} has no real solutions" : $"the real solutions of {equation} are exactly these numbers, where they have a value: {string.Join("; ", shown)}";
            leftOut.AddRange(whyNotAll is null ? [.. Largest(others).Select(other => $"with {other.Place.Text}: {other.Why}"), .. LeftOut.OnlyForTheEngine(translation, left, right, answer)] : [$"whether there are other solutions: {whyNotAll}"]);
            if (isShown && leftOut.Count == 0) return new(CheckStatus.Proved, claim, [], "");
            return WrongAt(answer, others.Select(other => other.Place)) ?? (isShown ? new(CheckStatus.ProvedInPart, claim, [.. leftOut.Distinct()], "") : NotChecked(whyNoNumber != "" ? whyNoNumber : $"it is not shown that there are no solutions: {whyNotAll ?? $"with {others[0].Place.Text}: {others[0].Why}"}"));
        }

        // Without a place that is a part of another one, such as a = b and a = -b next to a = b.
        private static IEnumerable<(Given Place, string Why)> Largest(List<(Given Place, string Why)> places)
            => places.Where(one => !places.Exists(other => other.Place.Contains(one.Place) && !one.Place.Contains(other.Place)));

        private static IEnumerable<Condition> Holding(RootsWithLetters.Cases when) => [.. when.Holds, .. when.Under.Select(under => new Condition(under, Signs.NotZero))];

        /// <summary>The claim that a number is a solution wherever its condition holds. Its text says only which number that is, and when.</summary>
        private Checked IsSolution(Entity number, Entity? condition)
        {
            if (Translation.With(left - right, x.Name, number) is not { } there) return NotChecked("it is too long");
            Entity If(Entity e) => condition is null ? e : new Providedf(e, condition);
            // What the engine makes of the equation is used only to find where it has no value. The kernel gets the terms.
            return InCases(New, null, (If(number), "the number"), (If(there), "the equation"), isAntiderivative: false,
                (numbers, term, _) => $"{term} for {numbers}",
                (term, _, letters, way) =>
                {
                    Term At(Term side) => way.Put(LeftOut.With(side, letter => letter == 'x' ? term : Term.Letter(letter), []));
                    return Counted(ForEveryX.AreEqual(At(l), At(r), letters, way.Terms), At(l - r));
                }, work);
        }

        /// <summary>Where a number of the answer can have a value and the equation has none, such as sqrt(a) - 2 = 0 for (x^2 - a)/(x - 2) = 0 and x = sqrt(a). These are the parts that <see cref="Holes.Of"/> does not look at.</summary>
        private IEnumerable<string> WithoutValue(One number)
        {
            // Where the number has a value, its parts have one.
            var open = Holes.NotRead(LeftOut.With(l - r, letter => letter == 'x' ? number.Term : Term.Letter(letter), []), work).Except(Holes.NotRead(number.Term, work)).ToList();
            var signs = new CandidatesWithLetters(work);
            foreach (var (term, hole) in open.Take(Holes.Most))
                if ((signs.Places(term, hole) ?? (new InOneFunction(withLetters: true).Shorter(term) is { } shorter ? signs.Places(shorter, hole) : null)) is { } places)
                    foreach (var place in places.Where(place => Given.Of([.. Holding(number.When), place], work) is not null)) yield return $"with {Given.Of([place], work)?.Text}: it is not shown that the equation has a value";
                else if (hole != Signs.Zero || !IsNever0(term)) yield return $"with {term} {(hole == Signs.Zero ? "=" : hole == Signs.Negative ? "<" : "<=")} 0: the equation has no value";
            if (open.Count > Holes.Most) yield return $"the equation has more than {Holes.Most} parts that can have no value, and not all of them were looked at";
        }

        // Such as a + sqrt(a^2 - 4): as an equation for a it has no candidate. The term has no x.
        private bool IsNever0(Term term) => translation.Letters.Any(name => new CandidatesWithLetters(work) is var one && one.Of(LeftOut.With(term, letter => letter == name ? Term.X : Term.Letter(letter), []), 0) is { Count: 0 } && one.Everywhere.Count == 0);

        private Finding Counted(Finding finding, Term term)
        {
            work.Allows(StepsFor(term) * (finding is Finding.Proved ? 40 : 8000), 0);
            return finding;
        }

        /// <summary>Where a solution can be missing in the answer. Or why nothing is shown about other solutions.</summary>
        private (List<(Given Place, string Why)> Places, string? WhyNot) WhereNotAll(List<One> numbers)
        {
            var (candidates, places) = (new CandidatesWithLetters(work), new List<(Given, string)>());
            if (candidates.Of(l, r) is not { } all) return ([], candidates.WhyNot);
            foreach (var (place, text) in candidates.Everywhere.Where(place => !HasNoValue(l - r, place)).Select(place => (Given.Of(place, work), "each number can be a solution, as far as it is shown"))
                .Concat(all.SelectMany(one => WhereNotShown(one, numbers, candidates).Select(place => (Given.Of(place, work), Text: $"it is not shown whether {one.Value} is a solution")))))
                if (place is null) continue;
                else if (place.Text == "") return ([], text);
                else places.Add((place, text));
            return work.TooMuch ? ([], UsedUp) : (places, null);
        }

        /// <summary>The conditions under which a candidate can be a solution that is not in the answer, as far as it is shown.</summary>
        private List<List<Condition>> WhereNotShown(CandidateWithLetters candidate, List<One> numbers, CandidatesWithLetters signs)
        {
            List<List<Condition>> open = [candidate.Needs];
            var parts = LeftOut.Parts(candidate.Value).ToHashSet();
            foreach (var one in numbers)
                // In the answer it is missing where the condition does not hold, or has a division by 0, or where the number has no value.
                if (one is var (term, when) && WhereNoValue(term) is { } holes && AreSame(term, when))
                {
                    List<List<Condition>> smaller = [.. open.SelectMany(place => when.Fails.Concat(when.Under.Select(under => (List<Condition>)[new(under, Signs.Zero)])).Concat(holes.Select(hole => (List<Condition>)[hole]))
                        .Select(more => (List<Condition>)[.. place, .. more])).Where(place => Given.Of(place, work) is not null).Take(MostOpen + 1)];
                    // Without this step they are larger, so nothing goes unnamed.
                    if (smaller.Count <= MostOpen) open = smaller;
                }
            var value = LeftOut.With(l - r, letter => letter == 'x' ? candidate.Value : Term.Letter(letter), []);
            return [.. open.Where(place => !HasNoValue(value, place))];

            bool AreSame(Term term, RootsWithLetters.Cases when)
                => Given.Of([.. candidate.Needs, .. Holding(when)], work)?.Ways(false)?.TrueForAll(way =>
                    way.Put(candidate.Value) == way.Put(term) || Counted(ForEveryX.AreEqual(way.Put(candidate.Value), way.Put(term), string.Concat(way.Free(translation.Letters)), way.Terms), candidate.Value - term) is Finding.Proved) == true;

            // Null if it is not known. The parts of the candidate have a value where that is a solution. So ln(u) has one if ln(v) is one of them, u = v, and u has a value, which is asked too.
            List<Condition>? WhereNoValue(Term term)
            {
                var holes = LeftOut.Parts(term).Where(part => !parts.Contains(part)).Select(part => part switch
                {
                    Term.Quotient(_, var b) => signs.Places(b, Signs.Zero) ?? (parts.OfType<Term.Quotient>().Any(other => AreEqual(other.B, b)) ? [] : null),
                    Term.SquareRoot(var a) => signs.Places(a, Signs.Negative) ?? (parts.OfType<Term.SquareRoot>().Any(other => AreEqual(other.A, a)) ? [] : null),
                    Term.Logarithm(var a) => signs.Places(a, Signs.AtMostZero) ?? (parts.OfType<Term.Logarithm>().Any(other => AreEqual(other.A, a)) ? [] : null),
                    _ => []
                }).ToList();
                return holes.Contains(null) ? null : [.. holes.SelectMany(hole => hole!)];
            }

            bool AreEqual(Term one, Term other) => Counted(ForEveryX.AreEqual(one, other, translation.Letters), one - other) is Finding.Proved;
        }

        // Whether it is shown that the term has no value anywhere where the conditions hold.
        private bool HasNoValue(Term term, List<Condition> place)
            => Holes.Of(term, false, work).Any(hole => Given.Of([.. place, new(hole.Polynomial, Signs.All & ~hole.Signs)], work) is null)
                || Given.Of(place, work) is not { } given || given.Ways(false)?.TrueForAll(way => LeftOut.HasNoValue(way.Put(term))) == true;

        /// <summary>Puts some numbers in the place of the letters. Null if the answer is not refuted for these.</summary>
        private Checked? WrongAt(List<Entity> answer, IEnumerable<Given> places)
        {
            var names = Translation.NamesIn([left, right, .. answer]).Where(name => name != x.Name).OrderBy(translation.LetterOf).ToList();
            var letters = names.Select(translation.LetterOf).ToList();
            // First where a solution can be missing. Then all are 0, as many denominators are 0 there.
            var points = places.Take(MostPlaces).SelectMany(place => place.Ways(false) ?? []).SelectMany(way => LeftOut.Fitting(way.Free(letters), way).Take(2).Select(point => way.Free(letters).Zip(point).ToDictionary(pair => pair.First, pair => pair.Second)).Select(at => letters.ConvertAll(letter => way.At(letter, at))))
                .Append(names.ConvertAll(_ => (Fraction?)0))
                .Concat(Enumerable.Range(0, MostRows).Select(row => names.Select((_, k) => (Fraction?)Numbers[(row + k * (row + 1)) % Numbers.Length]).ToList()));
            foreach (var point in points.Where(point => !point.Contains(null)))
            {
                Entity? At(Entity? e)
                {
                    foreach (var (name, value) in names.Zip(point)) e = e is null ? null : Translation.With(e, name, Rational.Create(ERational.Create(EInteger.FromBytes(value!.Value.Numerator.ToByteArray(), true), EInteger.FromBytes(value.Value.Denominator.ToByteArray(), true))));
                    return e;
                }
                var there = answer.Select(At).ToList();
                if (work.TooMuch || there.Contains(null) || At(left) is not { } s || At(right) is not { } t) return null;
                // For the engine 1/ln(0) is 0. The claim is about numbers that have a value.
                if (there.Exists(one => !HasValue(one!, [s, t, .. there!]))) continue;
                var result = new Solutions(s, t, x, new(x.Name, [s, t, .. there!]), work).Check(there!);
                if (result.Status == CheckStatus.Refuted) return result with { Claim = $"with {string.Join(" and ", letters.Zip(point).Select(one => $"{one.First} = {one.Second}"))}: {result.Claim}" };
            }
            return null;
        }

        // Or its condition does not hold, and then it is not in the answer.
        private bool HasValue(Entity number, Entity[] all)
        {
            var known = new AnswerValue(x.Name);
            known.Of(number);
            return known.False is not null || new Translation(x.Name, all).Of(WithoutCondition(number).Item1) is { } term && Enclosure.Of(term, 256) is not null;
        }

        private static readonly Fraction[] Numbers = [1, -1, 2, 0, -2, new(1, 2), 3, new(-1, 2), -3, 5, new(1, 3)];
    }
}
