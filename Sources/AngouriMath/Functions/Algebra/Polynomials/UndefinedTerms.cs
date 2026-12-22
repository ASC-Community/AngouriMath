//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions
{
    /// <summary>
    /// The indices at which the term of a sum or a product has no value, and the range that avoids
    /// them: <c>k/k</c> has none at <c>k = 0</c>, so <c>sum(k/k, k, -1, 200)</c> has none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A closed form reads the term as a polynomial, a power, a coefficient, and reading it cancels
    /// <c>k/k</c> to 1 and <c>(k + 1)!/k!</c> to <c>k + 1</c>, which have a value where the term has
    /// none. The range written out term by term is NaN there, and so is the sum. Where the range is
    /// not known to avoid such an index, the closed form is provided that it does.
    /// </para>
    /// <para>
    /// The indices are the whole roots of what is divided by, raised to a power or taken a logarithm
    /// of, and those that make the argument of a factorial a negative whole number. Each is tried in
    /// the term, so one that a <c>piecewise</c> keeps the term away from is not taken for one.
    /// </para>
    /// https://github.com/asc-community/AngouriMath/issues/3072
    /// </remarks>
    internal static class UndefinedTerms
    {
        /// <summary>Whole numbers from <c>First</c> to <c>Last</c>, either of which may be missing.</summary>
        internal readonly record struct Run(EInteger? First, EInteger? Last);

        /// <summary>The largest bound on the roots of a polynomial between which its signs are listed.</summary>
        private const int LargestRootBound = 1000;

        /// <summary>
        /// <paramref name="closed"/>, a closed form of the sum or the product of
        /// <paramref name="term"/>, where every term has a value: as it is, NaN where one has none,
        /// or provided that the range avoids those that have none. An empty range is
        /// <paramref name="empty"/> whatever the term.
        /// </summary>
        internal static Entity? Excluded(Entity? closed, Entity term, Entity var, Entity from, Entity to, Entity empty)
        {
            if (closed is null || closed.IsNaN || var is not Variable index)
                return closed;
            var runs = Of(term, index, from, to, closed.Nodes.Any(static node => node is Factorialf));
            if (runs.Count == 0)
                return closed;
            var avoided = Avoided(runs, from, to);
            if (avoided == Entity.Boolean.True)
                return closed;
            if (avoided == Entity.Boolean.False)
                return MathS.NaN;
            // Where the first index is one of them, only the empty range avoids it.
            return new Providedf(IsEmpty(from, to) == avoided ? empty : closed, avoided).InnerSimplified;
        }

        /// <summary>
        /// That no index from <paramref name="from"/> to <paramref name="to"/> is in one of the runs,
        /// as an empty range has none, or, with <paramref name="notEmpty"/>, as is asked where the range
        /// is known not to be.
        /// </summary>
        internal static Entity Avoided(IReadOnlyList<Run> runs, Entity from, Entity to, bool notEmpty = false)
        {
            // From a known end, the nearest of them is the one that decides.
            if (from.Evaled is Integer { EInteger: var start })
            {
                var ahead = runs.Where(run => run.Last is null || run.Last.CompareTo(start) >= 0)
                    .Select(run => run.First is { } first && first.CompareTo(start) > 0 ? first : start).ToList();
                return ahead.Count == 0 ? Entity.Boolean.True
                    : notEmpty && ahead.Min()!.Equals(start) ? Entity.Boolean.False : Before(to, ahead.Min()!);
            }
            if (to.Evaled is Integer { EInteger: var end })
            {
                var behind = runs.Where(run => run.First is null || run.First.CompareTo(end) <= 0)
                    .Select(run => run.Last is { } last && last.CompareTo(end) < 0 ? last : end).ToList();
                return behind.Count == 0 ? Entity.Boolean.True
                    : notEmpty && behind.Max()!.Equals(end) ? Entity.Boolean.False : new Greaterf(from, Integer.Create(behind.Max()!)).InnerSimplified;
            }
            Entity all = Entity.Boolean.True;
            foreach (var (first, last) in runs)
            {
                Entity avoids = Entity.Boolean.False;
                if (last is not null)
                    avoids |= new Greaterf(from, Integer.Create(last));
                if (first is not null)
                    avoids |= Before(to, first);
                // One index is in the range where it is neither below it nor above, but a run may
                // lie on both sides of an empty one.
                if (!notEmpty && (first is null || last is null || !first.Equals(last)))
                    avoids |= IsEmpty(from, to);
                all &= avoids;
            }
            return all.InnerSimplified;
        }

        private static Entity Before(Entity to, EInteger index)
            => to.Evaled is Real { IsNaN: false } end ? (Entity)(end < Integer.Create(index)) : new Lessf(to, Integer.Create(index)).InnerSimplified;

        private static Entity IsEmpty(Entity from, Entity to)
            => from.Evaled is Integer { EInteger: var start } ? Before(to, start)
                : to.Evaled is Real { IsFinite: false } ? Entity.Boolean.False : new Lessf(to, from).InnerSimplified;

        /// <summary>
        /// The indices in the range at which <paramref name="term"/> has no value. From a known end
        /// the first such index of a factorial stands for the rest. Between two names the poles of a
        /// factorial are left out where <paramref name="hasAFactorial"/> says that the closed form
        /// still has one, which has no value there of itself.
        /// </summary>
        private static List<Run> Of(Entity term, Variable index, Entity from, Entity to, bool hasAFactorial)
        {
            var runs = new List<Run>();
            var tried = new HashSet<EInteger>();
            bool HasNoValue(EInteger at) => term.Substitute(index, Integer.Create(at)).Evaled.IsNaN;
            void Try(EInteger at)
            {
                if (tried.Add(at) && HasNoValue(at))
                    runs.Add(new(at, at));
            }
            foreach (var node in term.Nodes)
            {
                switch (node)
                {
                    case Divf(_, var divisor) when divisor.ContainsNode(index):
                        foreach (var root in WholeRoots(divisor, index)) Try(root);
                        break;
                    case Powf(var @base, var exponent) when @base.ContainsNode(index) && exponent.Evaled is not Real { IsPositive: true }:
                        foreach (var root in WholeRoots(@base, index)) Try(root);
                        break;
                    case Logf(var @base, var antilogarithm) when node.ContainsNode(index):
                        foreach (var root in WholeRoots(antilogarithm, index).Concat(WholeRoots(@base, index)).Concat(WholeRoots(@base - Integer.One, index)).ToList()) Try(root);
                        break;
                    case Factorialf(var argument) when argument.ContainsNode(index)
                        && TreeAnalyzer.TryGetPolyLinear(argument, index, out var a, out var b) && a.Evaled is Rational { IsZero: false } slope && b.Evaled is Rational constant:
                        foreach (var run in PolesOfAFactorial(slope.ERational, constant.ERational, from, to, hasAFactorial))
                            if ((run.First ?? run.Last) is { } nearest && HasNoValue(nearest))
                                runs.Add(run);
                        break;
                }
            }
            return runs;
        }

        /// <summary>The indices <c>k</c> in the range at which <c>slope k + constant</c> is a negative whole number.</summary>
        private static IEnumerable<Run> PolesOfAFactorial(ERational slope, ERational constant, Entity from, Entity to, bool hasAFactorial)
        {
            bool IsAPole(EInteger k)
            {
                var value = slope.Multiply(ERational.FromEInteger(k)).Add(constant).ToLowestTerms();
                return value.IsInteger() && value.Sign < 0;
            }
            // slope k + constant <= -1 is k <= edge for a positive slope and k >= edge for a negative one,
            // and the whole values among them repeat with the denominator of the slope.
            var edge = ERational.FromInt32(-1).Subtract(constant).Divide(slope);
            var period = slope.ToLowestTerms().Denominator;
            if (!period.CanFitInInt32() || period.ToInt32Checked() > LargestRootBound)
                yield break;
            var (rising, steps) = (slope.Sign > 0, period.ToInt32Checked());
            if (from.Evaled is Integer { EInteger: var start })
            {
                if (!rising && Ceiling(edge) is var first && first.CompareTo(start) > 0)
                    start = first;
                for (var i = 0; i < steps; i++)
                    if (IsAPole(start.Add(i)))
                    {
                        yield return new(start.Add(i), start.Add(i));
                        yield break;
                    }
            }
            else if (to.Evaled is Integer { EInteger: var end })
            {
                if (rising && Floor(edge) is var last && last.CompareTo(end) < 0)
                    end = last;
                for (var i = 0; i < steps; i++)
                    if (IsAPole(end.Subtract(i)))
                    {
                        yield return new(end.Subtract(i), end.Subtract(i));
                        yield break;
                    }
            }
            else if (steps == 1 && constant.ToLowestTerms().IsInteger() && !hasAFactorial)
                yield return rising ? new(null, Floor(edge)) : new(Ceiling(edge), null);
        }

        /// <summary>
        /// The whole roots of a product of powers of polynomials in <paramref name="index"/> with
        /// rational coefficients, and 0 where every term of a polynomial with others has the index.
        /// </summary>
        private static IEnumerable<EInteger> WholeRoots(Entity expression, Variable index)
        {
            foreach (var factor in Mulf.LinearChildren(expression))
            {
                var polynomial = factor;
                while (polynomial is Powf or Absf)
                    polynomial = polynomial is Powf(var @base, _) ? @base : ((Absf)polynomial).Argument;
                if (polynomial == index)
                    yield return EInteger.Zero;
                else if (polynomial is Mulf or Divf)
                {
                    foreach (var root in WholeRoots(polynomial is Divf(var over, _) ? over : polynomial, index))
                        yield return root;
                }
                else if (polynomial.ContainsNode(index) && TreeAnalyzer.TryGetPolynomial(polynomial, index, out var monomials))
                {
                    if (NotPositive(monomials, zeros: true) is { } runs)
                        foreach (var run in runs)
                            for (var root = run.First!; root.CompareTo(run.Last!) <= 0; root = root.Add(1))
                                yield return root;
                    else if (monomials.Keys.All(static power => power.Sign > 0))
                        yield return EInteger.Zero;
                }
            }
        }

        /// <summary>
        /// The runs of whole numbers at which a polynomial with rational coefficients is not
        /// positive, or with <paramref name="zeros"/> at which it is zero; <see langword="null"/>
        /// where a coefficient is not rational or a root may be past <see cref="LargestRootBound"/>.
        /// </summary>
        internal static List<Run>? NotPositive(Dictionary<EInteger, Entity> monomials, bool zeros = false)
        {
            var terms = new List<(int Power, ERational Coefficient)>();
            foreach (var pair in monomials)
            {
                if (pair.Value.InnerSimplified is not Rational coefficient || pair.Key.Sign < 0 || !pair.Key.CanFitInInt32())
                    return null;
                if (!coefficient.IsZero)
                    terms.Add((pair.Key.ToInt32Checked(), coefficient.ERational));
            }
            var runs = new List<Run>();
            if (terms.Count == 0)
            {
                if (!zeros)
                    runs.Add(new(null, null));
                return runs;
            }
            var (degree, leading) = terms.OrderByDescending(static term => term.Power).First();
            // Cauchy's bound: past it every value has the sign of the leading term.
            var ratio = ERational.Zero;
            foreach (var (power, coefficient) in terms)
                if (power != degree && coefficient.Divide(leading).Abs() is var size && size.CompareTo(ratio) > 0)
                    ratio = size;
            var bound = Ceiling(ratio.Add(ERational.One));
            if (degree == 1)
            {
                // One root, however far.
                var root = terms.Where(static term => term.Power == 0).Select(static term => term.Coefficient).DefaultIfEmpty(ERational.Zero).Single().Negate().Divide(leading).ToLowestTerms();
                if (!zeros)
                    runs.Add(leading.Sign > 0 ? new(null, Floor(root)) : new(Ceiling(root), null));
                else if (root.IsInteger())
                    runs.Add(new(root.ToEInteger(), root.ToEInteger()));
                return runs;
            }
            if (bound.CompareTo(EInteger.FromInt32(LargestRootBound)) > 0)
                return null;
            var end = bound.ToInt32Checked();
            EInteger? from = null;
            var open = false;
            for (var k = -end; k <= end; k++)
            {
                var value = ERational.Zero;
                foreach (var (power, coefficient) in terms)
                    value = value.Add(coefficient.Multiply(ERational.FromEInteger(EInteger.FromInt32(k).Pow(power))));
                var taken = zeros ? value.IsZero : value.Sign <= 0;
                if (taken && !open)
                    // The first is past every root, so a run that starts there has no start.
                    (open, from) = (true, k == -end && !zeros ? null : EInteger.FromInt32(k));
                else if (!taken && open)
                {
                    runs.Add(new(from, EInteger.FromInt32(k - 1)));
                    open = false;
                }
            }
            if (open)
                runs.Add(new(from, zeros ? EInteger.FromInt32(end) : null));
            return runs;
        }

        private static EInteger Floor(ERational value)
        {
            var lowest = value.ToLowestTerms();
            var parts = lowest.Numerator.DivRem(lowest.Denominator);
            return parts[1].Sign < 0 ? parts[0].Subtract(1) : parts[0];
        }

        private static EInteger Ceiling(ERational value) => Floor(value.Negate()).Negate();
    }
}
