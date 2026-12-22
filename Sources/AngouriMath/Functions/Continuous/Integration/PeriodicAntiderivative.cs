//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Functions;
using AngouriMath.Functions.Algebra;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        /// <summary>
        /// The integral between two numbers of an integrand whose <paramref name="antiderivative"/> has a period, up to a
        /// linear part, as its integral over one period times the whole periods in the range, and the rest; or
        /// <see langword="null"/> where it has none, or the range holds fewer than two.
        /// </summary>
        /// <remarks>
        /// The antiderivative of <c>1/(2 + cos(x))</c> jumps at every odd multiple of <c>pi</c>, and a range with more of
        /// those than are listed was taken at its bounds alone: the integral over <c>[0, 405]</c> was 1.55 where it is
        /// 233.7. Over <c>[a, +oo)</c> it is as many times the integral over a period as is asked: infinite, where that is not 0.
        /// https://github.com/asc-community/AngouriMath/issues/3073
        /// </remarks>
        private static Entity? PeriodByPeriod(Entity antiderivative, Variable x, Entity from, Entity to, Number.Real lower, Number.Real upper)
        {
            if (lower > upper)
                return PeriodByPeriod(antiderivative, x, to, from, upper, lower) is { } reversed ? -reversed : null;
            if (AntiderivativeBreaks.PeriodOf(antiderivative, x) is not { } period || period.Evaled is not Number.Real { IsPositive: true } length)
                return null;
            if (!lower.IsFinite || !upper.IsFinite)
            {
                var anywhere = lower.IsFinite ? from : upper.IsFinite ? to : Number.Integer.Zero;
                return AcrossTheRange(antiderivative, x, anywhere, (anywhere + period).InnerSimplified) is not { } overAPeriod ? null
                    // With no value over one period, as tan(x) has none, there is none over more.
                    : overAPeriod.Evaled is not Number.Real each ? null
                    : each.IsNaN ? Number.Real.NaN
                    // 0, or too near it to tell its sign.
                    : each.EDecimal.Abs().CompareTo(EDecimal.Create(1, -30)) < 0 ? null
                    : each.IsPositive ? Number.Real.PositiveInfinity : Number.Real.NegativeInfinity;
            }
            var periods = ((upper - lower) / length).EDecimal
                .RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.Floor)).ToEInteger();
            // One period of it, which is asked below, is not asked of its periods again.
            if (periods.CompareTo(EInteger.FromInt32(2)) < 0)
                return null;
            var start = (from + Number.Integer.Create(periods) * period).InnerSimplified;
            if (AcrossTheRange(antiderivative, x, from, (from + period).InnerSimplified) is not { } whole
                || AcrossTheRange(antiderivative, x, start, to) is not { } rest)
                return null;
            var inWholePeriods = Number.Integer.Create(periods) * whole;
            return InOneDirection(inWholePeriods, rest) ?? inWholePeriods + rest;
        }

        /// <summary>
        /// The integral between two numbers where the <paramref name="antiderivative"/> is a function <c>H(u)</c> of one
        /// expression <c>u</c> in <paramref name="x"/>, as that of <c>H'</c> from <c>u</c> at one to <c>u</c> at the other;
        /// or <see langword="null"/> where it is not, or is not shown to be that.
        /// </summary>
        /// <remarks>
        /// <c>H</c> steps at the values of <c>u</c> it breaks at, whichever <c>x</c> those are taken at:
        /// <c>u abs(u)/2</c>, the antiderivative of <c>u' abs(u)</c>, is continuous for <c>u = e^x - x - 2</c>, whose zeros
        /// are not listed. Where <c>u</c> is continuous, what is stepped by on the way up is stepped back by on the way
        /// down, so that the bounds' values of <c>u</c> alone say how often. Where <c>H</c> has a pole at a value <c>u</c> can
        /// reach, it is a change of variable between two turns of <c>u</c>. Where those are not listed it is answered only if
        /// the integral of <c>H'</c> has no value: <c>u</c> passes every point between its ends, however often it turns.
        /// https://github.com/asc-community/AngouriMath/issues/3073
        /// </remarks>
        private static Entity? ThroughOneArgument(Entity antiderivative, Variable x, Entity from, Entity to, Number.Real lower, Number.Real upper)
        {
            var (lowest, highest) = lower < upper ? (lower, upper) : (upper, lower);
            var inside = Variable.CreateUnique(antiderivative, "u");
            var arguments = antiderivative.Nodes.SelectMany(node => AntiderivativeBreaks.ZeroAtItsBreaks(node, x))
                .SelectMany(zero => AntiderivativeBreaks.FactorsAtZero(zero, x))
                .Select(zero => zero is Sinf or Cosf ? zero.DirectChildren[0] : zero).Distinct();
            foreach (var argument in arguments)
            {
                if (argument is Variable || antiderivative.Substitute(argument, inside) is var outside && outside.ContainsNode(x)
                    || !IsRealThroughout(argument)
                    || AntiderivativeBreaks.Inside(argument, x, lowest, highest) is not { } gaps
                    // x ln(abs(x)) has a limit at 0, and no value.
                    || gaps.Any(gap => ValueAt(argument, gap.At, isTheLowest: true) is not { Evaled: Number.Real { IsFinite: true } after }
                        || ValueAt(argument, gap.At, isTheLowest: false)?.Evaled != after)
                    || ValueAt(argument, from, lower < upper) is not { } start || ValueAt(argument, to, upper < lower) is not { } end
                    || start == end && !((Number.Real)start.Evaled).IsFinite)
                    continue;
                var turns = new List<(Entity At, Number.Real Value)>();
                var turnsAreListed = AntiderivativeBreaks.ZerosOf(argument.Differentiate(x).InnerSimplified, x, lowest, highest, turns);
                turns.AddRange(gaps);
                turns.RemoveAll(turn => turn.Value <= lowest || turn.Value >= highest);
                if (AcrossTheRange(outside, inside, start, end) is { } value
                    && (value.Evaled.IsNaN || turnsAreListed && turns.Count == 0 || HasNoPoleReached(outside, argument)))
                    return value;
                if (turnsAreListed && turns.Count > 0 && BetweenItsTurns(outside, argument, start, end, turns) is { } summed)
                    return summed;
            }
            return null;

            // Its limit from inside the range where it has no value there: ln(x) at 0, and x^2 at +oo.
            Entity? ValueAt(Entity argument, Entity bound, bool isTheLowest)
            {
                if (bound.Evaled is Number.Real { IsFinite: true } && argument.Substitute(x, bound).InnerSimplified is { Evaled: Number.Real { IsFinite: true } } there)
                    return there;
                var limit = LimitAtTheBound(argument, x, bound, isTheLowest ? ApproachFrom.Right : ApproachFrom.Left);
                return limit.Evaled is Number.Real { IsNaN: false } value ? value.IsFinite ? limit : value : null;
            }

            // Real everywhere, or where the bases of its roots and its logarithms' arguments are positive and those are so here.
            bool IsRealThroughout(Entity argument)
                => TreeAnalyzer.IsRealValued(argument, x)
                    || TreeAnalyzer.WhereRealValued(argument, x) is { } condition
                        && condition.Nodes.OfType<Greaterf>().All(positive => HasNoZero(positive.Left) && IsPositiveInside(positive.Left));

            bool IsPositiveInside(Entity expr)
            {
                Entity middle = !lowest.IsFinite ? !highest.IsFinite ? Number.Integer.Zero : highest - 1 : !highest.IsFinite ? lowest + 1 : (lowest + highest) / 2;
                return expr.Substitute(x, middle).Evaled is Number.Real { IsPositive: true };
            }

            bool HasNoZero(Entity expr)
            {
                var zeros = new List<(Entity At, Number.Real Value)>();
                return AntiderivativeBreaks.ZerosOf(expr, x, lowest, highest, zeros) && zeros.Count == 0;
            }

            Entity? BetweenItsTurns(Entity outside, Entity argument, Entity start, Entity end, List<(Entity At, Number.Real Value)> turns)
            {
                var ordered = turns.OrderBy(turn => turn.Value.EDecimal);
                var pieces = new List<Entity>();
                foreach (var next in (lower < upper ? ordered : ordered.Reverse()).Select(turn => ValueAt(argument, turn.At, isTheLowest: true)).Append(end))
                {
                    if (next is null || AcrossTheRange(outside, inside, start, next) is not { } piece)
                        return null;
                    pieces.Add(piece);
                    start = next;
                }
                return InOneDirection(pieces.ToArray()) ?? pieces.Aggregate((sum, piece) => sum + piece);
            }

            bool HasNoPoleReached(Entity outside, Entity argument)
                => Numerics.IntervalEvaluation.RangeOver(argument, x, lowest, highest) is { } range
                    && AntiderivativeBreaks.Inside(outside, inside, Number.Real.Create(EDecimal.FromDouble(range.Low)), Number.Real.Create(EDecimal.FromDouble(range.High))) is { } breaks
                    && breaks.All(point => Settles(outside, point.At, ApproachFrom.Left) && Settles(outside, point.At, ApproachFrom.Right));

            bool Settles(Entity outside, Entity at, ApproachFrom side)
                => LimitAtTheBound(outside, inside, at, side).Evaled is Number.Complex { IsFinite: true };
        }
    }
}
