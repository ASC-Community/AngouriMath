//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using PeterO.Numbers;
using AngouriMath.Core;

namespace AngouriMath.Functions.Algebra
{
    using static Entity;
    using static Entity.Number;
    using Boolean = Entity.Boolean;

    // A rule asks a part's limit, and takes 0 provided Re(a) > 0 for the 0. What it answers then holds under that condition,
    // which it does not say: sin(x^a) / x^a at 0 from the right was 1 for every a, and is 0 at a = -1.
    // The conditions left out on the way are kept here, and the limit asked for is provided those that it depends on.
    // Which those are is read off values, since most are of parts and attempts that decide nothing of the answer:
    // sin(x^a) x is 0 wherever Re(a) > -1.
    // https://github.com/asc-community/AngouriMath/issues/3219
    internal static partial class LimitFunctional
    {
        /// <summary>The conditions left out since the outermost limit was asked for, in this thread.</summary>
        [System.ThreadStatic] private static HashSet<Entity>? conditionsLeftOut;

        private static Entity WithoutTheCondition(Entity value, Entity condition)
        {
            if (Entity.limitsBeingTaken > 0)
                (conditionsLeftOut ??= new()).Add(condition);
            return value;
        }

        /// <summary>
        /// <paramref name="limit"/>, found for <paramref name="expr"/>, provided each of <paramref name="conditions"/> that
        /// fails at some values of the symbols where <paramref name="expr"/> is seen not to tend to it, or
        /// <see langword="null"/> where no values meet them all, and nothing is said of any.
        /// </summary>
        private static Entity? WhereItIsTheLimit(Entity limit, HashSet<Entity> conditions, Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            var symbols = expr.Vars.Concat(dest.Vars).Where(symbol => symbol != x).Distinct().ToList();
            var (value, given) = limit.InnerSimplified is Providedf(var inner, var predicate) ? (inner, predicate) : (limit, Boolean.True);
            if (symbols.Count == 0 || value.Evaled.IsNaN
                || expr.Nodes.Any(static node => node is Limitf or Integralf or Derivativef or Piecewise)
                || value.Nodes.Any(static node => node is Limitf or Integralf))
                return limit;
            var left = conditions.SelectMany(Conjuncts).Distinct()
                .Where(condition => condition is not Boolean && condition.Vars.Any() && condition.Vars.All(symbols.Contains))
                .OrderBy(static condition => condition.Complexity).ThenBy(static condition => condition.Stringize(), System.StringComparer.Ordinal).ToList();
            var result = limit;
            // First where no other of them fails, so that one is not written for what another does.
            foreach (var alone in new[] { true, false })
            {
                if (!alone && left.Count <= 1)
                    break;
                foreach (var condition in left.ToList())
                    if (IsNotTheLimitWhereItFails(condition, alone ? left.Where(other => other != condition).ToList() : new()))
                    {
                        given = (given & condition).InnerSimplified;
                        result = result.Provided(condition);
                        left.Remove(condition);
                    }
            }
            // The parts of 1/x + 1/x^a were read under Re(a) > 0 and under -Re(a) > 0.
            // https://github.com/asc-community/AngouriMath/issues/3146
            return ReferenceEquals(result, limit) ? limit : ExcludeEachOther(Conjuncts(given).ToList()) ? null : result.InnerSimplified;

            static IEnumerable<Entity> Conjuncts(Entity statement)
                => statement is Andf(var left, var right) ? Conjuncts(left).Concat(Conjuncts(right)) : new[] { statement };

            // Two of them ask two numbers to be above 0 whose sum is not.
            static bool ExcludeEachOther(List<Entity> statements)
            {
                var above = statements.Select(static statement => statement switch
                {
                    Greaterf(var larger, var smaller) => larger - smaller,
                    Lessf(var smaller, var larger) => larger - smaller,
                    _ => null
                }).OfType<Entity>().ToList();
                return above.Where((one, i) => above.Skip(i + 1).Any(other => (one + other).Simplify() is Real { IsNaN: false } sum && !sum.IsPositive)).Any();
            }

            bool IsNotTheLimitWhereItFails(Entity condition, List<Entity> others)
            {
                // Ten times as large where the condition fails at none of them, as Re(a) > -7 does not.
                for (var scale = 1; scale <= 10; scale *= 10)
                {
                    var failed = false;
                    for (var pass = 0; pass < (symbols.Count > 1 ? 2 : 1) * ParameterValues.Length; pass++)
                    {
                        if (At(condition).Evaled != Boolean.False || At(given).Evaled != Boolean.True || others.Any(other => At(other).Evaled != Boolean.True))
                            continue;
                        failed = true;
                        // An infinity to a power that is not real is read as one, and turns.
                        if (At(value).Evaled is Complex { IsNaN: false } claimed && (claimed.IsFinite || ParameterValues[pass % ParameterValues.Length] is Real)
                            && At(dest).Evaled is Complex { IsNaN: false } point
                            && Sides(point, side).Any(oneSide => IsSeenNotToTendTo(claimed, At(expr), x, point, oneSide)))
                            return true;

                        // Each symbol at a value of its own: all of one kind at first, and then of different kinds.
                        Entity At(Entity part)
                        {
                            for (var i = 0; i < symbols.Count; i++)
                                part = part.Substitute(symbols[i], ParameterValues[(pass < ParameterValues.Length ? pass : pass + i) % ParameterValues.Length]
                                                                   * Rational.Create(scale * (17 + i), 17));
                            return part;
                        }
                    }
                    if (failed)
                        return false;
                }
                return false;
            }
        }

        /// <summary>
        /// Whether the values of <paramref name="expr"/>, with no symbol but <paramref name="x"/>, are read on the way in, and
        /// the last of them are neither near <paramref name="claimed"/> nor nearer to it by a quarter than the first are, as
        /// those of x^(1/10) at 0 are.
        /// </summary>
        private static bool IsSeenNotToTendTo(Complex claimed, Entity expr, Variable x, Complex dest, ApproachFrom side)
        {
            // Near is within a hundredth of it, or of 1.
            var near = (claimed.IsFinite ? 1 + claimed.Abs() : (Real)Integer.One).EDecimal.Multiply(EDecimal.Create(1, -2));
            // From the nearest point outwards: most values are near there, and nothing else is asked of them.
            var steps = new[] { 590_000_000, 41_000_000, 230_000, 1_300 };
            var (last, first) = (EDecimal.Zero, EDecimal.PositiveInfinity);
            for (var i = 0; i < steps.Length; i++)
            {
                Entity at = dest.IsFinite ? dest + Rational.Create(side is ApproachFrom.Left ? -1 : 1, steps[i])
                    : dest is Real { IsNegative: var isNegative } ? Integer.Create(isNegative ? -steps[i] : steps[i]) : MathS.NaN;
                if (at.Evaled.IsNaN || expr.Substitute(x, at).Evaled is not Complex { IsFinite: true } value)
                    return false;
                var distance = (claimed.IsFinite ? (value - claimed).Abs() : AwayFromTheInfinity(value)).EDecimal;
                if (i == 0 && distance.CompareTo(near) <= 0)
                    return false;
                if (i < steps.Length / 2)
                    last = EDecimal.Max(last, distance);
                else
                    first = EDecimal.Min(first, distance);
            }
            return last.Multiply(EDecimal.FromInt32(4)).CompareTo(first.Multiply(EDecimal.FromInt32(3))) > 0;

            // The reciprocal of the part along the infinity, and 1 where there is none.
            Real AwayFromTheInfinity(Complex value)
            {
                var along = Part(claimed.RealPart, value.RealPart) + Part(claimed.ImaginaryPart, value.ImaginaryPart);
                return along.EDecimal.CompareTo(EDecimal.One) <= 0 ? Integer.One : (Real)(1 / along);
            }

            static Real Part(Real ofTheClaimed, Real ofTheValue)
                => ofTheClaimed.IsFinite ? Integer.Zero : ofTheClaimed.IsNegative ? (Real)(-ofTheValue) : ofTheValue;
        }
    }
}
