//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Immutable;
using AngouriMath.Kernel;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>Claims about an integral from a to b with letters: in f, in the ends, or in the answer.</summary>
    /// <remarks>
    /// The answer claims this: take real numbers for the letters for which it has a real value. Then f has an integral from a to b, also an improper one, and it is this value. As in <see cref="CheckIntegralIs"/>, a can be the larger end.
    /// Where the answer has no value, it says nothing about a number. So this is right where no number is the integral, and elsewhere something is missing. That is never called wrong.
    /// Where the answer is written as an infinity, such as "+oo provided a > 0", it claims what it does without letters: that the integral goes to this infinity, see <see cref="CheckIntegralIs"/>. That can be wrong.
    /// If it is infinite only because a part of it is, such as ln(3 + c) - ln(c) for c = 0, it can be right for these numbers, or it is named. It is never called wrong.
    ///
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, take any real numbers for the letters. Then either the integral is the value of the answer, or it goes to the infinity that the answer is, or the answer has no value and no number is the integral.
    /// If it is <see cref="CheckStatus.ProvedInPart"/>, this holds where nothing in <see cref="Checked.LeftOut"/> is the case.
    /// If it is <see cref="CheckStatus.Refuted"/>, one of these is the case for the numbers in the reason: the answer has a real value, and the integral is not that, or there is none. Or the answer is written as an infinity, and the integral is a number, or a part of it goes to the other infinity.
    /// Proof. All numbers are cut into places by the conditions of the answer, see <see cref="CasesOf"/>, and by signs of polynomials, see <see cref="Cuts"/>. Each cut names all signs, so together the places are all numbers. One is left away only if <see cref="Given.Of"/> shows that there are no numbers in it.
    /// For each place one of these is the case, and all others are named:
    /// - The kernel shows the claim for all numbers in it, see <see cref="IntegralWithLetters"/>. That also shows that all of it has a value there. So by rule 1 of <see cref="Translation"/> the engine has the same values.
    /// - There is one number for each letter. Then these are put in the question and in the answer, and this is a claim without letters.
    /// It is refuted by the kernel in one of these two ways, or for some numbers of a place that is named. A place never holds a number for which a condition of its case does not hold, so the engine has this case there.
    ///
    /// The antiderivative is only a help. Which signs are looked at is not a part of the proof either: they come from where the terms can have no value.
    /// </remarks>
    private sealed class IntegralsWithLetters(Entity f, Variable x, Entity from, Entity to, Entity value, Entity? F, Func<Translation> New)
    {
        private const int MostF = 12, MostAsked = 60, MostSamples = 12, SamplesOfOnePlace = 3, MostInVain = 4, MostLifted = 50;

        // One value of the answer, without the conditions that hold in the place. The others are around it.
        private sealed record Answer(Entity Bare, Term? Term, string WhyNoTerm, List<Entity> Dropped)
        {
            public Entity Entity => Dropped.Aggregate(Bare, (inside, condition) => new Providedf(inside, condition));
            // Written as an infinity, and not only a part of a term that becomes infinite for some numbers.
            public bool IsInfinite => Bare is Real { IsFinite: false, IsNaN: false };
        }

        private sealed record Shown(string Where, string What, bool IsPoint);

        // If CanBeWrong, the answer can have a value here, and it is not known to be right. With signs of more polynomials, more can be shown if the kernel was asked.
        private sealed record Open(string Where, string Why, bool CanBeWrong, Answer? Answer = null, Given.Way? Way = null, bool WasAsked = false);

        private readonly Work work = new(MostWork);
        private readonly Translation translation = New();
        private Term integrand = 0;
        private IntegralEnd a = 0, b = 0;
        private List<Term>? antiderivatives;
        private Checked? refuted;
        private int asked, inVain;

        public Checked Check()
        {
            if (translation.Of(f) is not { } term || EndOf(from, translation) is not { } first || EndOf(to, translation) is not { } last) return NotChecked(translation.WhyNot!);
            (integrand, a, b) = (term, first, last);
            var (shown, open) = (new List<Shown>(), new List<Open>());
            foreach (var one in CasesOf(Lifted(value), [], work, Read))
            {
                if (Given.Of(one.Given, work) is not { } place) continue;
                // For one number for each letter it can be shown that there is no integral.
                if (one.Value is null && one.WhyNot == "") Ask(place, new(MathS.NaN, null, NoValue, []), shown, open);
                else if (one.Value is null) open.Add(new(place.Text, one.WhyNot, true));
                if (one.Value is null) continue;
                var reader = New();
                var answer = new Answer(one.Value, reader.Of(one.Value), one.Value is Real { IsFinite: false } ? "the answer is infinite, and the kernel does not know this with letters" : reader.WhyNot ?? "", one.Dropped);
                if (place.Shorter() is { } its) Cut(its, answer, [], shown, open);
                if (refuted is not null) return refuted;
            }
            var samples = new Dictionary<Open, int>(ReferenceEqualityComparer.Instance);
            foreach (var place in open)
                if (place is { Answer: { } answer, Way: { } way })
                {
                    samples[place] = Samples(answer, way, MostSamples - samples.Values.Sum());
                    if (refuted is not null) return refuted;
                }
            List<string> leftOut = [.. open.GroupBy(one => one.Why + (samples.GetValueOrDefault(one) > 0 ? ". For some numbers it is right" : ""), one => one.Where).Select(same => $"{string.Join("; ", same.Where(where => where != "").Distinct().Select(where => $"with {where}"))}: {same.Key}".TrimStart(':', ' '))];
            if (work.TooMuch) leftOut.Add("not all places were looked at");
            // Some numbers alone do not make a claim, if there are others for which it can be wrong.
            if (shown.Count > 0 && !(shown.TrueForAll(one => one.IsPoint) && open.Exists(one => one.CanBeWrong)))
                return new(leftOut.Count == 0 ? CheckStatus.Proved : CheckStatus.ProvedInPart, string.Join("; and ", shown.GroupBy(one => one.What, one => one.Where).Select(same => $"for {string.Join(", and for ", same)}: {same.Key}")), leftOut, "");
            var why = open.Find(one => one.CanBeWrong)?.Why ?? (open.Count > 0 ? open[0].Why : "there are no numbers for which the conditions hold");
            var claim = $"for every real {string.Join(", ", Letters)} for which the answer has a value: the integral of {integrand} from {a} to {b} is {translation.TextOf(value)}";
            return samples.Values.Sum() + shown.Count(one => one.IsPoint) >= 2 ? new(CheckStatus.CheckedByNumbers, claim, leftOut, $"it is proved for some numbers only: {why}") : new(CheckStatus.NotChecked, claim, leftOut, why);
        }

        private const string NoValue = "the answer has no value. Whether there is an integral is not shown", OnlyEngine = "only the engine can have a value for the answer";

        private IEnumerable<char> Letters => translation.Letters.Order();

        private RootsWithLetters.Cases? Read(Entity condition, out string whyNot)
        {
            whyNot = $"the condition {Translation.Text(condition)} {(Alternatives(condition) is null ? $"is cut into more than {MostParts} parts" : "does not compare two polynomials")}";
            return RootsWithLetters.Read(condition, new(New()), work);
        }

        /// <summary>The same value with all conditions outside: g(a) - g(b) provided c for (g(a) provided c) - g(b), and two cases for one with "or". No function of the engine has a value if a part of it has none, see <see cref="AnswerValue"/>.</summary>
        private Entity Lifted(Entity e)
        {
            var steps = 0;
            return Lift(e);

            Entity Lift(Entity e)
            {
                // Then it is not read.
                if (++steps > MostLifted) return e;
                if (e is Piecewise all) return new Piecewise(all.Cases.SelectMany(one => Each(one.Predicate).Select(condition => new Providedf(Lift(one.Expression), condition))));
                if (e is Providedf(var bare, var given)) return Each(given) is [var only] ? new Providedf(Lift(bare), only) : new Piecewise(Each(given).Select(condition => new Providedf(Lift(bare), condition)));
                if (Translation.PartsOf(e).FirstOrDefault(part => part is Providedf or Piecewise) is not { } inside) return e;
                Entity With(Entity its) => e.Replace(part => part == inside ? its : part);
                return Lift(inside is Providedf(var value, var condition) ? new Providedf(With(value), condition) : new Piecewise(((Piecewise)inside).Cases.Select(one => new Providedf(With(one.Expression), one.Predicate))));
            }

            // Conditions of which one holds where this one does. If one of them cannot be read, it stays as it is, and can be left away.
            List<Entity> Each(Entity condition) => Alternatives(condition) is { } all && all.TrueForAll(one => Read(one, out _) is not null) ? all : [condition];
        }

        // Null if there are more than MostParts. This is asked before they are made, as "(p or q) and (r or s) and ..." has 2^n of them.
        private static List<Entity>? Alternatives(Entity condition) => condition switch
        {
            Orf(var p, var q) => Alternatives(p) is { } one && Alternatives(q) is { } other && one.Count + other.Count <= MostParts ? [.. one, .. other] : null,
            Andf(var p, var q) => Alternatives(p) is { } one && Alternatives(q) is { } other && one.Count * other.Count <= MostParts ? [.. from left in one from right in other select (Entity)new Andf(left, right)] : null,
            Notf(Orf(var p, var q)) => Alternatives(new Andf(new Notf(p), new Notf(q))),
            Notf(Andf(var p, var q)) => Alternatives(new Orf(new Notf(p), new Notf(q))),
            Notf(Notf(var p)) => Alternatives(p),
            _ => [condition]
        };

        /// <summary>Asks about a place, and if not all of it is shown, about the parts into which the first of the cuts divides it. If that shows nothing, the place is named as a whole.</summary>
        private void Cut(Given place, Answer answer, ImmutableList<(PolynomialInNames, int)> before, List<Shown> shown, List<Open> open)
        {
            var (whole, rest) = (new List<Shown>(), new List<Open>());
            Ask(place, answer, whole, rest);
            // The same polynomial is not taken twice: c > 0 is c > -n for c = n, and that is c > 0 again.
            if (refuted is null && a.Number is not null && b.Number is not null && answer.Term is { } term && rest.Exists(one => one.WasAsked))
                foreach (var (polynomial, signs) in Cuts(term, place).Where(one => !before.Contains((one.Polynomial, one.Signs.Length))))
                {
                    if (work.TooMuch || asked >= MostAsked) break;
                    var parts = signs.Select(its => Given.Of([.. place.Conditions, new(polynomial, its)], work)).OfType<Given>().Select(part => part.Shorter()).OfType<Given>().ToList();
                    // One part alone is the same place. It can say more: c k > 0 and k > 0 with c > 0.
                    if (parts.Count == 0 || parts is [var only] && only.Contains(place) && place.Contains(only)) continue;
                    var (inside, others) = (new List<Shown>(), new List<Open>());
                    foreach (var part in parts)
                    {
                        Cut(part, answer, before.Add((polynomial, signs.Length)), inside, others);
                        if (refuted is not null) return;
                    }
                    if (inside.Count > whole.Count) (whole, rest) = (inside, others);
                    break;
                }
            shown.AddRange(whole);
            open.AddRange(rest);
        }

        /// <summary>What can decide whether a term has a value from a to b: the signs of polynomials, each with all signs that a number can have.</summary>
        private List<(PolynomialInNames Polynomial, Signs[] Signs)> Cuts(Term answer, Given place)
        {
            Term Here(Term term) => WithoutRoots(term, place);
            var all = new List<(PolynomialInNames Polynomial, Signs[] Signs)>();
            foreach (var term in new[] { Here(answer), Here(a.Number!), Here(b.Number!) })
                foreach (var (p, signs, _) in Holes.Of(term, false, work)) Add(p, signs);
            foreach (var part in Antiderivatives.Append(integrand).Append(answer).Select(Here).SelectMany(LeftOut.Parts))
                if (part is Term.SquareRoot(var under) && RootOf(under) is { } r) AddAll(r);
                // ln(u) can be 0 below a line.
                else if (part is Term.Logarithm(var u) && Holes.AsFraction(u - 1, work) is var (p, q)) AddAll(work.Times(p, q));
            foreach (var term in Antiderivatives.Prepend(integrand).Select(Here))
                foreach (var (p, signs, _) in Holes.Of(term, false, work))
                    if (!p.Letters.Contains(PolynomialInNames.X)) Add(p, signs);
                    else if (AtTheEnds(p) is var (atA, atB))
                        foreach (var end in new[] { atA, atB })
                            if (signs != Signs.Zero && Given.Factors(end, work).Length == 1) Add(end, signs);
                            else AddAll(end);
            // Those of the answer.
            foreach (var condition in place.Conditions.Where(one => Given.Factors(one.Polynomial, work).Length > 1)) AddAll(condition.Polynomial);
            // Such as sqrt(a^2) for a below 0 and above 0.
            foreach (var (p, _) in all.Where(one => one.Signs.Contains(Signs.NotZero)).ToList()) AddAll(p);
            foreach (var letter in Letters) AddAll(PolynomialInNames.Letter(letter));
            return [.. all.Where(one => RootsWithLetters.Number(one.Polynomial) is null && !one.Polynomial.Letters.Contains(PolynomialInNames.X)).DistinctBy(one => (one.Polynomial, one.Signs.Length, one.Signs[0]))];

            void AddAll(PolynomialInNames p)
            {
                foreach (var factor in Given.Factors(p, work)) all.Add((factor, [Signs.Positive, Signs.Negative, Signs.Zero]));
            }

            void Add(PolynomialInNames p, Signs signs)
            {
                if (signs != Signs.Zero) all.Add((p, [Signs.All & ~signs, signs]));
                else foreach (var factor in Given.Factors(p, work)) all.Add((factor, [Signs.NotZero, Signs.Zero]));
            }
        }

        /// <summary>Polynomials with the signs of p at x = a and at x = b. Null if an end is no fraction of polynomials.</summary>
        private (PolynomialInNames, PolynomialInNames)? AtTheEnds(PolynomialInNames p) => a.Number is { } s && b.Number is { } t && At(p, s) is { } atA && At(p, t) is { } atB ? (atA, atB) : null;

        // p(u/v) v^n is a polynomial, and it has the sign of p(u/v) if n is even.
        private PolynomialInNames? At(PolynomialInNames p, Term end)
        {
            if (Holes.AsFraction(end, work) is not var (u, v)) return null;
            var degree = p.Terms.Keys.Max(letters => letters.Count(letter => letter == PolynomialInNames.X));
            var n = RootsWithLetters.Number(v) is { } number && number == 1 ? degree : degree + degree % 2;
            return Enumerable.Range(0, degree + 1).Aggregate((PolynomialInNames)0, (sum, k) => work.Plus(sum, Enumerable.Repeat(u, k).Concat(Enumerable.Repeat(v, n - k)).Aggregate(Given.Coefficient(p, PolynomialInNames.X, k), work.Times)));
        }

        // One place without a cut. Each way in which its conditions can hold is shown or named.
        private void Ask(Given place, Answer answer, List<Shown> shown, List<Open> open)
        {
            if (place.Ways(false) is not { } ways) { open.Add(new(place.Text, "it is not shown for which numbers this holds", true)); return; }
            var hasNone = answer.Term is { } its && Holes.Of(its, false, work).Any(hole => (place.SignsOf(hole.Polynomial) & ~hole.Signs) == Signs.None);
            var isImproper = Holes.Of(integrand, false, work).Any(hole => IsHoleFromAToB(place, hole.Polynomial, hole.Signs));
            foreach (var way in ways)
            {
                void Name(string why, bool canBeWrong, bool wasAsked = false) => open.Add(new(way.Text, why, canBeWrong, canBeWrong ? answer : null, canBeWrong ? way : null, wasAsked));
                var free = way.Free(translation.Letters);
                if (free.Count == 0 && NumbersOf(way, []) is { } numbers)
                {
                    var (result, has, infinity) = AtNumbers(answer, numbers);
                    if (refuted is not null) return;
                    if (result.Status == CheckStatus.Proved) shown.Add(new(way.Text, result.Claim, true));
                    else if (result.Status == CheckStatus.ProvedInPart) Name($"{(infinity == "" ? "" : $"{infinity}, and this is not shown: ")}{string.Join("; ", result.LeftOut)}", false);
                    else if (has == Has.Number) Name($"nothing is shown: {(result.Reason != "" ? result.Reason : string.Join("; ", result.LeftOut))}", false);
                    else if (has == Has.Unknown) Name(OnlyEngine, true);
                    else Name(result.Reason.StartsWith("there is one", StringComparison.Ordinal) ? "the answer has no real value, and there is an integral" : NoValue, false);
                }
                else if (answer.Bare == MathS.NaN) Name(NoValue, false);
                else if (a.Number is null || b.Number is null) Name("the kernel does not know integrals with letters up to infinity", true);
                else if (answer.Term is null) Name(answer.WhyNoTerm, true);
                else if (hasNone || LeftOut.HasNoValue(way.Put(answer.Term)))
                {
                    var canBeReal = LeftOut.CanBeReal(answer.Bare, New(), place);
                    Name(canBeReal ? OnlyEngine : NoValue, canBeReal);
                }
                else if (isImproper) Name("the integrand has no value for some x from one end to the other, and the kernel knows no limits with letters", true);
                else
                {
                    Term Put(Term term) => WithoutRoots(way.Put(term), place);
                    var (l, from, to, v) = (Put(integrand), Put(a.Number), Put(b.Number), Put(answer.Term));
                    var (where, what) = ($"{(free.Count == 0 ? "" : $"every real {string.Join(", ", free.Order())}")}{(way.Text == "" || free.Count == 0 ? way.Text : $" with {way.Text}")}", $"the integral of {l} from {from} to {to} is {v}");
                    switch (AskTheKernel(l, from, to, v, string.Concat(free), way, Put))
                    {
                        case Finding.Proved:
                            shown.Add(new(where, what, false));
                            open.AddRange(answer.Dropped.Select(condition => new Open(way.Text, $"it is not shown whether the condition {translation.TextOf(condition)} is right", false)));
                            break;
                        case Finding.Refuted(var why) when answer.Dropped.Count == 0:
                            refuted = new(CheckStatus.Refuted, $"for {where}: {what}", [], why);
                            return;
                        case Finding.Refuted(var why): Name($"without its condition the answer is wrong: {why}", true); break;
                        case Finding.Unknown(var why): Name(why, true, true); break;
                    }
                }
            }
        }

        // Whether it is shown for all numbers of the place that p has one of these signs for some x from a to b.
        private bool IsHoleFromAToB(Given place, PolynomialInNames p, Signs signs)
        {
            if (!p.Letters.Contains(PolynomialInNames.X)) return IsShown(p, signs);
            // Or it goes through 0 on the way from one sign to the other.
            return AtTheEnds(p) is var (atA, atB) && (IsShown(atA, signs) || IsShown(atB, signs) || signs.HasFlag(Signs.Zero) && IsShown(work.Times(atA, atB), Signs.AtMostZero));

            bool IsShown(PolynomialInNames p, Signs signs) => (place.SignsOf(p) & ~signs) == Signs.None && !work.TooMuch;
        }

        private Finding AskTheKernel(Term f, Term from, Term to, Term value, string letters, Given.Way way, Func<Term, Term> put)
        {
            Finding finding = new Finding.Unknown("the engine finds no antiderivative that the kernel can read");
            foreach (var F in Antiderivatives)
            {
                if (asked == MostAsked || work.TooMuch) return new Finding.Unknown(UsedUp);
                asked++;
                var next = IntegralWithLetters.Is(f, from, to, value, put(F), letters, way.Terms);
                work.Allows((StepsFor(F) + StepsFor(f) + StepsFor(value)) * (next is Finding.Proved ? 100 : 1000), 0);
                // The words of the kernel. It does not know who gave the F, and a letter can be called a.
                if (next is Finding.Refuted(var why)) return new Finding.Refuted(why.Replace("F(b) - F(a) is", "the integral is").Replace("the claimed value is", "the answer is"));
                if (next is Finding.Proved) return next;
                next = new Finding.Unknown(((Finding.Unknown)next).Reason.Replace("the antiderivative F that was given", "an antiderivative F of the engine, without its conditions").Replace("every x from a to b", "every x from one end to the other"));
                if (((Finding.Unknown)next).Reason.StartsWith("it is not shown that 0 is not 0,", StringComparison.Ordinal)) next = new Finding.Unknown("the kernel is asked about a term with a division by 0. It reads sgn(0) as 0/0");
                if (finding is Finding.Unknown before && (before.Reason.StartsWith("the engine finds", StringComparison.Ordinal) || before.Reason.StartsWith("F' = f", StringComparison.Ordinal))) finding = next;
            }
            return finding;
        }

        /// <summary>The term with r or -r for sqrt(r^2), where r^2 is written as a polynomial, and r has no x and a known sign in this place. Both have a value for all numbers in it, and it is the same. The kernel does not know that sqrt(4 a^2) is 2 a for a > 0 when it looks at signs.</summary>
        private Term WithoutRoots(Term term, Given place) => LeftOut.With(term, Term.Letter, [], part => part is Term.SquareRoot(var under) && RootOf(under) is { } r && place.SignsOf(r) is var signs
            ? (signs & Signs.Negative) == Signs.None ? Given.TermOf(r) : (signs & Signs.Positive) == Signs.None ? Given.TermOf(-1 * r) : part : part);

        // Only for a polynomial as it stands. sqrt(1/(1/a^2)) has no value for a = 0, and a has one.
        private PolynomialInNames? RootOf(Term under) => Holes.AsPolynomial(under, work) is { } p && !p.Letters.Contains(PolynomialInNames.X) ? Given.RootOfSquare(p, work) : null;

        // Without conditions, as the kernel checks them. Each case of a piecewise can be the one that helps.
        private List<Term> Antiderivatives
        {
            get
            {
                if (antiderivatives is not null) return antiderivatives;
                antiderivatives = [.. Read(F)];
                if (Engine.Antiderivative(f, x) is { } found and not Integralf) antiderivatives.AddRange(Read(found));
                if (antiderivatives.Count == 0) antiderivatives.AddRange(Read(WithSigns(f, x)));
                return antiderivatives = [.. antiderivatives.Distinct().Take(MostF)];

                IEnumerable<Term> Read(Entity? F)
                {
                    if (F is null || Translation.WhyNotRead(F) is not null) yield break;
                    var names = Translation.NamesIn(f, from, to, value).Append(x.Name).ToHashSet();
                    foreach (var one in Values(Lifted(F is Sumf(var before, Variable c) && !names.Contains(c.Name) ? before : F)))
                        if (Translation.NamesIn(one).All(names.Contains))
                            foreach (var form in new[] { WithoutJumps(one), one }.Distinct())
                                if (New().Of(form) is { } term)
                                {
                                    yield return term;
                                    // arctan(x/a)/a for arctan(x/sqrt(a^2))/sqrt(a^2). It has the same derivative also for a < 0. If one has not, the kernel does not take it.
                                    yield return LeftOut.With(term, Term.Letter, [], part => part is Term.SquareRoot(var under) && RootOf(under) is { } r ? Given.TermOf(r) : part);
                                }
                }

                // It has a value where u is 0 too.
                static Entity WithoutJumps(Entity e) => e.Replace(part => part is Mulf(Signumf(var u), Powf(var v, Integer { EInteger: var n })) && u == v && n.Sign > 0 ? MathS.Abs(u) * MathS.Pow(u, Integer.Create(n - 1)) : part);

                static IEnumerable<Entity> Values(Entity e) => e switch { Piecewise all => all.Cases.SelectMany(one => Values(one.Expression)), Providedf(var bare, _) => Values(bare), _ => [e] };
            }
        }

        // Null if a letter is no fraction, such as sqrt(2).
        private Dictionary<char, Fraction>? NumbersOf(Given.Way way, Dictionary<char, Fraction> free)
        {
            var all = translation.Letters.ToDictionary(letter => letter, letter => way.At(letter, free));
            return all.ContainsValue(null) ? null : all.ToDictionary(pair => pair.Key, pair => pair.Value!.Value);
        }

        // Whether the answer is a claim for some numbers: a real number, or written as an infinity. Or it is shown that it has no real value. Or neither.
        private enum Has { Unknown, Number, NoNumber }

        /// <summary>The claim with a number for each letter, and what the answer is there. If it is a number or written as an infinity, and the claim is false, the whole answer is refuted. An infinity is said in words, also one that is there only because a part of the answer is infinite.</summary>
        private (Checked Result, Has What, string Infinity) AtNumbers(Answer answer, Dictionary<char, Fraction> numbers)
        {
            var names = Translation.NamesIn(f, from, to, value).Where(name => name != x.Name).ToList();
            Entity? At(Entity? e) => e is null ? null : names.Aggregate((Entity?)e, (all, name) => all is null ? null : Translation.With(all, name, EntityOf(numbers[translation.LetterOf(name)])));
            if (At(f) is not { } there || At(from) is not { } first || At(to) is not { } last || At(answer.Entity) is not { } its || F is not null && At(F) is null) return (NotChecked("it is too long"), Has.Number, "");
            var known = new AnswerValue(x.Name);
            var hasNumber = known.Of(its) is var number && known.False is null && (answer.IsInfinite || (number is Real { IsFinite: true } || number is not Real && new Translation(x.Name, number).Of(number) is { } term && Enclosure.Of(term, 256) is not null));
            var hasNone = known.False is not null || number is Real { IsFinite: false } || At(answer.Bare) is { } bare && new Translation(x.Name, bare) is var reader && reader.Of(bare) is not null && Given.Of([], work) is { } all && !LeftOut.CanBeReal(bare, reader, all);
            var result = CheckWithoutLetters(there, x, first, last, its, At(F));
            if (result.Status == CheckStatus.Refuted && hasNumber)
                refuted = result with { Claim = $"with {string.Join(" and ", numbers.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} = {pair.Value}"))}: {result.Claim}" };
            return (result, hasNumber ? Has.Number : hasNone ? Has.NoNumber : Has.Unknown, number is Real { IsFinite: false, IsNaN: false } end ? $"{(known.Conditions.Count > 0 ? "without its condition " : "")}the answer is {(end.IsNegative ? "-" : "")}infinity" : "");
        }

        /// <summary>Puts some numbers in the place of the letters. For how many of them the claim is proved, if it is not refuted for one.</summary>
        private int Samples(Answer answer, Given.Way way, int most)
        {
            var (right, looked) = (0, 0);
            var free = way.Free(translation.Letters);
            foreach (var point in LeftOut.Fitting(free, way).OrderBy(point => point.Count(one => one.IsZero)).Take(2 * SamplesOfOnePlace))
            {
                if (looked == Math.Min(most, SamplesOfOnePlace) || inVain == MostInVain) break;
                if (NumbersOf(way, free.Zip(point).ToDictionary(pair => pair.First, pair => pair.Second)) is not { } numbers) continue;
                var (result, has, _) = AtNumbers(answer, numbers);
                if (has == Has.Number) looked++;
                if (result.Status == CheckStatus.Proved) right++;
                else if (has == Has.Number) inVain++;
                if (refuted is not null) break;
            }
            return right;
        }
    }

    private static Entity EntityOf(Fraction value)
        => Rational.Create(ERational.Create(EInteger.FromBytes(value.Numerator.ToByteArray(), true), EInteger.FromBytes(value.Denominator.ToByteArray(), true)));
}
