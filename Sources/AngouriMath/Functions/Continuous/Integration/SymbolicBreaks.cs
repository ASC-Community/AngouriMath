//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Convenience;
using AngouriMath.Functions;
using AngouriMath.Functions.Algebra;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        /// <summary>
        /// The integral <paramref name="value"/>, taken as <c>F(b) - F(a)</c> where a bound or a parameter of the
        /// antiderivative <c>F</c> is a symbol, with what <c>F</c> steps by at each of its breaks between the bounds taken
        /// off, on the condition that no pole is between them; <see langword="null"/> where that cannot be written.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Whether a break is between the bounds is a question about the symbols. A jump by a finite <c>J</c> at <c>c</c>
        /// needs no condition: <c>F(x) - J sgn(x - c)/2</c> is continuous there, and so is <c>F(x) - J floor((x - c)/T)</c>
        /// across every jump of an antiderivative that has them a period <c>T</c> apart. So the integral of
        /// <c>1/(2 + cos(x))</c> over <c>[0, a]</c>, which was right for <c>|a| &lt; pi</c> alone, is right for every real
        /// <c>a</c>. Where <c>F</c> is unbounded the integral diverges, and there the answer is provided that the bounds
        /// are on one side of the pole: <c>1/(x - a)^2</c> over <c>[0, 1]</c> was <c>1/(a^2 - a)</c>, which is negative
        /// for <c>0 &lt; a &lt; 1</c>, and is that provided <c>a &lt;= 0 or a &gt;= 1</c>.
        /// </para>
        /// <para>
        /// The parameters are read as real numbers, as everywhere on the real line. Which breaks can be between the
        /// bounds, and whether <c>F</c> is unbounded at one, jumps or is continuous, is read at sampled values of them. That
        /// chooses what to write, and is never taken as a proof: a jump taken off is the difference of two limits, and a
        /// condition says exactly where the break is not between the bounds.
        /// https://github.com/asc-community/AngouriMath/issues/3074
        /// </para>
        /// </remarks>
        private static Entity? WithItsSymbolicBreaks(Entity antiderivative, Variable x, Entity from, Entity to, Entity value, Entity? given,
            bool fromIsTakenInside = false, bool toIsTakenInside = false, Entity? integrand = null)
        {
            if (value.IsNaN || value.InnerSimplified.IsNaN)
                return value;
            if (symbolicBreaks is null || symbolicBreaksUnder is null || !SettingsState.StillHolds(symbolicBreaksUnder))
            {
                symbolicBreaks = new();
                symbolicBreaksUnder = SettingsState.Snapshot();
            }
            var (into, stamp) = (symbolicBreaks, symbolicBreaksUnder);
            var key = (antiderivative, x, from, to, given, integrand, fromIsTakenInside, toIsTakenInside);
            if (!into.TryGetValue(key, out var found))
            {
                found = new BreaksBetweenTheBounds(x, given, integrand, fromIsTakenInside, toIsTakenInside).Of(antiderivative, from, to);
                if (SettingsState.StillHolds(stamp))
                {
                    if (into.Count >= 256)
                        into.Clear();
                    into[key] = found;
                }
            }
            if (found is not var (steps, condition))
                return null;
            if (steps.Evaled is Number.Real { IsFinite: false } diverges)
                return diverges;
            var continuous = steps == Number.Integer.Zero ? value : value - steps;
            return condition == Boolean.True ? continuous : new Providedf(continuous, condition);
        }

        [System.ThreadStatic] private static Dictionary<(Entity, Variable, Entity, Entity, Entity?, Entity?, bool, bool), (Entity Steps, Entity Condition)?>? symbolicBreaks;
        [System.ThreadStatic] private static object?[]? symbolicBreaksUnder;

        /// <summary>
        /// What an antiderivative steps by between two bounds, and where no pole of it is between them.
        /// </summary>
        private sealed class BreaksBetweenTheBounds
        {
            /// <summary>What the antiderivative does at a break.</summary>
            private enum Kind { Continuous, Jump, Pole }

            private readonly Variable x;
            private readonly Entity? given;
            /// <summary>What the antiderivative is of, where that is known.</summary>
            private Entity? integrand;
            /// <summary>The antiderivative with the terms that have no break.</summary>
            private Entity? wholeAntiderivative;
            private List<Variable> parameters = new();
            /// <summary>
            /// The ways to meet the equations of a case that holds on them alone, as <c>4 m - n^2 = 0</c>: some of the parameters
            /// written in the others. The one that writes none where the case is met without.
            /// </summary>
            private List<Dictionary<Variable, Entity>> ways = withNoneWritten;
            [ConstantField] private static readonly List<Dictionary<Variable, Entity>> withNoneWritten = new() { new() };
            /// <summary>Whether the case holds at none of the values from the list, or on an equation, so that its samples were sought for it.</summary>
            private bool isReadAtFewValues;
            /// <summary>
            /// Whether an equation for a value of a parameter was left without an answer. What is not found then is not known to be
            /// nowhere, and a pole is kept out by its condition all the same.
            /// </summary>
            private bool isLeftOpen;
            /// <summary>Whether a condition on a zero was widened to where that is not real, which leaves the others of its kind to theirs.</summary>
            private bool isWidened;
            private readonly List<(Entity Zero, Entity? Exponent, Entity At)> foundNowhere = new();
            private readonly List<Entity> conditions = new();
            private Entity steps = Number.Integer.Zero;
            /// <summary>What the integral diverges to at a pole between the bounds for every value of the parameters.</summary>
            private Number.Real? divergesTo;
            /// <summary>The poles that are numbers, where one bound is a number and the other is not.</summary>
            private readonly List<(Entity At, Number.Real Value)> numericPoles = new();

            /// <summary>
            /// Whether the antiderivative was taken at a bound to its limit from inside the range, <see cref="TakenFromInside"/>:
            /// a break at the bound is then not one between them.
            /// </summary>
            private readonly bool fromIsTakenInside, toIsTakenInside;

            internal BreaksBetweenTheBounds(Variable x, Entity? given, Entity? integrand, bool fromIsTakenInside, bool toIsTakenInside)
                => (this.x, this.given, this.integrand, this.fromIsTakenInside, this.toIsTakenInside) = (x, given, integrand, fromIsTakenInside, toIsTakenInside);

            /// <summary>
            /// The steps and the condition; what the integral diverges to in place of the steps, where it does for every value
            /// of the parameters; or <see langword="null"/> where a pole cannot be kept out.
            /// </summary>
            internal (Entity Steps, Entity Condition)? Of(Entity antiderivative, Entity from, Entity to)
            {
                wholeAntiderivative = antiderivative;
                // A term with no break moves none: that of sqrt(1 + cos(a x)) + x is read as that of sqrt(1 + cos(a x)), in
                // one argument, and that of 1/cos(x/10)^2 + x has the period of its tangent.
                // https://github.com/asc-community/AngouriMath/issues/3118
                var terms = Sumf.LinearChildren(antiderivative).ToList();
                if (terms.Count > 1 && terms.Where(term => !HasNoBreak(term)).ToList() is var breaking && breaking.Count < terms.Count)
                {
                    if (breaking.Count == 0)
                        return (Number.Integer.Zero, Boolean.True);
                    antiderivative = breaking.Aggregate(static (all, term) => all + term);
                }
                // The sum over the roots of p, sum(c(r) ln(x - r)), breaks where p(x) is zero, and sum(c(r) ln(u - r)) where
                // p(u) is, and where u breaks. https://github.com/asc-community/AngouriMath/issues/3123
                var sums = antiderivative.Nodes.OfType<SumOverSetf>().Where(sum => sum.ContainsNode(x)).Distinct().ToList();
                var zeros = new List<(Entity Zero, Entity? Exponent)>();
                var argumentsOfSums = new List<Entity>();
                foreach (var sum in sums)
                {
                    if (AntiderivativeBreaks.RootPolynomial(sum, x) is not { } polynomial || AntiderivativeBreaks.ArgumentOfTheRoots(sum, x) is not { } ofTheRoots)
                        // Read no further, and answered as before.
                        return (Number.Integer.Zero, Boolean.True);
                    zeros.Add((ofTheRoots == x ? polynomial : polynomial.Substitute(x, ofTheRoots), null));
                    argumentsOfSums.Add(ofTheRoots);
                }
                var read = sums.Count == 0 ? antiderivative
                    : antiderivative.Replace(node => node is SumOverSetf sum && sum.ContainsNode(x) ? Number.Integer.Zero : node);

                // With those of the case alone: -2/(2 x + n) is the antiderivative of 1/(x^2 + n x + m) where 4 m = n^2.
                parameters = ParametersOf(antiderivative, from, to);
                if (sums.Count == 0 && InOneArgument(antiderivative) is var (inTheArgument, argument))
                {
                    // It is no integrand in the argument.
                    integrand = null;
                    return Of(inTheArgument, argument.Substitute(x, from).InnerSimplified, argument.Substitute(x, to).InnerSimplified);
                }

                foreach (var node in read.Nodes.Concat(argumentsOfSums.SelectMany(static inner => inner.Nodes)).Distinct())
                {
                    if (!node.ContainsNode(x))
                        continue;
                    foreach (var zero in AntiderivativeBreaks.ZeroAtItsBreaks(node, x).SelectMany(zero => AntiderivativeBreaks.FactorsAtZero(zero, x)))
                        zeros.Add((zero, null));
                    // x^(a + 1)/(a + 1) is unbounded at 0 where a + 1 < 0.
                    if (node is Powf(var @base, var exponent) && @base.ContainsNode(x) && !exponent.ContainsNode(x) && exponent.Vars.Any())
                        foreach (var zero in AntiderivativeBreaks.FactorsAtZero(@base, x))
                            zeros.Add((zero, exponent));
                }
                isLeftOpen = given is null;
                var samples = Samples(from, to);
                // Solved at its borders and found on neither side of any, the case holds nowhere: that of -(a c - b)^2 > 0.
                var isEmpty = samples.Count == 0 && !isLeftOpen;
                // arctan(u) and arccotan(u) are unbounded at u = i and u = -i, which u passes where it is not real: x/c for the
                // root c of 1/(a x^4 + 1), imaginary for a < 0, whose integral over [0, 1] had a value at a = -2, across a pole.
                // https://github.com/asc-community/AngouriMath/issues/3133
                foreach (var node in read.Nodes.Distinct())
                    if (MayPassTheEndsOfItsCut(node, x, from.Vars.Concat(to.Vars).Any(static name => !name.IsConstant)) && node.DirectChildren[0] is var ofTheCut
                        && !isEmpty && (samples.Count == 0 && !IsRealForRealNames(ofTheCut) || samples.Any(sample => !TreeAnalyzer.IsRealValued(At(ofTheCut, sample.Values), x)) || IsNotRealFurtherOut(ofTheCut, from, to, samples)))
                        zeros.Add(((ofTheCut is Divf(var above, var below) ? SquareOf(above) + SquareOf(below) : SquareOf(ofTheCut) + 1).InnerSimplified, null));
                zeros = zeros.Distinct().ToList();
                foreach (var node in read.Nodes.Distinct())
                    if (AntiderivativeBreaks.GammaArgument(node) is { } argumentOfGamma && argumentOfGamma.ContainsNode(x))
                        BetweenThePolesOfGamma(argumentOfGamma, from, to);
                var offThePolesOfGamma = conditions.Aggregate((Entity)Boolean.True, (all, one) => all == Boolean.True ? one : all & one);
                if (zeros.Count == 0)
                    return (Number.Integer.Zero, offThePolesOfGamma);

                if (isEmpty)
                    return (Number.Integer.Zero, offThePolesOfGamma);
                if (!Periodic(antiderivative, from, to, zeros, samples))
                    return null;
                var points = new List<Entity>();
                var settled = true;
                // Those that are not real for some values of the symbols last, where the steps at the others are taken off.
                foreach (var (zero, exponent) in zeros.OrderBy(zero => zero.Exponent is null && !IsRealForRealNames(zero.Zero)).ToList())
                {
                    if (exponent is null && !IsRealForRealNames(zero) && KeptOutByTheIntegrand(from, to, samples))
                        continue;
                    var writtenOut = Listed(zero, from, to, samples);
                    if (exponent is null && writtenOut is not null && !writtenOut.All(IsRealForRealNames) && KeptOutByTheIntegrand(from, to, samples))
                        continue;
                    var known = writtenOut;
                    // A real function between two numbers is zero where its sign changes, which says where a root written
                    // through sqrt(a) is between them without asking whether it is real.
                    if (exponent is null && known is not null && from.Evaled is Number.Real { IsFinite: true } && to.Evaled is Number.Real { IsFinite: true }
                        && known.Any(at => samples.Any(sample => At(at, sample.Values).Evaled is not Number.Real)) && IsReal(zero, samples))
                        known = null;
                    if (known is not { } listed)
                    {
                        if (Implicit(antiderivative, zero, from, to, samples))
                            continue;
                        // Where it turns at a point with a symbol in it, as x^2 + a x + 1 does, through its roots after all.
                        if (writtenOut is null)
                            if (exponent is null && KeptOutByTheIntegrand(from, to, samples))
                                continue;
                            else
                                return null;
                        listed = writtenOut;
                    }
                    foreach (var at in listed)
                    {
                        if (exponent is null && points.Any(point => AreEqual(point, at)))
                            continue;
                        points.Add(at);
                        settled &= At(antiderivative, zero, exponent, at, from, to, samples);
                        // The parts either side of one pole diverge against each other, whatever is at the rest.
                        if (divergesTo is { IsNaN: true } undefined)
                            return (undefined, Boolean.True);
                    }
                }
                if (isWidened)
                    foreach (var (zero, exponent, at) in foundNowhere)
                        settled = settled && At(antiderivative, zero, exponent, at, from, to, samples, isKeptOut: true);
                if (!settled)
                    return null;
                NumericPoles(from, to);
                var condition = conditions.Distinct().Aggregate((Entity)Boolean.True, (all, one) => all == Boolean.True ? one : all & one).InnerSimplified;
                if (divergesTo is { } diverges)
                    // One pole of a sign does not settle it beside another that is sometimes there.
                    return condition == Boolean.True ? (diverges, Boolean.True) : null;
                if (given is not null && condition != Boolean.True && (condition == Boolean.False || (given & condition).Simplify() == Boolean.False))
                    // The case holds only where a pole is between the bounds.
                    return (Number.Real.NaN, Boolean.True);
                return condition == Boolean.False ? null : (steps.InnerSimplified, condition);
            }

            /// <summary>
            /// The square of <paramref name="expr"/> with that of a square root the radicand, so that a root of the sum of two is
            /// written without <c>sqrt(r)^2</c>, which reads as real for <c>r &gt;= 0</c> alone.
            /// </summary>
            private static Entity SquareOf(Entity expr) => expr switch
            {
                Mulf(var left, var right) => SquareOf(left) * SquareOf(right),
                Divf(var left, var right) => SquareOf(left) / SquareOf(right),
                Powf(var radicand, Number.Rational half) when half == Number.Rational.Create(1, 2) => radicand,
                _ => MathS.Sqr(expr)
            };

            /// <summary>
            /// Whether <paramref name="expr"/> is a real number for real values of its names wherever it has a value: it holds no
            /// root and no logarithm, whose radicand or argument can be negative.
            /// </summary>
            private static bool IsRealForRealNames(Entity expr)
                => expr.Nodes.All(static node => node is Variable or Number.Real or Sumf or Minusf or Mulf or Divf or Powf(_, Number.Integer)
                    or Powf(Number.Real { IsPositive: true } or Variable { IsConstant: true }, _)
                    or Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arctanf or Absf or Signumf);

            /// <summary>
            /// Whether <paramref name="expr"/> is a real number and one that is not, as <c>-a - i</c> is, or is real at 0 alone, as
            /// <c>i (-b)^(1/4)</c> is, where the real root of the same equation is too.
            /// </summary>
            private static bool IsNeverReal(Entity expr)
                => expr switch
                {
                    Number.Complex { ImaginaryPart: Number.Rational { IsZero: false } } => true,
                    // The fourth root of any number is within pi/4 of the positive half of the line, and the cube root of a real one is real.
                    Mulf(var factor, Powf(var radicand, Number.Rational power)) when !factor.Vars.Any() && factor.Evaled is Number.Complex { ImaginaryPart.IsZero: false } number
                        => number.RealPart.IsZero && power.Numerator.Equals(EInteger.One) && power.Denominator.CompareTo(EInteger.FromInt32(2)) > 0
                            || IsRealForRealNames(radicand) && (Numerics.IntervalEvaluation.TheRealRootIsTaken(power) is not null
                                // Of a real R and not 0, R^(p/q) is a positive number times that at 1 or -1: (1/2 + i sqrt(3)/2) R^(1/6).
                                || !IsSmall((number * MathS.Pow(-1, power)).Evaled is Number.Complex atMinusOne ? atMinusOne.ImaginaryPart : 0)),
                    Sumf(var left, var right) => IsNeverReal(left) && IsRealForRealNames(right) || IsRealForRealNames(left) && IsNeverReal(right),
                    Minusf(var left, var right) => IsNeverReal(left) && IsRealForRealNames(right) || IsRealForRealNames(left) && IsNeverReal(right),
                    _ => false
                };

            /// <summary>Whether the poles of the integrand are kept from between the bounds, once that is asked.</summary>
            private bool? keptOutByTheIntegrand;

            /// <summary>
            /// Keeps the poles of the integrand from between the bounds, in place of those of the antiderivative, which are at the
            /// same points; false where that cannot be written, or where the antiderivative is seen to step by more than was taken
            /// off.
            /// </summary>
            /// <remarks>
            /// The antiderivative of <c>1/(a + cos(x)^2)</c> has its poles where <c>tan(x/2)^2 + (w - 1)/(w + 1)</c> is zero for
            /// <c>w = sqrt(-4 a)/2</c>, which is not real for a positive <c>a</c>, so that no sign of it says where they are. The
            /// integrand's are where <c>a + cos(x)^2</c> is, a real number for every <c>a</c>.
            /// https://github.com/asc-community/AngouriMath/issues/3138
            /// </remarks>
            private bool KeptOutByTheIntegrand(Entity from, Entity to,
                List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                if (keptOutByTheIntegrand is { } known)
                    return known;
                if (integrand is null || DenominatorsOf(integrand, from, to) is not { } denominators)
                    return (keptOutByTheIntegrand = false).Value;
                Entity condition = Boolean.True;
                var isAsked = false;
                foreach (var zero in denominators.SelectMany(denominator => AntiderivativeBreaks.FactorsAtZero(denominator, x)).Distinct())
                {
                    if (IsPositive(zero))
                        continue;
                    if (HasOneSign(zero, from, to) is not { } apart)
                        return (keptOutByTheIntegrand = false).Value;
                    // Zero at one point for every value of the names, as (a + b) x^2 is: what is divided can be zero there too.
                    if (apart.Any(static one => one.Evaled == Boolean.False))
                        return (keptOutByTheIntegrand = false).Value;
                    foreach (var one in apart)
                        condition = condition == Boolean.True ? one : condition & one;
                    if (apart.Count == 0)
                        continue;
                    isLeftOpen = false;
                    var found = WithAZeroBetween(zero, from, to, samples).Take(4).ToList();
                    if (found.Any(sample => !IsUnboundedAt(integrand, sample.Values, sample.Zero)))
                        return (keptOutByTheIntegrand = false).Value;
                    // Left out only where the equations for a pole between the bounds are solved, and no value has one.
                    var halfway = zero.Substitute(x, (from + to) / 2);
                    isAsked |= found.Count > 0 || isLeftOpen || parameters.Any(parameter => halfway.ContainsNode(parameter) && !IsPolynomialIn(parameter, halfway))
                        || samples.Any(sample => apart.Any(one => At(one, sample.Values).Evaled != Boolean.True));
                }
                if (!AgreesWithTheIntegrand(condition, samples))
                    return (keptOutByTheIntegrand = false).Value;
                if (isAsked)
                    conditions.Add(condition);
                return (keptOutByTheIntegrand = true).Value;
            }

            /// <summary>
            /// The expressions but for whose zeros <paramref name="expr"/>, a real function of <c>x</c> between the bounds for real
            /// values of its names, is continuous; or <see langword="null"/> where that is not read.
            /// </summary>
            private List<Entity>? DenominatorsOf(Entity expr, Entity from, Entity to)
            {
                // A root of x is real between two bounds that are not negative.
                var hasRoots = from.Evaled is Number.Real { IsNegative: false } && to.Evaled is Number.Real { IsNegative: false };
                bool IsRoot(Entity node) => hasRoots && node is Powf(var radicand, Number.Rational) && radicand == x;
                var denominators = new List<Entity>();
                if (!Read(expr))
                    return null;
                return IsRealForRealNames(expr.Replace(node => IsRoot(node) ? x : node)) ? denominators.Distinct().ToList() : null;

                bool Read(Entity node)
                {
                    if (!node.ContainsNode(x) || node is Variable || IsRoot(node))
                        // A root of a negative exponent is unbounded at 0 alone, which is not between the bounds.
                        return true;
                    switch (node)
                    {
                        case Sumf or Minusf or Mulf or Powf(_, Number.Integer { IsNegative: false }):
                            return node.DirectChildren.All(Read);
                        // Of a bounded function, or of an exponential, it has a zero denominator that is no pole of the whole.
                        case Sinf or Cosf or Arctanf or Absf or Powf(Number.Real { IsPositive: true } or Variable { IsConstant: true }, _):
                            var before = denominators.Count;
                            return node.DirectChildren.All(Read) && denominators.Count == before;
                        case Divf(var numerator, var denominator):
                            denominators.Add(denominator);
                            return Read(numerator) && Read(denominator);
                        case Powf(var @base, Number.Integer):
                            denominators.Add(@base);
                            return Read(@base);
                        case Tanf or Secantf:
                            denominators.Add(MathS.Cos(node.DirectChildren[0]));
                            return Read(MathS.Cos(node.DirectChildren[0]));
                        case Cotanf or Cosecantf:
                            denominators.Add(MathS.Sin(node.DirectChildren[0]));
                            return Read(MathS.Sin(node.DirectChildren[0]));
                        default:
                            return false;
                    }
                }
            }

            /// <summary>
            /// The conditions that <paramref name="zero"/>, continuous between the bounds, is zero nowhere between them: that it has
            /// one sign at every two neighbours of the bounds and the points where it turns, between which it goes one way. None
            /// where it holds no symbol and is not zero, and <see langword="null"/> where they cannot be written.
            /// </summary>
            private List<Entity>? HasOneSign(Entity zero, Entity from, Entity to)
            {
                var (start, end) = (from.Evaled as Number.Real, to.Evaled as Number.Real);
                if (start is { IsFinite: false } || end is { IsFinite: false })
                    return null;
                var (lower, upper) = start is null || end is null ? (Number.Real.NegativeInfinity, Number.Real.PositiveInfinity)
                    : start < end ? (start, end) : (end, start);
                var turns = new List<(Entity At, Number.Real Value)>();
                if (!zero.Vars.Any(variable => variable != x))
                    return AntiderivativeBreaks.ZerosOf(zero, x, lower, upper, turns) && turns.Count == 0 ? new() : null;
                if (AntiderivativeBreaks.Inside(zero, x, lower, upper) is not { Count: 0 }
                    || !AntiderivativeBreaks.FactorsAtZero(zero.Differentiate(x).Simplify(), x).All(factor => AntiderivativeBreaks.ZerosOf(factor, x, lower, upper, turns))
                    || turns.Count > 8)
                    return null;
                if (start is null || end is null)
                {
                    // One that is a bound is not between them, whatever the other is.
                    if (!turns.All(turn => AreEqual(turn.At, from) || AreEqual(turn.At, to)))
                        return null;
                    turns.Clear();
                }
                var points = new List<Entity> { start is null || start == lower ? from : to };
                points.AddRange(turns.OrderBy(turn => turn.Value.EDecimal).Select(turn => turn.At));
                points.Add(start is null || start == lower ? to : from);
                var apart = new List<Entity>();
                for (var i = 0; i + 1 < points.Count; i++)
                {
                    var signs = (zero.Substitute(x, points[i]) * zero.Substitute(x, points[i + 1])).InnerSimplified;
                    // Zero at a bound is not between them, and at a point where it turns is.
                    apart.Add(points.Count == 2 ? new GreaterOrEqualf(signs, Number.Integer.Zero) : new Greaterf(signs, Number.Integer.Zero));
                }
                return apart;
            }

            /// <summary>
            /// Values of the parameters the conditions are true at for which <paramref name="zero"/> is zero at a point between the
            /// bounds, solved for at a few points: <c>a + cos(x)</c> is zero between 0 and 1/2 for <c>-1 &lt; a &lt; -0.878</c>
            /// alone, and no list of values has one there for every such range.
            /// https://github.com/asc-community/AngouriMath/issues/3140
            /// </summary>
            private IEnumerable<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To, Entity Zero)> WithAZeroBetween(
                Entity zero, Entity from, Entity to,
                List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                // With as many as the list gives: 2.05 is the smaller root of x^2 + n x + m only where m is over its square, as at few of them.
                foreach (var (way, parameter) in ways.SelectMany(way => parameters.Where(At(zero, way).ContainsNode).Select(parameter => (way, parameter))))
                    foreach (var others in parameters.Count - way.Count == 1 ? new[] { new Dictionary<Variable, Entity>() }
                        : samples.Take(24).Select(sample => OthersThan(parameter, sample.Values, way)).Concat(OfEachSign(parameter, way)))
                        foreach (var sixteenths in new[] { 8, 4, 12, 1, 15 })
                        {
                            var at = PointBetween(from, to, sixteenths);
                            foreach (var solution in Solutions(WithItsRootsRaised(At(At(zero.Substitute(x, at), way), others).InnerSimplified, parameter), parameter))
                                if (solution.Evaled is Number.Real { IsFinite: true } value
                                    && Sample(new(others) { [parameter] = value }, way, from, to) is var (values, start, end)
                                    && IsSmall(At(zero.Substitute(x, at), values).Evaled))
                                    yield return (values, start, end, At(at, values));
                        }
            }

            /// <summary>The point at so many sixteenths of the way, or as far out as that is of the whole up to an infinite bound.</summary>
            private static Entity PointBetween(Entity from, Entity to, int sixteenths)
                => (from.Evaled is Number.Real { IsFinite: false }, to.Evaled is Number.Real { IsFinite: false }) switch
                {
                    (false, false) => from + (to - from) * Number.Rational.Create(sixteenths, 16),
                    (false, true) => from + (to.Evaled is Number.Real { IsPositive: true } ? 1 : -1) * Number.Rational.Create(sixteenths, 16 - sixteenths),
                    (true, false) => to + (from.Evaled is Number.Real { IsPositive: true } ? 1 : -1) * Number.Rational.Create(sixteenths, 16 - sixteenths),
                    _ => Number.Rational.Create(sixteenths - 8, 4)
                };

            /// <summary>The solutions of <see cref="SolutionsOf"/>, with <see cref="isLeftOpen"/> set where those are not known.</summary>
            private IEnumerable<Entity> Solutions(Entity equation, Variable parameter)
            {
                // sqrt(a^2) is a or -a, and what is found for either is tried in the equation itself.
                if (equation.Nodes.FirstOrDefault(node => SquareRootOfASquare(node, parameter) is not null) is { } root && SquareRootOfASquare(root, parameter) is { } @base)
                    return Solutions(equation.Substitute(root, @base).InnerSimplified, parameter).Concat(Solutions(equation.Substitute(root, -@base).InnerSimplified, parameter)).ToList();
                var solutions = SolutionsOf(equation, parameter);
                isLeftOpen |= solutions is null;
                return solutions ?? Enumerable.Empty<Entity>();
            }

            /// <summary>
            /// The solutions of an <paramref name="equation"/> in <paramref name="parameter"/>, or <see langword="null"/> where they
            /// are not known: of a polynomial of a higher degree, or a long one, the solver takes seconds, and of one with a root in it minutes.
            /// </summary>
            private IEnumerable<Entity>? SolutionsOf(Entity equation, Variable parameter)
            {
                const int HighestDegree = 4, MostNodes = 100;
                if (equation.Complexity > MostNodes)
                    return null;
                if (!equation.ContainsNode(parameter))
                    return equation.Evaled == Number.Integer.Zero ? null : Enumerable.Empty<Entity>();
                // The roots of a e^a - 3 are looked for by numbers, which takes up to a second and need not find all.
                if (equation.Nodes.Any(IsAPowerOfIt) && equation.Replace(node => IsAPowerOfIt(node) ? Number.Integer.Zero : node).ContainsNode(parameter))
                    return null;
                // So are those of a^a - 3, and beside another letter there are hundreds of them.
                if (parameters.Count > 1 && equation.Nodes.Any(node => IsAPowerOfIt(node) && node.DirectChildren[0].ContainsNode(parameter)))
                    return null;
                bool IsAPowerOfIt(Entity node) => node is Powf(_, var power) && power.ContainsNode(parameter);
                if (!TreeAnalyzer.TryGetPolynomial(equation, parameter, out var monomials))
                    return IsPolynomialIn(parameter, equation) || equation.Nodes.Any(node => IsARootOf(parameter, node)) ? null
                        : EquationSolver.Solve(equation, parameter) as Set.FiniteSet;
                // Terms that cancel leave a leading coefficient of 0, and -b/a - 4 is zero where -b - 4 a is.
                var terms = monomials.Where(static pair => pair.Value.Evaled != Number.Integer.Zero).OrderBy(static pair => pair.Key).ToList();
                if (terms.Count == 0)
                    return null;
                var least = terms[0].Key.Sign < 0 ? terms[0].Key : EInteger.Zero;
                if (terms[terms.Count - 1].Key.Subtract(least).CompareTo(EInteger.FromInt32(HighestDegree)) > 0)
                {
                    // One in a^5 alone, or in a^6 and a^12, is of a low degree in that, and a is its real root.
                    var common = terms.Aggregate(EInteger.Zero, (all, term) => all.Gcd(term.Key.Subtract(least)));
                    if (common.CompareTo(EInteger.One) <= 0 || terms[terms.Count - 1].Key.Subtract(least).Divide(common).CompareTo(EInteger.FromInt32(HighestDegree)) > 0)
                        return null;
                    var inThePower = terms.Select(pair => pair.Value * MathS.Pow(parameter, pair.Key.Subtract(least).Divide(common))).Aggregate(static (sum, term) => sum + term);
                    return SolutionsOf(inThePower.InnerSimplified, parameter)?.SelectMany(power =>
                    {
                        var isNegative = power.Evaled is Number.Real { IsNegative: true };
                        var root = MathS.Pow(isNegative ? -power : power, Number.Rational.Create(EInteger.One, common));
                        return !common.IsEven ? new[] { isNegative ? -root : root } : isNegative ? System.Array.Empty<Entity>() : new[] { root, -root };
                    }).ToList();
                }
                equation = terms.Select(pair => pair.Key == least ? pair.Value : pair.Value * MathS.Pow(parameter, pair.Key.Subtract(least))).Aggregate(static (sum, term) => sum + term).InnerSimplified;
                return TreeAnalyzer.TryGetPolyLinear(equation, parameter, out var slope, out var intercept) ? new[] { (-intercept / slope).InnerSimplified }
                    : EquationSolver.Solve(equation, parameter) as Set.FiniteSet;
            }

            /// <summary>
            /// <c>u^2 - v^2 r</c> for an <paramref name="equation"/> <c>u + v sqrt(r)</c> with <paramref name="parameter"/> in <c>r</c>,
            /// which is zero where that is, and where <c>u - v sqrt(r)</c> is; so for a polynomial in
            /// the root, for another root, and for the one within it. Any other as it is.
            /// </summary>
            private static Entity WithItsRootsRaised(Entity equation, Variable parameter)
            {
                const int MostRoots = 3;
                for (var raised = 0; raised < MostRoots; raised++)
                {
                    if (equation.Nodes.FirstOrDefault(node => IsARootOf(parameter, node)) is not Powf(var radicand, Number.Rational { Numerator: var numerator, Denominator: var index }) root)
                        break;
                    var t = Variable.CreateUnique(equation, "t");
                    if (!TreeAnalyzer.TryGetPolynomial(equation.Substitute(root, t).InnerSimplified, t, out var monomials)
                        || monomials.Keys.Any(power => power.Sign < 0 || index != 2 && power.CompareTo(EInteger.One) > 0))
                        break;
                    // Of a square root the even powers are free of it, and the odd ones are so but for one.
                    var square = MathS.Pow(radicand, numerator);
                    Entity Part(int odd) => monomials.Where(pair => pair.Key.IsEven == (odd == 0)).Select(pair => pair.Key < 2 ? pair.Value : pair.Value * MathS.Pow(square, (pair.Key - odd) / 2))
                        .Aggregate((Entity)Number.Integer.Zero, static (sum, term) => sum + term);
                    var (u, v) = (Part(0), Part(1));
                    var (left, right) = (MathS.Pow(-u, index), MathS.Pow(v, index));
                    var power = MathS.Pow(radicand, numerator.IsNegative ? -numerator : numerator);
                    // What is found is tried in the equation itself.
                    equation = WithoutConditions((numerator.IsNegative ? left * power - right : left - right * power).InnerSimplified);
                }
                return equation;
            }

            private static Entity? SquareRootOfASquare(Entity node, Variable parameter)
                => node is Powf(var radicand, Number.Rational half) && half == Number.Rational.Create(1, 2) && radicand.ContainsNode(parameter)
                    && TreeAnalyzer.TryGetPolynomial(radicand, parameter, out var monomials) && monomials.Count == 1 && monomials.Single() is { Key: var power, Value: var square }
                    && power.Equals(EInteger.FromInt32(2)) && square.Evaled is Number.Real { IsPositive: true } ? parameter * MathS.Sqrt(square) : null;

            private static bool IsARootOf(Variable parameter, Entity node) => node is Powf(var radicand, Number.Rational and not Number.Integer) && radicand.ContainsNode(parameter);

            /// <summary>Whether <paramref name="expr"/> grows without bound as <c>x</c> nears <paramref name="at"/>.</summary>
            private bool IsUnboundedAt(Entity expr, Dictionary<Variable, Entity> values, Entity at)
            {
                var there = At(expr, values);
                return there.Substitute(x, at + Number.Rational.Create(1, 1000000)).Evaled is Number.Complex { IsFinite: true } near
                    && there.Substitute(x, at + Number.Rational.Create(1, 1000000000)).Evaled is Number.Complex { IsFinite: true } nearer
                    && nearer.Abs().EDecimal.CompareTo(near.Abs().EDecimal.Multiply(100)) > 0;
            }

            /// <summary>Whether <paramref name="expr"/> is seen to be positive for real values of its names, as <c>e^(a x) + 1</c> is.</summary>
            private static bool IsPositive(Entity expr) => expr switch
            {
                Number.Real { IsPositive: true } or Variable { IsConstant: true }
                    or Powf(Number.Real { IsPositive: true } or Variable { IsConstant: true }, _) => true,
                Sumf(var left, var right) => IsPositive(left) && (IsPositive(right) || IsNotNegative(right)) || IsNotNegative(left) && IsPositive(right),
                Mulf(var left, var right) => IsPositive(left) && IsPositive(right),
                _ => false
            };

            private static bool IsPolynomialIn(Variable parameter, Entity expr)
                => expr.ContainsNode(parameter) && TreeAnalyzer.TryGetPolynomial(expr, parameter, out var monomials) && monomials.Keys.All(static power => power.Sign >= 0);

            /// <summary>
            /// Whether the antiderivative, less the steps taken off so far, goes between two points by the integral of the integrand,
            /// at sampled values of the parameters <paramref name="condition"/> is true at.
            /// </summary>
            private bool AgreesWithTheIntegrand(Entity condition,
                List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                const int Parts = 32, MostSamples = 4;
                var seen = 0;
                foreach (var (values, start, end) in samples)
                {
                    if (seen == MostSamples)
                        break;
                    if (At(condition, values).Evaled != Boolean.True || !start.IsFinite || !end.IsFinite)
                        continue;
                    // A little inside the bounds, where the antiderivative can have a limit in place of a value.
                    var inside = (end - start) / 37;
                    Entity first = (start + inside).Evaled, last = (end - inside).Evaled;
                    var width = (end - start).EDecimal.ToDouble() * 35 / 37;
                    var there = At(integrand!, values);
                    var (read, largest, isRead) = (new double[Parts + 1], 0d, true);
                    for (var k = 0; k <= Parts && isRead; k++)
                    {
                        // At x = first + (last - first)(3 t^2 - 2 t^3), closer together towards the ends, where a pole can be near.
                        var t = Number.Rational.Create(k, Parts);
                        if (there.Substitute(x, (first + (last - first) * t * t * (3 - 2 * t)).Evaled).Evaled is not Number.Real { IsFinite: true } value)
                        {
                            isRead = false;
                            continue;
                        }
                        var (height, part) = (value.EDecimal.ToDouble(), (double)k / Parts);
                        largest = System.Math.Max(largest, System.Math.Abs(height * width));
                        read[k] = height * width * 6 * part * (1 - part);
                    }
                    if (!isRead)
                        continue;
                    // Simpson's rule in these parts and in half as many, which agree where they are the integral.
                    double Simpson(int step)
                        => Enumerable.Range(0, Parts / step + 1).Sum(k => read[k * step] * (k == 0 || k == Parts / step ? 1 : k % 2 == 1 ? 4 : 2)) * step / Parts / 3;
                    var (finer, coarser) = (Simpson(1), Simpson(2));
                    if (System.Math.Abs(finer - coarser) > 1e-3 * largest)
                        continue;
                    var margin = 1e-4 * largest + 3 * System.Math.Abs(finer - coarser);
                    var ofTheAntiderivative = At(wholeAntiderivative!, values);
                    var between = (ofTheAntiderivative.Substitute(x, last) - ofTheAntiderivative.Substitute(x, first) - At(steps, values)).Evaled;
                    // That of 1/(a + b sin(x)^2) is 0/0 where a = -b, and says nothing there.
                    if (between.IsNaN)
                        continue;
                    if (between is not Number.Complex { IsFinite: true } difference
                        || System.Math.Abs(difference.RealPart.EDecimal.ToDouble() - finer) > margin
                        || System.Math.Abs(difference.ImaginaryPart.EDecimal.ToDouble()) > margin)
                        return false;
                    seen++;
                }
                return seen > 0;
            }

            /// <summary>Whether <paramref name="term"/> is continuous wherever it is read: no part of it has a break.</summary>
            private bool HasNoBreak(Entity term)
                => !term.ContainsNode(x) || term.Nodes.All(node => !node.ContainsNode(x)
                    || node is Variable or Sumf or Minusf or Mulf or Divf or Sinf or Cosf or Absf or Arctanf
                        or Powf(_, Number.Integer { IsNegative: false }) or Powf(Number.Real { IsPositive: true }, _) or Powf(Variable.Constant, _)
                    && !AntiderivativeBreaks.ZeroAtItsBreaks(node, x).Any() && TreeAnalyzer.IsRealValued(node, x));

            /// <summary>
            /// Writes the condition that a linear <paramref name="argument"/> of a function with the poles of the gamma function
            /// passes none of them: that it is positive at both bounds, or, where it is a negative number at one, that it is
            /// between the same two whole numbers at the other. The integral of digamma(x) over [1, a] is ln((a - 1)!) for a
            /// positive a, and had no condition. https://github.com/asc-community/AngouriMath/issues/3124
            /// </summary>
            private void BetweenThePolesOfGamma(Entity argument, Entity from, Entity to)
            {
                if (!Functions.TreeAnalyzer.TryGetPolyLinear(argument, x, out _, out _))
                    return;
                var ends = new[] { argument.Substitute(x, from).Simplify(), argument.Substitute(x, to).Simplify() };
                // With no number at either bound, both are positive or both between the same two whole numbers.
                if (ends.All(static end => end.Evaled is not Number.Real))
                {
                    conditions.Add(new Greaterf(ends[0], Number.Integer.Zero) & new Greaterf(ends[1], Number.Integer.Zero)
                        | new Equalsf(MathS.Floor(ends[0]), MathS.Floor(ends[1])));
                    return;
                }
                var below = ends.Select(static end => end.Evaled).OfType<Number.Real>().FirstOrDefault(static end => end.IsFinite && end.IsNegative);
                foreach (var end in ends)
                    if (end.Evaled is not Number.Real)
                        if (below is null)
                            conditions.Add(new Greaterf(end, Number.Integer.Zero));
                        else
                        {
                            var floor = MathS.Floor(below).Evaled;
                            conditions.Add(new Greaterf(end, floor) & new Lessf(end, (floor + 1).Evaled));
                        }
            }

            /// <summary>
            /// <paramref name="antiderivative"/> as a function of one argument <c>u</c>, written with <c>x</c> for <c>u</c>, and
            /// <c>u</c>, where all of <c>x</c> in it is in trigonometric functions of rational multiples of <c>u</c>, a
            /// polynomial in <c>x</c> other than a linear one with numeric coefficients; <see langword="null"/> otherwise.
            /// </summary>
            /// <remarks>
            /// Where <c>F(x) = H(u(x))</c> with <c>u</c> continuous, <c>F</c> steps between two bounds by what <c>H</c> steps by
            /// between the values of <c>u</c> at them, whatever way <c>u</c> goes from one to the other: a step taken up is
            /// taken down where it turns back.
            /// </remarks>
            private (Entity InTheArgument, Entity Argument)? InOneArgument(Entity antiderivative)
            {
                Entity? argument = null;
                foreach (var node in antiderivative.Nodes)
                    if (node is Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf && node.ContainsNode(x))
                    {
                        argument = node.DirectChildren[0];
                        break;
                    }
                if (argument is null || !TreeAnalyzer.TryGetPolynomial(argument, x, out var monomials)
                    || monomials.Keys.Any(power => power.Sign < 0)
                    || monomials.Keys.All(power => power.CompareTo(EInteger.One) <= 0) && !argument.Vars.Any(variable => variable != x))
                    return null;
                // Without its numeric coefficient, so that x^2/2 and x^2 are read as x^2.
                if (argument is Mulf(Number.Rational { IsZero: false }, var multiple))
                    argument = multiple;
                else if (argument is Divf(var dividend, Number.Rational { IsZero: false }))
                    argument = dividend;
                var whole = true;
                var standIn = Variable.CreateUnique(antiderivative, "u");
                var inTheArgument = antiderivative.Replace(node =>
                {
                    if (node is not (Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf) || !node.ContainsNode(x))
                        return node;
                    // The multiple read off the highest coefficients, and seen to hold for the rest.
                    if (!TreeAnalyzer.TryGetPolynomial(node.DirectChildren[0], x, out var these) || these.Count == 0
                        || !TreeAnalyzer.TryGetPolynomial(argument, x, out var those) || these.Keys.Max() is not { } highest || those.Keys.Max() != highest
                        || WithoutConditions((these[highest] / those[highest]).Simplify()) is not Number.Rational ratio
                        || these.Keys.Concat(those.Keys).Distinct().Any(power =>
                            ((these.TryGetValue(power, out var one) ? one : Number.Integer.Zero)
                                - ratio * (those.TryGetValue(power, out var other) ? other : Number.Integer.Zero)).Simplify() != Number.Integer.Zero))
                    {
                        whole = false;
                        return node;
                    }
                    Entity scaled = ratio == Number.Integer.One ? standIn : ratio * standIn;
                    return node switch
                    {
                        Sinf => MathS.Sin(scaled),
                        Cosf => MathS.Cos(scaled),
                        Tanf => MathS.Tan(scaled),
                        Cotanf => MathS.Cotan(scaled),
                        Secantf => MathS.Sec(scaled),
                        _ => MathS.Cosec(scaled)
                    };
                });
                return whole && !inTheArgument.ContainsNode(x) ? (inTheArgument.Substitute(standIn, x), argument) : null;
            }

            private static Entity WithoutConditions(Entity expr) => expr is Providedf provided ? provided.Expression : expr;

            /// <summary>The values a parameter is read at.</summary>
            private static Entity[] Pool() => new Entity[]
            {
                Number.Rational.Create(1, 3), Number.Rational.Create(-1, 3), Number.Rational.Create(5, 4), Number.Rational.Create(-5, 4),
                Number.Rational.Create(3, 4), Number.Rational.Create(-3, 4), Number.Rational.Create(7, 3), Number.Rational.Create(-7, 3),
                Number.Rational.Create(23, 5), Number.Rational.Create(-23, 5), Number.Rational.Create(47, 4), Number.Rational.Create(-47, 4)
            };

            /// <summary>
            /// The value for row <paramref name="k"/> of parameter <paramref name="i"/>: the first is of the other sign each row, the
            /// second each two rows and the third each four, so that a few rows have them of each sign beside each sign of the others.
            /// </summary>
            private static Entity OfEachSign(Entity[] pool, int k, int i) => pool[(k / 2 + k * i + 2 * i) % (pool.Length / 2) * 2 + (k >> i) % 2];

            /// <summary>
            /// Rows of the parameters but <paramref name="parameter"/> with each sign beside each sign of the others. The list has
            /// two of them of one sign in every row, or of two, and x^4 + b x^2 + c^5 - 100 has its smaller root before t for b &lt; 0 &lt; t.
            /// </summary>
            private IEnumerable<Dictionary<Variable, Entity>> OfEachSign(Variable parameter, Dictionary<Variable, Entity> way)
            {
                const int Rows = 8;
                var pool = Pool();
                var others = parameters.Where(other => other != parameter && !way.ContainsKey(other)).ToList();
                return Enumerable.Range(0, others.Count > 1 ? Rows : 0)
                    .Select(k => others.Select((other, i) => (other, i)).ToDictionary(static pair => pair.other, pair => OfEachSign(pool, k, pair.i)));
            }

            /// <summary>
            /// Two parameters at every pair of the values, for a break that is between the bounds at few of them: that of
            /// <c>1/(a + b cos(x))</c> is between -1 and 1 where <c>-a/b</c> is between <c>cos(1)</c> and 1.
            /// https://github.com/asc-community/AngouriMath/issues/3133
            /// </summary>
            private IEnumerable<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> FurtherSamples(Entity from, Entity to)
            {
                foreach (var way in ways)
                {
                    if (parameters.Count - way.Count != 2)
                        continue;
                    var read = parameters.Where(parameter => !way.ContainsKey(parameter)).ToList();
                    foreach (var one in Pool())
                        foreach (var other in Pool())
                            if (Sample(new() { [read[0]] = one, [read[1]] = other }, way, from, to) is { } sample)
                                yield return sample;
                }
            }

            private List<Variable> ParametersOf(Entity antiderivative, Entity from, Entity to)
                => antiderivative.FreeVariables.Where(antiderivative.Vars.Contains).Concat(from.Vars).Concat(to.Vars)
                    .Concat(given is null ? Enumerable.Empty<Variable>() : given.FreeVariables.Where(given.Vars.Contains))
                    .Where(variable => variable != x).Distinct().ToList();

            /// <summary>
            /// Values of the parameters of <paramref name="antiderivative"/> that <paramref name="given"/> is true at, with the bounds
            /// there, and with a radicand that is 0 between the bounds or beside them.
            /// </summary>
            internal static IEnumerable<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> SamplesOf(Entity antiderivative, Variable x, Entity from, Entity to, Entity? given)
            {
                var breaks = new BreaksBetweenTheBounds(x, given, null, false, false);
                breaks.parameters = breaks.ParametersOf(antiderivative, from, to);
                foreach (var sample in breaks.Samples(from, to))
                    yield return sample;
                var further = new List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)>();
                breaks.BesideTheBorders(antiderivative.Nodes.Select(node => RealWhereNotNegative(node, x)).OfType<Entity>().Distinct()
                    .SelectMany(radicand => new[] { radicand.Substitute(x, from), radicand.Substitute(x, to) }), from, to, further);
                foreach (var sample in further)
                    yield return sample;
            }

            /// <summary>Values of the parameters the conditions are true at, with the bounds there.</summary>
            private List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> Samples(Entity from, Entity to)
            {
                var pool = Pool();
                var samples = new List<(Dictionary<Variable, Entity>, Number.Real, Number.Real)>();
                for (var k = 0; k < (parameters.Count > 1 ? 24 : pool.Length); k++)
                {
                    var values = new Dictionary<Variable, Entity>();
                    for (var i = 0; i < parameters.Count; i++)
                        values[parameters[i]] = pool[(k * (2 * i + 1) + i * (k / pool.Length + 5)) % pool.Length];
                    if (Sample(values, from, to) is { } sample)
                        samples.Add(sample);
                }
                // The case of one value of a parameter: 4/(2 x + a) is the antiderivative at a = 0 alone.
                if (samples.Count == 0 && parameters.Count == 1 && given is not null)
                    foreach (var equality in given.Nodes.OfType<Equalsf>())
                        if (EquationSolver.Solve(equality.Left - equality.Right, parameters[0]) is not Set.FiniteSet solutions)
                            isLeftOpen = true;
                        else
                            foreach (var solution in solutions)
                                if (Sample(new() { [parameters[0]] = solution }, from, to) is { } sample)
                                    samples.Add(sample);
                if (parameters.Count > 1 && given is not null && EquationsOf(given).Any())
                    MeetTheEquations(from, to, samples);
                // One that needs an equation which no real values meet holds nowhere, whatever its borders are: that of (a - b)^2 + 1 = 0.
                var isOnNoValues = samples.Count == 0 && parameters.Count > 1 && !isLeftOpen && given is not null && NeedsAnEquation(given);
                if (samples.Count == 0 && given is not null)
                {
                    (ways, isReadAtFewValues) = (withNoneWritten, true);
                    BesideTheBorders(given.Nodes.OfType<ComparisonSign>().Select(static comparison => comparison.DirectChildren[0] - comparison.DirectChildren[1]), from, to, samples);
                }
                isLeftOpen &= !isOnNoValues;
                return samples;

                static bool NeedsAnEquation(Entity condition) => condition is Equalsf || condition is Andf(var left, var right) && (NeedsAnEquation(left) || NeedsAnEquation(right));
            }

            /// <summary>
            /// Whether <paramref name="ofTheCut"/>, real at every sample, is not real where the radicand of a square root in it has its
            /// other sign, with samples from there added: <c>x/sqrt(30 - a)</c> is real for each of the values from the list.
            /// https://github.com/asc-community/AngouriMath/issues/3243
            /// </summary>
            private bool IsNotRealFurtherOut(Entity ofTheCut, Entity from, Entity to, List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                var further = new List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)>();
                isLeftOpen = false;
                BesideTheBorders(ofTheCut.Nodes.OfType<Powf>().Where(root => root.Exponent is Number.Rational { Denominator: var index } && index == 2 && !root.ContainsNode(x))
                    .Select(static root => root.Base), from, to, further);
                further.RemoveAll(sample => TreeAnalyzer.IsRealValued(At(ofTheCut, sample.Values), x));
                samples.AddRange(further);
                return further.Count > 0 || isLeftOpen;
            }

            /// <summary>
            /// Samples of a case that holds at none of the values from the list, as <c>a &gt; 30</c>: one parameter is read beside the
            /// values at which the sides of a comparison are equal, and half way between two of those, with the others from the list.
            /// https://github.com/asc-community/AngouriMath/issues/3243
            /// </summary>
            private void BesideTheBorders(IEnumerable<Entity> zeroThere, Entity from, Entity to, List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                const int Rows = 6, RowsWithoutOne = 3;
                var pool = Pool();
                var sides = zeroThere.Distinct().ToList();
                foreach (var parameter in parameters)
                {
                    var before = samples.Count;
                    for (var k = 0; k < (parameters.Count == 1 ? 1 : samples.Count > before ? Rows : RowsWithoutOne); k++)
                    {
                        var others = parameters.Where(other => other != parameter).Select((other, i) => (other, i))
                            .ToDictionary(pair => pair.other, pair => OfEachSign(pool, k, pair.i));
                        var borders = sides.SelectMany(side => Solutions(WithItsRootsRaised(At(side, others).InnerSimplified, parameter), parameter))
                            .Select(static border => border.Evaled).OfType<Number.Real>().Where(static border => border.IsFinite)
                            .Distinct().OrderBy(static border => border.EDecimal).ToList();
                        // One below them all, and one above each.
                        for (var i = -1; i < borders.Count && borders.Count > 0; i++)
                        {
                            var value = i < 0 ? borders[0] - Number.Rational.Create(1, 16)
                                : i + 1 < borders.Count ? (borders[i] + borders[i + 1]) / 2 : borders[i] + Number.Rational.Create(1, 16);
                            if (Sample(new(others) { [parameter] = value.Evaled }, from, to) is { } sample)
                                samples.Add(sample);
                        }
                    }
                }
            }

            /// <summary>
            /// Adds samples of a case that holds on an equation between the parameters, or on several, which few values from a
            /// list meet: an equation is solved for each of the parameters in it, and the others are read at the values.
            /// </summary>
            /// <remarks>
            /// Without a sample no pole is looked for: the integral of <c>1/(x^2 + n x + m)</c> over [0, 1] was
            /// <c>4/(n (n + 2))</c> for <c>4 m = n^2</c>, which is -4 at <c>n = -1</c>, across a pole at 1/2.
            /// https://github.com/asc-community/AngouriMath/issues/3241
            /// </remarks>
            private void MeetTheEquations(Entity from, Entity to, List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                const int MostWays = 16;
                isReadAtFewValues = true;
                var pool = Pool();
                var tried = withNoneWritten;
                ways = samples.Count > 0 ? new(withNoneWritten) : new();
                // One more of the parameters is written in the others each time, for one more equation.
                for (var isMet = false; !isMet && tried.Count > 0;)
                {
                    tried = tried.SelectMany(WithOneMoreWritten).Take(MostWays).ToList();
                    isLeftOpen |= tried.Count == MostWays;
                    foreach (var way in tried)
                    {
                        var read = parameters.Where(parameter => !way.ContainsKey(parameter)).ToList();
                        var before = samples.Count;
                        for (var k = 0; k < (read.Count == 0 ? 1 : pool.Length); k++)
                        {
                            var values = new Dictionary<Variable, Entity>();
                            for (var i = 0; i < read.Count; i++)
                                values[read[i]] = OfEachSign(pool, k, i);
                            if (Sample(values, way, from, to) is { } sample)
                                // Those of one way among those of the others, as the first few are read further.
                                samples.Insert(System.Math.Min(samples.Count, (samples.Count - before) * (ways.Count + 1) + ways.Count), sample);
                        }
                        if (samples.Count == before)
                            continue;
                        ways.Add(way);
                        isMet = true;
                    }
                }

                IEnumerable<Dictionary<Variable, Entity>> WithOneMoreWritten(Dictionary<Variable, Entity> way)
                {
                    // One the way meets already is not solved again.
                    foreach (var equality in EquationsOf(At(given!, way).InnerSimplified).Where(static one => Functions.IdenticalZero.Of(one.Left - one.Right) != Functions.IdenticalZero.Verdict.Yes))
                        foreach (var parameter in parameters)
                            foreach (var solution in Solutions(equality.Left - equality.Right, parameter).Select(WithoutConditions))
                                if (solution.Vars.All(name => name.IsConstant || name != parameter && parameters.Contains(name)))
                                    yield return new(way.ToDictionary(pair => pair.Key, pair => pair.Value.Substitute(parameter, solution).InnerSimplified)) { [parameter] = solution };
                }
            }

            /// <summary>The equations <paramref name="condition"/> can hold on, and not those it can fail on.</summary>
            private static IEnumerable<Equalsf> EquationsOf(Entity condition) => condition switch
            {
                Equalsf equality => new[] { equality },
                Andf or Orf => condition.DirectChildren.SelectMany(EquationsOf),
                _ => Enumerable.Empty<Equalsf>()
            };

            /// <summary><paramref name="values"/> but for that of <paramref name="parameter"/> and those written in the others.</summary>
            private static Dictionary<Variable, Entity> OthersThan(Variable parameter, Dictionary<Variable, Entity> values, Dictionary<Variable, Entity> way)
                => values.Where(pair => pair.Key != parameter && !way.ContainsKey(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);

            /// <summary>The sample at <paramref name="values"/> and at those the rest of the parameters have there, which are real.</summary>
            private (Dictionary<Variable, Entity>, Number.Real, Number.Real)? Sample(Dictionary<Variable, Entity> values, Dictionary<Variable, Entity> way, Entity from, Entity to)
            {
                foreach (var pair in way)
                    if (At(pair.Value, values).InnerSimplified is { Evaled: Number.Real { IsFinite: true } } value)
                        values[pair.Key] = value;
                    else
                        return null;
                return Sample(values, from, to);
            }

            private (Dictionary<Variable, Entity>, Number.Real, Number.Real)? Sample(Dictionary<Variable, Entity> values, Entity from, Entity to)
                => (given is null || At(given, values).Evaled is Boolean holds && (bool)holds)
                   && At(from, values).Evaled is Number.Real { IsNaN: false } start && At(to, values).Evaled is Number.Real { IsNaN: false } end && start != end
                    ? (values, start, end) : null;

            private static Entity At(Entity expr, Dictionary<Variable, Entity> values)
            {
                foreach (var pair in values)
                    expr = expr.Substitute(pair.Key, pair.Value);
                return expr;
            }

            private static bool IsBetween(Number.Real value, Number.Real from, Number.Real to)
                => value.IsFinite && (from < value && value < to || to < value && value < from);

            /// <summary>
            /// The jumps and the poles of an antiderivative that has them a period apart, where a bound is not a number, with
            /// the zeros they are at taken out of <paramref name="zeros"/>; false where a pole cannot be kept out.
            /// </summary>
            private bool Periodic(Entity antiderivative, Entity from, Entity to, List<(Entity Zero, Entity? Exponent)> zeros,
                List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                var (start, end) = (from.Evaled as Number.Real, to.Evaled as Number.Real);
                if (start is not null && end is not null)
                    return true;
                var numeric = zeros.Where(zero => zero.Exponent is null && zero.Zero.Vars.All(variable => variable == x)
                    && zero.Zero.Nodes.Any(node => node is Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf && node.ContainsNode(x))).ToList();
                if (numeric.Count == 0)
                    return true;
                if (samples.Count == 0)
                    return false;
                if (AntiderivativeBreaks.PeriodOf(antiderivative, x) is { } period && period.Evaled is Number.Real { IsPositive: true } length)
                {
                    // One period, from a point that is not likely to be a break.
                    var first = (period * Number.Rational.Create(-5, 13)).InnerSimplified;
                    if (first.Evaled is not Number.Real low)
                        return false;
                    var breaks = new List<(Entity At, Number.Real Value)>();
                    foreach (var (zero, _) in numeric)
                        if (!AntiderivativeBreaks.ZerosOf(zero, x, low, (Number.Real)(low + length).Evaled, breaks))
                            return false;
                    var read = Distinct(breaks).Select(point => (Point: point,
                        Kinds: samples.Take(3).Select(sample => KindAt(antiderivative, sample.Values, point.At)).ToList()))
                        .Where(point => point.Kinds.Any(kind => kind is not Kind.Continuous)).OrderBy(point => point.Point.Value.EDecimal).ToList();
                    // Poles evenly spaced, as those of ln(cos(x)) are with half its period, are read as one with that period.
                    if (read.Count > 1 && read.All(point => point.Kinds.All(kind => kind is Kind.Pole))
                        && Enumerable.Range(1, read.Count - 1).All(k => (read[k].Point.Value - read[k - 1].Point.Value - length / read.Count).EDecimal.Abs()
                            .CompareTo(EDecimal.Create(1, -30)) < 0))
                    {
                        (period, length) = ((period / read.Count).InnerSimplified, (Number.Real)(length / read.Count).Evaled);
                        read.RemoveRange(1, read.Count - 1);
                    }
                    foreach (var (point, kinds) in read)
                    {
                        if (kinds.All(kind => kind is Kind.Jump or Kind.Continuous) && StepAt(antiderivative, point.At, samples) is { } step)
                        {
                            var sides = SidesItHasAt(antiderivative, point.At, samples);
                            if (sides.Count > 1)
                                return false;
                            var side = sides.Count == 0 ? 1 : sides.Single();
                            Entity PeriodsPastIt(Entity bound) => PeriodsPast(bound, point.At, period, side);
                            var (pastTo, pastFrom) = (toIsTakenInside ? WholePeriodsPast(to, point.At, period) : null,
                                fromIsTakenInside ? WholePeriodsPast(from, point.At, period) : null);
                            if (pastTo is null && pastFrom is null)
                                steps += step * (((to - from) / period).Simplify() is Number.Integer wholePeriods ? wholePeriods
                                    : PeriodsPastIt(to) - PeriodsPastIt(from));
                            else
                                // The one at the bound is past it where the other bound is, and is not where that is before it.
                                // https://github.com/asc-community/AngouriMath/issues/3112
                                steps += step * ((pastTo is { } atTo ? atTo + (SideOf(from, to, side) - 1) / 2 : PeriodsPastIt(to))
                                    - (pastFrom is { } atFrom ? atFrom + (SideOf(to, from, side) - 1) / 2 : PeriodsPastIt(from))).InnerSimplified;
                            continue;
                        }
                        // A pole: no whole number of periods past it between the bounds.
                        if ((start ?? end) is { IsFinite: true } known)
                        {
                            var past = ((known - point.Value) / length).EDecimal
                                .RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.Floor)).ToEInteger();
                            for (var k = -1; k <= 1; k++)
                            {
                                var pole = (point.At + Number.Integer.Create(past + k) * period).InnerSimplified;
                                if (pole.Evaled is not Number.Real { IsFinite: true } at)
                                    return false;
                                numericPoles.Add((pole, at));
                            }
                        }
                        else if (start is null && end is null)
                            conditions.Add(new Equalsf(PeriodsPast(from, point.At, period, 1), PeriodsPast(to, point.At, period, 1)));
                        else
                            return false;
                    }
                }
                else if ((start ?? end) is { IsFinite: true } known)
                {
                    // The poles nearest to the bound that is a number, either side of it.
                    // Further out until there is one on each side: tan(x/20) + x has its first at 10 pi.
                    // https://github.com/asc-community/AngouriMath/issues/3122
                    var breaks = new List<(Entity At, Number.Real Value)>();
                    for (var reach = 10; reach <= 640; reach *= 4)
                    {
                        var further = new List<(Entity At, Number.Real Value)>();
                        if (!numeric.All(one => AntiderivativeBreaks.ZerosOf(one.Zero, x, (Number.Real)(known - reach).Evaled, (Number.Real)(known + reach).Evaled, further)))
                        {
                            if (breaks.Count == 0)
                                return false;
                            break;
                        }
                        foreach (var point in Distinct(further).Where(point => !breaks.Any(earlier => (earlier.Value - point.Value).EDecimal.Abs().CompareTo(EDecimal.Create(1, -30)) < 0)))
                        {
                            breaks.Add(point);
                            if (!samples.Take(3).All(sample => KindAt(antiderivative, sample.Values, point.At) is Kind.Continuous))
                                numericPoles.Add(point);
                        }
                        if (numericPoles.Any(pole => pole.Value < known) && numericPoles.Any(pole => pole.Value > known) || breaks.Count > 64)
                            break;
                    }
                    if (breaks.Count > 0 && numericPoles.Count == 0)
                        return true;
                }
                else
                    return false;
                zeros.RemoveAll(numeric.Contains);
                return true;

                static Number.Integer? WholePeriodsPast(Entity bound, Entity at, Entity period)
                    => ((bound - at) / period).Expand().Simplify() as Number.Integer;

                // At a break itself, that one is past the bound where the antiderivative has its limit from above there, is
                // not where it has that from below, and is half past it where it is half way between them.
                static Entity PeriodsPast(Entity bound, Entity at, Entity period, int side)
                {
                    var (past, before) = (MathS.Floor((bound - at) / period), -MathS.Floor((at - bound) / period) - 1);
                    var periods = (side > 0 ? past : side < 0 ? before : (past + before) / 2).InnerSimplified;
                    return periods.Evaled is Number.Integer number ? number : periods;
                }

                static IEnumerable<(Entity At, Number.Real Value)> Distinct(List<(Entity At, Number.Real Value)> breaks)
                {
                    var distinct = new List<(Entity At, Number.Real Value)>();
                    foreach (var point in breaks)
                        if (!distinct.Any(other => (other.Value - point.Value).EDecimal.Abs().CompareTo(EDecimal.Create(1, -30)) < 0))
                            distinct.Add(point);
                    return distinct;
                }
            }

            /// <summary>
            /// The zeros of <paramref name="zero"/> written out, one of them real for a whole family; or <see langword="null"/>
            /// where they cannot all be.
            /// </summary>
            private List<Entity>? Listed(Entity zero, Entity from, Entity to, List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                if (TreeAnalyzer.TryGetPolyLinear(zero, x, out var slope, out var intercept))
                    return new() { (-intercept / slope).InnerSimplified };
                if (!zero.Vars.Any(variable => variable != x))
                {
                    var (start, end) = (from.Evaled as Number.Real, to.Evaled as Number.Real);
                    var (lower, upper) = start is null || end is null ? (Number.Real.NegativeInfinity, Number.Real.PositiveInfinity)
                        : start < end ? (start, end) : (end, start);
                    var breaks = new List<(Entity At, Number.Real Value)>();
                    return AntiderivativeBreaks.ZerosOf(zero, x, lower, upper, breaks) ? breaks.Select(point => point.At).ToList() : null;
                }
                if (EquationSolver.Solve(zero, x) is not Set.FiniteSet families)
                    return null;
                var roots = new List<Entity>();
                foreach (var written in families)
                {
                    var family = WithItsZeroRadicandsTaken(written);
                    var fresh = family.Vars.Where(variable => variable != x && !zero.Vars.Contains(variable)).Distinct().ToList();
                    if (family.ContainsNode(x) || fresh.Count > 1)
                        return null;
                    if (fresh.Count == 0)
                    {
                        roots.Add(family);
                        continue;
                    }
                    // e^(c x) = w has the roots ln(w)/c + 2 pi i n/c, of which only the first is real, where w > 0.
                    if (!TreeAnalyzer.TryGetPolyLinear(family, fresh[0], out var step, out var first))
                        return null;
                    foreach (var (values, _, _) in samples)
                        if (At(step, values).Evaled is not Number.Complex { IsFinite: true, RealPart.IsZero: true, IsZero: false } period
                            || At(first, values).Evaled is not Number.Complex { IsFinite: true } root
                            || !root.ImaginaryPart.IsZero && (root.ImaginaryPart / period.ImaginaryPart).EDecimal is var turns
                                && turns.Subtract(turns.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.HalfEven))).Abs()
                                    .CompareTo(EDecimal.Create(1, -30)) < 0)
                            return null;
                    roots.Add(first.InnerSimplified);
                }
                return roots;
            }

            /// <summary>
            /// Reads the antiderivative at its break at <paramref name="at"/>: a jump is added to the steps, and a pole is kept
            /// out by a condition; false where it is between the bounds at every value read, or a condition cannot be written.
            /// One that is between them at no value found is kept out too where the search is left open, or with
            /// <paramref name="isKeptOut"/>.
            /// </summary>
            private bool At(Entity antiderivative, Entity zero, Entity? exponent, Entity at, Entity from, Entity to,
                List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples, bool isKeptOut = false)
            {
                // A root the solver provides for a condition is a break where that holds, and none where it fails: sqrt(x) + a
                // is zero at a^2 for a <= 0 alone, and the integral of 1/(sqrt(x) + a) over [0, 1] was provided that a <= 0.
                Entity? exists = null;
                while (at is Providedf(var root, var predicate))
                    (at, exists) = (root, exists is null ? predicate : exists & predicate);
                exists = exists is null ? null : OverRealParameters(exists).InnerSimplified;
                if (exists == Boolean.True)
                    exists = null;
                if (IsNeverReal(at) || IsPositive(zero))
                    return true;
                bool IsThere(Dictionary<Variable, Entity> values) => exists is null || At(exists, values).Evaled != Boolean.False;
                if (toIsTakenInside && IsTheBound(sample => sample.To) || fromIsTakenInside && IsTheBound(sample => sample.From))
                    return true;
                bool IsTheBound(System.Func<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To), Number.Real> bound)
                    => samples.Count > 0 && samples.All(sample => At(at, sample.Values).Evaled is Number.Real { IsFinite: true } value && bound(sample) is { IsFinite: true } there
                        && (value - there).EDecimal.Abs().CompareTo(EDecimal.Create(1, -30)) < 0);
                var inside = new List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)>();
                var outside = false;
                var real = true;
                foreach (var sample in samples)
                    if (!IsThere(sample.Values))
                        outside = true;
                    else if (At(at, sample.Values).Evaled is not Number.Real value)
                        real = false;
                    else if (IsBetween(value, sample.From, sample.To))
                        inside.Add(sample);
                    else
                        outside = true;
                // Where it is real for some of the samples, and at none of them between the bounds.
                isLeftOpen = samples.Count == 0;
                var isSearched = inside.Count == 0 && outside && exists is null && !isKeptOut;
                if (isSearched)
                    SearchForAZero();
                void SearchForAZero() => inside.AddRange(WithAZeroBetween(zero, from, to, samples).Select(static sample => (sample.Values, sample.From, sample.To))
                    .Where(sample => IsThere(sample.Values) && At(at, sample.Values).Evaled is Number.Real value && IsBetween(value, sample.From, sample.To)).Take(4));
                var isDecided = isSearched && !isLeftOpen;
                isLeftOpen = samples.Count == 0;
                outside |= !real;
                // Values at which it is halfway between the bounds, for one far from every value above.
                if (inside.Count == 0 && !isKeptOut)
                    foreach (var (way, parameter) in ways.SelectMany(way => parameters.Where(parameter => At(at, way).ContainsNode(parameter)
                        || At(from, way).ContainsNode(parameter) || At(to, way).ContainsNode(parameter)).Select(parameter => (way, parameter))))
                        foreach (var (values, _, _) in samples.Take(2))
                        {
                            Entity middle = At(from, values).Evaled is Number.Real { IsFinite: false } infinite
                                    ? At(to, values).Evaled is Number.Real { IsFinite: false } ? Number.Integer.Zero : infinite.IsPositive ? to + 1 : to - 1
                                : At(to, values).Evaled is Number.Real { IsFinite: false } end ? end.IsPositive ? from + 1 : from - 1
                                : (from + to) / 2;
                            var others = OthersThan(parameter, values, way);
                            // ln(u) is that where u is a power of e, and e^u where it is a logarithm.
                            var equation = At(At(at switch
                            {
                                Logf(var @base, var antilogarithm) when !@base.Vars.Any() => antilogarithm - MathS.Pow(@base, middle),
                                Powf(var @base, var power) when !@base.Vars.Any() => power - MathS.Log(@base, middle),
                                _ => at - middle
                            }, way), others).InnerSimplified;
                            // sqrt(a^2 - 4 b) is 0 where a = sqrt(4 b), and the solver took seconds to say so.
                            if (way.Count > 0)
                                equation = WithItsZeroRadicandsTaken(equation);
                            equation = WithItsRootsRaised(equation, parameter);
                            if (!equation.ContainsNode(parameter))
                                continue;
                            foreach (var solution in Solutions(equation, parameter))
                                if (solution.Evaled is Number.Real { IsFinite: true }
                                    && new Dictionary<Variable, Entity>(others) { [parameter] = solution } is var halfway
                                    && Sample(halfway, way, from, to) is { } sample && IsThere(halfway)
                                    && At(at, sample.Item1).Evaled is Number.Real value && IsBetween(value, sample.Item2, sample.Item3))
                                    inside.Add(sample);
                        }
                // That one is asked at two samples, which does not decide it.
                if (inside.Count == 0 && !isSearched && !isKeptOut)
                {
                    (isLeftOpen, isSearched) = (samples.Count == 0, true);
                    SearchForAZero();
                    isDecided = !isLeftOpen;
                }
                isKeptOut |= inside.Count == 0 && !isDecided;
                // Where the exponent is not negative the power is continuous.
                Entity? continuous = exponent is null ? null : new Greaterf(exponent, Number.Integer.Zero);
                // At a bound a jump is taken as the antiderivative is there: half way, as sgn(0) is, or at one side of it.
                var atABound = inside.Count == 0 && exists is null && (AreEqual(from, at) || AreEqual(to, at)) && SidesItHasAt(antiderivative, at, samples).Count > 0;
                if (inside.Count == 0 && !atABound)
                {
                    if (isKeptOut)
                        return KeepOut();
                    if (at.Vars.Any() || from.Vars.Any() || to.Vars.Any())
                        foundNowhere.Add((zero, exponent, at));
                    return true;
                }
                // A power with a symbol in its exponent is one thing or the other as the symbol has it.
                var kinds = (atABound ? samples : inside).Take(exponent is null ? 4 : 12).Select(KindOf).ToList();
                Kind KindOf((Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To) sample) => KindAt(antiderivative, sample.Values, At(at, sample.Values));
                // Half way between -t and t, that of x^3/(x^4 + b x^2 + c) is at 0, where x^3 is 0 too.
                if (!atABound && !isSearched && kinds.All(kind => kind is Kind.Continuous))
                {
                    var before = inside.Count;
                    SearchForAZero();
                    kinds.AddRange(inside.Skip(before).Select(KindOf));
                }
                if (kinds.All(kind => kind is Kind.Continuous))
                    return true;
                // A pole goes through a jump at single values of the symbols, as that of sgn(x)/((x + a)^2 - b^2) does where a^2 = b^2, and the
                // step is not finite there either.
                var jumps = kinds.All(kind => kind is Kind.Jump or Kind.Continuous);
                if (real && exponent is null && exists is null && !LeavesTheRealsBesideARadical() && (jumps || !atABound && kinds.Contains(Kind.Jump))
                    && StepAt(antiderivative, at, samples) is { } step
                    && (jumps || inside.Take(12).All(sample => KindOf(sample) is not Kind.Pole || At(step, sample.Values).Evaled is not Number.Complex { IsFinite: true })))
                {
                    var sides = SidesItHasAt(antiderivative, at, samples);
                    // Nothing on the symbols tells the two apart where the break is a bound itself.
                    if (sides.Count > 1 && (AreEqual(from, at) || AreEqual(to, at)))
                        return false;
                    var side = sides.Count switch { 0 => 0, 1 => sides.Single(), _ => 1 };
                    steps += step * (SideOf(to, at, side) - SideOf(from, at, side)) / 2;
                    // At one side for some values of the symbols and at the other for the rest.
                    if (sides.Count > 1)
                        NoBoundIsAt(at, from, to, antiderivative, stepsAreAdded: true);
                    return true;
                }
                if (atABound)
                    return true;
                // The antiderivative has a value at a jump that is not kept out by its bounds being on one side of it, and that
                // value need not be its limit from between them.
                // A power with a symbol in its exponent has none: beside 0, x^(1/100) is only steep.
                if ((jumps || exponent is null && kinds.Contains(Kind.Jump)) && SidesItHasAt(antiderivative, at, samples).Count > 0)
                    NoBoundIsAt(at, from, to, antiderivative, stepsAreAdded: false);
                if (!outside && continuous is null && exists is null && DivergesAcross(antiderivative, at, from, to) is { } sign)
                {
                    divergesTo = divergesTo is { } other && other != sign ? Number.Real.NaN : sign;
                    return true;
                }
                if (!outside && (continuous is not null || given is null))
                {
                    if (continuous is null)
                        return false;
                    conditions.Add(continuous);
                    return true;
                }
                return KeepOut();

                bool KeepOut()
                {
                    var (start, finish) = (from.Evaled as Number.Real, to.Evaled as Number.Real);
                    if (continuous is null && exists is null && at.Evaled is Number.Real number && (start is null) != (finish is null) && (start ?? finish)!.IsFinite)
                    {
                        numericPoles.Add((at, number));
                        return true;
                    }
                    // Real at the samples is not real for all of the case: sqrt(-c/b), where a x^4 + b x^2 + c is zero for a = 0, and
                    // sqrt(b^2 - 4 (c - 100)). The case itself says that of sqrt(n^2 - 4 m), where 4 m = n^2 and where 4 m < n^2, and that
                    // of sqrt(-1/a), where a < 0; with no samples, that it is real or that it is not.
                    var whereReal = real ? WhereReal(at) : null;
                    if ((isReadAtFewValues || isKeptOut) && real && whereReal is null && !IsRealForRealNames(at))
                        return false;
                    var canBeNotReal = whereReal?.Nodes.OfType<ComparisonSign>().Select(static sign => sign.DirectChildren[0] - sign.DirectChildren[1])
                        .Any(side => samples.Count == 0 || samples.Any(sample => !IsSmall(At(side, sample.Values).Evaled)) && !IsSaidByTheCase(side)) == true;
                    isWidened |= canBeNotReal;
                    if (NotBetween(zero, at, from, to, real && !canBeNotReal, start, finish) is not { } apart)
                        return false;
                    // Where a coefficient the root is written over is 0 the root is another, or there is none, so that part of its
                    // condition is asked for as it is. Where another part fails the root is none.
                    var parts = exists is null ? new() : Conjuncts(exists).ToList();
                    foreach (var part in parts.Where(static part => part is Notf(Equalsf)))
                        conditions.Add(part);
                    foreach (var part in parts.Where(static part => part is not Notf(Equalsf)))
                        apart = Negated(part) | apart;
                    conditions.Add(continuous is null ? apart : continuous | apart);
                    return true;
                }

                // Where it is a number times what the case compares with 0, or over it, or times its root.
                bool IsSaidByTheCase(Entity side)
                    => given?.Nodes.OfType<ComparisonSign>().Select(static sign => sign.DirectChildren[0] - sign.DirectChildren[1])
                        .Any(said => new[] { side / said, side * said, MathS.Sqr(side) / said }.Any(static ratio => WithoutConditions(ratio.Simplify()) is Number.Real)) == true;

                // sqrt(a x^2 + 1) is real up to 1/sqrt(-a) and not past it. The limits either side of a break written with a
                // radical take seconds, to say what a value off the real line steps by.
                bool LeavesTheRealsBesideARadical()
                    => at.Nodes.Any(static node => node is Powf(var radicand, Number.Rational and not Number.Integer) && radicand.Vars.Any())
                        && inside.Take(2).Any(sample => IsNotReal(sample.Values, -1) || IsNotReal(sample.Values, 1));

                bool IsNotReal(Dictionary<Variable, Entity> values, int side)
                    => Near(antiderivative, values, At(at, values), side) is { ImaginaryPart.EDecimal: var imaginary } && imaginary.Abs().CompareTo(EDecimal.Create(1, -30)) > 0;

                static IEnumerable<Entity> Conjuncts(Entity condition)
                    => condition is Andf(var left, var right) ? Conjuncts(left).Concat(Conjuncts(right)) : new[] { condition };

                static Entity Negated(Entity part) => part switch
                {
                    GreaterOrEqualf(var left, var right) => new Lessf(left, right),
                    LessOrEqualf(var left, var right) => new Greaterf(left, right),
                    Greaterf(var left, var right) => new LessOrEqualf(left, right),
                    Lessf(var left, var right) => new GreaterOrEqualf(left, right),
                    _ => new Notf(part).InnerSimplified
                };
            }

            /// <summary>
            /// <paramref name="expr"/> with each root of a radicand that is identically 0 taken to be 0: a discriminant that
            /// cancels, of the double zero <c>-1/a</c> of <c>(a x + 1)^2</c>, is a rounding away from it at a number.
            /// </summary>
            private static Entity WithItsZeroRadicandsTaken(Entity expr)
                => expr.Replace(static node => node is Powf(var radicand, Number.Rational { IsPositive: true } and not Number.Integer) && radicand.Vars.Any()
                    && Functions.IdenticalZero.Of(radicand) == Functions.IdenticalZero.Verdict.Yes ? Number.Integer.Zero : node) is var taken && taken != expr
                        ? taken.InnerSimplified : expr;

            /// <summary>
            /// <paramref name="condition"/> for real values of the names, in which the argument of a real <c>u</c> is 0 or pi:
            /// <c>-pi/2 &lt; arg(u) and arg(u) &lt;= pi/2</c>, of a root the solver takes out of a radical, is <c>u &gt; 0</c>.
            /// </summary>
            private Entity OverRealParameters(Entity condition)
            {
                if (condition is not (Andf or Orf or Notf or ComparisonSign))
                    return condition;
                var arguments = condition.Nodes.OfType<Argf>().Distinct().ToList();
                if (arguments.Count == 0)
                    return condition;
                if (arguments.Count == 1 && WhereReal(arguments[0].Argument) == Boolean.True)
                {
                    var (positive, negative) = (condition.Substitute(arguments[0], Number.Integer.Zero), condition.Substitute(arguments[0], MathS.pi));
                    if (positive.Vars.All(static name => name.IsConstant) && positive.Evaled is Boolean above && negative.Evaled is Boolean below)
                        return (above.Value, below.Value) switch
                        {
                            (true, true) => new Notf(new Equalsf(arguments[0].Argument, Number.Integer.Zero)),
                            (true, false) => new Greaterf(arguments[0].Argument, Number.Integer.Zero),
                            (false, true) => new Lessf(arguments[0].Argument, Number.Integer.Zero),
                            _ => Boolean.False
                        };
                }
                return condition switch
                {
                    Andf(var left, var right) => new Andf(OverRealParameters(left), OverRealParameters(right)),
                    Orf(Equalsf(var left, Number.Integer { IsZero: true }) zero, var right) => OverRealParameters(right) switch
                    {
                        Greaterf(var other, Number.Integer { IsZero: true }) when other == left => new GreaterOrEqualf(left, Number.Integer.Zero),
                        Lessf(var other, Number.Integer { IsZero: true }) when other == left => new LessOrEqualf(left, Number.Integer.Zero),
                        var other => new Orf(zero, other)
                    },
                    Orf(var left, var right) => new Orf(OverRealParameters(left), OverRealParameters(right)),
                    Notf(var argument) => new Notf(OverRealParameters(argument)),
                    _ => condition
                };
            }

            /// <summary>
            /// Which of its limits at the jump at <paramref name="at"/> the antiderivative has there, over the samples: 1 for that
            /// from above, -1 for that from below, and 0 for neither, as <c>sgn(u) G</c> is half way between them where <c>u</c> is
            /// 0. Empty where it has no value there.
            /// </summary>
            /// <remarks>
            /// <c>arccotan(0)</c> is <c>pi/2</c>, the limit from above, so with a jump of <c>x^2 arccotan(x - 1)/2</c> read as
            /// half way the integral of <c>x arccotan(x - 1)</c> from <c>a</c> to 2 was off by <c>pi/4</c> at <c>a = 1</c>.
            /// https://github.com/asc-community/AngouriMath/issues/3164
            /// </remarks>
            private HashSet<int> SidesItHasAt(Entity antiderivative, Entity at, List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                var sides = new HashSet<int>();
                foreach (var (values, _, _) in samples.Take(6))
                    if (At(at, values) is var point
                        && Near(antiderivative, values, point, -1) is { } before && Near(antiderivative, values, point, 1) is { } after && !IsSmall((after - before).Evaled)
                        && At(antiderivative, values).Substitute(x, point).Evaled is Number.Complex { IsFinite: true } there)
                        sides.Add(IsSmall((there - after).Evaled) ? 1 : IsSmall((there - before).Evaled) ? -1 : 0);
                return sides;
            }

            /// <summary>
            /// Asks that neither bound is <paramref name="at"/>, where that depends on the symbols, but where the antiderivative has
            /// the limit there that is wanted: that from above where <paramref name="stepsAreAdded"/>, and that from between the
            /// bounds where not. It has it where its jump is 0 there, and where each <c>arccotan(u)</c> with <c>u</c> 0 there has
            /// <c>u</c> positive on that side of it.
            /// </summary>
            private void NoBoundIsAt(Entity at, Entity from, Entity to, Entity antiderivative, bool stepsAreAdded)
            {
                var jumping = antiderivative.Nodes.Where(node => node is Signumf or Arccotanf && node.ContainsNode(x)
                    && IsZeroAt(node.DirectChildren[0], x, at)).Distinct().ToList();
                foreach (var (bound, other) in new[] { (from, to), (to, from) })
                {
                    if (AreEqual(bound, at) || !(bound - at).Vars.Any() || jumping.Count > 0 && jumping.All(node => IsWithoutWeightAt(node, bound)))
                        continue;
                    Entity apart = new Notf(new Equalsf(bound, at));
                    if (jumping.Count > 0 && jumping.All(static node => node is Arccotanf))
                        apart |= jumping.Select(node => node.DirectChildren[0].Differentiate(x).Substitute(x, at) * (stepsAreAdded ? 1 : other - bound) > 0)
                            .Aggregate((left, right) => left & right);
                    conditions.Add(apart);
                }

                // As x^2 arccotan(b x + c) is at x = 0.
                bool IsWithoutWeightAt(Entity node, Entity bound)
                {
                    var t = Variable.CreateUnique(antiderivative + bound, "t");
                    return IsZeroAt(antiderivative.Substitute(node, t).Differentiate(t), x, bound);
                }
            }

            /// <summary>Whether the two are one expression, <c>a + -a</c> being 0 for <c>Simplify</c> alone.</summary>
            private static bool AreEqual(Entity left, Entity right)
                => left == right || (left - right).Simplify() == Number.Integer.Zero;

            /// <summary>Whether <paramref name="zero"/> is a real number for a real <c>x</c> at every sample.</summary>
            private bool IsReal(Entity zero, List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
                => samples.All(sample => TreeAnalyzer.IsRealValued(At(zero, sample.Values), x));

            /// <summary>
            /// -1 where <paramref name="bound"/> is below <paramref name="at"/>, 1 where it is above, and
            /// <paramref name="whereEqual"/>, one of -1, 0 and 1, where it is that. <c>arccotan(u)</c> has the sign of <c>u</c>, and
            /// is positive at 0.
            /// </summary>
            private static Entity SideOf(Entity bound, Entity at, int whereEqual = 0)
                => bound.Evaled is Number.Real { IsFinite: false } infinite ? infinite.IsPositive ? Number.Integer.One : Number.Integer.MinusOne
                    : AreEqual(bound, at) ? Number.Integer.Create(whereEqual)
                    : (whereEqual > 0 ? MathS.Signum(MathS.Arccotan((bound - at).InnerSimplified))
                        : whereEqual < 0 ? -MathS.Signum(MathS.Arccotan((at - bound).InnerSimplified))
                        : MathS.Signum((bound - at).InnerSimplified)) is var side && side.Evaled is Number.Integer known ? known : side;

            /// <summary>
            /// What the integral diverges to at the pole at <paramref name="at"/>, where that is between the bounds for every
            /// value of the parameters: <c>NaN</c> where the antiderivative has one limit either side of it, so that the parts
            /// diverge against each other, and an infinity where it goes from one to the other.
            /// </summary>
            private Number.Real? DivergesAcross(Entity antiderivative, Entity at, Entity from, Entity to)
            {
                if (from.Evaled is not Number.Real start || to.Evaled is not Number.Real end
                    || (at.Evaled is Number.Real value ? !IsBetween(value, start, end)
                        : start.IsFinite || end.IsFinite || start == end || WhereReal(at) != Boolean.True))
                    return null;
                // With a letter in it one not decided in a few limits is not decided in the most either, after gigabytes.
                const int FewLimits = 20;
                var limits = parameters.Count > 0 ? FewLimits : LimitsAtABound;
                var before = LimitAtTheBound(antiderivative, x, at, ApproachFrom.Left, limits: limits);
                if (before.IsNaN || before.Nodes.Any(node => node is Limitf))
                    return null;
                var after = LimitAtTheBound(antiderivative, x, at, ApproachFrom.Right, limits: limits);
                if (after.IsNaN || after.Nodes.Any(node => node is Limitf))
                    return null;
                if (before == after)
                    return Number.Real.NaN;
                return before.Evaled is Number.Real { IsFinite: false } left && after.Evaled is Number.Real { IsFinite: false } right && left != right
                    ? left.IsPositive == start < end ? Number.Real.PositiveInfinity : Number.Real.NegativeInfinity : null;
            }

            /// <summary>
            /// Where <paramref name="at"/> is a real number for real parameters, read off its roots of a radicand and its
            /// logarithms; <see langword="null"/> where that is not read.
            /// </summary>
            private Entity? WhereReal(Entity at)
            {
                Entity condition = Boolean.True;
                foreach (var node in at.Nodes.Distinct().Where(node => node.Vars.Any()))
                    switch (node)
                    {
                        case Variable or Sumf or Minusf or Mulf or Divf or Powf(_, Number.Integer) or Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf
                            or Arctanf or Absf or Signumf:
                            break;
                        // The square root of an even power.
                        case Powf(Powf(_, Number.Integer { EInteger.IsEven: true }), Number.Rational):
                        // The cube root of a negative number is the real one.
                        case Powf(_, Number.Rational power) when Numerics.IntervalEvaluation.TheRealRootIsTaken(power) is not null:
                            break;
                        case Powf(var radicand, Number.Rational):
                            condition &= new GreaterOrEqualf(radicand, Number.Integer.Zero);
                            break;
                        case Powf(var @base, _) when @base.Evaled is Number.Real { IsPositive: true }:
                            break;
                        case Logf(var @base, var antilogarithm) when @base.Evaled is Number.Real { IsPositive: true }:
                            condition &= new Greaterf(antilogarithm, Number.Integer.Zero);
                            break;
                        default:
                            return null;
                    }
                return at.Nodes.Any(node => node is Number.Complex and not Number.Real) ? null : condition.InnerSimplified;
            }

            /// <summary>
            /// The condition that <paramref name="at"/>, where <paramref name="zero"/> is zero, is not between the bounds. It may be
            /// one of them: the antiderivative is not finite there, and neither is what it is at the bounds.
            /// </summary>
            private Entity? NotBetween(Entity zero, Entity at, Entity from, Entity to, bool real, Number.Real? start, Number.Real? end)
            {
                if (!real)
                {
                    // A number that is not real is between no two.
                    if (WhereReal(at) is not { } whereReal || whereReal == Boolean.True)
                        return null;
                    Entity notReal = whereReal switch
                    {
                        GreaterOrEqualf(var radicand, _) => new Lessf(radicand, Number.Integer.Zero),
                        Greaterf(var antilogarithm, _) => new LessOrEqualf(antilogarithm, Number.Integer.Zero),
                        _ => new Notf(whereReal).InnerSimplified
                    };
                    return start is { IsFinite: false } && end is { IsFinite: false } ? notReal
                        : NotBetween(zero, at, from, to, true, start, end) is { } apart ? notReal | apart : null;
                }
                if (start is { IsFinite: false } && end is { IsFinite: false })
                    return given is null ? null : Boolean.False;
                // A linear function has one sign at the bounds exactly where its zero is not between them.
                if (start is not { IsFinite: false } && end is not { IsFinite: false }
                    && TreeAnalyzer.TryGetPolyLinear(zero, x, out var slope, out _) && (slope.Vars.Any() || start is null || end is null))
                    return new GreaterOrEqualf((zero.Substitute(x, from) * zero.Substitute(x, to)).InnerSimplified, Number.Integer.Zero);
                if (start is { IsFinite: false } fromInfinity)
                    return fromInfinity.IsPositive ? new LessOrEqualf(at, to) : new GreaterOrEqualf(at, to);
                if (end is { IsFinite: false } toInfinity)
                    return toInfinity.IsPositive ? new LessOrEqualf(at, from) : new GreaterOrEqualf(at, from);
                if (start is not null && end is not null)
                    return start < end ? new LessOrEqualf(at, from) | new GreaterOrEqualf(at, to) : new LessOrEqualf(at, to) | new GreaterOrEqualf(at, from);
                return new GreaterOrEqualf(((from - at) * (to - at)).InnerSimplified, Number.Integer.Zero);
            }

            /// <summary>Keeps the bound that is not a number between the two poles nearest to the one that is.</summary>
            private void NumericPoles(Entity from, Entity to)
            {
                if (numericPoles.Count == 0)
                    return;
                var (known, bound) = from.Evaled is Number.Real start ? (start, to) : ((Number.Real)to.Evaled, from);
                (Entity At, Number.Real Value)? below = null, above = null;
                foreach (var pole in numericPoles)
                    if ((pole.Value - known).EDecimal.Abs().CompareTo(EDecimal.Create(1, -30)) < 0)
                        continue;
                    else if (pole.Value < known)
                        below = below is { } lower && lower.Value >= pole.Value ? below : pole;
                    else
                        above = above is { } higher && higher.Value <= pole.Value ? above : pole;
                if (below is { } under)
                    conditions.Add(new GreaterOrEqualf(bound, under.At));
                if (above is { } over)
                    conditions.Add(new LessOrEqualf(bound, over.At));
            }

            /// <summary>
            /// Keeps out a <paramref name="zero"/> that cannot be written out, where it is seen to be a break between the bounds:
            /// between two neighbours of the bounds and the points where its derivative is zero it goes one way, and has no zero
            /// exactly where it has one sign at both. False where that cannot be written.
            /// </summary>
            private bool Implicit(Entity antiderivative, Entity zero, Entity from, Entity to,
                List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                // Each costs tens of megabytes where the antiderivative goes through its zero without a break, as that of the integral
                // of tan(x)/(cos(x)^2 (a tan(x)^4 + b tan(x)^2 + c)) does through those of b tan(x)^2 + c.
                const int MostWithAZeroBetween = 60;
                isLeftOpen = samples.Count == 0;
                var left = MostWithAZeroBetween;
                if (!samples.Concat(WithAZeroBetween(zero, from, to, samples).TakeWhile(_ => left-- > 0).Select(static sample => (sample.Values, sample.From, sample.To)))
                        .Concat(FurtherSamples(from, to)).Any(sample => BreaksBetween(antiderivative, zero, sample))
                    // Not all are asked: where no break is seen, the poles of the integrand are what is kept out, as a condition here
                    // would take the value away where the antiderivative goes through its zero.
                    && (!isLeftOpen && left >= 0 || KeptOutByTheIntegrand(from, to, samples)))
                    return true;
                if (HasOneSign(zero, from, to) is not { } apart)
                    return false;
                bool IsRealAt(Number.Real bound, (Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To) sample)
                    => At(zero, sample.Values).Substitute(x, bound).Evaled is Number.Real;
                // sin(-1) - i and sin(1) - i are not real, and their product is. At the bounds alone, as a^x + b is real for a > 0 only.
                if (samples.Count > 0 ? samples.All(sample => IsRealAt(sample.From, sample) && IsRealAt(sample.To, sample) && apart.All(one => At(one, sample.Values).Evaled is Boolean))
                    : IsRealForRealNames(zero))
                {
                    conditions.AddRange(apart);
                    return true;
                }
                // Off the real line it has no sign. For r < 0 the terms Q(w) that hold w = sqrt(r) and no x are the conjugate of Q(-w),
                // and where the two differ they have an imaginary part, which nothing real takes off at any x.
                var roots = zero.Nodes.OfType<Powf>().Where(static power => power.Exponent is not Number.Integer && power.Base.Vars.Any()).Distinct().ToList();
                if (roots.Count != 1 || roots[0] is not { Exponent: Number.Rational { Denominator: var index } } root || index != 2
                    || WhereReal(zero) is not GreaterOrEqualf(var radicand, _)
                    || zero.Nodes.Any(node => node is Arctanf && node.ContainsNode(root)))
                    return false;
                var held = Sumf.LinearChildren(zero).Where(term => term.ContainsNode(root)).ToList();
                if (held.Any(term => term.ContainsNode(x)))
                    return false;
                var ofTheRoot = held.Aggregate(static (all, term) => all + term);
                var differs = new Notf(new Equalsf(ofTheRoot, ofTheRoot.Substitute(root, -root)));
                conditions.Add(new Lessf(radicand, Number.Integer.Zero) & differs | apart.Aggregate(static (all, one) => all & one));
                return true;
            }

            /// <summary>
            /// Whether <paramref name="zero"/> changes sign between the bounds at <paramref name="sample"/>, at a break of the
            /// antiderivative.
            /// </summary>
            private bool BreaksBetween(Entity antiderivative, Entity zero, (Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To) sample)
            {
                const int Parts = 16, Reach = 20;
                var there = At(zero, sample.Values);
                var (low, high) = sample.From < sample.To ? (sample.From, sample.To) : (sample.To, sample.From);
                if (!low.IsFinite)
                    low = high.IsFinite ? (Number.Real)(high - Reach).Evaled : -Reach;
                if (!high.IsFinite)
                    high = (Number.Real)(low + 2 * Reach).Evaled;
                (Entity At, int Sign)? before = null;
                for (var k = 0; k <= Parts; k++)
                {
                    Entity at = (Number.Real)(low + (high - low) * Number.Rational.Create(k, Parts)).Evaled;
                    if (SignAt(at) is not { } sign)
                        continue;
                    if (before is { } last && last.Sign * sign < 0)
                    {
                        var (left, right) = (last.At, at);
                        for (var step = 0; step < 90; step++)
                        {
                            Entity middle = ((left + right) / 2).Evaled;
                            if (SignAt(middle) is not { } between)
                            {
                                left = middle;
                                break;
                            }
                            if (between == last.Sign)
                                left = middle;
                            else
                                right = middle;
                        }
                        if (KindAt(antiderivative, sample.Values, left) is not Kind.Continuous)
                            return true;
                    }
                    before = (at, sign);
                }
                // Nor does one that touches 0 change sign, as 1 + cos(a x) does: the least modulus among neighbours is looked
                // for between them, and is one where it is 0. https://github.com/asc-community/AngouriMath/issues/3118
                var read = Enumerable.Range(0, Parts + 1).Select(k => (Number.Real)(low + (high - low) * Number.Rational.Create(k, Parts)).Evaled)
                    .Select(at => (At: at, Modulus: ModulusAt(at))).ToList();
                for (var k = 1; k < Parts; k++)
                {
                    if (read[k].Modulus is not { } here || read[k - 1].Modulus is not { } left || read[k + 1].Modulus is not { } right
                        || here.CompareTo(left) > 0 || here.CompareTo(right) > 0 || here.CompareTo(left) == 0 && here.CompareTo(right) == 0)
                        // One of a constant is the least everywhere, and is not looked for.
                        continue;
                    var (a, b) = (read[k - 1].At.EDecimal, read[k + 1].At.EDecimal);
                    for (var step = 0; step < 120; step++)
                    {
                        var third = b.Subtract(a).Divide(3, EContext.CliDecimal.WithBigPrecision(60));
                        var (first, second) = (a.Add(third), b.Subtract(third));
                        if (ModulusAt(Number.Real.Create(first)) is not { } atFirst || ModulusAt(Number.Real.Create(second)) is not { } atSecond)
                            break;
                        if (atFirst.CompareTo(atSecond) < 0)
                            b = second;
                        else
                            a = first;
                    }
                    var touches = Number.Real.Create(a);
                    if (ModulusAt(touches) is not { } least || least.CompareTo(left.Add(right).Multiply(EDecimal.Create(1, -30))) < 0)
                        if (KindAt(antiderivative, sample.Values, touches) is not Kind.Continuous)
                            return true;
                }
                return false;

                EDecimal? ModulusAt(Number.Real at) => there.Substitute(x, at).Evaled is Number.Real { IsFinite: true } value ? value.EDecimal.Abs() : null;

                int? SignAt(Entity at) => there.Substitute(x, at).Evaled is Number.Real { IsFinite: true, IsZero: false } value ? value.EDecimal.Sign : null;
            }

            /// <summary>
            /// What the antiderivative does at <paramref name="at"/> with the parameters at <paramref name="values"/>, read a
            /// little either side of it; a pole where it is not seen to be anything else.
            /// </summary>
            private Kind KindAt(Entity antiderivative, Dictionary<Variable, Entity> values, Entity at)
                => Near(antiderivative, values, at, -1) is { } before && Near(antiderivative, values, at, 1) is { } after
                    ? IsSmall((after - before).Evaled) ? Kind.Continuous : Kind.Jump
                    : Kind.Pole;

            /// <summary>
            /// The value the antiderivative settles at as it nears <paramref name="at"/> from <paramref name="side"/>, or
            /// <see langword="null"/> where it does not settle.
            /// </summary>
            private Number.Complex? Near(Entity antiderivative, Dictionary<Variable, Entity> values, Entity at, int side)
            {
                var there = At(antiderivative, values);
                var read = new Number.Complex[3];
                for (var k = 0; k < 3; k++)
                    if (there.Substitute(x, at + Number.Rational.Create(EInteger.FromInt32(side), EInteger.FromInt32(10).Pow(6 * (k + 1)))).Evaled
                        is Number.Complex { IsFinite: true } value)
                        read[k] = value;
                    else
                        return null;
                var (first, second) = (((Number.Complex)(read[1] - read[0]).Evaled).Abs().EDecimal, ((Number.Complex)(read[2] - read[1]).Evaled).Abs().EDecimal);
                // A logarithm moves by as much each time, a power by ten million times as much, and a limit by less.
                return second.CompareTo(EDecimal.Create(1, -9)) < 0 || second.Multiply(2).CompareTo(first) < 0 ? read[2] : null;
            }

            private static bool IsSmall(Entity difference)
                => difference is Number.Complex { IsFinite: true } value && value.Abs().EDecimal.CompareTo(EDecimal.Create(1, -6)) < 0;

            /// <summary>
            /// What the antiderivative steps by at <paramref name="at"/>, as the difference of its limits, or
            /// <see langword="null"/> where they are not decided or are not what it is read to step by.
            /// </summary>
            private Entity? StepAt(Entity antiderivative, Entity at, List<(Dictionary<Variable, Entity> Values, Number.Real From, Number.Real To)> samples)
            {
                // The limits are of what a condition on the symbols alone is written over.
                if (antiderivative is Providedf(var unconditioned, var ofTheSymbols) && !ofTheSymbols.ContainsNode(x))
                    antiderivative = unconditioned;
                // Beside a break with a symbol in it each limit costs more, and one not decided in a few is not decided in the
                // most either: that of sqrt(a x^2 + 1) at 1/sqrt(-a) went on for minutes. The jump is then kept out by a condition.
                var limits = at.Vars.Any() ? LimitsBesideASymbolicBreak : LimitsAtABound;
                var before = LimitAtTheBound(antiderivative, x, at, ApproachFrom.Left, limits: limits);
                if (before.IsNaN || before.Nodes.Any(static node => node is Limitf))
                    return null;
                var after = LimitAtTheBound(antiderivative, x, at, ApproachFrom.Right, limits: limits);
                if (before.IsNaN || after.IsNaN || before.Nodes.Concat(after.Nodes).Any(node => node is Limitf))
                    return null;
                var step = (after - before).Simplify();
                foreach (var (values, _, _) in samples)
                {
                    var point = At(at, values);
                    if (Near(antiderivative, values, point, -1) is { } left && Near(antiderivative, values, point, 1) is { } right
                        && !IsSmall((At(step, values) - (right - left)).Evaled))
                        return null;
                }
                return step;
            }
        }
    }
}
