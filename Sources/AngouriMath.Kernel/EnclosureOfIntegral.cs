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
    /// With x = a + (b - a) t it is the integral of (b - a) f over t from 0 to 1, also for b at most a. Cut [0, 1] into halves, and those into halves, until
    /// there is an enclosure of (b - a) f for all t in a part at once. Then f has a value for each of them, and so f is continuous, and the integral over that part
    /// lies between its width times the ends of the enclosure. The parts have their ends in common, so together they are all of [0, 1].
    /// </remarks>
    /// <param name="f">The term with x in it.</param><param name="a">The start, without x.</param><param name="b">The end, without x.</param>
    /// <param name="leastDepth">How often each part is halved at least: a part of depth n is 2^-n of the whole. More gives a narrower enclosure.</param>
    /// <param name="near">Where no value is shown, roughly.</param>
    internal static Enclosure? OfIntegral(Term f, Term a, Term b, int leastDepth, out Rational? near)
    {
        // A step of work takes up to some 0.03 milliseconds, and a function is some ten steps.
        const int DeepestCut = 128, MostWork = 100_000;
        near = null;
        Rational low = 0, high = 0;
        var (atT, integrand, work) = (a + (b - a) * Term.X, (b - a) * f, 0);
        var parts = new Stack<(Rational From, int Depth)>([(0, 0)]);
        while (parts.TryPop(out var part))
        {
            var (from, depth) = part;
            var (width, bits) = (PowerOf2(-depth), 64 + 2 * depth);
            var known = new Dictionary<Term, Enclosure?>(ReferenceEqualityComparer.Instance) { [Term.X] = new Enclosure(from, from + width) };
            var x = Of(atT, bits, 0, known);
            work += Steps(known);
            known = new(ReferenceEqualityComparer.Instance) { [Term.X] = x };
            if (depth >= leastDepth && x is not null && Of(integrand, bits, 0, known) is { } y) (low, high) = (low + width * y.Low, high + width * y.High);
            else if (depth < DeepestCut && work < MostWork)
            {
                parts.Push((from + width / 2, depth + 1));
                parts.Push((from, depth + 1));
            }
            else
            {
                near = Of(a + (b - a) * new Rational(Floor(1024 * from + new Rational(1, 2)), 1024), 64) is { } stuck ? RoundedDown(stuck.Low, 10) : null;
                return null;
            }
            work += Steps(known);
        }
        return new(low, high);

        static int Steps(Dictionary<Term, Enclosure?> known) => known.Keys.Sum(part => part is Term.Constant or Term.Sum or Term.Product or Term.Quotient or Term.SquareRoot ? 1 : 10);
    }
}
