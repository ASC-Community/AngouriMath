//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Multithreading;
using PeterO.Numbers;
using System;
using System.Collections.Generic;
using System.Linq;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra
{
    /// <summary>
    /// A power series in <c>w</c> around <c>w -> 0+</c>, truncated at a known exponent, whose
    /// coefficients are arbitrary expressions not containing <c>w</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is what Gruntz's algorithm expands in, and it is not a Taylor series: the
    /// exponents may be negative and fractional, and the coefficients are symbolic rather
    /// than numeric. What is wanted from it in the end is only the leading term, but the
    /// leading terms of a sum can cancel -- which is the whole point of the algorithm, since
    /// e^(x + e^-x) - e^x cancels to every order when its two parts are expanded separately
    /// -- so the series has to be carried far enough to see past the cancellation, and how
    /// far that is is not known in advance. The caller raises the order until a leading term
    /// survives.
    /// </para>
    /// <para>
    /// The value of <c>log(w)</c> is supplied from outside rather than left as a logarithm of
    /// a symbol. Gruntz chooses w as an exponential, so its logarithm is an ordinary
    /// expression in x, and expanding a logarithm needs it: without it the constant term of
    /// <c>log(c * w^e)</c> cannot be told from zero.
    /// </para>
    /// </remarks>
    internal sealed class AsymptoticSeries
    {
        /// <summary>Coefficients by exponent, ascending. None of them contain w.</summary>
        internal SortedDictionary<SeriesExponent, Entity> Terms { get; }

        /// <summary>Nothing is known at or beyond this exponent.</summary>
        internal SeriesExponent Order { get; }

        private AsymptoticSeries(SortedDictionary<SeriesExponent, Entity> terms, SeriesExponent order)
            => (Terms, Order) = (terms, order);

        /// <summary>
        /// The order of a series that is not truncated at all. A constant, a power of w, and
        /// anything built from those by the four operations is known exactly, and saying so
        /// matters: a series carrying a finite order is one whose terms beyond it have been
        /// thrown away, and multiplying by it would throw away the other factor's terms too.
        /// </summary>
        [ConstantField] internal static readonly SeriesExponent Exact = SeriesExponent.Of(1 << 24);

        internal static AsymptoticSeries Constant(Entity value)
        {
            var terms = new SortedDictionary<SeriesExponent, Entity>();
            if (!IsKnownZero(value))
                terms[SeriesExponent.Zero] = value;
            return new AsymptoticSeries(terms, Exact);
        }

        /// <summary>The one term <c>coefficient * w^power</c>.</summary>
        internal static AsymptoticSeries Monomial(Entity coefficient, SeriesExponent power)
        {
            var terms = new SortedDictionary<SeriesExponent, Entity>();
            if (!IsKnownZero(coefficient))
                terms[power] = coefficient;
            return new AsymptoticSeries(terms, Exact);
        }

        /// <summary>
        /// The leading coefficient and its exponent, or <see langword="null"/> if every term
        /// known so far cancelled and the series is indistinguishable from zero at this order.
        /// </summary>
        internal (Entity Coefficient, SeriesExponent Power)? LeadingTerm()
        {
            foreach (var term in Terms)
                if (!IsKnownZero(term.Value))
                {
                    // One that is 0 for some values of the other symbols leads for the rest only: x / (ln(e^a + x) - a)
                    // at 0 has ln(e^a) - a, 0 for every real a, for the leading term of its divisor.
                    // https://github.com/asc-community/AngouriMath/issues/3068
                    if (LimitFunctional.MayVanishForSomeParameters(term.Value))
                        SeriesExponent.Undecided = true;
                    return (term.Value, term.Key);
                }
            return null;
        }

        /// <summary>
        /// Whether the coefficient is zero on the evidence available. A coefficient that
        /// cannot be decided is kept, so that a leading term is never claimed for something
        /// that might have cancelled.
        /// </summary>
        private static bool IsKnownZero(Entity coefficient)
        {
            if (coefficient == Integer.Zero)
                return true;
            var simplified = coefficient.InnerSimplified;
            if (simplified == Integer.Zero)
                return true;
            if (simplified.Evaled is Complex { IsZero: true })
                return true;
            // A sum can cancel term for term where the inner simplification leaves it written
            // out: e^(1/x) - e^(1/x) is what the constant terms of the two exponentials leave in
            // e^x (e^(1/x + e^(-x)) - e^(1/x)), the example Gruntz's algorithm is introduced with.
            // Collecting like terms settles that without a search. It answers 0 provided not
            // x = 0, a zero wherever the coefficient is defined, and the condition excludes a
            // point that says nothing about x running off to infinity -- the same reading as
            // Gruntz.Bare's.
            if (simplified is not (Sumf or Minusf))
                return false;
            var collected = Simplificator.SimplifyChildren(simplified);
            while (collected is Providedf(var value, _))
                collected = value;
            return collected == Integer.Zero;
        }

        private static SortedDictionary<SeriesExponent, Entity> Fresh() => new();

        internal AsymptoticSeries WithOrder(SeriesExponent order)
        {
            if (order.CompareTo(Order) >= 0)
                return this;
            var terms = Fresh();
            foreach (var term in Terms)
                if (term.Key.CompareTo(order) < 0)
                    terms[term.Key] = term.Value;
            return new AsymptoticSeries(terms, order);
        }

        internal AsymptoticSeries Add(AsymptoticSeries other)
        {
            var order = Order.CompareTo(other.Order) <= 0 ? Order : other.Order;
            var terms = Fresh();
            foreach (var term in Terms.Concat(other.Terms))
            {
                if (term.Key.CompareTo(order) >= 0)
                    continue;
                terms[term.Key] = terms.TryGetValue(term.Key, out var already)
                    ? (already + term.Value).InnerSimplified
                    : term.Value;
            }
            return new AsymptoticSeries(terms, order);
        }

        internal AsymptoticSeries Negate()
        {
            var terms = Fresh();
            foreach (var term in Terms)
                terms[term.Key] = (-term.Value).InnerSimplified;
            return new AsymptoticSeries(terms, Order);
        }

        internal AsymptoticSeries Multiply(AsymptoticSeries other)
        {
            // Everything below the leading exponent of one factor is unknown in the product,
            // so the order of the product is each order raised by the other's leading power.
            var mine = LeadingTerm()?.Power ?? Order;
            var theirs = other.LeadingTerm()?.Power ?? other.Order;
            var order = Min(Order.Add(theirs), other.Order.Add(mine));
            var terms = Fresh();
            foreach (var left in Terms)
                foreach (var right in other.Terms)
                {
                    var power = left.Key.Add(right.Key);
                    if (power.CompareTo(order) >= 0)
                        continue;
                    var product = (left.Value * right.Value).InnerSimplified;
                    terms[power] = terms.TryGetValue(power, out var already)
                        ? (already + product).InnerSimplified
                        : product;
                }
            return new AsymptoticSeries(terms, order);
        }

        private static SeriesExponent Min(SeriesExponent a, SeriesExponent b) => a.CompareTo(b) <= 0 ? a : b;

        /// <summary>
        /// Whether the term at <c>w^0</c> is known: a series truncated at or below <c>w^0</c> says nothing about it, and
        /// taking a missing constant for 0 there reads a series that cancelled down to its order as one that vanishes.
        /// </summary>
        private bool KnowsItsConstant => Order.CompareTo(SeriesExponent.Zero) > 0;

        /// <summary>
        /// The series divided by its own leading term, which leaves a series starting at 1.
        /// </summary>
        private AsymptoticSeries? Normalised(out Entity coefficient, out SeriesExponent power)
        {
            coefficient = Integer.Zero;
            power = SeriesExponent.Zero;
            if (LeadingTerm() is not var (c, e))
                return null;
            (coefficient, power) = (c, e);
            var terms = Fresh();
            foreach (var term in Terms)
                if (term.Key.CompareTo(e) >= 0)
                    // The leading coefficient over itself is 1 exactly, and is written so: the
                    // inner simplification leaves x/x as it is, and the rest of the series is
                    // this minus 1, where x/x - 1 would read as a term at w^0 that nothing can
                    // tell from zero.
                    terms[term.Key.Subtract(e)] = term.Key.CompareTo(e) == 0 ? Integer.One : (term.Value / c).InnerSimplified;
            return new AsymptoticSeries(terms, Order.Subtract(e));
        }

        /// <summary>
        /// The series without its constant term: the series minus that term, taken off
        /// exactly rather than subtracted, so that nothing is left at <c>w^0</c> that the zero
        /// test would have to recognise.
        /// </summary>
        internal AsymptoticSeries WithoutConstant()
        {
            var terms = Fresh();
            foreach (var term in Terms)
                if (term.Key.CompareTo(SeriesExponent.Zero) != 0)
                    terms[term.Key] = term.Value;
            return new AsymptoticSeries(terms, Order);
        }

        /// <summary>
        /// The reciprocal, by the geometric series on what is left once the leading term is
        /// taken out. Declines if the leading term cannot be found, since dividing by a
        /// series that might be zero is not something to guess at.
        /// </summary>
        internal AsymptoticSeries? Invert(SeriesExponent requested)
        {
            if (Normalised(out var coefficient, out var power) is not { } unit)
                return null;
            // 1/(1 + d) = 1 - d + d^2 - ..., which terminates because d starts above w^0.
            var rest = unit.WithoutConstant();
            var sum = Constant(1);
            var term = Constant(1);
            var taken = 0;
            for (; taken < MaxExpansionTerms; taken++)
            {
                term = term.Multiply(rest.Negate());
                if (term.LeadingTerm() is not var (_, at) || at.CompareTo(requested) >= 0)
                    break;
                sum = sum.Add(term);
            }
            return sum.WithOrder(KnownTo(requested, rest, taken == MaxExpansionTerms ? taken + 1 : null)).Multiply(Monomial((1 / coefficient).InnerSimplified, power.Negate()));
        }

        /// <summary>How many times over a part may be expanded again to reach the order asked of it.</summary>
        private const int MaxOrderRaises = 3;

        /// <summary>How many terms of a geometric, exponential or logarithmic series to take.</summary>
        private const int MaxExpansionTerms = 24;

        /// <summary>
        /// How far a series in powers of <paramref name="rest"/> is known: as far as was asked and as far as the rest
        /// is known, and where the terms ran out before the order asked for, <paramref name="firstOmitted"/> being the
        /// first power of the rest left out, no further than where that power can start, which is that many times the
        /// rest's leading exponent.
        /// </summary>
        /// <remarks>
        /// The terms stop at <see cref="MaxExpansionTerms"/> whether or not they have reached the order asked
        /// for, and the order claimed was the one asked for regardless, so the terms that were never added were
        /// read as known to be 0. sqrt(1 + w) to w^32 was known only to w^23, and the w^24 to w^31 its powers
        /// were short by did not cancel against the same series written another way: the coefficient
        /// (sqrt(x) + sqrt(x + 1)) / (sqrt(x) (1 + sqrt(1 + 1/x))) - 1, which is 0, was read as positive from
        /// a w^25 term of 2^-50, and the difference quotient of arsinh at sqrt(x) with the step e^(-x), which
        /// tends to 0, had the limit +oo. https://github.com/asc-community/AngouriMath/issues/2850
        /// </remarks>
        private static SeriesExponent KnownTo(SeriesExponent requested, AsymptoticSeries rest, int? firstOmitted)
        {
            var known = Min(requested, rest.Order);
            return firstOmitted is { } omitted && rest.LeadingTerm() is var (_, least)
                ? Min(known, least.Scale(ERational.FromInt32(omitted)))
                : known;
        }

        /// <summary>
        /// The exponential of the series. The argument must not run off to infinity -- a
        /// leading exponent below zero would mean the exponential belongs to a faster
        /// comparability class than w, which the algorithm has already ruled out by putting
        /// it in the set of most rapidly varying subexpressions instead.
        /// </summary>
        internal AsymptoticSeries? Exponentiate(SeriesExponent requested)
        {
            if (!KnowsItsConstant)
                return null;
            var constant = Terms.TryGetValue(SeriesExponent.Zero, out var atZero) ? atZero : Integer.Zero;
            var rest = WithoutConstant();
            if (rest.LeadingTerm() is var (_, least) && least.CompareTo(SeriesExponent.Zero) <= 0)
                return null;
            // exp(constant) is left unexpanded on purpose: it is a coefficient, and opening
            // it up would reveal a function of a faster class than w.
            var scale = MathS.Pow(MathS.e, constant).InnerSimplified;
            var sum = Constant(1);
            var term = Constant(1);
            var i = 1;
            for (; i < MaxExpansionTerms; i++)
            {
                term = term.Multiply(rest).Multiply(Constant(Rational.Create(1, i)));
                if (term.LeadingTerm() is not var (_, at) || at.CompareTo(requested) >= 0)
                    break;
                sum = sum.Add(term);
            }
            return sum.WithOrder(KnownTo(requested, rest, i == MaxExpansionTerms ? i : null)).Multiply(Constant(scale));
        }

        /// <summary>
        /// <paramref name="function"/> of the series, by its Taylor series at the series' constant term: <c>f(c + d) =
        /// sum f^(k)(c) d^k / k!</c>, where <c>d</c>, the rest, starts above <c>w^0</c>. The caller has made sure
        /// <c>f</c> is analytic at the limit of <c>c</c>.
        /// </summary>
        /// <remarks>
        /// <c>f^(k)(c)</c> is a coefficient, left unexpanded as <c>exp(c)</c> is in <see cref="Exponentiate"/>: <c>c</c>
        /// may still hold a function of a slower class than <c>w</c>. Where no term of the rest is known, nothing beyond
        /// its order is known of the result either.
        /// https://github.com/asc-community/AngouriMath/issues/2690
        /// </remarks>
        /// <param name="function">The function the series is put through.</param>
        /// <param name="requested">The order the result is wanted to.</param>
        /// <param name="derivativeAtZero">
        /// The <c>k</c>-th derivative of <paramref name="function"/> at 0, for a function whose derivative is written as
        /// a quotient that has no value there: <c>Si'(t) = sin(t)/t</c> and <c>Shi'(t) = sinh(t)/t</c> are 1 at 0, which
        /// substituting does not say. https://github.com/asc-community/AngouriMath/issues/2694
        /// </param>
        internal AsymptoticSeries? Through(Func<Entity, Entity> function, SeriesExponent requested, Func<int, Entity>? derivativeAtZero = null)
        {
            if (!KnowsItsConstant)
                return null;
            var constant = Terms.TryGetValue(SeriesExponent.Zero, out var atZero) ? atZero : Integer.Zero;
            var rest = WithoutConstant();
            if (rest.LeadingTerm() is var (_, least) && least.CompareTo(SeriesExponent.Zero) <= 0)
                return null;
            var t = Variable.CreateTemp(constant.Vars);
            var derivative = function(t);
            if (At(derivative, 0) is not { } value)
                return null;
            var sum = Constant(value);
            var term = Constant(1);
            var i = 1;
            for (; i < MaxExpansionTerms; i++)
            {
                term = term.Multiply(rest).Multiply(Constant(Rational.Create(1, i)));
                if (term.LeadingTerm() is not var (_, at) || at.CompareTo(requested) >= 0)
                    break;
                derivative = derivative.Differentiate(t).InnerSimplified;
                if (At(derivative, i) is not { } coefficient)
                    return null;
                sum = sum.Add(term.Multiply(Constant(coefficient)));
            }
            return sum.WithOrder(KnownTo(requested, rest, i == MaxExpansionTerms ? i : null));

            // A derivative written as a quotient whose divisor vanishes at the constant would read as no number there,
            // and a coefficient that is no number is no series; where the constant still holds x it is left to the
            // limit of the leading coefficient, which is taken afterwards.
            Entity? At(Entity derivativeOfF, int k)
            {
                if (derivativeAtZero is not null && constant.Evaled is Complex { IsZero: true } && !constant.Vars.Any())
                    return derivativeAtZero(k);
                var coefficient = derivativeOfF.Substitute(t, constant).InnerSimplified;
                return constant.Vars.Any() || coefficient.Evaled is Complex { IsNaN: false, IsFinite: true }
                    ? coefficient
                    : null;
            }
        }

        /// <summary>
        /// The logarithm of the series, given the value of <c>log(w)</c>. The leading term
        /// has to be found, since <c>log</c> of something that might be zero is not something
        /// to guess at.
        /// </summary>
        internal AsymptoticSeries? Logarithm(Entity logarithmOfW, SeriesExponent requested)
        {
            if (Normalised(out var coefficient, out var power) is not { } unit)
                return null;
            var head = (MathS.Ln(coefficient) + power.ToEntity() * logarithmOfW).InnerSimplified;
            // log(1 + d) = d - d^2/2 + d^3/3 - ...
            var rest = unit.WithoutConstant();
            var sum = Constant(head);
            var term = Constant(1);
            var i = 1;
            for (; i < MaxExpansionTerms; i++)
            {
                term = term.Multiply(rest);
                if (term.LeadingTerm() is not var (_, at) || at.CompareTo(requested) >= 0)
                    break;
                sum = sum.Add(term.Multiply(Constant(Rational.Create(i % 2 == 1 ? 1 : -1, i))));
            }
            return sum.WithOrder(KnownTo(requested, rest, i == MaxExpansionTerms ? i : null));
        }

        /// <summary>
        /// The series of <paramref name="expr"/> in <paramref name="w"/> about zero, carried
        /// to <paramref name="order"/>, or <see langword="null"/> if some part of it is not
        /// something this can expand.
        /// </summary>
        internal static AsymptoticSeries? Expand(Entity expr, Variable w, Entity logarithmOfW, SeriesExponent order)
        {
            MultithreadingFunctional.ExitIfCancelled();
            if (!expr.ContainsNode(w))
                return Constant(expr);
            if (expr == w)
                return Monomial(1, SeriesExponent.One);
            switch (expr)
            {
                case Sumf(var left, var right):
                    return Both(left, right, (a, b) => a.Add(b));
                case Minusf(var left, var right):
                    return Both(left, right, (a, b) => a.Add(b.Negate()));
                case Mulf(var left, var right):
                    return Both(left, right, (a, b) => a.Multiply(b));
                case Divf(var left, var right):
                    return Raised(right, (divisor, inner) => divisor.Invert(inner)) is { } inverted
                        && Expand(left, w, logarithmOfW, inverted.Order) is { } dividend
                            ? dividend.Multiply(inverted)
                            : null;
                // w to an irrational constant, which is how Gruntz.Rewrite writes a member of
                // the mrv set whose logarithm is an irrational multiple of w's.
                // https://github.com/asc-community/AngouriMath/issues/2597
                case Powf(var @base, var power) when @base == w && !power.ContainsNode(w)
                                                    && power.Evaled is not Rational
                                                    && SeriesExponent.Of(power) is { } exponent:
                    return Monomial(1, exponent);
                case Powf(var @base, var power) when @base == MathS.e:
                    return Raised(power, (series, _) => series.Exponentiate(order));
                case Powf(var @base, var power) when !power.ContainsNode(w):
                    return RaiseToConstant(@base, power, w, logarithmOfW, order);
                case Powf(var @base, var power):
                    // b^p with w in the exponent is exp(p log b), which the two cases above
                    // between them can expand.
                    return Expand(MathS.Pow(MathS.e, power * MathS.Ln(@base)), w, logarithmOfW, order);
                case Logf(var @base, var antilog) when !@base.ContainsNode(w):
                    return Raised(antilog, (antilogarithm, _) => antilogarithm.Logarithm(logarithmOfW, order)) is { } logarithm
                        ? logarithm.Multiply(Constant((1 / MathS.Ln(@base)).InnerSimplified))
                        : null;
                // Only reached for a function Gruntz.Mrv has found analytic where its argument ends up.
                // https://github.com/asc-community/AngouriMath/issues/2690
                case Sinf(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Sin, order));
                case Cosf(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Cos, order));
                case Tanf(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Tan, order));
                case Cotanf(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Cotan, order));
                case Secantf(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Sec, order));
                case Cosecantf(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Cosec, order));
                case Arctanf(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Arctan, order));
                case Erff(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Erf, order));
                case Erfcf(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Erfc, order));
                case Erfif(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Erfi, order));
                // Si(t) = sum (-1)^j t^(2j+1) / ((2j+1) (2j+1)!) and Shi(t) the same without the signs, so the k-th
                // derivative at 0 is 0 for an even k and (-1)^j / k, or 1 / k, for k = 2j + 1.
                // https://github.com/asc-community/AngouriMath/issues/2694
                case Sif(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Si, order,
                        k => k % 2 == 0 ? Integer.Zero : Rational.Create(k % 4 == 1 ? 1 : -1, k)));
                case Shif(var argument):
                    return Raised(argument, (series, _) => series.Through(MathS.Shi, order,
                        k => k % 2 == 0 ? Integer.Zero : Rational.Create(1, k)));
                default:
                    return null;
            }

            // An operation on a part's series, the part carried further where the result falls short of the order asked
            // of it. A product with a negative power of w cuts the order of a series short, and so do dividing by a
            // series and taking its logarithm, which take its leading term out: w^(-2) ln(1 + w) - w^(-1) asked to w^2
            // comes back known only to w^0, its w^(-1) terms cancelled, and its exponential needs the constant, -1/2,
            // which is there once the logarithm is carried to w^3. Read as 0, it made (1 + 1/x)^(x^2) / e^x at +oo 1,
            // where it is e^(-1/2). A result that is still short is kept: it is right as far as it goes, and the caller
            // raises the order where it needs a term past it.
            // https://github.com/asc-community/AngouriMath/issues/2706
            AsymptoticSeries? Raised(Entity part, Func<AsymptoticSeries, SeriesExponent, AsymptoticSeries?> operation)
            {
                var inner = order;
                AsymptoticSeries? best = null;
                for (var attempt = 0; attempt <= MaxOrderRaises; attempt++)
                {
                    if (Expand(part, w, logarithmOfW, inner) is not { } expanded)
                        return best;
                    if (operation(expanded, inner) is { } result)
                    {
                        best = result;
                        if (result.Order.CompareTo(order) >= 0)
                            return result;
                        inner = inner.Add(order.Subtract(result.Order));
                    }
                    else
                        // Nothing to read at this order -- a constant that is not known, or a leading term that
                        // cancelled -- so the part is carried twice as far.
                        inner = inner.Add(order);
                }
                return best;
            }

            AsymptoticSeries? Both(Entity left, Entity right, Func<AsymptoticSeries, AsymptoticSeries, AsymptoticSeries> combine)
                => Expand(left, w, logarithmOfW, order) is { } a && Expand(right, w, logarithmOfW, order) is { } b
                    ? combine(a, b)
                    : null;
        }

        private static AsymptoticSeries? RaiseToConstant(
            Entity @base, Entity power, Variable w, Entity logarithmOfW, SeriesExponent order)
        {
            var requested = order;
            if (Expand(@base, w, logarithmOfW, order) is not { } expanded)
                return null;
            if (power.Evaled is not Rational exponent)
                return null;
            var wanted = exponent.ERational;
            // A whole power is a product, which keeps the coefficients as they are.
            if (wanted.IsInteger() && wanted.Abs().CompareTo(ERational.FromInt32(MaxExpansionTerms)) <= 0)
            {
                var times = wanted.ToEIntegerIfExact().ToInt32Checked();
                if (times == 0)
                    return Constant(1);
                if (times < 0)
                    return expanded.Invert(order) is { } inverted ? Repeated(inverted, -times) : null;
                return Repeated(expanded, times);
            }
            // Otherwise take the leading term out and use the binomial series on the rest.
            if (expanded.Normalised(out var coefficient, out var leading) is not { } unit)
                return null;
            var rest = unit.WithoutConstant();
            var sum = Constant(1);
            var term = Constant(1);
            var i = 1;
            for (; i < MaxExpansionTerms; i++)
            {
                // The binomial coefficient built up one factor at a time, so that it works
                // for a fractional exponent as much as a whole one.
                var factor = (Rational.Create(wanted) - (i - 1)) / i;
                term = term.Multiply(rest).Multiply(Constant(factor.InnerSimplified));
                if (term.LeadingTerm() is not var (_, at) || at.CompareTo(requested) >= 0)
                    break;
                sum = sum.Add(term);
            }
            sum = sum.WithOrder(KnownTo(requested, rest, i == MaxExpansionTerms ? i : null));
            var scaled = MathS.Pow(coefficient, power).InnerSimplified;
            return sum.Multiply(Monomial(scaled, leading.Scale(wanted)));
        }

        private static AsymptoticSeries Repeated(AsymptoticSeries series, int times)
        {
            var result = Constant(1);
            for (var i = 0; i < times; i++)
                result = result.Multiply(series);
            return result;
        }
    }
}
