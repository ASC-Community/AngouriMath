//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Functions.Algebra
{
    using AngouriMath.Core.Exceptions;
    using AngouriMath.Core.Multithreading;
    using Core;
    using static Entity;
    using static Entity.Number;
    internal static partial class LimitFunctional
    {
        /// <summary>
        /// Everything below here reads the expression on its way to <c>+oo</c>, whichever
        /// destination was asked for, so that is stated once and held for the whole computation.
        /// </summary>
        /// <remarks>
        /// It has to be the whole computation rather than the simplification below: the
        /// logarithm pairs that have to be gathered are created *inside* the simplifier's own
        /// candidate search and are gathered there, without ever being a subexpression any of
        /// these methods sees. Measured -- with the approach stated around only the first
        /// simplification, the rule was reached 192 times for <c>lim x-&gt;-oo (x-5)^x / x^x</c>
        /// with the operands <c>-x</c> and <c>-(x+5)</c>, and every one of them found no approach
        /// to check against. https://github.com/asc-community/AngouriMath/issues/721
        /// </remarks>
        private static Entity? SimplifyAndComputeLimitToInfinity(Entity expr, Variable x)
        {
            var outerApproach = EnterApproach(x, Real.PositiveInfinity);
            try { return SimplifyAndComputeLimitToInfinityCore(expr, x); }
            finally { LeaveApproach(outerApproach); }
        }

        /// <summary>
        /// A power of the reciprocal of the variable as a power of the variable: (1/x)^p as
        /// x^(-p), and (-1/x)^p as (-1)^p * x^(-p).
        /// </summary>
        /// <remarks>
        /// Exact on the way to +oo, where x is real and positive, and on the principal branch
        /// for any exponent. A one-sided limit at 0 is taken by putting 0 + 1/x or 0 - 1/x for
        /// x, so these are what the root of the variable turns into, and nothing rewrites them:
        /// x^3 * sqrt(1/x) / (x^2 * (1/x)^(-1/2)), which is 1, took 1.6 s, l'Hopital's rule
        /// differentiating it sixteen deep, and lim x->0+ ln(x) / ln(sqrt(x)) asked it eight
        /// times on the way to 2 and took 16 s.
        /// </remarks>
        internal static Entity AsAPowerOfTheVariable(Entity node, Variable x)
            => node switch
            {
                Powf(Divf(Integer one, var v), var p) when one == 1 && v == x && !p.ContainsNode(x) => MathS.Pow(x, -p),
                Powf(Divf(Integer minusOne, var v), var p) when minusOne == -1 && v == x && !p.ContainsNode(x)
                    => MathS.Pow(-1, p) * MathS.Pow(x, -p),
                _ => node
            };

        private static Entity? SimplifyAndComputeLimitToInfinityCore(Entity expr, Variable x)
        {
            expr = expr.Replace(node => AsAPowerOfTheVariable(node, x));
            // The value at the destination, read before the simplification below as well as after
            // it: the substitution is what answers a continuous point in any case, under the same
            // guards for a jump, a cut and an indeterminate power, and simplifying first is the
            // expensive half. x / (tanh(1/2) - tan(x)) at 1, moved out to infinity as
            // x = 1 + 1/x, took 10 s to simplify for a value the substitution reads in
            // milliseconds. A real number only: a complex one can be the value on a cut, and the
            // guards for those after this were written against the simplified form.
            if (LimitSolvers.SolveBySubstitution(expr, x) is { } beforeSimplifying
                && beforeSimplifying.Evaled is Real { IsFinite: true })
                return beforeSimplifying.InnerSimplified;
            var written = expr;
            expr = expr.Simplify();
            // A limit is taken of the expression read as continuous, so a condition that only excludes points says
            // nothing about it: x/x is 1 provided x is not 0. One that fails throughout the way to +oo says the
            // simplified form is not the expression there at all, and its limit is not the expression's: 0^(-x) is
            // 0 provided Re(x) < 0, and has no value for any x > 0, where its limit at +oo was 0. That form is not read
            // further; the expression has no limit where it has no value on the whole of the way in either, and
            // otherwise is left to the rest of the machinery. https://github.com/asc-community/AngouriMath/issues/2859
            // A condition about a complex part, Re(g) > 0 for 0^g, that is not settled either way is not dropped: the
            // form is not known to be the expression on the way in. https://github.com/asc-community/AngouriMath/issues/2870
            if (expr is Providedf(var expression, var condition))
            {
                switch (HoldsOnTheWayToInfinity(condition, x))
                {
                    case false:
                        return FailsOnTheWayToInfinity(written.DomainCondition, x) ? MathS.NaN : null;
                    case null when AsksForAComplexPart(condition, x):
                        return null;
                }
                if (OnTheSymbolsAlone(condition, x) is { } onTheSymbols)
                    return ComputeLimitOfTheSimplified(written, expression, x) is { } underTheCondition
                        ? underTheCondition.Evaled == MathS.NaN ? underTheCondition : underTheCondition.Provided(onTheSymbols)
                        : null;
                expr = expression;
            }
            return ComputeLimitOfTheSimplified(written, expr, x);
        }

        /// <summary>The limit at +oo of <paramref name="expr"/>, which <paramref name="written"/> simplifies to.</summary>
        private static Entity? ComputeLimitOfTheSimplified(Entity written, Entity expr, Variable x)
        {
            // The second remarkable limit reads a 1^oo, and it ran once, at the top of
            // ComputeLimit, against the expression as it was written. But a form it reads can
            // be *created* by the simplification above: (x - 5)^x / x^x is a quotient when the
            // rule runs and ((x - 5)/x)^x by the time it gets here, and the substitution below
            // then answers 1^(+oo) with 1 where the limit is e^(-5).
            // https://github.com/asc-community/AngouriMath/issues/738
            //
            // Asked again here, which is where the expression is in the form the solvers will
            // read it in and where the destination is +oo whichever destination was asked for.
            // The rule is the same one and its guards are the same, so this adds no reading it
            // did not already have -- only the second chance to apply it. What comes out goes
            // back through ComputeLimit rather than on to the solvers below, because the
            // rewrite leaves e^(g * (f - 1)) unsimplified and it is the simplification of the
            // exponent that turns it into a limit anything can take.
            //
            // Only an answer, never a refusal: where this finds nothing the solvers below are
            // still asked, and they are what answers everything that is not a 1^oo.
            if (MaySecondRemarkableBeReread)
            {
                secondRemarkableRereads++;
                try
                {
                    if (ApplySecondRemarkable(expr, x, Real.PositiveInfinity) is var reread
                        && reread != expr
                        && ComputeLimit(reread, x, Real.PositiveInfinity) is { } byRemarkable
                        && byRemarkable.Evaled != MathS.NaN)
                        return byRemarkable;
                }
                finally { secondRemarkableRereads--; }
            }

            var substitutionResult = LimitSolvers.SolveBySubstitution(expr, x);
            if (substitutionResult is { }) return substitutionResult;

            var logarithmResult = LimitSolvers.SolveAsLogarithm(expr, x);
            if (logarithmResult is { }) return logarithmResult;

            var polynomialResult = LimitSolvers.SolveAsPolynomial(expr, x);
            if (polynomialResult is { }) return polynomialResult;

            var polynomialDivisionResult = LimitSolvers.SolvePolynomialDivision(expr, x);
            if (polynomialDivisionResult is { }) return polynomialDivisionResult;

            var logarithmDivisionResult = LimitSolvers.SolveAsLogarithmDivision(expr, x);
            if (logarithmDivisionResult is { }) return logarithmDivisionResult;

            // Last, because its cost is another walk of the machinery over an expression no
            // smaller than this one -- unlike the rule above, whose sub-limits are subtrees. The
            // readers before both of them settle the expression where it stands.
            var boundedResult = LimitSolvers.SolveAsBoundedTimesVanishing(expr, x);
            if (boundedResult is { }) return boundedResult;

            // After it, as its other shapes: a part bounded away from 0, or a bounded term.
            var boundedPartResult = LimitSolvers.SolveWithABoundedPart(expr, x);
            if (boundedPartResult is { }) return boundedPartResult;

            // After the rule above and not before it. This one answers NaN, which is the claim
            // that there is no limit, and the squeeze theorem is precisely the case where a
            // factor with no limit of its own still leaves the product with one. Asked first it
            // would settle sin(x) / x as (no limit) / (+oo) before the theorem was reached.
            var oscillationResult = LimitSolvers.SolveAsOscillationWithoutLimit(expr, x);
            if (oscillationResult is { }) return oscillationResult;

            // After both rules above, which settle the products they read without asking for
            // another limit; this one asks for the limit of a second product.
            var stepResult = LimitSolvers.SolveAsAStepOfAnUnboundedArgument(expr, x);
            if (stepResult is { }) return stepResult;

            // A product the simplification gathered into one power, as x^a / x into x^(a - 1), is that power's limit, which
            // is read by its own override and not here: left undecided, its factors were taken one at a time.
            // https://github.com/asc-community/AngouriMath/issues/3061
            var isAGatheredProduct = written is Mulf or Divf && expr is Powf;
            if (isAGatheredProduct && expr.Vars.Any(variable => variable != x)
                && expr.ComputeLimitDivideEtImpera(x, Real.PositiveInfinity, ApproachFrom.Left) is { } ofThePower
                && ofThePower.Evaled != MathS.NaN)
                return ofThePower;

            // Last: a product of powers with a symbol in them, which nothing above gathers.
            return LimitSolvers.SolveByTheLogarithmOfAProductOfPowers(expr, x, isAGatheredProduct);
        }

        /// <summary>
        /// <paramref name="expr"/> with each <c>floor</c>, <c>ceil</c>, <c>round</c> and <c>sgn</c> of
        /// <paramref name="x"/> whose limit from <paramref name="side"/> is a whole number put
        /// in as that number, the sign only where its argument is real. Each takes only whole values, so where it has a limit it takes
        /// that value on the whole of some interval on that side: the substitution is exact
        /// there, and not an approximation. Without it, <c>floor(x) ^ x</c> at 0+ was read as
        /// the form 0^0 and answered 1 through <c>e ^ (x ln(floor(x)))</c>, where on (0, 1) it
        /// is 0 to a positive power, which is 0. Asked for a one-sided limit, and for a limit at
        /// an infinity, which is approached from one side only.
        /// </summary>
        private static Entity? WithStepsAtTheirLimits(Entity expr, Variable x, Entity dest, ApproachFrom side)
            => WithStepsPutIn(expr, x, dest, side, readingQuotients: false) is (var stepped, false)
               && !HasAnUndecidedStepThatMayBeZeroUnderAPower(stepped, x, dest, side) ? stepped : null;

        /// <summary>
        /// Whether, in a limit taken below the outermost one, a step left in undecided is in the base of a power: as a
        /// factor of it that may be 0 beside the point, or anywhere in it with an argument whose limit is not found.
        /// Its value there is what the power is: floor(u)^(1/x) is 0 where floor(u) is 0 and tends to 1 where it is 1,
        /// and read with the step left in it is the form 0^0, which the rules answer 1. Below the outermost limit a step's
        /// argument is not asked whole (see <see cref="WholeLimitOfAStep"/>), so such a limit is not answered there, and
        /// the outermost limit, which does ask it, puts the step in: floor(sqrt(x^2 + x) - x)^(1/x) + 1 at +oo was 2, from
        /// the sum's terms taken one at a time, where it is 0 + 1. At the outermost limit nothing is withheld: what is
        /// still undecided there may be decided by the rest, as 0 * floor(u)^x is 0 whichever value the step takes.
        /// https://github.com/asc-community/AngouriMath/issues/2849
        /// </summary>
        private static bool HasAnUndecidedStepThatMayBeZeroUnderAPower(Entity stepped, Variable x, Entity dest, ApproachFrom side)
        {
            if (Entity.limitsBeingTaken <= 1 || !stepped.Nodes.Any(static node => node is Floorf or Ceilf or Roundf or Signumf))
                return false;
            return stepped.Nodes.Any(node => node is Powf(var @base, _) && @base.ContainsNode(x)
                && (Mulf.LinearChildren(@base).Any(factor => factor is Floorf or Ceilf or Roundf or Signumf
                                                             && factor.ContainsNode(x) && StepMayBeZeroNear(factor, x, dest, side))
                    || @base.Nodes.Any(inner => inner is Floorf or Ceilf or Roundf or Signumf && inner.ContainsNode(x)
                                                && ((IUnaryNode)inner).NodeChild.ComputeLimitDivideEtImpera(x, dest, side) is null)));
        }

        /// <summary>
        /// Whether a step may be 0 beside the point: its argument's limit is not decided, or lies in the band where the
        /// step is 0 on one side of it or the other. ceil(ln(x + 1) / ln(x)) at +oo is 1 or 2, whichever side its
        /// argument arrives at 1 from, and is not 0 on either.
        /// </summary>
        private static bool StepMayBeZeroNear(Entity step, Variable x, Entity dest, ApproachFrom side)
        {
            var (argument, low, high) = step switch
            {
                Floorf(var a) => (a, 0m, 1m),
                Ceilf(var a) => (a, -1m, 0m),
                Roundf(var a) => (a, -0.5m, 0.5m),
                Signumf(var a) => (a, 0m, 0m),
                _ => (step, 0m, 0m)
            };
            if (argument.ComputeLimitDivideEtImpera(x, dest, side) is not { } limit || limit.Evaled is not Real { IsNaN: false } value)
                return true;
            if (!value.IsFinite)
                return false;
            return value.EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromDecimal(low)) >= 0
                   && value.EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromDecimal(high)) <= 0;
        }

        /// <summary>
        /// The limit of a step from its argument's limit asked whole, where the descent does not find that, and once: the
        /// descent reads the argument term by term, and sqrt(x^2 + x) - x at +oo is +oo - +oo there, which the whole limit
        /// settles as 1/2, so floor(sqrt(x^2 + x) - x) is 0. Left in, floor(sqrt(x^2 + x) - x)^(1/x) was read as 0^0 and
        /// was 1, where it is 0. At a jump the side the argument arrives from decides it, as in the descent.
        /// https://github.com/asc-community/AngouriMath/issues/2849
        /// </summary>
        private static Entity? WholeLimitOfAStep(Entity step, Variable x, Entity dest, ApproachFrom side)
        {
            // Only where the argument's own limit is what the descent missed: where it has one, the side it arrives from
            // is what is undecided, and asking again costs a second decline. And only for the limit asked, not for the
            // limits taken on the way: asked at every one, (round(x / (x + sin(x))))^x + 1 at +oo took over 20 s to decline,
            // where it took 5.
            if (Entity.limitsBeingTaken > 1)
                return null;
            var argument = step switch { Floorf(var a) => a, Ceilf(var a) => a, Roundf(var a) => a + Rational.Create(1, 2), Signumf(var a) => a, _ => null };
            if (askingAStepWhole || side is ApproachFrom.BothSides || argument is null
                || ((IUnaryNode)step).NodeChild.ComputeLimitDivideEtImpera(x, dest, side) is not null)
                return null;
            askingAStepWhole = true;
            try
            {
                if (ComputeLimit(argument, x, dest, side) is not { } limit || limit.Evaled is not Real { IsFinite: true, IsNaN: false } value)
                    return null;
                var isWhole = value is Integer || value.EDecimal.CompareTo(value.EDecimal.Floor()) == 0;
                if (step is Signumf)
                    return !value.IsZero ? (value.IsNegative ? -1 : 1)
                        : SignNear(argument, x, dest, side) is { } sign and not 0 ? sign : null;
                if (!isWhole)
                    return step is Ceilf ? new Ceilf(value).Evaled : new Floorf(value).Evaled;
                if (value.Evaled is not Integer jump || SignNear(argument - jump, x, dest, side) is not { } arrivesFrom || arrivesFrom == 0)
                    return null;
                return step is Ceilf ? (arrivesFrom > 0 ? jump + 1 : jump) : (arrivesFrom > 0 ? jump : jump - 1);
            }
            finally { askingAStepWhole = false; }
        }
        [System.ThreadStatic] private static bool askingAStepWhole;

        /// <summary>
        /// <paramref name="expr"/> with each base of a power and each divisor that is 0 once its terms cancel written as
        /// the 0 it is beside the point. Read as written, the base is approached as though it were not 0: (x - x)^(-1/x)
        /// at +oo, which is 0^(-1/x) and has no value for any x > 0, was +oo, and ((x + 1)^2 - x^2 - 2 x - 1)^(x^2) at
        /// 0, which is 0^(x^2) and is 0, was 1. Written as 0, they are read as 0^(-1/x) and 0^(x^2) are.
        /// https://github.com/asc-community/AngouriMath/issues/2985
        /// </summary>
        private static Entity WithCancellingPartsAsZero(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (!expr.Nodes.Any(static node => node is Powf or Divf) || !expr.Nodes.Any(static node => node is Sumf or Minusf))
                return expr;
            return expr.Replace(node => node switch
            {
                Powf(var @base, var exponent) when @base.ContainsNode(x) && Zeroed(@base) is var zeroed && !ReferenceEquals(zeroed, @base)
                    => new Powf(zeroed, exponent),
                Divf(var dividend, var divisor) when divisor.ContainsNode(x) && Zeroed(divisor) is var zeroed && !ReferenceEquals(zeroed, divisor)
                    => new Divf(dividend, zeroed),
                _ => node
            });

            Entity Zeroed(Entity reading)
                => reading.Nodes.Any(static node => node is Sumf or Minusf)
                    ? reading.Replace(node => node is Sumf or Minusf && node.ContainsNode(x) && CancelsToZero(node, x, dest, side) ? Integer.Zero : node)
                    : reading;
        }

        /// <summary>
        /// Whether <paramref name="expr"/>, its cancelling parts written as 0, has a constant part with no value, or divides
        /// by a constant 0, through the nodes <see cref="HasANaNConstantPart"/> reads: (1/x^2) / abs(0) has no value for
        /// any x. https://github.com/asc-community/AngouriMath/issues/2985
        /// </summary>
        private static bool HasNoValueOnceZeroed(Entity expr, Variable x)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled.IsNaN;
            if (expr is Providedf(var underTheCondition, _))
                return HasNoValueOnceZeroed(underTheCondition, x);
            if (expr is Divf(_, var divisor) && !divisor.ContainsNode(x) && divisor.Evaled is Complex { IsZero: true })
                return true;
            if (expr is not (Sumf or Minusf or Mulf or Divf or Powf or Logf or TrigonometricFunction
                    or Absf or Signumf or Floorf or Ceilf or Roundf or Factorialf))
                return false;
            foreach (var child in expr.DirectChildren)
                if (HasNoValueOnceZeroed(child, x))
                    return true;
            return false;
        }

        /// <summary>
        /// Whether the sum <paramref name="reading"/> is 0 beside <paramref name="dest"/> once its terms cancel: x + 1 - 1 - x,
        /// 1/x - 1/x, e^x e^(-x) - 1. InnerSimplified does not cancel these. The sum is first evaluated at two points on
        /// each side approached, so that one with a value there is neither expanded nor simplified; one that is 0 at all
        /// of them is expanded, and where that leaves something, as x / x - 1, simplified. A 0 under a condition counts
        /// where the condition holds on the way in.
        /// https://github.com/asc-community/AngouriMath/issues/2985
        /// </summary>
        private static bool CancelsToZero(Entity reading, Variable x, Entity dest, ApproachFrom side)
        {
            if (dest.Evaled is not Real { IsNaN: false } point)
                return false;
            var sides = point.IsFinite
                ? side is ApproachFrom.BothSides ? new[] { ApproachFrom.Left, ApproachFrom.Right } : new[] { side }
                : new[] { ApproachFrom.Left };
            foreach (var approach in sides)
            {
                var sign = point.IsFinite ? (approach is ApproachFrom.Left ? -1 : 1) : (point.IsNegative ? -1 : 1);
                // Toward an infinity the points are where an exponential still evaluates: e^x e^(-x) - 1 at 10^6 is
                // left as written.
                if (!IsNearlyZero(point.IsFinite ? point + Rational.Create(sign, 1_000_000) : Integer.Create(sign * 100))
                    || !IsNearlyZero(point.IsFinite ? point + Rational.Create(sign, 1_000_000_000) : Integer.Create(sign * 1000)))
                    return false;
            }
            return IsZeroThere(reading.Expand()) || IsZeroThere(reading.Simplify());

            bool IsNearlyZero(Entity at)
                => reading.Substitute(x, at).Evaled is Complex { IsNaN: false, IsFinite: true } c
                   && c.RealPart.EDecimal.Abs().CompareTo(NearlyZero) < 0
                   && c.ImaginaryPart.EDecimal.Abs().CompareTo(NearlyZero) < 0;

            bool IsZeroThere(Entity value)
                => value switch
                {
                    Providedf(var under, var condition) => under.Evaled is Complex { IsZero: true }
                        && sides.All(approach => HoldsNearReadingParts(condition, x, dest, approach) is true),
                    _ => value.Evaled is Complex { IsZero: true }
                };
        }
        [ConstantField] private static readonly PeterO.Numbers.EDecimal NearlyZero = PeterO.Numbers.EDecimal.FromString("1E-20");

        /// <summary>
        /// <paramref name="expr"/> with its steps put in as in <see cref="WithStepsAtTheirLimits"/>, and whether that
        /// leaves it without a value on the whole of an interval on <paramref name="side"/> where the expression read
        /// bare does not already say so. With <paramref name="readingQuotients"/>, a quotient by what is then 0 there,
        /// and 0 to a power that stays positive raised to one that does not, are read as leaving it without one too.
        /// </summary>
        private static (Entity Stepped, bool LeavesNoValue) WithStepsPutIn(Entity expr, Variable x, Entity dest, ApproachFrom side, bool readingQuotients)
        {
            if (!expr.Nodes.Any(node => node is Floorf or Ceilf or Roundf or Signumf))
                return (expr, false);
            var aZeroPutIn = false;
            var stepped = expr.Replace(node =>
            {
                // The sign of a real number is a step, and that of a complex one, z/abs(z), moves with it: sgn(1 + i/x) tends
                // to 1 and is not 1, and its power to x tends to e^i. A sign that is the whole expression is its limit still.
                // https://github.com/asc-community/AngouriMath/issues/3204
                if (node is Floorf or Ceilf or Roundf or Signumf
                    && node.ContainsNode(x)
                    && (node is not Signumf(var signed) || ReferenceEquals(node, expr) || MathS.Settings.Codomain.Value is Core.Domain.Real
                        || HoldsNear(Functions.TreeAnalyzer.WhereReal(signed, x), x, dest, side) is true || Entity.IsRealNear(signed, x, dest, side))
                    && (node.ComputeLimitDivideEtImpera(x, dest, side) ?? WholeLimitOfAStep(node, x, dest, side)) is { } limit
                    && limit.Evaled is Integer whole)
                {
                    aZeroPutIn |= whole.IsZero;
                    return whole;
                }
                return node;
            });
            // Where a value put in leaves the expression without a value on the whole of that interval, as 0 to a
            // power that is not positive, or a constant that is NaN, as 0^0 and 1/0, the limit is not answered:
            // 0^(-x) reads as 0 provided -x > 0, whose condition the limit drops, and floor(1/x)^(-x) at +oo was 0,
            // where it has no value past x = 1. Nor is the expression read bare, which is the 0^0 the substitution
            // is there to avoid: floor(x)^(-x) at 0+ was 0, and read bare it is 1.
            // https://github.com/asc-community/AngouriMath/issues/2849
            if (ReferenceEquals(stepped, expr))
                return (stepped, false);
            if (LeavesNoValue(stepped, readingQuotients) && !LeavesNoValue(expr, readingQuotients))
                return (stepped, true);
            // A step whose limit is not decided stays in, and where another was put in as 0 it may be 0 there too: then
            // 0 / floor(u) is read as 0, where it has no value if floor(u) is 0 on the way in. floor(e^x / (e^x + 1)) /
            // floor(x / sqrt(x^2 + 1))^2 at +oo is 0 / 0^2 for x > 0, and with only its dividend put in it was 0. So where
            // a 0 in place of each step left leaves no value, the stepped form is not read either.
            // https://github.com/asc-community/AngouriMath/issues/2849
            // A step whose argument tends to a number its value cannot be 0 beside is not: ceil(ln(x + 1) / ln(x)) at +oo
            // is 1 or 2 there, whichever side its argument arrives at 1 from.
            if (aZeroPutIn && stepped.Nodes.Any(node => node is Floorf or Ceilf or Roundf or Signumf && node.ContainsNode(x)))
            {
                var withZeros = stepped.Replace(node => node is Floorf or Ceilf or Roundf or Signumf && node.ContainsNode(x) && StepMayBeZeroNear(node, x, dest, side)
                    ? Integer.Zero : node);
                if (LeavesNoValue(withZeros, readingQuotients: true) && !LeavesNoValue(stepped, readingQuotients: true))
                    return (stepped, true);
            }
            // A product with a factor put in as 0 is 0 where the expression has a value: floor(x / (x + 1)) * x at +oo is
            // 0 * x, which is 0, and read on as a product of limits it is 0 * oo.
            return (stepped.Replace(node => node is Mulf(var left, var right)
                                            && (left is Integer { IsZero: true } || right is Integer { IsZero: true })
                                            && !(left.Evaled is Complex { IsNaN: true } || right.Evaled is Complex { IsNaN: true })
                                        ? Integer.Zero : node), false);

            bool LeavesNoValue(Entity reading, bool readingQuotients)
                => reading.Nodes.Any(node =>
                    node.ContainsNode(x)
                        ? node is Powf(var @base, var exponent)
                          && (@base.ContainsNode(x)
                              ? readingQuotients && IsZeroThere(@base) || CancelsToZero(@base)
                              : @base.Evaled is Complex { IsZero: true })
                          && SignNear(exponent, x, dest, side) is not 1
                          || node is Divf(_, var divisor) && divisor.ContainsNode(x) && (readingQuotients && IsZeroThere(divisor) || CancelsToZero(divisor))
                        : node.Evaled is Complex { IsNaN: true });

            // 0 on the whole of the interval: 0 to a power that stays positive there, or a product with such a factor.
            bool IsZeroThere(Entity reading)
                => reading switch
                {
                    Powf(var @base, var exponent) => !@base.ContainsNode(x) && @base.Evaled is Complex { IsZero: true }
                                                     && SignNear(exponent, x, dest, side) is 1,
                    Mulf(var left, var right) => IsZeroThere(left) || IsZeroThere(right),
                    _ => reading.ContainsNode(x) ? CancelsToZero(reading) : reading.Evaled is Complex { IsZero: true }
                };

            // 0 once its terms cancel, as the steps put in can leave it: frac(x + 1) - x, written (x + 1) - floor(x + 1) - x,
            // is x + 1 - 1 - x at 0+, and raised to -x it has no value there, where it was +oo. So was
            // (1/x + floor(1/x) - 1/x)^(-1/x) at +oo. The readings above take only a constant 0, and InnerSimplified does
            // not cancel these. The expansion cancels most of them; what it leaves, as x / x - 1 from (x + floor(x)) / x - 1,
            // is simplified, only where its value is 0 at two points on the way in, so that a sum with a value is not
            // simplified at all. Where it is 0 only under a condition, the reading has no other value there, so it is 0
            // or has none, and either way the power and the quotient have none. Each sum is read where it stands, since the
            // expansion does not reach into a function: abs((x + 1) - floor(x + 1) - x)^(1/ln(x)) at 0+ was +oo.
            // https://github.com/asc-community/AngouriMath/issues/2849
            bool CancelsToZero(Entity reading)
                => reading.Nodes.Any(static node => node is Sumf or Minusf)
                   && reading.Replace(node => node is Sumf or Minusf && node.ContainsNode(x)
                                              && (IsZero(node.Expand()) || IsZeroOnTheWayIn(node) && IsZero(node.Simplify()))
                                              ? Integer.Zero : node)
                       .Evaled is Complex { IsZero: true };

            static bool IsZero(Entity reading)
                => (reading is Providedf(var value, _) ? value : reading).Evaled is Complex { IsZero: true };

            bool IsZeroOnTheWayIn(Entity reading)
            {
                var sign = dest.Evaled switch
                {
                    Real { IsFinite: false, IsNegative: true } => -1,
                    Real { IsFinite: false } => 1,
                    _ => side is ApproachFrom.Left ? -1 : 1
                };
                return dest.Evaled is Real { IsNaN: false } point
                       && ValueAt(point.IsFinite ? point + Rational.Create(sign, 1_000_000) : Integer.Create(sign * 1_000_000))
                       && ValueAt(point.IsFinite ? point + Rational.Create(sign, 1_000_000_000) : Integer.Create(sign * 1_000_000_000L));
                bool ValueAt(Entity at) => reading.Substitute(x, at).Evaled is Complex { IsZero: true };
            }
        }

        /// <summary>
        /// The limit where the two one-sided limits agree, asked of each side through the
        /// whole of <see cref="ComputeLimit"/>, or <see langword="null"/> where either side
        /// has no answer, the two differ, or the reading is not of real-valued functions.
        /// </summary>
        /// <remarks>
        /// A two-sided limit is the two one-sided ones agreeing, and the branch that compares
        /// them compares two <c>ComputeLimitDivideEtImpera</c> results -- the bare descent --
        /// where a caller who names a side gets that descent *and* everything behind it:
        /// <see cref="SolveAsIndeterminatePower"/>, l'Hopital's rule, and the substitution
        /// that moves a finite destination out to infinity.
        /// <para/>
        /// **Only for real-valued functions, or under a real codomain.** Over the complex numbers
        /// the two-sided limit is the limit from every direction, which two agreeing real sides do
        /// not establish, so a finite agreement there leaves the limit undecided, neither a value
        /// nor NaN: `x^x` at 0 is 1 from each side and is left unevaluated. Under
        /// <see cref="AngouriMath.Core.Domain.Real"/> a side through values the function does not
        /// take in the reals has no limit, so `x^x` at 0 is not promoted there either.
        /// <para/>
        /// Asked only where the answer would otherwise be NaN, so nothing that already answers
        /// pays for it, and it can only ever turn a refusal into an answer.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/719">#719</a>,
        /// <a href="https://github.com/asc-community/AngouriMath/issues/596">#596</a>
        /// </remarks>
        private static Entity? WhereBothSidesAgree(Entity expr, Variable x, Entity dest, out bool aSideIsUndecided)
        {
            // Set where no answer came because a side has none yet, rather than because a side
            // does not exist or the two differ. Neither side is then known to be NaN, so neither
            // is the limit: floor(1/x) / floor(2/x) at 0 is 1/2 from each side, the one-sided
            // paths do not decide it, and a NaN here would say there is no limit.
            aSideIsUndecided = false;
            if (bothSidesDepth >= MaxBothSidesDepth)
                return null;
            // Agreement is promoted to the limit only for real-valued functions. Off them the sides
            // are still asked, but only for whether one of them is undecided: a NaN is no answer where
            // a side has none yet. (abs(a + x) - abs(a)) / x at 0, with a free to be complex, stops at
            // 0 / 0 from each side, has a value beside the point, and was NaN where it is sgn(a) for
            // every real a other than 0.
            // https://github.com/asc-community/AngouriMath/issues/2667
            var promoting = MathS.Settings.Codomain.Value is AngouriMath.Core.Domain.Real || IsRealOnBothSides(expr, x, dest);
            bothSidesDepth++;
            try
            {
                var fromLeft = Decided(ComputeLimit(expr, x, dest, ApproachFrom.Left), ApproachFrom.Left);
                if (fromLeft?.Evaled == MathS.NaN)
                    return null;
                // A side that does not exist settles the question whatever the other side does,
                // so the right is still asked when the left is undecided.
                var fromRight = Decided(ComputeLimit(expr, x, dest, ApproachFrom.Right), ApproachFrom.Right);
                if (fromRight?.Evaled == MathS.NaN)
                    return null;
                if (fromLeft is null || fromRight is null)
                {
                    aSideIsUndecided = true;
                    return null;
                }
                if (SidesAgree(fromLeft, fromRight) is not { } agree)
                {
                    aSideIsUndecided = true;
                    return null;
                }
                // Off the real functions, sides that agree on a finite value are not a two-sided limit: over the
                // complex numbers that is the limit from every direction, which two real sides do not establish
                // (https://github.com/asc-community/AngouriMath/issues/720, recorded in
                // https://github.com/asc-community/AngouriMath/issues/1019). Nor is the limit absent, so it is left
                // undecided: x Ci(x) at 0 is 0 from each side, and x ln(x) and x^x are 0 and 1, and each was NaN.
                // https://github.com/asc-community/AngouriMath/issues/2804
                // So are sides that agree on an infinity: sqrt(1 / (-x^2)) at 0 is +ooi from each side, and was NaN.
                // https://github.com/asc-community/AngouriMath/issues/2807
                // Nor is it absent where the value they agree on has a symbol in it: (1 + a sin(x))^(1/x) at 0 is e^a from
                // each side. https://github.com/asc-community/AngouriMath/issues/3063
                // And so are sides that agree on a value with a symbol in it, or agree for some values of the symbols.
                // https://github.com/asc-community/AngouriMath/issues/3067
                if (!promoting && agree && fromLeft.Evaled is not Complex { IsNaN: true }
                    || !agree && AgreeForSomeParameters(fromLeft, fromRight))
                {
                    aSideIsUndecided = true;
                    return null;
                }
                return promoting && agree ? fromLeft : null;
            }
            finally { bothSidesDepth--; }

            // An indeterminate form a side's own limit could not read is NaN inside the machinery,
            // where it stops the search, and withheld at the outermost call, where it is not an
            // answer. One with an infinity in it, such as 0 * oo or oo / oo, is a product or
            // a quotient of parts whose rates were never compared, so that side is undecided rather
            // than absent. So is one of finite parts where the expression takes real values on that
            // side: erf(abs(x)) / x^4 at 0 stops at 0 / 0 from each side, is +oo from each, and was
            // NaN. One of finite parts stays a side without a limit where the expression has no real
            // value beside the point: 0 / 0 for (x - x) / (x - x), which has no value anywhere, and
            // ln(-2) / 0 for ln(-2) / ln(x) at 1, whose values there are not real and whose sides
            // are infinities in different directions.
            // Off the real functions a form with an infinity in it is undecided as it is on them, and of the forms of
            // finite parts only 0 / 0 itself, where the expression has a value beside the point with its other symbols
            // read as a number: (x - x) / (x - x) has none, and its NaN stands. So is a 0^0 anywhere in it: sin(x^x) at 0
            // from the left stops at sin(0^0), and tends to sin(1), so the two-sided limit, NaN, is not settled.
            // https://github.com/asc-community/AngouriMath/issues/2804
            // An infinity off the real line is one too, as +oo - +ooi in sqrt(+oo - +ooi), where sqrt(1 / ((1 + i) x^2))
            // stops from each side, and so off the real functions is a pole, as arctan(i) in sqrt(arctan(i)), where
            // sqrt(arctan(i - i x^2)) stops: the side tends to an infinity there, and the two-sided limit was NaN. On them a
            // pole is undecided where the values beside it are real, however large: cos(cot(i x)) stops at cos(1 / 0), and is
            // cosh(coth(x)), +oo from each side, too large at 10^-6 for a finite reading. cot((1 + i) x) stops at 1 / 0 too,
            // and its values beside 0 are not real; its sides are infinities in two directions, and its NaN stands.
            // https://github.com/asc-community/AngouriMath/issues/2807
            // So is x arcsin(-Ei(x)) at 0, which stops at 0 (pi/2 - ooi) from each side and tends to 0 from each.
            // https://github.com/asc-community/AngouriMath/issues/2762
            // On the real functions an expression with another symbol in it has no value to read until the symbol has one:
            // abs(a x) / x^2 at 0 stops at abs(0) / 0 from each side, and is +oo from each for every real a other than 0. Its
            // side is undecided too, unless the values say the sides differ, as those of abs(a x) / x do.
            // https://github.com/asc-community/AngouriMath/issues/3093
            Entity? Decided(Entity? limit, ApproachFrom side)
                => limit is { } && IsAnIndeterminateForm(limit)
                   && (limit.Nodes.Any(static node => node is Complex { IsFinite: false, IsNaN: false })
                       // Nor are there values beside the point to read of an integral that does not close.
                       // https://github.com/asc-community/AngouriMath/issues/3202
                       || limit.Nodes.Any(IsZeroOverZero) && expr.Nodes.Any(node => node is Integralf && node.ContainsNode(x))
                       || (promoting
                           ? IsRealBeside(expr, x, dest, side)
                             || expr.Vars.Any(symbol => symbol != x) && HasAValueBeside(expr, x, dest, side) && !SidesDifferByValue(expr, x, dest)
                             || limit.Nodes.Any(IsAPole) && IsRealBeside(expr, x, dest, side, orAnInfinity: true)
                             || limit.Nodes.Any(IsZeroOverZero) && HasAValueBeside(expr, x, dest, side) && !SidesDifferByValue(expr, x, dest, orWithoutSymbols: true)
                           : limit.Nodes.Any(IsZeroOverZero)
                             && HasAValueBeside(expr, x, dest, side) && !SidesDifferByValue(expr, x, dest)
                             || limit.Nodes.Any(IsAPole)
                             || limit.Nodes.Any(IsAPoleOfASymbol) && !SidesDifferByValue(expr, x, dest)))
                    ? null : limit;

            // Read as a real function because a constant off the real line counts as the same on each side, one can stop at 0 / 0
            // with values beside the point that are not real: (sgn(1 + i x) - 1) / x at 0 is i from each side.
            // https://github.com/asc-community/AngouriMath/issues/3204
            static bool IsZeroOverZero(Entity node)
                => node is Divf(var above, var below) && above.Evaled is Complex { IsZero: true } && below.Evaled is Complex { IsZero: true }
                   || node is Powf(var @base, var exponent) && @base.Evaled is Complex { IsZero: true } && exponent.Evaled is Complex { IsZero: true };

            // a / 0, a pole wherever a is not 0: a / (1 - cos(x)) at 0 stops there from each side. Both sides of it are left
            // unevaluated asked alone, and the two-sided limit was NaN. That of (x + a) / sin(x) stops there too and has
            // sides of opposite sign, which the values say.
            // https://github.com/asc-community/AngouriMath/issues/3119
            static bool IsAPoleOfASymbol(Entity node)
                => node is Divf(var above, var below) && above.Evaled is not Complex && above.Vars.Any() && below.Evaled is Complex { IsZero: true };

            // A function, or a quotient, of finite arguments at which it has no finite value: 1 / 0, arctan(i), cot(0). The
            // side tends to an infinity there, in a direction the form does not say. Not 0 / 0 or 0^0, read above.
            static bool IsAPole(Entity node)
                => node.DirectChildren.Count > 0
                   && node.DirectChildren.All(static child => child.Evaled is Complex { IsFinite: true, IsNaN: false })
                   && node.Evaled is not Complex { IsFinite: true, IsNaN: false }
                   && !(node is Divf(var above, _) && above.Evaled is Complex { IsZero: true })
                   && !(node is Powf(var @base, _) && @base.Evaled is Complex { IsZero: true });
        }

        /// <summary>
        /// Whether <paramref name="expr"/> has a finite value, real or not, at two points on <paramref name="side"/>
        /// of a finite <paramref name="dest"/>, 10^-6 and 10^-9 away, with every other symbol read as one generic
        /// number, of which a small and a larger are tried: e^(x^a / sin(x)) at 0 is past the reach of the evaluation
        /// for a = 0.37 and tends to 1 for a = 4.7. A witness only: a side it finds a value on is left undecided, never
        /// answered.
        /// https://github.com/asc-community/AngouriMath/issues/2667
        /// https://github.com/asc-community/AngouriMath/issues/3211
        /// </summary>
        private static bool HasAValueBeside(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (side is ApproachFrom.BothSides || dest.Evaled is Number { IsFinite: false })
                return false;
            var sign = side is ApproachFrom.Left ? -1 : 1;
            var symbols = expr.Vars.Concat(dest.Vars).Where(v => v != x).Distinct().ToList();
            return HasOneWith(Rational.Create(3719, 10000)) || symbols.Count > 0 && HasOneWith(Rational.Create(47119, 10000));

            bool HasOneWith(Rational generic)
            {
                var (reading, at) = (expr, dest);
                foreach (var other in symbols)
                    (reading, at) = (reading.Substitute(other, generic), at.Substitute(other, generic));
                return at.Evaled is Complex { IsFinite: true } point
                       && ValueAt(Rational.Create(sign, 1_000_000)) && ValueAt(Rational.Create(sign, 1_000_000_000));
                bool ValueAt(Rational offset)
                    => reading.Substitute(x, point + offset).Evaled is Complex { IsFinite: true, IsNaN: false };
            }
        }

        /// <summary>
        /// Whether <paramref name="expr"/> has a finite real value at two points on
        /// <paramref name="side"/> of a finite real <paramref name="dest"/>, 10^-6 and 10^-9 away.
        /// A witness that the expression is defined and real there, not a proof of it near
        /// every point; a side it finds real is only ever left undecided, never answered.
        /// With <paramref name="orAnInfinity"/>, for a side that stops at a pole, the points are 10^-3 and
        /// 10^-4 away, nearer the reach of the evaluation, a real value past it counts too, and so does one
        /// whose imaginary part is below 10^-20 of its real part, as the decimal pi / 2 leaves in
        /// cos(tan(pi/2 + i x)), which is cosh(coth(x)), about 10^434 at 10^-3 and past the reach at 10^-6.
        /// https://github.com/asc-community/AngouriMath/issues/2807
        /// </summary>
        private static bool IsRealBeside(Entity expr, Variable x, Entity dest, ApproachFrom side, bool orAnInfinity = false)
        {
            if (dest.Evaled is not Real { IsFinite: true } at || side is ApproachFrom.BothSides)
                return false;
            var sign = side is ApproachFrom.Left ? -1 : 1;
            return orAnInfinity
                ? RealAt(Rational.Create(sign, 1_000)) && RealAt(Rational.Create(sign, 10_000))
                : RealAt(Rational.Create(sign, 1_000_000)) && RealAt(Rational.Create(sign, 1_000_000_000));
            bool RealAt(Rational offset)
                => ValueAtADecimal(expr, x, (Real)(at + offset)) switch
                {
                    Real { IsNaN: false } value => orAnInfinity || value.IsFinite,
                    Complex { IsNaN: false } value => orAnInfinity && value.ImaginaryPart.IsFinite
                        && (!value.RealPart.IsFinite
                            || value.ImaginaryPart.EDecimal.Abs().CompareTo(value.RealPart.EDecimal.Abs().Multiply(PeterO.Numbers.EDecimal.FromString("1E-20"))) <= 0),
                    _ => false
                };
        }

        /// <summary>
        /// Whether <paramref name="expr"/> has a finite value that is not real at two points on <paramref name="side"/>
        /// of a finite real <paramref name="dest"/>, 10^-6 and 10^-9 away. A witness, as <see cref="IsRealBeside"/> is.
        /// https://github.com/asc-community/AngouriMath/issues/2697
        /// </summary>
        private static bool IsNotRealBeside(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (dest.Evaled is not Real { IsFinite: true } at || side is ApproachFrom.BothSides)
                return false;
            var sign = side is ApproachFrom.Left ? -1 : 1;
            return NotRealAt(Rational.Create(sign, 1_000_000)) && NotRealAt(Rational.Create(sign, 1_000_000_000));
            bool NotRealAt(Rational offset)
                => ValueAtADecimal(expr, x, (Real)(at + offset)) is { IsFinite: true } and not Real;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is real on both sides of a real <paramref name="dest"/>,
        /// close enough to it, but for its constants, decided structurally: every power to an exponent that is not whole,
        /// and every logarithm, has a base and an argument positive on both sides, by
        /// <see cref="SignNear"/>. Where it is, its one-sided limits are limits of values it takes on
        /// either side, and their agreeing is the two-sided limit under any codomain. <c>x^x</c>
        /// is not, its base being negative on the left, and stays without one; <c>(x^2)^x</c> is,
        /// and was NaN at 0 where each side is 1. Anything else unlisted is not real, which costs
        /// coverage and never correctness.
        /// </summary>
        internal static bool IsRealOnBothSides(Entity expr, Variable x, Entity dest)
        {
            if (dest.Evaled is not Real { IsFinite: true })
                return false;
            return RealThere(expr);
            bool RealThere(Entity node)
            {
                // A constant is the same number on both sides, so a complex one does not make
                // them differ: pi^2 / log(x, -2), which is pi^2 ln(x) / ln(-2), is 0 from each
                // side of 1 and was NaN. What a side could differ in is a part that depends on x,
                // and those are read below as before.
                if (!node.ContainsNode(x))
                    return node.Evaled is Complex { IsFinite: true };
                return node switch
                {
                    Variable variable => variable == x,
                    Sumf(var augend, var addend) => RealThere(augend) && RealThere(addend),
                    Minusf(var minuend, var subtrahend) => RealThere(minuend) && RealThere(subtrahend),
                    Mulf(var multiplier, var multiplicand) => RealThere(multiplier) && RealThere(multiplicand),
                    Divf(var dividend, var divisor) => RealThere(dividend) && RealThere(divisor),
                    Powf(var @base, Integer) => RealThere(@base),
                    Powf(var @base, var exponent) => RealThere(@base) && RealThere(exponent)
                                                     && (NotNegativeThere(@base) || PositiveOnBothSides(@base)),
                    Logf(var @base, var antilogarithm) => RealThere(@base) && RealThere(antilogarithm)
                                                          && PositiveOnBothSides(@base) && PositiveOnBothSides(antilogarithm),
                    // An absolute value is real whatever it is of, and a sine, a cosine and an
                    // arctangent of a real argument are real. An arcsine and an arccosine are real
                    // on [-1, 1], so near the point only where their argument is inside it there.
                    // 1/abs(x)^3 at 0 and sin(arcsin(x)) * (c + 2/x) were NaN for want of these,
                    // where each side agrees with the other.
                    Absf => true,
                    Sinf(var argument) => RealThere(argument),
                    Cosf(var argument) => RealThere(argument),
                    Arctanf(var argument) => RealThere(argument),
                    Arcsinf(var argument) => RealThere(argument) && StrictlyInsideTheUnitInterval(argument),
                    Arccosf(var argument) => RealThere(argument) && StrictlyInsideTheUnitInterval(argument),
                    // So are a tangent and an arccotangent, the error functions, and the step functions, of a real
                    // argument. (pi^2 + 1/(2x)) erf(x) at 0 was NaN, where each side is 1/sqrt(pi).
                    Tanf(var argument) => RealThere(argument),
                    Arccotanf(var argument) => RealThere(argument),
                    Erff(var argument) => RealThere(argument),
                    Erfcf(var argument) => RealThere(argument),
                    Erfif(var argument) => RealThere(argument),
                    Floorf(var argument) => RealThere(argument),
                    Ceilf(var argument) => RealThere(argument),
                    Roundf(var argument) => RealThere(argument),
                    Signumf(var argument) => RealThere(argument),
                    // And the exponential, sine and hyperbolic sine integrals of a real argument, and the cosine,
                    // hyperbolic cosine and logarithmic integrals of a positive one, below which they take the
                    // logarithm's cut. x Ei(x) at 0 is 0 from each side. https://github.com/asc-community/AngouriMath/issues/2661
                    Eif(var argument) => RealThere(argument),
                    Sif(var argument) => RealThere(argument),
                    Shif(var argument) => RealThere(argument),
                    Cif(var argument) => RealThere(argument) && PositiveOnBothSides(argument),
                    Chif(var argument) => RealThere(argument) && PositiveOnBothSides(argument),
                    Lif(var argument) => RealThere(argument) && PositiveOnBothSides(argument),
                    _ => false
                };
            }
            // Not negative on either side, so that a real power of it is real: what IsNeverNegative
            // reads off the form, an even power of something real, and a real power that is itself
            // real -- sqrt(x^2), whose base vanishes at 0 and is not positive there.
            bool NotNegativeThere(Entity node)
                => IsNeverNegative(node, x)
                   || node is Powf(var @base, Integer { EInteger.IsEven: true }) && RealThere(@base)
                   || node is Powf(_, not Integer) && RealThere(node);
            bool StrictlyInsideTheUnitInterval(Entity node)
                => node.Substitute(x, dest).Evaled is Real { IsFinite: true } value
                   && value.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.One) < 0;
            bool PositiveOnBothSides(Entity node)
                => !node.ContainsNode(x)
                   ? node.Evaled is Real { IsPositive: true }
                   : SignNear(node, x, dest, ApproachFrom.Left) is 1 && SignNear(node, x, dest, ApproachFrom.Right) is 1;
        }

        /// <summary>
        /// How deep <see cref="WhereBothSidesAgree"/> may nest. Each one-sided limit it asks
        /// for may itself reach a two-sided limit of a subexpression, so without a bound the
        /// two questions would branch into four and so on down the tree, for expressions that
        /// have no answer either way and where the whole cost buys nothing.
        /// </summary>
        private const int MaxBothSidesDepth = 2;

        [System.ThreadStatic] private static int bothSidesDepth;

        /// <summary>
        /// Whether the descent under way is one of the two a two-sided limit at a finite point
        /// compares. A power under it reads 0^0 through its exponent only one-sidedly, and two
        /// sides compared that way make (-x)^x at 0 answer 1 where x^x, its mirror, is NaN: the
        /// branch each side of the point takes is not this reading's to settle.
        /// Cleared for each limit asked inside the descent, which is a question of its own.
        /// </summary>
        [System.ThreadStatic] private static bool comparingSides;

        /// <summary>
        /// The expression whose one-sided descent is under way. The one-sided path reads it
        /// through its exponent itself once the descent has nothing to say, so the descent does
        /// not ask the same question of it first.
        /// </summary>
        [System.ThreadStatic] private static Entity? descentRoot;

        /// <summary>
        /// Whether a power met in the descent may read itself through its exponent: neither in
        /// a two-sided comparison nor as the whole of a one-sided question.
        /// </summary>
        internal static bool MayReadAPowerThroughItsExponent(Entity power)
            => !comparingSides && !ReferenceEquals(power, descentRoot);

        /// <summary>
        /// Whether the descent is reading the two sides of a two-sided limit to compare them. A
        /// side read there is not that side's question, and a product regrouped there would decide
        /// a two-sided limit with a complex side that the comparison leaves undecided.
        /// </summary>
        internal static bool IsComparingSides => comparingSides;

        /// <summary>
        /// Whether <paramref name="expr"/> is the whole of the question whose descent is under
        /// way. The path that began the descent asks the rest of the machinery of it once the
        /// descent has nothing to say, so the descent does not ask its whole limit as well.
        /// </summary>
        internal static bool IsTheWholeQuestion(Entity expr) => ReferenceEquals(expr, descentRoot);

        /// <summary>
        /// The expression whose sides a two-sided limit is comparing. Its whole limit asked from
        /// one side inside that comparison is the question of that side, not one asked inside another.
        /// </summary>
        [System.ThreadStatic] private static Entity? comparedRoot;

        /// <summary>
        /// Whether <paramref name="expr"/> is the expression whose two sides are being compared, so
        /// that its whole limit from one side is that side's own question.
        /// </summary>
        internal static bool IsTheComparedQuestion(Entity expr) => ReferenceEquals(expr, comparedRoot);

        /// <summary>
        /// A logarithm of a power to a constant real exponent, log(f^c), as c log(f), or as
        /// c log(-f) + log((-1)^c) where f is negative near the point.
        /// </summary>
        /// <remarks>
        /// For f positive and c real, f^c is positive and ln(f^c) is c ln(f). For f negative, f^c is
        /// (-f)^c (-1)^c on the principal branch, a positive number times one of modulus 1, so
        /// ln(f^c) is c ln(-f) + ln((-1)^c), which is c ln(f) only for c in (-1, 1]. In that range the
        /// first form holds wherever f is real, whatever its sign, so a two-sided limit whose sides
        /// differ in sign can still be asked through it. Nothing read ln(f^c) through ln(f):
        /// log(x, arcsin(x)^tan(1/2)) at 0, which is tan(1/2) from each side, was left unevaluated
        /// after three seconds from the right and four two-sided, where log(x, arcsin(x)) was 1 at
        /// once. Found by limitcheck at <c>DEPTH=3</c>, <c>SEED=65</c>; no issue was filed.
        /// <para/>
        /// Not for an exponent under which a negative base takes its real root, a fraction p/q of odd q below 10
        /// (<see cref="Patterns.ReadingOf"/>). There a negative f has f^c = (-1)^p (-f)^c, real, and ln(f^c) is
        /// c ln(-f) + ln((-1)^p), which is not c ln(f) for any c that is not whole: ln(x^(1/3)) at -8 is ln(-2), and was
        /// answered ln(-8)/3. The second form above is that already, since (-1)^c evaluates to (-1)^p. Where f takes both
        /// signs it is c ln|f| + ln(sgn(f)^p), which holds wherever f is real and not 0.
        /// https://github.com/asc-community/AngouriMath/issues/2806
        /// </remarks>
        private static Entity LogarithmOfAPower(Entity node, Variable x, Entity dest, ApproachFrom side)
        {
            if (node is not Logf(var @base, Powf(var power, var exponent))
                || exponent.ContainsNode(x) || exponent.Evaled is not Real { IsFinite: true } c
                || !power.ContainsNode(x))
                return node;
            var realRoot = Patterns.ReadingOf(exponent) is Patterns.NegativeBaseReading.RealRoot;
            if (c > -1 && c <= 1 && !realRoot && IsRealOnEachSide(power, x, dest, side))
                return exponent * new Logf(@base, power);
            return SignOnEachSide(power, x, dest, side) switch
            {
                1 => exponent * new Logf(@base, power),
                -1 => exponent * new Logf(@base, -power) + new Logf(@base, MathS.Pow(-1, exponent)),
                _ when realRoot && Numerics.IntervalEvaluation.TheRealRootIsTaken(exponent.Evaled) is { } numerator
                       && IsRealOnEachSide(power, x, dest, side)
                    => numerator.IsEven
                        ? exponent * new Logf(@base, new Absf(power))
                        : exponent * new Logf(@base, new Absf(power)) + new Logf(@base, new Signumf(power)),
                _ => node
            };
        }

        /// <summary>
        /// A power of a power to constant real exponents, (g^a)^b, as g^(a b) where g is positive near the point on each
        /// side approached.
        /// </summary>
        /// <remarks>
        /// For g positive and a, b real, g^a is positive and (g^a)^b is g^(a b). Where g is negative it is not:
        /// sqrt(x^3) is i |x|^(3/2) for x &lt; 0, and x^(3/2) is -i |x|^(3/2). Read as written, sqrt(x^3) / x at 0 from the
        /// right was 0 only after four seconds of l'Hopital's rule, each step another root over a power, where x^(3/2) / x
        /// is sqrt(x) at once; floor(sqrt(x^3)) and sgn(sqrt(x^3)) asked it for the sign of sqrt(x^3). An integer outer
        /// exponent is left to the normalisation, which takes (g^a)^n apart whatever the sign of g. Found by limitcheck;
        /// no issue was filed.
        /// </remarks>
        private static Entity PowerOfAPower(Entity node, Variable x, Entity dest, ApproachFrom side)
            => node is Powf(Powf(var @base, var inner), var outer)
                && @base.ContainsNode(x) && !inner.ContainsNode(x) && !outer.ContainsNode(x)
                && inner.Evaled is Real { IsFinite: true } && outer.Evaled is Real { IsFinite: true } and not Integer
                && SignOnEachSide(@base, x, dest, side) is 1
                    ? MathS.Pow(@base, (inner * outer).InnerSimplified)
                    : node;

        /// <summary>
        /// A logarithm to a base other than e as a quotient of natural logarithms.
        /// </summary>
        /// <remarks>
        /// A base that is e evaluated is e. The limit of a limit node's evaluation is taken of its
        /// expression evaluated, in which ln(f) is log(2.718..., f), and as a quotient that is
        /// ln(f) / ln(2.718...), whose first remarkable limit asks the limit of ln(f) through a
        /// limit node of its own -- which is evaluated, and so asks the same question again. Where
        /// the limit of ln(f) is not decided, that did not end, and the stack overflowed.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2273">#2273</a>
        /// <para/>
        /// A logarithm to base 0 has no value, and is kept as written, where <see cref="HasNoValueAnywhere"/> reads it. As a
        /// quotient it was ln(f) / ln(0), which is ln(f) / (-oo), and piecewise(log(0, x) provided x &gt; 0, x) at +oo was 0.
        /// An exact zero only, as in evaluation.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2889">#2889</a>
        /// </remarks>
        private static Entity ExpandLogarithm(Entity expr)
            => expr switch
            {
                Logf(var @base, _) when @base.Evaled is Complex { RealPart.EDecimal.IsZero: true, ImaginaryPart.EDecimal.IsZero: true }
                    => expr,
                Logf(var @base, var antilog) when @base == MathS.e.Evaled => MathS.Ln(antilog),
                Logf(var @base, var antilog) when @base != MathS.e => MathS.Ln(antilog) / MathS.Ln(@base),
                _ => expr
            };

        /// <summary>
        /// The limit of <paramref name="expr"/> with an exponential, cosine or hyperbolic cosine integral whose argument
        /// tends to 0, or a logarithmic integral whose argument tends to 1, written as the logarithm it differs from by
        /// what tends to 0; or <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>Ei(u) - gamma - ln|u|</c> is <c>sum_(k >= 1) u^k / (k k!)</c> for real <c>u</c>, <c>Ci(u) - gamma - ln u</c>
        /// is <c>int_0^u (cos t - 1)/t dt</c> and <c>Chi</c>'s the same with <c>cosh</c>, and <c>li(u) = Ei(ln u)</c>; each
        /// tends to 0 at the singularity. Where <c>expr</c> is <c>A + c N</c> in the function <c>N</c>, with <c>c</c>
        /// tending to a finite value, <c>c (N - L)</c> tends to 0 for <c>L</c> the logarithmic part, and <c>expr</c> has
        /// the limit of <c>A + c L</c>, which the logarithms already in <c>A</c> can cancel. Left as the function, the
        /// infinity less an infinity was settled by nothing: the antiderivative of <c>ln(x) erf(x)</c> at 0 holds
        /// <c>ln(x)</c> against <c>Ei(-x^2)/(2 sqrt(pi))</c>, and the search for its limit spent its whole budget of
        /// 2000 limits in ten seconds, asking 256 questions over and over, and left the integral over <c>[0, 1]</c>
        /// unevaluated where it is <c>1/sqrt(pi) + eulergamma/(2 sqrt(pi)) - erf(1) - 1/(e sqrt(pi)) - Ei(-1)/(2 sqrt(pi))</c>,
        /// <c>-0.26135</c>. https://github.com/asc-community/AngouriMath/issues/2661
        /// </para>
        /// <para>
        /// Only along the real line: <c>ln|u|</c> is <c>Ei</c>'s logarithmic part for a real <c>u</c> of either sign, and
        /// the principal <c>ln u</c> is <c>Ci</c>'s and <c>Chi</c>'s, <c>ln|u| + pi i</c> for a negative one, so that
        /// <c>Ci(x) - ln(x)</c> at 0 from the left is <c>gamma</c>. Off the real line the principal <c>ln u</c> is the
        /// logarithmic part of all three, so that <c>x Ci(sqrt(x))</c> at 0 from the left, where <c>sqrt(x)</c> is
        /// imaginary, is 0 as it is from the right.
        /// https://github.com/asc-community/AngouriMath/issues/2716
        /// </para>
        /// </remarks>
        private static (bool Asked, Entity? Limit) ThroughALogarithmicSingularity(Entity expr, Variable x, Entity dest, ApproachFrom side, bool acceptNaN)
        {
            foreach (var node in expr.Nodes)
            {
                // Ei's logarithmic part is ln|u|, and Ci's and Chi's ln(u), the principal logarithm, of either sign.
                var (argument, singularAt, logarithmOf, ofTheModulus) = node switch
                {
                    Eif(var u) => (u, (Entity)Integer.Zero, u, true),
                    Cif(var u) => (u, Integer.Zero, u, false),
                    Chif(var u) => (u, Integer.Zero, u, false),
                    Lif(var u) => (u, Integer.One, MathS.Ln(u), true),
                    _ => (null!, null!, null!, false)
                };
                if (argument is null || !argument.ContainsNode(x)
                    || ComputeLimit(argument, x, dest, side) is not { } atTheSingularity || atTheSingularity.Evaled != singularAt)
                    continue;
                var sign = SignOnEachSide(logarithmOf, x, dest, side);
                if (sign is 0 || sign is null && !IsNotRealBeside(logarithmOf, x, dest, side))
                    continue;
                var standIn = Variable.CreateUnique(expr, "u");
                var linear = expr.Substitute(node, standIn);
                var coefficient = linear.Differentiate(standIn).InnerSimplified;
                if (coefficient.ContainsNode(standIn) || coefficient.Nodes.Any(static inner => inner is Derivativef)
                    || ComputeLimit(coefficient, x, dest, side) is not { } coefficientLimit
                    || coefficientLimit.ContainsNode(x) || coefficientLimit.Nodes.Any(static inner => inner is Limitf)
                    || coefficientLimit.Evaled is Number { IsFinite: false } or Number { IsNaN: true })
                    continue;
                // A + c (gamma + L) is A + c L, whose limit is asked, plus c gamma, whose limit is that of c: with the
                // constant inside, the limit of gamma + ln(x) - ln(abs(x)) at 0, from the antiderivative of (e^x - 1)/x,
                // was not decided where that of ln(x) - ln(abs(x)) is. https://github.com/asc-community/AngouriMath/issues/2716
                var withTheLogarithm = linear.Substitute(standIn, MathS.Ln(sign is -1 && ofTheModulus ? -logarithmOf : logarithmOf));
                var withoutTheConstant = ByGruntz(withTheLogarithm, x, dest, side) ?? ComputeLimit(withTheLogarithm, x, dest, side, acceptNaN);
                // An indeterminate form is handed back as it came, undecided: adding the constant to one and simplifying
                // evaluates it to the NaN that says there is no limit. li(1 + i x) - ln(abs(ln(1 + i x))) at 0 from the
                // right leaves ln(w) - ln(abs(w)) with w tending to 0 off the real line, which the descent reads as
                // -oo - (-oo), and was NaN where it is gamma + i pi / 2.
                // https://github.com/asc-community/AngouriMath/issues/2803
                if (withoutTheConstant is null || IsAnIndeterminateForm(withoutTheConstant))
                    return (true, withoutTheConstant);
                return (true, (withoutTheConstant + coefficientLimit * MathS.eulergamma).InnerSimplified);
            }
            return (false, null);
        }

        /// <summary>
        /// The limit of <paramref name="expr"/> by Gruntz's algorithm, at an infinity or from one side of a finite point
        /// moved out to <c>+oo</c>, or <see langword="null"/> where the algorithm does not read it.
        /// </summary>
        /// <remarks>
        /// What <see cref="ThroughALogarithmicSingularity"/> leaves is an infinity less an infinity of logarithms, which
        /// is what the algorithm is for, and the rest of the machinery reaches it last. The antiderivative of
        /// <c>ln(x) Ei(x)</c> at 0 is left as <c>ln(x) (x (gamma + ln(x)) - e^x) - (x (gamma + ln(x)) - e^x - gamma - ln(x))</c>.
        /// Without a budget the descent answers it by asking a quotient in it whole, in half a second; under the budget
        /// of limits a definite integral's bound is taken within, that whole question is refused, and l'Hopital's rule
        /// simplified its derivatives for longer than twenty seconds, at any size of budget. The algorithm answers it in
        /// a hundredth of one.
        /// https://github.com/asc-community/AngouriMath/issues/2694
        /// </remarks>
        private static Entity? ByGruntz(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            Entity? atInfinity = dest switch
            {
                Real { IsFinite: false, IsNaN: false, IsNegative: false } => expr,
                Real { IsFinite: false, IsNaN: false, IsNegative: true } => expr.Substitute(x, -x),
                _ when dest.IsFinite && side is ApproachFrom.Right => expr.Substitute(x, dest + 1 / x).InnerSimplified,
                _ when dest.IsFinite && side is ApproachFrom.Left => expr.Substitute(x, dest - 1 / x).InnerSimplified,
                _ => null
            };
            if (atInfinity is null)
                return null;
            var approach = EnterApproach(x, Real.PositiveInfinity);
            Entity? limit;
            try { limit = Gruntz.LimitToPositiveInfinity(atInfinity, x); }
            finally { LeaveApproach(approach); }
            return limit is { } found && found.Evaled is not Number { IsNaN: true } ? found.InnerSimplified : null;
        }

        /// <summary>
        /// How many limits a budgeted computation may still take, every one it asks along the way counted, or
        /// <see langword="null"/> where there is no budget. Past it each is undecided. Set by <see cref="WithinABudget"/>.
        /// </summary>
        [System.ThreadStatic] private static int? remainingLimits;

        /// <summary>Whether a caller has set a budget of limits, which a limit asked on the side would spend.</summary>
        internal static bool UnderALimitBudget => remainingLimits is not null;

        /// <summary>
        /// <paramref name="compute"/> with at most <paramref name="limits"/> limits taken in all, for a caller that has a
        /// use only for a limit it can have cheaply, and leaves the question open otherwise.
        /// </summary>
        internal static T WithinABudget<T>(int limits, System.Func<T> compute)
        {
            var enclosing = remainingLimits;
            var start = enclosing is { } outer ? System.Math.Min(outer, limits) : limits;
            remainingLimits = start;
            try { return compute(); }
            finally
            {
                // What was spent here is spent from the enclosing budget too.
                var used = start - (remainingLimits ?? 0);
                remainingLimits = enclosing is { } stillOuter ? stillOuter - used : null;
            }
        }

        /// <summary>
        /// 0 for a limit that came back as one finite constant minus itself, and the limit as it
        /// is otherwise. The inner simplification leaves <c>u - u</c> as it is, so the limit of
        /// <c>e^(a + x) - e^a</c> at 0 came back <c>e^a - e^a</c>. Nothing read that as 0, so the
        /// difference quotient <c>(e^(a + x) - e^a) / x</c> was taken for a constant over a
        /// vanishing divisor, which has no limit from both sides, and it answered NaN where the
        /// limit is <c>e^a</c>. The constant's own domain condition is carried, as
        /// <c>Simplify</c> carries it for <c>ln(a) - ln(a)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2628
        /// </summary>
        internal static Entity CancelledDifference(Entity limit, Variable x)
        {
            if (limit is not (Minusf or Sumf) || limit.ContainsNode(x)
                || limit.Nodes.Any(static node => node is Number { IsFinite: false } or Number { IsNaN: true } or Limitf))
                return limit;
            if (limit is Minusf(var left, var right) && (left == right || left.InnerSimplified == right.InnerSimplified))
                return left.DomainCondition == Boolean.True
                    ? Integer.Zero
                    : new Providedf(Integer.Zero, left.DomainCondition);
            // And 0 written another way: sin(a) / cos(a) - tan(a), which the limit of tan(a + x) - tan(a)
            // comes back as, or 1/2 a + -1/2 a, from one step of l'Hopital's rule on (cosh(a x) - 1) / x^2.
            // Neither is u - u, and left as written each made a difference quotient at a symbolic point a
            // constant over a vanishing divisor, NaN from both sides. Only a constant sum is asked, and only
            // whether it simplifies to 0; anything else is kept as it came.
            // https://github.com/asc-community/AngouriMath/issues/2639
            return limit.Simplify() switch
            {
                Integer { IsZero: true } zero => zero,
                Providedf(Integer { IsZero: true }, _) conditional => conditional,
                _ => limit,
            };
        }

        /// <summary>
        /// Whether <paramref name="expr"/> has no value at any point, and so no limit anywhere.
        /// </summary>
        /// <remarks>
        /// A part with no value leaves the whole without one: x + 0/0, x + 0^0, x + log(1, pi) and x + (+oo - +oo) are NaN
        /// for every x, and log(0, x) has no value for any x, since 0 is not a base. The rules read a constant part as
        /// finite, or put the point in for the variable, and answered +oo for the sums at +oo and 0 for log(0, x) at 2.
        /// <para/>
        /// Two readings. One is the domain condition, which is <c>false</c> where a part has no value for any value of its
        /// variables, as log(0, x) and log(0, a), and is kept where a part is only a condition or a case not taken. An
        /// expression evaluated at a point to a number other than NaN is not counted by it: ln(0) is outside the domain and
        /// evaluates to -oo, and x + ln(0) keeps the limit it had. The point is not an integer, so that a pole or an integer
        /// point of x is not what is evaluated. The other is a constant that evaluates to NaN, whose domain condition can
        /// be <c>true</c>, as for NaN and +oo - +oo, wherever it is an argument of what carries a NaN through.
        /// <para/>
        /// Asked of every limit taken inside one whose expression has such a part, as <see cref="partsWithoutAValue"/>
        /// says, so that a case of a piecewise reached on the way in is asked too; and of no other, since a domain
        /// condition is simplified at every node and the limits inside are of new expressions each time.
        /// https://github.com/asc-community/AngouriMath/issues/2889
        /// </remarks>
        private static bool HasNoValueAnywhere(Entity expr, Variable x)
            => HasANaNConstantPart(expr, x)
               || expr.DomainCondition == Boolean.False
                  && expr.Substitute(x, Rational.Create(17, 7)).Evaled is not Complex { IsNaN: false };

        /// <summary>
        /// Whether <paramref name="expr"/> is a constant that evaluates to NaN, or has one as an argument, through
        /// arguments of nodes that are NaN where an argument is: a sum, a product, a power, a logarithm, a trigonometric
        /// function and the like, and the expression under a condition. Not a case of a piecewise or a condition.
        /// </summary>
        private static bool HasANaNConstantPart(Entity expr, Variable x)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled.IsNaN;
            if (expr is Providedf(var underTheCondition, _))
                return HasANaNConstantPart(underTheCondition, x);
            if (expr is not (Sumf or Minusf or Mulf or Divf or Powf or Logf or TrigonometricFunction
                    or Absf or Signumf or Floorf or Ceilf or Roundf or Factorialf))
                return false;
            foreach (var child in expr.DirectChildren)
                if (HasANaNConstantPart(child, x))
                    return true;
            return false;
        }

        /// <summary>
        /// Whether a node of <paramref name="expr"/> has no value anywhere: a constant that evaluates to NaN or has no
        /// value for any value of its variables, or a node with the variable whose own arguments have a domain, as
        /// log(0, x), and not each node above it. In a method of its own, so that the closure is not allocated for every
        /// limit.
        /// </summary>
        private static bool HasAPartWithNoValueAnywhere(Entity expr, Variable x)
            => expr.Nodes.Any(node => node.ContainsNode(x)
                ? node.DomainCondition == Boolean.False
                  && node.DirectChildren.All(static child => child.DomainCondition != Boolean.False)
                  && HasNoValueAnywhere(node, x)
                : node.Evaled.IsNaN || node.Evaled is not Complex && node.DomainCondition == Boolean.False);

        /// <summary>
        /// Whether the outermost limit being taken is of an expression with a part that has no value anywhere, where
        /// it may be a case or a condition and not the whole. See <see cref="HasNoValueAnywhere"/>.
        /// </summary>
        [System.ThreadStatic] private static bool partsWithoutAValue;

        public static Entity? ComputeLimit(Entity expr, Variable x, Entity dest, ApproachFrom side = ApproachFrom.BothSides, bool acceptNaN = false)
        {
            var key = (expr, x, dest, side, acceptNaN);
            if (limitMemo is { } memo && memo.TryGetValue(key, out var known))
                return known;
            var enclosingPartsWithoutAValue = partsWithoutAValue;
            var isTheOutermost = Entity.limitsBeingTaken == 0;
            if (isTheOutermost)
            {
                partsWithoutAValue = HasAPartWithNoValueAnywhere(expr, x);
                conditionsLeftOut = null;
            }
            // Past the decimals' range a limit reads the 0 or the infinity a value rounds to.
            // https://github.com/asc-community/AngouriMath/issues/2851
            Entity? found;
            Entity.limitsBeingTaken++;
            try
            {
                found = partsWithoutAValue && HasNoValueAnywhere(expr, x) ? MathS.NaN
                    : ComputeLimitUnmemoised(expr, x, dest, side, acceptNaN) is { } computed
                    ? AsTheFormItIs(CancelledDifference(computed, x), x)
                    : null;
            }
            finally
            {
                Entity.limitsBeingTaken--;
                partsWithoutAValue = enclosingPartsWithoutAValue;
            }
            if (isTheOutermost && conditionsLeftOut is { } leftOut)
            {
                conditionsLeftOut = null;
                if (found is { })
                    found = WhereItIsTheLimit(found, leftOut, expr, x, dest, side);
            }
            if (found is { } && limitMemo is { } store && found.Evaled != MathS.NaN)
                store[key] = found;
            return found;
        }

        /// <summary>
        /// The limits already found inside the outermost approach, keyed by the whole question.
        /// </summary>
        /// <remarks>
        /// The machinery re-enters itself with questions it has already answered: in
        /// tanh(log(arcsin(x), x)) at 0 from the left, the limit of the exponent ln(x) / ln(arcsin(x))
        /// was taken four times over, at a second or more each, and the whole took ten seconds.
        /// <para/>
        /// Only answers are kept. A decline can be the scope's and not the question's -- a budget
        /// of limits spent, a re-entry guard at its depth -- and asked again elsewhere the same
        /// question may be answered. A NaN is not kept either: it can be an indeterminate form
        /// read on the way down, which callers withhold and search past rather than an answer.
        /// Created and dropped with the sign memo, so nothing survives a call.
        /// </remarks>
        [System.ThreadStatic] private static Dictionary<(Entity Expr, Variable X, Entity Dest, ApproachFrom Side, bool AcceptNaN), Entity>? limitMemo;

        /// <summary>Whether a limit is being asked as written and then with its exponentials as powers, in this thread.</summary>
        [System.ThreadStatic] private static bool foldingPowers;

        private static Entity? ComputeLimitUnmemoised(Entity expr, Variable x, Entity dest, ApproachFrom side, bool acceptNaN)
        {
            if (remainingLimits is { } remaining)
            {
                if (remaining <= 0)
                    return null;
                remainingLimits = remaining - 1;
            }
            // An infinity is approached from one side only, so a side asked for there is the
            // limit itself -- and the two-sided path is where the machinery for an infinite
            // destination lives. Taken one-sidedly, -x + ln(2 * pi * x) / 2 at +oo was left
            // unevaluated where the limit is -oo. A complex infinity is not a real one and is
            // turned away below as before.
            if (side is not ApproachFrom.BothSides && dest is Real { IsFinite: false, IsNaN: false })
                side = ApproachFrom.BothSides;
            // The approach is stated for the whole computation, not only where the destination
            // has been normalised to +oo. Everything below simplifies as it goes, and a rule that
            // may only fire while the approach is in scope is otherwise declining through most of
            // the work -- which is not a wrong answer but is a slower one, since what it declines
            // to collapse the search then has to explore.
            if (expr.Nodes.Any(static node => node is Derivativef))
                expr = WithTheDerivativesTaken(expr, x, dest, side);
            // At the outermost limit only, whose expression holds every part the limits inside it are of. A part that is
            // then a constant with no value, as 2 / abs(0), leaves the whole without one, as it does written that way.
            if (Entity.limitsBeingTaken <= 1 && WithCancellingPartsAsZero(expr, x, dest, side) is var zeroed && !ReferenceEquals(zeroed, expr))
            {
                if (HasNoValueOnceZeroed(zeroed, x))
                    return MathS.NaN;
                expr = zeroed;
            }
            // Asked with each e^(k ln(u)) for a moving k as u^k, and as written where that is not answered: the same value,
            // read by other rules (see Gruntz.AsThePowerItIs). https://github.com/asc-community/AngouriMath/issues/2895
            if (!foldingPowers && Gruntz.AsPowers(expr, x) is var powers && !ReferenceEquals(powers, expr))
            {
                foldingPowers = true;
                try
                {
                    return ComputeLimitUnmemoised(powers, x, dest, side, acceptNaN)
                        ?? ComputeLimitUnmemoised(expr, x, dest, side, acceptNaN);
                }
                finally { foldingPowers = false; }
            }
            var enclosingApproach = EnterApproach(x, dest);
            var (outerComparing, outerRoot, outerCompared) = (comparingSides, descentRoot, comparedRoot);
            (comparingSides, descentRoot, comparedRoot) = (false, null, null);
            try
            {
                // A remainder, a bracket and a case of a piecewise are one expression on each side of the destination, and where
                // the two sides are not the same expression the limit is the one their limits agree on.
                // https://github.com/asc-community/AngouriMath/issues/3162
                if (expr.Nodes.Any(node => IsAStepOfItsOwn(node, x)) && !BindsTheVariable(expr, x))
                {
                    var stepped = Sides(dest, side).Select(oneSide => WithStepsOfTheirOwnPutIn(expr, x, dest, oneSide)).ToList();
                    if (stepped.Count == 2 && stepped[0] != stepped[1])
                        return LimitOfTheTwoSides(stepped[0], stepped[1], x, dest);
                    expr = stepped[0];
                    // The case that holds may be one without a value anywhere, as log(0, x) is.
                    if (partsWithoutAValue && HasNoValueAnywhere(expr, x))
                        return MathS.NaN;
                }
                var limit = OrByTheOtherRules(ComputeLimitWithinApproach(expr, x, dest, side, acceptNaN)) is { } found && !HasNoDirection(found)
                       && !PointsOffTheAxisOfItsInfinity(expr, x, dest, side, found) ? found
                    // Last, where nothing else answers: the parts of an arcsine on its cut, each real on the approach.
                    // https://github.com/asc-community/AngouriMath/issues/2709
                    : ByRealAndImaginaryParts(expr, x, dest, side);
                // A value is not the two-sided limit where a side, its steps put in, has no value on the whole of an
                // interval beside the point. The rules that answer it may read the expression bare, where a step is not
                // yet the 0 it is there: round(x^3)^(-x^2) floor(1 - x^2) at 0 is 0^(-x^2) 0 on each side, and
                // floor(cos(x)) / round(x)^abs(x) is 0 / 0^abs(x), and each was 0. A NaN, that there is no limit, stands.
                // https://github.com/asc-community/AngouriMath/issues/2849
                return limit is { } && side is ApproachFrom.BothSides && dest.IsFinite && limit.Evaled != MathS.NaN
                       && (WithStepsPutIn(expr, x, dest, ApproachFrom.Left, readingQuotients: true).LeavesNoValue
                           || WithStepsPutIn(expr, x, dest, ApproachFrom.Right, readingQuotients: true).LeavesNoValue)
                    ? null
                    : limit;
            }
            finally
            {
                (comparingSides, descentRoot, comparedRoot) = (outerComparing, outerRoot, outerCompared);
                LeaveApproach(enclosingApproach);
            }

            // Zero under a condition says nothing where the condition fails, and a rule that takes the powers together may:
            // x^(a - 1) x^(a + 1) / (x + a) at 0 from the right is (+oo)^(-2 a) / a. Asked once, of the limit as a whole, and
            // not beside a logarithm, which those rules do not read. https://github.com/asc-community/AngouriMath/issues/3137
            Entity? OrByTheOtherRules(Entity? limit)
            {
                if (!IsTheLimitAskedFor || side is ApproachFrom.BothSides && dest.IsFinite || limit is null || !IsZeroUnderACondition(limit)
                    || !LimitSolvers.HoldsASymbolicPower(expr, x) || LimitSolvers.HoldsALogarithmAsAFactor(expr, x))
                    return limit;
                var outerMemo = limitMemo;
                (limitMemo, LeavingOutTheOrders) = (outerMemo is null ? null : new(), true);
                try
                {
                    return ComputeLimitWithinApproach(expr, x, dest, side, acceptNaN) is { } byTheOthers
                           && !IsZeroUnderACondition(byTheOthers) && byTheOthers.Evaled != MathS.NaN ? byTheOthers : limit;
                }
                finally { (limitMemo, LeavingOutTheOrders) = (outerMemo, false); }
            }

            static bool IsZeroUnderACondition(Entity limit)
                => limit.InnerSimplified is Providedf(var value, _) && (value.Evaled is Complex { IsZero: true } || IsZeroUnderACondition(value));
        }

        /// <summary>
        /// Whether the limit being taken is the one asked for, and not a step of another or of a definite integral.
        /// </summary>
        internal static bool IsTheLimitAskedFor => Entity.limitsBeingTaken <= 1 && !UnderALimitBudget;

        /// <summary>
        /// Whether <see cref="LimitSolvers.SolveByTheOrdersOfTheFactors"/> is left out in this thread, for what the other
        /// rules answer.
        /// </summary>
        [System.ThreadStatic] internal static bool LeavingOutTheOrders;

        /// <summary>
        /// The limit of <c>c f</c> as <c>c</c> times the limit of <c>f</c>, for the factors <c>c</c> of a product or a quotient
        /// that hold a symbol and not <paramref name="x"/>; or <see langword="null"/> where there are none, that of <c>f</c>
        /// is not found or <c>f</c> has a symbol in it too.
        /// </summary>
        /// <remarks>
        /// Asked before a quotient is differentiated. The rules read a number off a part's limit, and with a symbol beside
        /// it there is none: a x^3 (1/x!) at +oo is 0, and was that only for reading 0 (+oo a) as 0.
        /// https://github.com/asc-community/AngouriMath/issues/3062
        /// </remarks>
        private static Entity? WithTheSymbolsTakenOut(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (expr is not (Mulf or Divf))
                return null;
            Entity symbols = Integer.One, rest = Integer.One;
            foreach (var factor in Mulf.LinearChildren(expr))
                if (!factor.ContainsNode(x) && factor.Evaled is not Number)
                    symbols *= factor;
                else
                    rest *= factor;
            if (symbols == Integer.One || !rest.ContainsNode(x) || rest.Vars.Any(variable => variable != x)
                || ComputeLimit(rest.InnerSimplified, x, dest, side) is not { } limit
                || limit.Evaled is Number { IsNaN: true } || limit.Nodes.Any(static node => node is Limitf))
                return null;
            return (symbols * limit).InnerSimplified;
        }

        /// <summary>
        /// <paramref name="expr"/> with each derivative node that differentiates in closed form replaced by what
        /// it differentiates to.
        /// </summary>
        /// <remarks>
        /// A derivative is a function of the point it is taken at, and its limit is that function's limit, not the
        /// derivative of the limit. Read as a node, the point was put in before differentiating: derivative(ln(x y), y)
        /// at 0 became the derivative of the constant ln(0) and was answered 0, where it is 1 / y; and
        /// derivative(sqrt(x), x) at 0 put 0 in for the variable too, and came back derivative(0, 0). A derivative
        /// that does not close is left as it is.
        /// <para/>
        /// What it differentiates to is inner-simplified. Differentiating states where the derivative exists, as
        /// 1 / x provided not x = 0 for ln(x), and a limit is taken on the way in and not at the point: the condition is
        /// dropped where it holds on each side approached, and kept, which the limit declines, where it does not.
        /// In a method of its own, so that the closure is not allocated for every limit.
        /// </remarks>
        private static Entity WithTheDerivativesTaken(Entity expr, Variable x, Entity dest, ApproachFrom side)
            => expr.Replace(node =>
                node is Derivativef(var expression, Variable variable, var iterations) && iterations > 0
                && expression.Differentiate(variable, iterations).InnerSimplified is var taken
                && !taken.Nodes.Any(static inner => inner is Derivativef)
                    ? taken is Providedf(var value, var condition)
                      && Sides(dest, side).All(oneSide => HoldsNear(condition, x, dest, oneSide) is true)
                        ? value
                        : taken
                    : node);

        private static Entity? ComputeLimitWithinApproach(Entity expr, Variable x, Entity dest, ApproachFrom side, bool acceptNaN)
        {
            // An expression under a condition that holds near the point has the expression's limit there, which was not
            // asked: a condition is no continuous node, and the antiderivative of ln(1 + 2x)/(1 + x)^2, which holds
            // 2x + 1 != 0, was left without a limit at +oo, where it is 2 ln(2).
            // https://github.com/asc-community/AngouriMath/issues/2652
            if (expr is Providedf(var underTheCondition, var condition)
                && Sides(dest, side).All(oneSide => HoldsNear(condition, x, dest, oneSide) is true))
                return ComputeLimit(underTheCondition, x, dest, side, acceptNaN);
            // A piecewise is not continuous and is still something a limit can be taken of: it
            // agrees with one of its cases on the whole of the way in, and that case is
            // continuous. Without it here the descent's reading of one was never reached --
            // https://github.com/asc-community/AngouriMath/issues/536. The gate itself stays,
            // since it is what keeps a statement like `a and x` out of machinery that would
            // differentiate it.
            if (expr is not ContinuousNode and not Variable and not Piecewise)
                return null;

            // Under a real codomain a limit reached only through values the function does not
            // take in the reals is not a limit of it.
            //
            // Before the rewrites below and not after them, which is load-bearing rather than
            // tidy: each of those asks for limits of its own, and under this reading those
            // sub-limits come back unevaluated -- whereupon evaluating the unevaluated limit
            // asks for it again, through the same rewrite, without end. Answering here costs
            // nothing and asks nothing.
            // https://github.com/asc-community/AngouriMath/issues/719
            // A two-sided limit is withdrawn if *either* approach leaves the reals, since it
            // is the two one-sided ones agreeing and one of them is not there to agree.
            // Checking only one direction left lim x->0 sqrt(x) answering 0 while its own
            // left-hand limit had been withdrawn, which is the two halves disagreeing about
            // the same reading.
            if (side is ApproachFrom.BothSides
                ? RealCodomainWithdraws(expr, x, dest, ApproachFrom.Left)
                    || RealCodomainWithdraws(expr, x, dest, ApproachFrom.Right)
                : RealCodomainWithdraws(expr, x, dest, side))
                return null;

            // A quotient whose divisor is 0 all the way in has no value there, and has no limit:
            // (abs(x) - x) / (abs(x) - x) at 1 was 1, from l'Hopital's rule, whose premise is a
            // divisor that is not 0 near the point. Two-sided, only where it has no value on
            // either side, since one side alone still approaches the point.
            if (dest.IsFinite && expr is Divf(_, var divisor)
                && divisor.ContainsNode(x) && divisor.Nodes.Any(static node => node is Absf or Signumf)
                && (side is ApproachFrom.BothSides
                    ? VanishesNear(divisor, x, dest, ApproachFrom.Left) && VanishesNear(divisor, x, dest, ApproachFrom.Right)
                    : VanishesNear(divisor, x, dest, side)))
                return MathS.NaN;

            // An arcsine on the negative half of its cut, written through the positive half, cancels against the same
            // function there: arccos(x) + arccos(-x) at +oo is pi. Not the function alone, which its own reading answers.
            // The constant the rewrite adds goes to the end of a sum it lands in, so the terms that vary stay beside each
            // other: arcosh(-e^x) + (pi - arccos(x)) at +oo compares no rates, where arcosh(-e^x) - arccos(x) + pi does.
            // https://github.com/asc-community/AngouriMath/issues/2709
            if (expr is not (Arcsinf or Arccosf or Arcsecantf or Arccosecantf)
                && expr.Nodes.Any(static node => node is Arcsinf or Arccosf or Arcsecantf or Arccosecantf))
            {
                var rewritten = expr.Replace(node => OnThePositiveHalfOfTheCut(node, x, dest, side));
                if (!ReferenceEquals(rewritten, expr) && rewritten is Sumf or Minusf
                    && Sumf.LinearChildren(rewritten) is var terms && terms.Any(term => !term.ContainsNode(x)))
                    rewritten = terms.Where(term => term.ContainsNode(x)).Concat(terms.Where(term => !term.ContainsNode(x)))
                        .Aggregate(static (sum, term) => sum + term);
                expr = rewritten;
            }

            expr = expr.Replace(ExpandLogarithm);
            expr = expr.Replace(node => LogarithmOfAPower(node, x, dest, side));
            expr = expr.Replace(node => PowerOfAPower(node, x, dest, side));

            // In front of both paths, not only the two-sided one. Each of these is guarded on
            // a two-sided limit, and a two-sided limit that exists is also the limit from
            // either side, so none of them says anything one-sided that it did not already say
            // two-sided. Skipping them is what made (1 + x)^(1/x) at 0+ answer 1: without the
            // second remarkable limit the descent reads it as 1^(+oo) and is definite about
            // it, where the same expression approached from both sides gives e.
            expr = expr.Replace(a => TrivialTrigonometricReplacement(a, x));
            // Before the parts' limits are put in for the parts, which asks of each what is asked of them together.
            if (LimitSolvers.SolveByTheOrdersOfTheFactors(expr, x, dest, side, isFirst: true, isAskedFor: IsTheLimitAskedFor) is { } byOrders)
                return byOrders;
            expr = ApplyTrivialTransformations(expr, x, dest, side, (_, exprLim) => exprLim);
            expr = ApplyFirstRemarkableOverFactors(expr, x, dest, side);
            expr = ApplySecondRemarkable(expr, x, dest);
            // A tangent is a quotient as much as a cosecant is a reciprocal, and leaving it
            // written as one function makes it opaque to everything that reads quotients --
            // including the split that puts a difference of fractions over one denominator,
            // which takes tan(x) into the numerator whole and so combines 1/x - 1/tan(x) over
            // x * tan(x). That is the right answer in the wrong form: the rules do reach 0
            // through it, but only after rewriting the whole expression dozens of ways, and
            // lim x->0+ (1/sin(x) - 1/tan(x)) took forty seconds against under one for the
            // same limit over sin(x) * sin(x).
            //
            // After the first remarkable limit and not with the trigonometric rewrite in front
            // of it. That one matches a quotient, and rewriting tan(b*x - x) as a quotient of
            // its own turns the quotient it sits under into a product:
            // lim x->0 sin(x - a*x) / tan(b*x - x) stops being read at all.
            expr = expr.Replace(c => AsSineOverCosine(c, x));
            MultithreadingFunctional.ExitIfCancelled();

            // Asked whole and answered or declined there: what is left is the same limit, without the infinity less an
            // infinity that nothing settles, and searching the original for it again spent the budget the definite
            // integral's bound is taken within.
            if (ThroughALogarithmicSingularity(expr, x, dest, side, acceptNaN) is (true, var throughTheSingularity))
                return throughTheSingularity;

            if (side is ApproachFrom.Left or ApproachFrom.Right)
            {
                if (WithStepsAtTheirLimits(expr, x, dest, side) is not { } stepped)
                    return null;
                expr = stepped;
                descentRoot = expr;
                Entity? oneSided;
                try { oneSided = expr.ComputeLimitDivideEtImpera(x, dest, side); }
                finally { descentRoot = null; }
                if (oneSided is { } found && (acceptNaN || found.Evaled != MathS.NaN) && !HasNoDirection(found))
                    return oneSided;
                // The same rule the two-sided path falls through to, asked with the side it was
                // given. l'Hopital's rule is stated one-sidedly to begin with -- the two-sided
                // case is the two one-sided ones agreeing -- so this is not a weaker reading of
                // it than the one above. Where the descent has nothing to say about a quotient,
                // it is what answers (1 - cos(x)) / x^2 at 0+ with 1/2 rather than NaN, and
                // csc(x) * x with 1: the csc rewrite leaves a product, which the descent does
                // not take apart but which the rule reads back as the quotient x / sin(x).
                if (SolveAsIndeterminatePower(expr, x, dest, side) is { } byExponent)
                    return byExponent;
                if (ApplylHopitalRule(expr, x, dest, side) is { } lhopital && lhopital.Evaled != MathS.NaN)
                    return lhopital;
                // The one-sided path is the only one with nothing behind it, and the descent
                // can make an indeterminate form definite on the way down: for x * ln(x) at 0+
                // it substitutes the first factor's own limit and then asks for 0 * -oo, which
                // is NaN. NaN is the claim that the limit does not exist, and here it is 0.
                //
                // Moving x out to infinity is what ComputeLimitImpl does for a finite
                // destination in any case, so this asks the same question in the place where
                // l'Hopital's rule and the rest of the machinery for infinity live -- none of
                // which this path can otherwise reach. Only where nothing above answered, and
                // whatever was found before is kept if this finds nothing better.
                // Simplified, and not only for tidiness: the substitution leaves the
                // destination behind as a term, and it is exactly that leftover which makes
                // the answer NaN. x * ln(x) at 0+ becomes (0 + 1/x) * ln(0 + 1/x), whose limit
                // at infinity comes back NaN, where the same expression written as
                // (1/x) * ln(1/x) comes back 0.
                if (dest.IsFinite
                    && ComputeLimit(expr.Substitute(x, side is ApproachFrom.Left ? dest - 1 / x : dest + 1 / x)
                                        .InnerSimplified,
                                    x, Real.PositiveInfinity) is { } byInfinity
                    && byInfinity.Evaled != MathS.NaN)
                    return byInfinity is Providedf(Integer { IsZero: true }, _) ? ByItsOrders() ?? byInfinity : byInfinity;
                return ByItsOrders() ?? oneSided;

                Entity? ByItsOrders() => LimitSolvers.SolveByTheOrdersOfTheFactors(expr, x, dest, side, isFirst: false, isAskedFor: IsTheLimitAskedFor);
            }
            if (side is ApproachFrom.BothSides)
            {
                if (!dest.IsFinite)
                {
                    // just compute limit with no check for left/right equality
                    // here approach left will be ignored anyways, as dest is infinite number
                    // An infinity is approached from one side only, so its steps go in as they do for a
                    // one-sided limit: floor(1/x)^(1/x) at +oo is 0^(1/x) for x > 1, which is 0, and read
                    // bare it was the form 0^0 and answered 1.
                    // https://github.com/asc-community/AngouriMath/issues/2849
                    if (WithStepsAtTheirLimits(expr, x, dest, ApproachFrom.Left) is not { } stepped)
                        return null;
                    expr = stepped;
                    descentRoot = expr;
                    Entity? atInfinity;
                    try { atInfinity = expr.ComputeLimitDivideEtImpera(x, dest, ApproachFrom.Left); }
                    finally { descentRoot = null; }
                    if (atInfinity is { } found && found.Evaled != MathS.NaN && !HasNoDirection(found))
                        return found;
                    // l'Hopital's rule was only ever reached for a finite destination, so the
                    // textbook oo/oo cases at infinity -- ln(x) / x, x / e^x, ln(x) / sqrt(x) --
                    // were left with nothing to catch them. The rule is only allowed to improve
                    // on what is already there: sqrt(x) / sqrt(x + 1) merely turns into its own
                    // reciprocal, and a NaN from it would claim the limit does not exist.
                    if (SolveAsIndeterminatePower(expr, x, dest, ApproachFrom.Left) is { } byExponent)
                        return byExponent;
                    if (ApplylHopitalRule(expr, x, dest) is { } lhopital && lhopital.Evaled != MathS.NaN)
                        return lhopital;
                    // The rewrites are worth their cost only where there is no answer without
                    // them, and each of them costs an expansion or a simplification of the
                    // whole expression. The descent visits every part of every expression, so
                    // rather than pay for them at each of those parts on every limit ever
                    // taken, the descent is walked a second time with them turned on, and only
                    // for an expression that has just been found to have no answer at all.
                    if (SolveByRewriting(expr, x, dest) is { } rewritten && rewritten.Evaled != MathS.NaN)
                        return rewritten;
                    if (LimitSolvers.SolveByTheOrdersOfTheFactors(expr, x, dest, ApproachFrom.Left, isFirst: false, isAskedFor: IsTheLimitAskedFor) is { } byTheOrders)
                        return byTheOrders;
                    // Last, because it is the most expensive and everything above is cheaper
                    // for the cases it answers. What it adds are the ones nothing above has
                    // any reading of, including the differences whose terms cancel to every
                    // order: e^(x + e^(-x)) - e^x is 1, and no amount of differentiating both
                    // parts of it arrives there.
                    //
                    // Only where the destination is itself infinite, which is what the
                    // algorithm is stated for. A limit at a finite point reaches infinity too,
                    // by substituting for x, but there it would be replacing answers the rules
                    // above already give rather than adding ones they do not -- a change worth
                    // making on its own evidence and not as a side effect of this.
                    // Gruntz reads everything on its way to +oo -- a negative destination is
                    // normalised by substituting -x, exactly as above -- and it simplifies as it
                    // goes, so the approach is stated for it too. This is the one that carries
                    // lim x->-oo (x-5)^x / x^x: what the substitution leaves is
                    // ln(-x) - ln(-(x+5)), both operands negative, gathered inside the
                    // simplifier and nowhere a rewrite of ours can reach.
                    var gruntzApproach = EnterApproach(x, Real.PositiveInfinity);
                    Entity? byGruntz;
                    try
                    {
                        byGruntz = Gruntz.LimitToPositiveInfinity(
                            dest.Evaled is Real { IsNegative: true } ? expr.Substitute(x, -x) : expr, x);
                    }
                    finally { LeaveApproach(gruntzApproach); }
                    if (byGruntz is { } && byGruntz.Evaled != MathS.NaN)
                        return byGruntz;
                    // What the descent found is kept where nothing above did better, an
                    // indeterminate form included: 0 / abs(0) reads as NaN, and NaN is what
                    // stops every caller from searching further. It is not the answer, and it
                    // is withheld where the answer is made, in Transformation.LimitAt -- not
                    // here, where withholding it let the search above run for minutes on
                    // (sin(x) - x) / x^3 at 0 alone.
                    // https://github.com/asc-community/AngouriMath/issues/1186
                    return atInfinity;
                }
                // Each side with its own steps put in: floor(x) ^ x at 0 is 1 from the left and 0
                // from the right, and read bare both sides were 1.
                else if (DescendComparingSides(ApproachFrom.Left) is { } fromLeft
                  && DescendComparingSides(ApproachFrom.Right) is { } fromRight)
                {

                    if (fromLeft == fromRight && (acceptNaN || fromLeft.Evaled != MathS.NaN))
                        return AnInfinityAgreedOffTheRealLine(fromLeft) ? null : fromLeft;
                    // The numerical comparison passes over a point where either side is NaN, so a side that is NaN
                    // agrees with anything there: (x^2 - x)^(x - 1) at 0 was +oo from the left and 0^(-1) from the
                    // right, where the base is negative and the power not real, and the two "agreed" on +oo.
                    // https://github.com/asc-community/AngouriMath/issues/2693
                    if (fromLeft.Evaled != MathS.NaN && fromRight.Evaled != MathS.NaN)
                    {
                        if (SidesAgree(fromLeft, fromRight) is not { } agree)
                            return null;
                        if (agree)
                            return AnInfinityAgreedOffTheRealLine(fromLeft) ? null : fromLeft;
                    }
                    // Nor do two sides differ where one of them is an infinity its values do not point along: that side
                    // is not settled. sin(arctan(i + (1 + i) x)) at 0 tends along e^(5 pi i/8) from the left and
                    // e^(pi i/8) from the right, and each was read as +ooi.
                    // https://github.com/asc-community/AngouriMath/issues/2807
                    if (PointsOffTheAxisOfItsInfinity(expr, x, dest, ApproachFrom.Left, fromLeft)
                        || PointsOffTheAxisOfItsInfinity(expr, x, dest, ApproachFrom.Right, fromRight))
                        return null;
                    if (ApplylHopitalRule(expr, x, dest) is { } lhopital
                        && ComputeLimit(lhopital, x, dest, acceptNaN: true) is { } byRule
                        && (acceptNaN || byRule.Evaled != MathS.NaN))
                        return byRule;
                    // Asking each side properly, which is what the two above were not asked.
                    // https://github.com/asc-community/AngouriMath/issues/719
                    // Only where a side came back NaN. A side the descent answered with a value is
                    // what asking that side outright answers too, since the one-sided path returns
                    // the descent's value before anything else, so two values that differ differ
                    // again: tan(x/2) at pi, +oo and -oo, asked both sides through the whole of the
                    // machinery each time, and a definite integral over [0, pi] spent its budget of
                    // limits on that.
                    if (fromLeft.Evaled == MathS.NaN || fromRight.Evaled == MathS.NaN)
                    {
                        if (WhereBothSidesAgree(expr, x, dest, out var aSideIsUndecided) is { } agreed)
                            return agreed;
                        if (aSideIsUndecided)
                            return null;
                    }
                    if (HasAValueOnOneSideOnly(expr, x, dest) || AgreeForSomeParameters(fromLeft, fromRight))
                        return null;
                    return MathS.NaN; // A two-sided limit cannot exist if the limit from left and right don't match.
                }
                else
                {
                    if (ApplylHopitalRule(expr, x, dest) is { } lhopital
                        && ComputeLimit(lhopital, x, dest) is { } byRule)
                        return byRule;
                    // The same promotion as above. This branch is reached where the descent
                    // has nothing to say about one of the sides at all, rather than saying
                    // something that disagrees -- which is most of what the one-sided
                    // fallbacks are for, so it is where the promotion is worth the most.
                    // https://github.com/asc-community/AngouriMath/issues/719
                    return WhereBothSidesAgree(expr, x, dest, out _);
                }
            }
            throw new AngouriBugException($"Unresolved enum parameter {side}");

            // A power to an exponent that moves, of a base negative on one side, is not real there, and two sides of it
            // tending to one infinity are not compared, since on that side the infinity is a direction: x^(x - 1) / x at
            // 0 tends to +oo from the right and from the left, where it is 1.0E+40 - 3.1E+20i at x = -1e-20, by mpmath,
            // and it was NaN before the left side was read. https://github.com/asc-community/AngouriMath/issues/2697
            // Nor is the limit absent, which NaN says: the agreement is left undecided, as a finite one off the real line
            // is (https://github.com/asc-community/AngouriMath/issues/2804). sinh(ln(-x^2)) at 0 is +oo from each side,
            // and was NaN. https://github.com/asc-community/AngouriMath/issues/2807
            bool AnInfinityAgreedOffTheRealLine(Entity agreed)
                => agreed.Evaled is Complex { IsFinite: false, IsNaN: false }
                   && expr.Nodes.Any(node => node is Powf(_, var exponent) && exponent.ContainsNode(x) && !IsRealOnBothSides(node, x, dest))
                   && (IsNotRealBeside(expr, x, dest, ApproachFrom.Left) || IsNotRealBeside(expr, x, dest, ApproachFrom.Right));

            Entity? DescendComparingSides(ApproachFrom oneSide)
            {
                if (WithStepsAtTheirLimits(expr, x, dest, oneSide) is not { } stepped)
                    return null;
                (comparingSides, comparedRoot) = (true, stepped);
                try { return stepped.ComputeLimitDivideEtImpera(x, dest, oneSide); }
                finally { (comparingSides, comparedRoot) = (false, null); }
            }
        }

        /// <summary>
        /// Whether <paramref name="expr"/> has no value throughout one side of a finite <paramref name="dest"/> and is
        /// not known to have none on the other.
        /// </summary>
        /// <remarks>
        /// That side has no limit, and a two-sided limit is not thereby NaN: whether it is the other side's limit is a
        /// convention about limits over a domain, not something the library has settled, and the two-sided limit is
        /// left undecided as it is where a real codomain withdraws one side. 0^x at 0 is 0 from the right and has no
        /// value on the left. https://github.com/asc-community/AngouriMath/issues/2859
        /// </remarks>
        internal static bool HasAValueOnOneSideOnly(Entity expr, Variable x, Entity dest)
        {
            var domain = expr.DomainCondition;
            return (HoldsNearReadingParts(domain, x, dest, ApproachFrom.Left) is false)
                   != (HoldsNearReadingParts(domain, x, dest, ApproachFrom.Right) is false);
        }

        /// <summary>
        /// Whether <paramref name="limit"/> evaluates to a number whose real and imaginary parts are both infinite, which
        /// is no answer: it says the modulus grows and not in which direction, since which part dominates is a
        /// comparison of rates the arithmetic of the two infinities does not make. Left as the answer, e^x + sqrt(-x)
        /// at <c>+oo</c> was <c>+oo + +ooi</c>, where it is <c>+oo</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2707
        /// </summary>
        internal static bool HasNoDirection(Entity limit)
            => limit.Evaled is Complex { RealPart: { IsFinite: false } real, ImaginaryPart: { IsFinite: false } imaginary }
               && !real.IsNaN && !imaginary.IsNaN;

        /// <summary>
        /// Whether <paramref name="limit"/> is one of the infinities <c>+oo</c>, <c>-oo</c>, <c>+ooi</c> and <c>-ooi</c>,
        /// and the values of <paramref name="expr"/> on a side approached do not point along its axis.
        /// </summary>
        /// <remarks>
        /// A part's limit read at the destination drops the bounded part an infinity there has, and a function of it turns
        /// that part into a direction: arctan(-i + (1 + i) x^2) at 0 tends to -ooi with the real part pi/8, and the
        /// sine of it grows along e^(-3 pi i/8), where the sine of -ooi is -ooi. Whichever reading answers it, the values
        /// on the way say which direction it is, and a direction off the axes is one the library does not write.
        /// https://github.com/asc-community/AngouriMath/issues/2807
        /// </remarks>
        private static bool PointsOffTheAxisOfItsInfinity(Entity expr, Variable x, Entity dest, ApproachFrom side, Entity limit)
        {
            if (limit.Evaled is not Complex { IsFinite: false, IsNaN: false } infinity || dest.Evaled is not Real { IsNaN: false } at)
                return false;
            foreach (var oneSide in Sides(dest, side))
            {
                var towardsInfinity = at.IsFinite
                    ? expr.Substitute(x, oneSide is ApproachFrom.Left ? dest - 1 / x : dest + 1 / x)
                    : at.IsNegative ? expr.Substitute(x, -x) : expr;
                if (PointsOffTheAxisOf(towardsInfinity, x, infinity))
                    return true;
            }
            return false;
        }

        internal static Entity? ComputeLimitImpl(Entity expr, Variable x, Entity dist, ApproachFrom side)
            => ComputeLimitAsWritten(expr, x, dist, side) is { } limit ? AsTheFormItIs(limit, x) : null;

        private static Entity? ComputeLimitAsWritten(Entity expr, Variable x, Entity dist, ApproachFrom side) => dist switch
        {
            _ when !expr.ContainsNode(x) => expr,
            // avoid NaN values as non finite numbers
            { IsNaN: true } => MathS.NaN,
            // if x -> -oo just make -x -> +oo
            Real { IsFinite: false, IsNegative: true } => SimplifyAndComputeLimitToInfinity(expr.Substitute(x, -x), x),
            // compute limit for x -> +oo
            Real { IsFinite: false, IsNegative: false } => SimplifyAndComputeLimitToInfinity(expr, x),
            Complex { IsFinite: false } =>
                throw new LimitOperationNotSupportedException($"Complex infinities are not supported in limits: lim({x} -> {dist}) {expr}"),
            _ => SimplifyAndComputeLimitToInfinity(side switch
            {
                // lim(x -> 3-) x <=> lim(x -> 0+) 3 - x <=> lim(x -> +oo) 3 - 1 / x
                ApproachFrom.Left => expr.Substitute(x, dist - 1 / x),
                // lim(x -> 3+) x <=> lim(x -> 0+) 3 + x <=> lim(x -> +oo) 3 + 1 / x
                ApproachFrom.Right => expr.Substitute(x, dist + 1 / x),
                _ => throw new System.ArgumentOutOfRangeException(nameof(side), side,
                    $"Only {ApproachFrom.Left} and {ApproachFrom.Right} are supported.")
            }, x)
        };
    }
}