//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

public readonly partial record struct Enclosure
{
    /// <summary>An enclosure of the integral of f from a to b. If this is not null, a, b and f have a value for every x from a to b, both ends included.</summary>
    /// <remarks>
    /// With x = a + (b - a) t it is the integral of (b - a) f over t from 0 to 1, also for b at most a. Cut [0, 1] into parts, until
    /// there is an enclosure of (b - a) f for all t in a part at once. Then f has a value for each of them, and so f is continuous, and the integral over that part
    /// lies between its width times the ends of the enclosure.
    /// </remarks>
    /// <param name="f">The term with x in it.</param><param name="a">The start, without x.</param><param name="b">The end, without x.</param>
    /// <param name="leastDepth">How often each part is halved at least: a part of depth n is 2^-n of the whole. More gives a narrower enclosure.</param>
    /// <param name="near">Where no value is shown, roughly.</param>
    internal static Enclosure? OfIntegral(Term f, Term a, Term b, int leastDepth, out Rational? near)
    {
        Rational low = 0, high = 0;
        var work = 0;
        var integrand = (b - a) * f;
        return ForAllParts(a, b, leastDepth, false, ref work, IsShown, out near, out _) ? new(low, high) : null;

        bool IsShown(Part part, Rational from, Rational width)
        {
            if (part.Of(integrand) is not { } y) return false;
            (low, high) = (low + width * y.Low, high + width * y.High);
            return true;
        }
    }

    /// <summary>Whether the numbers from a to b can be cut into finitely many parts, so that something is shown for each part. Then a and b have a value.</summary>
    /// <remarks>
    /// These numbers are x = a + (b - a) t with t from 0 to 1. Cut [0, 1] into halves, and those into halves, until it is shown for each.
    /// The parts have their ends in common, so together they are all of [0, 1].
    /// </remarks>
    /// <param name="a">The start, without x.</param><param name="b">The end, without x.</param><param name="leastDepth">How often each part is halved at least.</param>
    /// <param name="asksForSigns">See <see cref="Part"/>.</param>
    /// <param name="work">The steps of work until now.</param>
    /// <param name="isShown">Whether it is shown for a part. It also gets the t at which the part begins, and its width in t.</param>
    /// <param name="near">Where it is not shown, roughly.</param><param name="stuck">The same, as an enclosure of all x of the last part.</param>
    /// <param name="deepestCut">How often each part is halved at most.</param>
    /// <param name="mostWork">The limit on the work. A step takes up to some 0.03 milliseconds, and a function is some ten steps.</param>
    internal static bool ForAllParts(Term a, Term b, int leastDepth, bool asksForSigns, ref int work, Func<Part, Rational, Rational, bool> isShown, out Rational? near, out Enclosure? stuck, int deepestCut = 128, int mostWork = 100_000)
    {
        (near, stuck) = (null, null);
        var parts = new Stack<(Rational From, int Depth)>([(0, 0)]);
        while (parts.TryPop(out var next))
        {
            var (from, depth) = next;
            var (width, bits) = (PowerOf2(-depth), 64 + 2 * depth);
            var t = new Part(from, from + width, new Enclosure(from, from + width), bits, false);
            var x = t.Of(At(Term.X));
            work += t.Work;
            var part = new Part(At(from), At(from + width), x, bits, asksForSigns);
            var shown = depth >= leastDepth && x is not null && isShown(part, from, width);
            work += part.Work;
            if (shown) continue;
            if (depth == deepestCut || work >= mostWork)
            {
                near = Of(At(new Rational(Floor(1024 * from + new Rational(1, 2)), 1024)), 64) is { } place ? RoundedDown(place.Low, 10) : null;
                stuck = x;
                return false;
            }
            parts.Push((from + width / 2, depth + 1));
            parts.Push((from, depth + 1));
        }
        return true;

        Term At(Term t) => a + (b - a) * t;
    }
}
