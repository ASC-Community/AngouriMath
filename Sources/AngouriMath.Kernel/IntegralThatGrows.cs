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
    /// <summary>Whether f has no integral from a to b, also no improper one, as it grows without limit for the x that go to one of the places from one side.</summary>
    /// <remarks>
    /// What an integral is, is said in <see cref="IntegralWithPole"/>. Let the place be a or b or between them, or an end that is infinite, and let a and b differ. Then all x close enough to the place on one side of it are from a to b.
    /// Here h is the distance from x to the place c, and h = 1/|x| if the place is infinite. So h goes to 0, and L = ln(1/h) goes to infinity. "All small h" are those of the x on that side.
    /// If there is an integral, f has a value for all x from a to b but finitely many, so for all with h from 0 to some d. The integral of f from the x with h = u to the one with h = d has a limit then if u goes to 0:
    /// it can be the end of a piece, and if it is not, f is continuous there. If there is no limit, there is no integral.
    /// Theorem without F. Let |f| be at least k/(h L) for some k above 0, or k h/L if the place is infinite, for all small h. Then f has no integral from a to b.
    /// Proof. f is continuous and not 0 there, so it keeps its sign. If the place is infinite, x = 1/h or -1/h, and the integral by x is one by h of f/h^2. So in both cases it is at least that of k/(h L) in size.
    /// This one is k (ln ln(1/u) - ln ln(1/d)), as the derivative of ln ln(1/h) by h is -1/(h L). It goes to infinity.
    /// Theorem with F. Let F and its derivative D by the rules have a value for all small h, let F go to infinity or to -infinity there, and let D = f wherever F, D and f have a value. Then f has no integral from a to b.
    /// Proof. If there is one, D = f for all h from 0 to some d. So the integral from one x to the other is the difference of F, see <see cref="DefiniteIntegral"/>, and it has no limit.
    /// For both, nothing has to be known about f and F elsewhere: where the integral of one piece has no limit, the others do not matter.
    /// </remarks>
    /// <param name="f">The term with x in it.</param><param name="places">Places from a to b, for the same a and b. They need not be trusted.</param><param name="where">The place where it is shown to grow, or null.</param>
    /// <param name="F">An antiderivative. If it is given, it is the one that is asked, and if not, f.</param>
    public static Finding HasNoIntegral(Term f, IEnumerable<IntegralPlace> places, out IntegralPlace? where, Term? F = null)
    {
        where = null;
        if (F is not null && Derivative.Of(F) is null) return new Finding.Unknown("F is nested too deeply");
        where = places.FirstOrDefault(place => place.Sides.Any(side => Grows(place.Place, side)));
        if (where is null) return new Finding.Unknown($"at no place that is shown to be from a to b it is shown that {(F is null ? "|f| is large enough" : "F goes to infinity or to -infinity")}");
        return F is null ? new Finding.Proved() : ForEveryX.IsAntiderivative(F, f);

        bool Grows(IntegralEnd place, int side)
        {
            var (isInfinite, limit) = (place.Number is null, new OneSidedLimit(place.Number ?? 0, side));
            // If the size of a term is known, it has a value for all small h, and with a sign it is at least k h^Power L^LogPower e^Exponent there. An e^Exponent that grows is larger than each power of 1/h, see OneSidedLimit.
            if (F is not null) return SizeOf(F) is { Order: > 0, Sign: Sign.Positive or Sign.Negative } && SizeOf(Derivative.Of(F)!) is not null;
            return SizeOf(f) is { Sign: Sign.Positive or Sign.Negative } s && (s.Grows > 0 || s.Grows == 0 && (s.Power - (isInfinite ? 1 : -1)).Sign is var order && (order < 0 || order == 0 && (s.LogPower + 1).Sign >= 0));

            OneSidedLimit.Size? SizeOf(Term t) => limit.SizeOf(isInfinite ? t.At(place.Infinite / Term.X) : t);
        }
    }
}
