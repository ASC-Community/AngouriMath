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
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>Checks that the integral of f from one end to the other is the value. The ends can be infinite, and the first one can be the larger one.</summary>
    /// <remarks>
    /// The integral is that of <see cref="DefiniteIntegral"/>. f has a real value for all x between the ends but finitely many. Those cut the line into pieces. Each piece has its own integral, as a limit at both of its ends.
    /// So 1/x has no integral from -1 to 1, though the two sides cancel each other. The value "NaN", and an infinite one, claim that there is no integral.
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, the values that the engine has for f have this integral, and it is the value that the engine has for the answer.
    /// A rounded number stands for all numbers that are 10^(-10) times its size away from it, or less, as in <see cref="AreAllRealRoots"/>. The integral is one of those.
    /// Proof. The claim is proved about the terms. By rule 1 of <see cref="Translation"/> the engine has the same values as the terms wherever those have one. The kernel shows that f has one for all x but finitely many,
    /// and what the engine has there changes no integral. If there is no integral, that is shown by the values of f next to one number c, and there the term has a value for every other x.
    /// </remarks>
    /// <param name="f">The integrand.</param><param name="x">Its variable.</param><param name="from">The first end.</param><param name="to">The other end.</param><param name="value">The answer.</param>
    /// <param name="F">An antiderivative of f. It is only a help for the proof, and need not be right. Without it, the engine is asked for one over the real numbers.</param>
    public static Checked IsDefiniteIntegral(Entity f, Variable x, Entity from, Entity to, Entity value, Entity? F = null)
    {
        if ((WhyNoVariable(x) ?? Translation.WhyNotRead(f, x, from, to, value)) is { } why) return NotChecked(why);
        if (Translation.PartsOf(value).Any(part => part is Integralf)) return NotChecked("the answer is still an integral");
        // An x in one of the ends is another one than the x of f. And r in a sum over the roots r of a polynomial is none of these.
        if (new[] { from, to, value }.SelectMany(e => e.FreeVariables).Concat(f.FreeVariables.Where(v => v.Name != x.Name)).Where(v => v is not Constant).Select(v => v.Name).ToHashSet() is { Count: > 0 } names)
            return NotChecked($"next to the variable of the integral there {(names.Count == 1 ? "is" : "are")} {string.Join(", ", names.Order(StringComparer.Ordinal))}, and the kernel knows integrals without other letters only");
        // Such as "+oo - 1", or a sum of values with conditions: the engine works out what is meant.
        var (bare, condition) = WithoutCondition(value);
        if (bare is not Number && (new Translation(x.Name, bare).Of(bare) is not { } written || Enclosure.Of(written, 256) is null)) (bare, condition) = WithoutCondition(value.InnerSimplified);
        var translation = new Translation(x.Name, f, from, to, bare);
        if (translation.Of(f) is not { } term || EndOf(from, translation) is not { } a || EndOf(to, translation) is not { } b) return NotChecked(translation.WhyNot!);
        var integral = new Integral(f, x, term, a, b, F);
        var about = $"the integral of {term} from {a} to {b}";

        if (bare is Real { IsFinite: false } none)
        {
            var claim = none.IsNaN ? $"{term} has no integral from {a} to {b}, also no improper one" : $"{about} is {(none.IsNegative ? "-infinity" : "infinity")}";
            if (integral.Pole() is { } pole) return Said(new Finding.Proved(), $"{claim}, {pole}", none.IsNaN ? [] : ["whether it is infinite, or has no value at all"]);
            // What is larger or smaller than 0 is an integral that there is. The kernel could refute 0 for another reason.
            return Said(integral.Is(0) switch
            {
                Finding.Proved => new Finding.Refuted("there is one: it is 0"),
                Finding.Refuted(var reason) when reason.Contains("larger") || reason.Contains("smaller") => new Finding.Refuted($"there is one: {reason} than 0"),
                _ => new Finding.Unknown("no pole was found that shows it")
            }, claim);
        }
        if (bare is Real { IsFinite: true } rounded and not Rational)
        {
            if (FractionOf(rounded) is not { } number) return NotChecked($"{Translation.Text(bare)} is too large or too small");
            var near = Around(number, number, 10);
            return AboutANumber(integral.OrPole(integral.IsIn(near)), $"is between {Decimal(near.From)} and {Decimal(near.To)}");
        }
        if (translation.Of(bare) is not { } claimed) return NotChecked(translation.WhyNot!);
        if (Enclosure.Of(claimed, 256) is not { } known) return AboutANumber(integral.OrPole(new Finding.Unknown("no value is shown for the answer")), $"is {claimed}");
        var equal = integral.OrPole(integral.Is(claimed));
        var result = AboutANumber(equal, $"is {claimed}");
        return equal is Finding.Unknown && integral.IsIn(Around(known.Low, known.High, 30)) is Finding.Proved
            ? result with { Status = CheckStatus.CheckedByNumbers, Reason = "the two are equal in 30 digits, and it is not proved that they are equal" } : result;

        Checked AboutANumber(Finding finding, string claim)
            => Said(finding, $"{about} {claim}{(finding is not Finding.Unknown && integral.HasValues() ? "" : ". It is meant as an improper integral: a limit at infinity, and at each x where there is no value")}");

        // What is said of points in a reason is about F here, and not about the claim.
        Checked Said(Finding finding, string claim, params string[] leftOut)
            => Result(finding, claim, translation, [condition], () => [.. leftOut]) is var said && finding is Finding.Unknown ? said with { Status = CheckStatus.NotChecked } : said;
    }

    private static IntegralEnd? EndOf(Entity e, Translation translation)
        => e is Real { IsFinite: false, IsNaN: false } infinite ? infinite.IsNegative ? IntegralEnd.MinusInfinity : IntegralEnd.Infinity : translation.Of(e) is Term number ? (IntegralEnd)number : null;

    /// <summary>What the kernel says about the integral of one f from a to b.</summary>
    private sealed class Integral(Entity f, Variable x, Term term, IntegralEnd a, IntegralEnd b, Entity? F)
    {
        private readonly List<Term> antiderivatives = [.. Antiderivatives(f, x, F)];

        /// <summary>Whether f is shown to have a value for all x, and there is no infinite end. Then the integral is an ordinary one.</summary>
        public bool HasValues() => a.Number is { } from && b.Number is { } to && DefiniteIntegral.HasValues(term, from, to, out _);

        /// <summary>Whether the integral is this number.</summary>
        public Finding Is(Term value)
        {
            Finding? unknown = null;
            foreach (var F in antiderivatives)
            {
                var finding = DefiniteIntegral.Is(term, a, b, value, F);
                if (finding is not Finding.Unknown) return finding;
                unknown ??= finding;
            }
            return unknown ?? DefiniteIntegral.Is(term, a, b, value);
        }

        /// <summary>Whether it is one of these numbers.</summary>
        public Finding IsIn(Interval near)
        {
            var (atLow, atHigh) = (Is(near.From), Is(near.To));
            // The kernel says in words only on which side it is. A test holds on to them, and with others nothing is shown.
            if (atLow is Finding.Refuted(var low) && low.Contains("smaller")) return atLow;
            if (atHigh is Finding.Refuted(var high) && high.Contains("larger")) return atHigh;
            return (atLow, atHigh) switch
            {
                (Finding.Unknown, _) => atLow,
                (_, Finding.Unknown) => atHigh,
                (Finding.Refuted(var above), Finding.Refuted(var below)) when above.Contains("larger") && below.Contains("smaller") => new Finding.Proved(),
                _ => new Finding.Unknown("it is not said on which side of the ends the integral is")
            };
        }

        /// <summary>If nothing is shown, a pole can still show that no number is the integral.</summary>
        public Finding OrPole(Finding finding) => finding is Finding.Unknown && Pole() is { } pole ? new Finding.Refuted($"there is no integral, also no improper one, {pole}") : finding;

        /// <summary>Why there is no integral, if a pole is found that shows it.</summary>
        public string? Pole()
            => Places().FirstOrDefault(c => IntegralWithPole.HasNoIntegral(term, a, b, c) is Finding.Proved && HasValuesNextTo(term, c)) is { } pole
                ? $"as the integrand is at least k/|{(pole is Term.Constant { Value.IsZero: true } ? Term.X : Term.X - pole)}| in size near x = {pole}, for some k > 0" : null;

        // The ends, and the zeros of what f is divided by. The kernel checks what the engine finds.
        private IEnumerable<Term> Places()
        {
            foreach (var end in new[] { a.Number, b.Number }.OfType<Term>()) yield return end;
            if (a.Number is { } from && b.Number is { } to && !DefiniteIntegral.HasValues(term, from, to, out var near) && near is { } place) yield return place;
            using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
            foreach (var below in Translation.PartsOf(f).Select(Below).OfType<Entity>().Distinct().Where(below => below.ContainsNode(x)))
                foreach (var zero in Translation.PartsOf(below.SolveEquation(x)).OfType<Set.FiniteSet>().SelectMany(set => set.Elements).SelectMany(OfEachPeriod))
                    if (Translation.WhyNotRead(zero) is null && Translation.NamesIn(zero).Count == 0 && new Translation(x.Name, zero).Of(zero) is { } c) yield return c;
        }

        // Such as 2 pi n, for a whole number n. The ones closest to 0 come first.
        private static IEnumerable<Entity> OfEachPeriod(Entity zero)
            => Translation.NamesIn(zero).ToList() is [var n] ? Enumerable.Range(0, 41).Select(k => zero.Substitute(n, k % 2 == 0 ? k / 2 : -(k + 1) / 2).Simplify()) : [zero];

        private static Entity? Below(Entity part) => part switch
        {
            Divf(_, var below) => below,
            Powf(var below, Real { IsNegative: true }) => below,
            Tanf(var angle) => MathS.Cos(angle),
            Secantf(var angle) => MathS.Cos(angle),
            Cotanf(var angle) => MathS.Sin(angle),
            Cosecantf(var angle) => MathS.Sin(angle),
            Logf(var below, _) => below - 1,
            _ => null
        };

        /// <summary>Whether it is shown that next to c the term has a value wherever it does not divide by 0.</summary>
        /// <remarks>f is read as p/q, see <see cref="IntegralWithPole"/>. If all parts have a value that are not a quotient by themselves, f has none only where q is 0. There the engine divides by 0 too, and has none.
        /// Without this, there may be only x next to c for which the engine has a value and the term has none, and nothing would be known about those.</remarks>
        private static bool HasValuesNextTo(Term term, Term c) => term switch
        {
            Term.Sum(var s, var t) => HasValuesNextTo(s, c) && HasValuesNextTo(t, c),
            Term.Product(var s, var t) => HasValuesNextTo(s, c) && HasValuesNextTo(t, c),
            Term.Quotient(var s, var t) => HasValuesNextTo(s, c) && HasValuesNextTo(t, c),
            _ => new[] { 10, 30, 100 }.Any(digits => DefiniteIntegral.HasValues(term, c - 1 / Ten(digits), c + 1 / Ten(digits), out _))
        };
    }

    private static IEnumerable<Term> Antiderivatives(Entity f, Variable x, Entity? F)
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        F ??= f.Integrate(x) is var found and not Integralf ? found : WithSigns(f, x);
        if (F is null) yield break;
        // Each case of a piecewise can be the one that helps, and no condition is of interest.
        foreach (var one in F is Piecewise { Cases: var cases } ? cases.Select(part => part.Expression) : [F is Sumf(var before, Variable c) && c.Name != x.Name ? before : F])
        {
            var (bare, _) = WithoutCondition(one);
            if (Translation.WhyNotRead(bare) is null && Translation.NamesIn(bare).All(name => name == x.Name) && new Translation(x.Name, bare).Of(bare) is { } term) yield return term;
        }
    }

    // |u| is s u, where s is the sign of u. Between the zeros of u, s is a constant. So the engine gets a letter for it, and in the end s is sgn(u) again.
    private static Entity? WithSigns(Entity f, Variable x)
    {
        var signs = new List<(Variable S, Entity U)>();
        var withLetters = f.Replace(part =>
        {
            if (part is not Absf(var u) || !u.ContainsNode(x)) return part;
            if (signs.FindIndex(sign => sign.U == u) is var known && known < 0) signs.Add((MathS.Var($"s_{known = signs.Count}"), u));
            return signs[known].S * u;
        });
        // The u of a later one can have earlier letters in it.
        return signs.Count == 0 ? null : Enumerable.Reverse(signs).Aggregate(withLetters.Integrate(x), (F, sign) => F.Substitute(sign.S, MathS.Signum(sign.U)));
    }
}
