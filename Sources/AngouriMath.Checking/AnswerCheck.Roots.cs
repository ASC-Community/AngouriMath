//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using System.Numerics;
using AngouriMath.Kernel;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>Checks that an answer lists all real solutions x of an equation between two polynomials, and nothing else. Other variables are real numbers too.</summary>
    /// <remarks>
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, take any real numbers for the other variables. Then the numbers in the answer are the real solutions of the equation.
    /// "a provided c" is in the answer where c holds. A rounded number is not said to be a solution. It stands for one: there is exactly one between the two fractions of the claim,
    /// which are 10^(-10) times the number away from it, or less, and rounded to the outside.
    /// Proof. No codomain changes a value, by <see cref="Translation.WhyNotRead"/>. So by rule 3 of <see cref="RootTranslation"/> the polynomial and the numbers of the claim
    /// have the values that the engine has, and so does each side of each condition. The claim is proved about those.
    /// If the status is <see cref="CheckStatus.ProvedInPart"/>, this holds where nothing in <see cref="Checked.LeftOut"/> is the case.
    /// </remarks>
    public static Checked AreAllRealRoots(Entity equation, Variable x, Entity answer) => Alone.Do(() => CheckAllRealRoots(equation, x, answer));

    private static Checked CheckAllRealRoots(Entity equation, Variable x, Entity answer)
    {
        if ((WhyNoVariable(x) ?? Translation.WhyNotRead(equation, answer)) is { } why) return NotChecked(why);
        if (equation is not Equalsf(var left, var right)) return NotChecked($"{equation} is not an equation");
        if (answer is not Set.FiniteSet { Elements: var elements }) return NotChecked("the answer is not a list of numbers");
        if (Translation.NamesIn(answer).Contains(x.Name)) return NotChecked($"the answer has {x} in it");
        var translation = new Translation(x.Name, equation, answer);
        if (translation.WhyNot is { } tooMany) return NotChecked(tooMany);
        var polynomial = new RootTranslation(translation);
        if (polynomial.Polynomial(left - right) is not var (p, q)) return NotChecked(polynomial.WhyNot!);
        var all = elements.ToList();
        return translation.Letters == "" && !all.Any(e => e is Providedf)
            ? RootsWithoutLetters(p.At(_ => new(0, 1)), all, translation)
            : new RootsWithLetters(p, q, translation).Check(all);
    }

    private static Checked RootsWithoutLetters(Polynomial p, List<Entity> answer, Translation translation)
    {
        if (!p.IsZero && (long)p.Degree * p.Degree * p.Coefficients.Max(Translation.LengthOf) > 100_000) return NotChecked("the degree is too high for numbers of this length");
        var numbers = new List<(string Text, QuadraticNumber? Exact, Fraction Low, Fraction High)>();
        var leftOut = new List<string>();
        Finding.Refuted? wrong = null;
        foreach (var e in answer)
        {
            if (e is Real { IsFinite: true } rounded and not Rational)
            {
                if (rounded.EDecimal.Exponent.Abs().CompareTo(Translation.LongestNumber / 4) > 0) return NotChecked($"{e} is too large or too small");
                var value = Translation.FractionOf(PeterO.Numbers.ERational.FromEDecimal(rounded.EDecimal));
                numbers.Add(("", null, value, value));
            }
            else if (new RootTranslation(translation).Of(e) is { } root)
            {
                Fraction Over(PolynomialInNames above, PolynomialInNames below) => above.Over(1)!.Value / below.Over(1)!.Value;
                var (c, m, s) = (Over(root.Center, root.Below), Over(root.Factor, root.Below), Over(root.Radicand, root.Under));
                var exact = m.Sign < 0 ? QuadraticNumber.Minus(c, m * m * s) : QuadraticNumber.Plus(c, m * m * s);
                if (!exact.IsReal) return NotChecked($"{e} is not a real number, and the claim is about real ones");
                if (!p.IsZeroAt(exact)) wrong ??= new($"{exact} is not a root");
                if (Enclosure.Of(exact.Center + (exact.HasMinus ? -1 : 1) * Term.Sqrt(exact.Radicand), 256) is not { } near) return NotChecked($"{e} is too large");
                numbers.Add(($"{exact}", exact, near.Low, near.High));
            }
            else
            {
                if (translation.Of(e) is not { } term) return NotChecked(translation.WhyNot!);
                if (Enclosure.Of(term, 256) is not { } near) return NotChecked($"no real number was found for {e}");
                // p(term) = 0, by Horner's rule.
                var sign = Decide.SignOf(p.Coefficients.Reverse().Aggregate((Term)0, (value, c) => value * term + c));
                if (sign is Sign.Positive or Sign.Negative) wrong ??= new($"{term} is not a root");
                if (sign != Sign.Zero) leftOut.Add($"whether {term} is a solution, or only close to one");
                // A number that is shown to be no root is named, as there may be a root near it.
                numbers.Add((sign is Sign.Unknown ? "" : $"{term}", null, near.Low, near.High));
            }
        }
        Checked Result(Finding finding, string roots)
        {
            var claim = numbers.Count == 0 ? $"{p} = 0 has no real roots" : $"the real roots of {p} = 0 are exactly: {roots}";
            return finding switch
            {
                Finding.Proved => new(leftOut.Count == 0 ? CheckStatus.Proved : CheckStatus.ProvedInPart, claim, leftOut, ""),
                Finding.Refuted(var why) => new(CheckStatus.Refuted, claim, [], why),
                Finding.Unknown(var why) => new(CheckStatus.NotChecked, claim, [], why),
                _ => throw new InvalidOperationException($"A finding of an unknown kind: {finding}.")
            };
        }
        if (numbers.All(number => number.Exact is not null))
            return Result(RootSet.CheckReal(p, numbers.Select(number => number.Exact!.Value)), string.Join("; ", numbers.Select(number => number.Text).Distinct()));

        // The first distance, 10^(-10) times the number, is what is claimed of a rounded number. A smaller one is only for roots that are closer to each other than that.
        foreach (var digits in (int[])[10, 30, 60])
        {
            var intervals = numbers.Select(number => number.Exact is { Radicand.IsZero: true } fraction ? new Interval(fraction.Center, fraction.Center) : Around(number.Low, number.High, digits)).ToList();
            if (!p.IsZero && (long)p.Degree * p.Degree * intervals.Max(one => Math.Max(Translation.LengthOf(one.From), Translation.LengthOf(one.To))) > 1_000_000) return NotChecked("the degree is too high for numbers of this length");
            if (wrong is not null || p.IsZero || !AreTooWide(intervals))
            {
                var finding = wrong ?? RootSet.CheckRealIntervals(p, intervals);
                return Result(finding is Finding.Refuted(var why) && digits > 10 ? new Finding.Unknown(why) : finding,
                    string.Join("; ", numbers.Zip(intervals, (number, interval) => number.Text != "" ? number.Text : $"one between {Decimal(interval.From)} and {Decimal(interval.To)}")));
            }
        }
        return NotChecked("two solutions are too close to each other");

        bool AreTooWide(List<Interval> all) => all.Where((one, k) => all.Skip(k + 1).Any(one.Overlaps)
            || one.From < one.To && (p.At(one.From).IsZero || p.At(one.To).IsZero || p.CountDifferentRealRoots(one.From, one.To) > 1)).Any();
    }

    // From low - d to high + d, where d is 10^(-digits) times the larger of the two. Both ends are rounded to the outside, by at most d/100.
    private static Interval Around(Fraction low, Fraction high, int digits)
    {
        var size = Size(low) > Size(high) ? Size(low) : Size(high);
        if (size.IsZero) return new(0, 0);
        var d = size / Ten(digits);
        // Enough of them for 10^places d >= 100.
        var places = 0;
        while (d * Ten(places) < 100) places++;
        return new(Down((low - d) * Ten(places)) / Ten(places), -Down(-(high + d) * Ten(places)) / Ten(places));

        static Fraction Size(Fraction q) => q.Sign < 0 ? -q : q;
        static Fraction Ten(int power) => new(BigInteger.Pow(10, power), 1);
        static Fraction Down(Fraction q) => new(BigInteger.Divide(q.Numerator - (q.Sign < 0 ? q.Denominator - 1 : 0), q.Denominator), 1);
    }

    // The fraction is a whole number divided by a power of 10.
    private static string Decimal(Fraction q)
    {
        var places = 0;
        while (!(q * new Fraction(BigInteger.Pow(10, places), 1)).Denominator.IsOne) places++;
        var text = BigInteger.Abs((q * new Fraction(BigInteger.Pow(10, places), 1)).Numerator).ToString(CultureInfo.InvariantCulture).PadLeft(places + 1, '0');
        return $"{(q.Sign < 0 ? "-" : "")}{text[..^places]}{(places > 0 ? "." : "")}{text[^places..]}";
    }
}
