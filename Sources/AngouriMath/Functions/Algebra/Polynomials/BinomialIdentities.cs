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
    /// The binomial sums of chapter 8 of Sullivan and Mackey's <i>An Introduction to Proofs</i>
    /// that are not the binomial theorem itself, in closed form: a polynomial in the index
    /// beside the coefficient (Prop 8.4.4, <c>sum(k binomial(n, k), k, 0, n)</c> is
    /// <c>n 2^(n - 1)</c>), Vandermonde's convolution (Prob 8.9.16,
    /// <c>sum(binomial(a, i) binomial(b, k - i), i, 0, k)</c> is <c>binomial(a + b, k)</c>) and
    /// its square case (Prob 8.9.34, <c>sum(binomial(n, k)^2, k, 0, n)</c> is
    /// <c>binomial(2n, n)</c>), the summation identity (Thm 8.4.6,
    /// <c>sum(binomial(i, k), i, 0, n)</c> is <c>binomial(n + 1, k + 1)</c>), the sums over
    /// the even or the odd indices (Ex 8.3.11, each <c>2^(n - 1)</c> for <c>n &gt;= 1</c>), the
    /// trinomial revision summed (Prob 8.9.15, <c>sum(binomial(n, i) binomial(n - i, k - i), i, 0, k)</c>
    /// is <c>2^k binomial(n, k)</c>, and §8.4.5's <c>sum(binomial(n, i) binomial(i, k), i, k, n)</c>,
    /// <c>2^(n - k) binomial(n, k)</c>), the parallel summation (Prob 8.9.19,
    /// <c>sum(binomial(r + i, i), i, 0, n)</c> is <c>binomial(r + n + 1, n)</c>) and Vandermonde along
    /// the upper indices (Prob 8.9.18, <c>sum(binomial(j, a) binomial(m - j, b), j, 0, m)</c> is
    /// <c>binomial(m + 1, a + b + 1)</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A polynomial beside the coefficient</b> is read in the falling factorial basis,
    /// <c>k^m = sum_j S(m, j) k (k - 1) ... (k - j + 1)</c> with the Stirling numbers of the second
    /// kind, because <c>k (k - 1) ... (k - j + 1) binomial(n, k)</c> is
    /// <c>n (n - 1) ... (n - j + 1) binomial(n - j, k - j)</c> -- the chairperson identity
    /// applied <c>j</c> times -- so <c>sum_k k^(j falling) binomial(n, k) x^k y^(n - k)</c> is
    /// <c>n^(j falling) x^j (x + y)^(n - j)</c> by the binomial theorem on what is left. Exact for
    /// every whole <c>n &gt;= 0</c> and every <c>x</c>, <c>y</c>; the empty range below zero is
    /// the piecewise <see cref="PolynomialSummation"/> attaches.
    /// </para>
    /// <para>
    /// <b>Vandermonde</b> summed to a whole <c>k &gt;= 0</c> is an identity of polynomials in <c>a</c>
    /// and <c>b</c>. Summed to a whole <c>a &gt;= 0</c> it is Pascal's rule applied <c>a</c> times. Summed to
    /// <c>b</c>, the upper index of the coefficient that is <c>binomial(b, k - i)</c>, it holds only
    /// where the terms past <c>b</c> are zero, which a whole <c>k &lt;= b</c> or a whole
    /// <c>0 &lt;= a &lt;= b</c> gives (https://github.com/asc-community/AngouriMath/issues/3069). The square
    /// is the case <c>a = b = k = n</c> with <c>binomial(n, k) = binomial(n, n - k)</c>. The summation
    /// identity is Pascal's rule telescoped. Part of <a href="https://github.com/asc-community/AngouriMath/issues/1409">#1409</a>.
    /// </para>
    /// </remarks>
    internal static class BinomialIdentities
    {
        internal static Entity? ClosedForm(Entity expression, Entity var, Entity from, Entity to)
        {
            if (var is not Variable index)
                return null;
            if (to.ContainsNode(index) || !PolynomialSummation.IsWholeOrSymbolic(to)
                || from.ContainsNode(index) || !PolynomialSummation.IsWholeOrSymbolic(from))
                return null;
            var upper = to.InnerSimplified;
            var lower = from.InnerSimplified;
            var summand = expression.InnerSimplified;

            if (lower.Evaled is Integer { IsZero: true }
                && (PolynomialBesideTheCoefficient(summand, index, upper)
                    ?? Vandermonde(summand, index, upper)
                    ?? SummationIdentity(summand, index, upper)
                    ?? OverTheEvenOrTheOddIndices(expression, index, to)
                    ?? TrinomialRevision(summand, index, upper)
                    ?? ParallelSummation(summand, index, upper)) is { } fromZero)
                return fromZero;
            return SubsetsOfASubset(summand, index, lower, upper)
                ?? UpperVandermonde(summand, index, lower, upper);
        }

        /// <summary>
        /// <paramref name="summand"/> with each <c>binomial(n, n - k)</c> written <c>binomial(n, k)</c> where the
        /// range, unless empty, has no negative <c>n</c>, which the symmetry is not of:
        /// <c>sum(binomial(i, i - 1), i, 0, n)</c> is that of <c>i</c>, and in a sum to <c>m</c> from any
        /// start <c>m - i</c> is not negative. <see langword="null"/> where there is none to write so. https://github.com/asc-community/AngouriMath/issues/3071
        /// </summary>
        internal static Entity? Reflected(Entity summand, Entity var, Entity from, Entity to)
        {
            if (var is not Variable index || !summand.Nodes.Any(static node => node is Binomialf(not Number, not Number)))
                return null;
            // The index is the end less w, for w not negative, which is written as the index.
            bool IsNotNegativeByTheEnd(Entity top)
                => MultivariatePolynomial.TryParse(Tidy(top.Substitute(index, to - index)), new Dictionary<Variable, int> { [index] = 0 }) is { } polynomial
                    && polynomial.Terms.All(static term => term.Value.Sign >= 0);
            // And from a number not negative the index is i + from, and a name v that the end s v + c is of,
            // for s > 0, is such that the end is the index and w, with neither i nor w negative; w is
            // written v.
            var first = from.Evaled as Integer;
            var (names, name, slope, shift) = (new Dictionary<Variable, int> { [index] = 0 }, index, (Entity)Integer.One, (Entity)Integer.Zero);
            if (to.Vars.Distinct().ToArray() is [var end] && end != index && TreeAnalyzer.TryGetPolyLinear(to, end, out var s, out var c)
                && s.Evaled is Rational { IsPositive: true } && c.Evaled is Rational)
            {
                names[end] = 1;
                (name, slope, shift) = (end, s, c);
            }
            bool IsNotNegative(Entity top)
            {
                if (IsNotNegativeByTheEnd(top))
                    return true;
                if (first is not { IsNegative: false })
                    return false;
                if (name != index)
                    top = top.Substitute(name, (name + index - shift) / slope);
                return MultivariatePolynomial.TryParse(top.Substitute(index, index + first), names) is { } polynomial
                    && polynomial.Terms.All(static term => term.Value.Sign >= 0);
            }
            var reflected = summand.Replace(node => node is Binomialf(var top, var bottom)
                && Patterns.SmallerComplement(top, bottom) is { } complement && IsNotNegative(top) ? new Binomialf(top, complement) : node);
            return reflected == summand ? null : reflected;
        }

        /// <summary>
        /// <c>binomial(n, i) binomial(n - i, k - i)</c> summed from zero to <c>k</c> or to <c>n</c>:
        /// <c>2^k binomial(n, k)</c> (Prob 8.9.15). Choosing <c>i</c> of the <c>n</c> and then
        /// <c>k - i</c> of the rest is choosing <c>k</c> and then which <c>i</c> of them came first,
        /// <c>binomial(n, i) binomial(n - i, k - i) = binomial(n, k) binomial(k, i)</c>, the
        /// trinomial revision; what is left is the binomial theorem at <c>1 + 1</c>. The terms past
        /// <c>k</c> have a negative lower index and are zero for a whole <c>k</c>, so the range may end at
        /// either. The second coefficient may be written <c>binomial(n - i, n - k)</c>, which is the same
        /// for every <c>n</c> but a negative whole one, where each is zero for <c>k &gt;= 0</c>.
        /// </summary>
        private static Entity? TrinomialRevision(Entity summand, Variable index, Entity upper)
        {
            Entity constant = Integer.One;
            Entity? n = null;
            Entity? k = null;
            Entity? rest = null;
            Entity? restBottom = null;
            foreach (var factor in Mulf.LinearChildren(summand))
            {
                if (!factor.ContainsNode(index))
                    constant *= factor;
                else if (factor is Binomialf(var top, var bottom) && !top.ContainsNode(index) && bottom == index && n is null)
                    n = top;
                else if (factor is Binomialf(var top2, var bottom2) && top2.ContainsNode(index) && rest is null)
                    (rest, restBottom) = (top2, bottom2);
                else
                    return null;
            }
            if (n is null || rest is null || restBottom is null)
                return null;
            // The second coefficient's upper index is n - i, and its lower one k - i, or n - k
            // where the symmetry has taken the smaller of the two.
            if (!Linear(rest, index, out var restSlope, out var restIntercept) || restSlope != -1 || !Same(restIntercept, n))
                return null;
            if (Linear(restBottom, index, out var bottomSlope, out var bottomIntercept) && bottomSlope == -1)
                k = bottomIntercept;
            else if (!restBottom.ContainsNode(index))
                k = Tidy(n - restBottom);
            if (k is null || !Same(upper, k) && !Same(upper, n))
                return null;
            var closed = (constant * MathS.Pow(Integer.Create(2), k) * MathS.Binomial(n, k)).InnerSimplified;
            if (!Same(upper, k))
                return Where(closed, k.In(MathS.Sets.Z), summand, index, Integer.Zero, upper);
            if (bottomSlope == -1 || Same(upper, n) || Boolean.QuantifierFacts.IsWholeAndNotNegative(n))
                return Ranged(closed, upper);
            return MathS.Piecewise(new[]
            {
                new Providedf(closed, PolynomialSummation.AtLeast(upper, Integer.Zero) & n.In(MathS.Sets.Z).Implies(n >= Integer.Zero)),
                new Providedf(Integer.Zero, Entity.Boolean.True),
            }).InnerSimplified;
        }

        /// <summary>
        /// <c>binomial(i + r, i)</c> summed over <c>i</c> from zero to <c>m</c>:
        /// <c>binomial(m + r + 1, m)</c>, the parallel summation (Prob 8.9.19), an identity of
        /// polynomials in <c>r</c>; and <c>binomial(i + r, r)</c>, its spelling by the symmetry for
        /// a whole <c>r &gt;= 0</c>: <c>binomial(m + r + 1, r + 1) - binomial(r, r + 1)</c>, the summation
        /// identity shifted, for every <c>r</c>. The second is 1 at <c>r = -1</c> and zero elsewhere.
        /// https://github.com/asc-community/AngouriMath/issues/3070
        /// </summary>
        private static Entity? ParallelSummation(Entity summand, Variable index, Entity upper)
        {
            Entity constant = Integer.One;
            Entity? top = null;
            Entity? bottom = null;
            foreach (var factor in Mulf.LinearChildren(summand))
            {
                if (!factor.ContainsNode(index))
                    constant *= factor;
                else if (factor is Binomialf(var t, var b) && top is null)
                    (top, bottom) = (t, b);
                else
                    return null;
            }
            if (top is null || bottom is null || !Linear(top, index, out var slope, out var r) || slope != 1 || r.Evaled is Integer { IsZero: true })
                return null;
            Entity closed;
            if (bottom == index)
                closed = MathS.Binomial(Tidy(upper + r + Integer.One), upper);
            else if (Same(bottom, r))
            {
                var next = Tidy(r + Integer.One);
                closed = MathS.Binomial(Tidy(upper + r + Integer.One), next);
                if (!Boolean.QuantifierFacts.IsWholeAndNotNegative(r))
                    closed -= MathS.Binomial(r, next);
            }
            else
                return null;
            return Ranged((constant * closed).InnerSimplified, upper);
        }

        /// <summary>
        /// <c>binomial(n, i) binomial(i, k)</c> summed over <c>i</c> from <c>k</c> (or zero, the terms
        /// below <c>k</c> being zero) to <c>n</c>: <c>2^(n - k) binomial(n, k)</c> (Thm 8.4.6's second
        /// form, §8.4.5). A subset of <c>i</c> and a subset of <c>k</c> of that is a subset of
        /// <c>k</c> and a subset of the rest to go with it,
        /// <c>binomial(n, i) binomial(i, k) = binomial(n, k) binomial(n - k, i - k)</c>, and the
        /// second sums to <c>2^(n - k)</c>.
        /// </summary>
        private static Entity? SubsetsOfASubset(Entity summand, Variable index, Entity lower, Entity upper)
        {
            Entity constant = Integer.One;
            Entity? n = null;
            Entity? k = null;
            foreach (var factor in Mulf.LinearChildren(summand))
            {
                if (!factor.ContainsNode(index))
                    constant *= factor;
                else if (factor is Binomialf(var top, var bottom) && !top.ContainsNode(index) && bottom == index && n is null)
                    n = top;
                else if (factor is Binomialf(var top2, var bottom2) && top2 == index && !bottom2.ContainsNode(index) && k is null)
                    k = bottom2;
                else
                    return null;
            }
            if (n is null || k is null || !Same(upper, n) || !Same(lower, k) && lower.Evaled is not Integer { IsZero: true })
                return null;
            // Over n >= 0 whether the range starts at k or at zero: for k > n both sides are zero,
            // the sum empty or its terms, and so is binomial(n, k); below zero every term is. A k
            // that is not whole, which only a range from zero allows, makes the second sum one of
            // binomial(n - k, i - k) over a part of its range.
            var closed = (constant * MathS.Pow(Integer.Create(2), Tidy(n - k)) * MathS.Binomial(n, k)).InnerSimplified;
            return Same(lower, k) ? Ranged(closed, upper) : Where(closed, k.In(MathS.Sets.Z), summand, index, lower, upper);
        }

        /// <summary>
        /// <c>binomial(j, a) binomial(m - j, b)</c> summed over <c>j</c> from zero to <c>m</c>:
        /// <c>binomial(m + 1, a + b + 1)</c>, Vandermonde's convolution along the upper indices
        /// (Prob 8.9.18, <c>sum(binomial(i - 1, 2) binomial(n - i, 2), i, 1, n) = binomial(n, 5)</c>):
        /// choosing <c>a + b + 1</c> of <c>m + 1</c> in a row, by which of them is the
        /// <c>(a + 1)</c>-th. The index may be shifted, <c>j = i + p</c>, as long as the range is the
        /// whole of <c>0 &lt;= j &lt;= m</c>: below zero the first coefficient is not zero.
        /// </summary>
        /// <remarks>
        /// For a whole <c>b &gt;= 0</c> and any <c>a</c> the sum is
        /// <c>binomial(m + 1, a + b + 1) - sum(binomial(0, a + b + 1 - t) binomial(m + 1, t), t, 0, b)</c>: with
        /// <c>S_b(m)</c> for the sum, Pascal's rule gives <c>S_b(m + 1) - S_b(m) = S_(b - 1)(m)</c>, and
        /// <c>S_0</c> is the summation identity. Each <c>binomial(0, a + b + 1 - t)</c> is zero for a whole
        /// <c>a &gt;= 0</c>, and one of them is 1 for a whole <c>a</c> from <c>-b - 1</c> to -1, where every
        /// term of the sum is zero. With neither index known the closed form carries its condition.
        /// https://github.com/asc-community/AngouriMath/issues/3070
        /// </remarks>
        private static Entity? UpperVandermonde(Entity summand, Variable index, Entity lower, Entity upper)
        {
            Entity constant = Integer.One;
            Entity? p = null, a = null, q = null, b = null;
            foreach (var factor in Mulf.LinearChildren(summand))
            {
                if (!factor.ContainsNode(index))
                    constant *= factor;
                else if (factor is Binomialf(var top, var bottom) && !bottom.ContainsNode(index) && Linear(top, index, out var slope, out var intercept))
                {
                    if (slope == 1 && p is null)
                        (p, a) = (intercept, bottom);
                    else if (slope == -1 && q is null)
                        (q, b) = (intercept, bottom);
                    else
                        return null;
                }
                else
                    return null;
            }
            // j = i + p runs from zero, and m - j = q - i, so m = q + p and the range ends at q.
            if (p is null || a is null || q is null || b is null || !Same((lower + p).InnerSimplified, Integer.Zero) || !Same(upper, q))
                return null;
            var m = Tidy(q + p);
            var rows = Tidy(m + Integer.One);
            var total = Tidy(a + b + Integer.One);
            Entity closed = MathS.Binomial(rows, total);
            var (knownA, knownB) = (Boolean.QuantifierFacts.IsWholeAndNotNegative(a), Boolean.QuantifierFacts.IsWholeAndNotNegative(b));
            if (knownA && knownB)
                return Ranged((constant * closed).InnerSimplified, m);
            if (FewestTerms(a, b) is { } fewest)
            {
                for (var t = 0; t <= fewest; t++)
                    closed -= MathS.Binomial(Integer.Zero, Tidy(total - Integer.Create(t))) * MathS.Binomial(rows, t);
                return Ranged((constant * closed).InnerSimplified, m);
            }
            Entity holds = Entity.Boolean.True;
            if (!knownA)
                holds &= a.In(MathS.Sets.NonNegativeIntegers);
            if (!knownB)
                holds &= b.In(MathS.Sets.NonNegativeIntegers);
            return Where((constant * closed).InnerSimplified, holds, summand, index, lower, upper);
        }

        /// <summary><paramref name="expr"/> as <c>slope index + intercept</c> with a slope of -1, 0 or 1.</summary>
        private static bool Linear(Entity expr, Variable index, out int slope, out Entity intercept)
        {
            slope = 0;
            intercept = expr;
            if (!expr.ContainsNode(index))
                return true;
            if (!TreeAnalyzer.TryGetPolyLinear(expr, index, out var a, out var b) || a.Evaled is not Integer { EInteger: var whole }
                || whole.Abs().CompareTo(EInteger.One) != 0)
                return false;
            (slope, intercept) = (whole.Sign, b.InnerSimplified);
            return true;
        }

        /// <summary>
        /// An index written out of sums of its parts, <c>n - 1 + 1</c> as <c>n</c>, which the inner
        /// simplification leaves nested: small, and only where an identity has matched.
        /// </summary>
        private static Entity Tidy(Entity index) => PartialFractions.Bare(index.Simplify());

        /// <summary>Whether the two are one expression, read through their difference.</summary>
        private static bool Same(Entity left, Entity right)
            => left == right || (left - right).InnerSimplified is Integer { IsZero: true };

        /// <summary>
        /// <c>p(k) binomial(n, k) x^k y^(n - k)</c> summed to <c>n</c>, for a polynomial <c>p</c> of
        /// degree at least one; the degree-zero case is <see cref="BinomialSum"/>'s.
        /// </summary>
        private static Entity? PolynomialBesideTheCoefficient(Entity summand, Variable index, Entity upper)
        {
            Entity? polynomial = null;
            var sawCoefficient = false;
            // ...or the coefficient as its three factorials, n!/(k! (n - k)!), the way
            // BinomialSum reads it.
            var sawTop = false;
            var sawBottomK = false;
            var sawBottomRest = false;
            Entity? powerOfK = null;
            Entity? powerOfRest = null;
            Entity constant = Integer.One;
            foreach (var factor in Mulf.LinearChildren(summand))
            {
                if (!factor.ContainsNode(index))
                {
                    if (!sawTop && factor is Factorialf(var topFactorial) && topFactorial == upper)
                        sawTop = true;
                    else
                        constant *= factor;
                }
                else if (factor is Binomialf(var top, var bottom) && top == upper && bottom == index && !sawCoefficient)
                    sawCoefficient = true;
                else if (factor is Powf(Factorialf(var argument), var power) && power == Integer.MinusOne && argument == index && !sawBottomK)
                    sawBottomK = true;
                else if (factor is Powf(Factorialf(var argument2), var power2) && power2 == Integer.MinusOne
                         && argument2 is Minusf(var upperLeft, var indexRight) && upperLeft == upper && indexRight == index && !sawBottomRest)
                    sawBottomRest = true;
                else if (factor is Powf(var b, var e) && !b.ContainsNode(index) && e == index && powerOfK is null)
                    powerOfK = b;
                else if (factor is Powf(var b2, var e2) && !b2.ContainsNode(index) && e2 is Minusf(var left, var right) && left == upper && right == index && powerOfRest is null)
                    powerOfRest = b2;
                else
                    polynomial = polynomial is null ? factor : polynomial * factor;
            }
            // The top factorial is a constant the identity does not need, and a concrete one
            // has folded into a number before the factors are read: 130! is not a Factorialf
            // by then, so the two below on their own are the coefficient over n!.
            var overTheTopFactorial = false;
            if (sawBottomK && sawBottomRest)
                (sawCoefficient, overTheTopFactorial) = (true, !sawTop);
            else if (sawTop || sawBottomK || sawBottomRest)
                return null;
            if (!sawCoefficient || polynomial is null)
                return null;
            if (!TreeAnalyzer.TryGetPolynomial(polynomial, index, out var monomials) || monomials.Count == 0
                || monomials.Keys.Any(power => power.Sign < 0 || !power.CanFitInInt32()))
                return null;
            var degree = monomials.Keys.Max()!.ToInt32Checked();
            if (degree < 1 || degree > 12)
                return null;

            // p in the falling factorial basis: the coefficient of k^(j falling) is
            // sum_m p_m S(m, j).
            var stirling = StirlingSecondKind(degree);
            var x = powerOfK ?? Integer.One;
            var y = powerOfRest ?? Integer.One;
            var xPlusY = (x + y).InnerSimplified;
            var coefficients = new Entity[degree + 1];
            for (var j = 0; j <= degree; j++)
            {
                Entity coefficient = Integer.Zero;
                for (var m = j; m <= degree; m++)
                    if (monomials.TryGetValue(EInteger.FromInt32(m), out var pm))
                        coefficient += Integer.Create(stirling[m][j]) * pm;
                coefficients[j] = coefficient.InnerSimplified;
            }

            // n^(j falling) x^j (x + y)^(n - j) summed over j, for the symbolic n, or for a
            // concrete one, small, where the power is (x + y)^0 at j = n and is written 1 as
            // the theorem reads it, and the terms past j = n are 0 by their falling factorial.
            Entity Closed(Entity n, int? small)
            {
                Entity closed = Integer.Zero;
                for (var j = 0; j <= degree && (small is null || j <= small); j++)
                {
                    var coefficient = coefficients[j];
                    if (small is not null && upper is Variable name)
                        coefficient = coefficient.Substitute(name, n);
                    if (coefficient.InnerSimplified == Integer.Zero)
                        continue;
                    Entity falling = Integer.One;
                    for (var i = 0; i < j; i++)
                        falling *= i == 0 ? n : n - Integer.Create(i);
                    Entity term = coefficient * falling;
                    if (j > 0 && x != Integer.One)
                        term *= MathS.Pow(x, j);
                    if (small is null || j < small)
                        term *= MathS.Pow(xPlusY, j == 0 ? n : (n - Integer.Create(j)).InnerSimplified);
                    closed += term;
                }
                if (overTheTopFactorial)
                    closed /= MathS.Factorial(n);
                var outside = small is not null && upper is Variable name2 ? constant.Substitute(name2, n) : constant;
                return (outside * closed).InnerSimplified;
            }

            var general = Closed(upper, null);
            if (upper.Evaled is Integer)
                return general;
            // Where x + y may be zero, the powers above are 0^0 or 0 to a negative power at
            // n = 0, ..., degree, which have no value, though the sum has one there.
            // https://github.com/asc-community/AngouriMath/issues/2927
            var atSmall = new List<Entity>();
            if (BinomialSum.MayVanish(xPlusY))
                for (var m = 0; m <= degree; m++)
                    atSmall.Add(Closed(Integer.Create(m), m));
            return BinomialSum.Ranged(general, upper, atSmall);
        }

        /// <summary>
        /// <c>binomial(a, i) binomial(b, c - i)</c>, or the square <c>binomial(n, i)^2</c>, summed
        /// from zero to <c>c</c>, <c>a</c> or <c>b</c>.
        /// </summary>
        private static Entity? Vandermonde(Entity summand, Variable index, Entity upper)
        {
            Entity? a = null;
            Entity? b = null;
            Entity? c = null;
            Entity constant = Integer.One;
            foreach (var factor in Mulf.LinearChildren(summand))
            {
                if (!factor.ContainsNode(index))
                    constant *= factor;
                else if (factor is Powf(Binomialf(var top, var bottom), Integer two) && two == Integer.Create(2) && bottom == index && !top.ContainsNode(index) && a is null && b is null)
                    (a, b, c) = (top, top, top);
                else if (factor is Binomialf(var top2, var bottom2) && !top2.ContainsNode(index) && bottom2 == index && a is null)
                    a = top2;
                else if (factor is Binomialf(var top3, var bottom3) && !top3.ContainsNode(index) && bottom3 is Minusf(var left, var right) && right == index && !left.ContainsNode(index) && b is null)
                    (b, c) = (top3, left);
                else
                    return null;
            }
            if (a is null || b is null || c is null)
                return null;
            var closed = (constant * MathS.Binomial((a == b ? Integer.Create(2) * a : a + b).InnerSimplified, c)).InnerSimplified;
            if (upper == c)
                return Ranged(closed, upper);
            // Past a the terms are zero for any c. A c that is not whole has no binomial(b, c) at a
            // negative whole b, though a + b may not be negative.
            if (upper == a)
                return Ranged(closed.Provided(MathS.Binomial(b, c).DomainCondition), upper);
            return upper == b ? VandermondeToTheSecondUpperIndex(summand, index, constant, a, b, c, closed) : null;
        }

        /// <summary>
        /// <c>binomial(a, i) binomial(b, c - i)</c> summed from zero to <c>b</c>. The terms that may
        /// not be zero are at <c>c - b &lt;= i &lt;= c</c>, so the range leaves out those at
        /// <c>i = b + 1, ..., c</c> where <c>c &gt; b</c>, each zero only where <c>a</c> is whole with
        /// <c>0 &lt;= a &lt; i</c>. Where <c>c - b</c> is a known number, they are taken off the closed
        /// form; where <c>c</c> or <c>a</c> is, the few <c>b</c> below it are given their sums; and
        /// otherwise the closed form carries its condition.
        /// https://github.com/asc-community/AngouriMath/issues/3069
        /// </summary>
        private static Entity? VandermondeToTheSecondUpperIndex(Entity summand, Variable index, Entity constant, Entity a, Entity b, Entity c, Entity closed)
        {
            if (c.Evaled is Integer { IsNegative: true }
                || a.Evaled is Integer { IsNegative: false } wholeA && b.Evaled is Integer wholeB && wholeA.EInteger.CompareTo(wholeB.EInteger) <= 0)
                return Ranged(closed, b);
            if (Tidy(c - b) is Integer gap)
            {
                if (gap.EInteger.Sign <= 0)
                    return Ranged(closed, b);
                // The terms past b, at i = b + j, which are zero where i < c - b or i > a.
                var (first, last, most) = (EInteger.One, gap.EInteger, MaxTermsWritten);
                if (b.Evaled is Integer { EInteger: var end })
                {
                    first = EInteger.Max(first, last.Subtract(end));
                    if (a.Evaled is Integer { IsNegative: false } top)
                        last = EInteger.Min(last, top.EInteger.Subtract(end));
                    most = a.Evaled is Integer ? MaxNumbersAdded : Summationf.MaxExpandedTerms;
                }
                if (last.Subtract(first).CompareTo(EInteger.FromInt32(most)) >= 0)
                    return null;
                Entity past = Integer.Zero;
                for (var j = first; j.CompareTo(last) <= 0; j = j.Add(1))
                    past += (MathS.Binomial(a, (b + Integer.Create(j)).InnerSimplified) * MathS.Binomial(b, gap - Integer.Create(j))).InnerSimplified;
                return Ranged((closed - constant * past).InnerSimplified, b);
            }
            if (FewestTerms(a, c) is { } few)
            {
                var atSmall = new List<Entity>();
                for (var m = 0; m < few; m++)
                {
                    Entity sum = Integer.Zero;
                    for (var i = 0; i <= m; i++)
                        sum += MathS.Binomial(a, i) * MathS.Binomial(m, c - i);
                    atSmall.Add((constant * sum).InnerSimplified);
                }
                return BinomialSum.Ranged(closed, b, atSmall);
            }
            return Where(closed, a.Evaled is Integer { IsNegative: false } ? a <= b : c.In(MathS.Sets.Z) & c <= b, summand, index, Integer.Zero, b);
        }

        /// <summary>The largest number of terms written beside a closed form that has a symbolic bound.</summary>
        private const int MaxTermsWritten = 6;

        /// <summary>The largest number of whole numbers added up to correct a closed form that is a number.</summary>
        private const int MaxNumbersAdded = 1000;

        /// <summary>The smaller of the two that is a whole number from 0 to <see cref="MaxTermsWritten"/>, or <see langword="null"/>.</summary>
        private static int? FewestTerms(Entity left, Entity right)
        {
            static int? Small(Entity value)
                => value.Evaled is Integer { IsNegative: false } whole && whole.EInteger.CompareTo(EInteger.FromInt32(MaxTermsWritten)) <= 0
                    ? whole.EInteger.ToInt32Checked() : null;
            return (Small(left), Small(right)) switch
            {
                (int l, int r) => System.Math.Min(l, r),
                var (l, r) => l ?? r,
            };
        }

        /// <summary>
        /// <paramref name="closed"/> where the range is not empty and <paramref name="holds"/> does, 0
        /// over an empty range, and the sum where the identity does not hold: its first term and the
        /// sum of the rest, since a sum over the whole range would be read here again. The closed
        /// form alone where the condition is settled, and <see langword="null"/> where it never holds.
        /// </summary>
        /// <remarks>
        /// The sum has a value outside the condition, so a <c>provided</c> there would say that it has
        /// none. https://github.com/asc-community/AngouriMath/issues/3070
        /// </remarks>
        private static Entity? Where(Entity closed, Entity holds, Entity summand, Variable index, Entity lower, Entity upper)
        {
            holds = holds.InnerSimplified;
            if (holds == Entity.Boolean.True)
                return Ranged(closed, upper - lower);
            if (holds == Entity.Boolean.False || holds.IsNaN)
                return null;
            var notEmpty = PolynomialSummation.AtLeast(upper, lower);
            var rest = summand.Substitute(index, lower) + new Summationf(summand, index, (lower + Integer.One).InnerSimplified, upper);
            return MathS.Piecewise(new[]
            {
                new Providedf(closed, notEmpty & holds),
                new Providedf(rest, notEmpty),
                new Providedf(Integer.Zero, Entity.Boolean.True),
            }).InnerSimplified;
        }

        /// <summary>
        /// <c>binomial(i, k)</c> summed over <c>i</c> from zero to <c>n</c>. Pascal's rule telescopes it to
        /// <c>binomial(n + 1, k + 1) - binomial(0, k + 1)</c> for every <c>k</c>, and the second is zero for a
        /// whole <c>k &gt;= 0</c>, but 1 at <c>k = -1</c>, where every term is zero. And
        /// <c>i binomial(i - 1, k)</c>, which is <c>(k + 1) binomial(i, k + 1)</c>, the chairperson identity,
        /// for a whole <c>k</c>; for any other its term at <c>i = 0</c> has no value.
        /// https://github.com/asc-community/AngouriMath/issues/3070
        /// </summary>
        private static Entity? SummationIdentity(Entity summand, Variable index, Entity upper)
        {
            Entity constant = Integer.One;
            Entity? k = null;
            var (chaired, before) = (false, false);
            foreach (var factor in Mulf.LinearChildren(summand))
            {
                if (!factor.ContainsNode(index))
                    constant *= factor;
                else if (factor == index && !chaired)
                    chaired = true;
                else if (factor is Binomialf(var top, var bottom) && !bottom.ContainsNode(index) && k is null
                    && (top == index || top is Minusf(var i, Integer one) && i == index && one == Integer.One))
                    (k, before) = (bottom, top != index);
                else
                    return null;
            }
            if (k is null || chaired != before)
                return null;
            Entity hasEachTerm = Entity.Boolean.True;
            if (chaired)
            {
                hasEachTerm = k.In(MathS.Sets.Z).InnerSimplified;
                k = (k + Integer.One).InnerSimplified;
                constant *= k;
            }
            var next = (k + Integer.One).InnerSimplified;
            Entity closed = MathS.Binomial((upper + Integer.One).InnerSimplified, next);
            if (!Boolean.QuantifierFacts.IsWholeAndNotNegative(k))
                closed -= MathS.Binomial(Integer.Zero, next);
            return Ranged((constant * closed).Provided(hasEachTerm).InnerSimplified, upper);
        }

        /// <summary>
        /// <c>binomial(n, 2 l)</c> summed to <c>floor(n/2)</c>, and <c>binomial(n, 2 l + 1)</c> to
        /// <c>floor((n - 1)/2)</c>: each is <c>2^(n - 1)</c> for <c>n &gt;= 1</c>, the two halves of
        /// <c>2^n</c> being equal since their difference is <c>(1 - 1)^n</c>; at <c>n = 0</c> the
        /// even sum is <c>1</c> and the odd one is empty.
        /// </summary>
        private static Entity? OverTheEvenOrTheOddIndices(Entity expression, Variable index, Entity to)
        {
            if (expression is not Binomialf(var n, var bottom) || n.ContainsNode(index))
                return null;
            bool? odd = bottom switch
            {
                Mulf(Integer two, var l) when two == Integer.Create(2) && l == index => false,
                Mulf(var l, Integer two) when two == Integer.Create(2) && l == index => false,
                Sumf(Mulf(Integer two, var l), Integer one) when two == Integer.Create(2) && l == index && one == Integer.One => true,
                Sumf(Mulf(var l, Integer two), Integer one) when two == Integer.Create(2) && l == index && one == Integer.One => true,
                _ => null,
            };
            if (odd is null)
                return null;
            Entity expectedTop = odd.Value ? MathS.Floor((n - Integer.One) / Integer.Create(2)) : MathS.Floor(n / Integer.Create(2));
            if (to.InnerSimplified != expectedTop.InnerSimplified && to != expectedTop)
                return null;
            var half = MathS.Pow(Integer.Create(2), (n - Integer.One).InnerSimplified);
            if (n.Evaled is Integer whole)
                return whole.EInteger.Sign > 0 ? half.InnerSimplified : (odd.Value ? Integer.Zero : Integer.One);
            return MathS.Piecewise(new[]
            {
                new Providedf(half, new GreaterOrEqualf(n, Integer.One)),
                new Providedf(odd.Value ? Integer.Zero : Integer.One, new Equalsf(n, Integer.Zero)),
                new Providedf(Integer.Zero, Entity.Boolean.True),
            }).InnerSimplified;
        }

        /// <summary>The closed form over a range that is empty below <c>upper = 0</c>.</summary>
        private static Entity Ranged(Entity closed, Entity upper)
            => upper.Evaled is Integer
                ? closed
                : MathS.Piecewise(new[]
                {
                    new Providedf(closed, PolynomialSummation.AtLeast(upper, Integer.Zero)),
                    new Providedf(Integer.Zero, Entity.Boolean.True),
                }).InnerSimplified;

        /// <summary>The Stirling numbers of the second kind <c>S(m, j)</c> for <c>m, j</c> up to <paramref name="degree"/>.</summary>
        private static EInteger[][] StirlingSecondKind(int degree)
        {
            var s = new EInteger[degree + 1][];
            for (var m = 0; m <= degree; m++)
            {
                s[m] = new EInteger[degree + 1];
                for (var j = 0; j <= degree; j++)
                    s[m][j] = EInteger.Zero;
            }
            s[0][0] = EInteger.One;
            for (var m = 1; m <= degree; m++)
                for (var j = 1; j <= m; j++)
                    s[m][j] = EInteger.FromInt32(j).Multiply(s[m - 1][j]).Add(s[m - 1][j - 1]);
            return s;
        }
    }
}
