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
    /// <summary>Checks that an answer lists all real solutions x of an equation, and nothing else. Other variables are real numbers too.</summary>
    /// <remarks>
    /// This is about an equation between two polynomials. For all others, see <see cref="Solutions"/>, such as for ln(x) = 1, and <see cref="SolutionsWithLetters"/>, such as for ln(x) = a.
    /// A solution is a real number for which both sides have a real value, and these are equal.
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, take any real numbers for the other variables. Then the numbers in the answer are the real solutions of the equation.
    /// "a provided c" is in the answer where c holds. A rounded number is not said to be a solution. It stands for one: there is exactly one between the two fractions of the claim,
    /// which are 10^(-10) times the number away from it, or less, and rounded to the outside. This does not depend on how many digits the number has. If it has too few for that, and this is all that is against
    /// the answer, the status is <see cref="CheckStatus.NotChecked"/>, see <see cref="FewDigits"/>.
    /// Proof. No codomain changes a value, by <see cref="Translation.WhyNotRead"/>. So by rule 3 of <see cref="RootTranslation"/> the polynomial and the numbers of the claim
    /// have the values that the engine has, and so does each side of each condition. The claim is proved about those.
    /// If the status is <see cref="CheckStatus.ProvedInPart"/>, this holds where nothing in <see cref="Checked.LeftOut"/> is the case.
    /// Theorem. If the status is <see cref="CheckStatus.Refuted"/>, the answer is wrong, for the numbers that the reason names if there are other variables. One of these is shown:
    /// a number of the answer has a value that is not a solution, no solution is as close to a rounded number as it says, or the answer has fewer numbers than there are solutions.
    /// For rounded numbers with too few digits the last two are: no solution agrees with the digits, or there is one that agrees with no number of the answer.
    /// None of this depends on a number of the answer that is not shown to have a value.
    /// </remarks>
    public static Checked AreAllRealRoots(Entity equation, Variable x, Entity answer, CancellationToken cancellationToken = default)
        => Alone.Do(() => Translation.WhyNotRead(equation, x, answer) is { } why ? NotChecked(why) : AreAllRoots(equation, x, answer, isComplex: false), cancellationToken);

    private static Checked AreAllRoots(Entity equation, Variable x, Entity answer, bool isComplex)
    {
        if (WhyNoVariable(x) is { } why) return NotChecked(why);
        if (equation is not Equalsf(var left, var right)) return NotChecked($"{Translation.Text(equation)} is not an equation");
        if (answer is not Set.FiniteSet { Elements: var elements }) return NotChecked("the answer is not a list of numbers");
        if (Translation.NamesIn(answer).Contains(x.Name)) return NotChecked($"the answer has {x} in it");
        var translation = new Translation(x.Name, equation, answer);
        if (translation.WhyNot is { } tooMany) return NotChecked(tooMany);
        var polynomial = new RootTranslation(translation);
        var all = elements.ToList();
        var difference = polynomial.Polynomial(left - right);
        // x + sqrt(a) = sqrt(a) is x = 0, but for a = -1 no side is a real number. If the difference has no root, both sides have the same one, or none of them has one.
        var inRoot = !isComplex && polynomial.Of(left) is { Factor.IsZero: false } side ? side.Radicand * side.Under : 1;
        if (difference is not var (p, q) || inRoot.Letters.Contains(PolynomialInNames.X) || RootsWithLetters.Number(inRoot) is { Sign: < 0 })
            return isComplex ? NotChecked(polynomial.WhyNot!) : InLetters(translation.Letters == "" ? new Solutions(left, right, x, translation, new(4_000_000)).Check(all) : WithLetters(), translation);
        if (translation.Letters != "" || all.Any(e => e is Providedf))
        {
            var roots = new RootsWithLetters(p, q, inRoot, translation, isComplex).Check(all);
            // Such as c^(1/3) for x^3 = c, which is no root that the kernel knows for polynomials.
            return InLetters(roots is { Status: CheckStatus.NotChecked, Claim: "" } && !isComplex && translation.Letters != "" && WithLetters() is { Status: not CheckStatus.NotChecked } other ? other : roots, translation);
        }
        var withoutLetters = p.At(_ => new(0, 1));
        if (!withoutLetters.IsZero && (long)withoutLetters.Degree * withoutLetters.Degree * withoutLetters.Coefficients.Max(Translation.LengthOf) > 100_000) return NotChecked("the degree is too high for numbers of this length");
        return InLetters(isComplex ? ComplexRootsWithoutLetters(withoutLetters, all, translation) : RealRootsWithoutLetters(withoutLetters, all, translation), translation);

        Checked WithLetters() => new SolutionsWithLetters(left, right, x, () => new(x.Name, equation, answer)).Check(all);
    }

    private static Checked RealRootsWithoutLetters(Polynomial p, List<Entity> answer, Translation translation)
    {
        var numbers = new List<(string Text, QuadraticNumber? Exact, Fraction Low, Fraction High)>();
        var (leftOut, few) = (new List<string>(), new Dictionary<int, (FewDigits Number, Interval Wide)>());
        Finding.Refuted? wrong = null;
        foreach (var e in answer)
        {
            if (e is Real { IsFinite: true } rounded and not Rational)
            {
                if (FractionOf(rounded) is not { } value) return NotChecked($"{Near.TextOf(e)} is too large or too small");
                if (FewDigits.Of(rounded) is { } hasFew) few[numbers.Count] = (hasFew, hasFew.Around(value));
                numbers.Add(("", null, value, value));
            }
            else if (new RootTranslation(translation).Of(e) is { } root)
            {
                var exact = WithoutLetters(root);
                if (!exact.IsReal) return NotChecked($"{Translation.Text(e)} is not a real number, and the claim is about real ones");
                if (!p.IsZeroAt(exact)) wrong ??= new($"{exact} is not a root");
                if (Enclosure.Of(exact.Center + (exact.HasMinus ? -1 : 1) * Term.Sqrt(exact.Radicand), 256) is not { } near) return NotChecked($"{Translation.Text(e)} is too large");
                numbers.Add(($"{exact}", exact, near.Low, near.High));
            }
            else
            {
                if (translation.Of(e) is not { } term) return RealRootsByNumbers(p, answer, translation, translation.WhyNot!);
                if (Enclosure.Of(term, 256) is not { } near) return RealRootsByNumbers(p, answer, translation, $"the kernel finds no real number for {Translation.Text(e)}");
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
        var tooClose = "two solutions are too close to each other";
        foreach (var digits in (int[])[10, 30, 60])
        {
            var intervals = numbers.Select(number => number.Exact is { Radicand.IsZero: true } fraction ? new Interval(fraction.Center, fraction.Center) : Around(number.Low, number.High, digits)).ToList();
            if (AreTooLong(p, intervals)) return NotChecked("the degree is too high for numbers of this length");
            if (FirstOverlap(intervals) is var (one, other)) tooClose = $"{Near.TextOf(answer[one])} and {Near.TextOf(answer[other])} are too close to each other";
            if (wrong is not null || p.IsZero || !AreTooWide(intervals))
            {
                var finding = wrong ?? RootSet.CheckRealIntervals(p, intervals);
                if (finding is Finding.Refuted && wrong is null && !p.IsZero && few.Count > 0)
                    if (WhyWrongByTheDigits(p, intervals, few) is { } why) finding = new Finding.Refuted(why);
                    else return NotChecked(few.First().Value.Number.Why);
                return Result(finding is Finding.Refuted && digits > 10 ? new Finding.Unknown(tooClose) : finding,
                    string.Join("; ", numbers.Zip(intervals, (number, interval) => number.Text != "" ? number.Text : OneIn(interval))));
            }
        }
        return NotChecked(tooClose);

        bool AreTooWide(List<Interval> all) => FirstOverlap(all) is not null
            || all.Any(one => one.From < one.To && (p.At(one.From).IsZero || p.At(one.To).IsZero || p.CountDifferentRealRoots(one.From, one.To) > 1));
    }

    /// <summary>What is against an answer in which some numbers have few digits, if each of those stands for all numbers that agree with its digits. Null if nothing is.</summary>
    /// <remarks>
    /// Each number has to stand for a root, and each root has to be in one of the intervals. It is not asked how many are in it, as two roots can have the same digits.
    /// The kernel counts the roots. Each of the intervals that are given holds one at most.
    /// </remarks>
    private static string? WhyWrongByTheDigits(Polynomial p, List<Interval> intervals, Dictionary<int, (FewDigits Number, Interval Wide)> few)
    {
        var wide = new List<Interval>();
        for (var k = 0; k < intervals.Count; k++)
        {
            var hasFew = few.TryGetValue(k, out var number);
            var one = hasFew ? number.Wide : intervals[k];
            // Roots are counted between two numbers that are none. With a little more on both sides, less is refuted.
            while (hasFew && (p.At(one.From).IsZero || p.At(one.To).IsZero)) one = new(one.From - (one.To - one.From) / 100, one.To + (one.To - one.From) / 100);
            if (RootsIn(one) == 0) return hasFew ? $"{number.Number.HasOnly}, and even so no solution is close enough" : $"{one} holds 0 different roots";
            wide.Add(one);
        }
        var parts = new List<Interval>();
        wide.Sort((one, other) => (one.From - other.From).Sign);
        foreach (var one in wide)
            if (parts.Count > 0 && parts[^1].Overlaps(one)) parts[^1] = new(parts[^1].From, one.To > parts[^1].To ? one.To : parts[^1].To);
            else parts.Add(one);
        var (count, found) = (p.CountDifferentRealRoots(), parts.Sum(RootsIn));
        return found < count ? $"there are {count} different real roots, and the numbers of the answer agree with {found} of them" : null;

        int RootsIn(Interval one) => one.From < one.To ? p.CountDifferentRealRoots(one.From, one.To) : p.At(one.From).IsZero ? 1 : 0;
    }

    private static bool AreTooLong(Polynomial p, List<Interval> intervals)
        => !p.IsZero && (long)p.Degree * p.Degree * intervals.Select(one => Math.Max(Translation.LengthOf(one.From), Translation.LengthOf(one.To))).DefaultIfEmpty().Max() > 1_000_000;

    // Equal ones overlap too. To the kernel they are one, as a list of intervals is a set to it.
    private static (int, int)? FirstOverlap(List<Interval> all)
    {
        for (var k = 0; k < all.Count; k++)
            if (all.FindIndex(k + 1, all[k].Overlaps) is >= 0 and var other) return (k, other);
        return null;
    }

    private static string OneIn(Interval one) => one.From == one.To ? Decimal(one.From) : $"one between {Decimal(one.From)} and {Decimal(one.To)}";

    /// <summary>For an answer with a number that the kernel does not know, such as (-2)^(1/3). Only the engine says where that is. What is proved of the others is said.</summary>
    private static Checked RealRootsByNumbers(Polynomial p, List<Entity> answer, Translation translation, string why)
    {
        var (exact, others) = (new HashSet<QuadraticNumber>(), new List<Near>());
        foreach (var e in answer)
            if (new RootTranslation(translation).Of(e) is { } root && WithoutLetters(root) is { IsReal: true } number) exact.Add(number);
            else if (Near.Of(e) is { } near && !near.IsNotReal) others.Add(near);
            else return NotChecked(why);
        var known = exact.Select(Near.Of).OfType<Near>().ToList();
        if (p.IsZero || known.Count < exact.Count) return NotChecked(why);
        if (exact.Where(one => !p.IsZeroAt(one)).ToList() is [var wrong, ..]) return new(CheckStatus.Refuted, $"{wrong} is a root of {p} = 0", [], $"{wrong} is not a root");

        List<Near> all = [.. known, .. others];
        var intervals = all.Select(number => number.D.IsZero ? new(number.U, number.U) : Around(number.U, number.U, 10)).ToList();
        if (AreTooLong(p, intervals)) return NotChecked("the degree is too high for numbers of this length");
        if (FirstOverlap(intervals) is var (one, other)) return NotChecked($"{why}, and by numbers {all[one].Text} and {all[other].Text} are too close to each other");
        if (RootSet.CheckRealIntervals(p, intervals) is Finding.Refuted)
            return NotChecked($"{why}, and by numbers {(others.Find(number => !number.IsCloseToARootOf(p)) is { } far ? $"{far.Text} is not close to a root{far.WhyNotClose}" : $"these are not the {p.CountDifferentRealRoots()} different real roots")}");
        var numbers = string.Join("; ", others.Select(number => number.Text));
        return new(exact.Count == 0 ? CheckStatus.CheckedByNumbers : CheckStatus.ProvedInPart,
            $"the real roots of {p} = 0 are exactly: {string.Join("; ", exact.Select(number => $"{number}").Concat(intervals.Skip(exact.Count).Select(OneIn)))}",
            [$"whether {(exact.Count == 0 ? "these are" : others.Count == 1 ? "the other one is" : "the other ones are")} {numbers}: only the engine says so"], exact.Count == 0 ? why : "");
    }

    private static QuadraticNumber WithoutLetters(RootWithNames root)
    {
        static Fraction Over(PolynomialInNames above, PolynomialInNames below) => above.Over(1)!.Value / below.Over(1)!.Value;
        var (c, m, s) = (Over(root.Center, root.Below), Over(root.Factor, root.Below), Over(root.Radicand, root.Under));
        return m.Sign < 0 ? QuadraticNumber.Minus(c, m * m * s) : QuadraticNumber.Plus(c, m * m * s);
    }

    /// <summary>The digits of a number as a fraction. Null if there are too many.</summary>
    private static Fraction? FractionOf(Real rounded)
        => rounded.EDecimal.Exponent.Abs().CompareTo(Translation.LongestNumber / 4) > 0 ? null : Translation.FractionOf(PeterO.Numbers.ERational.FromEDecimal(rounded.EDecimal));

    // From low - d to high + d, where d is 10^(-digits) times the larger of the two. Both ends are rounded to the outside, by at most d/100.
    private static Interval Around(Fraction low, Fraction high, int digits)
    {
        var size = Size(low) > Size(high) ? Size(low) : Size(high);
        if (size.IsZero) return new(0, 0);
        var d = size / Ten(digits);
        // The last digit that is kept is that of one, for d of 100 and more, or it is behind the point.
        var unit = (Fraction)1;
        while (d / unit < 100) unit /= 10;
        while (d / unit >= 1000) unit *= 10;
        return new(Down((low - d) / unit) * unit, -Down(-(high + d) / unit) * unit);

        static Fraction Down(Fraction q) => new(BigInteger.Divide(q.Numerator - (q.Sign < 0 ? q.Denominator - 1 : 0), q.Denominator), 1);
    }

    private static Fraction Size(Fraction q) => q.Sign < 0 ? -q : q;

    private static Fraction Ten(int power) => new(BigInteger.Pow(10, power), 1);

    // The fraction is a whole number divided by a power of 10. If that has many digits, it is written as 1.5E+300.
    private static string Decimal(Fraction q)
    {
        var places = 0;
        while (!(q * new Fraction(BigInteger.Pow(10, places), 1)).Denominator.IsOne) places++;
        var text = BigInteger.Abs((q * new Fraction(BigInteger.Pow(10, places), 1)).Numerator).ToString(CultureInfo.InvariantCulture).PadLeft(places + 1, '0');
        var digits = text.Trim('0');
        if (text.Length > 60 && digits.Length < 30)
            return $"{(q.Sign < 0 ? "-" : "")}{digits[..1]}{(digits.Length > 1 ? "." : "")}{digits[1..]}E{text.TrimStart('0').Length - 1 - places:+0;-0}";
        return $"{(q.Sign < 0 ? "-" : "")}{text[..^places]}{(places > 0 ? "." : "")}{text[^places..]}";
    }
}
