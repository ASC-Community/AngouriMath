//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>Checks claims about integrals from a to b.</summary>
public static class DefiniteIntegral
{
    /// <summary>Whether the integral of f from a to b is the value.</summary>
    /// <remarks>
    /// Theorem. Let F have a value for every x from a to b, both ends included. Let its derivative D by the rules and f have a value for all of these x but finitely many,
    /// and let D = f wherever all three have one. Then the integral is F(b) - F(a). F may also have no value at an end, but a limit for x that goes to it from inside.
    /// Then that limit takes the place of F(a) or F(b).
    /// Proof: these few x and the ends cut the line into pieces. A term is made of functions that are continuous wherever they have a value. So F is continuous from a to b,
    /// and f is between the ends c and d of a piece. There F has the derivative D = f, see <see cref="Derivative"/>. So for c &lt; u &lt; v &lt; d the integral of f from u to v is F(v) - F(u).
    /// If u goes to c and v to d, this goes to F(d) - F(c), or to that with the limit at an end where F has no value. That is the integral over the piece, or what is called an improper one if f has no value at c or d. All pieces together give F(b) - F(a).
    /// For a above b both sides change their sign, and for a = b both are 0.
    /// F is only a help for the proof. If it is not given or does not help, the bounds of f can still show that the value is wrong.
    /// </remarks>
    public static Finding Is(Term f, Term a, Term b, Term value, Term? F = null)
    {
        if (Enclosure.Of(a + b, 64) is not { } ends) return new Finding.Unknown("it is not shown that both ends have a value");
        Term? difference = null;
        var why = F is null ? "without an antiderivative this can only be refuted" : ForEveryX.IsAntiderivative(F, f, ends.Low / 2) switch
        {
            Finding.Refuted(var reason) => $"F' = f is false for the antiderivative F that was given: {reason}",
            Finding.Unknown(var reason) => $"F' = f is not proved for the antiderivative F that was given: {reason}",
            _ => (difference = Difference(F, f, a, b, out var near)) is not null ? null : $"near x = {near} it is not shown that F has a value, and F' and f for all x but finitely many"
        };
        if (difference is not null)
            // V has no x in it. It is written with the same fractions as the other two.
            return Decide.SignOf(difference - value.At(Term.X)) switch
            {
                Sign.Zero => new Finding.Proved(),
                Sign.Positive => new Finding.Refuted("the integral is F(b) - F(a), and that is larger"),
                Sign.Negative => new Finding.Refuted("the integral is F(b) - F(a), and that is smaller"),
                _ => new Finding.Unknown("the integral is F(b) - F(a), and that is equal to the number given or very close to it and neither is proved, or that number may have no value")
            };
        if (Enclosure.Of(value, 64) is { } claimed)
            foreach (var cuts in new[] { 4, 9 })
                if (Enclosure.OfIntegral(f, a, b, cuts, out _) is not { } integral) break;
                else if ((integral.Low - claimed.High).Sign > 0) return new Finding.Refuted("the integral is larger, by the bounds of f");
                else if ((integral.High - claimed.Low).Sign < 0) return new Finding.Refuted("the integral is smaller, by the bounds of f");
        return new Finding.Unknown(why!);
    }

    /// <summary>F(b) - F(a), with a limit in the place of a value if there is none. Null if it is not shown that the theorem holds.</summary>
    private static Term? Difference(Term F, Term f, Term a, Term b, out Rational? near)
    {
        var way = Decide.SignOf(b - a) switch { Sign.Positive => 1, Sign.Negative => -1, _ => 0 };
        var ((atA, limitA), (atB, limitB)) = (AtEnd(a, way), AtEnd(b, -way));
        return ForAllParts(a, b, IsShown, out near) ? atB - atA : null;

        // No enclosure of a part has more digits than this.
        (Term, OneSidedLimit?) AtEnd(Term c, int side)
            => F.At(c) is var value && side != 0 && Enclosure.Of(value, 320) is null && new OneSidedLimit(c, side) is var limit && limit.SizeOf(F) is { Limit: { } number } ? (number.At(c), limit) : (value, null);

        bool IsShown(Part part, Rational from, Rational width)
            => part.Of(F) is not null && part.HasValueExceptForFew(Derivative.Of(F)!) && part.HasValueExceptForFew(f)
            || limitA is not null && from.IsZero && HasSlopes(new(part, limitA, part.To))
            || limitB is not null && from + width == 1 && HasSlopes(new(part, limitB, part.From));

        // F and f have a value for all x of the part but the end, and so has the derivative of F.
        bool HasSlopes(PartWithoutEnd part) => part.HasSlope(F) && part.HasSlope(f);
    }

    /// <summary>Whether it is shown that f has a value for every x from a to b, both ends included. If not, the integral may be an improper one.</summary>
    /// <param name="f">The term with x in it.</param><param name="a">The start, without x.</param><param name="b">The end, without x.</param>
    /// <param name="near">Where no value is shown, roughly.</param>
    public static bool HasValues(Term f, Term a, Term b, out Rational? near) => ForAllParts(a, b, (part, _, _) => part.Of(f) is not null, out near);

    // To ask for signs takes longer, so with the limit on the work it can show less. It is done only if it is needed.
    private static bool ForAllParts(Term a, Term b, Func<Part, Rational, Rational, bool> isShown, out Rational? near)
    {
        var lacksASign = false;
        return Enclosure.ForAllParts(a, b, 0, false, IsShown, out near) || lacksASign && Enclosure.ForAllParts(a, b, 0, true, IsShown, out near);

        bool IsShown(Part part, Rational from, Rational width)
        {
            var shown = isShown(part, from, width);
            lacksASign |= part.LacksASign;
            return shown;
        }
    }
}
