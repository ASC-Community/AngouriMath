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
    /// A summation whose summand is a polynomial in the index times a power with the index in
    /// the exponent: <c>sum(k 2^k, k, 1, n)</c> is <c>(n - 1) 2^(n + 1) + 2</c>, and
    /// <c>sum((-1)^(k - 1) k^2, k, 1, n)</c> is <c>(-1)^(n - 1) n (n + 1)/2</c>, which is
    /// §5.3.4 Try 6 of Sullivan and Mackey's <i>An Introduction to Proofs</i>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The summand is read as <c>p(k) C b^(m k + s)</c>, which is <c>C b^s p(k) r^k</c> with the
    /// ratio <c>r = b^m</c>, the way <see cref="GeometricSeries"/> reads its summand, with a
    /// polynomial <c>p</c> of degree at least one beside the power. For a ratio other than 1
    /// there is a polynomial <c>q</c> of the same degree with <c>q(k + 1) r - q(k) = p(k)</c>,
    /// so that <c>q(k) r^k</c> is a discrete antiderivative of the summand, and the sum from
    /// <c>a</c> to <c>b</c> is <c>q(b + 1) r^(b + 1) - q(a) r^a</c>. The coefficients of
    /// <c>q</c> are found highest first: the coefficient of <c>k^j</c> in <c>q(k + 1) r - q(k)</c>
    /// is <c>(r - 1) q_j + r sum_{i > j} binomial(i, j) q_i</c>, one division by <c>r - 1</c>
    /// each, which is the whole of the linear algebra -- Gosper's algorithm specialised to a
    /// summand whose ratio of consecutive terms is a rational function with a constant
    /// denominator.
    /// </para>
    /// <para>
    /// At <c>r = 1</c> the summand is the polynomial, which <see cref="PolynomialSummation"/>
    /// answers; a symbolic ratio carries <c>provided not r = 1</c>, since the formula divides
    /// by <c>r - 1</c>. To <c>+oo</c> the series converges exactly when <c>|r| &lt; 1</c>, to
    /// <c>-q(a) r^a</c>, since <c>q(k) r^k</c> then goes to zero. Part of
    /// <a href="https://github.com/asc-community/AngouriMath/issues/1409">#1409</a>.
    /// </para>
    /// </remarks>
    internal static class PolynomialGeometricSeries
    {
        /// <summary>
        /// <c>sum(expression, index, from, to)</c> in closed form, or <see langword="null"/>
        /// where the summand is not a polynomial in the index times a power with a whole
        /// multiple of the index in its exponent, or a bound is a number that is neither whole
        /// nor <c>+oo</c>.
        /// </summary>
        internal static Entity? ClosedForm(Entity expression, Entity var, Entity from, Entity to)
        {
            if (var is not Variable index)
                return null;
            if (!PolynomialSummation.IsWholeOrSymbolic(from))
                return null;
            var toInfinity = to.Evaled is Real { IsFinite: false, IsNaN: false, IsNegative: false };
            if (!toInfinity && !PolynomialSummation.IsWholeOrSymbolic(to))
                return null;

            // `k/2^k` as `k 2^(-k)`: the power below the bar is the power with its exponent
            // negated, and the factors are then read as they are read above it.
            var summand = expression.InnerSimplified;
            if (summand is Divf(var over, Powf(var underBase, var underExponent)) && !underBase.ContainsNode(index) && underExponent.ContainsNode(index))
                summand = over * MathS.Pow(underBase, (-underExponent).InnerSimplified);
            Entity? @base = null;
            Entity? exponent = null;
            Entity constant = Integer.One;
            Entity? polynomial = null;
            foreach (var factor in Mulf.LinearChildren(summand))
            {
                if (!factor.ContainsNode(index))
                    constant *= factor;
                else if (factor is Powf(var b, var e) && @base is null && !b.ContainsNode(index) && e.ContainsNode(index))
                {
                    @base = b;
                    exponent = e;
                }
                else
                    polynomial = polynomial is null ? factor : polynomial * factor;
            }
            if (@base is null || polynomial is null || !GeometricSeries.TryReadLinear(exponent!, index, out var slope, out var offset))
                return null;
            if (!TreeAnalyzer.TryGetPolynomial(polynomial, index, out var monomials) || monomials.Count == 0
                || monomials.Keys.Any(power => power.Sign < 0 || !power.CanFitInInt32()))
                return null;
            var degree = monomials.Keys.Max()!.ToInt32Checked();
            if (degree < 1 || degree > 12)
                return null;
            if (@base.Evaled is Complex value && value.IsZero)
                return null;

            // A base that can be zero needs the closed form written so it has a value there
            // wherever the sum has one, as GeometricSeries.AtTheLowestPower does: every power of
            // the base one the sum has or one above it.
            // https://github.com/asc-community/AngouriMath/issues/2928
            var careful = @base.Evaled is not Complex
                && (offset != Integer.Zero || slope < 0 || from.Evaled is not Integer { IsNegative: false });
            if (careful && !(toInfinity && slope < 0))
                return AtTheLowestPower(constant, @base, slope, offset, from, to, toInfinity, polynomial, index, monomials, degree);

            if (offset != Integer.Zero)
                constant *= MathS.Pow(@base, offset);
            var ratio = slope == 1 ? @base : MathS.Pow(@base, Integer.Create(slope));
            var ratioIsANumber = ratio.Evaled is Complex;
            if (ratioIsANumber && ratio.Evaled == Integer.One)
                return null;

            // The coefficients of q, highest first: (r - 1) q_j + r sum_{i > j} C(i, j) q_i = p_j.
            var q = Antidifference(monomials, degree, ratio, reversed: false);
            Entity Q(Entity at) => Evaluate(q, at);

            if (toInfinity)
            {
                Entity limit = -constant * Q(from) * PowerAt(ratio, from);
                if (ratioIsANumber)
                    return ((Complex)ratio.Evaled).Abs() < 1 ? limit.InnerSimplified : null;
                return new Providedf(limit, new Lessf(MathS.Abs(ratio), Integer.One)).InnerSimplified;
            }

            var after = (to + Integer.One).InnerSimplified;
            var closed = PolynomialSummation.Simplest((constant * (Q(after) * PowerAt(ratio, after) - Q(from) * PowerAt(ratio, from))).InnerSimplified);
            // At the empty range to = from - 1 both powers are r^from, which has no value at r = 0 for from = 0.
            var nonEmpty = ratioIsANumber || from.Evaled is Integer { IsPositive: true }
                ? PolynomialSummation.NonEmpty(from, to, constant * polynomial)
                : PolynomialSummation.AtLeast(to, from);
            if (ratioIsANumber)
                return MathS.Piecewise(new[]
                {
                    new Providedf(closed, nonEmpty),
                    new Providedf(Integer.Zero, Entity.Boolean.True),
                }).InnerSimplified;
            return MathS.Piecewise(new[]
            {
                new Providedf(AtOne(constant * polynomial, index, from, to), new Andf(new Equalsf(ratio, Integer.One), nonEmpty)),
                new Providedf(closed, nonEmpty),
                new Providedf(Integer.Zero, Entity.Boolean.True),
            }).InnerSimplified;
        }

        /// <summary>
        /// The closed form for a symbolic base <c>b</c>, which may be zero, with every power of
        /// the base in it one the sum itself has or one above it, so that it has a value at
        /// <c>b = 0</c> wherever the sum does: <c>sum(k y^(k - 2), k, 3, n)</c> is 0 there, as
        /// every term is, where <c>y^(-2)</c> times the antidifference has no value.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2928">#2928</a>.
        /// </summary>
        /// <remarks>
        /// With <c>p = b^|m|</c>. For <c>m &gt; 0</c>, <c>T(k) = q(k) b^(m k + s)</c> with
        /// <c>p q(k + 1) - q(k) = p(k)</c>, the antidifference above with its power of the base
        /// whole. For <c>m &lt; 0</c> the lowest power is the last term's, and
        /// <c>T(k) = q(k) b^(m (k - 1) + s)</c> with <c>q(k + 1) - p q(k) = p(k)</c>, whose
        /// coefficients are <c>q_j = (p_j - sum_{i > j} C(i, j) q_i) / (1 - p)</c>: then
        /// <c>T(k + 1) - T(k) = b^(m k + s) (q(k + 1) - p q(k))</c>, the summand. The sum from
        /// <c>a</c> to <c>z</c> is <c>T(z + 1) - T(a)</c> either way, and the empty range is
        /// handled as <see cref="GeometricSeries"/> handles it. A sum to <c>+oo</c> with
        /// <c>m &lt; 0</c> converges only where <c>|b| &gt; 1</c> and is not read here.
        /// </remarks>
        private static Entity? AtTheLowestPower(Entity constant, Entity @base, int slope, Entity offset, Entity from, Entity to,
            bool toInfinity, Entity polynomial, Variable index, Dictionary<EInteger, Entity> monomials, int degree)
        {
            var step = slope < 0 ? -slope : slope;
            var ratio = step == 1 ? @base : MathS.Pow(@base, Integer.Create(step));
            var reversed = slope < 0;
            var q = Antidifference(monomials, degree, ratio, reversed);
            Entity Exponent(Entity at) => (Integer.Create(slope) * at + offset).InnerSimplified;
            Entity PowerOfBase(Entity exponent) => exponent.Evaled == Integer.Zero ? Integer.One : MathS.Pow(@base, exponent);
            // T(k), with its power of the base: b^(m k + s), or b^(m (k - 1) + s) read backwards.
            Entity T(Entity at) => Evaluate(q, at) * PowerOfBase(reversed ? Exponent(at - Integer.One) : Exponent(at));

            if (toInfinity)
                return new Providedf(-constant * T(from), new Lessf(MathS.Abs(ratio), Integer.One)).InnerSimplified;

            var after = (to + Integer.One).InnerSimplified;
            var closed = PolynomialSummation.Simplest((constant * (T(after) - T(from))).InnerSimplified);
            var atTheEmptyRange = reversed ? Exponent(from - Integer.One) : Exponent(from);
            var range = atTheEmptyRange.Evaled is Integer { IsPositive: true }
                ? PolynomialSummation.NonEmpty(from, to, constant * polynomial)
                : PolynomialSummation.AtLeast(to, from);
            return MathS.Piecewise(new[]
            {
                new Providedf(AtOne(constant * PowerOfBase(offset) * polynomial, index, from, to), new Andf(new Equalsf(ratio, Integer.One), range)),
                new Providedf(closed, range),
                new Providedf(Integer.Zero, Entity.Boolean.True),
            }).InnerSimplified;
        }

        /// <summary>
        /// The coefficients of the antidifference's polynomial, highest first. Forwards,
        /// <c>(r - 1) q_j + r sum_{i > j} C(i, j) q_i = p_j</c>, from <c>r q(k + 1) - q(k) = p(k)</c>;
        /// reversed, <c>(1 - r) q_j + sum_{i > j} C(i, j) q_i = p_j</c>, from
        /// <c>q(k + 1) - r q(k) = p(k)</c>.
        /// </summary>
        private static Entity[] Antidifference(Dictionary<EInteger, Entity> monomials, int degree, Entity ratio, bool reversed)
        {
            var p = new Entity[degree + 1];
            for (var j = 0; j <= degree; j++)
                p[j] = monomials.TryGetValue(EInteger.FromInt32(j), out var coefficient) ? coefficient : Integer.Zero;
            var q = new Entity[degree + 1];
            var divisor = reversed ? Integer.One - ratio : ratio - Integer.One;
            for (var j = degree; j >= 0; j--)
            {
                Entity above = Integer.Zero;
                for (var i = j + 1; i <= degree; i++)
                    above += Integer.Create(Binomial(i, j)) * q[i];
                q[j] = ((p[j] - (reversed ? above : ratio * above)) / divisor).InnerSimplified;
            }
            return q;
        }

        private static Entity Evaluate(Entity[] q, Entity at)
        {
            Entity sum = Integer.Zero;
            for (var j = 0; j < q.Length; j++)
                if (q[j] != Integer.Zero)
                    sum += j == 0 ? q[j] : q[j] * MathS.Pow(at, j);
            return sum;
        }

        /// <summary>
        /// At <c>r = 1</c> the summand is the polynomial, and that sum is the polynomial reader's:
        /// its closed form is the first case of what it answers, over the same range.
        /// </summary>
        private static Entity AtOne(Entity summand, Variable index, Entity from, Entity to)
            => PolynomialSummation.ClosedForm(summand, index, from, to) is Piecewise piecewise
                && piecewise.Cases.FirstOrDefault() is Providedf(var polynomialSum, _)
                ? polynomialSum
                : new Summationf(summand, index, from, to);

        /// <summary>
        /// <c>ratio ^ bound</c>, as the number 1 where the bound is 0, for the reason
        /// <see cref="GeometricSeries"/> gives.
        /// </summary>
        private static Entity PowerAt(Entity ratio, Entity bound)
            => bound.Evaled == Integer.Zero ? Integer.One : MathS.Pow(ratio, bound);

        private static EInteger Binomial(int n, int k)
        {
            var result = EInteger.One;
            for (var i = 1; i <= k; i++)
                result = result.Multiply(n - k + i).Divide(i);
            return result;
        }
    }
}
