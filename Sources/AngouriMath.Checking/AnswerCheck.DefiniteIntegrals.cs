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
    /// So 1/x has no integral from -1 to 1, though the two sides cancel each other. The value "NaN" claims that no number is the integral. This also holds where the integral is infinite, so there both NaN and that infinity can be proved.
    /// The value infinity claims that a piece goes to infinity, and that each other one does too or has an integral. For -infinity it is the same with -f.
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, the values that the engine has for f have this integral, and it is the value of the answer: that of its term, or what the rules of <see cref="AnswerValue"/> give.
    /// Conditions of the answer are decided by the kernel. One that is not is named in <see cref="Checked.LeftOut"/>, and so is what only the engine says. Then the status is <see cref="CheckStatus.ProvedInPart"/> at most, and nothing is refuted.
    /// Theorem. If the status is <see cref="CheckStatus.Refuted"/>, the answer is wrong with every value that the engine can have for it. One of these is shown:
    /// - The integral is a number, and the answer has a value that is another number, or is infinite, or has no value.
    /// - No number is the integral, and the answer has a value that is one.
    /// - The answer is an infinity, and a piece goes to the other one.
    /// So an answer that is not shown to have a value is not refuted: it can have none, or be infinite, and that can be right.
    /// With letters it is about all real numbers for these for which the answer has a real value, see <see cref="IntegralsWithLetters"/>.
    /// A rounded number stands for all numbers that are 10^(-10) times its size away from it, or less, as in <see cref="AreAllRealRoots"/>. The integral is one of those. With too few digits it is only refuted if it does not agree with these, see <see cref="FewDigits"/>.
    /// Proof. The claim is proved about the terms. By rule 1 of <see cref="Translation"/> the engine has the same values as the terms wherever those have one. The kernel shows that f has one for all x but finitely many,
    /// and what the engine has there changes no integral. If there is no integral, that is shown next to one place, a number or infinity, by the size of f there, see <see cref="IntegralThatGrows"/>.
    /// Where the size of a term is known, the term has a value for all x close enough to the place on that side. So there is no x there for which only the engine has a value.
    /// The kernel can also show it by an F that grows. That is not used here: then it does not say that f has a value for these x, so the engine could have values that the kernel knows nothing about.
    /// The sign of an infinite value, for a below b: |f| + f is 2f where f is above 0, and 0 elsewhere. If this is at least k/(h ln(1/h)) for all small h, it is not 0 there. So f is above 0 there and goes to infinity on that piece.
    /// So the value -infinity is wrong. If the integral of |f| - f is 0 too, f is nowhere below 0, but for finitely many x. Then no piece goes to -infinity or has no limit, and the value infinity is right.
    /// </remarks>
    /// <param name="f">The integrand.</param><param name="x">Its variable.</param><param name="from">The first end.</param><param name="to">The other end.</param><param name="value">The answer.</param>
    /// <param name="F">An antiderivative of f. It is only a help for the proof, and need not be right. Without it, the engine is asked for one over the real numbers.</param>
    /// <param name="limit">How long the engine may take to help. Without it, 10 s. With 0 or less it is not asked, and with <see cref="Timeout.InfiniteTimeSpan"/> there is no limit.</param>
    /// <param name="cancellationToken">Ends the check by an exception.</param>
    public static Checked IsDefiniteIntegral(Entity f, Variable x, Entity from, Entity to, Entity value, Entity? F = null, TimeSpan? limit = null, CancellationToken cancellationToken = default)
        => Alone.Do(() => CheckDefiniteIntegral(f, x, from, to, value, F, limit), cancellationToken);

    private static Checked CheckDefiniteIntegral(Entity f, Variable x, Entity from, Entity to, Entity value, Entity? F, TimeSpan? limit)
    {
        if (limit is { } most) Engine.Most = most;
        if ((WhyNoVariable(x) ?? Translation.WhyNotRead(f, x, from, to, value)) is { } why) return NotChecked(why);
        // An x in one of the ends is another one than the x of f. And r in a sum over the roots r of a polynomial is none of these.
        if (new[] { from, to, value }.SelectMany(e => e.FreeVariables).Concat(f.FreeVariables.Where(v => v.Name != x.Name)).Where(v => v is not Constant).Select(v => v.Name).ToHashSet() is { Count: > 0 } names)
        {
            var isRenamed = names.Contains(x.Name);
            if (isRenamed)
            {
                var other = Enumerable.Range(0, int.MaxValue).Select(k => k == 0 ? "t" : $"t_{k}").First(name => !names.Contains(name) && !Translation.NamesIn(f, F ?? 0).Contains(name));
                if (Translation.With(f, x.Name, MathS.Var(other)) is not { } renamed || F is not null && Translation.With(F, x.Name, MathS.Var(other)) is null) return NotChecked("it is too long");
                (f, F, x) = (renamed, F is null ? null : Translation.With(F, x.Name, MathS.Var(other)), MathS.Var(other));
            }
            Translation New() => new(x.Name, f, from, to, value);
            if (Translation.PartsOf(value).Any(part => part is Integralf)) return NotChecked("the answer is still an integral");
            return InLetters(new IntegralsWithLetters(f, x, from, to, value, F, New).Check(), New(), isRenamed ? x.Name : "");
        }
        return CheckWithoutLetters(f, x, from, to, value, F);
    }

    private static Checked CheckWithoutLetters(Entity f, Variable x, Entity from, Entity to, Entity value, Entity? F)
    {
        var answer = new AnswerValue(x.Name);
        var bare = answer.Of(value);
        // Such an answer has no value. But it is one about another case, and not the claim that there is no integral.
        if (answer.False is { } isFalse)
            return CheckWith(MathS.NaN, answer, hasNoValue: true) is { Status: CheckStatus.Refuted } wrong ? wrong : NotChecked($"the condition {Translation.Text(isFalse)} of the answer does not hold, so it has no value");
        if (Translation.PartsOf(bare).Any(part => part is Integralf)) return NotChecked("the answer is still an integral");
        // If there is no rule for an infinity in it, the engine is asked, and what follows from that is not called proved or refuted.
        if (!answer.IsStuck) return CheckWith(bare, answer, hasNoValue: bare == MathS.NaN && value != MathS.NaN);
        if (Engine.WorkedOut(bare) is not { } worked) return NotChecked(TooLate);
        var number = answer.Of(worked);
        if (number is not Real && Translation.PartsOf(number).Any(part => part is Real { IsFinite: false, IsNaN: false })) return NotChecked("there is no rule for an infinity in the answer");
        var (said, isWhat) = (CheckWith(number, answer), $"{Translation.Text(value)} is {Translation.Text(number)}");
        return said.Status switch
        {
            CheckStatus.NotChecked => said,
            CheckStatus.Refuted => said with { Status = CheckStatus.NotChecked, Claim = isWhat, Reason = $"{said.Reason}. But only the engine says that {isWhat}" },
            _ => said with { Status = said.Status == CheckStatus.Proved ? CheckStatus.ProvedInPart : said.Status, LeftOut = [.. said.LeftOut, $"whether {isWhat}: only the engine says so"] }
        };

        Checked CheckWith(Entity bare, AnswerValue answer, bool hasNoValue = false) => CheckIntegralIs(f, x, from, to, bare, answer.Conditions, F, hasNoValue);
    }

    private const string TooLate = "the engine took too long to help";

    private static Checked CheckIntegralIs(Entity f, Variable x, Entity from, Entity to, Entity bare, List<Entity> conditions, Entity? F, bool hasNoValue)
    {
        var translation = new Translation(x.Name, f, from, to, bare);
        if (translation.Of(f) is not { } term || EndOf(from, translation) is not { } a || EndOf(to, translation) is not { } b) return NotChecked(translation.WhyNot!);
        var integral = new Integral(f, x, term, a, b, F);
        var about = $"the integral of {term} from {a} to {b}";

        if (bare is Real { IsFinite: false } none)
        {
            var claim = none.IsNaN ? $"{term} has no integral from {a} to {b}, also no improper one (an infinite one counts as none){(hasNoValue ? ", as the answer has no value" : "")}" : $"{about} is {(none.IsNegative ? "-infinity" : "infinity")}";
            if (none.IsNaN && integral.WhyNone(term) is { } grows) return Said(new Finding.Proved(), $"{claim}, {grows}");
            if (!none.IsNaN && integral.Direction is var direction and not 0)
            {
                // The sign is changed twice at most: if the larger end is the first one, and if the value is -infinity.
                var (size, sameSign) = (Term.Sqrt(term * term), direction * (none.IsNegative ? -1 : 1) * term);
                if (integral.WhyNone(size - sameSign) is { } other) return Said(new Finding.Refuted($"a part of it goes to {(none.IsNegative ? "infinity" : "-infinity")}, {other}"), claim);
                if (integral.WhyNone(size + sameSign) is { } same)
                    return Said(new Finding.Proved(), $"{claim}, {same}", DefiniteIntegral.Is(size - sameSign, a, b, 0, 0) is Finding.Proved ? [] : ["whether the rest of it has a real value or goes to this infinity too: if not, this answer is wrong"]);
            }
            // What is larger or smaller than 0 is an integral that there is. The kernel could refute 0 for another reason.
            return Said(integral.Is(0) switch
            {
                Finding.Proved => new Finding.Refuted("there is one: it is 0"),
                Finding.Refuted(var reason) when reason.Contains("larger") || reason.Contains("smaller") => new Finding.Refuted($"there is one: {reason} than 0"),
                _ => new Finding.Unknown("it is not shown that the integrand grows without limit anywhere")
            }, claim);
        }
        if (bare is Real { IsFinite: true } rounded and not Rational)
        {
            if (FractionOf(rounded) is not { } number) return NotChecked($"{Near.TextOf(bare)} is too large or too small");
            var near = Around(number, number, 10);
            var finding = integral.OrNone(integral.IsIn(near));
            // If the integral agrees with all digits that the number has, that is no reason to call it wrong.
            if (finding is Finding.Refuted && FewDigits.Of(rounded) is { } few && integral.OrNone(integral.IsIn(few.Around(number))) is not Finding.Refuted) return NotChecked(few.Why);
            return AboutANumber(finding, $"is between {Decimal(near.From)} and {Decimal(near.To)}");
        }
        if (translation.Of(bare) is not { } claimed) return NotChecked(translation.WhyNot!);
        if (Enclosure.Of(claimed, 256) is not { } known) return AboutANumber(new Finding.Unknown("no value is shown for the answer"), $"is {claimed}");
        var equal = integral.OrNone(integral.Is(claimed));
        var result = AboutANumber(equal, $"is {claimed}");
        return equal is Finding.Unknown && integral.IsIn(Around(known.Low, known.High, 30)) is Finding.Proved
            ? result with { Status = CheckStatus.CheckedByNumbers, Reason = "the two are equal in 30 digits, and it is not proved that they are equal" } : result;

        Checked AboutANumber(Finding finding, string claim)
            => Said(finding, $"{about} {claim}{(finding is not Finding.Unknown && integral.HasValues() ? "" : ". It is meant as an improper integral: a limit at infinity, and at each x where there is no value")}");

        // What is said of points in a reason is about F here, and not about the claim.
        Checked Said(Finding finding, string claim, params string[] leftOut)
            => InLetters(WithoutMeaning(finding, claim, translation, [.. conditions], () => [.. leftOut]), translation) is var said && finding is Finding.Unknown ? said with { Status = CheckStatus.NotChecked, Reason = Engine.IsLate ? $"{TooLate}: {said.Reason}" : said.Reason } : said;
    }

    private static IntegralEnd? EndOf(Entity e, Translation translation)
        => e is Real { IsFinite: false, IsNaN: false } infinite ? infinite.IsNegative ? IntegralEnd.MinusInfinity : IntegralEnd.Infinity : translation.Of(e) is Term number ? (IntegralEnd)number : null;

    /// <summary>What the kernel says about the integral of one f from a to b.</summary>
    private sealed class Integral(Entity f, Variable x, Term term, IntegralEnd a, IntegralEnd b, Entity? F)
    {
        // The words of the kernel. It does not know who gave the F.
        private const string WasGiven = "the antiderivative F that was given", WithoutF = "without an antiderivative this can only be refuted";

        private readonly List<Term> given = F is null ? [] : [.. Terms(F, x)];
        // The engine is asked only if it is needed.
        private readonly Lazy<List<Term>> found = new(() => [.. FromTheEngine(f, x)]);

        private IEnumerable<(Term F, bool IsGiven)> Antiderivatives()
        {
            foreach (var F in given) yield return (F, true);
            foreach (var F in found.Value) yield return (F, false);
        }

        /// <summary>1 if a is below b, -1 if it is above, and 0 if that is not shown.</summary>
        public int Direction => a.Infinite < b.Infinite ? 1 : a.Infinite > b.Infinite ? -1 : a.Number is { } from && b.Number is { } to ? Decide.SignOf(to - from) switch { Sign.Positive => 1, Sign.Negative => -1, _ => 0 } : 0;

        /// <summary>Whether f is shown to have a value for all x, and there is no infinite end. Then the integral is an ordinary one.</summary>
        public bool HasValues() => a.Number is { } from && b.Number is { } to && DefiniteIntegral.HasValues(term, from, to, out _);

        /// <summary>Whether the integral is this number.</summary>
        public Finding Is(Term value)
        {
            string? why = null;
            foreach (var (F, isGiven) in Antiderivatives())
            {
                var finding = DefiniteIntegral.Is(term, a, b, value, F);
                if (finding is not Finding.Unknown(var reason)) return finding;
                why ??= isGiven ? reason : reason.Replace(WasGiven, "the antiderivative F that the engine found");
            }
            if (why is not null) return new Finding.Unknown(why);
            var bounds = DefiniteIntegral.Is(term, a, b, value);
            return bounds is Finding.Unknown(WithoutF) ? new Finding.Unknown($"{(F is null ? "the engine finds no antiderivative" : "neither the antiderivative that was given nor one of the engine is one")} that the kernel can read, and {WithoutF}") : bounds;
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

        /// <summary>If nothing is shown, it can still be shown that no number is the integral.</summary>
        public Finding OrNone(Finding finding) => finding is Finding.Unknown && WhyNone(term) is { } none ? new Finding.Refuted($"there is no integral, also no improper one, {none}") : finding;

        /// <summary>Why there is no integral, if a place is found where |f| is too large for one.</summary>
        public string? WhyNone(Term f)
            => IntegralThatGrows.HasNoIntegral(f, Places().Select(place => new IntegralPlace(a, b, place)), out var where) is not Finding.Proved ? null
                : where!.Place.Number is { } c ? $"as it grows without limit next to x = {c}: on one side the integrand is at least k/(h*ln(1/h)) in size, for h = |{(c is Term.Constant { Value.IsZero: true } ? Term.X : Term.X - c)}| and some k > 0"
                : $"as it grows without limit for x that goes to {where.Place}: the integrand is at least k/(|x|*ln|x|) in size, for some k > 0";

        // The ends, also infinite ones, and the zeros of what f is divided by. The kernel checks what the engine finds.
        private IEnumerable<IntegralEnd> Places()
        {
            yield return a;
            yield return b;
            if (a.Number is { } from && b.Number is { } to && !DefiniteIntegral.HasValues(term, from, to, out var near) && near is { } place) yield return place;
            foreach (var below in Translation.PartsOf(f).Select(Below).OfType<Entity>().Distinct().Where(below => below.ContainsNode(x)))
                foreach (var zero in Engine.Zeros(below, x))
                    if (Translation.WhyNotRead(zero) is null && Translation.NamesIn(zero).Count == 0 && new Translation(x.Name, zero).Of(zero) is { } c) yield return c;
        }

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
    }

    private static IEnumerable<Term> FromTheEngine(Entity f, Variable x)
        => (Engine.Antiderivative(f, x) is { } found and not Integralf ? found : WithSigns(f, x)) is { } F ? Terms(F, x) : [];

    /// <summary>The terms that an antiderivative gives, without the constant and without conditions. None if it has no term.</summary>
    private static IEnumerable<Term> Terms(Entity F, Variable x)
    {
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
        return signs.Count == 0 ? null : Enumerable.Reverse(signs).Aggregate(Engine.Antiderivative(withLetters, x), (F, sign) => F?.Substitute(sign.S, MathS.Signum(sign.U)));
    }
}
