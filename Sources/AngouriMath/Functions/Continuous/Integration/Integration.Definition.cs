//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Convenience;
using AngouriMath.Core.Transformations;
using AngouriMath.Extensions;
using AngouriMath.Functions.Algebra;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        /// <summary>
        /// Integrates indefinitely the given expression over the `x` variable, if can.
        /// May return an unresolved <see cref="Integralf"/> node.
        /// </summary>
        /// <param name="x">Over which variable to integrate</param>
        /// <returns>
        /// An integrated expression. It might remain the same or be transformed into nodes with no integrals.
        /// </returns>
        /// <remarks>
        /// The antiderivative is inner-simplified before it is returned, as the definite
        /// overload below has always done. Without it the answer kept branches whose guard
        /// was a comparison of two literals -- <c>1/sqrt(x^2 - 1)</c> came back as a
        /// three-branch piecewise on <c>1 * 1 ^ 2</c>, two of them dead -- and a caller that
        /// inspects the answer rather than evaluating it saw all three. `Piecewise` already
        /// drops a branch whose guard is decidably false; nothing was asking it to.
        /// https://github.com/asc-community/AngouriMath/issues/772
        /// <para>
        /// Under <see cref="AngouriMath.Core.Domain.Real"/> a sum over the roots of a polynomial is written with its real
        /// roots apart, so that it is real where the integrand is: see
        /// <see cref="Functions.Algebra.RothsteinTrager.WithTheRealRootsApart"/>.
        /// </para>
        /// <para>
        /// And under it an answer off the real line by a constant where the integrand is real is made real there: see
        /// <see cref="Functions.Algebra.RealWhereTheIntegrandIsReal"/>.
        /// </para>
        /// </remarks>
        public Entity Integrate(Variable x) =>
            Transformation.Integration(x).Apply(this).Output is { } written
            && Functions.Algebra.RealWhereTheIntegrandIsReal.Of(Functions.Algebra.RothsteinTrager.WithTheRealRootsApart(written, x), this, x)
                is var antiderivative
            ? antiderivative + (antiderivative.VarsAndConsts.Contains("C") ? Variable.CreateUnique(antiderivative, "C") : "C")
            : new Integralf(this, x, null);
        /// <summary>
        /// Integrates definitely the given expression over the `x` variable, if can.
        /// May return an unresolved <see cref="Integralf"/> node.
        /// </summary>
        /// <param name="x">Over which variable to integrate</param>
        /// <param name="from">The lower bound for integrating</param>
        /// <param name="to">The upper bound for integrating</param>
        /// <returns>
        /// An integrated expression. It might remain the same or be transformed into nodes with no integrals.
        /// </returns>
        public Entity Integrate(Variable x, Entity from, Entity to) =>
            // A sign of an argument off the real line whose phase is the same all over the range is that phase there,
            // and is integrated as the constant it is. Through the rules it was not: sgn(u)^2 is 1 only for a real u, and
            // sgn(sqrt(x))^2 over [-2, -1] was 1 where it is -1; and at a bound where u is 0, e^x sgn(sqrt(1 - x^2)) over
            // [-2, -1] was -i/e^2 through sgn(0), where it is i (1/e - 1/e^2).
            // https://github.com/asc-community/AngouriMath/issues/2791
            WithItsConstantPhasesTaken(this, x, from, to) is { } constantPhases
            ? constantPhases.Integrate(x, from, to) is var integral && !integral.Nodes.Any(node => node is Integralf)
                ? integral
                : new Integralf(this, x, (from, to))
            : InLowestTermsOverTheRange(this, x) is { } reduced && reduced.Integrate(x, from, to) is var ofTheReduced
                && !ofTheReduced.Nodes.Any(node => node is Integralf)
            ? ofTheReduced
            // An integrand that can jump -- a piecewise whose conditions mention x, a floor or a
            // ceiling of x -- never goes through an antiderivative between two bounds: the rules
            // integrate it with the case or the step taken for a constant, which is right
            // between two jumps and wrong across one. (x - floor(x))^2 from 0 to 4 came back as
            // 0 that way, where it is 4/3, and the tent map over [0, 1] as 1, where it is 1/2.
            // It is split at the jumps instead, and where that cannot be done it is left as
            // written. See BreakpointIntegration.
            : Functions.Algebra.BreakpointIntegration.HasABreak(this, x)
            ? Functions.Algebra.BreakpointIntegration.Split(this, x, from, to) ?? new Integralf(this, x, (from, to))
            : (!HoldsAModulusOffTheRealLine(this, x, from, to) && Transformation.Integration(x).Apply(this).Output is { } antiderivative
                && !IsConditionedAwayInside(antiderivative, this, x, from, to)
                ? WithAParameterAtAnInfiniteBound(this, antiderivative, x, from, to, AcrossTheRange(antiderivative, x, from, to, integrand: this))
                : null)
                // Where there is no antiderivative to take it through, an integrand holding abs(u) is split where u
                // changes sign. https://github.com/asc-community/AngouriMath/issues/2605
                // That reads abs(u) as u or -u, which it is only for a real u: abs(arcsin(x)) over [0, 2] was
                // 2.1416 - 0.9019i where it is 2.4025. https://github.com/asc-community/AngouriMath/issues/2715
                ?? (HoldsAModulusOffTheRealLine(this, x, from, to) ? null
                    : Functions.Algebra.BreakpointIntegration.AcrossTheSignsOfAbs(this, x, from, to))
                ?? ThroughTheParts(this, x, from, to)
                // ln(x) R(x) over [0, +oo) with R(1/x)/x^2 = R(x) is its own negative under x -> 1/x, and so 0, where it
                // converges. https://github.com/asc-community/AngouriMath/issues/2638
                ?? Functions.Algebra.InversionSymmetry.OverTheHalfLine(this, x, from, to)
                ?? Reflected(this, x, from, to)
                ?? new Integralf(this, x, (from, to));

        /// <summary>
        /// The quotient <paramref name="expr"/>, of polynomials with a symbol in them, without their common factor in
        /// <paramref name="x"/>, or <see langword="null"/> where they have none.
        /// </summary>
        /// <remarks>
        /// The two differ at the zeros of the factor alone, which are isolated where one of its coefficients is a number, so
        /// they have one integral. A zero of the factor is no pole, and the condition that keeps the poles out of the range
        /// kept it out as well: <c>(x - a)/(x^2 - a^2)</c> over <c>[0, 1]</c> had no value at <c>a = 1/2</c>, where it is
        /// <c>ln(3)</c>. https://github.com/asc-community/AngouriMath/issues/3145
        /// </remarks>
        private static Entity? InLowestTermsOverTheRange(Entity expr, Variable x)
        {
            if (expr is not Divf(var above, var below) || !above.ContainsNode(x) || !below.ContainsNode(x)
                || !expr.Vars.Any(variable => variable != x)
                || !Functions.PolynomialGcd.TryCancel(above, below, out var cancelled)
                || cancelled is not Providedf(Divf(var top, var bottom), Notf(Equalsf(var factor, _)))
                || !Coefficients(factor).Any(static term => term.Value.Evaled is Number.Complex { IsZero: false }))
                return null;
            // Its sign is chosen with that of the factor, and ln(-1 - a) - ln(-a) says less than ln(1 + a) - ln(a).
            var isTurned = bottom.Evaled is Real { IsNegative: true } || Coefficients(bottom).OrderByDescending(static term => term.Key).Select(static term => term.Value.Evaled)
                .OfType<Real>().FirstOrDefault(static value => !value.IsZero) is { IsNegative: true };
            return (isTurned ? (-top).Expand() / (-bottom).Expand() : top / bottom).InnerSimplified;

            IEnumerable<KeyValuePair<EInteger, Entity>> Coefficients(Entity polynomial)
                => polynomial.ContainsNode(x) && TreeAnalyzer.TryGetPolynomial(polynomial, x, out var monomials)
                    ? monomials : Enumerable.Empty<KeyValuePair<EInteger, Entity>>();
        }

        /// <summary>
        /// The integral down to <c>-oo</c> as the integral of <c>f(-t)</c> up to <c>+oo</c>, which it is exactly: the
        /// integral of <c>f</c> over <c>(-oo, b]</c> is that of <c>f(-t)</c> over <c>[-b, +oo)</c>, and over the line it
        /// is the two halves split at 0. <see langword="null"/> where a bound is not <c>-oo</c> or a half is not found.
        /// </summary>
        /// <remarks>
        /// An antiderivative's sum over roots, <c>sum(c(r) ln(x - r))</c>, is taken at <c>+oo</c> through the
        /// Euler–Jacobi identity, but at <c>-oo</c> each <c>ln(x - r)</c> nears the cut of the logarithm from a side that
        /// depends on the sign of <c>Im r</c>, which a root found to a hundred digits does not decide for a real root. So
        /// the bound had no value, and <c>1/(x^3 + 3x - 1)</c> over <c>(-oo, -1]</c> was left unevaluated where its
        /// mirror over <c>[1, +oo)</c> was answered. Reflected, the range ends at <c>+oo</c>, where no side is asked.
        /// Asked only after every other route has declined.
        /// https://github.com/asc-community/AngouriMath/issues/2646
        /// </remarks>
        private static Entity? Reflected(Entity expr, Variable x, Entity from, Entity to)
        {
            if (from.Evaled is not Number.Real { EDecimal: var lower } || !lower.IsNegativeInfinity()
                || to.Evaled is not Number.Real { EDecimal: var upper } || upper.IsNegativeInfinity() || upper.IsNaN())
                return null;
            // Simplified, so that (-x)^3, which the integrator does not read as a polynomial, is -x^3.
            var mirrored = expr.Substitute(x, -x).Simplify();
            if (upper.IsPositiveInfinity())
            {
                var left = mirrored.Integrate(x, Integer.Zero, to);
                var right = expr.Integrate(x, Integer.Zero, to);
                return left.Nodes.Any(node => node is Integralf) || right.Nodes.Any(node => node is Integralf) || TheirInfinitiesCancel(left, right)
                    ? null
                    : InOneDirection(left, right) ?? left + right;
            }
            var reflected = mirrored.Integrate(x, (-to).InnerSimplified, Number.Real.PositiveInfinity);
            return reflected.Nodes.Any(node => node is Integralf) ? null : reflected;
        }

        /// <summary>
        /// <c>F(b) - F(a)</c> through <paramref name="antiderivative"/>, taken piece by piece
        /// where it breaks between the bounds, or <see langword="null"/> where a piece's limit at
        /// a break is not decided.
        /// </summary>
        /// <remarks>
        /// At each break the piece below takes its limit from the left and the piece above from
        /// the right, so a jump in the antiderivative is not counted and a pole is: <c>1/x^2</c>
        /// over <c>[-1, 1]</c> is <c>+oo</c>, and <c>1/x</c> over the same range, whose pieces are
        /// <c>-oo</c> and <c>+oo</c>, has no value. Where the breaks cannot all be listed there is no
        /// answer, but for an antiderivative with a period (see <see cref="PeriodByPeriod"/>) or one with no
        /// pole as a function of one argument (see <see cref="ThroughOneArgument"/>). Where a
        /// bound is not a number, or a break depends on a parameter, the antiderivative is taken at the
        /// bounds, less its jumps between them and provided that no pole is there (see
        /// <see cref="WithItsSymbolicBreaks"/>).
        /// https://github.com/asc-community/AngouriMath/issues/1508
        /// </remarks>
        private static Entity? AcrossTheRange(Entity antiderivative, Variable x, Entity from, Entity to, Entity? given = null, Entity? integrand = null)
        {
            // Case by case where the cases are on the parameters, so that the breaks of each are found in it: 1/(t^2 + y^2)
            // is 1/t^2 at y = 0, whose antiderivative -1/t has a pole at 0, and the logarithm of the case y^2 < 0, whose
            // zeros cannot be listed, hid it when the antiderivative was read whole -- the integral over [-1, 1] was -2
            // there. https://github.com/asc-community/AngouriMath/issues/2461
            if (antiderivative is Piecewise piecewise && piecewise.Cases.All(@case => !@case.Predicate.ContainsNode(x)))
            {
                var cases = new List<Providedf>();
                foreach (var @case in piecewise.Cases)
                {
                    // Its breaks are placed where the case holds, which is where its predicate does and no earlier one's.
                    var here = cases.Aggregate(given is null ? @case.Predicate : given & @case.Predicate,
                        (all, earlier) => all & new Notf(earlier.Predicate));
                    var across = AcrossTheRange(@case.Expression, x, from, to, here, integrand);
                    if ((across is { IsNaN: false } ? across : AtItsParameter(@case) ?? across) is not { } value)
                        return null;
                    cases.Add(new Providedf(value, @case.Predicate));
                }
                return new Piecewise(cases);

                // The case of one value of a parameter, with that written for it: x ln(x^2 + a) - 2 x - 2 a/x, of 4 a = 0, was
                // not taken to 0, where 2 a/x is nothing at a = 0.
                Entity? AtItsParameter(Providedf @case)
                    => @case.Predicate is Equalsf(var left, Number.Integer { IsZero: true }) && left.Vars.Distinct().Where(static name => !name.IsConstant).ToList() is { Count: 1 } names
                        && TreeAnalyzer.TryGetPolyLinear(left, names[0], out var slope, out var intercept) && slope.Evaled is Number.Real { IsFinite: true, IsZero: false }
                        && (-intercept / slope).InnerSimplified is Number.Rational only
                        && (from.Substitute(names[0], only).InnerSimplified, to.Substitute(names[0], only).InnerSimplified) is var (start, end)
                            ? start == end && start is Number.Real { IsFinite: true } ? Number.Integer.Zero
                                : AcrossTheRange(@case.Expression.Substitute(names[0], only).InnerSimplified, x, start, end, given,
                                    integrand?.Substitute(names[0], only).InnerSimplified) : null;
            }
            // https://github.com/asc-community/AngouriMath/issues/3246
            var taken = new System.Lazy<Entity?>(() => AcrossTheRangeOfACase(antiderivative, x, from, to, given, integrand));
            if (WhereNothingStepsAtItsCut(antiderivative, x, from, to, given, taken) is not { } uncrossed)
                return null;
            var found = taken.Value;
            // In one condition: a value with two is not read up to an infinite bound.
            return found is null or { IsNaN: true } || uncrossed == Boolean.True ? found
                : found is Providedf(var inner, var under) ? new Providedf(inner, under & uncrossed) : new Providedf(found, uncrossed);
        }

        /// <summary><see cref="AcrossTheRange"/> for an antiderivative that is not in cases on the parameters.</summary>
        private static Entity? AcrossTheRangeOfACase(Entity antiderivative, Variable x, Entity from, Entity to, Entity? given, Entity? integrand)
        {
            var (lower, upper) = (from.Evaled as Number.Real, to.Evaled as Number.Real);
            if (lower is { IsNaN: true } || upper is { IsNaN: true })
                (lower, upper) = (null, null);
            if (lower is not null && upper is not null && lower != upper && HoldsCasesOn(antiderivative, x))
                return CaseByCase(antiderivative, x, from, to, lower, upper, given);
            if (antiderivative.Nodes.Any(node => node is Piecewise cases && cases.Cases.Any(@case => @case.Predicate.ContainsNode(x))))
            {
                if (WithItsCasesJoined(antiderivative, x) is not { } joined)
                    return null;
                antiderivative = joined;
            }
            var asFound = antiderivative;
            if ((lower is null || upper is null) && MayHoldAModulusOffTheRealLine(antiderivative, x))
                return null;
            if (lower is not null && upper is not null)
            {
                var (bottom, top) = lower < upper ? (lower, upper) : (upper, lower);
                if (HoldsAModulusOffTheRealLine(antiderivative, x, bottom, top))
                    return null;
                antiderivative = WithRealLogarithms(antiderivative, x, bottom, top);
            }
            // Where an argument off the real line crosses a branch cut, or may, the antiderivative jumps there although the
            // integrand does not. Between bounds that are not numbers any crossing is one that cannot be placed.
            // https://github.com/asc-community/AngouriMath/issues/2460
            if (AntiderivativeBreaks.CutCrossings(antiderivative, x,
                    lower is null || upper is null ? null : lower < upper ? lower : upper,
                    lower is null || upper is null ? null : lower < upper ? upper : lower) is not { } crossings)
                return null;
            var (nearingTheTop, nearingTheBottom) = lower == upper && lower is not null ? (antiderivative, antiderivative)
                : lower is null || upper is null ? (TakenFromInside(antiderivative, x, to, from), TakenFromInside(antiderivative, x, from, to))
                : (antiderivative, antiderivative);
            if (lower is null || upper is null || lower == upper)
                return AtTheBoundOrBesideIt(nearingTheTop, x, to, from, continuousInside: false, out var topIsBesideItsBreaks) is { } atTheTop
                    && AtTheBoundOrBesideIt(nearingTheBottom, x, from, to, continuousInside: false, out var bottomIsBesideItsBreaks) is { } atTheBottom
                    ? InOneDirection(atTheTop, -atTheBottom)
                        // A bound the antiderivative steps at is taken to its limit from inside the range, and on the condition
                        // that no other break is between the bounds, so there is no jump left to take off: sqrt(1 - cos(x)) over
                        // [0, a] was 4 sqrt(2) less than it is for a < 0. https://github.com/asc-community/AngouriMath/issues/3075
                        ?? (lower == upper && lower is not null || topIsBesideItsBreaks || bottomIsBesideItsBreaks ? atTheTop - atTheBottom
                            : WithItsSymbolicBreaks(antiderivative, x, from, to, atTheTop - atTheBottom, given,
                                !ReferenceEquals(nearingTheBottom, antiderivative), !ReferenceEquals(nearingTheTop, antiderivative), integrand))
                    : null;
            var (lowest, highest) = lower < upper ? (lower, upper) : (upper, lower);
            // The multiples of pi that x^4 - x passes are roots of quartics in x, and numbers in x^4 - x.
            // https://github.com/asc-community/AngouriMath/issues/3073
            if (AntiderivativeBreaks.HoldsAPeriodicFunctionOfACurve(antiderivative, x)
                && ThroughOneArgument(antiderivative, x, from, to, lower, upper) is { } throughOneArgument)
                return throughOneArgument;
            var breaks = AntiderivativeBreaks.Inside(antiderivative, x, lowest, highest);
            // A logarithm taken of its argument's modulus breaks where the argument is zero or has a pole, which the
            // antiderivative as found breaks at too; its breaks are kept, so that the modulus can hide none of them.
            if (!ReferenceEquals(asFound, antiderivative) && breaks is not null)
                breaks = AntiderivativeBreaks.Inside(asFound, x, lowest, highest) is { } asFoundBreaks
                    ? breaks.Concat(asFoundBreaks).GroupBy(@break => @break.Value).Select(group => group.First())
                        .OrderBy(@break => @break.Value.EDecimal).ToList()
                    : null;
            // A power with a symbol in its exponent breaks at the zeros of its base where the exponent is negative.
            // https://github.com/asc-community/AngouriMath/issues/3074
            if (breaks is not null && AntiderivativeBreaks.MayBreakAtAPowerWithASymbol(antiderivative, x, lowest, highest))
                breaks = null;
            if (AcrossTheCuts(antiderivative, x, crossings, lowest, highest, breaks) is not { } acrossTheCuts)
                return null;
            if (lower > upper)
                acrossTheCuts = -acrossTheCuts;
            // Added only where a cut was crossed, so that an answer with none is written as it was.
            Entity WithTheCuts(Entity value) => crossings.Count > 0 ? value + acrossTheCuts : value;
            // A periodic integrand's breaks are listed over one period, however many the range holds, and an antiderivative
            // in no other symbol whose breaks cannot be listed is not shown to be continuous across the range:
            // (e^x - 3)/(e^x - 3x)^2 over [0, 1] was 4.55, across a double pole.
            // https://github.com/asc-community/AngouriMath/issues/3073
            if (breaks is null && !antiderivative.FreeVariables.Any(variable => variable != x && antiderivative.Vars.Contains(variable)))
                return PeriodByPeriod(antiderivative, x, from, to, lower, upper) ?? ThroughOneArgument(antiderivative, x, from, to, lower, upper);
            // A sign whose argument's zeros are of a kind that is listed, but were not listed in this range -- too many,
            // or infinitely many -- jumps at them uncounted: e^(-x) abs(sin(x)) over [0, +oo), whose antiderivative holds
            // sgn(sin(x)), was 0. One whose zeros are of no kind that is listed is left to the antiderivative as before:
            // sgn(sin(x^2)) x integrates to arctan(tan(x^2/2)) sgn(sin(x^2)), which is continuous.
            // https://github.com/asc-community/AngouriMath/issues/2714
            if (breaks is null && antiderivative.Nodes.Any(node => node is Signumf(var argument) && argument.ContainsNode(x)
                    && AntiderivativeBreaks.ZerosOf(argument, x, Integer.Zero, Integer.One, new List<(Entity At, Number.Real Value)>())))
                return null;
            // Nor does a sum over roots, sum(c(r) ln(u - r)), at the breaks of u: sin(x/2)^2/(5/4 + sin(3x/2)), whose
            // antiderivative has one with u = tan(x/4), integrated to 0 over [0, 8 pi] where it is 16 pi/3.
            // https://github.com/asc-community/AngouriMath/issues/2868
            if (breaks is null && antiderivative.Nodes.Any(node => node is SumOverSetf sum && sum.ContainsNode(x)
                    && AntiderivativeBreaks.ArgumentOfTheRoots(sum, x) != x))
                return null;
            if (breaks is null)
                // A break could not be listed, and no point is known to have none between it and a bound.
                return AtTheBound(antiderivative, x, to, from, continuousInside: false) is { } atTheTop
                    && AtTheBound(antiderivative, x, from, to, continuousInside: false) is { } atTheBottom
                    ? InOneDirection(atTheTop, -atTheBottom)
                        ?? WithItsSymbolicBreaks(antiderivative, x, from, to, WithTheCuts(atTheTop - atTheBottom), given, integrand: integrand)
                    : null;
            if (breaks.Count == 0)
                // A range the antiderivative was read to be continuous across.
                return Settled(AtTheBound(FromInside(antiderivative, x, upper, lower), x, to, from, continuousInside: true) is { } atTheTop
                    && AtTheBound(FromInside(antiderivative, x, lower, upper), x, from, to, continuousInside: true) is { } atTheBottom
                    ? InOneDirection(atTheTop, -atTheBottom)
                        // The points where an arctangent with a symbol in its argument is unbounded are not among the breaks.
                        // https://github.com/asc-community/AngouriMath/issues/3133
                        ?? (antiderivative.Nodes.Any(node => MayPassTheEndsOfItsCut(node, x, hasLetterBounds: false))
                            ? WithItsSymbolicBreaks(antiderivative, x, from, to, WithTheCuts(atTheTop - atTheBottom), given, integrand: integrand) : WithTheCuts(atTheTop - atTheBottom))
                    : null);
            if (lower > upper)
                breaks.Reverse();
            // Not across a break of an antiderivative in the incomplete gamma function: see AtTheBound.
            if (HoldsAnIncompleteGammaFunction(antiderivative)
                || AtTheBound(FromInside(antiderivative, x, lower, breaks[0].Value), x, from, to, continuousInside: true) is not { } atTheStart)
                return null;
            var total = WithTheCuts(-atTheStart);
            var pieces = new List<Entity> { -atTheStart };
            List<(Entity At, Number.Real Value)>? breaksOverTheReals = null;
            foreach (var (at, value) in breaks)
            {
                // Approached from the side the range comes from, then left on the other.
                var (arriving, leaving) = lower < upper ? (ApproachFrom.Left, ApproachFrom.Right) : (ApproachFrom.Right, ApproachFrom.Left);
                // Through the cache of the limits at a bound: an undecided limit at a break was taken again by every
                // candidate Simplify tried, at seconds each, and with a parameter in the antiderivative they are undecided
                // often -- the integral of 1/(a + sin(x)) over [0, 2 pi], whose antiderivative has a case for each sign of
                // a^2 - 1 and a pole of tan(x/2) at pi in each, did not finish. Not under its budget: a limit at a break
                // can take more limits than one at a bound and still be decided, as the antiderivative of
                // 1/((1 + x^2)^(1/3) (9 + x^2)) at 0 does. https://github.com/asc-community/AngouriMath/issues/2658
                if (WithTheRootSumsBeside(antiderivative, x, at, arriving) is not { } arrivingAt
                    || WithTheRootSumsBeside(antiderivative, x, at, leaving) is not { } leavingAt)
                    return null;
                // Over the complex numbers at a point where something off the real line is zero: over the reals the limit of
                // (x + 1) arctan(sqrt(-2 - x)) at -1, where sqrt(-2 - x) is i, is not decided.
                // https://github.com/asc-community/AngouriMath/issues/3227
                using var _ = MathS.Settings.Codomain.Set(MathS.Settings.Codomain.Value is Domain.Real
                    && !(breaksOverTheReals ??= AntiderivativeBreaks.Inside(antiderivative, x, lowest, highest, overTheReals: true) ?? breaks).Any(@break => @break.Value == value)
                    ? Domain.Complex : MathS.Settings.Codomain.Value);
                var before = LimitAtTheBound(arrivingAt, x, at, arriving, budgeted: false);
                var after = LimitAtTheBound(leavingAt, x, at, leaving, budgeted: false);
                if (before.Nodes.Any(node => node is Limitf) || after.Nodes.Any(node => node is Limitf))
                    return null;
                total += before - after;
                pieces.Add(before);
                pieces.Add(-after);
            }
            if (AtTheBound(FromInside(antiderivative, x, upper, breaks[breaks.Count - 1].Value), x, to, from, continuousInside: true) is not { } atTheEnd)
                return null;
            pieces.Add(atTheEnd);
            return Settled(InOneDirection(pieces.ToArray()) ?? total + atTheEnd);

            Entity? Settled(Entity? answer)
                => AgainstItsValuesBesideTheBounds(answer, antiderivative, x, lower, upper, breaks, acrossTheCuts,
                    AcrossTheCuts(antiderivative, x, crossings.Where(crossing => crossing.Value > lowest && crossing.Value < highest).ToList(),
                        lowest, highest, breaks) is { } inside ? lower > upper ? -inside : inside : Number.Integer.Zero);
        }

        /// <summary>
        /// <paramref name="answer"/>, the integral through an <paramref name="antiderivative"/> that is off the real line in
        /// the range, where it agrees with the values of the antiderivative next to the bounds and the breaks; the answer
        /// taken again through logarithms with their phase there written out where that agrees; and <see langword="null"/>
        /// where neither does.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A limit that is infinite is an infinity in a direction, and keeps no finite part beside it: <c>ln(-x)</c> at
        /// <c>+oo</c> is <c>+oo</c>, where it is <c>ln(x) + i pi</c>. So the integral of <c>sqrt(x)/(x - 1)</c> over
        /// <c>[-1, 1]</c> was <c>-oo - 3.5708i</c>, <c>i pi</c> less than it is, through
        /// <c>ln((sqrt(x) - 1)/(sqrt(x) + 1))</c>, whose argument is negative on the way to 1. With the logarithm written as
        /// <c>ln((1 - sqrt(x))/(sqrt(x) + 1)) + i pi</c> there, the limit keeps the <c>i pi</c>, and it is
        /// <c>-oo - 0.4292i</c>. Under another function the phase decides the sign: <c>Ei(-ln(1/x))</c> goes to <c>-oo</c>
        /// with <c>x</c>, since <c>e^(i pi)</c> is -1, and the integral of <c>1/ln(1/x)</c> over <c>(-oo, -1]</c> was
        /// <c>+oo</c> where it is <c>-oo</c>.
        /// </para>
        /// <para>
        /// The values are read at two distances from each bound and break. A part agrees where it is next to the value at
        /// the smaller distance, or clearly nearer to it there than at the larger one, as beside a limit approached like
        /// <c>1/ln(x)</c>. Where a part of the values grows beside an infinity in the other, the answer is that infinity,
        /// which is its direction, with no finite part: that of <c>arcsin(x)</c> over <c>[0, +oo)</c> was
        /// <c>-1 - +ooi</c>, and its real part goes to <c>+oo</c> as well.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </para>
        /// </remarks>
        private static Entity? AgainstItsValuesBesideTheBounds(Entity? answer, Entity antiderivative, Variable x, Number.Real from, Number.Real to,
            List<(Entity At, Number.Real Value)>? breaks, Entity acrossTheCuts, Entity acrossTheCutsInside)
        {
            if (answer?.Evaled is not Number.Complex { IsNaN: false } || antiderivative.Vars.Any(variable => variable != x)
                || TreeAnalyzer.IsRealValued(antiderivative, x))
                return answer;
            var up = from < to;
            // Where the antiderivative is approached, the side it is approached from, whether it is added there, and the
            // next point it is not read across.
            var approached = new List<(Entity At, Number.Real Value, bool FromAbove, bool Added, Number.Real Next)>();
            var (start, startValue) = ((Entity)from, from);
            foreach (var (at, value) in breaks ?? new())
            {
                approached.Add((start, startValue, up, false, value));
                approached.Add((at, value, !up, true, startValue));
                (start, startValue) = (at, value);
            }
            approached.Add((start, startValue, up, false, to));
            approached.Add((to, to, !up, true, startValue));
            if (Beside(false) is not { } far || Beside(true) is not { } near || IsNoise(far.ImaginaryPart, far) && IsNoise(near.ImaginaryPart, near))
                return answer;
            if (Agreeing(answer) is { } agreeing)
                return agreeing;
            Entity again = acrossTheCuts;
            var pieces = new List<Entity>();
            foreach (var (at, value, fromAbove, added, next) in approached)
            {
                var (turned, constant) = WithItsPhasesTakenOut(antiderivative, x, at, fromAbove);
                if (AtTheBound(FromInside(turned, x, value, next), x, at, next, continuousInside: true) is not { } piece || piece.Nodes.Any(node => node is Limitf))
                    return null;
                if (constant != Integer.Zero)
                    piece += constant;
                pieces.Add(added ? piece : -piece);
                again += pieces[pieces.Count - 1];
            }
            return Agreeing(InOneDirection(pieces.ToArray()) ?? (acrossTheCuts == Integer.Zero ? Sumf.Sum(pieces) : again));

            Number.Complex? Beside(bool nearer)
            {
                Entity sum = acrossTheCutsInside;
                foreach (var (at, value, fromAbove, added, _) in approached)
                {
                    var there = antiderivative.Substitute(x, PointBeside(at, fromAbove, nearer));
                    sum += added ? there : -there;
                }
                return sum.Evaled is Number.Complex { IsFinite: true, IsNaN: false } finite ? finite : null;
            }

            Entity? Agreeing(Entity given)
            {
                if (given.Evaled is not Number.Complex { IsNaN: false } value)
                    return null;
                var (real, imaginary) = (value.RealPart.EDecimal, value.ImaginaryPart.EDecimal);
                if (real.IsFinite && imaginary.IsFinite || real.IsInfinity() && imaginary.IsInfinity())
                    return Tends(real, far.RealPart, near.RealPart) && Tends(imaginary, far.ImaginaryPart, near.ImaginaryPart) ? given : null;
                var (infinite, finite) = real.IsInfinity() ? (real, imaginary) : (imaginary, real);
                var ((infiniteFar, infiniteNear), (finiteFar, finiteNear)) = real.IsInfinity()
                    ? ((far.RealPart, near.RealPart), (far.ImaginaryPart, near.ImaginaryPart))
                    : ((far.ImaginaryPart, near.ImaginaryPart), (far.RealPart, near.RealPart));
                if (!Tends(infinite, infiniteFar, infiniteNear))
                    return null;
                if (Tends(finite, finiteFar, finiteNear))
                    return given;
                // With nothing beside it where that part goes to 0: over [-1, 0] the real part of 1/(x sqrt(x - 1)) is 0, and
                // that of its integral was -pi, by arctan(sqrt(x - 1)) at -1, whose limit at 0 is an infinity alone.
                return IsNoise(finiteFar, far) && IsNoise(finiteNear, near)
                    || Tends(finiteNear.IsNegative ? EDecimal.NegativeInfinity : EDecimal.PositiveInfinity, finiteFar, finiteNear, clearly: true)
                    ? real.IsInfinity() ? value.RealPart : (value.ImaginaryPart * MathS.i).InnerSimplified : null;
            }

            static bool Tends(EDecimal limit, Number.Real far, Number.Real near, bool clearly = false)
            {
                if (limit.IsInfinity())
                    return near.EDecimal.Sign == limit.Sign && near.EDecimal.Abs().CompareTo(far.EDecimal.Abs().Multiply(EDecimal.FromString(clearly ? "1.2" : "1.01"))) > 0;
                var (offFar, offNear) = (far.EDecimal.Subtract(limit).Abs(), near.EDecimal.Subtract(limit).Abs());
                return offNear.CompareTo(EDecimal.Create(1, -6).Multiply(EDecimal.Max(limit.Abs(), EDecimal.One))) <= 0
                    || offNear.CompareTo(offFar.Multiply(EDecimal.FromString("0.75"))) < 0;
            }

            static bool IsNoise(Number.Real part, Number.Complex value)
                => part.EDecimal.Abs().CompareTo(EDecimal.Max(EDecimal.Create(1, -20), value.Abs().EDecimal.Multiply(
                    EDecimal.Create(1, 10 - MathS.Settings.DecimalPrecisionContext.Value.Precision.ToInt32Checked())))) <= 0;
        }

        /// <summary>
        /// A point next to <paramref name="at"/>, <c>10^-20</c> of its size from it or <c>10^-40</c>; for an infinite one, a
        /// thousand or a million, which an exponential still has a value at.
        /// </summary>
        private static Entity PointBeside(Entity at, bool fromAbove, bool nearer)
        {
            if (at.Evaled is not Number.Real { EDecimal: { IsFinite: true } value })
                return Integer.Create(fromAbove ? -1 : 1) * (nearer ? 1000000 : 1000);
            var size = EDecimal.Max(value.Abs(), EDecimal.One).RoundToPrecision(EContext.ForPrecision(1));
            Entity aside = Number.Real.Create(size.Multiply(EDecimal.Create(1, nearer ? -40 : -20)));
            return fromAbove ? at + aside : at - aside;
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with each logarithm whose argument <c>u</c> is negative, or has the phase of
        /// <c>i</c> or <c>-i</c>, next to <paramref name="at"/> written as that of <c>u</c> turned to the positive real axis
        /// and the constant it was turned by, <c>ln(-u) + i pi</c>, which it is there. The constant is given apart where the
        /// logarithm has a constant coefficient, since the limit of the sum can drop it beside an infinity.
        /// </summary>
        private static (Entity Turned, Entity Constant) WithItsPhasesTakenOut(Entity antiderivative, Variable x, Entity at, bool fromAbove)
        {
            var points = new[] { PointBeside(at, fromAbove, nearer: false), PointBeside(at, fromAbove, nearer: true) };
            Entity constant = Integer.Zero;
            foreach (var logarithm in antiderivative.Nodes.OfType<Logf>().Distinct().ToList())
            {
                if (Turned(logarithm) is not var (alone, by))
                    continue;
                var standIn = Variable.CreateUnique(antiderivative, "u");
                var coefficient = antiderivative.Substitute(logarithm, standIn).Differentiate(standIn)
                    .Replace(static part => part is Providedf provided ? provided.Expression : part).InnerSimplified;
                if (coefficient.ContainsNode(x) || coefficient.ContainsNode(standIn) || coefficient.IsNaN)
                    continue;
                antiderivative = antiderivative.Replace(node => node == logarithm ? alone : node);
                constant += coefficient * by;
            }
            return (antiderivative.Replace(node => node is Logf logarithm && Turned(logarithm) is var (alone, by) ? alone + by : node), constant.InnerSimplified);

            (Entity Turned, Entity Constant)? Turned(Logf logarithm)
            {
                var (@base, argument) = (logarithm.Base, logarithm.Antilogarithm);
                if (@base.ContainsNode(x) || !argument.ContainsNode(x))
                    return null;
                int? phase = null;
                foreach (var point in points)
                {
                    if (argument.Substitute(x, point).Evaled is not Number.Complex { IsFinite: true, IsNaN: false, IsZero: false } value
                        || QuarterTurns(value) is not { } turns || turns != (phase ?? turns))
                        return null;
                    phase = turns;
                }
                if (phase is not { } quarters || quarters == 0)
                    return null;
                Entity back = quarters switch { 1 => -MathS.i, -1 => MathS.i, _ => Integer.MinusOne };
                return (new Logf(@base, (back * argument).InnerSimplified), (quarters * MathS.i * MathS.pi / 2 / MathS.Ln(@base)).InnerSimplified);
            }

            // How many right angles from the positive real axis, the negative one from below being -2, or null where it
            // is next to none of the axes.
            static int? QuarterTurns(Number.Complex value)
            {
                var (real, imaginary) = (value.RealPart.EDecimal, value.ImaginaryPart.EDecimal);
                var small = value.Abs().EDecimal.Multiply(EDecimal.Create(1, -2));
                return imaginary.Abs().CompareTo(small) <= 0 ? real.Sign > 0 ? 0 : imaginary.Sign >= 0 ? 2 : -2
                    : real.Abs().CompareTo(small) <= 0 ? imaginary.Sign : null;
            }
        }

        /// <summary>Whether a piecewise in <paramref name="antiderivative"/> has a case on <paramref name="x"/> and on no other symbol.</summary>
        private static bool HoldsCasesOn(Entity antiderivative, Variable x)
        {
            var cases = antiderivative.Nodes.OfType<Piecewise>().SelectMany(static piecewise => piecewise.Cases)
                .Where(@case => @case.Predicate.ContainsNode(x)).ToList();
            return cases.Count > 0 && cases.All(@case => @case.Predicate.Vars.All(variable => variable == x));
        }

        /// <summary>
        /// <c>F(b) - F(a)</c> through an antiderivative with cases on <paramref name="x"/>: the range is cut where a case can
        /// begin or end, and on each part the case that holds there is taken. <see langword="null"/> where such a point is not
        /// listed or a part has no value.
        /// </summary>
        /// <remarks>
        /// The cases are antiderivatives each on its own set and differ by a constant where they meet, which is no part of the
        /// integral: <c>sqrt((x - 1)^2) + 1</c> over <c>[0, 2]</c> was 2 where it is 3, and <c>e^(-sqrt((x - 1)^2))</c>,
        /// positive, was negative there. https://github.com/asc-community/AngouriMath/issues/3111
        /// </remarks>
        private static Entity? CaseByCase(Entity antiderivative, Variable x, Entity from, Entity to, Number.Real lower, Number.Real upper, Entity? given)
        {
            var (lowest, highest) = lower < upper ? (lower, upper) : (upper, lower);
            var ends = new List<(Entity At, Number.Real Value)>();
            foreach (var @case in antiderivative.Nodes.OfType<Piecewise>().SelectMany(static piecewise => piecewise.Cases).Distinct())
                if (AntiderivativeBreaks.SidesOf(@case.Predicate, x) is not { } sides
                    || !sides.Where(side => side.ContainsNode(x)).All(side => AntiderivativeBreaks.ZerosOf(side, x, lowest, highest, ends)))
                    return null;
            ends = ends.GroupBy(static end => end.Value).Select(static same => same.First()).OrderBy(static end => end.Value.EDecimal).ToList();
            if (lower > upper)
                ends.Reverse();
            ends.Insert(0, (from, lower));
            ends.Add((to, upper));
            var pieces = new List<Entity>();
            for (var i = 1; i < ends.Count; i++)
            {
                var (start, end) = (ends[i - 1], ends[i]);
                var inside = (start.Value.IsFinite, end.Value.IsFinite) switch
                {
                    (true, true) => (start.Value + end.Value) / 2,
                    (true, false) => start.Value + (end.Value.IsNegative ? -1 : 1),
                    (false, true) => end.Value + (start.Value.IsNegative ? -1 : 1),
                    _ => (Number.Real)0
                };
                if (TheCaseAt(antiderivative, x, inside) is not { } here || AcrossTheRange(here, x, start.At, end.At, given) is not { } piece)
                    return null;
                pieces.Add(piece);
            }
            return InOneDirection(pieces.ToArray()) ?? pieces.Aggregate(static (all, piece) => all + piece);
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with the case that holds at <paramref name="point"/> for each piecewise with a case
        /// on <paramref name="x"/>; <see langword="null"/> where one is not decided there.
        /// </summary>
        private static Entity? TheCaseAt(Entity antiderivative, Variable x, Number.Real point)
        {
            var undecided = false;
            var here = antiderivative.Replace(node =>
            {
                if (node is not Piecewise piecewise || !piecewise.Cases.Any(@case => @case.Predicate.ContainsNode(x)))
                    return node;
                foreach (var @case in piecewise.Cases)
                    if (@case.Predicate.Substitute(x, point).Evaled is not Boolean holds)
                        break;
                    else if (holds)
                        return @case.Expression;
                undecided = true;
                return node;
            });
            return undecided ? null : here;
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with a constant added to each of its cases on <paramref name="x"/>, so that it is
        /// continuous where one ends and the next begins and the bounds, which are not numbers, can be put in; or
        /// <see langword="null"/> where it is not written so. Read where the cases change at numbers, and for one case and the
        /// rest where they change at one point with a symbol.
        /// https://github.com/asc-community/AngouriMath/issues/3111
        /// </summary>
        private static Entity? WithItsCasesJoined(Entity antiderivative, Variable x)
        {
            if (HoldsCasesOn(antiderivative, x))
            {
                var ends = new List<(Entity At, Number.Real Value)>();
                foreach (var @case in antiderivative.Nodes.OfType<Piecewise>().SelectMany(static piecewise => piecewise.Cases).Distinct())
                    if (AntiderivativeBreaks.SidesOf(@case.Predicate, x) is not { } sides
                        || !sides.Where(side => side.ContainsNode(x)).All(side => AntiderivativeBreaks.ZerosOf(side, x,
                            Number.Real.NegativeInfinity, Number.Real.PositiveInfinity, ends)))
                        return null;
                ends = ends.GroupBy(static end => end.Value).Select(static same => same.First()).OrderBy(static end => end.Value.EDecimal).ToList();
                if (TheCaseAt(antiderivative, x, ends.Count == 0 ? 0 : ends[0].Value - 1) is not { } first)
                    return null;
                var cases = new List<Providedf> { new(first, Boolean.True) };
                var below = first;
                for (var i = 0; i < ends.Count; i++)
                {
                    if (TheCaseAt(antiderivative, x, i + 1 < ends.Count ? (ends[i].Value + ends[i + 1].Value) / 2 : ends[i].Value + 1) is not { } above
                        || Joined(above, below, ends[i].At) is not { } joined)
                        return null;
                    cases.Insert(0, new(joined, new Greaterf(x, ends[i].At)));
                    below = joined;
                }
                return cases.Count == 1 ? first : new Piecewise(cases);
            }
            return antiderivative is Piecewise { Cases: var two } && two.Count() == 2 && two.Last().Predicate == Boolean.True
                   && AntiderivativeBreaks.SidesOf(two.First().Predicate, x)?.ToList() is { Count: 1 } side
                   && TreeAnalyzer.TryGetPolyLinear(side[0], x, out var slope, out var free) && slope.Evaled is Number.Real { IsFinite: true, IsZero: false }
                   && Joined(two.Last().Expression, two.First().Expression, (-free / slope).InnerSimplified) is { } rest
                ? new Piecewise(new[] { two.First(), new Providedf(rest, Boolean.True) }) : null;

            // `next` less what it exceeds `known` by at the point.
            Entity? Joined(Entity next, Entity known, Entity at)
                => (known.Substitute(x, at) - next.Substitute(x, at)).InnerSimplified is var step
                   && step.Evaled is Number.Complex { IsFinite: false } or Number { IsNaN: true } ? null
                   : step == Number.Integer.Zero ? next : next + step;
        }

        /// <summary>
        /// Whether <paramref name="value"/>, which evaluates to an infinity, is a finite number past the range of a decimal: there is no infinity in it
        /// as it is simplified. https://github.com/asc-community/AngouriMath/issues/3229
        /// </summary>
        internal static bool IsOnlyTooLarge(Entity value)
            => value.Evaled is Number.Complex { IsFinite: false, IsNaN: false } && !value.InnerSimplified.Nodes.Any(static node => node is Number { IsFinite: false });

        /// <summary>
        /// <c>NaN</c> where two of <paramref name="pieces"/>, each the limit of an improper integral's part taken on its own,
        /// are infinities in different directions; the infinity where the others are finite and too large for a decimal;
        /// <see langword="null"/>, to add them as they are, otherwise.
        /// </summary>
        /// <remarks>
        /// The bounds of an improper integral, and the two sides of a break inside it, go to their limits independently,
        /// so an infinity at one and an infinity in another direction at the other add to a value whose direction is
        /// whichever grows faster, which depends on how the bounds go: the integral of <c>x^2 artanh(x + 1)</c> over the
        /// line was <c>-oo + +ooi</c>, from <c>+ooi</c> at <c>+oo</c> and <c>-oo + +ooi</c> at <c>-oo</c>, where its real
        /// part over <c>[-R, a R]</c> tends to <c>-oo</c> for <c>a &lt; 1</c> and to <c>+oo</c> for <c>a &gt; 1</c>. That is
        /// <c>+oo - +oo</c>, which is <c>NaN</c> already, for two directions that are not opposite. A finite part beside
        /// an infinity does not move its direction.
        /// https://github.com/asc-community/AngouriMath/issues/2716
        /// </remarks>
        internal static Entity? InOneDirection(params Entity[] pieces)
        {
            (int Real, int Imaginary)? direction = null;
            foreach (var piece in pieces)
            {
                if (piece.Evaled is not Number.Complex { IsNaN: false } value)
                    continue;
                var (real, imaginary) = (value.RealPart.EDecimal, value.ImaginaryPart.EDecimal);
                // e^(10^12) is finite, and only too large for its decimal.
                if (real.IsFinite && imaginary.IsFinite || IsOnlyTooLarge(piece))
                    continue;
                var here = (real.IsInfinity() ? real.Sign : 0, imaginary.IsInfinity() ? imaginary.Sign : 0);
                if (direction is { } earlier && earlier != here)
                    return Real.NaN;
                direction = here;
            }
            // Beside an infinity a real number too large for its decimal is nothing: +oo - e^(10^12) is +oo.
            return direction is (_, 0) && pieces.Any(static piece => IsOnlyTooLarge(piece))
                && pieces.All(static piece => piece.Evaled is Number.Real { IsNaN: false })
                ? direction is ( > 0, _) ? Number.Real.PositiveInfinity : Number.Real.NegativeInfinity : null;
        }

        /// <summary>
        /// <paramref name="antiderivative"/> as it nears <paramref name="bound"/> from inside the range, toward
        /// <paramref name="inside"/>, with no break between the two: each <c>sgn(u)</c> whose value at the bound is not
        /// the sign of <c>u</c> between them is replaced by that sign, and each <c>arccotan(u)</c> and <c>arg(u)</c> whose
        /// <c>u</c> is 0 at the bound by its limit from that sign.
        /// </summary>
        /// <remarks>
        /// <c>sgn(u)</c> is 0 where <c>u</c> is, and the integral takes the antiderivative's limit from inside the range,
        /// where it is the sign of <c>u</c> next to the bound. That sign is constant up to the nearest break, which the
        /// zeros of <c>u</c> are among, and is read at the midpoint. Taken at the bound, <c>e^x sgn(x)</c> over
        /// <c>[0, 1/2]</c> was <c>sqrt(e)</c> where it is <c>sqrt(e) - 1</c>, and <c>abs(ln(x))</c> over <c>[1, 2]</c>,
        /// whose antiderivative is <c>x (abs(ln(x)) - sgn(ln(x)))</c>, was negative.
        /// https://github.com/asc-community/AngouriMath/issues/2714
        /// <para>
        /// The other breaks <see cref="AntiderivativeBreaks.Inside"/> reads at a zero of an argument with a value there
        /// are <c>arccotan</c>'s, whose range is <c>(-pi/2, pi/2]</c>, so that <c>arccotan(0) = pi/2</c> and the limit from
        /// below is <c>-pi/2</c>, and <c>arg</c>'s, which is 0 above zero, <c>pi</c> below it and undefined at it; the rest
        /// are undefined or infinite at their breaks, and <see cref="AtTheBound"/> takes the limit there. Taken at the
        /// bound, <c>x arccotan(x)</c> over <c>[-1, 0]</c> was <c>(pi + 1)/2</c> where it is <c>1/2</c>, from
        /// <c>arccotan(0) (x^2 + 1)/2</c> at 0.
        /// https://github.com/asc-community/AngouriMath/issues/2856
        /// </para>
        /// <para>
        /// An infinite bound is no different: <c>u</c> can tend to 0 there, and its sign is the one it has past the last
        /// break. Taken at the bound, <c>sgn(e^(-x^2))/(1 + x^2)</c> over the line was 0 through <c>sgn(0)</c>, where it
        /// is <c>pi</c>, and <c>arccotan(1/x)</c> over <c>(-oo, 0]</c> was <c>+oo</c> through <c>arccotan(0) = pi/2</c>,
        /// where it is <c>-oo</c>. https://github.com/asc-community/AngouriMath/issues/3078
        /// </para>
        /// </remarks>
        private static Entity FromInside(Entity antiderivative, Variable x, Number.Real bound, Number.Real inside)
        {
            if (bound == inside)
                return antiderivative;
            var between = PointBetween(bound, inside);
            return antiderivative.Replace(node => node switch
            {
                Signumf(var argument) when SignBetween(argument) is { } sign
                    && MathS.Signum(argument.Substitute(x, bound)).Evaled != sign => sign,
                Arccotanf(var argument) when SignBetween(argument) is { } sign && ZeroAtTheBound(argument) => sign * MathS.pi / 2,
                Argf(var argument) when SignBetween(argument) is { } sign && ZeroAtTheBound(argument)
                    => sign == Integer.One ? Integer.Zero : MathS.pi,
                _ => node
            });

            // The sign of a real argument between the bound and the nearest break, or null where it is not one.
            Integer? SignBetween(Entity argument)
                => argument.ContainsNode(x) && argument.Substitute(x, between).Evaled is Number.Real { IsFinite: true, IsZero: false } there
                    ? there.IsPositive ? Integer.One : Integer.MinusOne
                    : null;

            // Exactly 0, where the value can be a rounding residue: sin(x) at pi.
            bool ZeroAtTheBound(Entity argument)
                => argument.Substitute(x, bound) is var atTheBound
                   && atTheBound.Evaled is Number.Complex { IsFinite: true } value
                   && (value.IsZero
                       || value.RealPart.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.Create(1, -30)) < 0
                          && value.ImaginaryPart.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.Create(1, -30)) < 0
                          && atTheBound.Simplify() is Number.Complex { IsZero: true });
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with the logarithm of each argument that is real for real
        /// <paramref name="x"/> taken of its modulus, <c>ln(abs(u))</c> for <c>ln(u)</c>.
        /// </summary>
        /// <remarks>
        /// Where <c>u</c> is real, <c>ln(u)</c> is <c>ln(abs(u)) + i pi</c> where <c>u &lt; 0</c> and <c>ln(abs(u))</c>
        /// elsewhere. The two differ by a constant between two zeros or poles of <c>u</c>, and the range is split at
        /// those already (see <see cref="AntiderivativeBreaks.Inside"/>), so <c>F(b) - F(a)</c> taken piece by piece is
        /// the same with either, and with the modulus it is real. Taken at a negative <c>u</c>, the integral of
        /// <c>1/x</c> over <c>[-2, -1]</c> was <c>i pi - ln(-2)</c>, and over <c>[-1, 0]</c> it was
        /// <c>(-i) pi - +oo</c>, an imaginary part beside an infinity, where it is <c>-oo</c>. An argument holding
        /// anything that is not real on the real line, such as <c>x + i</c> or a parameter, is left as it was.
        /// https://github.com/asc-community/AngouriMath/issues/2611
        /// <para>
        /// What the difference being constant asks is that <c>u</c> is real on the range, and not on the whole line: with
        /// <c>sqrt(x) - 1</c> left as it was, the integral of <c>1/(sqrt(x) - 1)</c> over <c>[0, 1]</c> was
        /// <c>-oo - 2 pi i</c>, where it is <c>-oo</c>. One that is real only there is taken where it is negative all over
        /// the range: where it changes sign the logarithm breaks inside, and is left as it was. And <c>Ci(u)</c> and <c>Chi(u)</c> are <c>i pi</c> more at a
        /// negative <c>u</c> than at <c>abs(u)</c>, as the logarithm in them is, so they are taken of the modulus alike:
        /// that of <c>sin(x)/(x - 1)</c> over <c>[0, 1]</c> was <c>-oo - Ci(-1) sin(1)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3080
        /// </para>
        /// </remarks>
        private static Entity WithRealLogarithms(Entity antiderivative, Variable x, Number.Real lowest, Number.Real highest)
        {
            var samples = SamplePoints(lowest, highest);
            var taken = new HashSet<Entity>(antiderivative.Nodes.Where(node =>
                LogarithmicArgument(node) is { } argument and not Absf && argument.ContainsNode(x)
                // Only an argument seen to be negative in the range: elsewhere the logarithm is real already, and is
                // left as it was written.
                && samples.Any(point => argument.Substitute(x, point).Evaled is Number.Real { IsNegative: true, IsFinite: true })
                && (IsRealOnTheRealLine(argument, x)
                    || IsRealOnTheRange(argument, x, lowest, highest) && IsPositiveBetweenItsBreaks(-argument, x, lowest, highest))));
            // All of them or none: where one does not stand alone, the integral is not real anyway, and the limits at a
            // break are found for the logarithms as written, ln(2)/2 for the antiderivative of artanh(x) at 1, where
            // with some of them taken of the modulus they were left undecided.
            // https://github.com/asc-community/AngouriMath/issues/2715
            return taken.Count == 0 || !taken.All(node => StandsAlone(antiderivative, node, x)) ? antiderivative
                : antiderivative.Replace(node => !taken.Contains(node) || LogarithmicArgument(node) is not { } argument ? node
                    // The modulus of an argument negative all over the range is written as -u, whose limits at a bound are
                    // found where those of abs(u) are not: that of ln(abs(x^2 - 1)) - 3 ln(abs(x - 1)) at 1 is not decided.
                    // https://github.com/asc-community/AngouriMath/issues/3134
                    : OfArgument(node, IsPositiveBetweenItsBreaks(-argument, x, lowest, highest) ? -argument : new Absf(argument)));
        }

        /// <summary>
        /// The argument <c>u</c> of a <c>ln(u)</c>, <c>Ci(u)</c> or <c>Chi(u)</c>, which for a real <c>u</c> differs from
        /// the same function of <c>abs(u)</c> by a constant where <c>u</c> is negative; <see langword="null"/> for any other node.
        /// </summary>
        private static Entity? LogarithmicArgument(Entity node) => node switch
        {
            Logf(var @base, var argument) when @base.Evaled is Number.Real { IsPositive: true, IsFinite: true } positive && positive != 1 => argument,
            Cif(var argument) => argument,
            Chif(var argument) => argument,
            _ => null
        };

        /// <summary>A node with a <see cref="LogarithmicArgument"/>, taken of another argument.</summary>
        private static Entity OfArgument(Entity node, Entity argument) => node switch
        {
            Logf(var @base, _) => new Logf(@base, argument),
            Cif => new Cif(argument),
            Chif => new Chif(argument),
            _ => node
        };

        /// <summary>
        /// Whether <paramref name="antiderivative"/> is <c>c node + G</c>, with <c>c</c> a constant and <c>G</c> free of
        /// <paramref name="node"/>, so that a constant added to <paramref name="node"/> moves it by a constant.
        /// </summary>
        /// <remarks>
        /// Only then is <c>i pi</c> taken off a logarithm a constant taken off the antiderivative. The antiderivative of
        /// <c>ln(x)</c> is <c>x ln(x) - x</c>, and with <c>ln(abs(x))</c> it is <c>i pi x</c> off over <c>[-2, -1]</c>:
        /// the integral there, <c>2 ln(2) - 1 + i pi</c>, was <c>2 ln(2) - 1</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2715
        /// </remarks>
        private static bool StandsAlone(Entity antiderivative, Entity node, Variable x)
        {
            var standIn = Variable.CreateUnique(antiderivative, "u");
            var coefficient = antiderivative.Substitute(node, standIn).Differentiate(standIn).InnerSimplified;
            // A sign is constant between the breaks, where it jumps: 1/x sgn(sin(x)) over [-1, 0] is +oo, through
            // sgn(sin(x)) ln(x). The derivative's conditions say where it has a value, not what the value is.
            return !coefficient.ContainsNode(standIn)
                && !coefficient.Replace(part => part switch { Providedf provided => provided.Expression, Signumf => Integer.One, _ => part })
                    .ContainsNode(x);
        }

        /// <summary>
        /// Whether <paramref name="integrand"/> holds the modulus of an argument off the real line between numeric bounds,
        /// or the sign of one whose phase changes there.
        /// </summary>
        /// <remarks>
        /// The rules integrate <c>abs(u)</c> as <c>sgn(u) u</c>, which it is only for a real <c>u</c>, so the antiderivative
        /// can hold a sign of constant phase where the integrand held a modulus: <c>x abs(sqrt(x - 1))</c> over
        /// <c>[-2, -1]</c> was <c>2.3942</c> where it is <c>-2.3942</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2715
        /// </remarks>
        private static bool HoldsAModulusOffTheRealLine(Entity integrand, Variable x, Entity from, Entity to)
            => from.Evaled is Number.Real { IsNaN: false } lower && to.Evaled is Number.Real { IsNaN: false } upper
                ? HoldsAModulusOffTheRealLine(integrand, x, lower < upper ? lower : upper, lower < upper ? upper : lower)
                : MayHoldAModulusOffTheRealLine(integrand, x);

        /// <summary>
        /// Whether <paramref name="integrand"/> holds a part (<c>Re</c>, <c>Im</c>, <c>arg</c>, <c>conj</c>) of an argument
        /// in <paramref name="x"/>, and <paramref name="antiderivative"/> a condition on <paramref name="x"/> that is not seen
        /// to hold at every point inside the range between numeric bounds.
        /// </summary>
        /// <remarks>
        /// The rules read a part as they read it for a real argument, so an antiderivative through one is right only
        /// where the argument is real, unless it is seen to differentiate back off the real line too; elsewhere it is
        /// answered on the condition that the argument is real (see <see cref="Functions.Algebra.ModulusOffTheRealLine"/>).
        /// Between bounds where that condition fails it is no antiderivative: e^x Im(sqrt(x)) over [-1, 1] was -1/e,
        /// through Im(sqrt(x)) e^x, where it is 0.3789. One that differentiates back is kept, as x^2 (2 Re(ln(x)) - 1)/4
        /// is for x Re(ln(x)) over [-1, 0]. A condition failing only at a bound is the limit's to settle there.
        /// https://github.com/asc-community/AngouriMath/issues/2808
        /// </remarks>
        private static bool IsConditionedAwayInside(Entity antiderivative, Entity integrand, Variable x, Entity from, Entity to)
        {
            if (!integrand.Nodes.Any(node => node is Ref or Imf or Argf or Conjugatef && node.ContainsNode(x))
                || from.Evaled is not Number.Real { IsFinite: true } lower || to.Evaled is not Number.Real { IsFinite: true } upper)
                return false;
            var (lowest, highest) = lower < upper ? (lower, upper) : (upper, lower);
            var conditions = antiderivative.Nodes.OfType<Providedf>().Select(provided => provided.Predicate)
                .Where(predicate => predicate.ContainsNode(x)).Distinct().ToList();
            for (var k = 1; k < 8; k++)
            {
                var point = (lowest + (highest - lowest) * Number.Rational.Create(k, 8)).InnerSimplified;
                if (conditions.Any(condition => condition.Substitute(x, point).Evaled is not Entity.Boolean holds || !(bool)holds))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// The integral of a sum of terms <c>c r P(g)</c> between real bounds, with <c>c</c> a constant, <c>r</c> real on the
        /// real line and <c>P</c> one of <c>Re</c>, <c>Im</c> and <c>conj</c>, as <c>c P(integral of r g)</c> term by term,
        /// and <c>arg(g)</c> as <c>Im(ln(g))</c>; <see langword="null"/> where a term is of no such form, or an integral
        /// taken is not a finite number.
        /// </summary>
        /// <remarks>
        /// Along a real <c>x</c> each of them commutes with the integral, since it is real-linear: the real part of a sum
        /// is the sum of the real parts, and a real <c>r</c> passes through. So <c>e^x Im(sqrt(x))</c> over
        /// <c>[-1, 1]</c>, which the rules cannot integrate as written where <c>sqrt(x)</c> is off the line, is the
        /// imaginary part of the integral of <c>e^x sqrt(x)</c>, <c>0.3789</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2808
        /// </remarks>
        private static Entity? ThroughTheParts(Entity expr, Variable x, Entity from, Entity to)
        {
            static bool IsAPart(Entity node) => node is Ref or Imf or Argf or Conjugatef;
            bool HoldsAPart(Entity node) => node.Nodes.Any(inner => IsAPart(inner) && inner.ContainsNode(x));
            // Not for an integrand whose constants are already decimals, as evaluating an integral node writes e: the
            // integrator is slow on 2.71828...^x ln(sqrt(x)) where it answers e^x ln(sqrt(x)) at once, and the exact
            // integrand is asked for too.
            if (from.Evaled is not Number.Real { IsFinite: true } lower || to.Evaled is not Number.Real { IsFinite: true } upper
                || !HoldsAPart(expr) || !expr.HasCompiledForm
                // Nor for a quotient in x, for which the integrator searches long and often finds nothing: it takes 30 s
                // to leave ln(sqrt(x) - 1)/(1 + x^2) unintegrated, and arg(sqrt(x) - 1)/(1 + x^2) is integrated
                // through it.
                || expr.Nodes.Any(node => node is Divf(_, var divisor) && divisor.ContainsNode(x)
                    || node is Powf(var @base, Number.Real { IsNegative: true }) && @base.ContainsNode(x))
                || expr.Nodes.Any(node => node is Number.Complex { RealPart: var re, ImaginaryPart: var im }
                    && (re is not Number.Rational || im is not Number.Rational)))
                return null;
            // The terms, with a product spread over a sum that holds a part: e^x (Re(i x) + 1) is e^x Re(i x) + e^x.
            const int MostTerms = 64;
            List<Entity>? Spread(Entity node)
            {
                List<Entity>? spread = node switch
                {
                    Sumf(var augend, var addend) => Spread(augend) is { } left && Spread(addend) is { } right ? left.Concat(right).ToList() : null,
                    Minusf(var minuend, var subtrahend) => Spread(minuend) is { } left && Spread(subtrahend) is { } right
                        ? left.Concat(right.Select(term => (Entity)(-term))).ToList() : null,
                    Mulf(var multiplier, var multiplicand) when HoldsAPart(node) => Spread(multiplier) is { } left && Spread(multiplicand) is { } right
                        ? left.SelectMany(a => right.Select(b => (Entity)(a * b))).ToList() : null,
                    Divf(var dividend, var divisor) when HoldsAPart(dividend) => Spread(dividend)?.Select(term => (Entity)(term / divisor)).ToList(),
                    _ => new List<Entity> { node }
                };
                return spread is { Count: <= MostTerms } ? spread : null;
            }
            // The answer is only as right as the antiderivatives of the holomorphic parts it was taken through, and those
            // are not right everywhere: the integral of sqrt(x^2 - 1)/(1 + x^2) over [-1, 1] is answered 0, where it is
            // 1.3013i, so Im(sqrt(x^2 - 1))/(1 + x^2) would have been 0 too. So it is given only where it agrees with the
            // integral by quadrature, which is taken first, as an integrand without one is not integrated at all.
            if (Spread(expr) is not { } terms || ByQuadrature(expr, x, lower, upper) is not { } quadrature)
                return null;
            var (numerically, error) = quadrature;
            var factors = new List<(Entity Factor, bool Inverted)>();
            void Factor(Entity node, bool inverted)
            {
                switch (node)
                {
                    case Mulf(var multiplier, var multiplicand): Factor(multiplier, inverted); Factor(multiplicand, inverted); break;
                    case Divf(var dividend, var divisor): Factor(dividend, inverted); Factor(divisor, !inverted); break;
                    default: factors.Add((node, inverted)); break;
                }
            }
            // An integral taken here is the antiderivative's difference between the bounds, and none where it has no
            // value at one; not the integral through the breaks and cut crossings in the range, nor a limit at a bound:
            // finding those is what made the integral of ln(sqrt(x) - 1) over [0, 2] take 45 s to be left unevaluated,
            // and x^2 Im(sqrt(x^2 - 1)) over [0, 1] 13 s, where both were left unevaluated at once. A jump inside the
            // range is caught by the quadrature the answer is checked against below.
            Entity? Between(Entity integrand)
                => Transformation.Integration(x).Apply(integrand).Output is { } antiderivative
                    && !antiderivative.Nodes.Any(node => node is Integralf)
                    && antiderivative.Substitute(x, to) - antiderivative.Substitute(x, from) is var difference
                    && difference.Evaled is Number.Complex { IsFinite: true, IsNaN: false }
                    ? difference : null;
            Entity plain = Integer.Zero;
            Entity throughTheParts = Integer.Zero;
            foreach (var term in terms)
            {
                if (!HoldsAPart(term))
                {
                    plain += term;
                    continue;
                }
                factors.Clear();
                Factor(term, false);
                Entity constant = Integer.One;
                Entity real = Integer.One;
                Entity? conjugated = null;
                Entity? part = null;
                foreach (var (factor, inverted) in factors)
                {
                    Entity Into(Entity product) => inverted ? product / factor : product * factor;
                    if (!factor.ContainsNode(x))
                        constant = Into(constant);
                    // A product of conjugates is the conjugate of the product.
                    else if (factor is Conjugatef(var conjugate))
                        conjugated = inverted ? (conjugated ?? Integer.One) / conjugate : (conjugated ?? Integer.One) * conjugate;
                    else if (part is null && !inverted && factor is Ref or Imf or Argf)
                        part = factor;
                    // Re, Im and arg are real wherever they have a value.
                    else if (factor is Ref or Imf or Argf || IsRealOnTheRealLine(factor, x))
                        real = Into(real);
                    else
                        return null;
                }
                // Beside a conjugate a part is a real factor, and passes into it.
                if (conjugated is not null && part is not null)
                    (real, part) = (real * part, null);
                Entity? integrand = (conjugated, part) switch
                {
                    ({ } conjugate, _) => real * conjugate,
                    (_, Ref(var argument)) => real * argument,
                    (_, Imf(var argument)) => real * argument,
                    (_, Argf(var argument)) => real * MathS.Ln(argument),
                    _ => null
                };
                if (integrand is null)
                    return null;
                if (Between(integrand) is not { } integral
                    || integral.Evaled is not Number.Complex { IsFinite: true, IsNaN: false })
                    return null;
                throughTheParts += constant * (conjugated is not null ? new Conjugatef(integral)
                    : part is Ref ? new Ref(integral) : new Imf(integral));
            }
            Entity answer;
            if (plain is Integer { IsZero: true })
                answer = throughTheParts.InnerSimplified;
            else if (Between(plain) is { } rest)
                answer = (rest + throughTheParts).InnerSimplified;
            else
                return null;
            return answer.Evaled is Number.Complex { IsFinite: true, IsNaN: false } value
                && ((Number.Complex)(value - numerically).Evaled).Abs().EDecimal.ToDouble()
                    <= System.Math.Max(10 * error, 1e-9 * System.Math.Max(1.0, numerically.Abs().EDecimal.ToDouble()))
                ? answer : null;
        }

        /// <summary>
        /// The integral by quadrature, taken piece by piece between the multiples of 1/2 in the range, where a jump or a
        /// logarithmic singularity is most often found, and the place it is rounded to, which is its error;
        /// <see langword="null"/> where a piece has no value.
        /// </summary>
        private static (Number.Complex Value, double Error)? ByQuadrature(Entity expr, Variable x, Number.Real lower, Number.Real upper)
        {
            var (lowest, highest) = lower < upper ? (lower, upper) : (upper, lower);
            var points = new List<Number.Real> { lowest };
            // Integers of any size: the integral of Im(sqrt(x)) over [-10^20, 10^20] threw an OverflowException here.
            // https://github.com/asc-community/AngouriMath/issues/3214
            var first = lowest.EDecimal.Multiply(2).ToEInteger() + 1;
            var last = highest.EDecimal.Multiply(2).ToEInteger();
            if (last - first < 64)
                for (var k = first; k.CompareTo(last) <= 0; k += 1)
                    if (Number.Rational.Create(k, 2) is var point && point > lowest && point < highest)
                        points.Add(point);
            points.Add(highest);
            Number.Complex sum = Integer.Zero;
            var error = 0.0;
            for (var k = 0; k + 1 < points.Count; k++)
            {
                // Less its value at the middle of the piece, which is added back: the quadrature sums its terms to a
                // place of 1e-14 of their size, which the rounding of that many terms can pass, and then reads the
                // differences between its estimates as divergence. ln(x) + i over [-2, -1] was NaN that way, and a
                // constant 4.14159 came to 4.14158999999994.
                var (start, end) = (points[k], points[k + 1]);
                var middle = expr.Substitute(x, (start + end) / 2).Evaled is Number.Complex { IsFinite: true, IsNaN: false } atTheMiddle
                    ? atTheMiddle : Integer.Zero;
                if (Functions.Algebra.Integration.IntegrateNumerically(expr - middle, x, start, end)
                    is not { IsFinite: true, IsNaN: false } piece)
                    return null;
                sum = (Number.Complex)(sum + piece + middle * (end - start)).Evaled;
                // Rounded to the place of its error: -0.6137 is known to 1e-4.
                // A part that is zero is written 0, at no place.
                var places = new[] { piece.RealPart.EDecimal, piece.ImaginaryPart.EDecimal }
                    .Where(part => !part.IsZero).Select(part => part.Exponent.ToInt32Checked()).ToList();
                error += places.Count == 0 ? 1e-15 : System.Math.Pow(10, places.Max());
            }
            return (lower < upper ? sum : (Number.Complex)(-sum).Evaled, error);
        }

        /// <summary>
        /// <paramref name="expr"/> with each <c>sgn(u)</c>, <c>u</c> off the real line in the range, replaced by its value
        /// where it is seen to be one phase at every sample point at which <c>u</c> is not 0; <see langword="null"/> where
        /// there is no such sign, or a bound is not a number.
        /// </summary>
        private static Entity? WithItsConstantPhasesTaken(Entity expr, Variable x, Entity from, Entity to)
        {
            if (from.Evaled is not Number.Real { IsNaN: false } lower || to.Evaled is not Number.Real { IsNaN: false } upper
                || lower == upper || !expr.Nodes.Any(node => node is Signumf(var signed) && signed.ContainsNode(x)))
                return null;
            var samples = SamplePoints(lower < upper ? lower : upper, lower < upper ? upper : lower);
            var phases = new Dictionary<Entity, Entity>();
            foreach (var node in expr.Nodes.OfType<Signumf>().Where(node => node.Argument.ContainsNode(x)).Distinct())
            {
                Number.Complex? phase = null;
                var constant = true;
                foreach (var point in samples)
                {
                    var value = node.Argument.Substitute(x, point).Evaled;
                    if (value is Number.Complex { IsZero: true })
                        continue;
                    if (value is not Number.Complex { IsFinite: true, IsNaN: false } complex)
                    {
                        constant = false;
                        break;
                    }
                    var sign = (Number.Complex)(complex / complex.Abs()).EvalNumerical();
                    if (phase is null)
                        phase = sign;
                    else if ((sign - phase).Abs() > 1e-12)
                    {
                        constant = false;
                        break;
                    }
                }
                if (constant && phase is { } found && !found.ImaginaryPart.IsZero)
                    phases[node] = MathS.Signum(node.Argument.Substitute(x, samples[samples.Count - 1])).InnerSimplified.Evaled
                        is Number.Complex { IsFinite: true } exact && (exact - found).Abs() < 1e-12 ? exact : found;
            }
            return phases.Count == 0 ? null : expr.Replace(node => node is Signumf && phases.TryGetValue(node, out var value) ? value : node);
        }

        /// <summary>
        /// Whether <paramref name="expr"/> holds the modulus, the sign or a part of an argument in <paramref name="x"/> alone that
        /// <see cref="TreeAnalyzer.IsRealValued"/> does not read as real: between bounds that are not numbers any real
        /// <paramref name="x"/> may be in the range, so one that is off the real line somewhere cannot be ruled out.
        /// </summary>
        /// <remarks>
        /// <c>sgn(ln(x))</c> from <c>a</c> to <c>b</c> was <c>b sgn(ln(b)) - a sgn(ln(a))</c>, which at <c>a = -2</c>,
        /// <c>b = -1</c> is <c>0.4309 + 0.9530i</c>, where the integral is <c>0.1214 + 0.9907i</c>. An argument with another
        /// symbol in it is left as it was. https://github.com/asc-community/AngouriMath/issues/2791
        /// </remarks>
        private static bool MayHoldAModulusOffTheRealLine(Entity expr, Variable x)
            => expr.Nodes.Any(node => ModulusOffTheRealLine.ArgumentReadAsReal(node) is { } argument
                && argument.ContainsNode(x) && argument.Vars.All(variable => variable == x)
                && !TreeAnalyzer.IsRealValued(argument, x));

        /// <summary>
        /// Whether <paramref name="antiderivative"/> holds the modulus of an argument in <paramref name="x"/> seen to be off
        /// the real line in the range, or the sign of one whose phase is seen to change there.
        /// </summary>
        /// <remarks>
        /// The derivative of <c>abs(u)</c> is <c>sgn(u) u'</c> only where <c>u</c> is real, and that of <c>sgn(u)</c> is
        /// 0 only where its phase stays put, so elsewhere the antiderivative is not one. <c>abs(ln(x))</c> over
        /// <c>[-2, -1]</c>, whose antiderivative is <c>(abs(ln(x)) - sgn(ln(x))) x</c>, was <c>2.8618 - 0.9530i</c> where it
        /// is <c>3.1713</c>, and <c>sgn(ln(x))</c> over <c>[-1, 1]</c> was <c>-1 + i</c> where it is
        /// <c>-1.2676 + 0.9349i</c>. <c>sgn(sqrt(x - 1))</c> is <c>i</c> all along <c>[-2, -1]</c>, and is a constant there.
        /// https://github.com/asc-community/AngouriMath/issues/2715
        /// </remarks>
        private static bool HoldsAModulusOffTheRealLine(Entity antiderivative, Variable x, Number.Real lowest, Number.Real highest)
        {
            var nodes = antiderivative.Nodes
                .Where(node => node is Absf(var argument) && argument.ContainsNode(x) || node is Signumf(var signed) && signed.ContainsNode(x))
                .Distinct().ToList();
            if (nodes.Count == 0)
                return false;
            var samples = SamplePoints(lowest, highest);
            // An argument can leave the real line on an interval that none of those is in, sqrt(x^2 + x) on [-1, 0]: the
            // integral of 1/sqrt(x^2 + x) from -oo to 2 over the reals was +oo, without the -i pi of that interval.
            // https://github.com/asc-community/AngouriMath/issues/3227
            samples.AddRange(PointsBetweenTheRealRoots.With(System.Array.Empty<string>(), antiderivative, x)
                .Select(static point => Number.Real.Create(EDecimal.FromString(point))).Where(point => point > lowest && point < highest));
            foreach (var node in nodes)
            {
                var argument = node is Absf(var modulus) ? modulus : ((Signumf)node).Argument;
                var values = samples.Select(point => argument.Substitute(x, point).Evaled).ToList();
                if (!values.Any(value => value is Number.Complex complex and not Number.Real
                        && complex.ImaginaryPart.EDecimal is { IsFinite: true } imaginary && !imaginary.IsZero))
                    continue;
                if (node is Absf)
                    return true;
                // A sign is taken at the points where its argument is a finite number other than 0; one where it is 0 is
                // a single point, which the integral does not see.
                var signs = new List<Number.Complex>();
                foreach (var value in values)
                {
                    if (value is not Number.Complex { IsFinite: true, IsNaN: false, IsZero: false } complex)
                    {
                        if (value is Number.Complex { IsZero: true })
                            continue;
                        return true;
                    }
                    signs.Add((complex / complex.Abs()).EvalNumerical());
                }
                if (signs.Any(sign => (sign - signs[0]).Abs() > 1e-12))
                    return true;
            }
            return false;
        }

        /// <summary>Finite points spread over the range, its finite bounds among them.</summary>
        private static List<Entity> SamplePoints(Number.Real lowest, Number.Real highest)
        {
            var points = new List<Entity>();
            var steps = new Entity[] { Number.Rational.Create(1, 2), 1, 10, 100, 1000 };
            if (lowest.IsFinite)
                points.Add(lowest);
            if (highest.IsFinite)
                points.Add(highest);
            if (lowest.IsFinite && highest.IsFinite)
                for (var k = 1; k < 8; k++)
                    points.Add((lowest + (highest - lowest) * Number.Rational.Create(k, 8)).InnerSimplified);
            else if (lowest.IsFinite)
                points.AddRange(steps.Select(step => (lowest + step).InnerSimplified));
            else if (highest.IsFinite)
                points.AddRange(steps.Select(step => (highest - step).InnerSimplified));
            else
                points.AddRange(steps.SelectMany(step => new[] { step, (-step).InnerSimplified }).Prepend(Number.Integer.Zero));
            return points;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is real at every real <paramref name="x"/> where it has a value: built from
        /// <paramref name="x"/> and real constants by arithmetic, whole powers, powers of a positive base, the modulus
        /// and the trigonometric and hyperbolic functions.
        /// </summary>
        private static bool IsRealOnTheRealLine(Entity expr, Variable x)
        {
            if (!expr.ContainsNode(x))
                return expr.Vars.All(variable => variable == x) && expr.Evaled is Number.Real { IsFinite: true };
            return expr switch
            {
                Variable variable => variable == x,
                Sumf(var a, var b) => IsRealOnTheRealLine(a, x) && IsRealOnTheRealLine(b, x),
                Minusf(var a, var b) => IsRealOnTheRealLine(a, x) && IsRealOnTheRealLine(b, x),
                Mulf(var a, var b) => IsRealOnTheRealLine(a, x) && IsRealOnTheRealLine(b, x),
                Divf(var a, var b) => IsRealOnTheRealLine(a, x) && IsRealOnTheRealLine(b, x),
                Powf(var a, Number.Integer) => IsRealOnTheRealLine(a, x),
                Powf(var a, var b) => !a.ContainsNode(x) && a.Evaled is Number.Real { IsPositive: true, IsFinite: true }
                                      && IsRealOnTheRealLine(b, x),
                Absf(var a) => IsRealOnTheRealLine(a, x),
                Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arctanf or Arccotanf
                    => expr.DirectChildren.All(argument => IsRealOnTheRealLine(argument, x)),
                _ => false
            };
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is real at every <paramref name="x"/> strictly between two bounds where it has a
        /// value: as <see cref="IsRealOnTheRealLine"/>, and with the roots and the logarithms of what is seen to be
        /// positive between its zeros and breaks there.
        /// </summary>
        private static bool IsRealOnTheRange(Entity expr, Variable x, Number.Real lowest, Number.Real highest)
        {
            if (IsRealOnTheRealLine(expr, x))
                return true;
            if (!expr.ContainsNode(x))
                return false;
            return expr switch
            {
                Sumf or Minusf or Mulf or Divf or Absf or Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arctanf or Arccotanf
                    => expr.DirectChildren.All(child => IsRealOnTheRange(child, x, lowest, highest)),
                Powf(var a, Number.Integer) => IsRealOnTheRange(a, x, lowest, highest),
                Powf(var a, Number.Real { IsFinite: true } power) => IsRealOnTheRange(a, x, lowest, highest)
                    && (Numerics.IntervalEvaluation.TheRealRootIsTaken(power) is not null || IsPositiveBetweenItsBreaks(a, x, lowest, highest)),
                Powf(var a, var b) => !a.ContainsNode(x) && a.Evaled is Number.Real { IsPositive: true, IsFinite: true }
                    && IsRealOnTheRange(b, x, lowest, highest),
                Logf(var a, var b) => a.Evaled is Number.Real { IsPositive: true, IsFinite: true }
                    && IsRealOnTheRange(b, x, lowest, highest) && IsPositiveBetweenItsBreaks(b, x, lowest, highest),
                Arcsinf(var a) => IsRealOnTheRange(a, x, lowest, highest) && IsPositiveBetweenItsBreaks(1 - MathS.Sqr(a), x, lowest, highest),
                Arccosf(var a) => IsRealOnTheRange(a, x, lowest, highest) && IsPositiveBetweenItsBreaks(1 - MathS.Sqr(a), x, lowest, highest),
                _ => false
            };
        }

        /// <summary>
        /// Whether <paramref name="argument"/>, real on the range, is positive there wherever it is not 0: it keeps its
        /// sign from one of its zeros or breaks to the next.
        /// </summary>
        private static bool IsPositiveBetweenItsBreaks(Entity argument, Variable x, Number.Real lowest, Number.Real highest)
        {
            if (AntiderivativeBreaks.Inside(MathS.Ln(argument), x, lowest, highest) is not { } breaks)
                return false;
            var ends = breaks.Select(@break => @break.Value).Prepend(lowest).Append(highest).ToList();
            for (var i = 0; i + 1 < ends.Count; i++)
                if (argument.Substitute(x, PointBetween(ends[i], ends[i + 1])).Evaled is not Number.Real { IsPositive: true })
                    return false;
            return true;
        }

        /// <summary>A finite point strictly between two bounds, either of which can be infinite.</summary>
        private static Entity PointBetween(Number.Real bound, Number.Real inside) => (bound.IsFinite, inside.IsFinite) switch
        {
            (true, true) => ((bound + inside) / 2).InnerSimplified,
            (true, false) => (bound + (inside > bound ? Integer.One : Integer.MinusOne)).InnerSimplified,
            (false, true) => (inside + (bound > inside ? Integer.One : Integer.MinusOne)).InnerSimplified,
            // The whole line.
            (false, false) => Integer.Zero
        };

        /// <summary>
        /// What the jumps of <paramref name="antiderivative"/> where it crosses a branch cut add to <c>F(b) - F(a)</c> over
        /// <c>[<paramref name="lower"/>, <paramref name="upper"/>]</c>, or <see langword="null"/> where one cannot be
        /// settled.
        /// </summary>
        /// <remarks>
        /// A node that jumps by <c>J</c> at <c>t0</c> and stands in the antiderivative with the coefficient <c>c</c>
        /// makes it jump by <c>c(t0) J</c>, which <c>F(b) - F(a)</c> counts and the integral does not. At a bound on the
        /// cut, the antiderivative's value there is the one on the cut and the integral's is the one from inside the
        /// range, and they differ by the part of the jump on that side. So <c>1/(1 + (t - 3i)^2)</c> over <c>[-2, 2]</c>
        /// is <c>arctan(2 - 3i) - arctan(-2 - 3i) - pi</c>, and over the line 0.
        /// https://github.com/asc-community/AngouriMath/issues/2460
        /// </remarks>
        private static Entity? AcrossTheCuts(Entity antiderivative, Variable x,
            List<(Entity Node, Entity At, Number.Real Value, Entity Unit)> crossings, Number.Real lower, Number.Real upper,
            List<(Entity At, Number.Real Value)>? breaks)
        {
            Entity total = Number.Integer.Zero;
            // Close enough to the cut that the value has not moved by more than a part in 10^19 of the jump.
            Entity near = Number.Rational.Create(EInteger.One, EInteger.FromInt32(10).Pow(20));
            foreach (var (node, at, value, unit) in crossings)
            {
                if (value < lower || value > upper)
                    continue;
                // A pole or a jump of the real line at the same point would be read twice.
                if (breaks is { } listed && listed.Any(@break => @break.Value.EDecimal.Subtract(value.EDecimal).Abs().CompareTo(EDecimal.Create(1, -30)) < 0))
                    return null;
                var before = value > lower ? at - near : at;
                var after = value < upper ? at + near : at;
                if (StepAcross(node, x, before, after, unit) is not { } step)
                    return null;
                if (step == 0)
                    continue;
                var standIn = Variable.CreateUnique(antiderivative, "u");
                var coefficient = antiderivative.Substitute(node, standIn).Differentiate(standIn);
                if (coefficient.ContainsNode(standIn))
                    return null;
                var there = coefficient.Substitute(x, at).InnerSimplified;
                if (there.IsNaN || HoldsAnInfinity(there))
                    return null;
                total -= there * step * unit;
            }
            return total.InnerSimplified;
        }

        /// <summary>
        /// How many <paramref name="unit"/>s <paramref name="node"/> moves by from <paramref name="before"/> to
        /// <paramref name="after"/>, two points either side of a cut, or one on it and one beside it; or
        /// <see langword="null"/> where that is not a whole number.
        /// </summary>
        private static int? StepAcross(Entity node, Variable x, Entity before, Entity after, Entity unit)
        {
            var moved = ((node.Substitute(x, after) - node.Substitute(x, before)) / unit).EvalNumerical();
            if (moved is not { RealPart.EDecimal.IsFinite: true, ImaginaryPart.EDecimal.IsFinite: true })
                return null;
            var real = (double)moved.RealPart;
            var whole = System.Math.Round(real);
            if (System.Math.Abs(real - whole) > 1e-6 || System.Math.Abs((double)moved.ImaginaryPart) > 1e-6 || System.Math.Abs(whole) > 2)
                return null;
            return (int)whole;
        }

        private static bool HoldsAnIncompleteGammaFunction(Entity expr)
        {
            foreach (var node in expr.Nodes)
                if (node is IncompleteGammaf)
                    return true;
            return false;
        }

        /// <summary>
        /// Whether <paramref name="antiderivative"/> holds <c>Ei</c>, <c>Ci</c>, <c>Chi</c> or <c>li</c> of an argument that
        /// is an infinity at the finite <paramref name="bound"/>, or <c>li</c> of one that is 0 there.
        /// </summary>
        /// <remarks>
        /// There the function's value is its limit along the real line, and an argument off it tends to another: the
        /// antiderivative of <c>li(-x)</c> holds <c>Ei(2 ln(-x))</c>, which is <c>Ei(-oo) = 0</c> at 0 and tends to
        /// <c>i pi</c> from the right, where <c>2 ln(-x)</c> is <c>-oo + 2 pi i</c>, and the integral over <c>[0, 1]</c> was
        /// <c>i pi</c> off. So the limit from inside the range is taken.
        /// https://github.com/asc-community/AngouriMath/issues/2716
        /// </remarks>
        private static bool AtABranchPointOfAnIntegralFunction(Entity antiderivative, Variable x, Entity bound)
        {
            if (bound.Evaled is not Number.Real { IsFinite: true })
                return false;
            return antiderivative.Nodes.Any(node => node switch
            {
                Eif(var argument) => IsAnInfinityThere(argument),
                Cif(var argument) => IsAnInfinityThere(argument),
                Chif(var argument) => IsAnInfinityThere(argument),
                Lif(var argument) => IsAnInfinityThere(argument)
                    || argument.ContainsNode(x) && argument.Substitute(x, bound).Evaled is Number.Complex { IsZero: true },
                _ => false
            });
            bool IsAnInfinityThere(Entity argument)
                => argument.ContainsNode(x) && argument.Substitute(x, bound).Evaled is Number.Complex { IsFinite: false, IsNaN: false };
        }

        /// <summary>
        /// The antiderivative's value at one bound of a definite integral: its value there, and
        /// where that is undefined, its limit as the bound is approached from inside the range,
        /// which is what an improper integral is.
        /// </summary>
        /// <remarks>
        /// <c>-(x + 1) e^(-x)</c> at <c>+oo</c> is <c>-oo * 0</c>, which is <c>NaN</c>, so the integral
        /// of <c>x e^(-x)</c> from 0 to <c>+oo</c> was <c>NaN</c> where it is 1; and <c>x ln(x) - x</c>
        /// at 0 is <c>0 * -oo</c>, so the integral of <c>ln(x)</c> from 0 to 1 was <c>NaN</c> where it
        /// is -1. The limit is taken only where the value is undefined, so a bound the substitution
        /// answered is answered as before. Its side is known at an infinity, and at a finite bound
        /// from the other bound where both have numeric values, or it is not needed (see
        /// <see cref="BesideASymbolicBound"/>). Where the limit is undefined, the value stays undefined, as it is for <c>sin(x)</c> from 0 to <c>+oo</c>,
        /// whose antiderivative has no limit there. Where the limit is not decided there is no value,
        /// <see langword="null"/>, and the integral is left as written.
        /// <para>
        /// An infinite bound substituted can also leave an infinity standing inside the value, where the
        /// arithmetic cannot settle it because a parameter is in the way: <c>erf(+oo - y)</c>, the antiderivative
        /// of <c>e^(-(t - y)^2)</c> at <c>+oo</c>. That is not a value either, and the limit is taken there too
        /// (<paramref name="continuousInside"/> permitting; see <see cref="AtAnInfiniteBound"/>).
        /// https://github.com/asc-community/AngouriMath/issues/2451
        /// </para>
        /// </remarks>
        private static Entity? AtTheBound(Entity antiderivative, Variable x, Entity bound, Entity otherBound, bool continuousInside)
            => AtTheBoundOrBesideIt(antiderivative, x, bound, otherBound, continuousInside, out _);

        /// <summary>
        /// <paramref name="antiderivative"/> with each <c>sgn(u)</c> and <c>arccotan(u)</c> whose <c>u</c> is 0 at
        /// <paramref name="bound"/>, and each <c>sgn</c> and <c>arctan</c> of a <c>tan(v)</c> with a pole there, replaced by its
        /// limit as <c>x</c> comes to it from <paramref name="otherBound"/>; the same object where there is none.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>sgn(0)</c> is 0, which is neither limit, and <c>arccotan(0)</c> is the limit from above alone. The bounds can hold
        /// symbols, so that which of them is the greater is not known; the first derivative of <c>u</c> that is not 0 at the
        /// bound <c>b</c>, the <c>k</c>-th, has the answer: beside <c>b</c>, toward the other bound <c>c</c>, <c>u</c> has the
        /// sign of <c>u^(k)(b) (c - b)^k</c>.
        /// </para>
        /// <para>
        /// The integral of <c>sqrt((x^2 - a^2)^2)</c> over <c>[0, a]</c> was 0 where it is <c>2 |a|^3/3</c> for <c>a &gt; 0</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3115
        /// </para>
        /// </remarks>
        private static Entity TakenFromInside(Entity antiderivative, Variable x, Entity bound, Entity otherBound)
        {
            if (bound.Evaled is Number.Real { IsFinite: false } or Number.Complex { IsFinite: false })
                return antiderivative;
            var limits = new Dictionary<Entity, Entity>();
            foreach (var node in antiderivative.Nodes.Where(node => node is Signumf or Arccotanf or Arctanf && node.ContainsNode(x)).Distinct())
            {
                var argument = node.DirectChildren[0];
                if (node is not Arctanf && AtTheBoundItself(argument).Evaled is Number.Complex { IsZero: true })
                {
                    // Where the bounds are equal sgn(u) is 0 at both, and arccotan(u) is pi/2.
                    // https://github.com/asc-community/AngouriMath/issues/3164
                    if (SignBeside(argument) is { } sign)
                        limits[node] = node is Signumf ? sign
                            : (MathS.pi / 2 * (sign is Signumf(var signed) ? MathS.Signum(MathS.Arccotan(signed)) : sign)).InnerSimplified;
                    continue;
                }
                var tangents = argument.Nodes.OfType<Tanf>().Where(tangent => tangent.ContainsNode(x)).Distinct().ToList();
                if (tangents.Count != 1 || AtTheBoundItself(MathS.Cos(tangents[0].Argument)).Evaled is not Number.Complex { IsZero: true })
                    continue;
                var t = Variable.CreateUnique(antiderivative + bound + otherBound, "t");
                var ofTheTangent = node.Substitute(tangents[0], t);
                if (ofTheTangent.ContainsNode(x) || SignBeside(tangents[0].Argument - tangents[0].Argument.Substitute(x, bound)) is not { } beyond)
                    continue;
                // Beyond its pole the tangent comes from -oo, and before it goes to +oo.
                var before = LimitAtTheBound(ofTheTangent, t, Number.Real.PositiveInfinity, ApproachFrom.Left);
                var after = LimitAtTheBound(ofTheTangent, t, Number.Real.NegativeInfinity, ApproachFrom.Right);
                if (before.IsNaN || after.IsNaN || before.Nodes.Concat(after.Nodes).Any(static part => part is Limitf))
                    continue;
                limits[node] = before == after ? before : ((before + after) / 2 + (after - before) / 2 * beyond).InnerSimplified;
            }
            return limits.Count == 0 ? antiderivative : antiderivative.Replace(node => limits.TryGetValue(node, out var limit) ? limit : node);

            // The arguments of the trigonometric functions expanded first: that of cos(2x - a) at a/2 + pi/4 is pi/2.
            Entity AtTheBoundItself(Entity argument)
            {
                var there = argument.Substitute(x, bound).Replace(node => node switch
                {
                    Tanf(var inner) => MathS.Tan(inner.Expand().Simplify()),
                    Sinf(var inner) => MathS.Sin(inner.Expand().Simplify()),
                    Cosf(var inner) => MathS.Cos(inner.Expand().Simplify()),
                    _ => node
                }).Simplify();
                while (there is Providedf(var inner, _))
                    there = inner;
                return there;
            }

            Entity? SignBeside(Entity argument)
            {
                const int HighestOrder = 4;
                var derivative = argument;
                for (var order = 1; order <= HighestOrder; order++)
                {
                    derivative = derivative.Differentiate(x).InnerSimplified;
                    var there = AtTheBoundItself(derivative);
                    if (there.IsNaN || there.Evaled is Number.Complex { IsFinite: false } || there.Nodes.Any(static node => node is Derivativef))
                        return null;
                    if (there.Evaled is Number.Complex { IsZero: true })
                        continue;
                    var way = otherBound.Evaled is Number.Real { IsFinite: false } infinite
                        ? infinite.IsPositive ? Integer.One : Integer.MinusOne : (otherBound - bound).Simplify();
                    return MathS.Signum(order % 2 == 0 ? there : (there * way).Simplify()) is var sign && sign.Evaled is Integer known ? known : sign;
                }
                return null;
            }
        }

        /// <summary>
        /// <see cref="AtTheBound"/>, and in <paramref name="besideItsBreaks"/> whether that is the limit of
        /// <see cref="BesideASymbolicBound"/>, which holds where no other break is between the bounds.
        /// </summary>
        private static Entity? AtTheBoundOrBesideIt(Entity antiderivative, Variable x, Entity bound, Entity otherBound, bool continuousInside, out bool besideItsBreaks)
        {
            besideItsBreaks = false;
            if (WithTheStepsTakenAtInfinity(antiderivative, x, bound) is not { } stepsTaken)
                return null;
            antiderivative = WithRealLogarithmsAtASymbolicBound(stepsTaken, x, bound, otherBound);
            if (bound.Evaled is Number.Real { EDecimal: var infinite } && infinite.IsInfinity()
                && antiderivative.Nodes.Any(node => node is SumOverSetf sum && sum.ContainsNode(x)))
                return AtAnInfiniteBoundThroughSumsOverRoots(antiderivative, x, bound, otherBound, continuousInside, infinite.IsPositiveInfinity());
            // The powers of x are not merged in an antiderivative, and one at a time they ask more of the exponents than their
            // product does: x x^a x^(b - a), of x^b. https://github.com/asc-community/AngouriMath/issues/3137
            // At +oo, and where the product has a value at the point, so that one that grows there is left to the limit.
            if (bound.Evaled == Number.Real.PositiveInfinity)
                antiderivative = Functions.Algebra.LimitSolvers.WithThePowersOfAPositive(antiderivative, x);
            var value = antiderivative.Substitute(x, bound);
            if (bound.IsFinite && Functions.Algebra.LimitSolvers.WithTheProductsThatVanishAt(antiderivative, x, bound, otherBound) is var vanishing
                && !ReferenceEquals(vanishing, antiderivative) && !value.InnerSimplified.IsNaN)
                value = (antiderivative = vanishing).Substitute(x, bound);
            // -a + a is not folded, so an antiderivative undefined at a bound that holds a symbol is not seen to be from its
            // value there: that of ln(x + a), (x + a) ln(x + a) - x, at -a. Where it can be settled no other way, it is
            // answered as it is where its value is only infinite.
            if (bound.Evaled is not Number.Real && IsSingularAt(antiderivative, x, bound))
            {
                var beside = BesideASymbolicBound(antiderivative, x, bound, otherBound, value);
                besideItsBreaks = beside is { IsNaN: false };
                return besideItsBreaks ? beside : value.Simplify().IsNaN ? null : value;
            }
            if (!value.InnerSimplified.IsNaN && !AtABranchPointOfAnIntegralFunction(antiderivative, x, bound))
                return continuousInside && AtAnInfiniteBound(antiderivative, x, bound, value) is { } atInfinity ? atInfinity
                    : AnInfinityInTwoDirections(antiderivative, x, bound, value) ?? value;
            // The bounds' values, so that a bound written as pi or 2 pi is placed as well as 3.
            ApproachFrom? side = (bound.Evaled, otherBound.Evaled) switch
            {
                (Number.Real { EDecimal: var at }, _) when at.IsPositiveInfinity() => ApproachFrom.Left,
                (Number.Real { EDecimal: var at }, _) when at.IsNegativeInfinity() => ApproachFrom.Right,
                (Number.Real at, Number.Real other) when at > other => ApproachFrom.Left,
                (Number.Real at, Number.Real other) when at < other => ApproachFrom.Right,
                _ => null
            };
            if (side is not { } inside)
            {
                besideItsBreaks = bound.Evaled is not Number.Real || otherBound.Evaled is not Number.Real;
                if (!besideItsBreaks)
                    return value;
                if (BesideASymbolicBound(antiderivative, x, bound, otherBound, value) is { } beside)
                    return beside;
                besideItsBreaks = false;
                return ContinuedToTheBound();
            }
            // An antiderivative in the incomplete gamma function undefined at a bound is left as written rather than
            // taken to its limit there: x^3 (-x^4)^(-3/4) gamma(3/4, -x^4), the integral of x^2 e^(x^4), is 0 times an
            // infinity at 0, and its limit went through l'Hopital's rule on the whole product, differentiating the function
            // and evaluating Gamma(3/4) at every step, for over a minute. https://github.com/asc-community/AngouriMath/issues/2075
            if (HoldsAnIncompleteGammaFunction(antiderivative))
                return null;
            if (WithTheRootSumsBeside(antiderivative, x, bound, inside) is not { } nearing)
                return null;
            var limit = LimitAtTheBound(nearing, x, bound, inside);
            // A limit that is not decided is no value: the integral is left as written. Undefined would say it does not
            // exist, and the integral of ln(x) erf(x) from 0 to 1 was NaN where it is -0.2613, for want of erf's limit at
            // 0. https://github.com/asc-community/AngouriMath/issues/2081
            if (limit.Nodes.Any(node => node is Limitf))
                return ContinuedToTheBound();
            return limit.IsNaN ? value : limit;

            // Its value there, for the values of its symbols nothing in it is singular at the bound for, as ln(a x^2 + b) is at 0
            // for b = 0.
            Entity? ContinuedToTheBound()
                => WithTheGuardTakenBeside(antiderivative, x) is { } guarded
                    && !guarded.Nodes.Any(node => node is Signumf or Arccotanf or Argf or Floorf or Ceilf or Roundf && node.ContainsNode(x))
                    && SingularAtZerosOf(guarded).Where(argument => argument.ContainsNode(x)).Distinct()
                        .Aggregate(guarded, (all, argument) => new Providedf(all, new Notf(new Equalsf(argument, Integer.Zero)))).Substitute(x, bound) is var continued
                    && !continued.InnerSimplified.IsNaN ? continued : null;
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with each part <c>not c x = 0</c> of the condition it is provided under written
        /// <c>not c = 0</c>, which is what it says of the points beside its zero, where a limit is taken; <see langword="null"/>
        /// where it has none.
        /// </summary>
        /// <remarks>
        /// That of <c>x/(a x^2 + b)</c> for <c>4 a b = 0</c> is <c>ln(a x^2 + b)/(2 a)</c> provided <c>not 2 a x = 0</c>, and has
        /// the limit <c>ln(b)/(2 a)</c> at 0. https://github.com/asc-community/AngouriMath/issues/3142
        /// </remarks>
        private static Entity? WithTheGuardTakenBeside(Entity antiderivative, Variable x)
        {
            if (antiderivative is not Providedf(var body, var guard) || body is Providedf)
                return null;
            var beside = Beside(guard);
            return beside == guard ? null : new Providedf(body, beside);

            Entity Beside(Entity condition) => condition switch
            {
                Andf(var left, var right) => new Andf(Beside(left), Beside(right)),
                Notf(Equalsf(var side, Integer { IsZero: true })) when side.ContainsNode(x)
                    && TreeAnalyzer.TryGetPolyLinear(side, x, out var slope, out _) => new Notf(new Equalsf(slope, Integer.Zero)),
                _ => condition
            };
        }

        /// <summary>
        /// The limit of an <paramref name="antiderivative"/> undefined at a finite <paramref name="bound"/>, where the bounds
        /// have no order that is known because one holds a symbol: the limit from both sides where they agree, and each on
        /// the condition that the range is on its side where they do not; <see langword="null"/> where it is not decided,
        /// or the antiderivative may break elsewhere between the bounds.
        /// </summary>
        /// <remarks>
        /// The value there is undefined, which says that the integral has none, and that of <c>ln(x)</c> over
        /// <c>[0, a]</c> was <c>NaN</c> where it is <c>a ln(a) - a</c>. The antiderivative's other breaks bound what
        /// <c>F(b) - F(a)</c> answers: that of <c>sqrt(1 - cos(x))</c>, <c>-2 sin(x)/sqrt(1 - cos(x))</c>, steps at 0 and
        /// at each whole turn, and the answer over <c>[0, a]</c> is through it only for <c>a</c> up to the next one.
        /// https://github.com/asc-community/AngouriMath/issues/3075
        /// </remarks>
        private static Entity? BesideASymbolicBound(Entity antiderivative, Variable x, Entity bound, Entity otherBound, Entity value)
        {
            // A condition on the symbols alone is not the limit's to take.
            if (antiderivative is Providedf(var body, var condition) && !condition.ContainsNode(x))
                return BesideASymbolicBound(body, x, bound, otherBound, value) is { } underTheCondition ? new Providedf(underTheCondition, condition) : null;
            if (HoldsAnIncompleteGammaFunction(antiderivative) || antiderivative.Nodes.Any(node => node is SumOverSetf sum && sum.ContainsNode(x))
                || NearestBreaksBeside(antiderivative, x, bound) is not var (below, above))
                return null;
            var fromAbove = LimitAtTheBound(antiderivative, x, bound, ApproachFrom.Right);
            if (fromAbove.Nodes.Any(node => node is Limitf))
                return null;
            var fromBelow = LimitAtTheBound(antiderivative, x, bound, ApproachFrom.Left);
            var belowIsDecided = !fromBelow.Nodes.Any(node => node is Limitf);
            if (fromAbove.IsNaN && fromBelow.IsNaN)
                return value;
            if (belowIsDecided && !fromAbove.IsNaN && !fromBelow.IsNaN
                && (fromAbove == fromBelow || (fromAbove - fromBelow).Simplify() is Number.Complex { IsZero: true }))
                return (below, above) switch
                {
                    (null, null) => fromAbove,
                    ({ } least, null) => new Providedf(fromAbove, otherBound > least),
                    (null, { } most) => new Providedf(fromAbove, otherBound < most),
                    ({ } least, { } most) => new Providedf(fromAbove, (otherBound > least) & (otherBound < most))
                };
            var whereAbove = new Providedf(fromAbove, above is { } next ? (otherBound > bound) & (otherBound < next) : otherBound > bound);
            return belowIsDecided
                ? new Piecewise(new[] { whereAbove, new Providedf(fromBelow, below is { } last ? (otherBound < bound) & (otherBound > last) : otherBound < bound) })
                : whereAbove;
        }

        /// <summary>
        /// The breaks of <paramref name="antiderivative"/> nearest to <paramref name="bound"/>, below it and above it, each
        /// <see langword="null"/> where there is none on that side; and <see langword="null"/> as a whole where they cannot
        /// be listed.
        /// </summary>
        private static (Entity? Below, Entity? Above)? NearestBreaksBeside(Entity antiderivative, Variable x, Entity bound)
        {
            var at = bound.Evaled as Number.Real;
            (Entity At, Number.Real Value)? below = null, above = null;
            return Read(antiderivative) ? (below?.At, above?.At) : null;

            bool Read(Entity node)
            {
                if (!node.ContainsNode(x))
                    return true;
                if (at is { IsFinite: true } && node.Vars.All(variable => variable == x))
                    return ReadBeside(node, at);
                var argument = node switch
                {
                    Divf(_, var denominator) => denominator,
                    Powf(_, Number.Real { IsNegative: false }) => null,
                    Powf(var @base, _) => @base,
                    Logf(_, var antilogarithm) => antilogarithm,
                    Signumf(var signed) => signed,
                    Arccotanf(var inner) => inner,
                    Eif(var inner) => inner,
                    Cif(var inner) => inner,
                    Chif(var inner) => inner,
                    _ => null
                };
                return node is not (Tanf or Cotanf or Secantf or Cosecantf or Argf or Lif or Arcsecantf or Arccosecantf)
                    && (argument is null || !argument.ContainsNode(x) || BreaksOnlyAtTheBound(argument)) && node.DirectChildren.All(Read);
            }

            // Two periods of the common functions are enough for the nearest breaks where they cannot all be listed.
            bool ReadBeside(Entity node, Number.Real point)
            {
                var span = Integer.Create(13);
                var breaksAbove = AntiderivativeBreaks.Inside(node, x, point, Number.Real.PositiveInfinity)
                    ?? (AntiderivativeBreaks.Inside(node, x, point, (Number.Real)(point + span)) is { Count: > 0 } nearAbove ? nearAbove : null);
                var breaksBelow = AntiderivativeBreaks.Inside(node, x, Number.Real.NegativeInfinity, point)
                    ?? (AntiderivativeBreaks.Inside(node, x, (Number.Real)(point - span), point) is { Count: > 0 } nearBelow ? nearBelow : null);
                if (breaksAbove is null || breaksBelow is null)
                    return false;
                if (breaksAbove.Count > 0 && (above is not { } nearestAbove || breaksAbove[0].Value < nearestAbove.Value))
                    above = breaksAbove[0];
                if (breaksBelow.Count > 0 && (below is not { } nearestBelow || breaksBelow[breaksBelow.Count - 1].Value > nearestBelow.Value))
                    below = breaksBelow[breaksBelow.Count - 1];
                return true;
            }

            // With a symbol in the way, only an argument that is linear in x and 0 at the bound, or never 0 beside it; a
            // factor of one with no symbol in it is read as above.
            bool BreaksOnlyAtTheBound(Entity argument)
            {
                while (argument is Powf(var inner, Number.Real { IsPositive: true }))
                    argument = inner;
                if (argument is Divf(var numerator, _))
                {
                    if (!numerator.ContainsNode(x))
                        return true;
                    argument = numerator;
                }
                if (argument is Mulf(var left, var right))
                    return (!left.ContainsNode(x) || BreaksOnlyAtTheBound(left)) && (!right.ContainsNode(x) || BreaksOnlyAtTheBound(right));
                if (at is { IsFinite: true } && argument.Vars.All(variable => variable == x))
                    return ReadBeside(MathS.Ln(argument), at);
                return IsASumOfEvenPowers(argument, x)
                    || TreeAnalyzer.TryGetPolyLinear(argument, x, out _, out _) && IsZeroAt(argument, x, bound);
            }
        }

        /// <summary>
        /// Whether <paramref name="argument"/> is a sum of even powers and positive numbers with one of them free of
        /// <paramref name="x"/>, such as <c>x^2 + a^2</c>, which for real values of its symbols is 0 at no <paramref name="x"/>
        /// but where that one is 0.
        /// </summary>
        private static bool IsASumOfEvenPowers(Entity argument, Variable x)
            => argument is Sumf && Sumf.LinearChildren(argument).ToList() is var terms && terms.All(IsNotNegative)
                && terms.Any(term => !term.ContainsNode(x) && term.Evaled is not Number.Complex { IsZero: true })
                && argument.Nodes.All(node => node is Variable or Number.Real or Sumf or Minusf or Mulf or Powf(_, Integer));

        private static bool IsNotNegative(Entity term) => term switch
        {
            Number.Real { IsNegative: false } => true,
            Powf(_, Integer { EInteger: { IsEven: true, Sign: > 0 } }) => true,
            Mulf(var left, var right) => IsNotNegative(left) && IsNotNegative(right),
            _ => false
        };

        /// <summary>
        /// Whether a logarithm's argument, a denominator or the base of a negative power in
        /// <paramref name="antiderivative"/> is 0 at <paramref name="bound"/>.
        /// </summary>
        private static bool IsSingularAt(Entity antiderivative, Variable x, Entity bound)
            => SingularAtZerosOf(antiderivative).Any(argument => argument.ContainsNode(x) && IsZeroAt(argument, x, bound));

        /// <summary>Each logarithm's argument, denominator and base of a negative power in <paramref name="expr"/>.</summary>
        private static IEnumerable<Entity> SingularAtZerosOf(Entity expr)
            => expr.Nodes.Select(static node => node switch
                {
                    Divf(_, var denominator) => denominator,
                    Powf(var @base, Number.Real { IsNegative: true }) => @base,
                    _ => LogarithmicArgument(node)
                }).OfType<Entity>();

        /// <summary>Whether <paramref name="argument"/> is seen to be 0 at <paramref name="at"/>, which can hold symbols.</summary>
        private static bool IsZeroAt(Entity argument, Variable x, Entity at)
        {
            var there = argument.Substitute(x, at).InnerSimplified;
            if (there is not Number && there.Vars.Any())
                there = there.Simplify();
            while (there is Providedf(var inner, _))
                there = inner;
            return there is Number.Complex { IsZero: true };
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with each logarithm whose argument is 0 at one of two bounds, one of them
        /// holding a symbol, taken of the argument's modulus, where the argument is real for real values of its symbols.
        /// </summary>
        /// <remarks>
        /// As <see cref="WithRealLogarithms"/> between numeric bounds: there the logarithm at the other bound stands beside
        /// an infinity, and its imaginary part is not the integral's. That of <c>1/(x - a)</c> over <c>[0, a]</c> was
        /// <c>-oo - ln(-a)</c>, which is <c>-oo - i pi</c> at <c>a = 1</c>, where it is <c>-oo</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3080
        /// </remarks>
        private static Entity WithRealLogarithmsAtASymbolicBound(Entity antiderivative, Variable x, Entity bound, Entity otherBound)
        {
            if (bound.Evaled is Number.Real && otherBound.Evaled is Number.Real)
                return antiderivative;
            var taken = new HashSet<Entity>(antiderivative.Nodes.Where(node =>
                LogarithmicArgument(node) is { } argument && argument.ContainsNode(x)
                && argument.Nodes.All(part => part is Variable or Number.Real or Sumf or Minusf or Mulf or Divf or Powf(_, Integer))
                && (IsZeroAt(argument, x, bound) || IsZeroAt(argument, x, otherBound))));
            return taken.Count == 0 || !taken.All(node => StandsAlone(antiderivative, node, x)) ? antiderivative
                : antiderivative.Replace(node => taken.Contains(node) ? OfArgument(node, new Absf(LogarithmicArgument(node)!)) : node);
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with each <c>sgn(u)</c>, <c>arccotan(u)</c> and <c>arg(u)</c> whose <c>u</c>
        /// tends to 0 at an infinite <paramref name="bound"/> replaced by its limit there, or <see langword="null"/> where
        /// that limit is not decided.
        /// </summary>
        /// <remarks>
        /// <see cref="FromInside"/> has replaced them where the breaks between two numeric bounds are listed. Elsewhere the
        /// step was taken at 0 still: <c>sgn(1/x)/(1 + x^2)</c> over <c>[a, +oo)</c> had 0 for its part at <c>+oo</c>, where
        /// it is <c>pi/2</c>. https://github.com/asc-community/AngouriMath/issues/3078
        /// </remarks>
        private static Entity? WithTheStepsTakenAtInfinity(Entity antiderivative, Variable x, Entity bound)
        {
            if (bound.Evaled is not Number.Real { EDecimal: var at } || !at.IsInfinity())
                return antiderivative;
            var side = at.IsPositiveInfinity() ? ApproachFrom.Left : ApproachFrom.Right;
            foreach (var step in antiderivative.Nodes.Where(node => node is Signumf or Arccotanf or Argf && node.ContainsNode(x)).Distinct().ToList())
            {
                var argument = step.DirectChildren[0];
                var there = argument.Substitute(x, bound).InnerSimplified;
                // a/+oo is not settled by the arithmetic, and its limit is 0.
                if (there is not Number && HoldsAnInfinity(there))
                    there = LimitAtTheBound(argument, x, bound, side);
                if (there.Evaled is not Number.Complex { IsZero: true })
                    continue;
                var limit = LimitAtTheBound(step, x, bound, side);
                if (limit.IsNaN || limit.Nodes.Any(node => node is Limitf))
                    return null;
                antiderivative = antiderivative.Replace(node => node == step ? limit : node);
            }
            return antiderivative;
        }

        /// <summary>
        /// The antiderivative's value at an infinite bound where it holds a sum over the roots of a polynomial, each such
        /// sum taken at <c>+oo</c> to its limit 0 where that is shown; or <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The antiderivative of <c>1/(x^3 + x + 1)</c> is <c>sum(ln(x - r) / (3 r^2 + 1), r)</c> over the roots of
        /// <c>r^3 + r + 1</c>. At <c>+oo</c> it was <c>sum(ln(+oo - r) / (3 r^2 + 1), r)</c>, which nothing settles and
        /// which evaluates to <c>NaN</c>, and the integral over <c>[0, +oo)</c> simplified to <c>NaN</c>, where it is
        /// <c>0.92176...</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2624
        /// </para>
        /// <para>
        /// <c>sum(c(r) ln(x - r))</c> is <c>(sum c(r)) ln(x) + sum(c(r) ln(1 - r/x))</c> for <c>x</c> past every root's
        /// modulus, the principal logarithm being continuous near 1. The second part tends to 0 at <c>+oo</c>. The first
        /// is 0 where <c>c(r)</c> is <c>N(r) / p'(r)</c> with <c>p</c> square-free and <c>N</c> of degree at most
        /// <c>deg p - 2</c>, by the Euler–Jacobi identity <c>sum r^k / p'(r) = 0</c> for <c>k &lt;= n - 2</c>. That is
        /// what the integral's convergence at <c>+oo</c> asks of a rational integrand, and the sum is then 0 at the
        /// bound exactly. A sum not shown so, and any at <c>-oo</c>, where <c>ln(x - r)</c> takes a branch of each root's
        /// own, leave the bound with no value.
        /// </para>
        /// </remarks>
        private static Entity? AtAnInfiniteBoundThroughSumsOverRoots(Entity antiderivative, Variable x, Entity bound,
            Entity otherBound, bool continuousInside, bool positive)
        {
            if (!positive)
                return null;
            // Each sum replaced by sigma ln(x), which differs from it by what tends to 0, so that its growth meets the
            // other logarithms' and the gathering cancels them together: -3/4 ln(x - 1) beside a sum with sigma = 3/4,
            // in the antiderivative of (x + 2)/(x^4 - 2x^3 - 2x + 3), left the integral over [3, +oo) unevaluated where
            // only a sum with sigma = 0 was taken. https://github.com/asc-community/AngouriMath/issues/2636
            var settled = antiderivative.Replace(node =>
                node is SumOverSetf sum && sum.ContainsNode(x) && GrowthAtPlusInfinity(sum, x) is { } sigma
                    ? sigma == Integer.Zero ? Integer.Zero : sigma * MathS.Ln(x)
                    : node);
            if (settled.Nodes.Any(node => node is SumOverSetf sum && sum.ContainsNode(x)))
                return null;
            return AtTheBound(settled.InnerSimplified, x, bound, otherBound, continuousInside);
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with each sum over the roots of a polynomial <c>p</c>, <c>sum(c(r) ln(u - r))</c>
        /// with <c>u</c> a function of <paramref name="x"/> other than <paramref name="x"/>, replaced by its limit as
        /// <paramref name="x"/> nears <paramref name="at"/> from <paramref name="side"/>; or <see langword="null"/> where
        /// one is not decided.
        /// </summary>
        /// <remarks>
        /// A half-angle substitution writes such a sum with <c>u = tan(x/2)</c>, which the limit took apart and did not
        /// come back from. With <c>t</c> for <c>u</c>, the sum is continuous at every <c>t</c> that is not a real root, and
        /// at an infinite <c>t</c> it is <c>sigma ln(abs(t))</c> plus a part with a limit, where <c>sigma = 0</c> (see
        /// <see cref="GrowthAtPlusInfinity"/>): at <c>+oo</c>, <c>ln(t - r) = ln(t) + ln(1 - r/t)</c>, and the limit is 0.
        /// At <c>-oo</c>, <c>ln(t - r) = ln(-t) + ln(-1 - r/t)</c>, and <c>-1 - r/t</c> nears <c>-1</c> from below the
        /// cut where <c>Im r &gt; 0</c> and from above where <c>Im r &lt; 0</c>: the limit is
        /// <c>sum(-i pi sgn(Im r) c(r))</c>, where <c>p</c> has no real root to make the side undecided.
        /// https://github.com/asc-community/AngouriMath/issues/2868
        /// </remarks>
        private static Entity? WithTheRootSumsBeside(Entity antiderivative, Variable x, Entity at, ApproachFrom side)
        {
            foreach (var sum in antiderivative.Nodes.OfType<SumOverSetf>().Where(sum => sum.ContainsNode(x)).Distinct().ToList())
            {
                if (Functions.Algebra.AntiderivativeBreaks.ArgumentOfTheRoots(sum, x) is not { } argument)
                    return null;
                if (argument == x)
                    continue;
                if (Beside(sum, argument) is not { } value)
                    return null;
                antiderivative = antiderivative.Replace(node => node == sum ? value : node);
            }
            return antiderivative;

            Entity? Beside(SumOverSetf sum, Entity argument)
            {
                if (sum.Var is not Variable root)
                    return null;
                var limit = LimitAtTheBound(argument, x, at, side);
                if (limit.Nodes.Any(node => node is Limitf) || limit.Evaled is not Number.Real { IsNaN: false } there)
                    return null;
                var t = Variable.CreateUnique(sum, "t");
                var inT = new SumOverSetf(sum.Expression.Substitute(argument, t), root, sum.Over);
                if (AntiderivativeBreaks.RootPolynomial(inT, t) is not { } polynomial)
                    return null;
                if (there.IsFinite)
                    // Not at a real root, where the sum has a pole.
                    return polynomial.Substitute(t, there).Evaled is Number.Complex { IsZero: false, IsFinite: true } beside
                        && beside.Abs().EDecimal.CompareTo(PeterO.Numbers.EDecimal.Create(1, -30)) > 0
                        ? inT.Substitute(t, limit)
                        : null;
                if (GrowthAtPlusInfinity(inT, t) is not Integer { IsZero: true })
                    return null;
                if (there.IsPositive)
                    return Integer.Zero;
                var realRoots = new List<(Entity At, Number.Real Value)>();
                if (!AntiderivativeBreaks.ZerosOf(polynomial, t, Number.Real.NegativeInfinity, Number.Real.PositiveInfinity, realRoots)
                    || realRoots.Count > 0)
                    return null;
                var logarithm = inT.Expression.Nodes.First(node =>
                    node is Logf(var logBase, Minusf(var variable, var subtracted)) && logBase == MathS.e && variable == t && subtracted == root);
                return new SumOverSetf(inT.Expression.Substitute(logarithm, -MathS.i * MathS.pi * MathS.Signum(MathS.Im(root))), root, sum.Over);
            }
        }

        /// <summary>
        /// The multiple <c>sigma = sum c(r)</c> of <c>ln(x)</c> that <paramref name="sum"/>, <c>sum(c(r) ln(x - r))</c> over
        /// the roots of a square-free polynomial <c>p</c> of degree <c>n</c>, grows like at <c>+oo</c>, where
        /// <c>c(r) p'(r)</c> is a polynomial <c>N(r)</c> of degree at most <c>n - 1</c>; or <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// By the Euler–Jacobi identity <c>sum r^k / p'(r)</c> is 0 for <c>k &lt;= n - 2</c> and <c>1 / lead(p)</c> for
        /// <c>k = n - 1</c>, so <c>sigma</c> is the coefficient of <c>r^(n - 1)</c> in <c>N</c> over <c>p</c>'s leading
        /// coefficient, exactly (see <see cref="AtAnInfiniteBoundThroughSumsOverRoots"/>).
        /// </remarks>
        private static Entity? GrowthAtPlusInfinity(SumOverSetf sum, Variable x)
        {
            if (sum.Var is not Variable root || AntiderivativeBreaks.RootPolynomial(sum, x) is not { } polynomial)
                return null;
            var logarithm = sum.Expression.Nodes.FirstOrDefault(node =>
                node is Logf(var logBase, Minusf(var variable, var subtracted)) && logBase == MathS.e && variable == x && subtracted == root);
            if (logarithm is null)
                return null;
            var standIn = Variable.CreateUnique(sum, "u");
            var linear = sum.Expression.Substitute(logarithm, standIn);
            var coefficient = linear.Differentiate(standIn).InnerSimplified;
            if (coefficient.ContainsNode(standIn) || coefficient.ContainsNode(x)
                || Bare((linear - coefficient * standIn).Simplify()) != Integer.Zero)
                return null;
            if (MathS.Polynomials.SquareFreePart(polynomial, x) is not { } squareFree
                || DegreeIn(squareFree, x) is not { } squareFreeDegree
                || DegreeIn(polynomial, x) is not { } degree || squareFreeDegree != degree || degree < 2)
                return null;
            // A condition the simplification writes on, that 3 r^2 + 1 is not 0, holds at every root of a
            // square-free p, where p'(r) is not 0.
            var numerator = Bare((coefficient.Substitute(root, x) * polynomial.Differentiate(x)).Simplify());
            if (numerator == Integer.Zero)
                return Integer.Zero;
            if (DegreeIn(numerator, x) is not { } numeratorDegree || numeratorDegree > degree - 1)
                return null;
            if (numeratorDegree <= degree - 2)
                return Integer.Zero;
            return CoefficientOf(polynomial, degree) is { } leading && CoefficientOf(numerator, degree - 1) is { } top
                ? (top / leading).InnerSimplified
                : null;

            Entity? CoefficientOf(Entity polynomial, int power)
                => Functions.Algebra.LimitSolvers.ParseAsPolynomial(polynomial, x) is { } monomials
                   && monomials.FirstOrDefault(monomial => monomial.Key.CompareTo(PeterO.Numbers.EDecimal.FromInt32(power)) == 0) is { Value: { } coefficient }
                    ? coefficient
                    : null;

            static Entity Bare(Entity expr)
            {
                while (expr is Providedf(var inner, _))
                    expr = inner;
                return expr;
            }

            static int? DegreeIn(Entity polynomial, Variable x)
            {
                if (Functions.Algebra.LimitSolvers.ParseAsPolynomial(polynomial, x) is not { } monomials
                    || monomials.Values.Any(coefficient => coefficient.ContainsNode(x)))
                    return null;
                if (monomials.Count == 0)
                    return 0;
                var highest = monomials.Keys.Max()!;
                return highest.IsInteger() && highest.Sign >= 0 && highest.CompareTo(PeterO.Numbers.EDecimal.FromInt32(1000)) < 0
                    ? highest.ToInt32Checked() : null;
            }
        }

        /// <summary>
        /// The antiderivative's limit at an infinite bound, where substituting the bound left an infinity inside
        /// the value, or <see langword="null"/> to keep the substituted value as it was.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>erf(+oo - y)</c> is left as it is by the arithmetic, since <c>y</c> could itself be infinite; but an
        /// integral with a parameter is a function of that parameter at each of its finite values, and the limit
        /// of <c>erf(t - y)</c> as <c>t</c> grows reads <c>y</c> as exactly that, a finite constant, and is 1. So
        /// <c>e^(-(t - y)^2)</c> over the line is <c>sqrt(pi)</c> rather than a difference of two unsettled error
        /// functions. https://github.com/asc-community/AngouriMath/issues/2451
        /// </para>
        /// <para>
        /// It is taken only where the antiderivative was read to be continuous across the range, so that the limit
        /// at the end is the whole integral and not the last piece of it: <c>1/(t^2 + y^2)</c>'s antiderivative
        /// for <c>y^2 &lt; 0</c> is a logarithm with zeros at <c>t = ±sqrt(-y^2)</c>, which cannot be listed for a
        /// symbolic <c>y</c>, and taking its limits would answer 0, the principal value, where a concrete <c>y = i</c>
        /// answers <c>NaN</c>. What the breaks read is the real line with the parameters real: <c>arctan(t - y)</c>
        /// is continuous in <c>t</c> for every real <c>y</c>, but for <c>|Im y| &gt; 1</c> it crosses arctan's cut,
        /// and the integral of <c>1/(1 + (t - y)^2)</c> over the line is 0 there and not <c>pi</c>. A symbol is read as
        /// real wherever the breaks are read, so that is the answer for a symbolic <c>y</c>; at a concrete <c>y</c> off
        /// the line the crossing is placed, and the answer is 0 (see <see cref="AcrossTheCuts"/>).
        /// https://github.com/asc-community/AngouriMath/issues/2460
        /// </para>
        /// <para>
        /// A limit that is undecided, undefined, or still holds an infinity inside it -- <c>e^(-y t)</c> at
        /// <c>+oo</c> depends on the sign of <c>y</c>, and the limit says so by staying <c>e^(+oo * -y)</c> -- leaves
        /// the substituted value as it was.
        /// </para>
        /// </remarks>
        private static Entity? AtAnInfiniteBound(Entity antiderivative, Variable x, Entity bound, Entity value)
        {
            if (bound.Evaled is not Number.Real { EDecimal: var at } || !at.IsInfinity())
                return null;
            var settled = value.InnerSimplified;
            if (settled is Number || !HoldsAnInfinity(settled) || HoldsAnIncompleteGammaFunction(antiderivative))
                return null;
            var limit = LimitAtTheBound(antiderivative, x, bound, at.IsPositiveInfinity() ? ApproachFrom.Left : ApproachFrom.Right);
            if (limit.IsNaN || limit.Nodes.Any(node => node is Limitf) || (limit is not Number && HoldsAnInfinity(limit)))
                return null;
            return limit;
        }

        /// <summary>
        /// The antiderivative's limit at an infinite bound where substituting the bound gave infinities in both parts, or
        /// <see langword="null"/> to keep the substituted value.
        /// </summary>
        /// <remarks>
        /// Substituted, each term is taken to its own infinity and the parts are added one by one, so a real term growing
        /// like <c>x^2</c> beside an imaginary one growing like <c>x^3</c> is <c>-oo + +ooi</c>, an infinity in the direction
        /// <c>3 pi / 4</c>, where the value's direction tends to <c>pi / 2</c> and the limit is <c>+ooi</c>: the
        /// antiderivative of <c>x^2 artanh(1 - x)</c> at <c>+oo</c>, <c>x^3 ln(2/x - 1) / 6 - x^2 / 6 + ...</c>. A finite part
        /// beside an infinity does not move its direction, so only a value infinite in both parts is asked again. Where
        /// the limit is not decided, the value is kept.
        /// https://github.com/asc-community/AngouriMath/issues/2716
        /// </remarks>
        private static Entity? AnInfinityInTwoDirections(Entity antiderivative, Variable x, Entity bound, Entity value)
        {
            if (bound.Evaled is not Number.Real { EDecimal: var at } || !at.IsInfinity()
                || value.InnerSimplified is not Number.Complex { RealPart.EDecimal: var real, ImaginaryPart.EDecimal: var imaginary }
                || !real.IsInfinity() || !imaginary.IsInfinity() || HoldsAnIncompleteGammaFunction(antiderivative))
                return null;
            var limit = LimitAtTheBound(antiderivative, x, bound, at.IsPositiveInfinity() ? ApproachFrom.Left : ApproachFrom.Right);
            return limit.IsNaN || limit.Nodes.Any(node => node is Limitf) ? null : limit;
        }

        private static bool HoldsAnInfinity(Entity expr)
        {
            foreach (var node in expr.Nodes)
                if (node is Number.Complex number && (!number.RealPart.EDecimal.IsFinite || !number.ImaginaryPart.EDecimal.IsFinite))
                    return true;
            return false;
        }

        /// <summary>
        /// The antiderivative's limit at a bound, remembered under the settings it was taken in, as
        /// the cache of answers remembers an antiderivative. A definite integral left as written is evaluated
        /// again by every candidate <c>Simplify</c> tries, and the limit that left it so is the slow part: at 0,
        /// the antiderivative of <c>ln(x) erf(x)</c> is an infinity less an infinity that l'Hopital's rule does
        /// not settle, two seconds of search each time, and the simplification ran past two minutes.
        /// https://github.com/asc-community/AngouriMath/issues/2081
        /// </summary>
        private static Entity LimitAtTheBound(Entity antiderivative, Variable x, Entity bound, ApproachFrom side, bool budgeted = true, int limits = LimitsAtABound)
        {
            if (limitsAtBounds is null || limitsAtBoundsUnder is null || !SettingsState.StillHolds(limitsAtBoundsUnder))
            {
                limitsAtBounds = new();
                limitsAtBoundsUnder = SettingsState.Snapshot();
            }
            var into = limitsAtBounds;
            var stamp = limitsAtBoundsUnder;
            var key = (antiderivative, x, bound, side, limits);
            if (into.TryGetValue(key, out var known))
                return known;
            // Within a budget of the limits it asks along the way. Past it the limit is undecided and the integral left
            // as written, which is no wrong answer. The most a decided limit at a bound took in the tests is 957; one
            // spelling of the antiderivative of ln(x) Si(x) took over 38,000 in forty seconds without deciding.
            Entity Taken() => (bound.Evaled is Number.Real { EDecimal: var at } && at.IsInfinity() ? WithItsLogarithmsGathered(antiderivative, x, bound, side) : antiderivative)
                .Limit(x, bound, side);
            var limit = budgeted ? Functions.Algebra.LimitFunctional.WithinABudget(limits, Taken) : Taken();
            if (SettingsState.StillHolds(stamp))
            {
                if (into.Count >= 256)
                    into.Clear();
                into[key] = limit;
            }
            return limit;
        }
        /// <summary>
        /// <paramref name="antiderivative"/> with its logarithms whose multiples are rational multiples of each other
        /// gathered into one, <c>c ln(a) + r c ln(b)</c> into <c>c ln(a b^r)</c>, where each argument is positive on
        /// the way to <paramref name="bound"/>; as it is where none are.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The antiderivative of a rational function with quadratic factors is a sum of a logarithm and an
        /// arctangent for each, and at an infinite bound each logarithm diverges while their sum does not:
        /// <c>1/(x^8 + 1)</c> has four, in pairs <c>c ln(a) - c ln(b)</c>, among four arctangents. The limit takes the
        /// sum apart by its binary tree, in which no two of the logarithms that cancel stand together, and took nine
        /// seconds to put them back. The integral of <c>1/(x^6 + 1)</c> over <c>[0, +oo)</c> took 48, and that of
        /// <c>1/(x^4 + 1)</c> seven. Gathered, each pair is the logarithm of a quotient tending to 1, and each of these
        /// takes under a second.
        /// https://github.com/asc-community/AngouriMath/issues/2619
        /// </para>
        /// <para>
        /// <c>ln(a) + r ln(b) = ln(a b^r)</c> holds for <c>a</c> and <c>b</c> positive and <c>r</c> rational, and only
        /// up to a multiple of <c>2 pi i</c> otherwise, so an argument that is not positive on the way is left out:
        /// at <c>-oo</c>, <c>ln(x + 1)</c> of the antiderivative of <c>1/(x^3 + 1)</c> is <c>ln|x + 1| + pi i</c>.
        /// </para>
        /// </remarks>
        private static Entity WithItsLogarithmsGathered(Entity antiderivative, Variable x, Entity bound, ApproachFrom side)
        {
            if (antiderivative is not (Sumf or Minusf))
                return antiderivative;
            var others = new List<Entity>();
            var groups = new List<(Entity Multiple, List<(Entity Argument, Entity Power)> Members)>();
            foreach (var term in Sumf.LinearChildren(antiderivative))
            {
                if (AsAMultipleOfALogarithm(term) is not var (argument, multiple)
                    || multiple.Evaled is not Number.Real { IsFinite: true } || ((Number.Real)multiple.Evaled).IsZero)
                {
                    others.Add(term);
                    continue;
                }
                var joined = false;
                foreach (var (groupMultiple, members) in groups)
                    if ((multiple / groupMultiple).Evaled is Number.Rational power)
                    {
                        members.Add((argument, power));
                        joined = true;
                        break;
                    }
                if (!joined)
                    groups.Add((multiple, new() { (argument, Integer.One) }));
            }
            if (AcrossTheGroups(groups) is { } acrossTheGroups)
                return Sumf.Sum(others.Concat(acrossTheGroups));
            if (groups.All(group => group.Members.Count < 2))
                return antiderivative;
            var gathered = new List<Entity>(others);
            foreach (var (multiple, members) in groups)
            {
                var positive = members.Where(member => IsPositiveOnTheWay(member.Argument)).ToList();
                foreach (var member in members.Except(positive))
                    gathered.Add(multiple * member.Power * MathS.Ln(member.Argument));
                if (positive.Count == 0)
                    continue;
                var product = positive.Select(member => member.Power == Integer.One ? member.Argument : MathS.Pow(member.Argument, member.Power))
                    .Aggregate((all, one) => all * one);
                gathered.Add(multiple * MathS.Ln(product.InnerSimplified));
            }
            return Sumf.Sum(gathered);

            bool IsPositiveOnTheWay(Entity argument)
                => MathS.Signum(argument).Limit(x, bound, side).Evaled is Integer { EInteger: var sign } && sign.Equals(PeterO.Numbers.EInteger.One);

            // Groups whose multiples are not rational multiples of each other, each gathered with the power of the
            // variable its logarithm grows like taken out, where those powers cancel: ln(a) = d ln(t) + ln(a / t^d) for
            // a polynomial a of degree d positive on the way and t = |x|, which is positive there too. The logarithms
            // of the antiderivative of 1/(x^5 + 1) have the multiples -(sqrt(5) + 1)/20, (sqrt(5) - 1)/20 and 1/5, and
            // 2 c1 + 2 c2 + 1/5 is 0, so their ln(t) parts cancel exactly and what is left tends to the logarithms of
            // the leading coefficients. Gathered only by rational ratios, each group diverged alone, and the integral
            // over [0, +oo) was left unevaluated. https://github.com/asc-community/AngouriMath/issues/2623
            List<Entity>? AcrossTheGroups(List<(Entity Multiple, List<(Entity Argument, Entity Power)> Members)> groups)
            {
                if (groups.Count < 2)
                    return null;
                Entity t = bound.Evaled is Number.Real { IsNegative: true } ? -x : x;
                var exponents = new List<Entity>();
                Entity growth = Integer.Zero;
                foreach (var (multiple, members) in groups)
                {
                    Entity exponent = Integer.Zero;
                    foreach (var (argument, power) in members)
                    {
                        if (DegreeOf(argument) is not { } degree || !IsPositiveOnTheWay(argument))
                            return null;
                        exponent += power * degree;
                    }
                    exponent = exponent.InnerSimplified;
                    exponents.Add(exponent);
                    growth += multiple * exponent;
                }
                if (growth.Simplify() != Integer.Zero)
                    return null;
                var gathered = new List<Entity>();
                for (var i = 0; i < groups.Count; i++)
                {
                    var (multiple, members) = groups[i];
                    var product = members.Select(member => member.Power == Integer.One ? member.Argument : MathS.Pow(member.Argument, member.Power))
                        .Aggregate((all, one) => all * one);
                    gathered.Add(multiple * MathS.Ln((product / MathS.Pow(t, exponents[i])).InnerSimplified));
                }
                return gathered;
            }

            // The degree of a polynomial in x with numeric coefficients, or null.
            Integer? DegreeOf(Entity argument)
            {
                // The modulus of a polynomial, which the real logarithms are taken of where the polynomial is negative
                // on the way: ln|a| = d ln|x| + ln(|a| / |x|^d) for every real x but 0, as ln(a) is for a positive. At
                // -oo, x + 1 of the antiderivative of 1/(x^5 + 1) is negative, its logarithm is ln|x + 1|, and read as no
                // polynomial it left the integral over (-oo, -2] unevaluated where over [2, +oo) it was answered.
                // https://github.com/asc-community/AngouriMath/issues/2633
                if (argument is Absf(var inside))
                    argument = inside;
                if (Functions.Algebra.LimitSolvers.ParseAsPolynomial(argument, x) is not { Count: > 0 } monomials)
                    return null;
                var highest = monomials.Keys.Max()!;
                if (!highest.IsInteger() || highest.Sign <= 0 || monomials.Values.Any(coefficient => coefficient.ContainsNode(x)))
                    return null;
                return Integer.Create(highest.ToEInteger());
            }

            (Entity Argument, Entity Multiple)? AsAMultipleOfALogarithm(Entity term) => term switch
            {
                Logf(var logBase, var argument) when logBase == MathS.e && argument.ContainsNode(x) => (argument, Integer.One),
                Mulf(var constant, var rest) when !constant.ContainsNode(x) && AsAMultipleOfALogarithm(rest) is var (a, m) => (a, constant * m),
                Mulf(var rest, var constant) when !constant.ContainsNode(x) && AsAMultipleOfALogarithm(rest) is var (a, m) => (a, m * constant),
                Divf(var rest, var constant) when !constant.ContainsNode(x) && AsAMultipleOfALogarithm(rest) is var (a, m) => (a, m / constant),
                _ => null
            };
        }

        [System.ThreadStatic] private static Dictionary<(Entity, Variable, Entity, ApproachFrom, int), Entity>? limitsAtBounds;
        /// <summary>How many limits the limit at one bound may ask in all.</summary>
        private const int LimitsAtABound = 2000;
        /// <summary>
        /// Whether <paramref name="node"/> is an arctangent or arccotangent whose argument has a symbol beside
        /// <paramref name="x"/>, or a bound has one, and is not seen to be real, and so may be <c>i</c> or <c>-i</c>, where they are unbounded.
        /// </summary>
        private static bool MayPassTheEndsOfItsCut(Entity node, Variable x, bool hasLetterBounds)
            => node is Arctanf or Arccotanf && node.DirectChildren[0] is var argument && argument.ContainsNode(x)
                && (hasLetterBounds || argument.Vars.Any(name => name != x && !name.IsConstant)) && !TreeAnalyzer.IsRealValued(argument, x);

        /// <summary>How many the limit beside a break with a symbol in it may.</summary>
        private const int LimitsBesideASymbolicBreak = 100;
        [System.ThreadStatic] private static object?[]? limitsAtBoundsUnder;

        /// <summary>
        /// Integrates numerically over <paramref name="x"/> between two bounds, without
        /// looking for an antiderivative. Only works for one-variable functions.
        /// </summary>
        /// <param name="x">The variable to integrate over.</param>
        /// <param name="from">The lower bound.</param>
        /// <param name="to">The upper bound.</param>
        /// <param name="stepCount">
        /// How many panels to cut the segment into, each integrated by the five-point Gauss–Legendre rule; more
        /// is more accurate and slower. Neither bound is evaluated, so an integrable singularity at one is
        /// allowed, and one that diverges is NaN. The value has the digits the rule agrees on as the panels are
        /// doubled, at most fifteen, a double's. A singularity inside the segment is not seen.
        /// </param>
        /// <returns>The value of the integral.</returns>
        /// <remarks>
        /// This is the instance method the obsolete <c>MathS.Compute.DefiniteIntegral</c>
        /// said to use and which did not exist — every other member of that group had a
        /// counterpart on <see cref="Entity"/> and this one did not, so removing the group
        /// would have taken numeric definite integration with it.
        /// </remarks>
        public Number.Complex DefiniteIntegral(Variable x, Number.Complex from, Number.Complex to, int stepCount = 100)
            => Integration.IntegrateNumerically(this, x, from, to, stepCount);

        /// <summary>
        /// Integrates numerically over <paramref name="x"/> between two real bounds.
        /// </summary>
        /// <param name="x">The variable to integrate over.</param>
        /// <param name="from">The lower bound.</param>
        /// <param name="to">The upper bound.</param>
        /// <param name="stepCount">
        /// How many panels to cut the segment into, each integrated by the five-point Gauss–Legendre rule; more
        /// is more accurate and slower. Neither bound is evaluated, so an integrable singularity at one is
        /// allowed, and one that diverges is NaN. The value has the digits the rule agrees on as the panels are
        /// doubled, at most fifteen, a double's. A singularity inside the segment is not seen.
        /// </param>
        /// <returns>The value of the integral.</returns>
        public Number.Complex DefiniteIntegral(Variable x, EDecimal from, EDecimal to, int stepCount = 100)
            => Integration.IntegrateNumerically(this, x,
                Number.Complex.Create(from, 0), Number.Complex.Create(to, 0), stepCount);
    }
}

namespace AngouriMath.Functions.Algebra
{
    internal static partial class Integration
    {
        /// <summary>
        /// Brings the two powers of one base in a product together, so that an integrand
        /// which is a power in disguise is recognised as one.
        /// </summary>
        /// <remarks>
        /// <para>
        /// This has to happen on every recursive call rather than once on the way in. The
        /// shape is produced by the integrator itself -- distributing a product over a sum
        /// turns <c>sin(x)^4 * (5 - 6*sin(x)^2)</c> into a term <c>sin(x)^4 * (-6) * sin(x)^2</c>
        /// -- so normalising only the caller's input would miss every case the integrator
        /// generates for itself. https://github.com/asc-community/AngouriMath/issues/781
        /// </para>
        /// <para>
        /// Deliberately not followed by <c>InnerSimplified</c>: that rewrites <c>x^(-2)</c>
        /// back into <c>1/x^2</c>, and <see cref="IndefiniteIntegralSolver.SolveAsPolynomialTerm"/>
        /// rewrites a <c>1/x^n</c> it is handed into <c>Pow(x, -n)</c>, so the pair recurse
        /// into each other until the stack runs out. The gathering folds the exponents it
        /// builds and leaves the rest of the tree alone.
        /// </para>
        /// </remarks>
        private static Entity Normalized(Entity expr, Entity.Variable x) =>
            WithItsPiecewiseSumsCombined(expr.Replace(Patterns.GatherPowersOfOneBase).Replace(node => IndefiniteIntegralSolver.GatherSignsAndModuli(node, x))
                // A whole power of a fractional power is the power of the product of the
                // exponents, exact for every base: `((c^2 x^2 + 1)^(-1/2))^2` is
                // `(c^2 x^2 + 1)^(-1)`, and left as a square of a root it was handed to Euler's
                // substitution as a radical beside `(c^2 x^2 + 1)^(-1)`, which answered it
                // wrongly -- the second step of parts on `acsch(c x)^2/x^4` was that. The
                // gathering above joins two powers of one base beside each other and not one
                // inside the other. A fractional inner power only: `((1 + x^2)^(-1))^4` is
                // spelled so by the rules that read it, and flattened it sent Timofeev's
                // `x^3 arctan(x)^2/(1 + x^2)^3` from 0.1 s to 8.
                // Unless the inner power is principal and the product a real root, as for
                // `(x^(1/6))^2` and `x^(1/3)` at a negative x.
                // https://github.com/asc-community/AngouriMath/issues/2780
                .Replace(node => node is Entity.Powf(Entity.Powf(var @base, var inner), Entity.Number.Integer whole) && inner is Entity.Number.Rational && inner is not Entity.Number.Integer && @base.ContainsNode(x)
                    && Patterns.APowerOfAPowerMultiplies(@base, inner, whole)
                    ? MathS.Pow(@base, (inner * whole).InnerSimplified)
                    : node)
                // A zeroth power of anything with the variable in it is one but where its base is
                // zero, a point the antiderivative passes through as the generic case does every
                // removable one: `x/(x (a + b x^2 + c x^4))` arrives as `x^0/(a + b x^2 + c x^4)`,
                // and no rule reads `x^0` as a polynomial, so it was declined where
                // `1/(a + b x^2 + c x^4)` is answered.
                .Replace(node => node is Entity.Powf(var zeroth, Entity.Number.Integer { IsZero: true }) && zeroth.ContainsNode(x)
                    ? Entity.Number.Integer.One
                    : node));

        /// <summary>
        /// <paramref name="expr"/> with every sum of piecewises in it combined case by case, as
        /// the evaluator did before an answer's sum of piecewises was left a sum: an integrand
        /// is searched as the one piecewise, and taken apart term by term it was searched once a
        /// term. The sums are written anew, so that no simplification of them is remembered from
        /// outside the scope.
        /// https://github.com/asc-community/AngouriMath/issues/1874
        /// </summary>
        private static Entity WithItsPiecewiseSumsCombined(Entity expr)
        {
            if (!expr.Nodes.Any(node => node is Entity.Sumf or Entity.Minusf && node.DirectChildren.Any(child => child is Entity.Piecewise)))
                return expr;
            var combining = Entity.CombinesEveryPiecewiseSum;
            Entity.CombinesEveryPiecewiseSum = true;
            try
            {
                return expr.Replace(node => node switch
                {
                    Entity.Sumf(var augend, var addend) => new Entity.Sumf(augend, addend),
                    Entity.Minusf(var minuend, var subtrahend) => new Entity.Minusf(minuend, subtrahend),
                    _ => node
                }).InnerSimplified;
            }
            finally
            {
                Entity.CombinesEveryPiecewiseSum = combining;
            }
        }

        /// <summary>
        /// The integrals already answered under the settings in force, so that the same question
        /// is not worked out again.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Why an integral is asked for twice at all.</b> Two layers of it. Within one call the
        /// solvers overlap — substitution, partial fractions, splitting a sum and integration by
        /// parts each decompose the integrand differently and produce pieces that coincide — and
        /// across calls <c>Simplify</c> asks about one integral through every
        /// rewritten candidate it generates. Traced on <c>sin(x)/(x^2 + 1)^2</c>, which has no
        /// elementary antiderivative and so runs the search to exhaustion, that is <b>562
        /// top-level calls for 3 distinct integrands</b>, one of them asked 500 times; on
        /// <c>e^x/(x^2 + 1)^2</c> a single call enters the integrator <b>5330 times for 23</b>.
        /// </para>
        /// <para>
        /// <b>The answers are held across calls and not only within one</b>, which is where the
        /// repetition is: discarding them at the end of each top-level call leaves the 562 to be
        /// paid in full. Measured on those three integrands, keeping them takes a
        /// <c>Simplify</c> from 115, 86 and 51 seconds to about 1.2, 1.5 and 0.2, and a single
        /// cold <c>Integrate</c> of <c>sqrt(tan(x))</c> from 155 ms to 79.
        /// https://github.com/asc-community/AngouriMath/issues/1156
        /// </para>
        /// <para>
        /// <b>Why it is sound to hold them.</b> An answer depends on the ambient settings —
        /// <see cref="MathS.Settings.Codomain"/> decides whether the logarithms carry an
        /// <c>abs</c>, <c>MaxExpansionTermCount</c> bounds the by-parts recursion — and a setting
        /// is scoped to a flow rather than to a thread, so "the settings have not changed" is not
        /// something a per-thread cache can assume. <see cref="SettingsState"/> answers it
        /// exactly, by comparing what every setting reads as rather than by counting changes —
        /// which matters, because the library opens and closes thousands of balanced scopes while
        /// simplifying and a change count is therefore never still.
        /// </para>
        /// <para>
        /// <b>A decline is held with the scope it was made in.</b> Rules answer only the question
        /// asked (<see cref="AnsweringTheQuestionAsked"/>), or it and one or two levels below it
        /// (<see cref="AnsweringTheQuestionAskedOrOneBelow"/>,
        /// <see cref="AnsweringTheQuestionAskedOrTwoBelow"/>), and decline the same integrand
        /// deeper, so a <see langword="null"/> computed at one depth says nothing about a
        /// shallower one. Held without the scope it was served there: <c>sec(x)^3</c>, tried and
        /// declined inside another rule's search, then asked for directly and declined from the
        /// cache in two milliseconds. And held with the top told only from the rest, a decline at
        /// depth three was served at depth two: the search for <c>1/(x^(3/2) (a + c x^4))</c>
        /// declines the root's substitution <c>2/(w^2 (a + c w^8))</c> at depth three and asks it
        /// again at depth two, and the integral was declined. The key carries the depth as far as
        /// a scope reaches, <see cref="ScopeDepth"/>, and a lookup takes a decline only from its
        /// own depth and an answer from any, since an antiderivative that was found is right
        /// wherever it is asked for.
        /// </para>
        /// </remarks>
        [System.ThreadStatic] private static Dictionary<(Entity, Entity.Variable, bool, int), (Entity? Answer, bool ASumOverRootsWould)>? answered;

        /// <summary>The settings <see cref="answered"/> was filled under.</summary>
        [System.ThreadStatic] private static object?[]? answeredUnder;

        /// <summary>
        /// How many answers to hold before starting over. Comfortably above what one call needs
        /// — the worst measured is 23 distinct integrands within a call and 3 across the
        /// candidates of one <c>Simplify</c> — and low enough that a process integrating
        /// different things all day does not accumulate them.
        /// </summary>
        private const int MostAnswersKept = 4096;

        /// <summary>
        /// How deep the recursive descent may go before it declines to go further.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Without this the descent has **no bound at all**, and a stack overflow is not an
        /// exception a caller can handle: it takes the process down, so anything the process had
        /// not finished is lost. Found by <c>work/intbench</c> against Rubi's independent test
        /// suites, where the run died with <c>SIGABRT</c> partway through; the trace was thousands
        /// of frames alternating <see cref="ComputeIndefiniteIntegral"/> with
        /// <see cref="IndefiniteIntegralSolver.SolveBySubstitution"/>.
        /// https://github.com/asc-community/AngouriMath/issues/1232
        /// </para>
        /// <para>
        /// <b>Why the memo above does not already stop it, which is the part worth stating.</b>
        /// <c>SolveBySubstitution</c> names its new variable with
        /// <c>Variable.CreateUnique</c>, so every level integrates with respect to a *fresh*
        /// variable. The key <c>(expr, x, integrateByParts)</c> therefore differs at every level
        /// even when the level is the same problem renamed, and <see cref="answered"/> can never
        /// fire on a cycle. Neither could a set of shapes already visited, for the same reason —
        /// the shapes are alpha-equivalent rather than equal. A depth bound does not care what
        /// the levels are called.
        /// </para>
        /// <para>
        /// <b>The number, which is measured rather than picked.</b> Instrumenting the descent over
        /// twenty-three integrands chosen from the hard end of the corpus — the ones that take
        /// substitutions, by-parts chains and partial fractions — the deepest any *answered*
        /// integral reaches is <b>13</b>, for <c>x^5*cosh(x)</c>. Next are <c>x^2*sqrt(5-x^2)</c>
        /// at 8 and <c>e^(x^(1/3))</c> at 7; everything else sits at 4 or less. 32 is therefore
        /// about two and a half times the deepest real descent seen.
        /// </para>
        /// <para>
        /// <b>Why not far more, since a bound only has to stop the overflow.</b> Because this
        /// descent branches: the remark on <see cref="answered"/> above records a single call
        /// entering the integrator 5,330 times for 23 distinct integrands. Depth that is never
        /// legitimately used is still searched before it is abandoned, so a bound of 64 stopped
        /// the crash and left the run crawling. A bound has to be tight enough to be a bound.
        /// </para>
        /// <para>
        /// Declining is a legitimate answer here and a wrong one is not: an unevaluated
        /// <c>integral(...)</c> says "I could not settle this", which is true, where an aborted
        /// process says nothing at all.
        /// </para>
        /// </remarks>
        private const int DeepestDescent = 32;

        /// <summary>How deep the current descent is. Per thread, like <see cref="answered"/>.</summary>
        [System.ThreadStatic] private static int descentDepth;

        /// <summary>
        /// Whether the integrand now being solved is the one the caller asked for, rather than
        /// one a rule produced on the way to answering something else.
        /// </summary>
        /// <remarks>
        /// <para>
        /// For a rule that is the right answer to a question and a distraction as an offer. A
        /// rule which answers a sub-integral that used to come back <see langword="null"/> does
        /// not only add its own work: it lets the search that asked stop failing and carry on,
        /// which is where the cost turns up — on integrands the rule never fires on.
        /// </para>
        /// <para>
        /// Measured on the secant power reduction: <c>sec(x)^6*tan(x)^3</c> is declined in 637 ms
        /// without it and does not return in 400 s with it, while the rule itself fires exactly
        /// twice and terminates both times. The work is not the rule's; the continuation is.
        /// https://github.com/asc-community/AngouriMath/issues/1265
        /// </para>
        /// <para>
        /// One is the top: the depth is incremented before the solvers run, so a rule consulted
        /// about the caller's own integrand sees exactly one.
        /// </para>
        /// </remarks>
        internal static bool AnsweringTheQuestionAsked => descentDepth == 1;

        /// <summary>
        /// Whether the integrator is running on this thread: for a <c>Simplify</c> candidate that
        /// is wanted by its callers and not by the integrator's rules, which read the shape of what
        /// <c>Simplify</c> returns.
        /// </summary>
        internal static bool IsIntegrating => descentDepth > 0;

        /// <summary>
        /// The question asked or one step below it: the remainder by parts leaves, the
        /// integrand a substitution makes. For a rewriting rule that lands on the chain and is
        /// wanted there and no deeper, where the same rewriting fed a search that did not return.
        /// </summary>
        internal static bool AnsweringTheQuestionAskedOrOneBelow => descentDepth <= 2;

        /// <summary>
        /// The question asked or one of the two steps below it: the remainder of a step of
        /// parts on a power of an inverse function, and the remainder of the step on that.
        /// </summary>
        internal static bool AnsweringTheQuestionAskedOrTwoBelow => descentDepth <= 3;

        /// <summary>
        /// The depth as far as a scope tells one depth from another: 1 for the question asked, 2
        /// and 3 for the levels <see cref="AnsweringTheQuestionAskedOrOneBelow"/> and
        /// <see cref="AnsweringTheQuestionAskedOrTwoBelow"/> reach, and 4 for every level past
        /// them, where every scoped rule declines alike.
        /// </summary>
        private static int ScopeDepth => System.Math.Min(descentDepth, DeepestScope);

        /// <summary>The deepest <see cref="ScopeDepth"/>.</summary>
        private const int DeepestScope = 4;

        /// <summary>
        /// <paramref name="expr"/> integrated as a question in its own right rather than as a
        /// step in the search for the current one: the term of a sum asked at the top is asked at
        /// the top.
        /// </summary>
        /// <remarks>
        /// Linearity splits the integrand before anything else, and every term it produced was
        /// one level down — where the five scoped rules decline. So <c>(x^3 - 1)/(2 + x^3)^(1/3)</c>
        /// was declined although each of its two terms is a binomial differential the rule
        /// answers when asked directly. A term of a top-level sum is strictly smaller than the
        /// sum and is not a continuation of any rule's search, which is what the scope exists to
        /// stop; taken at the top it costs nothing the scope was measured to save. Only from the
        /// top: one level down the terms stay one level down, as before.
        /// </remarks>
        internal static Entity? ComputeAsAQuestionOfItsOwn(Entity expr, Entity.Variable x, bool integrateByParts)
        {
            if (!AnsweringTheQuestionAsked)
                return ComputeIndefiniteIntegral(expr, x, integrateByParts);
            // Past the entry check on purpose: a depth of zero there means a fresh question,
            // and empties the set of integrals in progress and forgets that the descent was
            // truncated. This is not a fresh question -- the integrand this one was made from
            // is still open above it, and its place in that set is what stops the search below
            // from reaching it again and following it round.
            descentDepth--;
            try
            {
                return ComputeIndefiniteIntegralGuarded(expr, x, integrateByParts);
            }
            finally
            {
                descentDepth++;
            }
        }

        /// <summary>
        /// <paramref name="expr"/> integrated as the same question as the one being answered:
        /// the integrand with a constant factor taken off it. <c>b f(x)</c> and <c>f(x)</c> are
        /// one question, and a rule scoped to the question asked or one below it -- a power of
        /// a quotient written apart -- was never consulted about the remainder by parts left
        /// from <c>asech(a + b x)/x^2</c>, because taking its <c>b</c> out, and then a <c>1</c>,
        /// had carried it three levels down before any rule saw it. Past the entry check for
        /// the reason <see cref="ComputeAsAQuestionOfItsOwn"/> gives.
        /// </summary>
        internal static Entity? ComputeAsTheSameQuestion(Entity expr, Entity.Variable x, bool integrateByParts)
        {
            if (descentDepth == 0)
                return ComputeIndefiniteIntegral(expr, x, integrateByParts);
            descentDepth--;
            try
            {
                return ComputeIndefiniteIntegralGuarded(expr, x, integrateByParts);
            }
            finally
            {
                descentDepth++;
            }
        }

        /// <summary>
        /// Whether anything in the current top-level call gave up on <see cref="DeepestDescent"/>
        /// rather than on the mathematics. A <c>null</c> produced that way must not be cached as
        /// "this cannot be integrated", because the same key may well be answerable when it is
        /// not reached from so deep.
        /// </summary>
        [System.ThreadStatic] private static bool descentTruncated;

        /// <summary>
        /// Marks what is being worked out as declined for the scope it was asked in rather than
        /// for its mathematics, as running out of descent is, so that the decline is not
        /// remembered: the same question asked where that scope does not bind may be answered.
        /// </summary>
        internal static void DeclinedForItsScope() => descentTruncated = true;

        /// <summary>
        /// The integrals this thread is part-way through, so that asking for one again while it is
        /// still being worked out is recognised as a cycle rather than followed round again.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Keyed on the integrand with its variable renamed to <see cref="CycleVariable"/>, which
        /// is the whole point. <see cref="IndefiniteIntegralSolver.SolveBySubstitution"/> names
        /// each new variable with <c>Variable.CreateUnique</c>, so a level and the level it came
        /// from are alpha-equivalent rather than equal, and a set keyed on the integrand as
        /// written would never see the same entry twice. Neither does <see cref="answered"/>, and
        /// for the same reason — which is why the memo could not stop this.
        /// </para>
        /// <para>
        /// This is what makes <see cref="DeepestDescent"/> a backstop instead of the mechanism.
        /// The bound alone stops the process dying, and it is not enough on its own: the descent
        /// branches, so 32 levels of a cycle is still an enormous search, and one Rubi integrand
        /// took over ten minutes under the bound where <c>v2.4.0</c> passed the whole section it
        /// is in within a minute. Declining at the first repeat costs nothing and answers at once.
        /// </para>
        /// </remarks>
        [System.ThreadStatic] private static HashSet<(Entity, bool)>? inProgress;

        /// <summary>The name every in-progress integrand's variable is rewritten to.</summary>
        [ConstantField] private static readonly Entity.Variable CycleVariable = Entity.Variable.CreateVariableOrConstant("__integration_cycle_var");

        /// <summary>Does not add the constant of integration because this is called recursively.</summary>
        internal static Entity? ComputeIndefiniteIntegral(Entity expr, Entity.Variable x, bool integrateByParts = true)
        {
            if (descentDepth >= DeepestDescent)
            {
                descentTruncated = true;
                return null;
            }
            if (descentDepth != 0)
                return ComputeIndefiniteIntegralGuarded(expr, x, integrateByParts);
            // The routes read arcosh and arsech with one root; the answer is written back with the
            // principal two. See PrincipalInverseHyperbolicCosine.
            var (singleRoot, centers) = PrincipalInverseHyperbolicCosine.ToTheSingleRoot(expr);
            return ComputeIndefiniteIntegralAtTheTop(singleRoot, x, integrateByParts) is { } antiderivative
                ? PrincipalInverseHyperbolicCosine.ToThePrincipal(antiderivative, centers)
                : null;
        }

        private static Entity? ComputeIndefiniteIntegralAtTheTop(Entity expr, Entity.Variable x, bool integrateByParts)
        {
            descentTruncated = false;
            inProgress?.Clear();
            ASumOverRootsWouldAnswer = false;
            var answer = ComputeIndefiniteIntegralGuarded(expr, x, integrateByParts);
            if (answer is not null || !ASumOverRootsWouldAnswer || SumsOverRootsAllowed)
                return answer;
            // Once more with sums over roots, and with a memo of its own, since the first pass
            // remembered every one of those rational functions as declined. Last, and only where
            // nothing else answered: asked with the rest, a sum over roots answered each of
            // Jeffrey's three terms, where the whole is one arctangent the rational integrator
            // writes when it is asked the whole.
            // https://github.com/asc-community/AngouriMath/issues/1285
            var (memo, stamp) = (answered, answeredUnder);
            SumsOverRootsAllowed = true;
            answered = null;
            descentTruncated = false;
            inProgress?.Clear();
            try
            {
                answer = ComputeIndefiniteIntegralGuarded(expr, x, integrateByParts);
            }
            finally
            {
                SumsOverRootsAllowed = false;
                (answered, answeredUnder) = (memo, stamp);
            }
            // In place of the decline the first pass remembered, which a question asked again
            // would otherwise be answered with, without the rule ever being reached to say that a
            // second pass could answer it.
            if (answer is not null && memo is not null && stamp is not null && SettingsState.StillHolds(stamp))
                memo[(Normalized(expr, x), x, integrateByParts, 1)] = (answer, false);
            return answer;
        }

        /// <summary>
        /// Whether the rational integrator may answer with a sum over the roots of a factor of the
        /// denominator: only in the second pass of a question nothing else answered.
        /// </summary>
        [System.ThreadStatic] internal static bool SumsOverRootsAllowed;

        /// <summary>
        /// Set where the rational integrator declined only because the residues lie in a field of
        /// degree above two, which a sum over roots would have written.
        /// </summary>
        internal static bool ASumOverRootsWouldAnswer
        {
            get => aSumOverRootsWouldAnswer;
            set
            {
                if (value)
                    sumsOverRootsWanted++;
                aSumOverRootsWouldAnswer = value;
            }
        }

        [System.ThreadStatic] private static bool aSumOverRootsWouldAnswer;

        /// <summary>
        /// How many times <see cref="ASumOverRootsWouldAnswer"/> was set, which is how a computation
        /// tells whether it set it itself: the flag is one per question asked, and already set by
        /// whatever was asked before.
        /// </summary>
        [System.ThreadStatic] private static int sumsOverRootsWanted;

        /// <summary>
        /// <see cref="ComputeIndefiniteIntegral"/> past its entry check: the cycle guard, the
        /// depth, and the memo.
        /// </summary>
        private static Entity? ComputeIndefiniteIntegralGuarded(Entity expr, Entity.Variable x, bool integrateByParts)
        {
            // Renamed so that the same integral under two different variable names is one entry.
            var cycleKey = (expr.Substitute(x, CycleVariable), integrateByParts);
            var open = inProgress ??= new HashSet<(Entity, bool)>();
            if (!open.Add(cycleKey))
            {
                // Already on the stack: following it again cannot reach an answer this call has
                // not already tried, so declining is both correct and immediate.
                descentTruncated = true;
                return null;
            }

            descentDepth++;
            try
            {
                return ComputeIndefiniteIntegralBounded(expr, x, integrateByParts);
            }
            finally
            {
                open.Remove(cycleKey);
                descentDepth--;
            }
        }

        private static Entity? ComputeIndefiniteIntegralBounded(Entity expr, Entity.Variable x, bool integrateByParts)
        {
            expr = Normalized(expr, x);

            if (answered is null || answeredUnder is null || !SettingsState.StillHolds(answeredUnder))
            {
                // A fresh dictionary rather than Clear(), because this flow may have inherited
                // the reference from the one that started it, and emptying it in place would
                // empty that one's too.
                answered = new();
                answeredUnder = SettingsState.Snapshot();
            }

            // Held as locals over the recursive call, which reaches this method again and may
            // replace both fields on the way. Writing the answer into whatever the fields hold
            // afterwards would put it in a dictionary stamped with different settings.
            var into = answered;
            var stamp = answeredUnder;

            var depth = ScopeDepth;
            var key = (expr, x, integrateByParts, depth);
            if (into.TryGetValue(key, out var already))
            {
                // A decline remembered from a first pass that a sum over roots would have answered says
                // so again: the memo outlives the question, and without this the one asked next on the
                // thread was declined where the second pass answers it. Integrating
                // `(1 + x^4)/(1 - x^4 + x^8)` and then `(1 + (1 + sqrt(3)) x^4)/(1 - x^4 + x^8)` declined
                // the second, which answered alone.
                if (already.Answer is null && already.ASumOverRootsWould)
                    ASumOverRootsWouldAnswer = true;
                return already.Answer;
            }
            for (var other = 1; other <= DeepestScope; other++)
                if (other != depth && into.TryGetValue((expr, x, integrateByParts, other), out var elsewhere) && elsewhere.Answer is not null)
                    return elsewhere.Answer;

            // Whether the descent ran out *inside this computation*, which is the only truncation
            // that says anything about this key. The flag is one per thread, so it is cleared
            // for the duration and what it held before is put back, joined with what happened
            // here: a decline reached after some unrelated branch above was cut short is still a
            // decline, and it used to go uncached along with everything else asked after that
            // branch -- a term of a top-level sum re-did its declined sub-integrals for that.
            var truncatedBefore = descentTruncated;
            descentTruncated = false;
            var wantedBefore = sumsOverRootsWanted;
            Entity? computed;
            bool truncatedHere;
            try
            {
                computed = ComputeIndefiniteIntegralUncached(expr, x, integrateByParts);
            }
            finally
            {
                truncatedHere = descentTruncated;
                descentTruncated = truncatedBefore || truncatedHere;
            }

            // Only kept if those settings still hold. Working the answer out runs simplification,
            // which opens scopes of its own; one still open means this answer was computed under
            // settings the stamp does not describe.
            // A null that came of running out of descent, rather than of the mathematics, is not
            // an answer about this integrand and must not be remembered as one — the same key
            // reached from less deep may well be answerable. A non-null answer is kept whatever
            // happened elsewhere, since an antiderivative that was found is correct regardless of
            // how deep the search that found it went.
            if (SettingsState.StillHolds(stamp) && (computed is not null || !truncatedHere))
            {
                // Emptied rather than grown without end. Nothing here expires on its own — the
                // settings holding still is the whole condition for keeping an answer — so a
                // long-lived process integrating a stream of different expressions would hold
                // every one of them for ever. What this is for is being asked the same question
                // again, which needs the recent answers and not all of them.
                if (into.Count >= MostAnswersKept)
                    into.Clear();
                into[key] = (computed, computed is null && sumsOverRootsWanted != wantedBefore);
            }
            return computed;
        }

        private static Entity? ComputeIndefiniteIntegralUncached(Entity expr, Entity.Variable x, bool integrateByParts)
        {
            if (!expr.ContainsNode(x)) return expr * x; // base case, handle here
            // A condition with no x in it holds for every x or for none, so the integral of `f provided C`
            // is the integral of f, provided C. Inner simplification writes one at the top of a question a
            // rule hands on -- `d^0` is `1 provided not d = 0` -- and no rule below reads it: AJ's kept
            // spelling of `1/((c + d x)(a + b (c + d x)^3))` lost eight rows to that. The same question,
            // so that a rule scoped to the one asked still reads it. Only the question asked: below it, the
            // partial fractions of Rubi's 1.2.3.2 `(d f + e f x)/(a + b (d + e x)^2 + c (d + e x)^4)` hand on a
            // piece with `provided not e = 0` that answered took 0.9 GB, for the answer the rest gives anyway.
            if (expr is Entity.Providedf(var underTheCondition, var condition) && !condition.ContainsNode(x) && AnsweringTheQuestionAsked)
                return ComputeAsTheSameQuestion(underTheCondition, x, integrateByParts) is { } underIt
                    ? new Entity.Providedf(underIt, condition)
                    : null;
            // The rules below rewrite the integrand node by node, and inside a derivative by x, or anything that binds a
            // variable, that changes what it says. https://github.com/asc-community/AngouriMath/issues/3160
            if (OperatorsOverTheVariable.Holds(expr, x))
                return OperatorsOverTheVariable.WithoutTheDerivativesOfSigns(expr, x) is var withoutSigns && withoutSigns != expr
                    ? ComputeAsTheSameQuestion(Functions.PartialFractions.Bare(withoutSigns.InnerSimplified), x, integrateByParts)
                    : OperatorsOverTheVariable.Integrated(expr, x, integrateByParts);
            if ((IntegralPatterns.TryStandardIntegrals(expr, x)) is { } answer) return answer;
            // A product of powers of one linear, before anything gathers them (#2780).
            if ((answer = IndefiniteIntegralSolver.SolveByAProductOfPowersOfOneLinear(expr, x)) is { }) return answer;
            // The flag has to be handed on. Every one of these recurses, and a solver that
            // dropped it re-enabled integration by parts one level below the call that
            // switched it off -- which is a cycle, since by parts calls back into here.
            // `x * ln(x)` went round it until the stack ran out.
            // A sum free of the variable that comes to a number multiplied out, as that number,
            // before anything reads a coefficient or an exponent in it: `2 + 2 a - 2 (1 + a)`.
            if ((answer = IndefiniteIntegralSolver.SolveByFoldingConstantSumsToTheirNumbers(expr, x, integrateByParts)) is { }) return answer;
            // And a squared sine beside the squared cosine of its argument, the one they add up to:
            // `e^(cos(x)^2 + sin(x)^2)` was declined, written with an x its value does not hold.
            if ((answer = IndefiniteIntegralSolver.SolveByFoldingAPythagoreanPair(expr, x, integrateByParts)) is { }) return answer;
            // A logarithm of nested powers of one linear, `ln(c (d (e + f x)^p)^q)`, named as `p q ln(e + f x)`
            // plus a constant, before the rules that declined its cube beside a quadratic after twelve gigabytes.
            if ((answer = IndefiniteIntegralSolver.SolveByNamingALogarithmOfNestedPowersOfALinear(expr, x, integrateByParts)) is { }) return answer;
            // An arctangent over a power of d (1 +- i c x), under x = tan(u)/c, where 1 + i tan(u) is
            // e^(i u)/cos(u): the rules below ran out of time on `(a + b atan(c x))^2/(d + i c d x)^2`.
            if ((answer = IndefiniteIntegralSolver.SolveAnArctangentOverAPowerOfOnePlusICXUnderTheTangent(expr, x, integrateByParts)) is { }) return answer;
            // An exponential of i times an inverse trigonometric function written algebraically, at the
            // question asked, before the rules that spent the budget: `e^(3 i atan(a + b x))/x^2` ran out of
            // time where, rewritten, it is answered in half a second. It is asked again in its place below.
            // An exact derivative among them first, closed: `e^(i n arctan(a x)) x^2 (c + a^2 c x^2)^(-1 - n^2/2)`.
            if ((answer = IndefiniteIntegralSolver.SolveAnExactDerivativeOfAnExponentialOfAnArctangent(expr, x)) is { }) return answer;
            if (AnsweringTheQuestionAsked && (answer = IndefiniteIntegralSolver.SolveByWritingAnExponentialOfAnInverseAlgebraically(expr, x, integrateByParts)) is { }) return answer;
            // The same for a symbolic multiple of the arctangent, beside powers of its quadratic.
            if (AnsweringTheQuestionAsked && (answer = IndefiniteIntegralSolver.SolveAnExponentialOfASymbolicMultipleOfAnArctangentAsPowersOfTheLinears(expr, x, integrateByParts)) is { }) return answer;
            // A polynomial over a symbolic quartic that splits into two quadratics in a hidden variable,
            // palindromic or even after a shift: the rules below spent seconds declining both.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialOverASymbolicQuarticThatSplitsIntoTwoQuadratics(expr, x, integrateByParts)) is { }) return answer;
            // A symbolic power of a sine, cosine, secant or cosecant times `alpha + beta f^2`, where it is
            // the derivative of `cos sin^(m + 1)`, `sin cos^(m + 1)`, `tan sec^m` or `cot csc^m`.
            if ((answer = IndefiniteIntegralSolver.SolveASymbolicPowerOfATrigonometricFunctionAsTheDerivativeOfAProduct(expr, x)) is { }) return answer;
            // And numbers not whole for the exponents, two apart, by the reduction from the highest
            // down: split, `1/csc(u)^(3/2) - sqrt(csc(u))/3` is two elliptic integrals.
            if ((answer = IndefiniteIntegralSolver.SolveFractionalPowersOfATrigonometricFunctionTwoApartByTheReduction(expr, x)) is { }) return answer;
            // And the derivative of a sine raised from nothing times powers of the cosine and sums in it,
            // or of a cosine beside the sine, alone or beside x by parts: the half angle declined
            // `(a + a cos(u))^(3/2)/cos(u)^(5/4)`, and parts integrated `x (b + a sin(x))/(a + b sin(x))^2`'s
            // derivative into a function of tan(x/2) and ran out of time.
            if ((answer = IndefiniteIntegralSolver.SolveAsTheDerivativeOfASineRaisedFromNothingBesidePowersOfTheCosine(expr, x, integrateByParts)) is { }) return answer;
            // And its hyperbolic twin, where the functions are exponentials: the derivative of a sum of
            // them over another, read off the integrand over the other's square, alone or beside x by
            // parts. The split and the exponential substitution answered `(b - a sinh(x))/(a + b sinh(x))^2`
            // with a piecewise on a discriminant, and parts beside x ran past the budget integrating it.
            if ((answer = IndefiniteIntegralSolver.SolveAsTheDerivativeOfAQuotientOverASumOfExponentials(expr, x, integrateByParts)) is { }) return answer;
            // And x times a rational function of an exponential of a logarithm, read off the integrand by
            // the Euler derivative: `(1 - b^2 n^2) sech(u) + 2 b^2 n^2 sech(u)^3` for `u = a + b ln(c x^n)`.
            if ((answer = IndefiniteIntegralSolver.SolveAsXTimesARationalFunctionOfAnExponentialOfALogarithm(expr, x)) is { }) return answer;
            // A cosine beside a function of the sine with a power off the rationals in it, in the sine:
            // the substitution search declined `cos(x)/(sin(x) + sin(x)^sqrt(2))`.
            if ((answer = IndefiniteIntegralSolver.SolveACosineBesideAFunctionOfTheSineWithAnIrrationalPowerInIt(expr, x, integrateByParts)) is { }) return answer;
            // A power of a sine, cosine or hyperbolic one over a binomial in a power of it, over the
            // binomial's roots, before the rules that spent the budget on `sinh(y)^4/(a + b sinh(y)^3)`.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOverABinomialInAPowerOfASineOverItsRoots(expr, x)) is { }) return answer;
            // x^j T^alpha Q^beta for a quotient of linears T and a multiple Q of their product, where the
            // antiderivative is T^alpha Q^(beta + 1) times a polynomial of degree j - 1, before the rewrite
            // below hands `e^(6 artanh(a x)) x^2/(c - a^2 c x^2)^19` to partial fractions of degree 38.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfXBesidePowersOfAQuotientOfLinearsAndTheirProductAlgebraically(expr, x)) is { }) return answer;
            // An exponential of a whole multiple of an inverse hyperbolic tangent, written algebraically,
            // before the rules that timed out on `e^(artanh(a x)) x^2/(c - a^2 c x^2)^2`.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialOfAnInverseHyperbolicTangentAlgebraically(expr, x)) is { }) return answer;
            // A power of a cosine over a power of k (1 +- sin), cancelled: `cos^2/((e + f x)(a + a sin))`.
            if ((answer = IndefiniteIntegralSolver.SolveACosinePowerOverABinomialInTheSineByCancelling(expr, x)) is { }) return answer;
            // A function of an inverse function of c + d x beside powers of multiples of it, under
            // u = c + d x, before the rules that timed out on `(c e + d e x)^3 (a + b arsinh(c + d x))^2`.
            if ((answer = IndefiniteIntegralSolver.SolveAFunctionOfAnInverseOfALinearBesideItsPowersUnderTheLinear(expr, x)) is { }) return answer;
            // A power of x times an inverse tangent and the logarithm of its quadratic, by parts with the
            // two remainders that have no antiderivative apiece paired, before the rules that timed out.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfXTimesAnArctangentAndTheLogarithmOfItsQuadratic(expr, x)) is { }) return answer;
            // A polynomial times 1, an inverse hyperbolic tangent or cotangent of c x, the logarithm of
            // 1 - c^2 x^2 and their product, in closed form, before the rules that timed out on
            // `x^3 (a + b artanh(c x))(d + e ln(1 - c^2 x^2))`.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialTimesAnInverseHyperbolicTangentAndTheLogarithmOfItsQuadratic(expr, x)) is { }) return answer;
            // A rational function over the quadratic of an inverse tangent beside it, split, before the
            // rules that timed out on `x^4 atan(a x)/(c + a^2 c x^2)`.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionOverTheQuadraticOfAnArctangentBesideIt(expr, x)) is { }) return answer;
            // A power of x times a power of a sum holding an inverse function of x^n, under t = x^n,
            // before the rules that timed out on `x^3 (a + b atanh(c x^2))^2`.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfXTimesAFunctionOfAnotherUnderThatPower(expr, x)) is { }) return answer;
            // An even power of a cosine over a whole power of a binomial in the sine, or the other way
            // round, by the reduction formulas in the power of the binomial, before the half-angle ran out
            // of time on `cos(c + d x)^8/(a + b sin(c + d x))^8` with symbols for coefficients.
            if ((answer = IndefiniteIntegralSolver.SolveAnEvenPowerOfACosineOverAPowerOfABinomialInTheSineByReduction(expr, x)) is { }) return answer;
            // A power of a secant over one of a cos(y) + b sin(y), the two together odd, in powers of
            // a + b tan(y), before the half-angle ran out of time on `sec(c + d x)^4/(a cos + b sin)^3`.
            if ((answer = IndefiniteIntegralSolver.SolveASecantPowerOverAPowerOfACosineAndASineInPowersOfABinomialInTheTangent(expr, x)) is { }) return answer;
            // An odd power of a sine over a power of a + b tan(y)^2 under u = cos(y), a - b named, before
            // the substitution search ran out of time on `sin(e + f x)^3/(a + b tan(e + f x)^2)^3`.
            if ((answer = IndefiniteIntegralSolver.SolveAnOddPowerOfASineOverAPowerOfABinomialInTheSquaredTangentUnderTheCosine(expr, x)) is { }) return answer;
            // An odd power of a tangent beside a function of sin(y)^2 under v = sin(y)^2, before the
            // secant's substitution took eight seconds on `tan(e + f x)^5/(a + b sin(e + f x)^2)^(5/2)`.
            if ((answer = IndefiniteIntegralSolver.SolveAnOddPowerOfATangentBesideAFunctionOfTheSquaredSineUnderIt(expr, x)) is { }) return answer;
            // From the twelfth power, an even power of a tangent over a power of k (1 +- sec), cancelled:
            // the rules after it ran out of time on `tan(c + d x)^12/(a + a sec(c + d x))^3`.
            if ((answer = IndefiniteIntegralSolver.SolveAnEvenPowerOfATangentOverAPowerOfOnePlusASecantByCancelling(expr, x)) is { }) return answer;
            // A root of k (1 +- sin) or of k (1 +- cos), or of it over something in the function, beside
            // another root, under u = sin or u = cos: the half angle reads only roots of the first kind,
            // and `sqrt((1 - cos(x))/(a - cos(x)))` ran out of time.
            if ((answer = IndefiniteIntegralSolver.SolveARootOfOnePlusASineBesideAnotherRootUnderTheSine(expr, x)) is { }) return answer;
            // A polynomial in a sine or a cosine over a whole power of a binomial in it, in powers of the
            // binomial, before the half-angle wrote 30 million characters for `(A + B cos + C cos^2)/(a + b cos)^4`.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialInASineOverAPowerOfABinomialInItInPowersOfTheBinomial(expr, x)) is { }) return answer;
            // A rational function times the logarithm of a nested product of powers of linears, by parts,
            // its logarithm's derivative read off as written: `ln(e (f (a + b x)^p (c + d x)^q)^r)`.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionTimesALogarithmOfPowersOfLinears(expr, x, integrateByParts)) is { }) return answer;
            // x^m (d + e x^2)^p (a + b F(c x)) with m + 2p + 3 = 0 and F an inverse trigonometric function, by
            // parts against v = x^(m + 1) (d + e x^2)^(p + 1)/(d (m + 1)), before by parts against the
            // integrator's piecewise v timed out on `x^3 (a + b asin(c x))/(d + e x^2)^3`.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfXOverAPowerOfAQuadraticTimesAnInverseTrigonometricFunctionByParts(expr, x, integrateByParts)) is { }) return answer;
            // A function of an inverse of something not linear times its derivative up to a factor
            // constant though written with x: `atan(c x/sqrt(a - c^2 x^2))^2/sqrt(d - c^2 d x^2/a)`. Early,
            // since it fires only where that factor holds x, and the rules before it spent 28 seconds on
            // `atan(e x/sqrt(-a e^2/b - e^2 x^2))/sqrt(a + b x^2)` declining.
            if ((answer = IndefiniteIntegralSolver.SolveAFunctionOfAnInverseTimesItsDerivativeUpToAConstant(expr, x, integrateByParts)) is { }) return answer;
            // The derivative of a function over a power of a logarithm, an inverse trigonometric
            // function, or a sum with a logarithm in it, whose terms are not elementary apart: early,
            // since it reads only a power of one below the bar, and by parts on either term asked the
            // other's question again.
            if ((answer = IndefiniteIntegralSolver.SolveAsTheDerivativeOfAFunctionOverAPowerOfALogarithmOrAnInverse(expr, x)) is { }) return answer;
            // A whole power of a linear in the inverse sine, cosine or hyperbolic cosine of
            // `c + d x^2` with `c^2 = 1`, by its recurrence, which closes: by parts it went round.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfAnInverseFunctionOfAQuadraticByTheRecurrence(expr, x)) is { }) return answer;
            // An algebraic function of 1/x alone with a root in it, under x = 1/u, before the linears
            // are written once: `1/((a + b/x)^(5/2) (c + d/x)^2)` ran past the budget that way.
            if ((answer = IndefiniteIntegralSolver.SolveAnAlgebraicFunctionOfTheReciprocalOfX(expr, x, integrateByParts)) is { }) return answer;
            // A product of powers of quotients of linears with one linear in two of them, written
            // over each linear once with the constant that takes in front. First, since it answers
            // the question asked only, and the polynomial term below writes `1/u` as `u^(-1)` and
            // asks that a level down: `1/(e^atanh(a x) (c - c/(a x))^(3/2))` reached it nowhere.
            // Two linears to one power that is not whole, as one quadratic to that power, before each
            // linear is written once: `(2 + 3x)^4/((1 - 2x)^(5/2) (3 + 5x)^(5/2))` took forty-five
            // seconds there, and over `(3 - x - 10x^2)^(5/2)` it takes half of one.
            // A linear below the cube root of a quadratic, in closed form where Rubi has one.
            if ((answer = IndefiniteIntegralSolver.SolveALinearBelowACubeRootOfAQuadraticInClosedForm(expr, x)) is { }) return answer;
            // And over the cube root of a quadratic beside another about the same axis, in the
            // variable that takes the linear terms away: Rubi's 1.2.1.6 pseudo-elliptic 232 is 231 there.
            if ((answer = IndefiniteIntegralSolver.SolveOverTheCubeRootOfAQuadraticBesideAnotherAboutOneAxis(expr, x, integrateByParts)) is { }) return answer;
            // And beside the cube roots of two linears whose product is a quadratic, with the two roots
            // written back for the root of the product.
            if ((answer = IndefiniteIntegralSolver.SolveALinearBesideCubeRootsOfTwoLinearsAsOneOfAQuadratic(expr, x)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveTwoLinearsToOnePowerAsOneQuadratic(expr, x, integrateByParts)) is { }) return answer;
            // A linear and a quadratic to one power as one binomial, `(1 + x) (1 - x + x^2)` as
            // `1 + x^3`, which the rules for a power of a binomial answer.
            if ((answer = IndefiniteIntegralSolver.SolveALinearAndAQuadraticToOnePowerAsOneBinomial(expr, x, integrateByParts)) is { }) return answer;
            // Cube roots of two linears beside a whole power of a third, under the quotient of the
            // roots with the coefficients named, before the polynomial term takes it a level down to
            // the substitution there, whose rational function ran past the budget.
            if ((answer = IndefiniteIntegralSolver.SolveCubeRootsOfTwoLinearsBesideAWholePowerOfAThird(expr, x, integrateByParts)) is { }) return answer;
            // And a root of a linear over a second power or higher of `b x + c x^2`, under the root,
            // split over the quadratic's two linears: the substitution there multiplies it out.
            if ((answer = IndefiniteIntegralSolver.SolveAnOddHalfPowerOfALinearOverAPowerOfAQuadraticWithARootAtZero(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByWritingEachLinearOnce(expr, x, integrateByParts)) is { }) return answer;
            // The same with a symbol for an exponent, where the product is one power that is not
            // whole beside whole ones: `e^atanh(a x) x^m sqrt(1 - a^2 x^2)` is `K x^m (a x + 1)`, and ran
            // out of time behind it.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingEachLinearOnceUnderASymbolicPower(expr, x, integrateByParts)) is { }) return answer;
            // A rational function with numbers for coefficients over a denominator past the twelfth
            // degree, by Hermite's reduction before anything searches: nothing below answered one.
            if ((answer = IndefiniteIntegralSolver.SolveAHighDegreeRationalFunctionByHermite(expr, x)) is { }) return answer;
            // And a polynomial over high whole powers of two linears with a symbol in them, under
            // t = L1/L2, where the partial fractions ran past the budget: `x^2/((1 - a x)^16 (1 + a x)^11)`.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialOverHighWholePowersOfTwoLinears(expr, x)) is { }) return answer;
            // A whole power of the square of a polynomial written out, written over its root: the rules
            // for a power of a binomial read `(a + b x^2)^4` where `(a^2 + 2 a b x^2 + b^2 x^4)^2` ran
            // past the budget.
            if ((answer = IndefiniteIntegralSolver.SolveAWholePowerOfASquareOverItsRoot(expr, x, integrateByParts)) is { }) return answer;
            // A power of a linear beside the derivative of a quadratic over a whole power of it, by
            // parts once, before anything takes the symbolic quadratic apart.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfALinearBesideTheDerivativeOfAQuadraticOverItsPower(expr, x, integrateByParts)) is { }) return answer;
            // A power of a linear that is not whole, times a linear, over a whole power of a quadratic,
            // the power of the quadratic lowered one at a time.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfALinearOverAPowerOfAQuadratic(expr, x, integrateByParts)) is { }) return answer;
            // A power of x below -1 over a high whole power of a symbolic binomial, the power of x
            // raised to -1 or more: before the next, which reads x as a linear beside the quadratic,
            // and the partial fractions, which ran out the budget on `1/(x^6 (a + b x^2)^10)`.
            if ((answer = IndefiniteIntegralSolver.SolveANegativePowerOfXOverAWholePowerOfABinomialByRaisingThePowerOfX(expr, x, integrateByParts)) is { }) return answer;
            // A rational function over a whole power of a symbolic quadratic, the power lowered one
            // at a time, before the partial fractions take the quadratic apart over its roots.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionOverAPowerOfASymbolicQuadratic(expr, x, integrateByParts)) is { }) return answer;
            // A power of x over a sextic that is a sum of two cubes, split over the cube roots of
            // unity into three quadratics before the partial fractions try the symbolic sextic.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfXOverASumOfTwoCubes(expr, x, integrateByParts)) is { }) return answer;
            // A power of an even quadratic over a binomial in it, split over the binomial's roots.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfAnEvenQuadraticOverABinomialInIt(expr, x, integrateByParts)) is { }) return answer;
            // A root or a power of a product beside a power of one of its factors, the product
            // split: `(a + b x^2)^(5/2)/sqrt(a^2 - b^2 x^4)` is `K (a + b x^2)^2/sqrt(a - b x^2)`.
            // Early, since what reads the product whole is slower and longer: Rubi's 1.2.1.2:2218,
            // `1/((d + e x)^4 (a d e + (c d^2 + a e^2) x + c d e x^2)^(3/2))`, took 27 seconds to
            // reach it and its split form takes a quarter of one.
            if ((answer = IndefiniteIntegralSolver.SolveBySplittingARootOfAProductBesideARootOfAFactor(expr, x, integrateByParts)) is { }) return answer;
            // A symbolic trinomial in x^2 below the bar beside a root of a quadratic, over its roots
            // in x^2, before anything reads the trinomial whole: asked of it, the routes below ran
            // past a minute on Rubi's 1.2.2.4 `sqrt(d + e x^2)/(x^2 (a + b x^2 + c x^4))`.
            if ((answer = IndefiniteIntegralSolver.SolveATrinomialInTheSquareBesideTheRootOfAQuadratic(expr, x)) is { }) return answer;
            // And the root of such a trinomial over a binomial in x^4 matched to it, c d + a e = 0, at
            // a c < 0, under u = x/sqrt(a + b x^2 + c x^4): Welz's `sqrt(1 - x^4)/(1 + x^4)`.
            if ((answer = IndefiniteIntegralSolver.SolveTheRootOfATrinomialInTheSquareOverABinomialInTheFourthPower(expr, x)) is { }) return answer;
            // A linear under a power inside a sum, written as the variable: `x^3/(a + b (c + d x)^3)`.
            // Before the polynomial term, which takes the leading coefficient out of a power of
            // the sum and writes what is left out in powers of x, where the linear is gone; and
            // before the substitution search, which reads one function at a time.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAFunctionOfOneShiftedLinear(expr, x, integrateByParts)) is { }) return answer;
            // And a transcendental function of one shifted linear alone, for the same reason: the
            // polynomial term writes `(c/d + x)^19` beside `F^(a + b/(c + d x)^3)`, two spellings.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingATranscendentalFunctionOfOneShiftedLinear(expr, x, integrateByParts)) is { }) return answer;
            // Powers of two linears beside a negative power of a logarithm of their quotient, which in
            // the quotient are a power of it beside the logarithm alone, onto the exponential integral:
            // the polynomial term takes the slope out of the linear and asks it again, past the budget.
            if ((answer = IndefiniteIntegralSolver.SolveByTheQuotientOfTheLogarithmsLinearsOntoTheExponentialIntegral(expr, x)) is { }) return answer;
            // A polynomial beside error functions of one shifted linear, written in it: by parts in
            // x leaves a Gaussian of the shifted linear beside a polynomial, which nothing reads.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialBesideErrorFunctionsOfAShiftedLinear(expr, x, integrateByParts)) is { }) return answer;
            // And beside a symbolic power of a logarithm of one, or an exponential of a power of one, the same way.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAnExponentAsAPowerOfAShiftedLinear(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialBesideATranscendentalPowerOfAShiftedLinear(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfXBesideATranscendentalPowerOfABinomial(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveAPowerBesideALaurentPolynomialInAnExponential(expr, x, integrateByParts)) is { }) return answer;
            // A half-odd power of a ± a sin(y) beside powers of other linears in the sine, by the half
            // angle, before the polynomial term: beneath it the substitution search ran out of time.
            if ((answer = IndefiniteIntegralSolver.SolveAHalfOddPowerOfOnePlusMinusASineBesidePowersOfLinearsInIt(expr, x, integrateByParts)) is { }) return answer;
            // And a half-odd power of the cosine itself beside sqrt(a - a cos(y)) or its reciprocal,
            // rational in sin(y)/(sqrt(a - a cos(y)) sqrt(cos(y))), the sine's the same: the polynomial
            // term hands the reciprocal of the product down a level, and the sign of the complement
            // wrote it there with sgn(sqrt(cos(y)) - 1), owing cos(y) >= 0.
            if ((answer = IndefiniteIntegralSolver.SolveAHalfOddPowerOfACosineBesideTheRootOfAMinusACosine(expr, x)) is { }) return answer;
            // The same half-odd power of two linears beside a squared quadratic, as one power of their
            // product: `1/((a + b x + c x^2)^2 sqrt(1 - d x) sqrt(1 + d x))`, before the polynomial term.
            if ((answer = IndefiniteIntegralSolver.SolveTwoEqualHalfOddPowersOfLinearsAsOneBesideAPowerOfAQuadratic(expr, x, integrateByParts)) is { }) return answer;
            // A power below -1 of a cube root of a binomial beside a high power of x and another binomial,
            // divided by the root here, where it is answered: a level down it ran past the budget.
            if ((answer = IndefiniteIntegralSolver.SolveByDividingByAHighPowerOfARootBesideAnotherBinomialFirst(expr, x)) is { }) return answer;
            // A power of x that is not whole beside binomials in x^n, split over them in w = x^n first,
            // before the polynomial term makes them monic and the substitution under the root takes
            // `u^10/((a + b u^4) (c + d u^4)^2)` apart over fourth roots: `x^(9/2)/((a + b x^2) (c + d x^2)^2)`.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfXBesideBinomialsInAPowerOfItSplitInThatPower(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveAsPolynomialTerm(expr, x, integrateByParts)) is { }) return answer;
            // A product of powers of the variable with a power of a constant multiple of it
            // among them, `(c x)^m x^n`, by the power rule with the written power kept as
            // it is. Beside the polynomial term, since that is what it is.
            if ((answer = IndefiniteIntegralSolver.SolveAProductOfPowersOfTheVariable(expr, x)) is { }) return answer;
            // A power of x times a power of its logarithm, by the closed reduction: exact,
            // and by parts n times where the exponent is a symbol was not taken.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerTimesAPowerOfTheLogarithm(expr, x)) is { }) return answer;
            // And a half-odd power of it, onto the Gaussian's moments by t = sqrt(F).
            if ((answer = IndefiniteIntegralSolver.SolveAPowerTimesAHalfOddPowerOfTheLogarithm(expr, x)) is { }) return answer;
            // And an exponential of a quadratic in it, onto the Gaussian by t = ln(c x^r).
            if ((answer = IndefiniteIntegralSolver.SolveAPowerTimesAnExponentialOfAQuadraticInALogarithm(expr, x)) is { }) return answer;
            // And a negative whole power of one, onto the exponential integral by t = A + B ln(c x^r).
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOverAPowerOfALogarithm(expr, x)) is { }) return answer;
            // And x^m artanh(A x/sqrt(d + A^2 x^2)), by parts, the logarithm's derivative read as the root it is.
            if ((answer = IndefiniteIntegralSolver.SolveByPartsAgainstAnArtanhWhoseDerivativeIsARoot(expr, x, integrateByParts)) is { }) return answer;
            // A power of a quotient of linears beside whole powers of them, which is how e^(n acoth(a x))
            // over a power of c - a^2 c x^2 arrives folded, under t = the quotient.
            if ((answer = IndefiniteIntegralSolver.SolveByTheMoebiusSubstitutionOfAQuotientOfLinears(expr, x)) is { }) return answer;
            // And a power of x times the logarithm of A + B sqrt(Q), by parts, its derivative over the conjugate.
            if ((answer = IndefiniteIntegralSolver.SolveByPartsAgainstALogarithmOfARadicalSum(expr, x)) is { }) return answer;
            // A function of tanh(L) or coth(L) alone that is not rational in it, under u = tanh(L).
            if ((answer = IndefiniteIntegralSolver.SolveAFunctionOfTheHyperbolicTangent(expr, x, integrateByParts)) is { }) return answer;
            // A power of a quotient of linears over a half-odd power of their product, by Liouville's ansatz.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfAQuotientOfLinearsOverAHalfOddPowerOfTheirProduct(expr, x)) is { }) return answer;
            // A quotient by a radical sum whose conjugate product is a constant, over the conjugate.
            if ((answer = IndefiniteIntegralSolver.SolveByTheConjugateOfARadicalSumBelowTheBar(expr, x, integrateByParts)) is { }) return answer;
            // By parts against an inverse hyperbolic function beside a non-polynomial, its logarithm's derivative written algebraically.
            if ((answer = IndefiniteIntegralSolver.SolveByPartsAgainstAnInverseHyperbolicFunctionAsItsLogarithm(expr, x, integrateByParts)) is { }) return answer;
            // A power of an exponential with a positive base is the exponential of the product,
            // exactly, and only that spelling is one the exponential rules read.
            if ((answer = IndefiniteIntegralSolver.SolveByFlatteningAPowerOfAnExponential(expr, x, integrateByParts)) is { }) return answer;
            // And any other power of an exponential beside a polynomial below the bar, or beside
            // another of the same rate, as a constant multiple of an exponential wherever it is
            // differentiable.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAPowerOfAnExponentialAsAMultipleOfOne(expr, x, integrateByParts)) is { }) return answer;
            // An exponential of a quadratic in 1/L beside a power of L, onto the Gaussian under u = 1/L.
            if ((answer = IndefiniteIntegralSolver.SolveAGaussianInAReciprocal(expr, x)) is { }) return answer;
            // And of the reciprocal of a linear over another linear, the same substitution's, ahead of
            // its place below: `F^(e + f (a + b x)/(c + d x))/(g + h x)^4` ran past the budget there.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialInTheReciprocalOfALinearOverAnotherLinear(expr, x, integrateByParts)) is { }) return answer;
            // And a trigonometric function of the reciprocal of a linear beside a power of it, under u = 1/L.
            if ((answer = IndefiniteIntegralSolver.SolveAFunctionOfTheReciprocalOfALinear(expr, x, integrateByParts)) is { }) return answer;
            // And one of `a + b/x` beside any rational function, under `x = 1/u`:
            // `sin(c + d/x)/(e + f x)` is `-sin(c + d u)/(u (e u + f)) du`.
            if ((answer = IndefiniteIntegralSolver.SolveByTheReciprocalOfAFunctionOfTheReciprocal(expr, x, integrateByParts)) is { }) return answer;
            // And a power of the linear alone beside an exponential of a power of its reciprocal, where
            // that is elementary: `F^(a + b/(c + d x)^3)/(c + d x)^13` ran past the budget below.
            if ((answer = IndefiniteIntegralSolver.SolveAnElementaryMomentOfAnExponentialInAPowerOfTheReciprocal(expr, x, integrateByParts)) is { }) return answer;
            // An exponential of a multiple of a logarithm is a power of the argument, which is
            // how every inverse hyperbolic function under an exponential arrives.
            if ((answer = IndefiniteIntegralSolver.SolveByFoldingAnExponentialOfALogarithm(expr, x, integrateByParts)) is { }) return answer;
            // An exponential of a polynomial beside the polynomial's derivative, under u = P,
            // which the substitution search does not reach: it writes the exponential apart.
            if ((answer = IndefiniteIntegralSolver.SolveByTheExponentAsTheVariable(expr, x, integrateByParts)) is { }) return answer;
            // And an exponential of a hyperbolic sine or cosine of a linear beside a function of it
            // over its derivative, under u = twice that sine or cosine, which arrive as exponentials.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialOfAHyperbolicFunctionBesideItsDerivative(expr, x, integrateByParts)) is { }) return answer;
            // A rational function of the tangent beside two roots of linears in it, or one beside a
            // whole power of a + i a tan(z) below the bar, over the linears of 1 + tan^2: in the root
            // of the linears' quotient 1 + tan^2 is a symbolic quartic, and a search past the budget.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionOfTheTangentBesideRootsOfLinearsInIt(expr, x, integrateByParts)) is { }) return answer;
            // `A + i A tan(z)` is `A e^(i z)/cos(z)`, which beside a polynomial is a shape the
            // closed rules answer, where the imaginary unit in the coefficient is read by none.
            // The same identity beside a power of the secant, where the powers are not whole and add
            // up to a whole number: an exponential over a power of the cosine, in e^(i z). Before the
            // rule below, which writes a power of the identity that is not whole as the power of a
            // product and takes it apart, and so answers (c sec)^(5/2)/(a + i a tan)^(5/2) with the
            // wrong constant wherever the cosine is negative.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfAnImaginaryTangentBesideAPowerOfTheSecant(expr, x, integrateByParts)) is { }) return answer;
            // And whatever the powers, in the sum, where they do not add up to a whole number.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfTheSecantBesideAPowerOfAnImaginaryTangentSumInTheSum(expr, x, integrateByParts)) is { }) return answer;
            // And powers of the two conjugate sums, both not whole, as the exponential they make.
            if ((answer = IndefiniteIntegralSolver.SolveAConjugatePairOfImaginaryTangentSums(expr, x, integrateByParts)) is { }) return answer;
            // A rational function of the tangent beside a power of a + i a tan(z), in that sum.
            if ((answer = IndefiniteIntegralSolver.SolveInTheImaginarySumOfAConstantAndATangent(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAnImaginaryTangentAsAnExponential(expr, x, integrateByParts)) is { }) return answer;
            // And `A cos(z) + i A sin(z)`, which is `A e^(i z)`, where no rotation is real.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAnImaginarySumOfACosineAndASineAsAnExponential(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAnImaginarySumOfACosineAndASineOverTheCosine(expr, x, integrateByParts)) is { }) return answer;
            // Exponentials of quadratics, with sines, cosines and sums of them multiplied out:
            // each term is the Gaussian's, where the search would take the product by parts.
            if ((answer = IndefiniteIntegralSolver.SolveAProductOfExponentialsOfQuadratics(expr, x)) is { }) return answer;
            // An exponential of a linear over a power of a linear, onto the exponential integral.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialOfALinearOverAPowerOfALinear(expr, x)) is { }) return answer;
            // And of a quadratic over a power of the linear through its vertex, onto the moments about 0.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialOfAQuadraticOverTheLinearThroughItsVertex(expr, x, integrateByParts)) is { }) return answer;
            // And a sum of exponentials, which is how sinh and cosh arrive, onto Shi and Chi.
            if ((answer = IndefiniteIntegralSolver.SolveAHyperbolicOfALinearOverAPowerOfALinear(expr, x)) is { }) return answer;
            // And either over several linears, split into partial fractions over them first, as the
            // trigonometric rule below splits.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialOverSeveralLinears(expr, x)) is { }) return answer;
            // And exponentials below the bar, where they are whole powers of one exponential and
            // its powers alone are left below: `1/((c + d x)(a + a tanh(e + f x)))`.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialBelowTheBarBesideAPowerOfALinear(expr, x)) is { }) return answer;
            // And with sines and cosines beside the exponential, written as exponentials: each term
            // is then the exponential's, with a complex rate.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialTimesATrigonometricOverLinears(expr, x)) is { }) return answer;
            // Sines and cosines of a linear over a power of a linear, onto Si and Ci under u = the
            // linear, where the search would take the quotient by parts without end.
            if ((answer = IndefiniteIntegralSolver.SolveATrigonometricOfALinearOverAPowerOfALinear(expr, x)) is { }) return answer;
            // And an inverse trigonometric function below the bar, which under the substitution that
            // undoes it is the same question; before the search, which does not find it.
            if ((answer = IndefiniteIntegralSolver.SolveAReciprocalOfAnInverseTrigonometricFunction(expr, x, integrateByParts)) is { }) return answer;
            // A fractional power of a perfect square is the power of the modulus, sgn(P) P^(2r).
            if ((answer = IndefiniteIntegralSolver.SolveByTakingARootOfAPerfectSquare(expr, x, integrateByParts)) is { }) return answer;
            // And a square in one trigonometric function, at the top: the modulus of the linear in it.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingARootOfAPerfectSquareInATrigonometricFunction(expr, x, integrateByParts)) is { }) return answer;
            // Four nested roots with a closed form: `sqrt(1 + sqrt(1 - x^2))`,
            // `sqrt(x^2 + sqrt(1 + x^4))/sqrt(1 + x^4)` and the two beside them in Rubi's 1.3.3.
            if ((answer = IndefiniteIntegralSolver.SolveANestedRootByItsClosedForm(expr, x, integrateByParts)) is { }) return answer;
            // And the second of them beside a rational function, over the two conjugate roots it is
            // on the real line: `sqrt(x^2 + sqrt(1 + x^4))/((1 + x) sqrt(1 + x^4))`.
            if ((answer = IndefiniteIntegralSolver.SolveANestedRootOverTheRootInsideItAsTwoConjugateRoots(expr, x, integrateByParts)) is { }) return answer;
            // And any power of a square in any power of x, as the power of its root times a factor
            // constant where the root is not zero: `x^2 (a^2 + 2 a b x^3 + b^2 x^6)^p`.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAPowerOfASquareAsAPowerOfItsRoot(expr, x, integrateByParts)) is { }) return answer;
            // A linear over a linear beside the root of a symbolic cubic that vanishes midway between
            // the pole and the zero, as one arctangent: Welz's
            // `(a + x)/((x - a) sqrt(a^2 x - (1 + a^2) x^2 + x^3))`. Before x is taken out of the
            // root, after which the search ran out of time on the symbolic ones.
            if ((answer = IndefiniteIntegralSolver.SolveAPseudoEllipticQuotientOverTheRootOfACubicWithARootMidway(expr, x)) is { }) return answer;
            // And a fractional power of a sum whose every term has x in it, the power of x taken out
            // with the factor that is constant where it is not zero: `1/sqrt(a x^2 + b x^5)`.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingAPowerOfXOutOfAFractionalPower(expr, x, integrateByParts)) is { }) return answer;
            // A power of a multiple of a quadratic's derivative beside a power of the quadratic is
            // a binomial in the derivative: `(b d + 2 c d x)^m (a + b x + c x^2)^p`.
            if ((answer = IndefiniteIntegralSolver.SolveByTheDerivativeOfAQuadraticAsTheVariable(expr, x, integrateByParts)) is { }) return answer;
            // x^(n - 1) g(x^n) with a symbolic n is g(u)/n under u = x^n.
            if ((answer = IndefiniteIntegralSolver.SolveByAPowerOfTheVariableTimesAFunctionOfItsPower(expr, x, integrateByParts)) is { }) return answer;
            // And x^(k n - 1) g(x^n) with a whole n >= 2, for a whole power of hyperbolic functions of
            // a linear in x^n, which arrive as exponentials: `x sech(a + b x^2)^7` is
            // `sech(a + b t)^7/2` under t = x^2, where the rules before this spent the budget.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfXTimesAHyperbolicFunctionOfAPowerUnderThatPower(expr, x, integrateByParts)) is { }) return answer;
            // A whole power of a product of a constant and the variable, as the product of
            // the powers, which is how the inverse hyperbolic secant and cosecant arrive.
            if ((answer = IndefiniteIntegralSolver.SolveByDistributingWholePowersOfProducts(expr, x, integrateByParts)) is { }) return answer;
            // And of quotients, which a substitution leaves where it has simplified a sum over
            // the bar: `(c/(a + c u^2))^2` is read by nothing that reads `c^2/(a + c u^2)^2`.
            if ((answer = IndefiniteIntegralSolver.SolveByDistributingWholePowersOfQuotients(expr, x, integrateByParts)) is { }) return answer;
            // The derivative of a power of x over a binomial, over a multiple of the binomial's
            // square plus a power of x: an arctangent of the quotient, which nothing else reads
            // past a quartic -- `(e - 4 f x^3)/(e^2 + 4 d f x^2 + 4 e f x^3 + 4 f^2 x^6)`.
            if ((answer = IndefiniteIntegralSolver.SolveAsTheArctangentOfAPowerOfXOverABinomial(expr, x, integrateByParts)) is { }) return answer;
            // And a fractional or symbolic power of a monomial: `(c x^n)^b` is `c^b x^(n b)`
            // for a positive `c`, on the `x > 0` where a fractional `n` leaves the integrand real,
            // and a constant times `x^(n b)` on each interval for a symbolic one.
            if ((answer = IndefiniteIntegralSolver.SolveByDistributingAPowerOfAMonomial(expr, x, integrateByParts)) is { }) return answer;
            // A power of a constant multiple of the radicand a logarithm holds under a root,
            // written over that radicand: `acosh(c x)` beside `(d - c^2 d x^2)^(5/2)`.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAConstantMultipleOfARadicandOverIt(expr, x, integrateByParts)) is { }) return answer;
            // A power of the variable times a sine or cosine of a logarithm, where two rounds of
            // parts close on the integrand: `int x^m sin(a + b ln(c x^n))` in closed form.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerTimesATrigonometricOfALogarithm(expr, x, integrateByParts)) is { }) return answer;
            // The same with an imaginary coefficient on the logarithm, where the closed form divides
            // by zero: in exponentials, powers of the variable.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingATrigonometricFunctionOfAnImaginaryLogarithmInExponentials(expr, x, integrateByParts)) is { }) return answer;
            // A secant or cosecant power of a logarithm beside the power two below it, where the
            // reduction closes: `sec(a + i ln(c x^n)/(n (p - 2)))^p` is the derivative of a product.
            if ((answer = IndefiniteIntegralSolver.SolveSecantPowersOfALogarithmTwoApartAsTheDerivativeOfAProduct(expr, x)) is { }) return answer;
            // A logarithm of a quotient that cancels with the functions in it as
            // indeterminates, which is how an inverse hyperbolic function of a hyperbolic
            // one arrives: atanh(tanh(u)) is 1/2 ln(e^(2u)) once its quotient is cancelled.
            if ((answer = IndefiniteIntegralSolver.SolveByCancellingInsideALogarithm(expr, x, integrateByParts)) is { }) return answer;
            // A logarithm whose derivative is a constant k is k x + c, and is named so.
            if ((answer = IndefiniteIntegralSolver.SolveByNamingALogarithmLinearInTheVariable(expr, x, integrateByParts)) is { }) return answer;
            // A polynomial times a rational function of exponentials, by parts against the
            // whole rational function, before anything splits the sum: the general parts rule
            // takes each term on its own, and each term's antiderivative keeps a logarithm the
            // sum's does not -- `x tanh(x)^2` was twenty-five seconds of dilogarithms that way.
            // Closed, and declining in a moment where the antiderivative keeps a logarithm.
            if (integrateByParts && (answer = IndefiniteIntegralSolver.SolveAPolynomialTimesARationalFunctionOfAnExponential(expr, x, integrateByParts)) is { }) return answer;
            // An integrand *already written* as a sum is split here, before any search. Every
            // rule below does speculative work on the whole sum first, and on a polynomial that
            // costs everything: the terms of `1 + 2x + ... + 25x^24` integrate in under a
            // millisecond between them, and the sum they add up to took 20 seconds.
            //
            //     degree               4     8     12     16     20     24
            //     was              64ms  384ms  705ms  708ms  2.6s   20.1s
            //     is               69ms   69ms  141ms  213ms  138ms  0.16s
            //
            // **Only a sum, and deliberately not a product with a sum in it.** Expanding one is a
            // rewrite, and a rewrite this early takes answers away from the rules that give
            // better ones: `x * (x^2 + 1)^3` is `(x^2 + 1)^4/8` by substitution and a written-out
            // degree-8 polynomial by expanding, both right and only one worth reading. Three
            // tests pinned exactly that and caught this when the split was put in front of the
            // substitution wholesale. The expanding call stays where it was, below.
            // A whole power below -1 of a linear beside a power that is not whole of another, by the
            // recurrence that raises the whole power to -1: closed, where the substitution for the
            // root makes a rational function over a power of a symbolic quadratic.
            if ((answer = IndefiniteIntegralSolver.SolveANegativePowerOfALinearBesideAPowerOfAnotherByTheRecurrence(expr, x, integrateByParts)) is { }) return answer;
            // A sum of powers of one inverse trigonometric or error function beside cofactors free
            // of it, by parts down the powers from the top: `x^3/((1 + a^2 x^2) atan(a x)^3) -
            // 3 x^2/(2 a atan(a x)^2)` is the derivative of one product, and neither term is
            // elementary on its own. Before the split, which loses it.
            if ((answer = IndefiniteIntegralSolver.SolveASumOfPowersOfAnInverseOrErrorFunctionByPartsDownThePowers(expr, x, integrateByParts)) is { }) return answer;
            // A product of powers times a sum that is the derivative of the product with some
            // of the powers raised by one -- `e^x x^2 ln(x)^2 (3 + (3 + x) ln(x))` -- read off
            // the sum, for symbolic exponents too. Before the split, which loses it. A sine, cosine or
            // exponential in the bracket may be raised from nothing, and what is left beside the
            // derivative may be a constant times it alone, asked: `sinh(Q)/x^2 - b cosh(Q)/x`.
            if ((answer = IndefiniteIntegralSolver.SolveAsTheDerivativeOfAProductOfPowers(expr, x, integrateByParts)) is { }) return answer;
            // And a power of a binomial in x^n beside a power of x, with a symbol in the exponents,
            // where Chebyshev's third case is a whole number at most 0: by Rubi's reduction, which
            // the rule above does not read for a power on its own or past the first step.
            if ((answer = IndefiniteIntegralSolver.SolveABinomialInTheThirdCaseWithASymbolicExponent(expr, x)) is { }) return answer;
            // And a sum of powers of x times a power with a symbol in it of a linear in a root of x,
            // or of its square, the derivative of that power times the linear and powers of the
            // root where the terms' remainders cancel: Rubi's 1.2.3.2 `Q^p/x^2 - K Q^p/x`.
            if ((answer = IndefiniteIntegralSolver.SolveASumOfPowersOfXTimesAPowerOfALinearInARootOfX(expr, x)) is { }) return answer;
            // Powers of two linears whose exponents sum to a whole number below -2, beside a polynomial of
            // low degree, by t = L1/L2: a power of t beside a polynomial. The rule above reads the sum -2.
            if ((answer = IndefiniteIntegralSolver.SolveTwoLinearPowersWhoseExponentsSumToAWholeNumber(expr, x)) is { }) return answer;
            // A rational function of x and of a tower of exponentials and logarithms over it,
            // by the Risch-Norman ansatz: a rational function of the same plus logarithms of
            // the denominator's factors, the coefficients unknown and solved for. Before the
            // split, since Hearn's `e^(x^2)/x + 2x e^(x^2) ln(x) + ...` is a sum whose terms are
            // not elementary apart; at the top only, and only for a tower no closed rule reads.
            if ((answer = IndefiniteIntegralSolver.SolveByRischNormanAnsatz(expr, x)) is { }) return answer;
            // A rational function with numbers beside an odd root of a linear past the square, split over
            // the rationals first where a linear below meets the root at an irrational value:
            // `1/(u^2 (1 - u)^(1/3) (3 + u))`, whose substitution is over the cube root of 4, and which the
            // cancellation below spent five seconds declining.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionBesideAnIrrationalOddRootOfALinearSplitFirst(expr, x, integrateByParts)) is { }) return answer;
            // A quotient of polynomials in x and the functions of x in it, cancelled with those
            // functions as indeterminates and its denominator factored the same way:
            // `(x^2 + 2x sin(x) + sin(x)^2)/(x + sin(x))^2` is `1`, and nothing else reads it.
            // Before the reduction over a linear factor and the split, which expand and take
            // apart what this cancels whole: the remainder by parts leaves from
            // `x asech(a + b x)` is `x^2 (L^3 q^(-1/2) + L^4)/(L^6 (1/L + sqrt(q)))`, which
            // is `x^2/(L^2 sqrt(q))` cancelled, and was five terms over `L^5 (1 + L sqrt(q))`
            // each searched for seconds when the reduction reached it first.
            if ((answer = IndefiniteIntegralSolver.SolveByCancellingWithFunctionsAsIndeterminates(expr, x, integrateByParts)) is { }) return answer;
            // A quotient by the square of a base with a function in it, by parts against the base's
            // reciprocal where the base's derivative makes the rest exact.
            if ((answer = IndefiniteIntegralSolver.SolveByPartsAgainstTheReciprocalOfASquaredBase(expr, x)) is { }) return answer;
            // A polynomial over a power of a linear and something that is not a polynomial,
            // the polynomial written in powers of the linear at its root: the part the power
            // divides goes over the rest alone. Before the split, so that the whole polynomial
            // is reduced once rather than each of its terms.
            // A linear over a linear beside the root of a cubic binomial, or a quadratic over a
            // quadratic, at the coefficients where the integral is elementary: Rubi's
            // `(1 + x + sqrt(3))/((1 + x - sqrt(3)) sqrt(1 + x^3))`. Before the reduction over the
            // linear, which writes it as `1` and `2 sqrt(3)` over the linear, neither elementary.
            if ((answer = IndefiniteIntegralSolver.SolveAPseudoEllipticQuotientOverTheRootOfACubicBinomial(expr, x)) is { }) return answer;
            // And a linear over a linear beside the root of an even quartic, where it is a function of
            // the numerator's square over the root: Rubi's `(1 + x - sqrt(3))/((1 + x + sqrt(3)) sqrt(-4 + x^4 + 4 sqrt(3) x^2))`.
            if ((answer = IndefiniteIntegralSolver.SolveALinearOverALinearBesideTheRootOfAnEvenQuarticAsAFunctionOfTheSquare(expr, x)) is { }) return answer;
            // x over a cubic binomial beside the root of another, at the two ratios where that is
            // elementary: Welz's `x/((4 - x^3) sqrt(1 - x^3))`.
            if ((answer = IndefiniteIntegralSolver.SolveXOverACubicBinomialBesideTheRootOfAnother(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByReducingThePolynomialOverALinearFactor(expr, x, integrateByParts)) is { }) return answer;
            // Hyperbolic powers two apart whose coefficients kill the reduction's residual, asked
            // again below, are a sum's before this split too: split, each elliptic term went
            // through the chain alone, and `x/csch(x)^(3/2) + x sqrt(csch(x))/3` was declined
            // here in ten seconds before the rule answered it in a tenth of one. Fractional
            // powers only, which no term of the split answers apart.
            if (expr is Entity.Sumf or Entity.Minusf
                && (answer = IndefiniteIntegralSolver.SolveAPairOfHyperbolicPowersTwoApart(expr, x, integrateByParts)) is { })
                return answer;
            if (expr is Entity.Sumf or Entity.Minusf
                && (answer = IndefiniteIntegralSolver.SolveBySplittingSum(expr, x, integrateByParts)) is { })
                return answer;
            // A constant multiple of D'/D for a sum D below the bar holding a root, decided at
            // sampled points: Hearn's quotient of two roots' derivatives over their sum was a
            // search past the budget for want of the radical algebra the substitution would
            // have needed.
            if ((answer = IndefiniteIntegralSolver.SolveALogarithmicDerivativeOfARadicalSum(expr, x)) is { }) return answer;
            // A negative exponential in a term of a sum below the bar, multiplied out above and below:
            // `(cos(x) + sin(x))/(e^(-x) + sin(x))` is the logarithmic derivative of `1 + e^x sin(x)`.
            if ((answer = IndefiniteIntegralSolver.SolveByClearingANegativeExponentialBelowTheBar(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveLogarithmic(expr, x, integrateByParts)) is { }) return answer;
            // Two or more square roots of polynomials written as one, before the substitution
            // looks for the one subtree it replaces: `x/(sqrt(1 + x^2) sqrt(1 - x^2))` is
            // `x/sqrt(1 - x^4)`, which the substitution answers, and it is what by parts leaves
            // from `arcsin(x)/(1 + x^2)^(3/2)`.
            if ((answer = IndefiniteIntegralSolver.SolveByCombiningRadicals(expr, x, integrateByParts)) is { }) return answer;
            // A polynomial beside the roots of two linears with symbols in them, which the
            // combining above cannot sign, and over a power of one more linear:
            // `(A + B x + C x^2) sqrt(c + d x) sqrt(e + f x)` by undetermined coefficients,
            // where the substitution further down took gigabytes.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialOverAPowerOfALinearBesideTwoRoots(expr, x)) is { }) return answer;
            // And beside the root of one quadratic: `(d + e x + f x^2) sqrt(a + c x^2)/(g + h x)^4`.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialOverAPowerOfALinearBesideARootOfAQuadratic(expr, x)) is { }) return answer;
            // A square root of a polynomial with a repeated factor, the factor taken out of
            // the root with its sign: `sqrt((x - 3)^2 (x + 1))` is `sgn(x - 3) (x - 3) sqrt(x + 1)`.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingASquareFactorOutOfARoot(expr, x, integrateByParts)) is { }) return answer;
            // A fractional power of a constant times an even power of a function, the function
            // taken out with its sign: `(a sin(x)^2)^(5/2)` is `a^(5/2) sgn(sin(x)) sin(x)^5`.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingAFunctionOutOfAPowerOfItsEvenPower(expr, x, integrateByParts)) is { }) return answer;
            // And a symbolic root of a power, `(c sin(u)^n)^(1/n)`, the function out and the rest a
            // constant written back.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingAFunctionOutOfASymbolicRootOfItsPower(expr, x, integrateByParts)) is { }) return answer;
            // A sum of two roots below the bar, multiplied above and below by its conjugate:
            // `1/(sqrt(A) - sqrt(B))` is `(sqrt(A) + sqrt(B))/(A - B)`.
            if ((answer = IndefiniteIntegralSolver.SolveByRationalisingASumOfRoots(expr, x, integrateByParts)) is { }) return answer;
            // And a fractional power of a quotient whose denominator is positive for every
            // real x, written as the two powers it is: `((2 + x^2)/x^2)^(7/9)` is nothing any
            // rule reads as written. Beside the rule above, which does the like for the roots
            // it combines; at the top only, since it lands on the chain.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAPowerOfAQuotientApart(expr, x)) is { }) return answer;
            // A rational function times a whole power of `A + B ln(R)` or `A + B arctan(R)`,
            // R rational: one step of parts, closed, before the substitution search, which
            // spent its budget on Rubi's `(f + g x)(A + B ln(e (a + b x)^2/(c + d x)^2))`.
            // Powers of the two linears of `ln(K (L1/L2)^n)` beside a power of it, by
            // t = L1/L2: a rational function of t beside a logarithm of t, one closed step
            // where the rule below went step by step with the coefficients growing to
            // b^205, and the search after it went past its budget.
            if ((answer = IndefiniteIntegralSolver.SolveByTheQuotientOfTheLogarithmsLinears(expr, x, integrateByParts)) is { }) return answer;
            // And a polynomial over a power of one of those linears, written in powers of it first:
            // `x (a + b atanh(c x))^2/(d + c d x)^3` is two terms the rule above answers, where the
            // rule after it took the whole by parts and the remainder ran past the budget.
            if ((answer = IndefiniteIntegralSolver.SolveByDividingAPolynomialByAPowerOfALinearOfTheLogarithm(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionTimesAPowerOfALogarithm(expr, x, integrateByParts)) is { }) return answer;
            // A rational function of the hyperbolic tangent with a symbol among its
            // coefficients, by u = tanh(y): Rubi's `1/(a + b coth(c + d x)^2)^2` is a symbolic
            // quadratic squared here, and under `u = e^x` a palindromic quartic that took the
            // budget. Before the substitution search, which with a symbolic slope spends the
            // whole of it on `u = c + d x` and never comes back to the chain.
            // Bioche's first two rules for the hyperbolic functions, read back by their
            // exponential spellings: `sinh(x)^3/(a + b cosh(x)^2)` is `(u^2 - 1)/(a + b u^2)`
            // under u = cosh(x), where the substitution search spends the budget on u = e^x.
            // Before the tangent, which takes the half of a plain `e^y` for a symbolic
            // denominator and makes a polynomial of twice the degree of what this answers:
            // `cosh(x)^7/(a + b cosh(x)^2)` and `sech(x)^3/(a + b sinh(x))^2` are a second here
            // and past the budget there.
            if ((answer = IndefiniteIntegralSolver.SolveByBiochesOddHyperbolicSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // A rational function of e^L that Osborn's rule makes one of a sine or a cosine over a symbolic
            // quadratic in it, asked as that before the tangent: under it Rubi's
            // `sinh(x)^2/(a + b sinh(x) + c sinh(x)^2)` is a quartic with symbols, and its partial
            // fractions ran past the budget, where the sine's rule answers the question in s at once.
            if ((answer = IndefiniteIntegralSolver.SolveAHyperbolicIntegrandAsATrigonometricOne(expr, x, integrateByParts, rationalToo: true, overAQuadraticInTheSine: true)) is { }) return answer;
            // And one of the cosine alone over a sum linear in it, which the tangent made a cube of
            // `1 + t^2` beside a symbolic quadratic: `sech(x)^3/(a + b cosh(x))` in 118,366 characters.
            if ((answer = IndefiniteIntegralSolver.SolveAHyperbolicIntegrandAsATrigonometricOne(expr, x, integrateByParts, rationalToo: true, overALinearInTheCosine: true)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionOfTheHyperbolicTangent(expr, x, integrateByParts)) is { }) return answer;
            // A rational function of a sine or a cosine over a quadratic in it with a symbol
            // among the coefficients, split over the quadratic's two roots: under the
            // half-angle it is a quartic in t with a symbol in every coefficient.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionOfASineOverASymbolicQuadratic(expr, x, integrateByParts)) is { }) return answer;
            // And of the sine over written powers of linears in it, one with a symbolic root cubed,
            // split in the sine itself: under the half-angle that linear is a symbolic quadratic in
            // t, and the split of its cube took the budget. Before the substitution search, which
            // with a shifted argument asked it again in its own variable and spent the budget.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionOfASineOverPowersOfLinearsInIt(expr, x, integrateByParts)) is { }) return answer;
            // And over a binomial in a higher power of it, over the binomial's roots.
            if ((answer = IndefiniteIntegralSolver.SolveAReciprocalOfABinomialInAPowerOfASineOverItsRoots(expr, x)) is { }) return answer;
            // Fractional powers of `a ± a sin(y)` beside anything rational in the sine and
            // cosine, by the half angle at which they are squares: `1 + sin(y)` is `2 sin(u)^2`. Before
            // the substitution search, which spent twenty seconds on the radicals of the sine.
            if ((answer = IndefiniteIntegralSolver.SolveByTheHalfAngleWhereOnePlusASineIsASquare(expr, x, integrateByParts)) is { }) return answer;
            // And a power of `a + b cos(y) + c sin(y)` with `a^2 = b^2 + c^2`, the same square
            // turned by a phase, in closed form: the substitution search spent the budget on it.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfACosineAndASinePlusTheirAmplitude(expr, x)) is { }) return answer;
            // And `a + b cosh(y) + c sinh(y)` with `a^2 = b^2 - c^2`, the hyperbolic one.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfAHyperbolicCosineAndSinePlusTheirAmplitude(expr, x)) is { }) return answer;
            // And symbolic powers of `a ± a sin(y)` beside a power of `g cos(y)`, by u = sin(y), where
            // `(1 + u)(1 - u)` is the cosine's square: the half angle wants numeric powers, and the
            // substitution search spent the budget on these. Numeric ones too beside a fractional
            // power of `g cos(y)`, which the half angle does not read.
            if ((answer = IndefiniteIntegralSolver.SolveSymbolicPowersOfOnePlusMinusASineThroughTheSine(expr, x, integrateByParts)) is { }) return answer;
            // And a half-odd power of a +- a sec(y), which is that square over cos(y): by the half-angle
            // tangent, in which the whole is rational beside one root.
            // And `tan(y) tan(2y)` written `sec(2y) - 1` first, so that the rule reads one argument.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingATangentTimesThatOfItsDoubleThroughTheSecant(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByTheHalfAngleTangentBesideAHalfOddPowerOfOnePlusASecant(expr, x, integrateByParts)) is { }) return answer;
            // And beside a half-odd power of `c + d sec(y)`, which the half-angle tangent leaves as a
            // second root: in sin(y/2), where the two powers of cos(y) they bring make a whole one.
            if ((answer = IndefiniteIntegralSolver.SolveTwoHalfOddPowersOfSecantSumsByTheHalfAngleSine(expr, x, integrateByParts)) is { }) return answer;
            // And the secant beside powers of a + a sec(y) and c - c sec(y), whose product is a
            // square of the tangent: in u = a + a sec(y), a symbolic power of it too.
            if ((answer = IndefiniteIntegralSolver.SolveASecantBesidePowersOfItsConjugateSums(expr, x, integrateByParts)) is { }) return answer;
            // And a function of the roots of sec(y) + 1 and sec(y) - 1, in their difference w, of
            // which both and the secant are rational functions: Charlwood's
            // `sqrt(sqrt(1 + sec(x)) - sqrt(sec(x) - 1))`.
            if ((answer = IndefiniteIntegralSolver.SolveAFunctionOfTheRootsOfTheSecantPlusAndMinusOneInTheirDifference(expr, x, integrateByParts)) is { }) return answer;
            // And an odd power of the tangent beside a function of the secant, in u = sec(y).
            if ((answer = IndefiniteIntegralSolver.SolveAnOddPowerOfTheTangentBesideAFunctionOfTheSecant(expr, x, integrateByParts)) is { }) return answer;
            // And `a ± a cosh(y)` under a fractional power: `2a cosh(y/2)^2`, `-2a sinh(y/2)^2`.
            if ((answer = IndefiniteIntegralSolver.SolveByTheHalfAngleWhereOnePlusAHyperbolicCosineIsASquare(expr, x, integrateByParts)) is { }) return answer;
            // The hyperbolic sine's, off the real line: 1 + i sinh(y) is (cosh(y/2) + i sinh(y/2))^2.
            if ((answer = IndefiniteIntegralSolver.SolveAHalfOddPowerOfOnePlusAnImaginaryHyperbolicSine(expr, x, integrateByParts)) is { }) return answer;
            // And the cosecant's: a ± i a csch(y) is a (w ± i)^2/(w^2 - 1) in w = e^y.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfAnImaginaryHyperbolicCosecantSumInTheExponential(expr, x, integrateByParts)) is { }) return answer;
            // And a polynomial in sinh(y) and cosh(y) over a ± i a sinh(y) beside a power of x,
            // divided out, cosh(y)^2 being (1 + i sinh(y))(1 - i sinh(y)).
            if ((answer = IndefiniteIntegralSolver.SolveByDividingOutOnePlusAnImaginaryHyperbolicSine(expr, x, integrateByParts)) is { }) return answer;
            // A symbolic power of one hyperbolic function beside an odd power of the other, under
            // u = the first: Bioche's substitution reads whole and rational powers. The first may be
            // sech(y) or csch(y), and tanh(y) and coth(y) beside it are read as quotients.
            if ((answer = IndefiniteIntegralSolver.SolveASymbolicPowerOfAHyperbolicFunctionBesideAnOddPowerOfTheOther(expr, x, integrateByParts)) is { }) return answer;
            // And cosh(y)^2 taken out of a fractional power of a quotient, `cosh(x) coth(x)` being
            // `cosh(x)^2/sinh(x)`: Bioche's substitution reads the radicands that are polynomials.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingTheHyperbolicCosineSquaredOutOfAPower(expr, x, integrateByParts)) is { }) return answer;
            // And cosh(y)^(2m) over (1 ± i sinh(y))^(2m), or the other way up, cancelled through
            // cosh(y)^2 = (1 + i sinh(y))(1 - i sinh(y)): `1/(sech(x) + i tanh(x))^4` is
            // `(1 - i sinh(x))^2/(1 + i sinh(x))^2`, where the substitutions spent the budget.
            if ((answer = IndefiniteIntegralSolver.SolveByCancellingOnePlusAnImaginaryHyperbolicSineAgainstTheCosineSquared(expr, x, integrateByParts)) is { }) return answer;
            // A quotient of linears as a function's argument, written over its denominator: a
            // constant plus a multiple of the reciprocal of a linear, which the rules read.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAQuotientOfLinearsOverItsDenominator(expr, x, integrateByParts)) is { }) return answer;
            // A cosine and a sine over a power of another such sum, through the denominator, its
            // derivative and a constant, down to the reciprocal of the base: before the substitution
            // search, which reads the quotient term by term.
            if ((answer = IndefiniteIntegralSolver.SolveACosineAndASineOverAPowerOfAnother(expr, x, integrateByParts)) is { }) return answer;
            // Several trigonometric arguments that are multiples of one linear with an offset or a
            // symbolic slope, written in that linear: before the substitution search, which reads
            // each function on its own.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingMultiplesOfOneLinearArgument(expr, x, integrateByParts)) is { }) return answer;
            // Two tangents, cotangents, secants or cosecants of arguments a constant apart, written
            // as functions of each alone by the addition formulas.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingTwoFunctionsOfShiftedArgumentsApart(expr, x, integrateByParts)) is { }) return answer;
            // A sine or a cosine of one argument beside functions of another shifted from it: the addition
            // formula writes it in the other.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingASineOfAShiftedArgumentInTheOther(expr, x, integrateByParts)) is { }) return answer;
            // A constant out of a fractional power of a trigonometric factor: `sqrt(b sec(x))` is
            // `sqrt(b) sqrt(sec(x))` for a positive `b`, which meets the other powers of the
            // secant beside it. After the rules that answer the same shapes for any real
            // constant -- a function out of its even power with its sign, the half angle of
            // `a +- a sin(y)` -- since this one owes `provided b > 0` and, asked first, answered
            // `sqrt(a + a sin(x))` for a positive `a` only. Before the substitution search, which
            // spends the budget on the roots.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingAConstantOutOfAFractionalPower(expr, x, integrateByParts)) is { }) return answer;
            // Two roots of linears with one slope, rationalised together by their sum: before the
            // substitution search, which reads each root on its own.
            if ((answer = IndefiniteIntegralSolver.SolveBySubstitutingTheSumOfTwoRootsOfLinears(expr, x, integrateByParts)) is { }) return answer;
            // A function of `x^n` for a symbolic `n` beside a power of `x`, under `u = x^(n/d)`:
            // before the substitution search, which reads `x^(2n)` as a power of `x^n` only for a
            // number `n`.
            if ((answer = IndefiniteIntegralSolver.SolveByAPowerOfXWithASymbolicExponent(expr, x, integrateByParts)) is { }) return answer;
            // A power of x times the inverse hyperbolic secant or cosecant of `sqrt(x)`, by parts onto
            // `x^m/sqrt(1 -+ x)`: before the substitution search, whose `u = sqrt(x)` asked the
            // question in u one level down, where it ran out of time.
            if ((answer = IndefiniteIntegralSolver.SolveByPartsAgainstAnInverseHyperbolicSecantOfARoot(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveBySubstitution(expr, x, integrateByParts)) is { }) return answer;
            // A constant times a whole power of something of x under a power that is not whole, the
            // whole power taken out with the factor constant where it is not zero:
            // `x^2 (c (a + b x^2)^2)^(3/2)` is that factor times a polynomial. After the substitution
            // search, which answers a power of a linear and an odd power of x beside a function of
            // x^2 more shortly: `1/(c (a + b x)^2)^(5/2)` in 64 characters, where this writes 98.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingAWholePowerOutOfAPowerOfAProduct(expr, x, integrateByParts)) is { }) return answer;
            // A logarithmic derivative the substitution above could not read for a symbol in
            // an exponent: `(x^(n-1) - 1)/(x^n - n x)`.
            if ((answer = IndefiniteIntegralSolver.SolveALogarithmicDerivativeWithASymbolicExponent(expr, x)) is { }) return answer;
            // And a power of a sum beside its derivative, with functions of x besides powers of it in the terms.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfASumBesideItsDerivativeWithSymbolicPowers(expr, x)) is { }) return answer;
            // After the general substitution rather than inside it, because the general one
            // divides by du/dx and asks what is left, and that question loses the shape here:
            // sqrt(tan(x)) over the derivative of sqrt(tan(x)) simplifies to sin(2x), in which
            // the substitution is no longer visible. This one rewrites rather than divides.
            // Before the tangent substitution, which would also take a power of the secant and
            // answer it as a rational function of tan(x) -- correct, and a good deal longer than
            // the reduction gives. Rubi's own ordering puts the reduction first for the same
            // reason.
            // A polynomial times an exponential times a sine or a cosine, which repeated by parts
            // closes in as many rounds as the polynomial has degree. Before the trigonometric
            // rules, because none of them reads the exponential and all of them would have to
            // decline it.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialTimesAnExponentialAndATrigonometric(expr, x)) is { }) return answer;
            // And the same shape with a phase in the trigonometric's argument, expanded by the
            // angle-sum identity so that the rule above reads one frequency and no phase.
            if ((answer = IndefiniteIntegralSolver.SolveByExpandingATrigonometricPhaseBesideAnExponential(expr, x, integrateByParts)) is { }) return answer;
            // A half-integer power of `1 + sin` or `1 - cos` and their kin, closed by one
            // cancellation that `a^2 = b^2` allows. Before the reductions, which do not read a
            // fractional power at all.
            if ((answer = IndefiniteIntegralSolver.SolveAHalfPowerOfOnePlusASine(expr, x)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveBySecantPowerReduction(expr, x)) is { }) return answer;
            // And beside it: a power of the sine times a power of the cosine, which is every
            // product of the six trigonometric functions once tangents and secants are read as
            // the pair of exponents they are. After the reduction, because a power of the secant
            // alone is both rules' and the reduction's answer for it is shorter.
            if ((answer = IndefiniteIntegralSolver.SolveByTrigonometricPowerSubstitution(expr, x)) is { }) return answer;
            // A power of the cotangent that is not whole beside the tangent, written as the
            // tangent's with the constant that takes in front, which the substitution below reads.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAPowerOfTheCotangentInTheTangent(expr, x, integrateByParts)) is { }) return answer;
            // A difference of a function and its reciprocal's partner, `csc(z) - sin(z)`, as the
            // quotient of powers it is, for the rule after it.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingADifferenceOfReciprocalFunctionsAsAQuotient(expr, x, integrateByParts)) is { }) return answer;
            // A product of powers of the trigonometric functions of one argument, some not whole,
            // whose powers of the sine and cosine add up to an even number: the tangent's form
            // times a constant, which the substitution below reads.
            if ((answer = IndefiniteIntegralSolver.SolveAProductOfPowersOfTrigonometricFunctionsThroughTheTangent(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByTangentSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // A root of a quadratic in the tangent with a linear term, rotated until it has
            // none: `1/sqrt(a + b tan(x) + c tan(x)^2)` is `1/sqrt(A + C tan(y)^2)` under
            // `x = y + arctan(m)`, which the substitution above then answers.
            if ((answer = IndefiniteIntegralSolver.SolveByRotatingAwayTheLinearTermInTheTangent(expr, x, integrateByParts)) is { }) return answer;
            // And the logarithm's own substitution, beside the tangent's. It goes the other way
            // -- `x = e^u`, so it *introduces* an exponential rather than cancelling one -- which
            // is why the general substitution does not find it and why it pays: the integrator
            // answers an exponential times almost anything.
            if ((answer = IndefiniteIntegralSolver.SolveByLogarithmSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // And a power of x times a function of one logarithm of a monomial, under t = that logarithm.
            if ((answer = IndefiniteIntegralSolver.SolveByAPowerAndALogarithmOfAMonomial(expr, x, integrateByParts)) is { }) return answer;
            // And the inverse trigonometric functions' own, beside the logarithm's and for the
            // same reason: `x = sin(u)` removes the `x` that substituting for `arcsin(x)` leaves.
            if ((answer = IndefiniteIntegralSolver.SolveByInverseTrigonometricSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // And the inverse hyperbolic functions', read off the logarithm each is written as:
            // `x = sinh(u)` for `ln(x + sqrt(x^2 + 1))`.
            if ((answer = IndefiniteIntegralSolver.SolveByInverseHyperbolicSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // An exponential of i times an inverse trigonometric function is algebraic:
            // `e^(i arctan(a x))` is `(1 + i a x)/sqrt(1 + a^2 x^2)`.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAnExponentialOfAnInverseAlgebraically(expr, x, integrateByParts)) is { }) return answer;
            // And the third of Bioche's rules: a quotient of homogeneous polynomials in sine and
            // cosine, which the tangent turns into a rational function whenever the two degrees
            // differ by an even number. After the tangent substitution above, which answers an
            // integrand that is a function of the tangent *alone* and gives a shorter answer for
            // it; this one is for the rest.
            if ((answer = IndefiniteIntegralSolver.SolveByHomogeneousTrigonometricSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // And the odd case it leaves: `a cos(y) + b sin(y)` is one cosine of a shifted
            // argument, `R cos(u)`, and the quotient over a power of it a quotient over a power of
            // that cosine, which the rules for powers of the sine and cosine answer.
            if ((answer = IndefiniteIntegralSolver.SolveByRotatingACosineAndASineIntoOneCosine(expr, x, integrateByParts)) is { }) return answer;
            // An even polynomial over a biquadratic with symbols in it, over the two roots
            // in x^2 written with the root of the discriminant: partial fractions read a
            // written factor, and `a + b x^2 + c x^4` is written as one.
            if ((answer = IndefiniteIntegralSolver.SolveAnEvenPolynomialOverASymbolicBiquadratic(expr, x, integrateByParts)) is { }) return answer;
            // And over a power of a linear in x^2 beside the biquadratic, split in x^2 minus its root.
            if ((answer = IndefiniteIntegralSolver.SolveAnEvenQuotientOverAPowerOfALinearInTheSquareAndABiquadratic(expr, x, integrateByParts)) is { }) return answer;
            // And over a power of a biquadratic beside another factor in x^2, split in x^2 itself.
            if ((answer = IndefiniteIntegralSolver.SolveAnEvenQuotientOverAPowerOfABiquadraticBesideAnotherFactorInTheSquare(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByPartialFractions(expr, x, integrateByParts)) is { }) return answer;
            // A whole negative power of a polynomial of several terms among the factors,
            // written below the bar and asked again: the gathering on the way in writes
            // `u^3/((a u^2 + b)^3 u)` as `u^2 (a u^2 + b)^(-3)`, a product with a power in it
            // that the symbolic quadratic rule does not read, where `u^2/(a u^2 + b)^3` is
            // answered at once. After the partial fractions, which read the product spelling
            // and cancel first: Timofeev's `sin(x)^6 tan(x)/cos(2x)^(3/4)` under its root is
            // a product whose bracket cancels the power, a line there and a page as a
            // quotient over the quartic asked from the top; and after the substitution
            // search, whose `u/(a u^2 + b)^2` is `-1/(2a (a u^2 + b))` where the symbolic
            // quadratic answers with a piecewise on the discriminant.
            if ((answer = IndefiniteIntegralSolver.SolveWithPolynomialPowersBelowTheBar(expr, x, integrateByParts)) is { }) return answer;
            // What the rational splits could not take apart: a denominator irreducible over
            // the rationals past degree two, or one whose real factors carry the roots of a
            // cubic. The residues decide the field the answer needs, not the roots of the
            // denominator, and the Rothstein-Trager resultant finds them.
            if ((answer = IndefiniteIntegralSolver.SolveByRothsteinTrager(expr, x)) is { }) return answer;
            // A rational function with complex coefficients, written as its real and imaginary parts
            // over a real denominator, which the rules above read.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionWithComplexCoefficients(expr, x, integrateByParts)) is { }) return answer;
            // The tangent substitution again, and this time for a *rational* function: a repeated
            // irreducible quadratic beside a negative power of the variable is `sin^p cos^q` with
            // both exponents whole, which the recurrences close. Below partial fractions rather
            // than beside it, so that everything the rational split answers keeps the form it
            // gives -- this only ever sees what that declined.
            if ((answer = IndefiniteIntegralSolver.SolveARadicalOfAQuadraticAsTrigonometric(
                    expr, x, aWholePowerCounts: true)) is { }) return answer;
            // Linearity again, and this time with the expansion: a product with a sum in it --
            // sin(a+f*x)^4 * (5 - 6*sin(a+f*x)^2) -- reaches this as a product, so only the
            // expansion finds the two terms it is. Behind by parts it never did: the search spent
            // the whole budget first and the caller waited over 20 seconds to be told nothing,
            // where the split answers in 0.16.
            // https://github.com/asc-community/AngouriMath/issues/779
            //
            // It cannot cost an answer: splitting returns null unless *every* term integrates, so
            // a sum that only comes out whole still falls through to by parts below. Expansion is
            // bounded by MaxExpansionTermCount, which returns null rather than building the terms.
            // A root of exponentials of both signs is under `u = e^x` a root of a quartic that
            // nothing rationalises, and under the hyperbolic tangent the hyperbolic functions
            // are the shapes their trigonometric twins are under the tangent. Before the
            // expanding split, which wrote `tanh(x)^5` as six terms and sent each through the
            // substitution on its own; and before the exponential substitution, which
            // answered Timofeev's hyperbolic 560 in a minute through Euler's substitution on
            // that quartic.
            if ((answer = IndefiniteIntegralSolver.SolveByHyperbolicTangentSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // Hyperbolic powers two apart whose coefficients kill the reduction's residual:
            // `cosh(y)^p - (p - 1)/p cosh(y)^(p - 2)` is `sinh(y) cosh(y)^(p - 1)/p`, where
            // neither power alone is elementary. Before the split, which would hand each
            // elliptic term to the whole chain and spend a minute finding that out.
            if ((answer = IndefiniteIntegralSolver.SolveAPairOfHyperbolicPowersTwoApart(expr, x, integrateByParts)) is { })
                return answer;
            // A power of `d + e x + f sqrt(Q)` with `e^2 = a f^2`, `a` the leading coefficient of
            // `Q`, is a power of Euler's variable: before the expanding split, which wrote
            // `Q^2 (d + e x + f sqrt(Q))^n` as five terms and answered each on its own, at ten
            // times the length of the one answer.
            if (IndefiniteIntegralSolver.HoldsAPowerOfASumWithARoot(expr, x)
                && (answer = IndefiniteIntegralSolver.SolveByEulerSubstitution(expr, x, onlyBySumItWrites: true)) is { }) return answer;
            // A polynomial beside two powers of linears whose exponents add up to -1, reduced to the two
            // powers alone, before the split writes the polynomial out: each term of
            // `(e + f x)^3/((a + b x)^(1/3) (c + d x)^(2/3))` took seconds by the quotient of the roots.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialBesideTwoLinearPowersWhoseExponentsAddUpToMinusOne(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveBySplittingSum(expr, x, integrateByParts)) is { }) return answer;
            // A sum whose terms all carry the same power of one linear form, as that power times
            // the sum of the rest: `x cosh(x)^(3/2) - x sqrt(cosh(x))/3` is `x` times a pair
            // neither half of which is elementary, which the split cannot answer and parts can.
            if (expr is Entity.Sumf or Entity.Minusf
                && (answer = IndefiniteIntegralSolver.SolveByGatheringACommonPolynomialFactorOfASum(expr, x, integrateByParts)) is { })
                return answer;
            // A cubic below the bar with symbolic coefficients and a repeated root, written over
            // its roots: `1/(x^3 - 3b x + 2b^(3/2))` is `1/((x - sqrt(b))^2 (x + 2 sqrt(b)))`.
            if (expr is Entity.Divf or Entity.Powf
                && (answer = IndefiniteIntegralSolver.SolveACubicWithARepeatedRootOverItsRoots(expr, x, integrateByParts)) is { })
                return answer;
            // The same factor taken out of a sum below the bar: `1/(a x + b x/ln(c x^n))` is
            // `1/(x (a + b/ln(c x^n)))`, a function of the logarithm beside its differential.
            if (expr is Entity.Divf or Entity.Powf
                && (answer = IndefiniteIntegralSolver.SolveByGatheringACommonLinearFactorOfASumBelowTheBar(expr, x, integrateByParts)) is { })
                return answer;
            // A power of the secant that is not whole beside the cosine, written as the cosine's
            // with the constant that takes in front, which the substitutions below read.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAPowerOfTheSecantInTheCosine(expr, x, integrateByParts)) is { }) return answer;
            // The half-angle substitution goes *after* linearity, and that is not a preference.
            // It fires on anything built from sines and cosines, and it answers `cos(x) + 1` with
            // a correct expression in tan(x/2) some forty characters long where splitting the sum
            // answers `sin(x) + x`. Both are antiderivatives; only one is an answer anybody wants,
            // and the F# wrapper's test pinned the readable one. So everything that decomposes the
            // problem into pieces the ordinary rules know gets first refusal, and this sees only
            // what is left — which is the quotients it was added for, since linearity declines a
            // quotient and partial fractions declines one that is not a ratio of polynomials.
            // Bioche's first two rules before the third: a rational function of the two that
            // is odd in one of them is a rational function of the other, smaller than the
            // half-angle tangent's and answered more shortly.
            // A rational function of the secant alone in the cosine first, as one quotient: the
            // half-angle tangent of the secant's spelling was a search past thirty seconds.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingARationalFunctionOfTheSecantInTheCosine(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByBiochesOddSubstitution(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByHalfAngleSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // The substitution by a sine or a cosine where an odd power of the complement is
            // left: its sign times a root, the sign a constant between the complement's zeros.
            // After the half-angle substitution, which answers the rational functions of the
            // two more shortly.
            if ((answer = IndefiniteIntegralSolver.SolveByTheSignOfTheComplement(expr, x, integrateByParts)) is { }) return answer;
            // Beside the half-angle one and for the same reason: it rewrites the integrand into a
            // rational function, so it wants everything that answers a problem in its own terms to
            // have declined first.
            if ((answer = IndefiniteIntegralSolver.SolveByLinearRadicalSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // Two linear bases under roots of different orders, which the rule above declines:
            // the root of their quotient rationalises them where the powers left are whole.
            if ((answer = IndefiniteIntegralSolver.SolveByAQuotientOfTwoLinearRadicals(expr, x, integrateByParts)) is { }) return answer;
            // A square root of a quadratic, answered as a power of the sine times a power of the
            // cosine rather than by rationalising it. After the linear radical, which answers a
            // root of something linear in its own terms and more shortly.
            if ((answer = IndefiniteIntegralSolver.SolveARadicalOfAQuadraticAsTrigonometric(expr, x)) is { }) return answer;
            // And the binomial differential, a power of the variable beside a fractional power of
            // `a + b x^n`. After the quadratic, which is the case `n = 2` and answers it through
            // the trigonometric substitution -- a shorter answer than a root of a root.
            if ((answer = IndefiniteIntegralSolver.SolveABinomialDifferential(expr, x)) is { }) return answer;
            // And a root of a quadratic binomial beside another at the ratios where the integral is
            // elementary: `1/((1 - x^2)^(1/3) (3 + x^2))`, which is no binomial differential.
            if ((answer = IndefiniteIntegralSolver.SolveAnEllipticLookingQuotientOfBinomials(expr, x)) is { }) return answer;
            // A rational function of x^n beside `(c + d x^n)^(k - 1/n)`, rationalised by
            // `u = x/(c + d x^n)^(1/n)`: Timofeev's `1/((1 + x^4)(2 + x^4)^(1/4))` is `1/(1 + u^4)`.
            if ((answer = IndefiniteIntegralSolver.SolveByDividingByTheRoot(expr, x)) is { }) return answer;
            // And a rational function of x and one square root of a quadratic, rationalised by
            // Euler's substitution and finished by the rational integrator directly. After the
            // trigonometric substitution and the binomial differential, which answer their own
            // shapes more shortly; this is for everything else with one such root in it. Late
            // and not scoped, and both were measured: placed before the general substitution it
            // answered that rule's sub-integrals and let a doomed search run for thirty seconds
            // (the #1265 failure), and scoped it declined nine integrands that reach it one
            // level down -- the nested radicals under `u = sqrt(1 + x)`, the remainders of by
            // parts -- each of which is closed here.
            // A polynomial times an odd half power of a quadratic, reduced to
            // `R Q^(k + 1/2) + K/sqrt(Q)` by one solve, and the last term the table's -- a
            // piecewise on the sign of a symbolic leading coefficient, where the
            // substitutions in front have no sign to go on.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialTimesAnOddHalfPowerOfAQuadratic(expr, x)) is { }) return answer;
            // And with a power of x below, two remainders: `sqrt(a^2 - x^2)/x^2` is
            // `-sqrt(a^2 - x^2)/x - arcsin(x/a)`.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialOverAPowerOfXTimesAnOddHalfPowerOfAQuadratic(expr, x)) is { }) return answer;
            // And the same with an exponential of a linear in front, an ansatz with no
            // remainder: `e^x (1 - x - x^2)/sqrt(1 - x^2)` is `(e^x sqrt(1 - x^2))'`.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialTimesAnOddHalfPowerOfAQuadratic(expr, x)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveALinearBesideTheRootOfAQuadratic(expr, x)) is { }) return answer;
            // And over a quadratic, closed as well: beside the linear's, since each of the two is
            // a piece the rational function below is taken apart into.
            if ((answer = IndefiniteIntegralSolver.SolveALinearOverAQuadraticBesideTheRootOfAnother(expr, x)) is { }) return answer;
            // And over a power of the quadratic, a power at a time down to that one.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialOverAPowerOfAQuadraticBesideTheRootOfAnother(expr, x)) is { }) return answer;
            // A rational function of a quadratic beside a half-odd power of it, under t = Q'/sqrt(Q):
            // after the reduction over a power of the quadratic, which answers the third and fourth
            // powers of `1/((d + b x + c x^2)^k sqrt(a + b x + c x^2))` in a third of the characters.
            if ((answer = IndefiniteIntegralSolver.SolveAFunctionOfAQuadraticBesideItsRootUnderItsDerivativeOverTheRoot(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionBesideTheRootOfAQuadratic(expr, x)) is { }) return answer;
            // A linear below the bar that divides the radicand, written over it: after the two
            // rules above, which read a linear beside the root as a pole and find nothing to take
            // apart where its residue, the radicand at its root, is zero.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingALinearBelowTheBarOverTheRadicand(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByEulerSubstitution(expr, x)) is { }) return answer;
            // And a half-odd power of L + sqrt(Q) where Q - L^2 is a square, in u = (sqrt(Q) - L)/(x - r),
            // of which x, the inner root and the outer one's square are rational functions:
            // Bondarenko's `sqrt(1 + sqrt(x) + sqrt(1 + 2x + 2 sqrt(x)))` under x = t^2.
            if ((answer = IndefiniteIntegralSolver.SolveAHalfOddPowerOfALinearPlusTheRootOfAQuadraticByEulersSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // And a root over the root of a quadratic, or over the roots of two linears with one
            // slope, in the variable that rationalises the roots inside: `sqrt(1 - x^2 + x sqrt(x^2 - 1))`.
            if ((answer = IndefiniteIntegralSolver.SolveANestedRootByRationalisingTheRootsInIt(expr, x, integrateByParts)) is { }) return answer;
            // And a root of a palindromic quartic, which is a root of a quadratic in x -+ 1/x:
            // Charlwood's `(1 + x^2)/((1 - x^2) sqrt(1 + x^4))` is `-du/(u sqrt(u^2 + 2))`.
            if ((answer = IndefiniteIntegralSolver.SolveByReciprocalSubstitution(expr, x)) is { }) return answer;
            // And a power of the variable below the bar beside a root of a quadratic, by the
            // same reciprocal: `1/(x^2 sqrt(Q))` is a polynomial over the root of the reversed
            // quadratic, which the rules for those answer.
            if ((answer = IndefiniteIntegralSolver.SolveByTheReciprocalBesideARootOfAQuadratic(expr, x, integrateByParts)) is { }) return answer;
            // The binomial differential with a symbol in its coefficients, asked here rather than
            // beside the one with numbers: the rules since then answer what they share with it
            // more shortly, `1/(a - b x^4)^(1/4)` by two arctangents where this gives four terms.
            if ((answer = IndefiniteIntegralSolver.SolveABinomialDifferentialWithSymbols(expr, x)) is { }) return answer;
            // An algebraic function whose symbols a scaling of x takes out, as a constant times one with
            // numbers: `1/((c + d x) (2 c^3 + d^3 x^3)^(1/3))` in y = d x/c, which the ansatz below answers;
            // and before the ansatz, which ran past the budget on `1/((1 + 2^(1/3) x) (1 + x^3)^(2/3))`.
            if ((answer = IndefiniteIntegralSolver.SolveByScalingTheVariableToNumbers(expr, x, integrateByParts)) is { }) return answer;
            // A rational function of x and one cube root of a polynomial: no substitution
            // rationalises it, and the elementary ones are logarithms of `L - y` for linear L
            // whose cube agrees with the polynomial at the poles, found by an ansatz.
            if ((answer = CubeRootLogarithmAnsatz.Integrate(expr, x)) is { }) return answer;
            // And a quotient beside the cube root of a polynomial with a linear factor L, at the
            // coefficients where it is a constant times T'/(1 - T^3) for T = m L/y or m y/L, in
            // closed form: after the ansatz, which answers the numeric ones and declined Welz's,
            // with symbols in the radicand.
            if ((answer = IndefiniteIntegralSolver.SolveAPseudoEllipticQuotientBesideACubeRootWithALinearFactor(expr, x)) is { }) return answer;
            // And of one square root of a squarefree quadratic, cubic or quartic -- the latter
            // two elliptic, the first rational but with residues Euler's substitutions leave in
            // a field of degree four: the elementary ones are logarithms and arctangents of
            // `A - B y` whose A/B agrees with a branch of y at the poles, found by an ansatz
            // over Padé approximants.
            if ((answer = SquareRootLogarithmAnsatz.Integrate(expr, x)) is { }) return answer;
            // `(x + s)/((x^2 + s x + s^2) (a + b x^3)^(1/3))`, `(s^2 - x^2)/((s^3 - x^3) (a + b x^3)^(1/3))`
            // in two elementary terms, in closed form: after the ansatz over a cube root, which
            // answers most of the numeric spellings and declined Welz's, with symbols in the binomial.
            if ((answer = IndefiniteIntegralSolver.SolveALinearOverTheQuadraticFactorOfADifferenceOfCubesBesideACubeRoot(expr, x)) is { }) return answer;
            // And a sum with the root below the bar, over its conjugate: after every rule above,
            // which answer the numeric spellings, `1/(a c + b c x^2 + d sqrt(a + b x^2))` among them.
            if ((answer = IndefiniteIntegralSolver.SolveByTheConjugateOfASumWithARootOfAQuadraticBelowTheBar(expr, x, integrateByParts)) is { }) return answer;
            // A linear over a linear beside the root of a cubic or a quartic, where the integral is a
            // function of the numerator's square over the root: Welz's
            // `(1 + x - sqrt(3))/((1 + x + sqrt(3)) sqrt(x^4 + 4 sqrt(3) x^2 - 4))`, whose pole is
            // irrational. After the ansatz, which answers the ones with rational poles.
            if ((answer = IndefiniteIntegralSolver.SolveALinearOverALinearBesideTheRootOfAQuarticByTheSquareOfTheNumerator(expr, x)) is { }) return answer;
            // And a power of a product with a factor under a whole power, that power taken out in
            // front of a constant: `(c sin(a + b x)^3)^(1/3)` is `K sin(a + b x)`.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingTheWholePowersOutOfAPowerOfAProduct(expr, x, integrateByParts)) is { }) return answer;
            // Product-to-sum among the rewrites rather than before them, because a product of
            // trigonometric functions of *equal* arguments is a power and wants a different tool;
            // this only fires where the arguments differ, which is exactly what every substitution
            // above declines for want of an inner function to substitute for.
            if ((answer = IndefiniteIntegralSolver.SolveByProductToSum(expr, x, integrateByParts)) is { }) return answer;
            // And the other way round: not a product of two arguments but anything else built
            // from different multiples of one -- `sin(x)/cos(2x)`, `cos(x)/(sin(x) tan(x/2))` --
            // rewritten to the one argument every trigonometric rule above reads.
            // A sine of the double argument beside the argument: one product, for any slope.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingASineOfADoubleArgumentAsAProduct(expr, x, integrateByParts)) is { }) return answer;
            if ((answer = IndefiniteIntegralSolver.SolveByUnifyingTrigonometricArguments(expr, x, integrateByParts)) is { }) return answer;
            // The exponential substitution beside the other rewrites. It is also what integrates
            // the hyperbolic functions, which are not nodes here but quotients of exponentials.
            if ((answer = IndefiniteIntegralSolver.SolveByExponentialSubstitution(expr, x, integrateByParts)) is { }) return answer;
            // And a rational one, where the exponential substitution has declined it.
            if ((answer = IndefiniteIntegralSolver.SolveAHyperbolicIntegrandAsATrigonometricOne(expr, x, integrateByParts, rationalToo: true)) is { }) return answer;
            // A quotient by an exponential is the product with its reciprocal, and only that
            // spelling reaches integration by parts. After the substitution above rather than
            // before it, since a quotient that is rational in e^(k x) is that rule's to answer
            // whole and comes out in better shape for it.
            if ((answer = IndefiniteIntegralSolver.SolveByDividingByAnExponential(expr, x, integrateByParts)) is { }) return answer;
            // An exponential of something rational times something rational, as the derivative
            // of `e^h N/D`: Liouville says that is the only elementary shape it can have, and
            // an ansatz finds it or nothing does. After the substitutions, which answer the
            // linear-exponent cases in their own terms.
            if ((answer = IndefiniteIntegralSolver.SolveByExponentialAnsatz(expr, x)) is { }) return answer;
            // And where it declines for a simple pole at a zero of the exponent, the derivative of a
            // multiple of Ei(h) taken out first: Hebisch's
            // `(2 + 2x + 3x^2 - x^3 + 2x^4) e^(x/(2 + x^2))/(2x + x^3)`.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialBesideAMultipleOfTheDerivativeOfItsExponentialIntegral(expr, x)) is { }) return answer;
            // An exponential of a polynomial in the reciprocal of a linear that is not a Gaussian,
            // under the Gaussian's substitution `u = 1/L`. After the ansatz, which answers some of
            // these in the base: `f^(a + b/x)/x^4` is `f^(a + b/x)` times a polynomial in `1/x`.
            if ((answer = IndefiniteIntegralSolver.SolveAnExponentialInTheReciprocalOfALinear(expr, x, integrateByParts)) is { }) return answer;
            // A polynomial times a fractional power of a base that holds a function of x,
            // answered as a polynomial times the next power of the base: a linear system in
            // the polynomial's coefficients, exact, and volunteered at any depth.
            if ((answer = IndefiniteIntegralSolver.SolveByAPolynomialTimesAPowerOfTheBase(expr, x)) is { }) return answer;
            // And a polynomial times powers of polynomials, one at least not whole, as another
            // polynomial times each power raised by one: Rubi's
            // `(a g + e x - b g x^4)/(a + b x^4)^(3/2)` and `(d + f x^2)^p (...)`, which no rule for
            // a root of a quadratic reads. After the substitutions, which answer their shapes first.
            if ((answer = IndefiniteIntegralSolver.SolveAPolynomialTimesPowersOfPolynomialsByRaisingThePowers(expr, x)) is { }) return answer;
            // And an exponential times a rational function of the sine and cosine, closed by
            // the same kind of ansatz in the half-angle tangent: `e^x (1 - sin(x))/(1 - cos(x))`
            // is `-e^x cot(x/2)`.
            if ((answer = IndefiniteIntegralSolver.SolveByExponentialHalfAngleAnsatz(expr, x)) is { }) return answer;
            // And one level up the tower: an exponential -- of something that may hold ln(x)
            // -- times a rational function of x and ln(x). `(-1 + (1 - x) ln(x))/(e^x ln(x)^2)`
            // is `(x e^(-x)/ln(x))'`.
            if ((answer = IndefiniteIntegralSolver.SolveByLogarithmTowerAnsatz(expr, x)) is { }) return answer;
            // And the same tower with the sine and cosine for the logarithm: a rational
            // function of x and of sin(x) and cos(x) together. `x^2/(x cos(x) - sin(x))^2` is
            // `((x sin(x) + cos(x))/(x cos(x) - sin(x)))'`.
            if ((answer = IndefiniteIntegralSolver.SolveByTrigonometricTowerAnsatz(expr, x)) is { }) return answer;
            // Powers of polynomials that are multiples of powers of one linear, as one power of it,
            // the quotient constant in front. Late, so that a rule answering the powers as written
            // goes first: asked before the rules for two linears, it wrote `((a + b x)^3)^(1/3)` in
            // 111 characters where they write 25.
            if ((answer = IndefiniteIntegralSolver.SolvePowersOfOneLinearAsOnePower(expr, x, integrateByParts)) is { }) return answer;
            // And beside a polynomial too, where everything before has declined: `x ln(e (f (a + b x)^p (c + d x)^q)^r)`.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionTimesALogarithmOfPowersOfLinears(expr, x, integrateByParts, besideAPolynomialToo: true)) is { }) return answer;
            // A product of powers of a sine and a cosine beside something that is no polynomial,
            // linearised, where everything answering it as written has declined: `sin(u)^3 cos(u)^6/(a + b u)`.
            if ((answer = IndefiniteIntegralSolver.SolveAProductOfPowersOfASineAndACosineByLinearising(expr, x)) is { }) return answer;
            // Last of the rewrites, because it is the only one that fires on an integrand nothing
            // is wrong with -- it clears a parameter rather than a shape -- so everything that
            // can answer the problem as written gets to try first.
            if ((answer = IndefiniteIntegralSolver.SolveByScalingTheVariable(expr, x, integrateByParts)) is { }) return answer;
            // And a linear over the root of a quartic whose symbols are a scale of x, where that
            // takes them out from under the root, which the simplifier does not: the logarithmic
            // ansatz answers the numeric quartic that is left.
            if ((answer = IndefiniteIntegralSolver.SolveALinearOverTheRootOfAQuarticWithItsSymbolsScaledOut(expr, x, integrateByParts)) is { }) return answer;
            // After every rule that can answer a power in its own terms, because expanding one
            // throws away whatever structure it had: (1 + x^2)^2 is answered as a power and only
            // wants writing out if that fails.
            if ((answer = IndefiniteIntegralSolver.SolveByExpandingAPower(expr, x, integrateByParts)) is { }) return answer;
            // And a product of such powers and sums, written out for the same reason and as late.
            if ((answer = IndefiniteIntegralSolver.SolveByExpandingAProductOfSums(expr, x, integrateByParts)) is { }) return answer;
            // One block quadratic in a power of x, split at its roots, which are complex where its
            // discriminant is negative: as late, so that a rule answering the block whole goes first.
            if ((answer = IndefiniteIntegralSolver.SolveByOneBlockInAPowerOfXAtItsRoots(expr, x, integrateByParts)) is { }) return answer;
            // A rational function with symbols in it beside a half-odd power of a quadratic, its polynomial
            // part divided out and the rest split over the factors below the bar first.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionBesideAHalfOddPowerOfAQuadraticSplitFirst(expr, x, integrateByParts)) is { }) return answer;
            // A power of x that is not whole beside a polynomial in x^n over a whole power below -1 of a
            // binomial in x^n, each term reduced to the first power: `1/(x^(3/2) (a + c x^4)^2)`.
            if ((answer = IndefiniteIntegralSolver.SolveAFractionalPowerOfXBesideABinomialToAWholePowerBelowMinusOne(expr, x, integrateByParts)) is { }) return answer;
            // And beside a trinomial in x^n: `1/(x^(3/2) (a + b x^2 + c x^4)^2)`.
            if ((answer = IndefiniteIntegralSolver.SolveAFractionalPowerOfXBesideATrinomialToAWholePowerBelowMinusOne(expr, x, integrateByParts)) is { }) return answer;
            // A sum whose terms share a power that is not whole of one polynomial, as that power times
            // the rest: `(1 - x^6)^(2/3) + (1 - x^6)^(2/3)/x^6`, whose terms apart are not elementary.
            if ((answer = IndefiniteIntegralSolver.SolveASumOfTermsSharingAPowerOfAPolynomialAsOneProduct(expr, x, integrateByParts)) is { }) return answer;
            // A rational function over the root of a palindromic quartic, under u = x + 1/x, the root of
            // the quartic over x standing for the root of the quadratic in u.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionOverTheRootOfAPalindromicQuarticUnderXPlusItsReciprocal(expr, x, integrateByParts)) is { }) return answer;
            // A root of a product with a root in one of its factors, written out under the root.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingOutAProductUnderANestedRoot(expr, x, integrateByParts)) is { }) return answer;
            // A rational function with symbols in it beside a root of a linear, split into partial
            // fractions first, each term the question of one factor beside the root.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionBesideARootOfALinearSplitFirst(expr, x, integrateByParts)) is { }) return answer;
            // A half-odd power of a constant over a polynomial of either sign, written apart with
            // its sign in front. After the substitutions, which answer some of these without it.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAHalfOddPowerOfAReciprocalWithItsSign(expr, x, integrateByParts)) is { }) return answer;
            // A power of x beside a whole power below -1 of a binomial with a symbol in it, by the
            // reduction that raises the power to -1: `1/(x^2 (a + b x^3)^5)`, which the partial
            // fractions declined past the first power.
            if ((answer = IndefiniteIntegralSolver.SolveABinomialToAWholePowerBelowMinusOneByTheRecurrence(expr, x, integrateByParts)) is { }) return answer;
            // A rational function beside a half-odd power of an even quartic P, as a rational
            // function of x/sqrt(P) where it is one: Rubi's pseudo-elliptic
            // `(a - c x^4)/((a d + a e x^2 + c d x^4) sqrt(a + b x^2 + c x^4))`. Late, since it fires
            // on nothing a rule reading the root as written answers.
            if ((answer = IndefiniteIntegralSolver.SolveByTheVariableOverTheRootOfAnEvenQuartic(expr, x, integrateByParts)) is { }) return answer;
            // A factor `(c x)^t` as `x^t`, `(c x)^t x^(-t)` in front, constant on each interval.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAPowerOfAMultipleOfXAsAPowerOfX(expr, x, integrateByParts)) is { }) return answer;
            // Two square roots as one, up to a factor whose square is a constant, in front:
            // `sqrt(b - a/x^2)/sqrt(a - b x^2)` is that factor over x.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingTwoRootsAsOneUpToAConstantFactor(expr, x, integrateByParts)) is { }) return answer;
            // Roots that are a constant times a power of the variable, though written with it, taken
            // out as that constant: `sin(x) sqrt(b - a/x^2)/sqrt(a - b x^2)` is K sin(x)/x. As late,
            // since it fires only where everything reading the roots as written has declined.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingOutRootsConstantUpToAPowerOfTheVariable(expr, x)) is { }) return answer;
            // The sign of a real-valued factor is constant between its zeros, and goes in
            // front of the antiderivative of the rest. After every rule that reads the sign
            // where it stands: `cos(x) sgn(sin(x))` is `|sin(x)|` by the substitution, and
            // `sgn(sin(x)) sin(x)` with the sign taken out first.
            if ((answer = IndefiniteIntegralSolver.SolveByTakingASignOut(expr, x, integrateByParts)) is { }) return answer;
            // An inverse hyperbolic function of `a x` over a half-odd power of an even quadratic, by
            // parts with the logarithm's derivative read off whole: the search's own parts split the
            // remainder into terms harder than it, and past `(c + d x^2)^(7/2)` ran out of time.
            if ((answer = IndefiniteIntegralSolver.SolveByPartsAgainstAnInverseHyperbolicOverAHalfOddPowerOfAQuadratic(expr, x, integrateByParts)) is { }) return answer;
            if (integrateByParts && (answer = IndefiniteIntegralSolver.SolveIntegratingByParts(expr, x)) is { }) return answer;
            // A hyperbolic integrand that is not rational in its exponential, asked as a trigonometric
            // one: last, since the question in s can take long where a rule above answers in x at once.
            if ((answer = IndefiniteIntegralSolver.SolveAHyperbolicIntegrandAsATrigonometricOne(expr, x, integrateByParts, rationalToo: false)) is { }) return answer;
            // A polynomial over a polynomial beside a power, divided, the part over the denominator
            // asked without the division's condition that the power is not zero: last, where nothing
            // has answered it with the condition, `x^2/((1 + x^2) (a + b x + c x^2)^(3/2))`.
            if ((answer = IndefiniteIntegralSolver.SolveByDividingWithoutTheConditionsOfTheDenominator(expr, x, integrateByParts)) is { }) return answer;
            // A rational function of x and ln(x) over distinct linears in the logarithm, by partial
            // fractions in it, where nothing has answered it whole: `(2 L^2 - L - x^2)/(L^3 - x^2 L)`.
            if ((answer = IndefiniteIntegralSolver.SolveARationalFunctionOfTheLogarithmByPartialFractionsInIt(expr, x, integrateByParts)) is { }) return answer;
            // A power of x below -1 beside a root of a binomial and a rational function of its
            // power, the pole at zero taken out by the reduction raising the power of x. Last:
            // the rules above answer the shapes they share with it in other spellings, and the
            // cube-root ansatz stops at the ninth degree of `1/(x^3 (1 - x^3)^(2/3) (1 + x^3))`.
            if ((answer = IndefiniteIntegralSolver.SolveANegativePowerOfXBesideARootOfABinomialByRaisingThePowerOfX(expr, x, integrateByParts)) is { }) return answer;
            // And a product of powers that is the derivative of one with symbolic exponents, its
            // constant read at a point where the quotient of the brackets does not simplify free of x.
            if ((answer = IndefiniteIntegralSolver.SolveAsTheDerivativeOfAProductOfPowersReadAtAPoint(expr, x, integrateByParts)) is { }) return answer;
            // A power of a logarithm beside a linear in another as two powers of the first, after the product of powers read
            // as a derivative: p x^m ln(x)^n ((m + 1) ln(x) + n + 1) is p x^(m + 1) ln(x)^(n + 1) there, and a sum of gamma
            // functions here. https://github.com/asc-community/AngouriMath/issues/2075
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfALogarithmBesideALinearInALogarithm(expr, x, integrateByParts)) is { }) return answer;
            // An arcoth of a linear as its artanh plus a constant, last of all, so that every arcoth
            // answered as written keeps that answer: `acoth(x)^2/(1 - x^2)^2` is
            // `(atanh(x) + K)^2/(1 - x^2)^2` with `K = acoth(x) - atanh(x)`, constant where it is
            // continuous, which the substitution under the hyperbolic tangent answers.
            if ((answer = IndefiniteIntegralSolver.SolveByWritingAnArcothAsAnArtanhPlusAConstant(expr, x, integrateByParts)) is { }) return answer;
            // And an inverse sine of a sine of a linear, which is linear on each interval its cosine keeps
            // a sign on. Last, so that every one answered as written keeps that answer: parts answers a
            // polynomial beside it.
            if ((answer = IndefiniteIntegralSolver.SolveByNamingAnInverseSineOfASineLinearOnEachInterval(expr, x, integrateByParts)) is { }) return answer;
            // And half-odd powers of a hyperbolic sine beside an exponential as the derivative of the same kind,
            // last: each term alone is not elementary, and the split declined them.
            if ((answer = IndefiniteIntegralSolver.SolveHalfOddPowersOfAHyperbolicSineBesideAnExponentialAsADerivative(expr, x)) is { }) return answer;
            // And a power that is not whole of a function of one exponential beside x, by an ansatz in that
            // power times a rational function of x and the exponential, last: by parts and the split leave
            // terms that are not elementary apart.
            if ((answer = IndefiniteIntegralSolver.SolveAPowerOfAFunctionOfAnExponentialBesideXByAnAnsatz(expr, x)) is { }) return answer;
            // Last, a gamma function at a whole or half-whole order, which the routes above answer as an elementary
            // function, an exponential integral or an error function where they can: by parts reaches
            // (c + d x)^(-1 - 3 n) F^(a + b (c + d x)^n) and not -1 - 4 n. https://github.com/asc-community/AngouriMath/issues/2075
            if ((answer = IntegralPatterns.APowerBesideAnExponentialOfAPowerAtAnyOrder(expr, x)) is { }) return answer;
            return null;
        }
        /// <summary>
        /// The integral of a function of one variable along the segment from <paramref name="from"/> to
        /// <paramref name="to"/>, by the five-point Gauss–Legendre rule on each of
        /// <paramref name="panels"/> equal panels, in double precision. See
        /// <see cref="Entity.DefiniteIntegral(Entity.Variable, EDecimal, EDecimal, int)"/>.
        /// </summary>
        /// <remarks>
        /// It was the mean of <c>panels + 1</c> equally weighted samples, the endpoints among them: a first-order
        /// rule, whose error on <c>x^2</c> over <c>[0, 1]</c> halved with each doubling, 1.67e-4 at 1000 steps,
        /// and printed to a hundred digits. And a convergent integral with a singular endpoint had no value:
        /// <c>sin(x)/x</c> and <c>ln(x)</c> over <c>[0, 1]</c> were NaN. Gauss–Legendre never evaluates an
        /// endpoint, and the five-point rule is exact on each panel for a polynomial of degree nine. It is run on
        /// the panels, twice as many and four times as many: where the differences do not shrink, the integral
        /// diverges at a bound and is NaN, and otherwise the rest of their geometric series is added and is the
        /// error, and the value is rounded to its place, fifteen digits at most. Differences no larger than the
        /// rounding of the evaluations and of the nodes are not the rule's, and are neither NaN nor added. A singularity inside the
        /// segment is not seen, and a symmetric divergent one, as in 1/x over [-1, 1], comes to its principal
        /// value.
        /// https://github.com/asc-community/AngouriMath/issues/1675
        /// </remarks>
        /// <param name="expr">Expression to integrate</param>
        /// <param name="x">Variable to integrate over</param>
        /// <param name="from">The complex lower bound for integrating</param>
        /// <param name="to">The complex upper bound for integrating</param>
        /// <param name="panels">How many panels the segment is cut into, five evaluations each</param>
        internal static Complex IntegrateNumerically(Entity expr, Entity.Variable x, Complex from, Complex to, int panels = 100)
        {
            var function = expr.Compile(x);
            var start = from.ToNumerics();
            var length = to.ToNumerics() - start;
            panels = System.Math.Max(1, panels);
            // The integral on so many panels, the integral of the modulus, which the rounding is measured against: an
            // integral that comes to zero, x^3 over [-1, 1], is a sum of terms that do not; and the variation of the
            // integrand along the nodes, which a node rounded to the place of the largest bound moves it by.
            (System.Numerics.Complex Value, double OfTheModulus, double Variation) OnPanels(int count)
            {
                double real = 0, realLost = 0, imaginary = 0, imaginaryLost = 0;
                var ofTheModulus = 0.0;
                var variation = 0.0;
                System.Numerics.Complex? previous = null;
                for (var i = 0; i < count; i++)
                {
                    var centre = start + length * ((i + 0.5) / count);
                    foreach (var k in GaussLegendreNodesInOrder)
                    {
                        var sample = function.Substitute(centre + length * (GaussLegendreNodes[k] / (2.0 * count)));
                        var term = GaussLegendreWeights[k] * sample;
                        Accumulate(ref real, ref realLost, term.Real);
                        Accumulate(ref imaginary, ref imaginaryLost, term.Imaginary);
                        ofTheModulus += System.Numerics.Complex.Abs(term);
                        if (previous is { } before)
                            variation += System.Numerics.Complex.Abs(sample - before);
                        previous = sample;
                    }
                }
                var sum = new System.Numerics.Complex(
                    !double.IsNaN(real) && !double.IsInfinity(real) ? real + realLost : real,
                    !double.IsNaN(imaginary) && !double.IsInfinity(imaginary) ? imaginary + imaginaryLost : imaginary);
                var width = System.Numerics.Complex.Abs(length) / (2.0 * count);
                return (sum * length / (2.0 * count), ofTheModulus * width, variation);
            }
            // On the panels, twice as many and four times as many. Never evaluating a bound, the rule gives a
            // divergent integral a finite value: 1/x over [0, 1] came to about 10. Where it converges the
            // differences between the three shrink, by r = 2^-(1 - p) for an endpoint singularity like x^-p,
            // p < 1; for 1/x they stay at ln(2), and they grow for anything worse. So differences that do not
            // shrink, above the rounding, are NaN; and where they shrink, the rest of the geometric series,
            // d r/(1 - r) for the last difference d, is both the correction and the error: for x^-0.9 the last
            // difference is a fourteenth of the error, and the value without it was 7 where it is 10.
            var (coarse, _, _) = OnPanels(panels);
            var (middle, _, _) = OnPanels(2 * panels);
            var (fine, ofTheModulus, variation) = OnPanels(4 * panels);
            if (double.IsNaN(fine.Real) || double.IsNaN(fine.Imaginary) || double.IsInfinity(fine.Real) || double.IsInfinity(fine.Imaginary))
                return fine.ToNumber();
            // What the three may differ by where the rule has converged: the rounding of the evaluations, a few units
            // in the fifteenth digit of the modulus, the sums being compensated; and a node, rounded to the place of the
            // larger bound, moving the integrand by its slope times that much, which over the segment comes to at most
            // the variation times it, 7e-12 for sin(50 x) over [1000, 1001]. Differences below it are not the rule's,
            // and are neither a divergence nor a tail; the value keeps the digits the three agree on.
            // https://github.com/asc-community/AngouriMath/issues/2822
            var ofTheSums = 1e-14 * System.Math.Max(ofTheModulus, System.Numerics.Complex.Abs(fine));
            var largerBound = System.Math.Max(System.Numerics.Complex.Abs(start), System.Numerics.Complex.Abs(start + length));
            var rounding = ofTheSums + SpacingOfDoublesAtOne * largerBound * variation;
            if (rounding == 0)
                return Integer.Zero;
            var first = System.Numerics.Complex.Abs(middle - coarse);
            var last = System.Numerics.Complex.Abs(fine - middle);
            if (last > rounding && last >= 0.99 * first)
                return Real.NaN;
            var value = fine;
            var error = System.Math.Max(last, ofTheSums);
            if (last > rounding && first > rounding)
            {
                var ratio = last / first;
                var tail = (fine - middle) * (ratio / (1 - ratio));
                value = fine + tail;
                error = System.Math.Max(System.Numerics.Complex.Abs(tail), ofTheSums);
            }
            // Then rounded to the place of that error, and to no more digits than a double holds: the value
            // was the double's exact binary expansion, fifty digits of which most were not known.
            var magnitude = System.Numerics.Complex.Abs(value);
            var quantum = (int)System.Math.Floor(System.Math.Log10(error));
            if (magnitude > 0)
                quantum = System.Math.Max(quantum, (int)System.Math.Floor(System.Math.Log10(magnitude)) - MostDigitsOfADouble + 1);
            // A part that rounds to zero is zero, which prints as 0 and not as -0E-15; and a value with no
            // imaginary part is real.
            EDecimal Rounded(double part)
                => EDecimal.FromDouble(part).Quantize(quantum, ERounding.HalfEven) is var rounded && rounded.IsZero ? EDecimal.Zero : rounded;
            var (realPart, imaginaryPart) = (Rounded(value.Real), Rounded(value.Imaginary));
            using var _ = MathS.Settings.DowncastingEnabled.Set(false);
            return imaginaryPart.IsZero ? Real.Create(realPart) : Complex.Create(realPart, imaginaryPart);
        }

        private const int MostDigitsOfADouble = 15;
        /// <summary>2^-52, the distance from 1 to the next double.</summary>
        private const double SpacingOfDoublesAtOne = 2.220446049250313e-16;

        // Neumaier's compensated sum: what each addition rounds away is kept, and added once at the end. Summed as
        // they came, two thousand terms of a constant were off by 2e-14 of it, above what the panel counts are
        // compared against. https://github.com/asc-community/AngouriMath/issues/2822
        private static void Accumulate(ref double sum, ref double lost, double term)
        {
            var next = sum + term;
            lost += System.Math.Abs(sum) >= System.Math.Abs(term) ? sum - next + term : term - next + sum;
            sum = next;
        }

        // The five-point Gauss–Legendre rule on [-1, 1]: the roots of the fifth Legendre polynomial,
        // 0 and ±sqrt(5 ∓ 2 sqrt(10/7))/3, and their weights.
        [ConstantField]
        private static readonly double[] GaussLegendreNodes =
            { 0.0, -0.5384693101056831, 0.5384693101056831, -0.9061798459386640, 0.9061798459386640 };
        [ConstantField]
        private static readonly double[] GaussLegendreWeights =
            { 0.5688888888888889, 0.4786286704993665, 0.4786286704993665, 0.2369268850561891, 0.2369268850561891 };
        // The nodes from left to right, for the variation of the integrand between neighbours.
        [ConstantField]
        private static readonly int[] GaussLegendreNodesInOrder = { 3, 1, 0, 2, 4 };
    }
}
