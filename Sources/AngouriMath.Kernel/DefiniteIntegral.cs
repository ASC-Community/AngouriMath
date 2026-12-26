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
    /// If u goes to c and v to d, this goes to F(d) - F(c), with the limit where F has no value.
    /// That is the integral over the piece, or what is called an improper one if f has no value at c or d. All pieces together give F(b) - F(a).
    /// For a above b both sides change their sign, and for a = b both are 0.
    /// If F has no value at a number c between the ends, or jumps there, each piece can still be proved by itself, with the limit of F at c from its own side: the integral from a to c and
    /// the one from c to b add up to the one from a to b. An improper integral is such a sum too, and each of the two has to have a value. Two sides that only cancel each other are not enough.
    /// The integral up to infinity is the limit of F(v) - F(u) for v that goes to infinity. With v = 1/h that is a limit for h that goes to 0, see <see cref="Ways"/>.
    /// F is only a help for the proof. If it is not given or does not help, the bounds of f can still show that the value is wrong.
    /// </remarks>
    public static Finding Is(Term f, IntegralEnd a, IntegralEnd b, Term value, Term? F = null)
    {
        if (a.Infinite * b.Infinite == 1) return new Finding.Unknown("both ends are the same infinity");
        // One x that may be between the ends.
        Rational? example = (a.Number, b.Number) switch
        {
            ({ } c, { } d) => Enclosure.Of(c + d, 64)?.Low / 2,
            (null, null) => 0,
            var (c, d) => Enclosure.Of((c ?? d)!, 64)?.Low + a.Infinite + b.Infinite
        };
        if (example is null) return new Finding.Unknown("it is not shown that both ends have a value");
        Term? difference = null;
        var how = "";
        var why = F is null ? "without an antiderivative this can only be refuted" : ForEveryX.IsAntiderivative(F, f, example) switch
        {
            Finding.Refuted(var reason) => $"F' = f is false for the antiderivative F that was given: {reason}",
            Finding.Unknown(var reason) => $"F' = f is not proved for the antiderivative F that was given: {reason}",
            _ => (difference = Difference(F, f, a, b, out var near, out how)) is not null ? null : $"near x = {near} it is not shown that F has a value, and F' and f for all x but finitely many"
        };
        if (difference is not null)
            // V has no x in it. It is written with the same fractions as the other two.
            return Decide.SignOf(difference - value.At(Term.X)) switch
            {
                Sign.Zero => new Finding.Proved(),
                Sign.Positive => new Finding.Refuted($"the integral is F(b) - F(a){how}, and that is larger"),
                Sign.Negative => new Finding.Refuted($"the integral is F(b) - F(a){how}, and that is smaller"),
                _ => new Finding.Unknown($"the integral is F(b) - F(a){how}, and that is equal to the number given or very close to it and neither is proved, or that number may have no value")
            };
        if (Enclosure.Of(value, 64) is { } claimed && a.Number is { } from && b.Number is { } to)
            foreach (var depth in new[] { 4, 9 })
                if (Enclosure.OfIntegral(f, from, to, depth, out _) is not { } integral) break;
                else if ((integral.Low - claimed.High).Sign > 0) return new Finding.Refuted("the integral is larger, by the bounds of f");
                else if ((integral.High - claimed.Low).Sign < 0) return new Finding.Refuted("the integral is smaller, by the bounds of f");
        return new Finding.Unknown(why!);
    }

    /// <summary>All numbers x that this gives for a number h, for h from one number to another.</summary>
    /// <param name="X">h, 1/h or -1/h, with the letter x for h.</param><param name="From">Where h begins.</param><param name="To">Where h ends.</param>
    private readonly record struct Way(Term X, Term From, Term To);

    /// <summary>The line from a to b. With x = 1/h, the x from 5 to infinity are h from 1/5 to 0, and "x goes to infinity" is "h goes to 0". For -infinity it is x = -1/h.</summary>
    private static Way[] Ways(IntegralEnd a, IntegralEnd b)
    {
        return (a.Number, b.Number) switch
        {
            ({ } c, { } d) => [new(Term.X, c, d)],
            ({ } c, null) => ToInfinity(c, b.Infinite),
            (null, { } d) => [.. ToInfinity(d, a.Infinite).Reverse().Select(way => way with { From = way.To, To = way.From })],
            _ => [new(a.Infinite / Term.X, 0, 1), new(Term.X, a.Infinite, b.Infinite), new(b.Infinite / Term.X, 1, 0)]
        };

        // From c on if c is at least 1, or first from c to 1. For -infinity to -1. From 10^-300 on, 1/x would be up to 10^300, and that is too long a line to cut.
        static Way[] ToInfinity(Term c, int side)
            => Decide.SignOf(side * c - 1) is Sign.Positive or Sign.Zero ? [new(side / Term.X, (side / c).At(Term.X), 0)] : [new(Term.X, c, side), new(side / Term.X, 1, 0)];
    }

    /// <summary>F(b) - F(a), with a limit in the place of a value if there is none. Null if it is not shown that the theorem holds.</summary>
    private static Term? Difference(Term F, Term f, IntegralEnd a, IntegralEnd b, out string? near, out string how)
    {
        var (sum, places, cuts, hasLimits, slope) = ((Term?)null, new List<Term>(), "", false, Derivative.Of(F)!);
        (near, how) = (null, "");
        foreach (var way in Ways(a, b))
        {
            // For each h but 0, these terms have the value that F, F' and f have for that x, or none if those have none.
            var isX = way.X == Term.X;
            var difference = isX ? Difference(F, slope, f, way.From, way.To, out var place, places, out var limits) : Difference(F.At(way.X), slope.At(way.X), f.At(way.X), way.From, way.To, out place, places, out limits);
            if (difference is null)
            {
                near = isX || place is null ? $"{place}" : place.Value.Sign <= 0 ? $"{(way.X is Term.Quotient(Term.Constant { Value.Sign: 1 }, _) ? IntegralEnd.Infinity : IntegralEnd.MinusInfinity)}" : $"{way.X.At(place.Value)}";
                return null;
            }
            sum = sum is null ? difference : sum + difference;
            for (var k = 0; k < places.Count; k++) places[k] = isX ? places[k] : way.X.At(places[k]);
            if (places.Count > 0) cuts += (cuts == "" ? "" : ", ") + string.Join(", ", places);
            hasLimits |= limits;
        }
        how = (cuts == "" ? "" : $" for each piece of the line, cut at x = {cuts}") + (hasLimits ? ", with a limit where F has no value" : "");
        return sum;
    }

    /// <summary>The same between two numbers. The slope is F', and the places are where the line was cut. Null if it is not shown that the theorem holds.</summary>
    /// <remarks>If it is not shown for the line as a whole, the line is cut where it is not, and the differences of the pieces are added. The integral from a to c and the one from c to b
    /// add up to the one from a to b for each number c, so <see cref="PlaceToCut"/> need not be trusted.</remarks>
    private static Term? Difference(Term F, Term slope, Term f, Term a, Term b, out Rational? near, List<Term> places, out bool hasLimits)
    {
        var (lacksASign, limits) = (false, false);
        var difference = Sum(false, out near) ?? (lacksASign ? Sum(true, out near) : null);
        hasLimits = limits;
        return difference;

        Term? Sum(bool asksForSigns, out Rational? near)
        {
            var (work, sum, from) = (0, (Term?)null, a);
            places.Clear();
            limits = false;
            if (Piece(a, b, out near, out _) is { } whole) return whole;
            for (work = 0; work < 100_000;)
            {
                // With these limits the place is known well enough, and the rest of the work is left for the pieces.
                if (Piece(from, b, out _, out var stuck, 50, work + 20_000) is { } last) return Plus(last);
                if (stuck is not { } place || !PlaceToCut.In(place).Any(IsCutAt)) return null;
            }
            return null;

            bool IsCutAt(Term c)
            {
                if (Decide.SignOf(c - from) == Sign.Zero || Piece(from, c, out _, out _, 128, work + 50_000) is not { } piece) return false;
                (sum, from) = (Plus(piece), c);
                places.Add(c);
                return true;
            }

            Term Plus(Term piece) => sum is null ? piece : sum + piece;

            Term? Piece(Term c, Term d, out Rational? near, out Enclosure? stuck, int deepestCut = 128, int mostWork = 100_000)
            {
                var way = Decide.SignOf(d - c) switch { Sign.Positive => 1, Sign.Negative => -1, _ => 0 };
                var ((atC, limitC), (atD, limitD)) = (AtEnd(c, way), AtEnd(d, -way));
                if (!Enclosure.ForAllParts(c, d, 0, asksForSigns, ref work, IsShown, out near, out stuck, deepestCut, mostWork)) return null;
                limits |= (limitC ?? limitD) is not null && HasX();
                return atD - atC;

                bool IsShown(Part part, Rational start, Rational width)
                {
                    var shown = part.Of(F) is not null && part.HasValueExceptForFew(slope) && part.HasValueExceptForFew(f)
                        || limitC is not null && start.IsZero && HasSlopes(new(part, limitC, part.To))
                        || limitD is not null && start + width == 1 && HasSlopes(new(part, limitD, part.From));
                    lacksASign |= part.LacksASign;
                    return shown;
                }
            }

            (Term, OneSidedLimit?) AtEnd(Term c, int side)
            {
                var value = F.At(c, out var steps);
                work += 100 + steps;
                // No enclosure of a part has more bits than this. If F has no x in it, f may still need a limit: 0/(1/h) has no value for h = 0.
                if (side == 0 || Enclosure.Of(value, 320) is not null && HasX()) return (value, null);
                var limit = new OneSidedLimit(c, side);
                var number = limit.SizeOf(F)?.Limit;
                work += limit.Work;
                return number is null ? (value, null) : (number.At(c), limit);
            }
        }

        // A term with x in it has no enclosure if no x is given.
        bool HasX() => Enclosure.Of(F, 64) is null;

        // F and f have a value for all x of the part but the end, and so has the derivative of F.
        bool HasSlopes(PartWithoutEnd part) => part.HasSlope(F) && part.HasSlope(f);
    }

    /// <summary>Whether it is shown that f has a value for every x from a to b, both ends included. If not, the integral may be an improper one.</summary>
    /// <param name="f">The term with x in it.</param><param name="a">The start, without x.</param><param name="b">The end, without x.</param>
    /// <param name="near">Where no value is shown, roughly.</param>
    public static bool HasValues(Term f, Term a, Term b, out Rational? near)
    {
        var lacksASign = false;
        // To ask for signs takes longer, so with the limit on the work it can show less. It is done only if it is needed.
        return AreShown(false, out near) || lacksASign && AreShown(true, out near);

        bool AreShown(bool asksForSigns, out Rational? near)
        {
            var work = 0;
            return Enclosure.ForAllParts(a, b, 0, asksForSigns, ref work, IsShown, out near, out _);
        }

        bool IsShown(Part part, Rational from, Rational width)
        {
            var shown = part.Of(f) is not null;
            lacksASign |= part.LacksASign;
            return shown;
        }
    }
}
