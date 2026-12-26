//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//
namespace AngouriMath.Kernel;

/// <summary>Checks the claim that f has no integral from a to b, because it grows without limit at one end of a piece of the line.</summary>
public static class IntegralThatGrows
{
    /// <summary>Whether f has no integral from a to b, also no improper one, as it grows without limit for the x that go to the place from one side.</summary>
    /// <remarks>
    /// What an integral is, is said in <see cref="IntegralWithPole"/>. Let the place be a or b or between them, or an end that is infinite, and let a and b differ. Then x next to the place, on one side of it, are from a to b.
    /// Here h is the distance from x to the place c, and h = 1/|x| if the place is infinite. So h goes to 0, and L = ln(1/h) goes to infinity.
    /// If there is an integral, f has a value for all x from a to b but finitely many, so for all with h from 0 to some d. The integral of f from the x with h = u to the one with h = d has a limit then if u goes to 0:
    /// it can be the end of a piece, and if it is not, f is continuous there. If there is no limit, there is no integral.
    /// Theorem without F. Let |f| be at least k/(h L) for some k above 0, or k h/L if the place is infinite, for all small h. Then f has no integral from a to b.
    /// Proof. f is continuous and not 0 there, so it keeps its sign. If the place is infinite, x = 1/h or -1/h, and the integral by x is one by h of f/h^2. So in both cases it is at least that of k/(h L) in size.
    /// This one is k (ln ln(1/u) - ln ln(1/d)), as the derivative of ln ln(1/h) by h is -1/(h L). It goes to infinity.
    /// Theorem with F. Let F and its derivative D by the rules have a value for all small h, let F go to infinity or to -infinity there, and let D = f wherever F, D and f have a value. Then f has no integral from a to b.
    /// Proof. If there is one, D = f for all h from 0 to some d. So the integral from one x to the other is the difference of F, see <see cref="DefiniteIntegral"/>, and it has no limit.
    /// For both, nothing has to be known about f and F elsewhere: where the integral of one piece has no limit, the others do not matter.
    /// </remarks>
    /// <param name="f">The term with x in it.</param><param name="from">The start, a.</param><param name="to">The end, b.</param><param name="place">Where it grows. It need not be trusted.</param>
    /// <param name="F">An antiderivative. If it is given, it is the one that is asked, and if not, f.</param>
    public static Finding HasNoIntegral(Term f, IntegralEnd from, IntegralEnd to, IntegralEnd place, Term? F = null)
    {
        if (Sides() is not { } sides) return new Finding.Unknown("it is not shown that the place is from a to b, and that a and b differ");
        if (F is not null && Derivative.Of(F) is null) return new Finding.Unknown("F is nested too deeply");
        var (c, X) = (place.Number ?? 0, place.Number is null ? place.Infinite / Term.X : Term.X);
        if (!sides.Any(side => Grows(new(c, side)))) return new Finding.Unknown(F is null ? "it is not shown that |f| is large enough" : "it is not shown that F goes to infinity or to -infinity");
        return F is null ? new Finding.Proved() : ForEveryX.IsAntiderivative(F, f);

        bool Grows(OneSidedLimit limit)
        {
            // If the size of a term is known, it has a value for all small h, and with a sign it is at least k h^Power L^LogPower e^Exponent there. An e^Exponent that grows is larger than each power of 1/h.
            if (F is not null) return SizeOf(F) is { Order: > 0, Sign: Sign.Positive or Sign.Negative } && SizeOf(Derivative.Of(F)!) is not null;
            return SizeOf(f) is { Sign: Sign.Positive or Sign.Negative } s && (s.Grows > 0 || s.Grows == 0 && (s.Power - (place.Number is null ? 1 : -1)).Sign is var order && (order < 0 || order == 0 && (s.LogPower + 1).Sign >= 0));

            OneSidedLimit.Size? SizeOf(Term t) => limit.SizeOf(place.Number is null ? t.At(X) : t);
        }

        // On which sides of the place there are x from a to b: 1 for above, -1 for below. An infinite place is h = 0, and h is above it.
        int[]? Sides()
        {
            if (from.Infinite * to.Infinite == 1 || new[] { from, to }.Any(end => end.Number is { } number && Enclosure.Of(number, 64) is null)) return null;
            if (place.Number is not { } c) return place.Infinite == from.Infinite || place.Infinite == to.Infinite ? [1] : null;
            var (left, right) = (Side(from), Side(to));
            // Both ends on one side, or both at the place, or one of the two is not known.
            if (Enclosure.Of(c, 64) is null || left is null || right is null || left == right) return null;
            return [.. new[] { left.Value, right.Value }.Where(side => side != 0)];

            int? Side(IntegralEnd end) => end.Number is not { } number ? end.Infinite : Decide.SignOf(number - c) switch { Sign.Positive => 1, Sign.Negative => -1, Sign.Zero => 0, _ => null };
        }
    }
}
