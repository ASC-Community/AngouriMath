//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Kernel;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>What is shown about a number and an equation.</summary>
    private enum Is
    {
        /// <summary>Nothing.</summary>
        NotShown,
        /// <summary>Both sides have a real value there, and these are equal.</summary>
        Solution,
        /// <summary>The two sides have different values there, or one of them has none.</summary>
        NoSolution,
        /// <summary>A side has no value in the kernel, and the engine may have one that is the same as that of the other side. If both sides have no real value, they may be the same complex number.</summary>
        OnlyForTheEngine
    }

    /// <summary>Claims about the solutions of an equation that is not one between polynomials, such as ln(x) = 1 or sqrt(x + 1) = x - 1. There is no other letter than x.</summary>
    /// <remarks>
    /// A solution is a real number for which both sides have a real value, and these are equal.
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, the numbers in the answer are the solutions. If it is <see cref="CheckStatus.ProvedInPart"/>, the claim holds, and <see cref="Checked.LeftOut"/> says what else is not shown.
    /// If it is <see cref="CheckStatus.Refuted"/>, a number of the answer is not a solution, or a solution is missing. A rounded number stands for a solution within 10^(-10) times its size, as for polynomials. With too few digits it is only refuted if no solution agrees with these, see <see cref="FewDigits"/>.
    /// Proof. Let l and r be the terms of the sides. By rule 1 of <see cref="Translation"/> the engine has the same values where the terms have values.
    /// - Each number. The kernel shows that l and r have equal values there. For a rounded number it shows two things: l - r has a value for all x between the two ends, and it changes its sign from one end to the other.
    ///   Terms are made of continuous functions, so it is 0 somewhere between the ends.
    /// - No other number. All x with l = r are among the <see cref="Candidates"/>. Each of these is in the answer, or is shown not to be a solution.
    /// - A number is not a solution if l and r have different values there. Or if a side has no value, and <see cref="RealValues"/> says that the engine has no real number for that side either, and the other side has a real value.
    /// - Where only the engine can have a real value for a side, nothing is shown. That is named by <see cref="WhereOnlyTheEngineHasValues"/>.
    /// </remarks>
    /// <param name="left">The left side.</param><param name="right">The right side.</param><param name="x">The unknown.</param><param name="translation">The letters.</param>
    /// <param name="work">All numbers together may take some seconds. The work is counted and no clock is read, so the result is the same on each computer. After it, no sign and no value for an interval is shown any more.</param>
    private sealed class Solutions(Entity left, Entity right, Variable x, Translation translation, Work work)
    {
        private sealed record Given(string Text, Interval Near, Is Is, string Why, bool IsRounded, string? OnlyTheEngine = null, bool HasFewDigits = false, Interval? ByItsDigits = null);

        private Term l = 0, r = 0;

        private string NotShown(string why) => work.TooMuch ? $"{why}, and {UsedUp}" : why;

        public Checked Check(List<Entity> answer)
        {
            if (translation.Of(left) is not { } termOfLeft || translation.Of(right) is not { } termOfRight) return NotChecked(translation.WhyNot!);
            (l, r) = (termOfLeft, termOfRight);
            var (numbers, withoutValue) = (new List<Given>(), "");
            foreach (var one in answer)
            {
                var known = new AnswerValue(x.Name);
                var e = known.Of(one);
                // "a provided c" is in the answer only where c holds.
                if (known.False is not null) continue;
                if (known.Conditions.FirstOrDefault() is { } condition) withoutValue = $"it is not shown whether the condition {Translation.Text(condition)} holds";
                else if (e is Real { IsFinite: true } rounded and not Rational)
                {
                    if (FractionOf(rounded) is not { } number) return NotChecked($"{Near.TextOf(e)} is too large or too small");
                    var (near, few) = (Around(number, number, 10), FewDigits.Of(rounded));
                    var (what, wide) = (In(near), few?.Around(number));
                    // If a solution can agree with all digits that the number has, the number is not called wrong. And that solution is not called missing, so the number stands for all that agrees with it.
                    if (what != Is.Solution && wide is { } all && In(all) != Is.NoSolution) numbers.Add(new(Near.TextOf(e), all, Is.NotShown, few!.Why, IsRounded: true, HasFewDigits: true));
                    else numbers.Add(new(OneIn(near), near, what, what == Is.NoSolution ? $"{Near.TextOf(e)} is not close to a solution{(few is null ? "" : ", also if it stands for all numbers with the same digits")}"
                        : NotShown($"it is not shown whether a solution is close to {Near.TextOf(e)}"), IsRounded: true, ByItsDigits: wide));
                }
                // An own translation, as one that has refused something refuses all that follows.
                else if (new Translation(x.Name, e) is var its && (its.Of(e) is not { } term || Enclosure.Of(term, 256) is not { } near))
                {
                    var whyNot = its.WhyNot ?? $"the kernel finds no real number for {Translation.Text(e)}";
                    if (Near.Of(e) is not { IsNotReal: false } value) { withoutValue = whyNot; continue; }
                    // Only the engine says where it is, so it is not refuted.
                    var around = Around(value.U, value.U, 10);
                    numbers.Add(In(around) == Is.Solution ? new(OneIn(around), around, Is.Solution, whyNot, IsRounded: true, value.Text) : new(value.Text, around, Is.NotShown, NotShown($"{whyNot}, and by numbers it is not shown that it is close to a solution"), IsRounded: true, value.Text));
                }
                else
                {
                    var (what, why) = At(term);
                    numbers.Add(new($"{term}", Around(near.Low, near.High, 30), what, why, IsRounded: false));
                }
            }

            var equation = $"{l} = {r}";
            var exactly = numbers.Count == 0 ? $"{equation} has no real solutions" : $"the real solutions of {equation} are exactly: {string.Join("; ", numbers.Select(number => number.Text).Distinct())}";
            if (numbers.Find(number => number.Is == Is.NoSolution) is { } wrong) return new(CheckStatus.Refuted, exactly, [], wrong.Why);
            if (withoutValue != "") return NotChecked(withoutValue);
            foreach (var one in numbers.Where(number => number.IsRounded))
                if (numbers.Find(other => other != one && other.Near.Overlaps(one.Near)) is { } other) return NotChecked($"{one.Text} and {other.Text} are too close to each other");

            var (missing, whyNotAll, leftOut) = Others(numbers);
            var byNumbers = numbers.Where(number => number.OnlyTheEngine is not null).ToList();
            if (missing is not null) return new(byNumbers.Count == 0 ? CheckStatus.Refuted : CheckStatus.NotChecked, exactly, [], $"{missing} is a solution too");
            if (numbers.Find(number => number.HasFewDigits) is { } hasFew && !numbers.Exists(number => number.Is == Is.Solution)) return NotChecked(hasFew.Why);
            var shown = numbers.Where(number => number.Is == Is.Solution).Select(number => number.Text).Distinct().ToList();
            if (shown.Count == 0 && (numbers.Count > 0 || whyNotAll is not null)) return new(CheckStatus.NotChecked, exactly, [], numbers.FirstOrDefault()?.Why ?? whyNotAll!);
            var claim = exactly;
            if (whyNotAll is not null || numbers.Any(number => number.Is != Is.Solution))
            {
                claim = $"{(shown.Count == 1 ? "a real solution" : "real solutions")} of {equation} {(shown.Count == 1 ? "is" : "are")}: {string.Join("; ", shown)}";
                leftOut = [.. numbers.Where(number => number.Is != Is.Solution).Select(number => $"whether {number.Text} is a solution: {number.Why}"), $"whether there are other solutions{(whyNotAll is null ? "" : $": {whyNotAll}")}"];
            }
            if (byNumbers.Where(number => number.Is == Is.Solution).Select(number => number.OnlyTheEngine).ToList() is { Count: > 0 } names)
                leftOut.Insert(0, $"whether {string.Join("; ", names)} {(names.Count == 1 ? "is the one" : "are those")} in the interval{(names.Count == 1 ? "" : "s")}: only the engine says so");
            // As for polynomials: if only the engine knows each of the numbers, nothing about the answer is proved.
            if (numbers.Count > 0 && byNumbers.Count == numbers.Count) return new(CheckStatus.CheckedByNumbers, claim, leftOut, byNumbers[0].Why);
            return new(leftOut.Count == 0 ? CheckStatus.Proved : CheckStatus.ProvedInPart, claim, leftOut, "");
        }

        /// <summary>A solution that is not among the numbers, or why it is not shown that there is none, or what is left out if it is.</summary>
        private (string? Missing, string? WhyNotAll, List<string> LeftOut) Others(List<Given> numbers)
        {
            var candidates = new Candidates(work);
            if (candidates.Of(l, r) is not { } all) return (null, candidates.WhyNot, []);
            string? whyNot = null;
            var leftOut = WhereOnlyTheEngineHasValues(candidates.AreRootsForX).ToList();
            foreach (var one in all)
            {
                // If the number is a solution, it is a candidate, and it can be no other one than this. If that is not shown, it is named already.
                var near = numbers.Where(number => number.Near.Overlaps(one.Near)).ToList();
                if (near.Any(number => all.All(other => other == one || !other.Near.Overlaps(number.Near)))) continue;
                var name = one.Exact is { } term ? $"{term}" : OneIn(one.Near);
                var (what, why) = one.Exact is { } exact ? At(exact) : (In(one.Near), NotShown($"it is not shown whether {name} is a solution"));
                switch (what)
                {
                    case Is.NoSolution: break;
                    // Two solutions can have the same digits.
                    case Is.Solution when near.Count == 0 && numbers.Exists(number => number.ByItsDigits?.Overlaps(one.Near) == true): whyNot ??= $"{name} is one, and a number of the answer has so few digits that it can stand for this one too"; break;
                    case Is.Solution when near.Count == 0: return (name, null, []);
                    case Is.Solution: whyNot ??= $"{name} is too close to another number that can be one"; break;
                    // The claim is about the values that the kernel has. If all of that part of the line is named, that is enough.
                    case Is.OnlyForTheEngine: if (!leftOut.Exists(part => part.StartsWith(one.Near.To.Sign < 0 ? "x < 0:" : one.Near.From.Sign > 0 ? "x > 0:" : "x = 0:", StringComparison.Ordinal))) leftOut.Add(why); break;
                    default: whyNot ??= why; break;
                }
            }
            return (null, whyNot, leftOut);
        }

        private (Is, string Why) At(Term number)
        {
            var at = $"for x = {number}";
            var (a, b) = (ValueOf(l), ValueOf(r));
            var sign = SignOf(a - b, work);
            if (sign != Sign.Unknown) return sign == Sign.Zero ? (Is.Solution, "") : (Is.NoSolution, $"{at} the {(sign == Sign.Positive ? "left" : "right")} side is larger");
            var (noA, noB) = (HasNoValue(a, work), HasNoValue(b, work));
            var region = SignOf(number, work);
            if (region == Sign.Unknown) return Unknown();
            var values = new RealValues(translation, new Dictionary<string, Sort> { [x.Name] = region switch { Sign.Negative => Sort.Negative, Sign.Zero => Sort.Zero, _ => Sort.Positive } });
            var (ofA, ofB) = (values.Of(left), values.Of(right));
            if (noA && (ofA & Sort.OnlyEngine) != 0 || noB && (ofB & Sort.OnlyEngine) != 0) return (Is.OnlyForTheEngine, $"{at} the kernel has no value, and {values.Reasons[0]}");
            // So a side without a value has no real one in the engine either. If it can have no other one there, or if the other side is real, they are not equal.
            const Sort NoNumber = Sort.NotReal | Sort.Infinite;
            if (noA && (Enclosure.Of(b, 256) is not null || (ofA & NoNumber) == 0)) return (Is.NoSolution, $"{at} the left side has no real value");
            if (noB && (Enclosure.Of(a, 256) is not null || (ofB & NoNumber) == 0)) return (Is.NoSolution, $"{at} the right side has no real value");
            return noA && noB ? (Is.OnlyForTheEngine, $"{at} neither side has a real value") : Unknown();

            (Is, string) Unknown() => (Is.NotShown, NotShown($"{at} it is not shown whether the two sides are equal"));
            Term ValueOf(Term side) => LeftOut.With(side, _ => number, [], part => Shorter(part, work));
        }

        /// <summary>Whether there is a solution between the ends, or none.</summary>
        private Is In(Interval near)
        {
            var difference = l - r;
            // Without these values the ones of 1/(l - r) are not shown either.
            if (work.TooMuch || !HaveValues(difference)) return Is.NotShown;
            if (SignAt(near.From) * SignAt(near.To) < 0) return Is.Solution;
            // It has a value only where the difference is not 0.
            return HaveValues(1 / difference) ? Is.NoSolution : Is.NotShown;

            int SignAt(Fraction end) => SignOf(LeftOut.With(difference, _ => end, []), work) switch { Sign.Positive => 1, Sign.Negative => -1, _ => 0 };

            bool HaveValues(Term f)
            {
                var shown = DefiniteIntegral.HasValues(f, near.From, near.To, out _);
                // Measured, in microseconds. If it is not shown, the interval was cut many times, and most often where there is a root such as sqrt(1 - cos(x)^2) next to 0.
                var hasRootOfFunction = LeftOut.Parts(f).Any(part => part is Term.SquareRoot(var a) && HasX(a) && LeftOut.Parts(a).Any(IsFunction));
                work.Allows(StepsFor(f) * (hasRootOfFunction ? 10 : 1) * (shown ? 40 : 2000), 0);
                return shown;
            }
        }

        /// <summary>The parts of the line where the engine can have real values for both sides, and the kernel has none for one of them.</summary>
        /// <remarks>
        /// The engine can go through complex numbers, as for sqrt(x) sqrt(x - 1) and x = -1. If the candidates are the roots of a polynomial in x, and the equation is made of x and numbers by + - * / and square roots, no solution is lost by that.
        /// The proof of <see cref="InOneFunction"/> uses only rules for fractions and that the square of a root is the number, and these hold for complex numbers too. It holds for |u| if u is real.
        /// </remarks>
        private IEnumerable<string> WhereOnlyTheEngineHasValues(bool areRootsForX)
        {
            foreach (var (part, name) in new[] { (Sort.Negative, "x < 0"), (Sort.Zero, "x = 0"), (Sort.Positive, "x > 0") })
            {
                var values = new RealValues(translation, new Dictionary<string, Sort> { [x.Name] = part });
                var (ofLeft, ofRight) = (values.Of(left), values.Of(right));
                const Sort AnyReal = Sort.InBoth | Sort.OnlyEngine;
                if (((ofLeft | ofRight) & Sort.OnlyEngine) != 0 && (ofLeft & AnyReal) != 0 && (ofRight & AnyReal) != 0
                    && !(areRootsForX && Translation.PartsOf(left, right).All(HoldsForComplexNumbers))) yield return $"{name}: {values.Reasons[0]}";

                bool HoldsForComplexNumbers(Entity e) => e switch
                {
                    // With another power than the one of a square root, the candidates are no roots of a polynomial in x.
                    Number or Variable or Sumf or Minusf or Mulf or Divf or Powf => true,
                    Absf(var u) => (values.Of(u) & ~Sort.InBoth) == 0,
                    _ => false
                };
            }
        }
    }
}
