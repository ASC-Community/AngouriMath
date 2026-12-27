//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Functions.Algebra
{
    using Core;
    using static Entity;
    using static Entity.Number;
    internal static partial class LimitFunctional
    {
        /// <summary>
        /// Whether <paramref name="node"/> jumps as a step function does and is one expression on each side of the jump: a
        /// remainder, an Iverson bracket, a count of the primes up to a number, or a piecewise whose predicates speak of
        /// <paramref name="x"/>. Floors, ceils, rounds and signs are <see cref="WithStepsAtTheirLimits"/>'s.
        /// </summary>
        private static bool IsAStepOfItsOwn(Entity node, Variable x)
            => node switch
            {
                Modf or Iversonf or PrimePif => node.ContainsNode(x),
                Piecewise { Cases: var cases } => cases.Any(@case => @case.Predicate.ContainsNode(x)),
                _ => false
            };

        /// <summary>
        /// Whether <paramref name="node"/> is defined for whole numbers alone, or, as a greatest common divisor and the number
        /// of elements of a set, has another value at a point than everywhere beside it.
        /// </summary>
        private static bool IsReadAtWholeNumbers(Entity node, Variable x)
            => node is Gcdf or Lcmf or Phif or Mobiusf or DivisorSigmaf or PrimeNuf or PrimeOmegaf or Primef or Valuationf
                    or PrimeFactorizationf or Set.PrimeFactorsf or Cardf or Argmaxf or Argminf
               && node.ContainsNode(x);

        /// <summary>Whether <paramref name="node"/> may jump at some <paramref name="x"/>, besides the steps and signs.</summary>
        private static bool MayJump(Entity node, Variable x) => IsAStepOfItsOwn(node, x) || IsReadAtWholeNumbers(node, x);

        /// <summary>Whether some node of <paramref name="expr"/> may jump at some <paramref name="x"/>, a floor or a sign among them.</summary>
        internal static bool HasAStep(Entity expr, Variable x)
            => expr.Nodes.Any(node => node is Floorf or Ceilf or Roundf or Signumf && node.ContainsNode(x) || MayJump(node, x));

        /// <summary>
        /// <paramref name="expr"/> with each node <see cref="IsAStepOfItsOwn"/> reads written as the expression it is on
        /// the whole of an interval on <paramref name="side"/> of <paramref name="dest"/>, where that is decided:
        /// <c>a mod b</c> as <c>a - b k</c>, <c>k</c> being the limit of <c>floor(a / b)</c>; a bracket as 1 or 0; a count
        /// of primes as its value at the limit of its argument's floor; and a piecewise as the case that holds there.
        /// What is not decided is left, and <see cref="JumpsWhereItIsPutIn"/> keeps its value at the point from being read.
        /// </summary>
        /// <remarks>
        /// The value at the point is the limit from one side at most, and was the answer from both: <c>(x mod 1)^2</c> at 3
        /// from the left was 0 and is 1. https://github.com/asc-community/AngouriMath/issues/3162
        /// </remarks>
        private static Entity WithStepsOfTheirOwnPutIn(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            return expr.Replace(node =>
            {
                if (!IsAStepOfItsOwn(node, x) || undecidedSteps?.Contains((node, dest, side)) is true)
                    return node;
                var found = PutIn(node);
                if (ReferenceEquals(found, node))
                    (undecidedSteps ??= new()).Add((node, dest, side));
                return found;
            });

            Entity PutIn(Entity node) => node switch
            {
                Modf(var dividend, var divisor) when IsRealNear(dividend, x, dest, side) && IsRealNear(divisor, x, dest, side)
                        && FloorNear(WithItsFloorsPutIn(dividend) / WithItsFloorsPutIn(divisor)) is { } multiple
                    => multiple.IsZero ? dividend : dividend - multiple * divisor,
                PrimePif(var argument) when IsRealNear(argument, x, dest, side) && FloorNear(WithItsFloorsPutIn(argument)) is { } whole
                    => new PrimePif(whole).Evaled is Integer count ? count : node,
                Iversonf(var statement) when HoldsNear(WithItsFloorsPutIn(statement), x, dest, side) is { } holds
                    => holds ? Integer.One : Integer.Zero,
                Piecewise { Cases: var cases } => CaseNear(cases) ?? node,
                _ => node
            };

            // The first case that holds, where every one before it fails.
            Entity? CaseNear(IEnumerable<Providedf> cases)
            {
                foreach (var @case in cases)
                    switch (HoldsNear(WithItsFloorsPutIn(@case.Predicate), x, dest, side))
                    {
                        case true: return @case.Expression;
                        case false: continue;
                        default: return null;
                    }
                return null;
            }

            Integer? FloorNear(Entity argument)
            {
                if (new Floorf(argument).ComputeLimitDivideEtImpera(x, dest, side)?.Evaled is Integer floor)
                    return floor;
                // A quotient that is a whole number all the way in arrives from neither side: 2 x mod x is 2 x - 2 x.
                return argument.ComputeLimitDivideEtImpera(x, dest, side)?.Evaled is Integer whole
                       && CancelsToZero(argument - whole, x, dest, side) ? whole : null;
            }

            Entity WithItsFloorsPutIn(Entity part)
                => part.Nodes.Any(static node => node is Floorf or Ceilf or Roundf or Signumf)
                    ? WithStepsPutIn(part, x, dest, side, readingQuotients: false).Stepped : part;
        }

        /// <summary>
        /// The nodes <see cref="WithStepsOfTheirOwnPutIn"/> has not decided inside the outermost approach. The limits asked
        /// on the way ask of the same nodes, and iverson(sin(1/x) > 2) + x at 0 took over 30 s to decline.
        /// Dropped with the sign memo.
        /// </summary>
        [System.ThreadStatic] private static HashSet<(Entity Node, Entity Dest, ApproachFrom Side)>? undecidedSteps;

        /// <summary>
        /// Whether a node of <paramref name="expr"/> binds the name <paramref name="x"/>, as an integral over it does. What
        /// is said of the values near a destination is not said of that name.
        /// </summary>
        private static bool BindsTheVariable(Entity expr, Variable x)
            => expr.Nodes.Any(node => node is CalculusOperator { Var: var bound } and not Derivativef && bound == x
                                      || node is not CalculusOperator && node.ContainsNode(x) && !node.FreeVariables.Contains(x));

        /// <summary>
        /// The two-sided limit from the limits of <paramref name="onTheLeft"/> and <paramref name="onTheRight"/>, what one
        /// expression is on either side of <paramref name="dest"/>: the value they agree on, NaN where they differ or one
        /// side has no limit, and <see langword="null"/> where a side is not decided.
        /// </summary>
        private static Entity? LimitOfTheTwoSides(Entity onTheLeft, Entity onTheRight, Variable x, Entity dest)
        {
            var fromTheLeft = ComputeLimit(onTheLeft, x, dest, ApproachFrom.Left);
            var fromTheRight = ComputeLimit(onTheRight, x, dest, ApproachFrom.Right);
            if (HasNoLimit(fromTheLeft) || HasNoLimit(fromTheRight))
                return MathS.NaN;
            if (fromTheLeft is null || fromTheRight is null || fromTheLeft.Evaled.IsNaN || fromTheRight.Evaled.IsNaN)
                return null;
            if (SidesAgree(fromTheLeft, fromTheRight) is not { } agree)
                return null;
            if (agree)
                return fromTheLeft;
            return AgreeForSomeParameters(fromTheLeft, fromTheRight) ? null : MathS.NaN;

            static bool HasNoLimit(Entity? limit) => limit is { Evaled.IsNaN: true } && !IsAnIndeterminateForm(limit);
        }

        /// <summary>
        /// Whether <paramref name="node"/> of an expression read by putting <paramref name="dest"/> in for
        /// <paramref name="x"/> may have a value there that is not its limit: a remainder whose quotient is whole there, a
        /// count of primes up to a whole number, a statement about <paramref name="x"/> that
        /// <see cref="WithStepsOfTheirOwnPutIn"/> did not decide, an argument of a complex number that is negative there,
        /// and what <see cref="IsReadAtWholeNumbers"/>.
        /// https://github.com/asc-community/AngouriMath/issues/3162
        /// </summary>
        internal static bool JumpsWhereItIsPutIn(Entity node, Variable x, Entity dest)
        {
            return node switch
            {
                Modf(var dividend, var divisor) => node.ContainsNode(x) && IsWholeThere(dividend / divisor),
                PrimePif(var argument) => argument.ContainsNode(x) && IsWholeThere(argument),
                Iversonf or Piecewise => IsAStepOfItsOwn(node, x),
                Argf(var argument) => argument.ContainsNode(x) && argument.Substitute(x, dest).Evaled is Real { IsNegative: true }
                                      && !IsRealOnTheApproach(argument, x, dest),
                _ => IsReadAtWholeNumbers(node, x)
            };

            bool IsWholeThere(Entity reading)
                => reading.Substitute(x, dest).Evaled is Real { IsFinite: true, IsNaN: false } value
                   && value.EDecimal.CompareTo(value.EDecimal.Floor()) == 0;
        }

        /// <summary>
        /// Whether <paramref name="element"/> is in <paramref name="set"/> throughout one side of <paramref name="dest"/>,
        /// is outside it throughout, or neither is decided (<see langword="null"/>). What moves is a whole number, or one
        /// of a list, at the point alone.
        /// </summary>
        private static bool? IsInNear(Entity element, Entity set, Variable x, Entity dest, ApproachFrom side)
        {
            switch (set)
            {
                case Set.Interval(var left, _, var right, _):
                    if (!IsRealNear(element, x, dest, side))
                        return null;
                    var fromLeft = left.Evaled == Real.NegativeInfinity ? true : HoldsNear(element > left, x, dest, side);
                    var toRight = right.Evaled == Real.PositiveInfinity ? true : HoldsNear(element < right, x, dest, side);
                    return fromLeft is false || toRight is false ? false : fromLeft is true && toRight is true ? true : null;
                case Set.FiniteSet listed:
                    return listed.Elements.All(one => SignNear(element - one, x, dest, side) is not (null or 0)) ? false : null;
                case Set.SpecialSet.Reals:
                    return IsRealNear(element, x, dest, side) ? true : null;
                case Set.SpecialSet.Integers or Set.SpecialSet.NonNegativeIntegers or Set.SpecialSet.PositiveIntegers or Set.SpecialSet.Primes:
                    if (!IsRealNear(element, x, dest, side)
                        || EvalAssumingContinuous(element.Limit(x, dest, side)) is not Real { IsFinite: true, IsNaN: false } limit)
                        return null;
                    return limit is not Integer whole || SignNear(element - whole, x, dest, side) is not (null or 0) ? false : null;
                default:
                    return null;
            }
        }
    }
}
