//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath
{
    using AngouriMath.Core.Exceptions;
    using AngouriMath.Core.Multithreading;
    using Core;
    using System.Collections.Generic;
    using System.Linq;
    using static Functions.Algebra.LimitFunctional;
    partial record Entity
    {
        /// <summary>
        /// The infinity in the direction of <paramref name="direction"/>, a number not 0 or an infinity, where that
        /// direction is on an axis, the four the library writes; otherwise <see langword="null"/>.
        /// https://github.com/asc-community/AngouriMath/issues/2708
        /// </summary>
        internal static Entity? AxisInfinity(Entity direction)
        {
            if (direction is not Complex { IsNaN: false } value || value.IsFinite && value.IsZero)
                return null;
            if (value.ImaginaryPart.IsZero)
                return value.RealPart.IsNegative ? Real.NegativeInfinity : Real.PositiveInfinity;
            if (value.RealPart.IsZero)
                return Complex.Create(Integer.Zero, value.ImaginaryPart.IsNegative ? Real.NegativeInfinity : Real.PositiveInfinity);
            return null;
        }

        /// <summary>
        /// The number of quarter turns, 0 to 3, from +oo to one of the four infinities <see cref="AxisInfinity"/> writes,
        /// or <see langword="null"/> for anything else.
        /// </summary>
        private static long? QuarterTurnsOf(Entity? limit)
            => limit?.Evaled switch
            {
                var infinity when infinity == Real.PositiveInfinity => 0,
                var infinity when infinity == Real.NegativeInfinity => 2,
                Complex { IsFinite: false, IsNaN: false } infinity when AxisInfinity(infinity) is Complex axis && axis.RealPart.IsZero
                    => axis.ImaginaryPart.IsNegative ? 3 : 1,
                _ => null
            };

        /// <summary>The infinity <paramref name="turns"/> quarter turns from +oo.</summary>
        private static Entity QuarterTurn(long turns)
            => (((turns % 4) + 4) % 4) switch
            {
                0 => Real.PositiveInfinity,
                1 => Complex.Create(Integer.Zero, Real.PositiveInfinity),
                2 => Real.NegativeInfinity,
                _ => Complex.Create(Integer.Zero, Real.NegativeInfinity),
            };

        /// <summary>
        /// Whether <paramref name="expr"/> is real near <paramref name="dist"/> on each side approached, decided
        /// structurally: a power to an exponent that is not whole, and a logarithm, of a base and an argument real and
        /// positive there, by <see cref="SignNear"/>, a factorial of a real argument, and otherwise
        /// <see cref="Functions.TreeAnalyzer.IsRealValued"/> or <see cref="Functions.TreeAnalyzer.WhereRealValued"/>'s
        /// condition holding near the point. Not <see cref="IsRealOnBothSides"/>, which counts a constant that is not
        /// real as the same on each side, and so reads <c>i ln(x)</c> as real. Unlisted is not real, which costs
        /// coverage and never correctness. https://github.com/asc-community/AngouriMath/issues/2708
        /// </summary>
        internal static bool IsRealNear(Entity expr, Variable x, Entity dist, ApproachFrom side)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled is Real { IsNaN: false };
            if (Functions.TreeAnalyzer.IsRealValued(expr, x)
                || Functions.TreeAnalyzer.WhereRealValued(expr, x) is { } whereReal
                   && Sides(dist, side).All(oneSide => HoldsNear(whereReal, x, dist, oneSide) is true))
                return true;
            return expr switch
            {
                Variable => true,
                Sumf(var augend, var addend) => Near(augend) && Near(addend),
                Minusf(var minuend, var subtrahend) => Near(minuend) && Near(subtrahend),
                Mulf(var multiplier, var multiplicand) => Near(multiplier) && Near(multiplicand),
                Divf(var dividend, var divisor) => Near(dividend) && Near(divisor),
                Powf(var @base, Integer) => Near(@base),
                Powf(var @base, var exponent) => Near(@base) && Near(exponent) && Positive(@base),
                Logf(var @base, var antilogarithm) => Near(@base) && Near(antilogarithm) && Positive(@base) && Positive(antilogarithm),
                Factorialf(var argument) => Near(argument),
                Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arctanf or Arccotanf or Erff or Erfcf or Erfif
                    or Sif or Shif => Near(expr.DirectChildren[0]),
                Absf => true,
                _ => false
            };
            bool Near(Entity part) => IsRealNear(part, x, dist, side);
            bool Positive(Entity part)
                => !part.ContainsNode(x) ? part.Evaled is Real { IsPositive: true }
                   : Sides(dist, side).All(oneSide => SignNear(part, x, dist, oneSide) is 1);
        }

        partial record Number
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) => this;
        }

        partial record Variable
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side);
        }

        partial record Matrix
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                null; // TODO
        }

        partial record Sumf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return CancelledDifference(lim, x);
                var (augendLimit, addendLimit) = (Augend.ComputeLimitDivideEtImpera(x, dist, side), Addend.ComputeLimitDivideEtImpera(x, dist, side));
                if (AnInfinityBesideAConstant(Augend, augendLimit, Addend, addendLimit, x, dist, side) is { } infinite)
                    return infinite;
                if (AnInfinityOnEachAxis(Augend, augendLimit, Addend, addendLimit, subtracting: false, x, dist, side) is (true, var byRates))
                    return byRates;
                var (augend, addend) =
                    (augendLimit, addendLimit) switch
                    {
                        ({ } lim1, { } lim2) when IsDeterminate(New(lim1, lim2), x) => (lim1, lim2),
                        var (lim1, lim2) => (lim1 is { IsFinite: true } ? lim1 : Augend,
                                             lim2 is { IsFinite: true } ? lim2 : Addend)
                    };
                return ComputeLimitImpl(New(augend, addend), x, dist, side) is { } byParts
                    ? CancelledDifference(byParts, x)
                    : ByTheLimitsOfItsTerms(this, x, dist, side);
            }
        }

        partial record Minusf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return CancelledDifference(lim, x);
                var (minuendLimit, subtrahendLimit) = (Minuend.ComputeLimitDivideEtImpera(x, dist, side), Subtrahend.ComputeLimitDivideEtImpera(x, dist, side));
                if (AnInfinityBesideAConstant(Minuend, minuendLimit, -Subtrahend, subtrahendLimit switch
                    {
                        Real { IsFinite: false, IsNaN: false } infinity => (-infinity).Evaled,
                        Providedf(Real { IsFinite: false, IsNaN: false } infinity, var condition) => (-infinity).Evaled.Provided(condition),
                        _ => subtrahendLimit
                    }, x, dist, side) is { } infinite)
                    return infinite;
                if (AnInfinityOnEachAxis(Minuend, minuendLimit, Subtrahend, subtrahendLimit, subtracting: true, x, dist, side) is (true, var byRates))
                    return byRates;
                var (minuend, subtrahend) =
                    (minuendLimit, subtrahendLimit) switch
                    {
                        ({ } lim1, { } lim2) when IsDeterminate(New(lim1, lim2), x) => (lim1, lim2),
                        var (lim1, lim2) => (lim1 is { IsFinite: true } ? lim1 : Minuend,
                                             lim2 is { IsFinite: true } ? lim2 : Subtrahend)
                    };
                return ComputeLimitImpl(New(minuend, subtrahend), x, dist, side) is { } byParts
                    ? CancelledDifference(byParts, x)
                    : ByTheLimitsOfItsTerms(this, x, dist, side);
            }
        }

        /// <summary>
        /// The real infinity one term tends to, where the other tends to a constant that is not an infinity, or
        /// <see langword="null"/>. A symbol is a finite number, as it is everywhere else here (<c>+oo * a</c>), so
        /// <c>+oo - a</c> is +oo; evaluated, it is not a number, and the descent read it as undecided. tan(x) - a at
        /// pi/2 from the left was left unevaluated where tan(x) - 3 was +oo.
        /// https://github.com/asc-community/AngouriMath/issues/2656
        /// </summary>
        /// <remarks>
        /// A constant under a condition on the symbols, as x^c is 0 provided Re(c) > 0 at 0, leaves the sum under it too:
        /// 1/x - x^c is +oo there for c = 1 and -oo for c = -2. It is the condition that the infinite term outgrows it,
        /// Re(c) > -1, where the orders of both are known. Not where that term has the infinity's sign on the way in,
        /// which adds to it whatever it tends to. https://github.com/asc-community/AngouriMath/issues/3137
        /// </remarks>
        private static Entity? AnInfinityBesideAConstant(Entity firstTerm, Entity? first, Entity secondTerm, Entity? second,
            Variable x, Entity dist, ApproachFrom side)
        {
            static bool IsARealInfinity(Entity? e) => e is Real { IsFinite: false, IsNaN: false };
            // A constant as written and as evaluated: the descent can hand back 1 / 0, which holds no
            // infinity as written and is no number at all, and read as a constant beside -oo it
            // answered (cot(x) - 1/x) / (2x) at 0 from the right with -oo where it is -1/6.
            static bool IsAConstant(Entity? e, Variable x)
                => e is not null && !e.ContainsNode(x)
                   && !e.Nodes.Any(static node => node is Number { IsFinite: false } or Number { IsNaN: true } or Limitf)
                   && !e.Evaled.Nodes.Any(static node => node is Number { IsFinite: false } or Number { IsNaN: true });
            // An infinity under a condition on the symbols, beside a further constant, stays under it.
            if (first is Providedf(Real augend, var ofTheFirst) && IsARealInfinity(augend) && !ofTheFirst.ContainsNode(x) && IsAConstant(second, x))
                return Beside(augend, firstTerm, secondTerm, second!).Provided(ofTheFirst).InnerSimplified;
            if (second is Providedf(Real addend, var ofTheSecond) && IsARealInfinity(addend) && !ofTheSecond.ContainsNode(x) && IsAConstant(first, x))
                return Beside(addend, secondTerm, firstTerm, first!).Provided(ofTheSecond).InnerSimplified;
            if (IsARealInfinity(first) && IsAConstant(second, x)) return Beside((Real)first!, firstTerm, secondTerm, second!);
            if (IsARealInfinity(second) && IsAConstant(first, x)) return Beside((Real)second!, secondTerm, firstTerm, first!);
            return null;

            Entity Beside(Real infinity, Entity infinite, Entity term, Entity constant)
                => constant.Evaled is Providedf(_, var condition) && SignOf(term) != (infinity.IsNegative ? -1 : 1)
                    ? infinity.Provided(Functions.Algebra.LimitSolvers.WhereItIsOutgrown(term, infinite, x, dist, side) ?? condition) : infinity;

            // A power of a positive x is positive whatever its real exponent. A sum has a sign where its terms have the same one:
            // that of ln(x)^2 x^a - 3 ln(x) x^b at +oo depends on a and b.
            int? SignOf(Entity term)
            {
                if (Functions.Algebra.LimitSolvers.HoldsASymbolicPower(term, x)
                    && (dist == Real.PositiveInfinity || side is ApproachFrom.Right && dist.Evaled is Complex { IsZero: true }))
                    switch (term)
                    {
                        case Sumf or Minusf:
                            var ofTheTerms = Sumf.LinearChildren(term).Select(SignOf).Distinct().ToList();
                            return ofTheTerms.Count == 1 ? ofTheTerms[0] : null;
                        case Mulf or Divf:
                            return Mulf.LinearChildren(term).Select(SignOf).Aggregate((int?)1, static (left, right) => left * right);
                        case Powf(var @base, var exponent) when !exponent.ContainsNode(x) && (@base == x || SignOf(@base) == 1):
                            return 1;
                    }
                return SignOnEachSide(term, x, dist, side);
            }
        }

        /// <summary>
        /// The direction of an infinite limit that settles on one of the axes, as (real, imaginary) with one of them
        /// 1 or -1 and the other 0: an infinite real part beside a finite imaginary one, as <c>+oo + 3i</c>, or the
        /// other way round, as arcsin(x) at <c>+oo</c>, <c>pi/2 - +ooi</c>. <see langword="null"/> for anything else,
        /// including both parts infinite, which is no direction.
        /// https://github.com/asc-community/AngouriMath/issues/2707
        /// </summary>
        private static (int Real, int Imaginary)? AxisOfAnInfinity(Entity? limit)
        {
            if (limit is null || limit.Nodes.Any(static node => node is Limitf)
                || limit.Evaled is not Complex { IsNaN: false } value
                || value.RealPart.IsNaN || value.ImaginaryPart.IsNaN)
                return null;
            return (value.RealPart.IsFinite, value.ImaginaryPart.IsFinite) switch
            {
                (false, true) => (value.RealPart.IsNegative ? -1 : 1, 0),
                (true, false) => (0, value.ImaginaryPart.IsNegative ? -1 : 1),
                _ => null
            };
        }

        private static Entity TheInfinityAlong((int Real, int Imaginary) axis)
            => axis switch
            {
                (> 0, _) => Real.PositiveInfinity,
                (< 0, _) => Real.NegativeInfinity,
                (_, > 0) => Complex.Create(Integer.Zero, Real.PositiveInfinity),
                _ => Complex.Create(Integer.Zero, Real.NegativeInfinity)
            };

        [System.ThreadStatic] private static int ratesBeingCompared;

        /// <summary>
        /// How many limits the quotient of two terms may take to compare their rates. A quotient the machinery settles
        /// is settled within it: across the 394 sums of the sweep behind
        /// https://github.com/asc-community/AngouriMath/issues/2707, none settled without it and declined with it,
        /// while unbudgeted the quotient of arccos(1/x) and sqrt(-1/x) at 0 from the left took 4 s and more each way
        /// up, for a sum that was answered in 40 ms.
        /// </summary>
        private const int LimitsToCompareRates = 20;

        /// <summary>
        /// The limit of a sum or a difference of a term tending to a real infinity and one tending to an imaginary one,
        /// or <c>(false, null)</c> where the terms are not of that shape.
        /// </summary>
        /// <remarks>
        /// Which term dominates is a comparison of rates, and it is made by the limit of their quotient: where it is 0,
        /// the sum tends to the first term's infinity; where it is infinite, to the second's; where it is finite and not
        /// 0, the quotient is imaginary, the sum's direction is off the axes, and the library writes no infinity there,
        /// so the limit is declined, as for anything the quotient's limit does not settle. The arithmetic of the two
        /// infinities makes none of this comparison: <c>+oo + +ooi</c> was read as <c>+oo</c>, which answered
        /// i x + ln(x) at <c>+oo</c> with <c>+oo</c> where it is <c>+ooi</c>, and i x + x, whose direction is
        /// (1 + i) / sqrt(2), with <c>+oo</c> too; or it was left as the answer, as for e^x + sqrt(-x), which is
        /// <c>+oo</c>. https://github.com/asc-community/AngouriMath/issues/2707
        /// </remarks>
        private static (bool Asked, Entity? Limit) AnInfinityOnEachAxis(Entity first, Entity? firstLimit, Entity second, Entity? secondLimit,
            bool subtracting, Variable x, Entity dist, ApproachFrom side)
        {
            if (AxisOfAnInfinity(firstLimit) is not { } firstAxis || AxisOfAnInfinity(secondLimit) is not { } secondAxis
                || (firstAxis.Real == 0) == (secondAxis.Real == 0))
                return (false, null);
            if (subtracting)
                secondAxis = (-secondAxis.Real, -secondAxis.Imaginary);
            // The quotient's limit asks for the terms' limits again, which are remembered; a comparison nested in it
            // past this depth is declined rather than followed.
            if (ratesBeingCompared >= 2)
                return (true, null);
            ratesBeingCompared++;
            try
            {
                // Asked both ways up, since the machinery can settle one quotient and not its reciprocal:
                // (-x)^(1/4) / ln(x) at +oo is left unevaluated, and ln(x) / (-x)^(1/4) is 0.
                var order = OrderOfTheQuotient(second / first, x, dist, side) ?? -OrderOfTheQuotient(first / second, x, dist, side)
                    ?? (OfTheSameModulus(first, x, dist, side) is var firstModulus && OfTheSameModulus(second, x, dist, side) is var secondModulus
                        && (firstModulus is not null || secondModulus is not null)
                        ? OrderOfTheQuotient((secondModulus ?? second) / (firstModulus ?? first), x, dist, side)
                          ?? -OrderOfTheQuotient((firstModulus ?? first) / (secondModulus ?? second), x, dist, side)
                        : null)
                    ?? OrderOfTheLogarithms(MathS.Ln(second) / MathS.Ln(first), x, dist, side)
                    ?? -OrderOfTheLogarithms(MathS.Ln(first) / MathS.Ln(second), x, dist, side);
                return (true, order switch
                {
                    < 0 => TheInfinityAlong(firstAxis),
                    > 0 => TheInfinityAlong(secondAxis),
                    _ => null
                });
            }
            finally { ratesBeingCompared--; }

            // -1 where the quotient tends to 0, 1 where it tends to an infinity, 0 where to a finite number other than
            // 0, and null where its limit is not settled.
            static int? OrderOfTheQuotient(Entity quotient, Variable x, Entity dist, ApproachFrom side)
            {
                if (WithinABudget(LimitsToCompareRates, () => ComputeLimit(quotient, x, dist, side)) is not { } ratio || ratio.Nodes.Any(static node => node is Limitf)
                    || ratio.Evaled is not Complex { IsNaN: false } value || value.RealPart.IsNaN || value.ImaginaryPart.IsNaN)
                    return null;
                if (!value.RealPart.IsFinite || !value.ImaginaryPart.IsFinite)
                    return 1;
                return value.IsZero ? -1 : 0;
            }

            // The term with each inverse trigonometric factor of an argument growing without bound replaced by the
            // logarithm of the argument, or null where it has no such factor. arcsin(u) and arccos(u) have a real part in
            // [-pi/2, pi] and an imaginary part of modulus ln(2|u|) + o(1) as |u| grows, in any direction, and |ln(u)| is
            // ln|u| + o(1); arcsec(v) and arccsc(v) are those of 1/v. Only factors are replaced, through products,
            // quotients and real constant powers, so the modulus of the term changes by a factor tending to 1, and a
            // quotient of two terms tends to 0 or to an infinity exactly when the quotient of what replaces them does.
            // arcsin(e^x) / x^2 at +oo is left unevaluated either way up, and x / x^2 is 0.
            static Entity? OfTheSameModulus(Entity term, Variable x, Entity dist, ApproachFrom side)
            {
                switch (term)
                {
                    case Mulf(var multiplier, var multiplicand):
                        {
                            var (a, b) = (OfTheSameModulus(multiplier, x, dist, side), OfTheSameModulus(multiplicand, x, dist, side));
                            return a is null && b is null ? null : (a ?? multiplier) * (b ?? multiplicand);
                        }
                    case Divf(var dividend, var divisor):
                        {
                            var (a, b) = (OfTheSameModulus(dividend, x, dist, side), OfTheSameModulus(divisor, x, dist, side));
                            return a is null && b is null ? null : (a ?? dividend) / (b ?? divisor);
                        }
                    case Powf(var @base, var exponent) when !exponent.ContainsNode(x) && exponent.Evaled is Real:
                        return OfTheSameModulus(@base, x, dist, side) is { } baseModulus ? MathS.Pow(baseModulus, exponent) : null;
                    case Arcsinf(var argument): return OfAnUnboundedArgument(argument);
                    case Arccosf(var argument): return OfAnUnboundedArgument(argument);
                    case Arcsecantf(var argument): return OfAnUnboundedArgument(1 / argument);
                    case Arccosecantf(var argument): return OfAnUnboundedArgument(1 / argument);
                    default: return null;
                }

                Entity? OfAnUnboundedArgument(Entity argument)
                    => argument.ContainsNode(x)
                       && WithinABudget(LimitsToCompareRates, () => ComputeLimit(argument, x, dist, side)) is { } limit
                       && !limit.Nodes.Any(static node => node is Limitf)
                       && limit.Evaled is Complex { IsNaN: false } value && !value.RealPart.IsNaN && !value.ImaginaryPart.IsNaN
                       && (!value.RealPart.IsFinite || !value.ImaginaryPart.IsFinite)
                        ? MathS.Ln(argument)
                        : null;
            }

            // Where neither quotient settles, the quotient of the logarithms may: both terms grow in modulus and their
            // arguments stay within (-pi, pi], so ln(b) / ln(a) has the limit of ln|b| / ln|a|, and a limit c other than
            // 1 makes |b| / |a| = |a|^(c - 1 + o(1)), which tends to 0 below 1 and to +oo above it. arcsin(x) / x^x at
            // +oo is left unevaluated either way up, and ln(arcsin(x)) / ln(x^x) is 0.
            static int? OrderOfTheLogarithms(Entity quotient, Variable x, Entity dist, ApproachFrom side)
            {
                if (WithinABudget(LimitsToCompareRates, () => ComputeLimit(quotient, x, dist, side)) is not { } ratio || ratio.Nodes.Any(static node => node is Limitf)
                    || ratio.Evaled is not Complex { IsNaN: false } value || value.RealPart.IsNaN || !value.ImaginaryPart.IsZero)
                    return null;
                if (!value.RealPart.IsFinite)
                    return value.RealPart.IsNegative ? null : 1;
                return value.RealPart.Evaled is Real real && (real - 1).Evaled is Real { IsZero: false } offOne
                    ? offOne.IsNegative ? -1 : 1
                    : null;
            }
        }

        /// <summary>
        /// The limit of a product of two factors tending to infinities on the axes, not both real, or <c>(false, null)</c>
        /// otherwise. Its direction is the product of theirs, and the arithmetic of the two does not give it:
        /// arcsin(x) ln(x) at <c>+oo</c> is <c>(pi/2 - +ooi) * +oo</c>, which evaluates to <c>+oo - +ooi</c>, the
        /// finite real part of the first multiplied out to an infinity, and it was answered <c>+oo</c> where it is
        /// <c>-ooi</c>. https://github.com/asc-community/AngouriMath/issues/2707
        /// </summary>
        private static (bool Asked, Entity? Limit) AProductOfInfinitiesOnTheAxes(Entity? firstLimit, Entity? secondLimit)
        {
            if (AxisOfAnInfinity(firstLimit) is not { } a || AxisOfAnInfinity(secondLimit) is not { } b
                || a.Imaginary == 0 && b.Imaginary == 0)
                return (false, null);
            return (true, TheInfinityAlong((a.Real * b.Real - a.Imaginary * b.Imaginary, a.Real * b.Imaginary + a.Imaginary * b.Real)));
        }

        /// <summary>
        /// The limit of a sum or a difference with each term whose limit is finite replaced by that limit, the
        /// terms that are not left together as one sum, or <see langword="null"/> where no term has a finite
        /// limit or the rest is not settled.
        /// </summary>
        /// <remarks>
        /// The descent asks each half of a sum for its limit, and a sum is a binary tree, so which terms share a
        /// half is an accident of how it was written. <c>ln(x + 1) + (-1/2 ln(x^2 + 1) + arctan(x))</c> at
        /// <c>+oo</c> is <c>+oo</c> plus <c>-oo</c>, and the reading of a difference of infinities takes two terms,
        /// so it was not settled, where <c>(ln(x + 1) - 1/2 ln(x^2 + 1)) + arctan(x)</c> was <c>pi/2</c>. That was
        /// the antiderivative of <c>1/((x + 1)(x^2 + 1))</c>, so the integral over <c>[0, +oo)</c> was left
        /// unevaluated where it is <c>pi/4</c>. Replacing a term by its limit is exact: where one term tends to
        /// a finite <c>L</c>, the rest of the sum has a limit exactly when the whole does, and the two differ by
        /// <c>L</c>. Asked only after the halves have failed, so a sum they settle is answered as before.
        /// https://github.com/asc-community/AngouriMath/issues/2599
        /// </remarks>
        private static Entity? ByTheLimitsOfItsTerms(Entity sum, Variable x, Entity dist, ApproachFrom side)
        {
            var terms = Sumf.LinearChildren(sum);
            if (terms.Count <= 2)
                return null;
            Entity? diverging = null;
            Entity settled = Number.Integer.Zero;
            var replaced = false;
            foreach (var term in terms)
            {
                if (!term.ContainsNode(x))
                    settled += term;
                else if (term.ComputeLimitDivideEtImpera(x, dist, side) is { IsFinite: true } limit && !limit.ContainsNode(x))
                {
                    settled += limit;
                    replaced = true;
                }
                else
                    diverging = diverging is null ? term : diverging + term;
            }
            if (!replaced || diverging is null)
                return null;
            return ComputeLimit(diverging, x, dist, side) is { } rest
                ? ComputeLimitImpl(rest + settled, x, dist, side)
                : null;
        }

        partial record Mulf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (Functions.Algebra.LimitSolvers.SolveByTheOrdersOfTheFactors(this, x, dist, side, isFirst: true) is { } byOrders)
                    return byOrders;
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return lim;
                else
                {
                    var multiplierLimit = Multiplier.ComputeLimitDivideEtImpera(x, dist, side);
                    var multiplicandLimit = Multiplicand.ComputeLimitDivideEtImpera(x, dist, side);
                    if (AnInfinityTimesASign(Multiplier, Multiplicand, multiplicandLimit, dividing: false, x, dist, side) is { } byMultiplier)
                        return byMultiplier;
                    if (AnInfinityTimesASign(Multiplicand, Multiplier, multiplierLimit, dividing: false, x, dist, side) is { } byMultiplicand)
                        return byMultiplicand;
                    if (AProductOfInfinitiesOnTheAxes(multiplierLimit, multiplicandLimit) is (true, var byDirections))
                        return byDirections;
                    // 0 * oo from one side, with a quotient for one factor, is asked as that quotient
                    // with the other factor in its dividend, its whole limit once. Read as a product,
                    // nothing settles the form, and the rewriting solvers took x * (ln(x) / ln(2 + x)) at
                    // 0 from the right through l'Hopital's rule for longer than any caller waits, where
                    // (x ln(x)) / ln(2 + x) is 0 at once. One-sided only, and not while the sides of a
                    // two-sided limit are compared: two-sided, x * ln(x) / ln(2 + x) at 0 is NaN, its
                    // left side being complex, and regrouped there the same product written with
                    // brackets came back 0.
                    if (side is not ApproachFrom.BothSides && !IsComparingSides
                        && multiplierLimit is { } zeroOrInfinity1 && multiplicandLimit is { } zeroOrInfinity2
                        && IsZeroTimesAnInfinity(zeroOrInfinity1, zeroOrInfinity2)
                        && (Multiplicand, Multiplier) switch
                        {
                            (Divf(var dividend, var divisor), var other) => new Divf(other * dividend, divisor),
                            (var other, Divf(var dividend, var divisor)) => new Divf(dividend * other, divisor),
                            _ => null
                        } is { } regrouped
                        && AsTheWholeLimit(regrouped, x, dist, side) is { } overOneDivisor
                        && overOneDivisor.Evaled != MathS.NaN)
                        return overOneDivisor;
                    // So, with a sum or a difference for one factor, is the product taken term by term:
                    // l'Hopital's rule took x * (ln(-tanh(x)) + 1) at 0 from the left through four and a
                    // half seconds of nested limits, where x ln(-tanh(x)) + x is 0 at once.
                    if (side is not ApproachFrom.BothSides && !IsComparingSides
                        && multiplierLimit is { } zeroOrInfinity3 && multiplicandLimit is { } zeroOrInfinity4
                        && IsZeroTimesAnInfinity(zeroOrInfinity3, zeroOrInfinity4)
                        && (Multiplicand, Multiplier) switch
                        {
                            (Sumf(var augend, var addend), var other) => other * augend + other * addend,
                            (var other, Sumf(var augend, var addend)) => augend * other + addend * other,
                            (Minusf(var minuend, var subtrahend), var other) => other * minuend - other * subtrahend,
                            (var other, Minusf(var minuend, var subtrahend)) => minuend * other - subtrahend * other,
                            _ => null
                        } is { } distributed
                        && AsTheWholeLimit(distributed, x, dist, side) is { } termByTerm
                        && termByTerm.Evaled != MathS.NaN)
                        return termByTerm;
                    // So, with a power u^v for one factor whose exponent tends to a constant c other than 0, is the
                    // product read as (other * u^c) * u^(v - c), where u^(v - c) has a finite limit other than 0. That
                    // holds for the principal power, e^(v ln u) being e^(c ln u) e^((v - c) ln u). The exponent of
                    // (tan(x) + 1)^(x^(x - 1)) at 0 from the right is (tan(x) + 1 - 1) * x^(x - 1), and l'Hopital's rule
                    // differentiated x^(x - 1) for longer than any caller waits, where tan(x) / x tends to 1 and x^x to 1.
                    if (side is not ApproachFrom.BothSides && !IsComparingSides
                        && multiplierLimit is { } zeroOrInfinity7 && multiplicandLimit is { } zeroOrInfinity8
                        && IsZeroTimesAnInfinity(zeroOrInfinity7, zeroOrInfinity8)
                        && (ByTheExponentsLimit(Multiplicand, Multiplier, x, dist, side) ?? ByTheExponentsLimit(Multiplier, Multiplicand, x, dist, side))
                            is { } byTheExponentsLimit)
                        return byTheExponentsLimit;
                    var (mp, md) =
                        (multiplierLimit, multiplicandLimit) switch
                        {
                            ({ } lim1, { } lim2) when IsDeterminate(New(lim1, lim2), x) => (lim1, lim2),
                            ({ IsFinite: true } lim1, { IsFinite: true } lim2) => (lim1, lim2),
                            (_, { } l2) when !Multiplier.ContainsNode(x) => (Multiplier, l2),
                            ({ } l1, _) when !Multiplicand.ContainsNode(x) => (l1, Multiplicand),
                            ({ IsFinite: true } lim1, { } exp) => (lim1, exp),
                            ({ } bas, { IsFinite: true } lim2) => (bas, lim2),
                            _ => (Multiplier, Multiplicand)
                        };
                    var substituted = AsAFormWithNoValue(ComputeLimitImpl(New(mp, md), x, dist, side));
                    // Any other 0 * oo, read off the parts, is a form with no value, which says there is
                    // no limit where the descent only cannot tell. Its whole limit is asked once, as a
                    // quotient's is: x^pi ln(x) at 0 from the right is 0, and the whole limit says so,
                    // but the descent handed on 0 * (-oo), and x^pi ln(x) / 2 and sin(x^pi ln(x)) were
                    // left unevaluated. Under the gates above, and only a value is taken.
                    if ((substituted is null || substituted.Evaled == MathS.NaN)
                        && side is not ApproachFrom.BothSides && !IsComparingSides
                        && multiplierLimit is { } zeroOrInfinity5 && multiplicandLimit is { } zeroOrInfinity6
                        && IsZeroTimesAnInfinity(zeroOrInfinity5, zeroOrInfinity6)
                        && AsTheWholeLimit(this, x, dist, side) is { } asked && asked.Evaled is Number { IsNaN: false } value)
                        return asked.InnerSimplified is var folded && folded.Nodes.Any(static node => node is Number { IsFinite: false })
                            ? value : folded;
                    return substituted;
                }
            }
        }

        partial record Divf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                // Over a finite constant other than 0, the limit of the dividend over it. Asked as a whole quotient first,
                // the solvers rewrite it before the parts are read: arctan((6 tan(x/2) + 2)/(4 sqrt(2))) / (4 sqrt(2)) at
                // pi from the left took fourteen seconds where its dividend's limit takes half of one, and the integral of
                // 1/(3 + sin(x)) over [0, 2 pi], which asks it at the pole of tan(x/2), did not finish. A dividend whose
                // limit is undecided or undefined goes the long way as before. The dividend's limit is asked whole, a
                // smaller question than this one, so that a constant factor in it is taken out the same way.
                // https://github.com/asc-community/AngouriMath/issues/2648
                if (!Divisor.ContainsNode(x) && Divisor.Evaled is Number.Complex { IsZero: false } constant && Number.PartsAreFinite(constant)
                    && ComputeLimit(Dividend, x, dist, side) is { } overTheConstant
                    && !overTheConstant.ContainsNode(x) && overTheConstant.Evaled is Number.Complex { IsNaN: false })
                    return ComputeLimitImpl(New(overTheConstant, Divisor), x, dist, side);
                // Over a quotient, as a quotient of products: a / (b / c) is a c / b wherever it has a value. Read as written,
                // x^(-pi) / (ln(2) / ln(x)) at +oo is 0/0, and l'Hopital's rule makes each step of it another 0 * oo with a
                // higher power of ln(x), so it was left unevaluated where x^(-pi) ln(x) / ln(2) is 0 at once. Only a value is
                // taken from it. x ln(x) at 0 comes back as 0 * (-oo), which is no answer, and from both sides that was read
                // as NaN, where x / log(x, 2) read as written is 0. And only over a constant: x^x / (x / x) as a product is
                // x^x x / x, which took twenty times as long and answered from both sides of 0 where x^x itself is NaN.
                // A quotient of two square roots whose radicands are both negative on the way in is the
                // square root of the quotient: each root is i times a real one, and the two i cancel.
                // sqrt(cos(x)) / sqrt(pi/2 - x) at pi/2 from the right was left unevaluated where it is 1,
                // as it is from the left, where both radicands are positive and the descent reads it.
                // https://github.com/asc-community/AngouriMath/issues/2656
                if (Dividend is Powf(var above, Rational { ERational: var p }) && Divisor is Powf(var below, Rational { ERational: var q })
                    && p.Equals(PeterO.Numbers.ERational.Create(1, 2)) && q.Equals(p)
                    && above.ContainsNode(x) && below.ContainsNode(x)
                    && HoldsNear(above < 0 & below < 0, x, dist, side) is true
                    && ComputeLimit(MathS.Sqrt(above / below), x, dist, side) is { } asOneRoot
                    && asOneRoot.Evaled != MathS.NaN)
                    return asOneRoot;
                if (Divisor is Divf(var over, var under) && under.ContainsNode(x) && !over.ContainsNode(x)
                    && New(Dividend * under, over).ComputeLimitDivideEtImpera(x, dist, side) is { } asProducts
                    && !asProducts.ContainsNode(x) && asProducts.Evaled != MathS.NaN)
                    return asProducts;
                if (Functions.Algebra.LimitSolvers.SolveByTheOrdersOfTheFactors(this, x, dist, side, isFirst: true) is { } byOrders)
                    return byOrders;
                // A form with no value -- 0 * +oo / 0, which is what -x / (sqrt(1 - x^2) * arcsin(x)) at 0
                // from the right comes back as -- is the claim that there is no limit, and the parts may
                // say otherwise. It is kept for the end, where it was answered before, and the parts are
                // read first.
                if (AGrowingPowerOverItself(x, dist, side) is { } one)
                    return one;
                var whole = ComputeLimitImpl(this, x, dist, side);
                if (whole is { } lim && lim.Evaled != MathS.NaN)
                    return lim;
                else
                {

                    var dividendLimit = Dividend.ComputeLimitDivideEtImpera(x, dist, side);
                    var divisorLimit = Divisor.ComputeLimitDivideEtImpera(x, dist, side);
                    if (AnInfinityTimesASign(Dividend, Divisor, divisorLimit, dividing: true, x, dist, side) is { } byDividend)
                        return byDividend;
                    var (dividend, divisor) =
                        (dividendLimit, divisorLimit) switch
                        {
                            ({ } lim1, { } lim2) when IsDeterminate(New(lim1, lim2), x) => (lim1, lim2),
                            ({ } lim1, { } lim2) when lim1.InnerSimplified.IsFinite && lim2.InnerSimplified.IsFinite && lim2.InnerSimplified != 0 => (lim1, lim2),
                            ({ IsFinite: true } lim1, { IsFinite: true } lim2) => (lim1, lim2),
                            (_, { } l2) when !Dividend.ContainsNode(x) => (Dividend, l2),
                            ({ } l1, _) when !Divisor.ContainsNode(x) => (l1, Divisor),
                            ({ IsFinite: true } lim1, { } exp) => (lim1, exp),
                            ({ } bas, { IsFinite: true } lim2) => (bas, lim2),
                            _ => (Dividend, Divisor)
                        };
                    var substituted = AsAFormWithNoValue(ComputeLimitImpl(New(dividend, divisor), x, dist, side));
                    if (substituted is { } found && found.Evaled != MathS.NaN)
                        return found;
                    // Putting the two parts' limits in place of the parts loses the one thing
                    // that decides a quotient whose divisor vanishes: 1 / 0 says nothing about
                    // which side the divisor vanishes from, and so comes back NaN. Only where
                    // nothing above answered, and whatever it did answer is kept if this finds
                    // nothing better.
                    if (DivergesAtAVanishingDivisor(Dividend, Divisor, x, dist, side) is { } diverges)
                        return diverges;
                    // An indeterminate form, 0/0 or oo/oo, read off the parts is NaN, which says there
                    // is no limit, where the descent only cannot tell: sin(x)/x at 0 is 1, which the
                    // whole limit reaches through the first remarkable limit, and a function of it --
                    // (sin(x)/x)^2, exp(sin(x)/x), exp(ln(cos(x))/x^2) -- came out NaN, its argument
                    // asked only of the descent. The whole limit of the quotient is asked once, and
                    // only a value is taken, and as the number where the form it came back in holds the
                    // infinity it was taken at: -4/9 * 0 * (1 - (1 + (1/+oo)^2)^(1/3)), handed on as
                    // written, sent a definite integral astray. Folded, it is 0, and ln(2) * 2^(1/+oo) is
                    // ln(2), not its decimal. Where it has no
                    // value, what was answered is kept.
                    // Two infinite parts are not put in place of the parts above, so the substitution is not
                    // of the parts' limits, and the form is read off the parts' own limits instead:
                    // exp(ln(arcsin(x)) / ln(1/x)) at 0 from the right, whose exponent is -oo / +oo and
                    // tends to -1, was left unevaluated, and so were a sine of it and, after ten seconds, a
                    // hyperbolic sine.
                    if ((substituted?.Evaled == MathS.NaN && IsAnIndeterminateQuotient(dividend, divisor)
                            || (substituted is null || substituted.Evaled == MathS.NaN)
                               && dividendLimit is { } partLimit1 && divisorLimit is { } partLimit2
                               && IsAnIndeterminateQuotient(partLimit1, partLimit2))
                        && AsTheWholeLimit(this, x, dist, side) is { } asked && AsAValue(asked, x) is { } value)
                        return value;
                    return whole ?? substituted;
                }
            }
        }

        /// <summary>
        /// The limit of an infinity that does not depend on <paramref name="x"/> times, or over,
        /// <paramref name="other"/>: that infinity, with the sign of <paramref name="other"/> on the
        /// way in, wherever the sign does not change there; otherwise <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// An infinity is not a coefficient. Taken as one, the descent put the other part's limit in
        /// its place, and +oo * x at 0 from the right became +oo * 0, which folds to 0, while -oo / x
        /// at +oo became -oo / +oo and was answered 0 as well. At every point on the way in, though,
        /// +oo * x is +oo and -oo / x is -oo. This is how ln(0) / ln(x), the logarithm of 0 to the
        /// base x, was answered 0 at 0 from the right, where it is +oo all the way in.
        /// Only where the product or quotient of the two limits leaves the answer open: the
        /// other part tends to 0, or, for a quotient, to an infinity. Elsewhere the descent
        /// below already answers it.
        /// </remarks>
        private static Entity? AnInfinityTimesASign(Entity constant, Entity other, Entity? otherLimit, bool dividing,
            Variable x, Entity dist, ApproachFrom side)
        {
            if (constant.ContainsNode(x) || constant.Evaled is not Real { IsFinite: false, IsNaN: false } infinity)
                return null;
            if (otherLimit?.Evaled is not Real { IsNaN: false } limit)
                return null;
            if (!limit.IsZero && (!dividing || limit.IsFinite))
                return null;
            var sign = limit.IsZero
                ? ComputeLimit(MathS.Signum(other), x, dist, side)?.Evaled
                : limit.IsNegative ? Integer.MinusOne : Integer.One;
            return sign switch
            {
                Integer one when one == 1 => infinity,
                Integer minusOne when minusOne == -1 => infinity.IsNegative ? Real.PositiveInfinity : Real.NegativeInfinity,
                _ => null,
            };
        }

        /// <summary>Whether two parts' limits make a quotient 0/0 or oo/oo.</summary>
        private static bool IsAnIndeterminateQuotient(Entity dividend, Entity divisor)
            => (EvalAssumingContinuous(dividend), EvalAssumingContinuous(divisor)) switch
            {
                (Complex { IsZero: true }, Complex { IsZero: true }) => true,
                (Number { IsFinite: false, IsNaN: false }, Number { IsFinite: false, IsNaN: false }) => true,
                _ => false,
            };

        /// <summary>
        /// The limit of <c>power * other</c> read as <c>(other * u^c) * u^(v - c)</c>, for a power <c>u^v</c> whose exponent
        /// tends to a constant <c>c</c> other than 0 and where <c>u^(v - c)</c> tends to a finite real other than 0.
        /// </summary>
        private static Entity? ByTheExponentsLimit(Entity power, Entity other, Variable x, Entity dist, ApproachFrom side)
        {
            if (power is not Powf(var @base, var exponent) || !exponent.ContainsNode(x)
                || exponent.ComputeLimitDivideEtImpera(x, dist, side)?.Evaled is not Real { IsFinite: true, IsZero: false, IsNaN: false } constant
                || MathS.Pow(@base, (exponent - constant).InnerSimplified).ComputeLimitDivideEtImpera(x, dist, side)?.Evaled
                    is not Real { IsFinite: true, IsZero: false, IsNaN: false } rest
                || AsTheWholeLimit(other * MathS.Pow(@base, constant), x, dist, side)?.Evaled is not Number { IsNaN: false } head)
                return null;
            return (head * rest).Evaled;
        }

        /// <summary>
        /// The parts' limits put in place of the parts, as <c>0 * oo</c> where they hold 0 times what may be infinite. That
        /// evaluates to 0 where the form evaluates to NaN: handed on as it is, x^a / x at 0 from the right was
        /// 0^a * (+oo * a), which is 0 provided Re(a) > 0. https://github.com/asc-community/AngouriMath/issues/3061
        /// </summary>
        private static Entity? AsAFormWithNoValue(Entity? limits)
            => limits is { } && HoldsZeroTimesWhatMayBeInfinite(limits) ? new Mulf(Integer.Zero, Real.PositiveInfinity) : limits;

        /// <summary>Whether two factors' limits make a product 0 * oo.</summary>
        private static bool IsZeroTimesAnInfinity(Entity first, Entity second)
            => (first.Evaled, second.Evaled) switch
            {
                (Complex { IsZero: true }, Number { IsFinite: false, IsNaN: false }) => true,
                (Number { IsFinite: false, IsNaN: false }, Complex { IsZero: true }) => true,
                (Complex { IsZero: true }, not Number) => MayBeInfinite(second),
                (not Number, Complex { IsZero: true }) => MayBeInfinite(first),
                _ => false,
            };

        /// <summary>
        /// A limit asked whole for a quotient whose parts' limits make an indeterminate form, where it is a value:
        /// a number, an infinity among them, or a constant of the other symbols; <see langword="null"/> otherwise.
        /// </summary>
        /// <remarks>
        /// Taken only as a number, a limit with a symbol in it was found and passed over: sin(a x) / x at 0 is a, and
        /// (sin(a x) / x)^2 was read with the form 0 / 0 for its base, and was NaN.
        /// https://github.com/asc-community/AngouriMath/issues/3064
        /// </remarks>
        private static Entity? AsAValue(Entity asked, Variable x)
        {
            if (asked.Evaled is Number { IsNaN: false } value)
                return asked.InnerSimplified is var folded && folded.Nodes.Any(static node => node is Number { IsFinite: false })
                    ? value : folded;
            return !asked.ContainsNode(x) && asked.IsFinite && asked.Vars.Any()
                   && !asked.Nodes.Any(static node => node is Limitf) && !asked.Evaled.IsNaN
                ? asked.InnerSimplified : null;
        }

        /// <summary>The quotient whose whole limit is being asked from inside the descent, so that no other is asked inside it.</summary>
        [System.ThreadStatic] private static HashSet<Entity>? quotientsAskedWhole;

        private static Entity? AsTheWholeLimit(Entity quotient, Variable x, Entity dist, ApproachFrom side)
        {
            // One level: a whole limit asked from here descends again, and a retry inside it asked another, so that a
            // definite integral's antiderivative at its bounds -- 1/((1 + x^2)^(1/3) (9 + x^2)) across 0 -- went from four
            // seconds to past two minutes and was left unevaluated.
            // Nor under a caller's budget of limits, which every limit asked here spends: fifty asked on the side of a
            // definite integral's bounds left the bounds none, and the integral unevaluated.
            if (Functions.Algebra.LimitFunctional.UnderALimitBudget)
                return null;
            // Nor of the whole question, which the path that began the descent asks the rest of the
            // machinery of once the descent has nothing to say. Asked here as well, it descended
            // again and simplified the same expression twice: (1 - tanh(x)^2) * x * (1 + x^2) / tanh(x)
            // at 0 from the right spent nine seconds on each before l'Hopital's rule answered 1.
            if (Functions.Algebra.LimitFunctional.IsTheWholeQuestion(quotient))
                return null;
            quotientsAskedWhole ??= new();
            if (quotientsAskedWhole.Count > 0)
                return null;
            // The expression whose two sides a two-sided limit is comparing, asked whole from one side, is that side's
            // own question rather than one asked inside another, and does not use the one level up. Counted, it left
            // that side nothing to ask of its own regrouping: x^pi / log(x, 2) at 0 from the right reads as
            // x^pi * ln(x), asked whole, in a fifth of a second alone, and from inside the comparison it was refused
            // and the side spent ten seconds on other readings that did not answer.
            if (Functions.Algebra.LimitFunctional.IsTheComparedQuestion(quotient))
                return Functions.Algebra.LimitFunctional.ComputeLimit(quotient, x, dist, side);
            if (!quotientsAskedWhole.Add(quotient))
                return null;
            try { return Functions.Algebra.LimitFunctional.ComputeLimit(quotient, x, dist, side); }
            finally { quotientsAskedWhole.Remove(quotient); }
        }

        partial record Divf
        {
            /// <summary>
            /// (E + a) / (E + b), for a constant to a power E whose modulus grows and a and b with finite limits, is 1,
            /// whatever the argument of E does; otherwise <see langword="null"/>.
            /// </summary>
            /// <remarks>
            /// tanh(z), written as (e^(2z) - 1) / (e^(2z) + 1), tends to 1 wherever the real part of z grows, and the
            /// limit of e^(2z) itself is no answer where its argument keeps turning: tanh(ln(x)^4) at -oo took the routes
            /// after the descent, four tenths of a second where it had taken two hundredths. 1/E tends to 0 in either case,
            /// and that limit is read instead. https://github.com/asc-community/AngouriMath/issues/2708
            /// </remarks>
            private Entity? AGrowingPowerOverItself(Variable x, Entity dist, ApproachFrom side)
            {
                if (Dividend is not (Sumf or Minusf) || Divisor is not (Sumf or Minusf))
                    return null;
                var above = Sumf.LinearChildren(Dividend);
                var below = Sumf.LinearChildren(Divisor);
                foreach (var term in above)
                    if (term is Powf(var @base, var exponent) power && !@base.ContainsNode(x) && exponent.ContainsNode(x)
                        && below.Contains(power)
                        && MathS.Pow(@base, -exponent).ComputeLimitDivideEtImpera(x, dist, side)?.Evaled is Complex { IsZero: true }
                        && Rest(above, power).ComputeLimitDivideEtImpera(x, dist, side) is { IsFinite: true }
                        && Rest(below, power).ComputeLimitDivideEtImpera(x, dist, side) is { IsFinite: true })
                        return Integer.One;
                return null;

                static Entity Rest(IReadOnlyList<Entity> terms, Entity taken)
                {
                    Entity? rest = null;
                    var skipped = false;
                    foreach (var term in terms)
                        if (!skipped && term == taken)
                            skipped = true;
                        else
                            rest = rest is null ? term : rest + term;
                    return rest ?? Integer.Zero;
                }
            }
        }

        partial record Modf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (Dividend.ComputeLimitDivideEtImpera(x, dist, side) is not { } dividend
                    || Divisor.ComputeLimitDivideEtImpera(x, dist, side) is not { } divisor)
                    return null;
                var substituted = New(dividend, divisor);
                if (substituted.Evaled is not Number { IsFinite: true } value)
                    return null;
                // The remainder is continuous except where the dividend reaches a multiple of the
                // divisor, and there it jumps: x % 3 tends to 3 approaching 3
                // from the left and to 0 from the right. Which of the two a one-sided limit
                // takes depends on the direction the dividend crosses in, not only on what it
                // tends to, so the jumps are left unanswered rather than answered with the
                // value at the point -- that value is one of the two one-sided limits and not
                // the other, and is no two-sided limit at all.
                //
                // Zero is one of those points: the remainder has the sign of the divisor, so x % 3 just below 0 is just
                // below 3. Where the side is decided the remainder is no longer here (WithStepsOfTheirOwnPutIn).
                // https://github.com/asc-community/AngouriMath/issues/3162
                if (value == 0)
                    return null;
                return substituted;
            }
        }

        /// <summary>
        /// A part's limit with the destination folded out of it. A one-sided limit at a finite
        /// point moves the variable out to infinity, and the value read off there keeps the
        /// infinity in it: x^2 + x - 1 from the left at 0 is -1 - 1/+oo + 1/+oo^2, which is -1
        /// but is not finite to the check above, so sin(x^2 + x - 1) from the left at 0 was left
        /// unevaluated. Only for the trigonometric functions, which have no cut, and so are
        /// continuous at every finite argument short of a pole. A function with a cut is not:
        /// arctan and the logarithm decline there by their own reading, and folding their
        /// argument's limit would answer with the value on the cut.
        /// </summary>
        private static Entity? WithoutTheDestination(Entity? limit)
            => limit is { } found && found.Nodes.Any(node => node is Real { IsFinite: false })
               && found.InnerSimplified is var folded && !folded.Nodes.Any(node => node is Real { IsFinite: false })
                ? folded : limit;

        partial record Sinf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                : ComputeLimitImpl(New(
                    WithoutTheDestination(Argument.ComputeLimitDivideEtImpera(x, dist, side)) is { IsFinite: true } lim1 ? lim1 : Argument),
                    x, dist, side);
        }

        partial record Cosf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                : ComputeLimitImpl(New(
                    WithoutTheDestination(Argument.ComputeLimitDivideEtImpera(x, dist, side)) is { IsFinite: true } lim1 ? lim1 : Argument),
                    x, dist, side);
        }

        partial record Secantf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                : ComputeLimitImpl(New(
                    WithoutTheDestination(Argument.ComputeLimitDivideEtImpera(x, dist, side)) is { IsFinite: true } lim1 ? lim1 : Argument),
                    x, dist, side);
        }

        partial record Cosecantf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                : ComputeLimitImpl(New(
                    WithoutTheDestination(Argument.ComputeLimitDivideEtImpera(x, dist, side)) is { IsFinite: true } lim1 ? lim1 : Argument),
                    x, dist, side);
        }

        partial record Arcsecantf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                // Asked in front of the substitution, which for a diverging argument does answer
                // -- with arcsec(+oo), a right angle written as a function of an infinity rather
                // than as the right angle it is.
                var argumentLimit = Argument.ComputeLimitDivideEtImpera(x, dist, side);
                if (InverseTrigonometryAtInfinity(this, argumentLimit) is { } atInfinity)
                    return atInfinity;
                // Before the argument's limit is put in, which is the limit only from the side the function is
                // continuous on its cut from. https://github.com/asc-community/AngouriMath/issues/2709
                if (InverseTrigonometryOnTheCut(this, Argument, argumentLimit, x, dist, side) is (true, var onTheCut))
                    return onTheCut;
                return ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                    : ComputeLimitImpl(New(argumentLimit is { IsFinite: true } lim1 ? lim1 : Argument),
                        x, dist, side);
            }
        }

        partial record Arccosecantf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                // A diverging argument first, as for the arcsecant: substituting it leaves the
                // function of an infinity rather than the angle it tends to.
                var argumentLimit = Argument.ComputeLimitDivideEtImpera(x, dist, side);
                if (InverseTrigonometryAtInfinity(this, argumentLimit) is { } atInfinity)
                    return atInfinity;
                // Before the argument's limit is put in, which is the limit only from the side the function is
                // continuous on its cut from. https://github.com/asc-community/AngouriMath/issues/2709
                if (InverseTrigonometryOnTheCut(this, Argument, argumentLimit, x, dist, side) is (true, var onTheCut))
                    return onTheCut;
                return ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                    : ComputeLimitImpl(New(argumentLimit is { IsFinite: true } lim1 ? lim1 : Argument),
                        x, dist, side);
            }
        }

        partial record Tanf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                : ComputeLimitImpl(New(
                    WithoutTheDestination(Argument.ComputeLimitDivideEtImpera(x, dist, side)) is { IsFinite: true } lim1 ? lim1 : Argument),
                    x, dist, side);
        }

        partial record Cotanf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                : ComputeLimitImpl(New(
                    WithoutTheDestination(Argument.ComputeLimitDivideEtImpera(x, dist, side)) is { IsFinite: true } lim1 ? lim1 : Argument),
                    x, dist, side);
        }

        partial record Logf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnInfinity(ComputeLimitDivideEtImperaCore(x, dist, side));

            // The logarithm of an infinity in any direction is +oo, its modulus growing while its argument stays
            // bounded: ln(sqrt(x) / x) at 0 from the left, whose argument tends to -ooi, was answered ln(-ooi).
            // https://github.com/asc-community/AngouriMath/issues/2697
            private static Entity? OfAnInfinity(Entity? limit)
                => limit is Logf(var @base, var antilogarithm) && !@base.Vars.Any() && !antilogarithm.Vars.Any()
                   && @base.Evaled is Real { IsFinite: true, IsPositive: true } positiveBase && positiveBase != 1
                   && antilogarithm.Evaled is Complex { IsFinite: false, IsNaN: false }
                    ? positiveBase > 1 ? Real.PositiveInfinity : Real.NegativeInfinity
                    : limit;

            private Entity? ComputeLimitDivideEtImperaCore(Variable x, Entity dist, ApproachFrom side)
            {
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return lim;
                else
                {
                    var baseLimit = Base.ComputeLimitDivideEtImpera(x, dist, side);
                    var antilogarithmLimit = Antilogarithm.ComputeLimitDivideEtImpera(x, dist, side);
                    // The logarithm of a limit on the cut is the limit only from above or along the
                    // real line. https://github.com/asc-community/AngouriMath/issues/2266
                    if (ArrivesOnTheCutOffTheRealLine(Base, baseLimit, x, dist)
                        || ArrivesOnTheCutOffTheRealLine(Antilogarithm, antilogarithmLimit, x, dist))
                        return null;
                    var @base = baseLimit is { IsFinite: true } lim1 && lim1 != 0 ? lim1 : Base;
                    var power = antilogarithmLimit is { IsFinite: true } lim2 && lim2 != 0 ? lim2 : Antilogarithm;
                    MultithreadingFunctional.ExitIfCancelled();
                    return ComputeLimitImpl(New(@base, power), x, dist, side);
                }
            }
        }

        partial record Powf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => ComputeLimitDivideEtImperaCore(x, dist, side) is var limit
                   && !Base.ContainsNode(x) && Exponent.ContainsNode(x)
                   && limit is { Evaled: Complex { IsFinite: false, IsNaN: false } }
                    ? KeptAsWritten(limit, WhereThePhaseSettles(limit, x, dist, side))
                    : limit?.Evaled is Number and not Complex { IsNaN: true } ? limit : WhereTheModulusVanishes(x, dist, side) ?? limit;

            /// <summary>
            /// 0 for a positive constant to a power whose exponent's real part, times the base's logarithm, tends to -oo,
            /// whatever the imaginary part does; otherwise <see langword="null"/>.
            /// </summary>
            /// <remarks>
            /// The modulus of <c>b^g</c> is <c>e^(Re(g) ln b)</c>. An exponent tending to infinity off the axes, as
            /// <c>-(1 + i) x</c> at <c>+oo</c>, has no limit the library writes, so its parts gave <c>e^(-oo - ooi)</c>, NaN, and
            /// <c>exp(-(1 + i) x)</c> was left unevaluated where it is 0; and with it the reading of
            /// <c>tanh((1 + i) x)</c> as 1, which asks whether <c>e^(-2 (1 + i) x)</c> vanishes.
            /// https://github.com/asc-community/AngouriMath/issues/2708
            /// </remarks>
            private Entity? WhereTheModulusVanishes(Variable x, Entity dist, ApproachFrom side)
            {
                if (Base.ContainsNode(x) || !Exponent.ContainsNode(x) || Base.Evaled is not Real { IsPositive: true, IsFinite: true }
                    || RealPart(Exponent) is not { } real
                    || (real * MathS.Ln(Base)).ComputeLimitDivideEtImpera(x, dist, side)?.Evaled != Real.NegativeInfinity)
                    return null;
                return Integer.Zero;

                // The real part of an expression by its structure: a sum by its addends, a product of a constant and a
                // part real near the point by the constant's real part.
                Entity? RealPart(Entity part)
                {
                    if (!part.ContainsNode(x))
                        return part.Evaled is Complex { IsFinite: true } constant ? constant.RealPart : null;
                    if (IsRealNear(part, x, dist, side))
                        return part;
                    return part switch
                    {
                        Sumf(var augend, var addend) => RealPart(augend) is { } a && RealPart(addend) is { } b ? a + b : null,
                        Minusf(var minuend, var subtrahend) => RealPart(minuend) is { } a && RealPart(subtrahend) is { } b ? a - b : null,
                        Mulf(var left, var right) when !left.ContainsNode(x) => Scaled(left, right),
                        Mulf(var left, var right) when !right.ContainsNode(x) => Scaled(right, left),
                        _ => null
                    };
                }
                // A real constant times the real part of the rest, or a constant times a part real near the point.
                Entity? Scaled(Entity constant, Entity rest)
                    => constant.Evaled is Real { IsFinite: true } real ? RealPart(rest) is { } r ? real * r : null
                       : IsRealNear(rest, x, dist, side) && constant.Evaled is Complex { IsFinite: true } c ? c.RealPart * rest
                       : null;
            }

            /// <summary>
            /// The limit of 0 to a power that moves, read off the sign of the exponent: 0 where it is positive on each
            /// side approached, NaN where it is negative on each, and declined otherwise. Settled is false where the
            /// power is not 0 to a moving exponent.
            /// </summary>
            /// <remarks>
            /// 0^g is 0 where Re(g) &gt; 0 and has no value where Re(g) &lt; 0, so near the point it is 0 or nothing, and
            /// the exponent's limit says neither: 0^(-1/x) at +oo was read as 0^0 and answered 1, and 0^(-x) through the
            /// simplified 0 provided Re(x) &lt; 0 with its condition dropped, 0. A real exponent is read by its sign, and
            /// one that is not real by its real part, where <see cref="Functions.Algebra.LimitFunctional.HoldsNearReadingParts"/>
            /// settles whether that is positive. Two sides that disagree are one side with no value, which
            /// <see cref="Functions.Algebra.LimitFunctional.HasAValueOnOneSideOnly"/> leaves undecided too.
            /// https://github.com/asc-community/AngouriMath/issues/2859
            /// </remarks>
            private (bool Settled, Entity? Limit) OfZero(Variable x, Entity dist, ApproachFrom side)
            {
                if (Base.ContainsNode(x) || !Exponent.ContainsNode(x) || Base.Evaled is not Complex { IsZero: true })
                    return (false, null);
                bool? positive = null;
                foreach (var oneSide in Sides(dist, side))
                {
                    // An exponent that is not real is read by its real part where that can be written out: sqrt(x) at
                    // -oo is i sqrt(-x), whose real part is 0, so 0^sqrt(x) has no value there.
                    // https://github.com/asc-community/AngouriMath/issues/2870
                    var sidePositive = IsRealNear(Exponent, x, dist, oneSide)
                        ? SignNear(Exponent, x, dist, oneSide) is { } sideSign ? sideSign > 0 : null
                        : HoldsNearReadingParts(new Ref(Exponent) > 0, x, dist, oneSide, orAsWritten: false);
                    if (sidePositive is not { } here || positive is { } earlier && earlier != here)
                        return (true, null);
                    positive = here;
                }
                return (true, positive is true ? Integer.Zero : MathS.NaN);
            }

            // The limit as the parts wrote it where the direction found is the infinity it evaluates to: e^(2 +oo) - 1
            // over e^(2 +oo) + 1 is 1 to the quotient that reads it, where +oo - 1 over +oo + 1 is a form, and
            // x tanh(ln((1 + 1/x)^x)) at -1 from the right took a second through the routes after it instead of a tenth.
            private static Entity? KeptAsWritten(Entity limit, Entity? settled)
                => settled is { } && settled == limit.Evaled ? limit : settled;

            /// <summary>
            /// An infinity found for a constant to a power that grows, kept only where the argument of the power settles.
            /// </summary>
            /// <remarks>
            /// The modulus of <c>b^g</c> is <c>e^Re(g ln b)</c> and its argument <c>Im(g ln b)</c>, so a limit of the exponent
            /// in a direction says how the modulus grows and nothing about the argument: <c>ln(x)^2</c> at <c>-oo</c> is
            /// <c>+oo</c>, rightly, and <c>exp(ln(x)^2)</c> was <c>+oo</c> where its argument <c>2 pi ln|x|</c> keeps turning
            /// (arg/pi 0.05, 0.66, -0.74 at x = -1e10, -1e11, -1e12, by mpmath). For a positive base the argument is that of
            /// <c>b^v</c>, where <c>v</c> is what is left of the exponent once the addends real near the point are taken out,
            /// and it settles where <c>v</c> has a finite limit: <c>exp(x + pi i)</c> at <c>+oo</c> is <c>-oo</c> and
            /// <c>exp(x + i/x)</c> is <c>+oo</c>, while <c>exp(x + i)</c> settles off the axes and <c>exp((1 + i) x)</c> turns,
            /// and both are left unevaluated.
            /// https://github.com/asc-community/AngouriMath/issues/2708
            /// </remarks>
            private Entity? WhereThePhaseSettles(Entity infinity, Variable x, Entity dist, ApproachFrom side)
            {
                if (Base.Evaled is not Real { IsPositive: true, IsFinite: true })
                    return null;
                // e^(k ln(w)) for a positive whole k is w^k, single-valued, and points where w's direction to the k
                // does, whichever side of the cut w comes from: x tanh(ln((1 + 1/x)^x)) at -1 from the right holds
                // e^(2 ln(w)) with w tending to -oo, which is +oo, and the tanh 1.
                // The base is e, or the decimal some of the routes here evaluate it to, which need not be the one e
                // evaluates to now: tanh(z) written as exponentials carries e to a hundred digits.
                if ((Base == MathS.e || Base is Real && (Base - MathS.e).Evaled is Real { EDecimal: var gap }
                        && gap.Abs().CompareTo(PeterO.Numbers.EDecimal.FromString("1E-25")) < 0) && Exponent switch
                    {
                        Mulf(Integer k, Logf(var natural, var antilogarithm)) when natural == MathS.e => (antilogarithm, k),
                        Mulf(Logf(var natural, var antilogarithm), Integer k) when natural == MathS.e => (antilogarithm, k),
                        Logf(var natural, var antilogarithm) when natural == MathS.e => (antilogarithm, Integer.One),
                        _ => ((Entity?)null, (Integer?)null)
                    } is ({ } powered, { EInteger.Sign: > 0 } power)
                    && (QuarterTurnsOfAPoleOfAPower(powered) ?? QuarterTurnsOf(powered.ComputeLimitDivideEtImpera(x, dist, side)))
                        is { } turns)
                    return AxisInfinity(QuarterTurn(turns * power.EInteger.Remainder(4).ToInt64Checked()));
                Entity? turning = null;
                foreach (var addend in Sumf.LinearChildren(Exponent))
                    if (!IsRealNear(addend, x, dist, side))
                        turning = turning is null ? addend : turning + addend;
                if (turning is null)
                    return infinity;
                if (turning.ComputeLimitDivideEtImpera(x, dist, side) is not { IsFinite: true } settled)
                    return null;
                return AxisInfinity(New(Base, settled).Evaled);

                // b^g with b real and tending to 0 from one sign, and g real and tending to a negative c, grows, and points
                // as e^(i g arg(b)) does, at c pi for a negative b and at 0 for a positive one: (1 + 1/x)^x at -1 from the
                // right is -oo. Its parts alone give 0^(-1), which says nothing of the direction. Read first, from the limits
                // of the base and the exponent: the limit of the whole power runs every solver on it, and took a second where
                // the limit of e^(2 ln(w)) took a tenth of one before this rule.
                long? QuarterTurnsOfAPoleOfAPower(Entity powered)
                {
                    if (powered is not Powf(var @base, var exponent)
                        || !IsRealNear(@base, x, dist, side) || !IsRealNear(exponent, x, dist, side)
                        || exponent.ComputeLimitDivideEtImpera(x, dist, side)?.Evaled is not Real { IsFinite: true, IsNegative: true } exponentLimit
                        || @base.ComputeLimitDivideEtImpera(x, dist, side)?.Evaled is not Real { IsZero: true }
                        || Sides(dist, side).Select(oneSide => SignNear(@base, x, dist, oneSide)).Distinct().ToArray() is not [{ } sign])
                        return null;
                    if (sign > 0)
                        return 0;
                    return (exponentLimit * 2).Evaled is Integer halfTurns ? halfTurns.EInteger.Remainder(4).ToInt64Checked() : null;
                }
            }

            private Entity? ComputeLimitDivideEtImperaCore(Variable x, Entity dist, ApproachFrom side)
            {
                if (OfZero(x, dist, side) is (true, var ofZero))
                    return ofZero;
                // A base tending to a positive number or to +oo, to a constant real exponent that is
                // not 0, is continuous there: the power tends to the base's limit to that exponent,
                // and nothing about the whole has to be read. Asking the whole first simplifies it,
                // and Simplify expands the power: (x + 1 + i / ln(x))^(-16) at +oo, which is 0, took
                // 7.8 s for it.
                if (!Exponent.ContainsNode(x) && Exponent.Evaled is Real { IsFinite: true, IsZero: false } constantExponent)
                {
                    var constantBaseLimit = Base.ComputeLimitDivideEtImpera(x, dist, side);
                    if (constantBaseLimit?.Evaled is Real { IsPositive: true } positiveBase
                        && (positiveBase.IsFinite || positiveBase == Real.PositiveInfinity))
                        return ComputeLimitImpl(New(constantBaseLimit, Exponent), x, dist, side);
                    // A base whose reciprocal tends to 0 grows without bound in modulus, in whatever
                    // direction, and to a negative exponent the power's modulus is the base's to it on the
                    // principal branch, so it tends to 0. ((x + 1) - log(x, -1))^(-16) at 1, where the
                    // base tends to a complex infinity, did not finish in 30 s, while its reciprocal is
                    // read as 0 in a quarter of a second. The reciprocal is asked whole, under the guards
                    // that keep a whole limit from being asked again inside it: the descent through its
                    // parts reads the base as 2 - ln(-1) / 0 and settles nothing. A whole exponent only, so
                    // that the power is single-valued: a power of a base tending to -oo to one that is not
                    // whole lies along the logarithm's cut, and is declined below.
                    if (constantExponent is Integer { IsNegative: true } && constantBaseLimit?.Evaled is not Real { IsFinite: true }
                        && AsTheWholeLimit(1 / Base, x, dist, side)?.Evaled is Integer { IsZero: true })
                        return Integer.Zero;
                }
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return lim;
                var baseLimit = Base.ComputeLimitDivideEtImpera(x, dist, side);
                var exponentLimit = Exponent.ComputeLimitDivideEtImpera(x, dist, side);
                // An exponent with a symbol in it whose parts' limits make an indeterminate form is asked whole, as a quotient is:
                // x^a / sin(x) at 0 from the right is 0 where Re(a) > 1, and e to it was read as e^(0/0).
                // https://github.com/asc-community/AngouriMath/issues/3211
                if (!Base.ContainsNode(x) && exponentLimit?.Evaled == MathS.NaN && Exponent.Vars.Any(symbol => symbol != x)
                    && AsTheWholeLimit(Exponent, x, dist, side) is { IsFinite: true } whole && whole.Evaled != MathS.NaN
                    && !whole.Nodes.Any(static node => node is Limitf))
                    exponentLimit = whole;
                // A power to an exponent that is not whole has the logarithm's cut, for the reason
                // the logarithm above declines it. https://github.com/asc-community/AngouriMath/issues/2266
                if (exponentLimit?.Evaled is not Integer && ArrivesOnTheCutOffTheRealLine(Base, baseLimit, x, dist, orAtItsEnd: true))
                    return null;
                // A base that is never negative and vanishes, to an exponent tending to a negative
                // number, tends to +oo: 0 to a negative power has no value, and abs(x)^(-3/2) at 0
                // was left unevaluated from each side for it. Where the base vanishes, it does from
                // above. So does one that is positive near the point on each side approached, though it
                // may be negative elsewhere: (1/x)^(2 ((x - 1)/x^2 - 2)) at +oo was read as 0^(-4), which
                // has no value, and left unevaluated.
                if (baseLimit?.Evaled is Real { IsZero: true } && exponentLimit?.Evaled is Real { IsNegative: true, IsFinite: true }
                    && (IsNeverNegative(Base, x) || SignOnEachSide(Base, x, dist, side) is 1))
                    return Real.PositiveInfinity;
                // A base that keeps a sign as it vanishes is real and not 0 near the point, so to a
                // negative whole power it is 1 over a power tending to 0 from that sign's side: +oo for
                // an even power, and +oo or -oo by the sign for an odd one. sin(x)^(-2) at 0 was left
                // unevaluated from each side and was NaN two-sided, where 1/sin(x)^2 was +oo.
                // The exponent has to be that whole number near the point and not only tend to it, and
                // x - 1 - (x + 1) is -2 only once Simplify has cancelled x; it is asked only where the
                // exponent's limit already is one.
                if (baseLimit?.Evaled is Real { IsZero: true } && exponentLimit?.Evaled is Integer { IsNegative: true }
                    && dist.IsFinite
                    && (Exponent.ContainsNode(x) ? Exponent.Simplify() : Exponent).Evaled is Integer { IsNegative: true } wholeExponent
                    && SignOfAVanishingBase(wholeExponent.EInteger.IsEven) is { } sign)
                    return sign > 0 ? Real.PositiveInfinity : Real.NegativeInfinity;
                // An indeterminate pair, 0^0 among them, is read through the exponent, by the rule
                // the top level asks of a whole expression and asked of the power here, so that a
                // power under a function is read too: x^x at 0+ is 1, and sin(x^x) there was
                // unevaluated. One-sided, or at an infinity, as the top level asks it, and only where
                // the base is positive on the side approached, so that the power is real there: x^x on
                // the left of 0 is complex, and is asked whole from that side. Where it settles
                // nothing, the pair is substituted as before, and 0^0 stays NaN. Not in the descents
                // a two-sided limit compares, where it would settle (-x)^x at 0 but not x^x, and
                // not for the whole of the question, which the path above asks once the descent is done.
                if (baseLimit is { } pairBase && exponentLimit is { } pairExponent
                    && (side is not ApproachFrom.BothSides || !dist.IsFinite)
                    && MayReadAPowerThroughItsExponent(this)
                    && (EvalAssumingContinuous(pairBase) == 0 && EvalAssumingContinuous(pairExponent) == 0
                        || IsIndeterminatePowerForm(pairBase, pairExponent))
                    && (side is ApproachFrom.BothSides ? ApproachFrom.Left : side) is var pairSide
                    && SignNear(Base, x, dist, pairSide) is 1
                    && SolveAsIndeterminatePower(this, x, dist, pairSide) is { } byExponent)
                    return byExponent;
                var substituted =
                    (baseLimit, exponentLimit)
                    switch {
                        ({ IsFinite: true } lim1, { IsFinite: true } lim2) => New(lim1, lim2),
                        (_, { } l2) when !Base.ContainsNode(x) => New(Base, l2),
                        ({ } l1, _) when !Exponent.ContainsNode(x) => New(l1, Exponent),
                        ({ IsFinite: true } lim1, { } exp) => New(lim1, exp),
                        ({ } bas, { IsFinite: true } lim2) => New(bas, lim2),
                        _ => New(Base, Exponent)
                    };
                // Putting each part's own limit in place of the part leaves a power that says
                // nothing whenever the two of them meet in an indeterminate form. The sum, the
                // product and the quotient are already guarded against this by IsDeterminate
                // above; the power was not, so lim x->+oo (x!)^(1/x) assembled (+oo)!^0 and
                // read 1 off it, where the limit is +oo. Declining hands the expression to the
                // rules behind the descent, and leaves it unevaluated -- "not settled" --
                // rather than wrong if none of them answers either.
                // https://github.com/asc-community/AngouriMath/issues/754
                // Nor is 0 to an exponent that is 0 under a condition a power without a value: x^(x^a) at 0+ is 1 where x^a
                // tends to 0. A 0^0 without one is, and is read as NaN by what asks both sides.
                // https://github.com/asc-community/AngouriMath/issues/3203
                if (substituted is Powf(var substitutedBase, var substitutedExponent)
                    && !substituted.ContainsNode(x)
                    && (IsIndeterminatePowerForm(substitutedBase, substitutedExponent)
                        || (substitutedBase.Evaled is Providedf || substitutedExponent.Evaled is Providedf)
                           && EvalAssumingContinuous(substitutedBase) == 0 && EvalAssumingContinuous(substitutedExponent) == 0))
                    return null;
                return ComputeLimitImpl(substituted, x, dist, side);

                // The sign the power keeps near the point, or null where a side's base has no sign
                // or, for an odd power, the two sides disagree.
                int? SignOfAVanishingBase(bool even)
                {
                    var sides = side is ApproachFrom.BothSides ? new[] { ApproachFrom.Left, ApproachFrom.Right } : new[] { side };
                    int? sign = null;
                    foreach (var oneSide in sides)
                    {
                        // A sign is a question about a real value: x^x - 1 on the left of 0 is complex,
                        // and its reciprocal square goes off the real line. Where the base's real region
                        // is not known, as arcsin's is not, its form can still say it is real there.
                        if (!Functions.TreeAnalyzer.IsRealValued(Base, x)
                            && !(Functions.TreeAnalyzer.WhereRealValued(Base, x) is { } whereReal && HoldsNear(whereReal, x, dist, oneSide) is true)
                            && !IsRealOnBothSides(Base, x, dist))
                            return null;
                        if (SignNear(Base, x, dist, oneSide) is not { } baseSign)
                            return null;
                        var powerSign = even ? 1 : baseSign;
                        if (sign is { } earlier && earlier != powerSign)
                            return null;
                        sign = powerSign;
                    }
                    return sign;
                }
            }
        }

        partial record Arcsinf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                var argumentLimit = Argument.ComputeLimitDivideEtImpera(x, dist, side);
                // Before the argument's limit is put in, which is the limit only from the side the function is
                // continuous on its cut from. https://github.com/asc-community/AngouriMath/issues/2709
                if (InverseTrigonometryOnTheCut(this, Argument, argumentLimit, x, dist, side) is (true, var onTheCut))
                    return onTheCut;
                if (InverseTrigonometryAtInfinity(this, argumentLimit) is { } atInfinity)
                    return atInfinity;
                return ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                    : ComputeLimitImpl(New(argumentLimit is { IsFinite: true } lim1 ? lim1 : Argument),
                        x, dist, side);
            }
        }

        partial record Arccosf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                var argumentLimit = Argument.ComputeLimitDivideEtImpera(x, dist, side);
                // Before the argument's limit is put in, which is the limit only from the side the function is
                // continuous on its cut from. https://github.com/asc-community/AngouriMath/issues/2709
                if (InverseTrigonometryOnTheCut(this, Argument, argumentLimit, x, dist, side) is (true, var onTheCut))
                    return onTheCut;
                if (InverseTrigonometryAtInfinity(this, argumentLimit) is { } atInfinity)
                    return atInfinity;
                return ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                    : ComputeLimitImpl(New(argumentLimit is { IsFinite: true } lim1 ? lim1 : Argument),
                        x, dist, side);
            }
        }

        /// <summary>
        /// The limit of an error function or an exponential or trigonometric integral, given its
        /// argument's limit: the value it tends to at an infinity, and the function of a finite limit
        /// where it is continuous there.
        /// </summary>
        /// <remarks>
        /// None of these had a limit at all, so erf(x) at +oo, which is 1, was left unevaluated, and
        /// so was erf(x) at 1. A logarithm of something holding one came to a stop that took more than
        /// forty seconds: log(x + pi + erf(x), x^2 + tanh(1)) at +oo, which is 2. At an infinity:
        /// erf to 1 and -1, erfc to 0 and 2, erfi, Shi to +oo and -oo, Si to pi/2 and -pi/2, Ci to 0,
        /// Chi and li to +oo, and Ei to +oo and 0. Erf, erfc, erfi, Si and Shi are entire, so a finite
        /// limit is put in as it is. Ci, Chi, Ei and li have a logarithm's singularity at 0 and its cut
        /// below it, and li another at 1, so only a positive real limit other than li's 1 is put in;
        /// elsewhere nothing is claimed. Each value at an infinity was checked against mpmath at 10^6 and
        /// -10^6, and at 50 and -50 for erfi, Shi and Chi.
        /// </remarks>
        private static Entity? OfAnErrorOrIntegralFunction(Entity node, Entity argument, Variable x, Entity dist, ApproachFrom side)
        {
            if (argument.ComputeLimitDivideEtImpera(x, dist, side) is not { } limit)
                return null;
            if (limit.Evaled is Real { IsFinite: false, IsNaN: false } infinity)
            {
                var upwards = !infinity.IsNegative;
                // An argument off the real line tends to the same infinity with an imaginary part beside it, which some of
                // these read: Ei(z) is -E1(-z) + i pi sgn(Im z) and E1(-z) tends to 0 as Re z tends to -oo, so Ei(2 ln(-x))
                // at 0 from the right, where the argument is -oo + 2 pi i, tends to i pi, and was 0. Erf, erfc, Si and Ci
                // at +oo tend to their values for any such part; Ei at +oo, Shi, Chi, li and erfi do not, and are not
                // answered. https://github.com/asc-community/AngouriMath/issues/2716
                // An argument real on the approach by its structure needs no sample, and one whose samples have no value
                // has no side read for it and is not answered: gamma(x^x) at 100 is past the reach of the special
                // functions, and i - gamma(-1/x) at 0 from the left tends to -oo + i, where Ei tends to i pi, and was 0.
                if (IsRealNear(argument, x, dist, side))
                    return OfAnErrorOrIntegralFunctionAtInfinity(node, upwards);
                return ImaginarySignBeside(argument, x, dist, side) switch
                {
                    0 => OfAnErrorOrIntegralFunctionAtInfinity(node, upwards),
                    { } imaginary => node switch
                    {
                        Eif when !upwards => imaginary * MathS.pi * MathS.i,
                        Erff or Erfcf or Sif => OfAnErrorOrIntegralFunctionAtInfinity(node, upwards),
                        Cif when upwards => Integer.Zero,
                        _ => null
                    },
                    null => null
                };
            }
            if (limit.Evaled is not Number { IsFinite: true, IsNaN: false } value)
                return null;
            if (AtTheLogarithmicSingularity(node, argument, value, x, dist, side) is { } singular)
                return singular;
            // li(u) = Ei(ln u) tends to 0 as u tends to 0 through the positive numbers, and to i pi sgn(arg u) from
            // anywhere else, where ln u is -oo + i arg u. https://github.com/asc-community/AngouriMath/issues/2716
            if (node is Lif && value == Integer.Zero)
                return (RealSignBeside(argument, x, dist, side), ImaginarySignBeside(argument, x, dist, side)) switch
                {
                    (1, _) => Integer.Zero,
                    (-1, _) => MathS.pi * MathS.i,
                    (_, int imaginary and not 0) => imaginary * MathS.pi * MathS.i,
                    _ => null
                };
            var entire = node is Erff or Erfcf or Erfif or Sif or Shif;
            if (!entire && !(value is Real { IsPositive: true } && !(node is Lif && value == Integer.One)))
                return null;
            return node switch
            {
                Erff => new Erff(limit),
                Erfcf => new Erfcf(limit),
                Erfif => new Erfif(limit),
                Sif => new Sif(limit),
                Cif => new Cif(limit),
                Shif => new Shif(limit),
                Chif => new Chif(limit),
                Eif => new Eif(limit),
                Lif => new Lif(limit),
                _ => null
            };
        }

        /// <summary>What an error function or an exponential or trigonometric integral tends to at a real infinity.</summary>
        private static Entity? OfAnErrorOrIntegralFunctionAtInfinity(Entity node, bool upwards)
            => node switch
            {
                Erff => upwards ? Integer.One : Integer.MinusOne,
                Erfcf => upwards ? Integer.Zero : Integer.Create(2),
                Erfif or Shif => upwards ? Real.PositiveInfinity : Real.NegativeInfinity,
                Sif => upwards ? MathS.pi / 2 : -MathS.pi / 2,
                Cif => upwards ? Integer.Zero : null,
                Chif or Lif => upwards ? Real.PositiveInfinity : null,
                Eif => upwards ? Real.PositiveInfinity : Integer.Zero,
                _ => null
            };

        /// <summary>
        /// The points beside <paramref name="dist"/> on the side approached at which an argument is read, 10^-6 and
        /// 10^-9 away from a finite one and 10^2 and 10^3 out towards an infinity; none where it is not a real number.
        /// Witnesses, not proofs, and read in decimals by <see cref="ValueAtADecimal"/>, so that reading one is bounded.
        /// </summary>
        private static IEnumerable<Real> ReadBeside(Entity dist, ApproachFrom side)
        {
            if (dist.Evaled is not Real { IsNaN: false } at)
                yield break;
            if (!at.IsFinite)
            {
                yield return at.IsNegative ? -100 : 100;
                yield return at.IsNegative ? -1000 : 1000;
                yield break;
            }
            foreach (var sign in side switch { ApproachFrom.Left => new[] { -1 }, ApproachFrom.Right => new[] { 1 }, _ => new[] { -1, 1 } })
            {
                yield return (Real)(at + Rational.Create(sign, 1_000_000));
                yield return (Real)(at + Rational.Create(sign, 1_000_000_000));
            }
        }

        /// <summary>
        /// The sign of <paramref name="argument"/>'s imaginary part beside the destination, 0 where it is real there, or
        /// <see langword="null"/> where its values there are NaN or have no finite imaginary part, or their imaginary parts differ
        /// in sign. A real part past the exponents, as an argument tending to an infinity has, still has an imaginary part.
        /// Nor where a power to a moving exponent has a negative base there, whose sign the points 100 and 1000, both even,
        /// do not show: -x^x at -oo is negative at each and changes sign at every integer, and li of it, which has no limit,
        /// was pi i. Another symbol is read as a generic positive number, as <see cref="TurnsBeside"/> reads it: erf(t - y)
        /// at +oo is 1, and with y left in no point had a value and it was left unevaluated.
        /// </summary>
        internal static int? ImaginarySignBeside(Entity argument, Variable x, Entity dist, ApproachFrom side)
        {
            if (HasAMovingPowerOfANegativeBaseBeside(argument, x, dist, side))
                return null;
            argument = WithGenericSymbols(argument, x);
            int? sign = null;
            foreach (var point in ReadBeside(dist, side))
            {
                if (ValueAtADecimal(argument, x, point) is not { ImaginaryPart.IsFinite: true } value)
                    return null;
                var here = value.ImaginaryPart.EDecimal.Sign;
                if (sign is { } earlier && earlier != here)
                    return null;
                sign = here;
            }
            return sign;
        }

        /// <summary>
        /// 1 where <paramref name="argument"/> is a positive real number at each point beside the destination, -1 where
        /// it is a negative one at each, and <see langword="null"/> otherwise, as also where
        /// <see cref="ImaginarySignBeside"/> reads nothing for a power to a moving exponent.
        /// </summary>
        private static int? RealSignBeside(Entity argument, Variable x, Entity dist, ApproachFrom side)
        {
            if (HasAMovingPowerOfANegativeBaseBeside(argument, x, dist, side))
                return null;
            argument = WithGenericSymbols(argument, x);
            var values = ReadBeside(dist, side).Select(point => ValueAtADecimal(argument, x, point)).ToList();
            if (values.Count == 0 || values.Any(value => value is not Real { IsFinite: true, IsZero: false }))
                return null;
            var signs = values.Select(value => ((Real)value!).IsPositive ? 1 : -1).Distinct().ToList();
            return signs.Count == 1 ? signs[0] : null;
        }

        /// <summary>
        /// <c>-oo</c> for an exponential, cosine or hyperbolic cosine integral whose argument tends to 0, and a
        /// logarithmic integral whose argument tends to 1, where the logarithm in it tends to <c>-oo</c> along the
        /// real line; <see langword="null"/> otherwise.
        /// </summary>
        /// <remarks>
        /// <c>Ei(u) = gamma + ln|u| + O(u)</c> for real <c>u</c> of either sign, and <c>li(u) = Ei(ln u)</c>, so each
        /// tends to <c>-oo</c> as <c>u</c> reaches its singularity along the real line. <c>Ci(u)</c> and <c>Chi(u)</c>
        /// are <c>gamma + ln u + O(u^2)</c> with the principal logarithm, which is <c>-oo</c> from above and
        /// <c>-oo + pi i</c> from below, the infinity <c>ln(x)</c> tends to at 0 from the left. Undecided, Ei at 0 was asked again
        /// by every rewrite the search for a limit holding it made: the antiderivative of <c>erf(x) ln(x)</c> at 0
        /// asked the limit of <c>Ei(-1/x^2)</c> at <c>+oo</c> 574 times of the 2000 its budget allows, and the
        /// integral over <c>[0, 1]</c> took sixteen seconds to be left as written. Checked against mpmath at
        /// <c>±1e-10</c>, where <c>ei</c>, <c>ci</c>, <c>chi</c> and <c>li(1 ± 1e-10)</c> are all near <c>-22.4</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2661
        /// </remarks>
        private static Entity? AtTheLogarithmicSingularity(Entity node, Entity argument, Number value, Variable x, Entity dist, ApproachFrom side)
        {
            Entity? logarithmOf = node switch
            {
                Eif or Cif or Chif when value == Integer.Zero => argument,
                Lif when value == Integer.One => MathS.Ln(argument),
                _ => null
            };
            // Ci and Chi below 0 are the same infinity with i pi beside it, as ln(x) is at 0 from the left, and each is
            // the infinity ln(u) tends to, ln|u| plus a bounded imaginary part, where u comes off the real line.
            // https://github.com/asc-community/AngouriMath/issues/2716
            return logarithmOf is not null
                && (SignOnEachSide(logarithmOf, x, dist, side) is 1 or -1 || ImaginarySignBeside(logarithmOf, x, dist, side) is 1 or -1)
                ? Real.NegativeInfinity
                : null;
        }

        partial record Erff
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Erfcf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Erfif
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Sif
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Cif
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Shif
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Chif
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Eif
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Lif
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => OfAnErrorOrIntegralFunction(this, Argument, x, dist, side);
        }

        partial record Arctanf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                // A diverging argument first, as for the arcsecant: substituting it leaves the
                // function of an infinity rather than the angle it tends to.
                var argumentLimit = Argument.ComputeLimitDivideEtImpera(x, dist, side);
                if (InverseTrigonometryAtInfinity(this, argumentLimit) is { } atInfinity)
                    return atInfinity;
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return lim;
                // Nor the argument's limit put in where it is on the cut, the imaginary axis past i and -i, which the value
                // there is the limit to from one side only: li(x + i x) at 0 from the right tends to pi i from the left
                // half-plane, and arctan of it to -pi/2 + 0.330i, where arctan(pi i) is pi/2 + 0.330i.
                // https://github.com/asc-community/AngouriMath/issues/2805
                if (Argument.ContainsNode(x) && argumentLimit?.Evaled is Complex { IsFinite: true, RealPart.IsZero: true, ImaginaryPart: var imaginary }
                    && imaginary.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.One) > 0)
                    return null;
                return ComputeLimitImpl(New(argumentLimit is { IsFinite: true } lim1 ? lim1 : Argument), x, dist, side);
            }
        }

        partial record Arccotanf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                // A diverging argument first, as for the arcsecant: substituting it leaves the
                // function of an infinity rather than the angle it tends to.
                var argumentLimit = Argument.ComputeLimitDivideEtImpera(x, dist, side);
                if (InverseTrigonometryAtInfinity(this, argumentLimit) is { } atInfinity)
                    return atInfinity;
                // Before the argument's limit is put in, which is the limit only from the side the function is
                // continuous on its cut from. https://github.com/asc-community/AngouriMath/issues/2709
                if (InverseTrigonometryOnTheCut(this, Argument, argumentLimit, x, dist, side) is (true, var onTheCut))
                    return onTheCut;
                // At 0 the arccotangent jumps: it is arctan(1/t), with range (-pi/2, pi/2], so
                // arccot(0.001) = 1.5698, arccot(-0.001) = -1.5698 and arccot(0) = pi/2. A
                // one-sided limit there is taken from the side the argument arrives from, as for
                // the sign, and nothing is answered where that side cannot be read. Putting 0 in
                // gave pi/2 for arccot(x) at 0 from the left, and for the two-sided limit, which
                // is answered here only where both sides arrive from the same side of 0.
                if (argumentLimit?.Evaled is Number argumentValue && argumentValue == 0)
                {
                    var arrivesFrom = side is ApproachFrom.BothSides
                        ? SignNear(Argument, x, dist, ApproachFrom.Left) is { } left && SignNear(Argument, x, dist, ApproachFrom.Right) == left ? left : null
                        : SignNear(Argument, x, dist, side);
                    return arrivesFrom switch
                    {
                        1 => MathS.pi / 2,
                        -1 => -MathS.pi / 2,
                        // An argument that is 0 everywhere has no side to arrive from, and the
                        // arccotangent of it is the constant pi/2: (x^2 - 1) - (x - 1)(x + 1).
                        _ => Argument.Simplify().Evaled is Number simplified && simplified == 0 ? MathS.pi / 2 : null
                    };
                }
                return ComputeLimitImpl(this, x, dist, side) is { } lim ? lim
                    : ComputeLimitImpl(New(argumentLimit is { IsFinite: true } lim1 ? lim1 : Argument),
                        x, dist, side);
            }
        }

        partial record Factorialf
        {
            // Not at a pole: the factorial of a negative integer has no value, and the factorial tends
            // to an infinity there whose sign depends on the side, so putting the argument's limit in
            // would only write the pole down. x! at -1 came back (-1)! once that limit arrived as -1.
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => ComputeLimitDivideEtImperaCore(x, dist, side) is var limit
                   && limit is null or { Evaled: Complex { IsFinite: false, IsNaN: false } }
                   && !IsRealNear(Argument, x, dist, side)
                    ? WhereThePhaseSettles(x, dist, side)
                    : limit;

            /// <summary>
            /// The infinity of the factorial of an argument that is not real near the point, where its argument settles on
            /// an axis, or <see langword="null"/>.
            /// </summary>
            /// <remarks>
            /// Along a path off the real line the argument of z! keeps turning, by Stirling's formula as about
            /// <c>Im(z) ln|z|</c>: gamma(x + i) at +oo was +oo where its argument is ln(x) (arg/pi 0.72, -0.54, 0.20, 0.40
            /// at x = 10, 100, 1e3, 1e6, by mpmath), and gamma(ln(x)) at -oo, whose argument tends to +oo with the imaginary
            /// part pi, was +oo too. Where the argument is <c>h + v</c>, with <c>h</c> real and tending to +oo and
            /// <c>v ln(h)</c> to a finite L, <c>(h + v)! / h!</c> is <c>h^v</c> to within a factor tending to 1, so the
            /// factorial grows in the direction of <c>e^L</c>: gamma(x + i/x) at +oo is +oo, and gamma(x + i/ln(x)) settles
            /// at the argument 1, off the axes, and is left unevaluated.
            /// https://github.com/asc-community/AngouriMath/issues/2708
            /// </remarks>
            private Entity? WhereThePhaseSettles(Variable x, Entity dist, ApproachFrom side)
            {
                Entity? real = null, rest = null;
                foreach (var addend in Sumf.LinearChildren(Argument))
                    if (IsRealNear(addend, x, dist, side))
                        real = real is null ? addend : real + addend;
                    else
                        rest = rest is null ? addend : rest + addend;
                if (real is null || rest is null
                    || real.ComputeLimitDivideEtImpera(x, dist, side)?.Evaled != Real.PositiveInfinity)
                    return null;
                var phase = rest * MathS.Ln(real);
                if ((phase.ComputeLimitDivideEtImpera(x, dist, side) ?? AsTheWholeLimit(phase, x, dist, side)) is not { IsFinite: true } settled)
                    return null;
                return AxisInfinity(MathS.Pow(MathS.e, settled).Evaled);
            }

            private Entity? ComputeLimitDivideEtImperaCore(Variable x, Entity dist, ApproachFrom side)
            {
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return lim;
                var argumentLimit = Argument.ComputeLimitDivideEtImpera(x, dist, side);
                if (argumentLimit?.Evaled is Integer { EInteger.Sign: < 0 })
                    return null;
                return ComputeLimitImpl(New(argumentLimit is { IsFinite: true } lim1 ? lim1 : Argument), x, dist, side);
            }
        }

        // The principal branch of w e^w = x is continuous and increasing on x >= 0 and tends to +oo with x, where it is not
        // evaluated. A product of it and what tends to 0 is no longer read as 0 there, and is compared by its rate.
        // https://github.com/asc-community/AngouriMath/issues/3061
        partial record LambertWf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => Branch.Evaled is Integer { IsZero: true } && Argument.ContainsNode(x)
                    ? Argument.ComputeLimitDivideEtImpera(x, dist, side) switch
                    {
                        { Evaled: Real { IsFinite: true, IsNegative: false } } at => New(Branch, at).InnerSimplified,
                        { } at when at.Evaled == Real.PositiveInfinity => Real.PositiveInfinity,
                        _ => null
                    }
                    : null;
        }

        // The digamma function and its derivatives, continuous on x > 0, where the poles are not: the limit is the function at
        // its argument's limit. digamma(1 + x) - digamma(1) was read as 0 where digamma(1 + x) was left undecided, and l'Hopital's
        // rule could not read the quotients it wrote. https://github.com/asc-community/AngouriMath/issues/3062
        partial record Polygammaf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => Order.Evaled is Integer { EInteger.Sign: >= 0 } && Argument.ContainsNode(x)
                   && Argument.ComputeLimitDivideEtImpera(x, dist, side) is { Evaled: Real { IsFinite: true, IsPositive: true } } at
                    ? New(Order, at).InnerSimplified : null;
        }

        // The upper incomplete gamma function, continuous in z away from 0, and at 0 for Re a > 0, where it is Gamma(a): the
        // limit is the function at its argument's limit wherever that value is a finite number. An infinite one is not taken,
        // since it can differ by side: gamma(-1, z) is about 1/z. An answer in it from 0 is 0 times an infinity there, which a
        // definite integral takes the limit of. https://github.com/asc-community/AngouriMath/issues/2075
        partial record IncompleteGammaf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (Parameter.ContainsNode(x))
                    return null;
                // By continuity alone: the value at a point where it is infinite is not the limit there -- gamma(-1, 0) is +oo,
                // the integral diverging, where gamma(-1, z) is about 1/z and tends to -oo from the left.
                return LowerLimit.ComputeLimitDivideEtImpera(x, dist, side) is { IsFinite: true } limit && !limit.ContainsNode(x)
                    && New(Parameter, limit) is var value && value.Evaled is Number.Complex { IsFinite: true, IsNaN: false }
                    ? value
                    : null;
            }
        }

        // A derivative that closes is taken before the limit (WithTheDerivativesTaken). One that does not is not
        // read through its parts: the limit of what is differentiated says nothing about the limit of its derivative,
        // and the variable differentiated by is not a value to put a limit in. derivative(sin(x) / x, x) at 0 came
        // back derivative(1, 0).
        partial record Derivativef
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side);
        }

        partial record PartialDerivativef
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side) =>
                ComputeLimitImpl(this, x, dist, side);
        }

        partial record Integralf
        {
            /// <remarks>
            /// The limit of an integral is not the integral of the limit: <c>integral(x / (t^2 + x^2), t, 0, 1)</c> is
            /// <c>arctan(1 / x)</c>, which tends to <c>pi / 2</c> at 0 from above, and the integrand tends to 0. It is where
            /// the integrand is continuous in both variables at the destination over the whole of a finite range, by
            /// uniform continuity there, and the rest is left as a limit.
            /// https://github.com/asc-community/AngouriMath/issues/3113
            /// </remarks>
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return lim;
                if (Range is not var (from, to) || dist.ContainsNode(Var)
                    || from.ComputeLimitDivideEtImpera(x, dist, side) is not { IsFinite: true } lower
                    || to.ComputeLimitDivideEtImpera(x, dist, side) is not { IsFinite: true } upper
                    || lower.ContainsNode(Var) || upper.ContainsNode(Var))
                    return null;
                // The variable of the integral is its own, whatever the name.
                if (Var == x || !Expression.ContainsNode(x))
                {
                    if (lower != upper && (lower - upper).Evaled is not Complex { IsZero: true })
                        return New(Expression, Var, (lower, upper));
                    // Bounds that meet leave 0 where the integrand is bounded there, and otherwise what they enclose on the way
                    // decides: the integral of t^t/t from x to 2 x tends to ln(2) at 0.
                    // https://github.com/asc-community/AngouriMath/issues/3202
                    // Read a little to either side of a number, or to the one side both bounds come from.
                    Entity below = lower, above = upper;
                    if (lower.Evaled is Real { IsFinite: true })
                    {
                        if (!BothAre(1))
                            below = lower - Rational.Create(1, 1000);
                        if (!BothAre(-1))
                            above = upper + Rational.Create(1, 1000);
                    }
                    return IsContinuous(Expression, Var, below, above) ? Integer.Zero : null;

                    bool BothAre(int sign) => Is(from, sign) && Is(to, sign);
                    bool Is(Entity bound, int sign)
                        => bound == lower || Sides(dist, side).All(oneSide => SignNear(bound - lower, x, dist, oneSide) == sign);
                }
                // A quotient of polynomials in x, as x / (t^2 + x^2), tends to that of its leading coefficients.
                if (!dist.IsFinite && Var is Variable && Functions.IdenticalZero.LeadingQuotientIn(Expression, x) is var (leading, parts))
                    return parts.All(part => IsContinuous(part, Var, lower, upper)) ? New(leading, Var, (lower, upper)) : null;
                var there = dist.IsFinite ? Expression.Substitute(x, dist) : AtInfinity();
                return IsContinuous(there, Var, lower, upper) ? New(there, Var, (lower, upper)) : null;

                // At an infinity any other integrand is read in s = 1/x, at 0: e^(-t^3 / x^2) is e^(-t^3 s^2).
                Entity AtInfinity()
                {
                    var reciprocal = Variable.CreateUnique(this, "s");
                    var inIt = Expression.Substitute(x, 1 / reciprocal).Simplify();
                    while (inIt is Providedf(var value, _))
                        inIt = value;
                    return inIt.Substitute(reciprocal, Integer.Zero);
                }
            }

            /// <summary>
            /// Whether <paramref name="integrand"/>, with the destination put in, is shown to be an expression continuous in
            /// its names on the whole of the range: of functions with no pole and no jump, or with none that jumps and every
            /// part of it enclosed in a finite real interval over the range. Every part, since 0 times an unbounded one is
            /// enclosed as 0, as 0 t^(-2) is.
            /// </summary>
            private static bool IsContinuous(Entity integrand, Entity variable, Entity lower, Entity upper)
            {
                if (integrand.Nodes.All(static node => node is Variable or Complex { IsFinite: true } or Sumf or Minusf or Mulf or Sinf or Cosf or Absf
                        or Minf or Maxf or Erff or Powf(_, Integer { IsNegative: false }) or Powf(Real { IsFinite: true, IsPositive: true }, _)
                        or Powf(Constant, _)))
                    return true;
                return variable is Variable t && lower.Evaled is Real { IsFinite: true } start && upper.Evaled is Real { IsFinite: true } end
                       && integrand.Nodes.Distinct().All(node => node switch
                       {
                           Variable or Real { IsFinite: true } => true,
                           // The base stays off the cut of a power that is not whole, and a power of 0 is a positive one.
                           Powf(var @base, var exponent) when exponent is not Integer
                               => OverTheRange(@base) is { Low: var least } && (least > 0 || least == 0 && exponent.Evaled is Real { IsPositive: true })
                                  && OverTheRange(node) is not null,
                           Sumf or Minusf or Mulf or Divf or Powf or Logf or Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arctanf
                               or Arcsinf or Arccosf or Absf or Minf or Maxf or Erff => OverTheRange(node) is not null,
                           _ => false
                       });

                Numerics.Interval? OverTheRange(Entity part)
                    => start < end ? Numerics.IntervalEvaluation.RangeOver(part, t, start, end)
                       : Numerics.IntervalEvaluation.RangeOver(part, t, end, start);
            }
        }

        // The variable a limit is taken in is bound by it. Where that is the variable approaching, the inner limit does
        // not depend on it, and is its own limit; it is never a value to put a limit in: limit(sqrt(x) cos(x) / x, x, 0)
        // at 1 came back limit(cos(1), 1, 0).
        partial record Limitf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (ComputeLimitImpl(this, x, dist, side) is { } lim)
                    return lim;
                if (Var == x)
                    return Destination.ContainsNode(x) ? null : this;
                return ComputeLimitImpl(New(
                    Expression.ComputeLimitDivideEtImpera(x, dist, side) is { IsFinite: true } lim1 ? lim1 : Expression,
                    Var,
                    Destination.ComputeLimitDivideEtImpera(x, dist, side) is { IsFinite: true } lim3 ? lim3 : Destination,
                    ApproachFrom),
                x, dist, side);
            }
        }

        partial record Signumf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (Argument.ComputeLimitDivideEtImpera(x, dist, side) is not { } argument)
                    return null;
                // The sign is constant on either side of zero, so wherever the argument tends
                // to anything but zero the limit is simply the sign of that -- including the
                // infinities, where it is 1 and -1. At zero the sign is 1 on one side and -1 on
                // the other, and which one a one-sided limit takes depends on the direction the
                // argument approaches from rather than only on what it tends to.
                //
                // Where that direction cannot be read, nothing is returned rather than an
                // unevaluated limit of this very expression. That is what used to be here, and it
                // does not merely fail to
                // answer -- the two-sided path compares its two one-sided results by evaluating
                // them, evaluating a limit computes it, and computing it arrives back here. The
                // recursion ends by overflowing the stack, which kills the process rather than
                // raising anything a caller could catch:
                // https://github.com/asc-community/AngouriMath/issues/704. Null says the same
                // thing to the caller, which hands back an unevaluated limit of its own.
                if (argument.Evaled is not Number value || value.Evaled == MathS.NaN)
                    return null;
                // At zero the side the argument arrives from is the sign, where it can be read:
                // sgn(x^3 - x) at 0+ is -1, from below. A two-sided limit is its two sides, each
                // asked of this, and is not answered here.
                // https://github.com/asc-community/AngouriMath/issues/2266
                if (value == 0)
                    return SignNear(Argument, x, dist, side) is { } arrivesFrom ? Integer.Create(arrivesFrom) : null;
                return new Signumf(argument);
            }
        }

        partial record Absf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                var direct = Argument.ComputeLimitDivideEtImpera(x, dist, side)?.Abs();
                if (direct is { } found && found.Evaled != MathS.NaN)
                    return found;
                // The modulus of a quotient is the quotient of the moduli, and of a product the product,
                // for complex values as for real ones. Read that way, a divisor that vanishes vanishes from
                // above: abs(1/x^pi) at 0 from the left had no limit, x^pi being complex there and its
                // sign unreadable, so the two-sided limit was NaN where it is +oo, as 1/abs(x)^pi is.
                Entity? split = Argument switch
                {
                    Divf(var dividend, var divisor) => dividend.Abs() / divisor.Abs(),
                    Mulf(var multiplier, var multiplicand) => multiplier.Abs() * multiplicand.Abs(),
                    _ => null
                };
                if (split?.ComputeLimitDivideEtImpera(x, dist, side) is { } bySplitting && bySplitting.Evaled != MathS.NaN)
                    return bySplitting;
                // And the argument's whole limit, where the descent reads a form off its parts: x * ln(x) is
                // 0 * -oo there, which is NaN, so abs(x * ln(x)) at 0 had no limit from either side, and the
                // two-sided limit was NaN, where it is 0 -- from the left too, |x| |ln|x| + i pi| tending to 0.
                // The modulus of a value is taken; x * ln(x) itself keeps the two-sided convention.
                if (direct?.Evaled == MathS.NaN
                    && AsTheWholeLimit(Argument, x, dist, side) is { } whole && whole.Evaled is Number { IsNaN: false })
                    return whole.Abs().InnerSimplified;
                return direct;
            }
        }

        // The argument, and the real and imaginary parts, of a number are functions of its two parts, and where those are
        // read on the approach their limits settle these: arg(-x - i x^2) at +oo is -pi/2, where its argument tends to
        // -oo - ooi, which has no argument. Elsewhere a finite limit is enough for re and im, which are continuous, and
        // for arg one off the origin and the closed negative half-line.
        // https://github.com/asc-community/AngouriMath/issues/2841
        partial record Argf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                if (Functions.Algebra.LimitFunctional.LimitOfAPart(this, Argument, x, dist, side) is { } byParts)
                    return byParts;
                return Argument.ComputeLimitDivideEtImpera(x, dist, side) is { } limit
                       && limit.Evaled is Complex { IsFinite: true, IsNaN: false, IsZero: false } value
                       && !(value is Real { IsNegative: true })
                    ? new Argf(limit).InnerSimplified
                    : null;
            }
        }

        partial record Ref
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => Functions.Algebra.LimitFunctional.LimitOfAPart(this, Argument, x, dist, side)
                   ?? (Argument.ComputeLimitDivideEtImpera(x, dist, side) is { } limit
                       && limit.Evaled is Complex { IsFinite: true, IsNaN: false } ? new Ref(limit).InnerSimplified : null);
        }

        partial record Imf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => Functions.Algebra.LimitFunctional.LimitOfAPart(this, Argument, x, dist, side)
                   ?? (Argument.ComputeLimitDivideEtImpera(x, dist, side) is { } limit
                       && limit.Evaled is Complex { IsFinite: true, IsNaN: false } ? new Imf(limit).InnerSimplified : null);
        }

        /// <summary>
        /// The limit of a function that is constant between consecutive integers and jumps at
        /// each of them, given the limit of its argument.
        /// </summary>
        /// <remarks>
        /// Away from the jumps the function is locally constant, so the limit is simply the
        /// function of the argument's limit. On a jump the value differs on the two sides of it,
        /// and which side the argument arrives from is not decided by the side
        /// <paramref name="x"/> approaches its destination from -- lim(x -> 0+) floor(2 - x^2)
        /// reaches 2 from below and lim(x -> 0+) floor(2 + x^2) from above, and both are limits
        /// from the right. It is the sign the argument less the jump keeps on that side, which
        /// <see cref="SignNear"/> reads off the first derivative that does not vanish, and
        /// <paramref name="atAJump"/> gives the value from it. A two-sided limit is asked of
        /// each side, where the sign is not one sign, and is not answered here.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2266">#2266</a>
        /// <para/>
        /// Null is returned where the sign cannot be read, rather than an unevaluated limit of
        /// the very expression being asked about. The latter is what the inherited default does,
        /// and it does not merely
        /// fail to answer: the two-sided path compares its one-sided results by evaluating them,
        /// evaluating a limit computes it, and computing it arrives back here. The recursion
        /// ends by overflowing the stack, which kills the process rather than raising anything a
        /// caller could catch.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/829">#829</a> is that
        /// fault on these two nodes and
        /// <a href="https://github.com/asc-community/AngouriMath/issues/704">#704</a> was the
        /// same one on <see cref="Signumf"/>.
        /// </remarks>
        private static Entity? LimitOfAStepFunction(Entity argument, Variable x, Entity dist,
            ApproachFrom side, System.Func<Entity, Entity> rebuild, System.Func<Integer, int, Entity> atAJump)
        {
            if (argument.ComputeLimitDivideEtImpera(x, dist, side) is not { } limit)
                return null;
            if (limit.Evaled is not Number value || value.IsNaN)
                return null;
            // An infinity is its own floor and its own ceil, so it is not a jump.
            if (!value.IsFinite)
                return rebuild(limit);
            // Taken componentwise, as the evaluation is, so a jump in either part is a jump --
            // except that a real value's imaginary part is identically zero rather than
            // tending to zero, and the floor of a constant zero is a constant zero. Only a
            // genuinely complex limit has an imaginary part that can arrive at an integer from
            // one side or the other.
            //
            // The Absf and Signumf overrides above read the argument as real-valued along the path.
            // This one asks: an argument that is complex near the destination and real at it is
            // read below by the side its imaginary part arrives from.
            if (value is not Complex { RealPart: var real, ImaginaryPart: var imaginary })
                return null;
            // A real limit of an argument that is not real near the destination has an imaginary
            // part tending to 0, which is a jump of its own: floor(4^((-1)^x)) at 1 from the right
            // tends to 1/4 from below the real line, where every value's floor is -i, and the
            // floor of the limit, 0, was the answer. Where the argument is real near the
            // destination -- every argument this read as real before, sqrt(x) at 4 among them --
            // nothing is added; where it is not, the side the imaginary part arrives from decides
            // the step, and where that is not decided the limit is declined.
            Entity imaginaryStep = Integer.Zero;
            if (value is Real)
            {
                if (ImaginaryStep() is not { } step)
                    return null;
                imaginaryStep = step;
            }
            Entity WithTheImaginaryStep(Entity realAnswer)
                => imaginaryStep is Integer { IsZero: true } ? realAnswer : realAnswer + imaginaryStep * MathS.i;
            if (SitsOnAJump(real))
                return value is Integer jump && SignNear(argument - jump, x, dist, side) is { } arrivesFrom
                    ? WithTheImaginaryStep(atAJump(jump, arrivesFrom))
                    : null;
            if (value is not Real && SitsOnAJump(imaginary))
                return null;
            return WithTheImaginaryStep(rebuild(limit));

            // Real near the destination where it is real at a point just off it on each side
            // approached: realness is not decided for every shape -- x^x is outside what
            // TreeAnalyzer lists -- and a sample only ever sends the limit to the question of the
            // imaginary part's side, or to declining, never to an answer of its own.
            Entity? ImaginaryStep()
            {
                // Decided by structure as well, where the sample has no value: (1 + 1/x)^x at 10^6 is a rational power
                // too large to evaluate, and floor of it at +oo, which is 2, was left unevaluated.
                // https://github.com/asc-community/AngouriMath/issues/2706
                if (Functions.TreeAnalyzer.IsRealValued(argument, x) || IsRealOnTheApproach(argument, x, dist) || IsRealJustOff())
                    return Integer.Zero;
                return SignNear(MathS.Im(argument), x, dist, side) is { } arrivesFrom && arrivesFrom != 0
                    ? atAJump(Integer.Zero, arrivesFrom)
                    : null;
            }

            bool IsRealJustOff()
            {
                var offsets = side switch
                {
                    ApproachFrom.Left => new[] { -1 },
                    ApproachFrom.Right => new[] { 1 },
                    _ => new[] { -1, 1 },
                };
                if (dist == Real.PositiveInfinity || dist == Real.NegativeInfinity)
                    return AtALargeDecimal(dist == Real.PositiveInfinity ? argument : argument.Substitute(x, -x), x) is Real;
                foreach (var offset in offsets)
                    if (argument.Substitute(x, dist + Rational.Create(offset, 1000000)).Evaled is not Real)
                        return false;
                return true;
            }

            static bool SitsOnAJump(Real part) =>
                part is Integer || part.EDecimal.CompareTo(part.EDecimal.Floor()) == 0;
        }

        partial record Floorf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => LimitOfAStepFunction(Argument, x, dist, side, static a => new Floorf(a),
                    static (jump, arrivesFrom) => arrivesFrom > 0 ? jump : jump - 1);
        }

        partial record Ceilf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => LimitOfAStepFunction(Argument, x, dist, side, static a => new Ceilf(a),
                    static (jump, arrivesFrom) => arrivesFrom > 0 ? jump + 1 : jump);
        }

        // round of a real u is floor(u + 1/2) except at a half itself, where it rounds to even:
        // so a half u arrives at from above or below is read as a jump of floor(u + 1/2), one
        // where u stays is round of that half, and the rest is round of the limit. Only where u
        // is real on the approach: off the real line round is taken on each part, and the
        // imaginary part jumps at the halves too. Real on the approach is read by structure as well, as at an
        // infinity, where there is no point just off it: round(x / sqrt(x^2 + 1)) at -oo, which is -1, was left
        // unevaluated, and (1 + round(x / sqrt(x^2 + 1)))^(1/ln(-x)) read as 0^0 was 1 where it is 0.
        // https://github.com/asc-community/AngouriMath/issues/2812
        // https://github.com/asc-community/AngouriMath/issues/2849
        partial record Roundf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => Argument.ContainsNode(x) && (Functions.TreeAnalyzer.IsRealValued(Argument, x) || RealJustOff(Argument, x, dist, side)
                                                || IsRealOnTheApproach(Argument, x, dist))
                    ? LimitOfAStepFunction(Argument + Rational.Create(1, 2), x, dist, side, static a => new Roundf(a - Rational.Create(1, 2)),
                        static (jump, arrivesFrom) => arrivesFrom > 0 ? jump : arrivesFrom < 0 ? jump - 1 : new Roundf(jump - Rational.Create(1, 2)))
                    : null;

            private static bool RealJustOff(Entity argument, Variable x, Entity dist, ApproachFrom side)
                => dist.Evaled is Real { IsFinite: true } at
                    && (side switch { ApproachFrom.Left => new[] { -1 }, ApproachFrom.Right => new[] { 1 }, _ => new[] { -1, 1 } })
                        .All(offset => argument.Substitute(x, at + Rational.Create(offset, 1000000)).Evaled is Real { IsNaN: false });
        }

        partial record Providedf
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                // Where the condition holds near the point, the limit is the expression's, asked whole: the descent
                // alone reads a sum term by term, and the antiderivative of ln(1 + 2x)/(1 + x)^2, which holds the
                // condition 2x + 1 != 0, met +oo - +oo at +oo and was left unevaluated, where without the condition its
                // logarithms are gathered and the limit is 2 ln(2). A smaller question than this one: the condition is
                // gone. https://github.com/asc-community/AngouriMath/issues/2652
                if (Sides(dist, side).All(oneSide => HoldsNear(Predicate, x, dist, oneSide) is true)
                    && ComputeLimit(Expression, x, dist, side) is { } whole)
                    return whole;
                var lim = Expression.ComputeLimitDivideEtImpera(x, dist, side);
                if (lim is null)
                    return null;
                return New(lim, Predicate);
            }
        }

        partial record Piecewise
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
            {
                // Close enough to the destination one case is the whole of the expression, so the
                // limit is that case's limit -- and which case that is is decided the same way
                // evaluation decides it, by the first predicate that holds once every earlier one
                // has failed. A limit of the cases with their predicates carried along was what
                // used to be built here, and it answers nothing: the predicates still speak about
                // x, which the limit has just got rid of.
                foreach (var (expression, predicate) in Cases)
                    switch (HoldsNear(predicate, x, dist, side))
                    {
                        case true: return ComputeLimit(expression, x, dist, side);
                        case false: continue;
                        // A case that may or may not hold near the destination leaves it open
                        // which expression the limit is of, and the ones after it unreachable.
                        default: return null;
                    }
                // Every case fails throughout the neighbourhood, so the expression is undefined
                // on the whole of the way in and there is nothing for it to tend to.
                return MathS.NaN;
            }
        }

        partial record Application
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => null;
        }

        partial record Lambda
        {
            internal override Entity? ComputeLimitDivideEtImpera(Variable x, Entity dist, ApproachFrom side)
                => null;
        }
    }
}
