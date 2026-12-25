//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Exceptions;
using AngouriMath.Core.Multithreading;
using PeterO.Numbers;

namespace AngouriMath.Functions.Algebra
{
    using static Entity;
    using static Entity.Number;
    internal static class LimitSolvers
    {
        internal static Dictionary<EDecimal, Entity>? ParseAsPolynomial(Entity expr, Variable x)
        {
            var children = TreeAnalyzer.GatherLinearChildrenOverSumAndExpand(
                 expr, entity => entity.ContainsNode(x)
            );

            if (children is null)
                return null;

            var monomials = AnalyticalSolving.PolynomialSolver.GatherMonomialInformation
                <EDecimal, TreeAnalyzer.PrimitiveDecimal>(children, x, aPositiveVariable: true);
            if (monomials is null) return null;
            var filteredDictionary = new Dictionary<EDecimal, Entity>();
            foreach (var monomial in monomials)
            {
                var simplified = monomial.Value.InnerSimplified;
                // An infinity is not a coefficient: -oo / x is -oo at every x on the way to +oo,
                // and read as a constant over a line it was answered 0. The descent's
                // AnInfinityTimesASign is what answers it. Nor is a NaN: 1 ^ log(1 - x, x - x) is 1
                // at every point near 1/2, and a coefficient evaluated to NaN answered NaN.
                if (simplified.Evaled is Number { IsFinite: false })
                    return null;
                // A coefficient that is 0 written another way is 0 too: (a + x)^4 - a^4 over x has the
                // constant term -a^4 + a^4, and kept, it read as a constant over a vanishing divisor.
                // https://github.com/asc-community/AngouriMath/issues/2639
                if (simplified != Integer.Zero
                    && LimitFunctional.CancelledDifference(simplified, x) is not (Integer { IsZero: true } or Providedf(Integer { IsZero: true }, _)))
                {
                    filteredDictionary.Add(monomial.Key, simplified);
                }
            }
            return filteredDictionary;
        }
        [ConstantField] private static readonly Real Infinity = Real.PositiveInfinity;
        internal static Entity? SolveBySubstitution(Entity expr, Variable x)
        {
            // The value of an integrand at the destination is not the limit under the integral sign, which Integralf's
            // override decides. https://github.com/asc-community/AngouriMath/issues/3113
            if (expr.Nodes.Any(node => node is Integralf(var integrand, var variable, _) && variable != x && integrand.ContainsNode(x)))
                return null;
            var res = expr.Substitute(x, Infinity);
            // Reading the value at the destination is the limit only where the expression is continuous there, and a step
            // function whose argument arrives on one of its jumps is not: floor(x) - 1 from the left of 0 is floor(-1/t) - 1
            // at t = +oo here, whose -1/oo evaluates to 0, and the floor of that is 0 where it is -1 all the way in. The
            // nodes decline a jump themselves (LimitOfAStepFunction, Signumf's override), and this is where the declined
            // node was answered anyway, as part of the expression it is in.
            // https://github.com/asc-community/AngouriMath/issues/2266
            if (res.Nodes.Any(SitsOnAJump) || expr.Nodes.Any(node => LimitFunctional.JumpsWhereItIsPutIn(node, x, Infinity)))
                return null;
            // Nor where an argument is taken of two infinite parts, whose direction is a comparison of their rates that the
            // arithmetic did not make: arg(-oo - ooi) evaluates to -3 pi/4 whichever way the number points, and
            // -x - i x^2 points along -i. Argf's override reads it from the parts.
            // https://github.com/asc-community/AngouriMath/issues/2841
            if (res.Nodes.Any(static node => node is Argf(var argument) && LimitFunctional.HasNoDirection(argument)))
                return null;
            // Nor where a step's argument is real at the destination and complex just short of it, which the node
            // declines too (LimitOfAStepFunction): x / floor(arcsin(x)) at 1 from the right is x / floor(arcsin(1 + 1/t))
            // here, whose arcsin(1) = pi/2 has the floor 1, where the floor all the way in is 1 - i, and the quotient was
            // answered 1 where it is (1 + i)/2.
            if (expr.Nodes.Any(node => node is Floorf or Ceilf or Roundf && node.ContainsNode(x)
                    && IsComplexJustShortOfInfinity(node.DirectChildren[0], x)))
                return null;
            if (expr.Nodes.Any(node => ReadsAPartAnInfinityDropped(node, x)))
                return null;
            // Nor 0 to a power that moves, which is 0 or has no value near the point by the exponent's sign, and not the
            // power of 0 its value there is: 0^(-1/x) here is 0^0, 1, and has no value for any x > 0. Powf's override
            // reads it from that sign. https://github.com/asc-community/AngouriMath/issues/2859
            if (expr.Nodes.Any(node => node is Powf(var @base, var exponent)
                    && !@base.ContainsNode(x) && exponent.ContainsNode(x) && @base.Evaled is Complex { IsZero: true }))
                return null;
            if (res.Evaled is Complex limit)
            {
                MultithreadingFunctional.ExitIfCancelled();
                if (limit == Real.NaN) return null;
                // Nor where a logarithm's argument, or a power's base, arrives on the cut off the
                // real line, where the value there is the limit from above and not from below.
                // https://github.com/asc-community/AngouriMath/issues/2266
                if (expr.Nodes.Any(node => LimitFunctional.TakesItsValueOnACut(node, x, Infinity))) return null;
                // Reading the value at the destination is the limit only where the expression
                // is continuous there, and an indeterminate form is exactly where it is not.
                // Every other one of them already declines on the line above, because this
                // library's arithmetic answers 0 * oo, oo - oo, oo / oo and 0^0 with NaN. The
                // two power forms do not: (+oo)^0 and 1^oo evaluate to 1 -- the same
                // convention SymPy and IEEE 754's pow use, and not one this touches -- so a
                // limit that assembled one of them read that 1 off as its answer, and
                // lim x->+oo (x!)^(1/x) came back 1 where it is +oo.
                // https://github.com/asc-community/AngouriMath/issues/754
                if (LimitFunctional.HoldsAnIndeterminatePowerForm(res)) return null;
                // Nor 0 times what may be infinite and has no number for its value, which evaluates to 0: (x + a) * (1/x)
                // is (+oo + a) * 0 here, and is 1. https://github.com/asc-community/AngouriMath/issues/3061
                if (LimitFunctional.HoldsZeroTimesWhatMayBeInfinite(res)) return null;
                // Nor an infinity whose direction the values on the way do not point in: the value at the destination drops
                // the bounded part an infinity there has, and a function of it turns that part into a direction.
                // sin(arctan(-i + x^2)) at 0 is sin(arctan(-i)) here, sin(-ooi), which is -ooi, where it grows along
                // e^(-i pi/4). https://github.com/asc-community/AngouriMath/issues/2807
                if (!limit.IsFinite && LimitFunctional.PointsOffTheAxisOf(expr, x, limit)) return null;
                // Nor an infinity reached through an exponential whose exponent has an imaginary part that is not known to
                // settle: that part is the direction, and the value at the destination drops it. e^(x ln(ln(-x))) + x^2 here
                // is e^(+oo ln(ln(-oo))), +oo, where the exponent's imaginary part is about pi x / ln(x) and the sum turns
                // round without a direction. https://github.com/asc-community/AngouriMath/issues/2895
                if (!limit.IsFinite && expr.Nodes.Any(node => Gruntz.HasAnExponentThatMayTurn(node, x))) return null;
                // An infinite real part beside a finite imaginary one is that real infinity: the imaginary part stays
                // bounded while the modulus grows. Beside an infinite imaginary part it says nothing, since which of
                // the two dominates is a comparison of rates the arithmetic did not make: i x + ln(x) is +oo + +ooi
                // here, and it was answered +oo where it is +ooi.
                // https://github.com/asc-community/AngouriMath/issues/2707
                if (!limit.RealPart.IsFinite)
                    return limit.ImaginaryPart.IsFinite ? limit.RealPart : null;
                if (limit == Integer.Zero) return limit;

                // An arcsine or arccosine of an infinity is the angle it tends to, which is what it evaluates to, written
                // as that angle: arcsin(abs(x)) - exp(-x) at +oo is pi/2 - ooi, where it was left as arcsin(+oo).
                return res.Nodes.Any(static node => node is Arcsinf or Arccosf)
                    ? res.Replace(static node => node is Arcsinf or Arccosf
                                                 && LimitFunctional.InverseTrigonometryAtInfinity(node, node.DirectChildren[0]) is { } angle
                                                 ? angle : node)
                    : res;
            }
            return null;
        }

        /// <summary>
        /// Whether <paramref name="node"/> is a real part, an imaginary part or an argument whose argument tends to an
        /// infinity on an axis, whose value has dropped the bounded part that node reads, and is not known to be real
        /// on the way.
        /// </summary>
        /// <remarks>
        /// An infinity on an axis keeps the direction of the growing part and nothing of the other: <c>ln(-1/t)/2</c> at
        /// <c>+oo</c> is <c>-ln(t)/2 + i pi/2</c>, which evaluates to <c>-oo</c>, so <c>Im</c> of it read 0 where it is
        /// <c>pi/2</c>, and <c>Im(ln(sqrt(x)))</c> at 0 from the left was 0. Likewise <c>Re</c> of an imaginary infinity
        /// reads 0, and <c>arg</c> of <c>-oo</c> reads <c>pi</c>, where below the axis it tends to <c>-pi</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2806
        /// </remarks>
        private static bool ReadsAPartAnInfinityDropped(Entity node, Variable x)
        {
            if (node is not (Imf or Ref or Argf) || node.DirectChildren[0] is not { } argument || !argument.ContainsNode(x)
                || argument.Substitute(x, Infinity).Evaled is not Complex { IsFinite: false, IsNaN: false } value)
                return false;
            var dropsIt = node switch
            {
                Imf => !value.RealPart.IsFinite && value.ImaginaryPart.IsZero,
                Ref => value.RealPart.IsFinite,
                _ => value is Real { IsNegative: true }
            };
            return dropsIt && !LimitFunctional.IsRealOnTheApproach(argument, x, Infinity)
                   && !IsRealNear(argument, x, Infinity, AngouriMath.Core.ApproachFrom.Left);
        }

        /// <summary>Whether <paramref name="argument"/> is real at +oo and not at a large finite point short of it.</summary>
        private static bool IsComplexJustShortOfInfinity(Entity argument, Variable x)
            => argument.Substitute(x, Infinity).Evaled is Real { IsNaN: false }
               && LimitFunctional.AtALargeDecimal(argument, x) is Complex and not Real;

        /// <summary>
        /// Whether <paramref name="node"/> is a step function, or an arccotangent, whose argument evaluates to one of its jumps: an integer for
        /// <c>floor</c> and <c>ceil</c>, a half-integer for <c>round</c>, 0 for <c>sgn</c> and <c>arccot</c>. Taken on the real part, and on the
        /// imaginary part of a value that is not real, as LimitOfAStepFunction takes it.
        /// </summary>
        private static bool SitsOnAJump(Entity node)
        {
            static bool Whole(Real part) => part is Integer || part.EDecimal.IsFinite && part.EDecimal.CompareTo(part.EDecimal.Floor()) == 0;
            static bool OnAJump(Entity argument, System.Func<Real, bool> jump)
                => argument.Evaled is Complex { RealPart: var real, ImaginaryPart: var imaginary } value
                   && (jump(real) || value is not Real && jump(imaginary));
            return node switch
            {
                Floorf(var argument) => OnAJump(argument, Whole),
                Ceilf(var argument) => OnAJump(argument, Whole),
                Roundf(var argument) => OnAJump(argument, part => Whole((Real)(part + Rational.Create(1, 2)).Evaled)),
                Signumf(var argument) => argument.Evaled is Complex { IsZero: true },
                // The arccotangent is arctan(1/t), with range (-pi/2, pi/2], and jumps at 0 from -pi/2 to pi/2:
                // arccot(-0.001) = -1.5698, arccot(0) = pi/2. Its override answers it from the side.
                Arccotanf(var argument) => argument.Evaled is Complex { IsZero: true },
                _ => false,
            };
        }

        internal static Entity? SolveAsPolynomial(Entity expr, Variable x)
        {
            if (ParseAsPolynomial(expr, x) is { } mono)
            {
                MultithreadingFunctional.ExitIfCancelled();
                var maxPower = mono.Keys.Max() ?? throw new AngouriBugException("No null expected");
                return
                    maxPower.IsZero
                    ? mono[maxPower]
                    : maxPower.IsNegative
                    ? 0
                    : mono[maxPower].Evaled is Complex power
                    ? Infinity * power
                    : Infinity * mono[maxPower];
            }
            else return null;
        }

        internal static Entity? SolvePolynomialDivision(Entity expr, Variable x)
        {
            if (expr is Divf(var P, var Q))
            {
                var monoP = ParseAsPolynomial(P, x);
                var monoQ = ParseAsPolynomial(Q, x);

                if (monoP is { } && monoQ is { })
                {
                    var maxPowerP = monoP.Keys.Max() ?? throw new AngouriBugException("No null expected");
                    var maxPowerQ = monoQ.Keys.Max() ?? throw new AngouriBugException("No null expected");
                    MultithreadingFunctional.ExitIfCancelled();
                    var maxTermP = monoP[maxPowerP];
                    var maxTermQ = monoQ[maxPowerQ];
                    if (maxPowerP.CompareTo(maxPowerQ) > 0)
                    {
                        var term = maxTermP / maxTermQ;
                        if (term.Evaled is Number eval)
                        {
                            var result = Infinity * eval;
                            return result == Real.NaN ? null : (Entity)result;
                        }
                        else return Infinity * term;
                    }
                    else if (maxPowerP.CompareTo(maxPowerQ) == 0)
                    {
                        MultithreadingFunctional.ExitIfCancelled();
                        var termPSimplified = maxTermP.InnerSimplified;
                        var termQSimplified = maxTermQ.InnerSimplified;
                        return termPSimplified / termQSimplified;
                    }
                    // Not where the divisor's leading coefficient is 0 for some values of the other symbols, and a lower
                    // power leads for those: x / ((sqrt(a^2) - abs(a)) x^2 + x) at +oo is 1 for every real a.
                    // https://github.com/asc-community/AngouriMath/issues/3068
                    else return LimitFunctional.MayVanishForSomeParameters(maxTermQ) ? null : 0;
                }
            }
            return null;
        }

        internal static Entity? SolveAsLogarithm(Entity expr, Variable x)
        {
            if (expr is Logf(var logBase, var logArgument))
            {
                if (logBase.ContainsNode(x))
                    return SolveAsLogarithmDivision(MathS.Ln(logArgument) / MathS.Ln(logBase), x);
                else
                {
                    MultithreadingFunctional.ExitIfCancelled();
                    var innerLimit = LimitFunctional.ComputeLimit(logArgument, x, Real.PositiveInfinity);
                    if (innerLimit is null) return null;
                    if (LimitFunctional.ArrivesOnTheCutOffTheRealLine(logArgument, innerLimit, x, Real.PositiveInfinity)) return null;
                    // do same as wolframalpha: https://www.wolframalpha.com/input/?i=ln%28-inf%29
                    if (innerLimit == Real.NegativeInfinity) return Real.PositiveInfinity;
                    if (innerLimit == Real.PositiveInfinity) return Real.PositiveInfinity;
                    if (innerLimit == Integer.Zero) return Real.NegativeInfinity;
                    return MathS.Log(logBase, innerLimit);
                }
            }
            else return null;
        }

        /// <summary>
        /// The squeeze theorem, in the one shape that does not need the bounded factor's own
        /// limit: a factor bounded near the destination times one that vanishes there tends to
        /// zero, however wildly the bounded one oscillates. Also written as a quotient, where a
        /// bounded dividend over a diverging divisor is the same statement.
        /// </summary>
        /// <remarks>
        /// Every other rule reads a limit as a value -- the descent puts each part's own limit in
        /// place of the part, l'Hopital's rule wants a determinate quotient, Gruntz compares rates
        /// of growth. <c>sin(x)</c> has no limit at infinity, so each of them correctly declines
        /// and the product is left indeterminate in the shape <c>(no limit) * 0</c>. What the
        /// theorem needs of the factor is not its limit but its boundedness, which is a weaker
        /// fact and one that can be read off the shape --
        /// https://github.com/asc-community/AngouriMath/issues/723.
        /// </remarks>
        internal static Entity? SolveAsBoundedTimesVanishing(Entity expr, Variable x)
        {
            switch (expr)
            {
                case Mulf(var multiplier, var multiplicand):
                    if (IsBoundedAtInfinity(multiplier, x) && VanishesAtInfinity(multiplicand, x))
                        return Integer.Zero;
                    if (IsBoundedAtInfinity(multiplicand, x) && VanishesAtInfinity(multiplier, x))
                        return Integer.Zero;
                    return null;
                case Divf(var dividend, var divisor):
                    if (IsBoundedAtInfinity(dividend, x) && DivergesAtInfinity(divisor, x))
                        return Integer.Zero;
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>
        /// The other shapes the squeeze theorem's premise settles, where the bounded part is also
        /// kept away from 0, or is a term rather than a factor: a part vanishing over one bounded
        /// away from 0 tends to 0, a part diverging times or over one bounded away from 0 diverges
        /// with the sign the product takes, and a diverging term beside a bounded one diverges.
        /// </summary>
        /// <remarks>
        /// <c>e^x / e^(cos(x))</c> at -oo is 0, and was answered NaN: the descent put
        /// <c>e^(cos(x))</c>'s own limit, which does not exist, in place of the divisor, and a
        /// quotient of a limit and no limit read as no limit. The divisor has no limit and still
        /// lies in <c>[1/e, e]</c> all the way in, which is all the quotient needs of it. The
        /// bound is read off the shape (<see cref="Enclosure"/>), never off sampled values, and
        /// where the enclosure reaches 0 nothing is claimed: <c>x / (1 + cos(x))</c> stays
        /// unanswered, as it has poles all the way in.
        /// </remarks>
        internal static Entity? SolveWithABoundedPart(Entity expr, Variable x)
        {
            // Not over an expression with an infinity or a NaN written in it. Such a part "diverges"
            // only because the infinity is already there: tanh(log(x + 1, 0)) at -1 from the right
            // reaches e^(+oo / ln(x)) - 1, which the descent answers +oo, and its quotient by
            // e^(+oo / ln(x)) + 1, read as +oo / +oo, was answered 0 where the values settle at 1.
            if (expr.Nodes.Any(static node => node is Number { IsFinite: false }))
                return null;
            switch (expr)
            {
                case Mulf(var multiplier, var multiplicand):
                    return DivergingTimesAwayFromZero(multiplicand, multiplier, x)
                        ?? DivergingTimesAwayFromZero(multiplier, multiplicand, x);
                case Divf(var dividend, var divisor):
                    if (SignAwayFromZero(divisor, x) is not { } divisorSign)
                        return null;
                    // Only a real-valued dividend: 0 swallows a side that is not real, which has no
                    // limit under the convention x^x at 0 is held to. sinh(-1) (x^x - 1) at 0 is read
                    // from the left as ((-1/x)^(-1/x) - 1) (1 - e^2) / e, and came to 0 two-sided.
                    if (IsRealValued(dividend, x) && VanishesAtInfinity(dividend, x))
                        return Integer.Zero;
                    return InfinityAtInfinity(dividend, x) is { } dividendInfinity
                        ? Signed(dividendInfinity, divisorSign)
                        : null;
                case Sumf(var augend, var addend):
                    return DivergingBesideBounded(augend, addend, x, 1)
                        ?? DivergingBesideBounded(addend, augend, x, 1);
                case Minusf(var minuend, var subtrahend):
                    return DivergingBesideBounded(minuend, subtrahend, x, 1)
                        ?? DivergingBesideBounded(subtrahend, minuend, x, -1);
                default:
                    return null;
            }

            static Entity? DivergingTimesAwayFromZero(Entity diverging, Entity bounded, Variable x)
                => SignAwayFromZero(bounded, x) is { } sign && InfinityAtInfinity(diverging, x) is { } infinity
                    ? Signed(infinity, sign)
                    : null;

            // The diverging part, taken with the sign it carries in the sum, beside a bounded one.
            static Entity? DivergingBesideBounded(Entity diverging, Entity bounded, Variable x, int sign)
                => diverging.ContainsNode(x) && Enclosure(bounded, x) is { } && InfinityAtInfinity(diverging, x) is { } infinity
                    ? Signed(infinity, sign)
                    : null;

            static Entity Signed(Real infinity, int sign)
                => (infinity == Real.PositiveInfinity) == (sign > 0) ? Real.PositiveInfinity : Real.NegativeInfinity;
        }

        /// <summary>
        /// The sign of an expression whose <see cref="Enclosure"/> excludes 0, or
        /// <see langword="null"/> where it does not or there is none. A constant counts:
        /// x - cos(x) at -oo is read at +oo as -1 * (x + cos(x)).
        /// </summary>
        private static int? SignAwayFromZero(Entity expr, Variable x)
            => Enclosure(expr, x) is var (low, high)
                ? low > 0 ? 1 : high < 0 ? -1 : null
                : null;

        /// <summary>
        /// The real infinity the expression tends to, where it is real on the way in, or
        /// <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// Real on the way in, and not only in its limit: a side on which the expression is not
        /// real has no limit under the convention x^x at 0 is held to, and a bounded part beside
        /// it must not give it one. tanh(x^cos(2)) at 0 from the left is read at +oo through
        /// (-1/x)^cos(2), complex for every x, and came to 1, and two-sided to 1 where it is NaN.
        /// </remarks>
        private static Real? InfinityAtInfinity(Entity expr, Variable x)
            => IsRealNearInfinity(expr, x)
               && LimitFunctional.ComputeLimit(expr, x, Real.PositiveInfinity) is { } limit
               && limit.Evaled is Real { IsFinite: false, IsNaN: false } infinity
                ? infinity
                : null;

        /// <summary>
        /// Whether the expression is real for every large enough x: real wherever it is defined,
        /// or real where the bases of its roots and the arguments of its logarithms are positive,
        /// and each of those tends to a positive number or to +oo. One tending to 0 is declined,
        /// since it says nothing about the side it arrives from.
        /// </summary>
        private static bool IsRealNearInfinity(Entity expr, Variable x)
            => IsRealValued(expr, x)
               || TreeAnalyzer.WhereRealValued(expr, x) is { } where
                  && where.Nodes.OfType<Greaterf>().ToList() is { Count: > 0 } conditions
                  && conditions.All(condition =>
                      LimitFunctional.ComputeLimit(condition.Left, x, Real.PositiveInfinity) is { } limit
                      && limit.Evaled is Real { IsNaN: false, IsPositive: true, IsZero: false });

        /// <summary>
        /// An interval the expression stays within for every real x, read off its shape: a
        /// sine, a cosine, a sign and an error function of a real argument lie in [-1, 1], an
        /// arctangent and an arccotangent in [-pi/2, pi/2], a positive constant to a power is
        /// monotone in the power, and sums, differences, products, quotients by an interval
        /// without 0, moduli and positive whole powers combine intervals. <see langword="null"/>
        /// for any other shape, including anything an x appears in bare: nothing is sampled.
        /// </summary>
        /// <remarks>
        /// In doubles, and widened outward by a relative 1e-12 at every step, so that rounding
        /// can only make the interval larger: 1 + cos(x) comes out reaching just below 0, and so
        /// is not taken to be bounded away from it, which it is not.
        /// </remarks>
        private static (double Low, double High)? Enclosure(Entity expr, Variable x)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled is Real { IsFinite: true, IsNaN: false } value
                    ? Widened(value.AsDouble(), value.AsDouble())
                    : null;
            switch (expr)
            {
                case Sinf or Cosf or Signumf or Erff when IsRealValued(expr.DirectChildren[0], x):
                    return (-1, 1);
                case Arctanf or Arccotanf when IsRealValued(expr.DirectChildren[0], x):
                    return Widened(-System.Math.PI / 2, System.Math.PI / 2);
                // A remainder lies between 0 and its divisor, and a bracket is 0 or 1 where its statement is one about
                // real numbers. https://github.com/asc-community/AngouriMath/issues/3162
                case Modf(var dividend, var modulus) when !modulus.ContainsNode(x) && IsRealValued(dividend, x):
                    return modulus.Evaled is Real { IsFinite: true, IsNaN: false, IsZero: false } period
                        ? Widened(System.Math.Min(period.AsDouble(), 0), System.Math.Max(period.AsDouble(), 0)) : null;
                case Iversonf(var statement) when IsAStatementAboutReals(statement):
                    return (0, 1);
                case Absf(var argument):
                    if (Enclosure(argument, x) is not var (low, high))
                        return null;
                    return Widened(low > 0 ? low : high < 0 ? -high : 0, System.Math.Max(System.Math.Abs(low), System.Math.Abs(high)));
                case Sumf(var augend, var addend):
                    if (Enclosure(augend, x) is not var (augendLow, augendHigh) || Enclosure(addend, x) is not var (addendLow, addendHigh))
                        return null;
                    return Widened(augendLow + addendLow, augendHigh + addendHigh);
                case Minusf(var minuend, var subtrahend):
                    if (Enclosure(minuend, x) is not var (minuendLow, minuendHigh) || Enclosure(subtrahend, x) is not var (subtrahendLow, subtrahendHigh))
                        return null;
                    return Widened(minuendLow - subtrahendHigh, minuendHigh - subtrahendLow);
                case Mulf(var multiplier, var multiplicand):
                    return Enclosure(multiplier, x) is { } left && Enclosure(multiplicand, x) is { } right
                        ? Product(left, right) : null;
                case Divf(var dividend, var divisor):
                    if (Enclosure(dividend, x) is not { } over || Enclosure(divisor, x) is not var (divisorLow, divisorHigh)
                        || divisorLow <= 0 && divisorHigh >= 0)
                        return null;
                    return Product(over, Widened(1 / divisorHigh, 1 / divisorLow));
                // e^g, and any positive constant to a power, is monotone in the power.
                case Powf(var @base, var exponent) when !@base.ContainsNode(x):
                    if (@base.Evaled is not Real { IsFinite: true, IsPositive: true } positive
                        || Enclosure(exponent, x) is not var (exponentLow, exponentHigh))
                        return null;
                    var (atLow, atHigh) = (System.Math.Pow(positive.AsDouble(), exponentLow), System.Math.Pow(positive.AsDouble(), exponentHigh));
                    return IsAFiniteDouble(atLow) && IsAFiniteDouble(atHigh)
                        ? Widened(System.Math.Min(atLow, atHigh), System.Math.Max(atLow, atHigh)) : null;
                case Powf(var @base, Integer { EInteger: var power }) when power.Sign > 0 && power.CompareTo(64) <= 0:
                    if (Enclosure(@base, x) is not { } baseEnclosure)
                        return null;
                    var result = baseEnclosure;
                    for (var i = 1; i < power.ToInt32Checked(); i++)
                        result = Product(result, baseEnclosure);
                    return IsAFiniteDouble(result.Low) && IsAFiniteDouble(result.High) ? result : null;
                default:
                    return null;
            }

            // Not a divisibility or a congruence, which has no truth value off the whole numbers.
            bool IsAStatementAboutReals(Entity statement)
                => statement switch
                {
                    Notf or Andf or Orf => statement.DirectChildren.All(IsAStatementAboutReals),
                    Lessf or LessOrEqualf or Greaterf or GreaterOrEqualf or Equalsf => statement.DirectChildren.All(side => IsRealValued(side, x)),
                    Set.Inf(var element, var set) => IsRealValued(element, x) && !set.ContainsNode(x),
                    _ => false
                };

            // double.IsFinite is not on netstandard2.0, which the library ships.
            static bool IsAFiniteDouble(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

            static (double Low, double High) Product((double Low, double High) left, (double Low, double High) right)
            {
                var corners = new[] { left.Low * right.Low, left.Low * right.High, left.High * right.Low, left.High * right.High };
                return Widened(corners.Min(), corners.Max());
            }

            static (double Low, double High) Widened(double low, double high)
                => (low - 1e-12 * (1 + System.Math.Abs(low)), high + 1e-12 * (1 + System.Math.Abs(high)));
        }

        /// <summary>
        /// That a sine or a cosine has no limit where its argument grows without bound: it takes
        /// every value in its range infinitely often on the way in and settles on none of them.
        /// </summary>
        /// <remarks>
        /// NaN is the claim that there is no limit, which is a different and stronger statement
        /// than leaving the node unevaluated -- that one says only that none of the rules found
        /// one. The distinction is worth making where it can be: it is the one this library draws
        /// between a limit it has decided against and a limit it has not reached.
        /// <para/>
        /// Only for a real argument, as with boundedness above, and for the same reason:
        /// sin(i * t) diverges rather than oscillating. And for one that takes every value on the way, or every whole
        /// number: pi * floor(x) jumps from one multiple of pi to the next, at each of which the sine is 0.
        /// https://github.com/asc-community/AngouriMath/issues/3206
        /// </remarks>
        internal static Entity? SolveAsOscillationWithoutLimit(Entity expr, Variable x)
            => expr is Sinf or Cosf
               && IsRealValued(expr.DirectChildren[0], x)
               && (!LimitFunctional.HasAStep(expr.DirectChildren[0], x) || IsARationalMultipleOfAStep(expr.DirectChildren[0], x))
               && DivergesAtInfinity(expr.DirectChildren[0], x)
                ? Real.NaN
                : null;

        /// <summary>
        /// Whether <paramref name="argument"/> is a rational number times the floor, ceil or round of something without a
        /// step in it, and terms free of <paramref name="x"/> or tending to a number. Where that grows without bound the step
        /// takes every whole number from some one on, and the sines of n q + d have no limit for a rational q other than 0,
        /// pi being irrational, nor where d tends to a number.
        /// </summary>
        private static bool IsARationalMultipleOfAStep(Entity argument, Variable x)
        {
            var terms = Sumf.LinearChildren(argument).Where(term => term.ContainsNode(x)).ToList();
            return terms.Count(IsAMultiple) == 1
                   && terms.All(term => IsAMultiple(term)
                                        || LimitFunctional.ComputeLimit(term, x, Real.PositiveInfinity)?.Evaled is Complex { IsFinite: true });

            bool IsAMultiple(Entity term)
            {
                var factors = Mulf.LinearChildren(term);
                var steps = factors.Where(factor => factor.ContainsNode(x)).ToList();
                return steps.Count == 1 && steps[0] is (Floorf or Ceilf or Roundf) && !LimitFunctional.HasAStep(steps[0].DirectChildren[0], x)
                       && factors.All(factor => ReferenceEquals(factor, steps[0]) || factor.Evaled is Rational);
            }
        }

        /// <summary>
        /// A step function of an unbounded argument times a factor that vanishes: the limit of
        /// <c>f * floor(g)</c> is the limit of <c>f * g</c>, and the same for <c>ceil</c> and
        /// <c>round</c>.
        /// </summary>
        /// <remarks>
        /// <c>floor(g) = g - r</c> with <c>0 &lt;= r &lt; 1</c> wherever <c>g</c> is real, <c>ceil(g) = g + r</c>
        /// with the same bound, and <c>round(g)</c> is within 1/2 of <c>g</c>. So
        /// <c>f * floor(g) - f * g</c> is <c>f</c> times something bounded by 1, which tends to 0
        /// wherever <c>f</c> does, and the two products have the same limit, a value or an
        /// infinity alike. Assumed, and checked: <c>g</c> is real-valued, and the other factors
        /// tend to 0. Nothing is assumed of <c>g</c>'s limit, which is the point -- the descent
        /// puts each part's own limit in place of the part, so <c>x floor(2/x)</c> at 0 was read
        /// as <c>0 * floor(+oo)</c>, a form it cannot settle, where it is 2 from either side.
        /// <para/>
        /// Only a limit is taken from it. A <c>NaN</c> for <c>f * g</c> would say the same of the
        /// step, but inside the machinery <c>NaN</c> can also be a form nothing read, so it is left
        /// to the rules that already decide those.
        /// </remarks>
        internal static Entity? SolveAsAStepOfAnUnboundedArgument(Entity expr, Variable x)
        {
            if (expr is not (Mulf or Divf) || !expr.Nodes.Any(static node => node is Floorf or Ceilf or Roundf))
                return null;
            var factors = Mulf.LinearChildren(expr);
            for (var i = 0; i < factors.Count; i++)
            {
                if (factors[i] is not (Floorf or Ceilf or Roundf) || !factors[i].ContainsNode(x))
                    continue;
                var argument = factors[i].DirectChildren[0];
                if (!IsRealValued(argument, x))
                    continue;
                var rest = factors.Where((_, j) => j != i).Aggregate((Entity)Integer.One, static (product, factor) => product * factor);
                if (!rest.ContainsNode(x) || !VanishesAtInfinity(rest, x))
                    continue;
                if (LimitFunctional.ComputeLimit((rest * argument).InnerSimplified, x, Real.PositiveInfinity) is { } limit
                    && limit.Evaled != MathS.NaN)
                    return limit;
            }
            return null;
        }

        [System.ThreadStatic] private static bool readingTheLogarithmOfAProduct;

        /// <summary>
        /// A product or a quotient of powers with a symbol in them, <c>c f^p g^q</c>, as <c>c e^(p ln f + q ln g)</c>, by the
        /// limit of that exponent; or, where the powers are of one base, as <c>c f^(p + q)</c>. So is one the simplification
        /// has gathered into a single power, as <c>e^(a ln(x)) e^(-x)</c> into <c>e^(a ln(x) - x)</c>.
        /// </summary>
        /// <remarks>
        /// Where the exponent tends to -oo the product tends to 0 whatever the bases, since its modulus is e to the
        /// exponent's real part. Anything else is read only where each base is positive on the way: a^x / 2^x is 0 at
        /// a = -1, where e^(x (ln(a) - ln(2))) at +oo has no value. x^a / x at +oo is x^(a - 1), +oo ^ (a - 1), and
        /// x^a e^(-x) is 0 for every a, a ln(x) - x being -oo: taken a factor at a time, both are +oo ^ a * 0. Without a
        /// symbol the simplification gathers the powers.
        /// https://github.com/asc-community/AngouriMath/issues/3061
        /// </remarks>
        internal static Entity? SolveByTheLogarithmOfAProductOfPowers(Entity expr, Variable x, bool isAGatheredProduct)
        {
            if (readingTheLogarithmOfAProduct || LimitFunctional.IsDifferentiatingAQuotient
                || expr is not (Mulf or Divf) && !isAGatheredProduct || !expr.Vars.Any(variable => variable != x))
                return null;
            Entity coefficient = Integer.One, exponent = Integer.Zero, powers = Integer.Zero;
            Entity? sharedBase = null;
            var (count, ofOneBase, arePositive, hasASymbol) = (0, true, true, false);
            foreach (var factor in Mulf.LinearChildren(expr))
            {
                if (!factor.ContainsNode(x))
                {
                    coefficient *= factor;
                    continue;
                }
                var (@base, power) = AsAPower(LimitFunctional.AsAPowerOfTheVariable(factor, x));
                if (@base.ContainsNode(x))
                {
                    if (@base != x && !LimitFunctional.IsEventuallyPositive(@base, x, Infinity))
                        return null;
                }
                else
                    arePositive &= @base.Evaled is Real { IsPositive: true };
                count++;
                // A symbol added to the base, as in (x! + a) / e^x, leaves the product as it is without one.
                hasASymbol |= power.Vars.Any(variable => variable != x) || !@base.ContainsNode(x) && @base.Evaled is not Number;
                ofOneBase &= sharedBase is null || sharedBase == @base;
                sharedBase = @base;
                powers += power;
                exponent += @base == MathS.e ? power : power * MathS.Ln(@base);
            }
            if (count < 2 && !isAGatheredProduct || !hasASymbol || sharedBase is null)
                return null;
            readingTheLogarithmOfAProduct = true;
            try
            {
                if (LimitFunctional.ComputeLimit(exponent.InnerSimplified, x, Infinity) is not { } limit
                    || limit.ContainsNode(x) || limit.Evaled is Number { IsNaN: true } || limit.Nodes.Any(static node => node is Limitf))
                    return null;
                if (limit.Evaled == Real.NegativeInfinity)
                    return Integer.Zero;
                if (!arePositive)
                    return null;
                if (limit.Evaled == Real.PositiveInfinity)
                    return coefficient == Integer.One ? limit : (Infinity * coefficient).InnerSimplified;
                return (ofOneBase
                    ? LimitFunctional.ComputeLimit(coefficient * MathS.Pow(sharedBase, powers.InnerSimplified), x, Infinity)
                    : coefficient * MathS.Pow(MathS.e, limit))?.InnerSimplified;
            }
            finally { readingTheLogarithmOfAProduct = false; }

            static (Entity Base, Entity Power) AsAPower(Entity factor)
            {
                Entity power = Integer.One;
                // (f^p)^n is f^(p n) for a whole n.
                while (factor is Powf(var inner, var exponent) && (power == Integer.One || power is Integer))
                    (factor, power) = (inner, (exponent * power).InnerSimplified);
                return (factor, power);
            }
        }

        /// <summary>
        /// 0, provided the modulus vanishes, for a product, a quotient or a sum that holds a power of the variable, or of what
        /// vanishes at the destination, with a symbol in its exponent; or <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// With <c>t = x - c</c> at a point <c>c</c>, and <c>t = x</c> at an infinity, the modulus of each factor is
        /// <c>|t|^Re(m)</c> for an order <c>m</c>, up to a factor bounded on both sides and a power of <c>ln|t|</c>:
        /// <c>|t^p| = |t|^Re(p) e^(-Im(p) arg(t))</c>, whose second factor is bounded whatever the sign of <c>t</c>. The
        /// orders of the factors add, and every power outgrows a logarithm's, so the product tends to 0 where the real part
        /// of the sum is positive, or negative at an infinity. Only the modulus is read: no powers are merged, which is
        /// another number for a negative <c>t</c>. A sum tends to 0 where each of its terms does. A factor at a time,
        /// <c>x x^b</c> at 0 asks <c>Re(b) > 0</c>, where <c>Re(b) > -1</c> is enough, and <c>x^a ln(x)</c> is <c>0 * (-oo)</c>.
        /// <para/>
        /// With <paramref name="isFirst"/> it is read before the other rules: the limit asked for, <paramref name="isAskedFor"/>,
        /// whose answer the others may still replace, what holds a logarithm, and, for a step of another limit, a product at
        /// a point. A quotient in such a step is read after the rules that write <c>x^a / x^b</c> at 0 as
        /// <c>(+oo)^(b - a)</c>, which holds where the quotient grows too.
        /// https://github.com/asc-community/AngouriMath/issues/3137
        /// https://github.com/asc-community/AngouriMath/issues/3141
        /// </remarks>
        internal static Entity? SolveByTheOrdersOfTheFactors(Entity expr, Variable x, Entity dest, ApproachFrom side, bool isFirst, bool isAskedFor = false)
        {
            if (expr is not (Mulf or Divf or Sumf or Minusf) || !HoldsASymbolicPower(expr, x)
                || !isFirst && LimitFunctional.IsDifferentiatingAQuotient || LimitFunctional.LeavingOutTheOrders)
                return null;
            Entity coefficient = Integer.One;
            var varying = new List<Entity>();
            foreach (var factor in Mulf.LinearChildren(expr))
                if (factor.ContainsNode(x))
                    varying.Add(factor);
                else
                    coefficient *= factor;
            if (coefficient.Evaled is Number { IsFinite: false })
                return null;
            if (varying is { Count: 1 } && varying[0] is Sumf or Minusf)
            {
                if ((isFirst || !dest.IsFinite)
                    && !Sumf.LinearChildren(varying[0]).Any(term => HoldsASymbolicPower(term, x) && HoldsALogarithmAsAFactor(term, x)))
                    return null;
            }
            else if (!HoldsALogarithmAsAFactor(expr, x) && !isAskedFor
                // A step at an infinity is left as (+oo)^a, which has a value where it grows as well.
                && (!dest.IsFinite || isFirst && (expr is Divf && Entity.limitsBeingTaken <= 1
                                                  || varying.Any(static factor => factor is Powf(_, Real { IsNegative: true })))))
                return null;
            // On the symbols, for the orders to be what they are read as.
            var conditions = new List<Entity>();
            var isOutgrown = varying.RemoveAll(factor => VanishesPastEveryPower(factor, x, dest, side)) > 0;
            if (OrdersAt(varying.Aggregate((Entity)Integer.One, static (left, right) => left * right), x, dest, side, conditions) is not var (orders, _))
                return null;
            foreach (var order in orders)
            {
                if (isOutgrown)
                    break;
                var exponent = Gathered(order);
                if (exponent.Evaled is Complex { RealPart: var real })
                {
                    if (dest.IsFinite ? real.IsPositive : real.IsNegative)
                        continue;
                    // x^a x^(-a) ln(x), whose powers are 1 for a positive x and leave the limit to the rest.
                    return real.IsZero && (dest.IsFinite ? dest.Evaled is Complex { IsZero: true } && side is ApproachFrom.Right : dest.Evaled == Real.PositiveInfinity)
                           && WithThePowersOfAPositive(expr, x).InnerSimplified is var rest && !HoldsASymbolicPower(rest, x)
                        ? LimitFunctional.ComputeLimit(rest, x, dest, side) : null;
                }
                conditions.Add(dest.IsFinite ? new Ref(exponent) > 0 : new Ref(exponent) < 0);
            }
            var zero = (coefficient * Integer.Zero).InnerSimplified;
            return conditions.Count == 0 ? zero : zero.Provided(conditions.Distinct().Aggregate(static (left, right) => left & right));
        }

        /// <summary>
        /// The condition under which <paramref name="term"/>, which holds a symbolic power, is of a smaller order than
        /// <paramref name="infinite"/>, as in <see cref="SolveByTheOrdersOfTheFactors"/>; or <see langword="null"/> where the
        /// orders are not known: <c>x^c</c> beside <c>1/x</c> at 0 is, where <c>Re(c) > -1</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3137
        /// </summary>
        internal static Entity? WhereItIsOutgrown(Entity term, Entity infinite, Variable x, Entity dest, ApproachFrom side)
        {
            var conditions = new List<Entity>();
            if (!HoldsASymbolicPower(term, x))
                return null;
            while (Mulf.LinearChildren(infinite).ToList() is { Count: > 1 } factors && factors.Where(factor => factor.ContainsNode(x)).ToList() is [Sumf or Minusf])
                infinite = factors.Single(factor => factor.ContainsNode(x));
            // The symbolic terms already beside the infinite one are outgrown by it, or have its sign, and leave its order.
            if (infinite is Sumf or Minusf)
                infinite = Sumf.LinearChildren(infinite).Where(part => !HoldsASymbolicPower(part, x)).Aggregate((Entity)Integer.Zero, static (left, right) => left + right).InnerSimplified;
            if (infinite is Powf(var @base, var exponent) && VanishesPastEveryPower(MathS.Pow(@base, (-exponent).InnerSimplified), x, dest, side))
                return OrdersAt(term, x, dest, side, conditions) is null ? null
                    : conditions.Aggregate((Entity)Entity.Boolean.True, static (left, right) => left & right).InnerSimplified;
            if (HoldsASymbolicPower(infinite, x)
                || OrdersAt(infinite, x, dest, side, conditions) is not ({ Count: 1 } ofTheInfinite, { } exactWhere) || exactWhere != Entity.Boolean.True
                || Gathered(ofTheInfinite[0]).Evaled is not Real order
                || OrdersAt(term, x, dest, side, conditions) is not var (orders, _))
                return null;
            foreach (var ofTheTerm in orders)
            {
                var beyond = Gathered(ofTheTerm - order);
                conditions.Add(dest.IsFinite ? new Ref(beyond) > 0 : new Ref(beyond) < 0);
            }
            return conditions.Distinct().Aggregate(static (left, right) => left & right).InnerSimplified;
        }

        /// <summary>
        /// Whether <paramref name="factor"/> is an exponential that vanishes faster than every power of <c>t</c>, as in
        /// <see cref="SolveByTheOrdersOfTheFactors"/>, from the one side: <c>c^q</c> is <c>|t|^(q ln(c) / ln|t|)</c>, with
        /// <c>q ln(c)</c> real.
        /// </summary>
        private static bool VanishesPastEveryPower(Entity factor, Variable x, Entity dest, ApproachFrom side)
        {
            if (factor is not Powf(var @base, var exponent) || @base.Evaled is not Real { IsPositive: true } || !exponent.ContainsNode(x)
                || exponent.Vars.Any(variable => variable != x) || dest.IsFinite && side is ApproachFrom.BothSides || !IsRealValued(exponent, x))
                return false;
            Entity distance = !dest.IsFinite ? dest.Evaled is Real { IsNegative: true } ? -x : x
                : side is ApproachFrom.Left ? dest - x : x - dest;
            var logarithm = MathS.Ln(distance.InnerSimplified);
            return LimitFunctional.ComputeLimit(exponent * MathS.Ln(@base).InnerSimplified / (dest.IsFinite ? -logarithm : logarithm), x, dest, side)
                ?.Evaled == Real.NegativeInfinity;
        }

        /// <summary>
        /// Whether a factor of <paramref name="expr"/>, or of a term of a factor, is a logarithm that varies, or a positive
        /// power of one.
        /// </summary>
        internal static bool HoldsALogarithmAsAFactor(Entity expr, Variable x)
            => Mulf.LinearChildren(expr).Any(factor => factor switch
            {
                Logf or Powf(Logf, Real { IsPositive: true }) => factor.ContainsNode(x),
                Sumf or Minusf => Sumf.LinearChildren(factor).Any(term => HoldsALogarithmAsAFactor(term, x)),
                _ => false
            });

        /// <summary>
        /// <paramref name="sum"/> with each term read as in <see cref="SolveByTheOrdersOfTheFactors"/> that is a product of a
        /// symbolic power and another factor, both 0 at the point <paramref name="at"/>: the value there of <c>x x^b</c>, <c>0 0^b</c>,
        /// has the condition of <c>0^b</c>, <c>Re(b) > 0</c>, and the product is continuous there for <c>Re(b) > -1</c>.
        /// </summary>
        /// <remarks>
        /// Not where a base is known to be negative at <paramref name="from"/>, the other end of the interval: x^a x^(b - a) is
        /// not x^b there for each a and b, x^(2/5) being the real root.
        /// </remarks>
        internal static Entity WithTheProductsThatVanishAt(Entity sum, Variable x, Entity at, Entity from)
        {
            return !at.IsFinite || !HoldsASymbolicPower(sum, x) ? sum : TermByTerm(sum, x, term =>
                Mulf.LinearChildren(term).Where(VanishesThere).ToList() is { Count: > 1 } vanishing
                && vanishing.Any(factor => HoldsASymbolicPower(factor, x))
                && !vanishing.Any(factor => factor is Powf(var @base, _) && @base.Substitute(x, from).Evaled is Real { IsNegative: true })
                    ? SolveByTheOrdersOfTheFactors(term, x, at, ApproachFrom.Right, isFirst: false) ?? term : term);

            bool VanishesThere(Entity factor)
                => factor.ContainsNode(x) && (factor is Powf(var @base, _) ? @base : factor).Substitute(x, at).Evaled is Complex { IsZero: true };
        }

        /// <summary>
        /// <paramref name="sum"/> with the powers of <paramref name="x"/> in each term as one, where one has a symbol in its
        /// exponent: <c>x x^a x^b</c> as <c>x^(1 + a + b)</c>, which holds for a positive <paramref name="x"/>.
        /// </summary>
        internal static Entity WithThePowersOfAPositive(Entity sum, Variable x)
        {
            return !HoldsASymbolicPower(sum, x) ? sum : TermByTerm(sum, x, term =>
            {
                Entity rest = Integer.One, exponent = Integer.Zero;
                var (count, isSymbolic) = (0, false);
                foreach (var factor in Mulf.LinearChildren(term))
                    if (ExponentIn(factor) is { } power)
                    {
                        count++;
                        isSymbolic |= HoldsASymbolicPower(factor, x);
                        exponent += power;
                    }
                    else
                        rest = factor is Powf(var divisor, Integer(-1)) ? rest / divisor : rest * factor;
                return count <= 1 || !isSymbolic ? term
                    : rest is Divf(var dividend, var under) ? MathS.Pow(x, Gathered(exponent)) * dividend / under
                    : rest * MathS.Pow(x, Gathered(exponent));
            });

            // Of x, x^p and (x^p)^n for an integer n, as which 1/x^p is read.
            Entity? ExponentIn(Entity factor)
                => factor == x ? Integer.One
                    : factor is not Powf(var @base, var power) || power.ContainsNode(x) ? null
                    : @base == x ? power
                    : power is Integer && ExponentIn(@base) is { } inside ? inside * power : null;
        }

        /// <summary>
        /// <paramref name="sum"/> with each term as <paramref name="read"/> has it, also those of a sum with a factor free of
        /// <paramref name="x"/>; the same object where none is changed.
        /// </summary>
        private static Entity TermByTerm(Entity sum, Variable x, System.Func<Entity, Entity> read)
        {
            var (changed, terms) = (false, Sumf.LinearChildren(sum).ToArray());
            for (var i = 0; i < terms.Length; i++)
            {
                var term = terms[i] switch
                {
                    Mulf(var factor, Sumf or Minusf) product when !factor.ContainsNode(x)
                        => TermByTerm(product.Multiplicand, x, read) is var inside && ReferenceEquals(inside, product.Multiplicand) ? product : factor * inside,
                    Mulf(Sumf or Minusf, var factor) product when !factor.ContainsNode(x)
                        => TermByTerm(product.Multiplier, x, read) is var inside && ReferenceEquals(inside, product.Multiplier) ? product : inside * factor,
                    Divf(Sumf or Minusf, var divisor) quotient when !divisor.ContainsNode(x)
                        => TermByTerm(quotient.Dividend, x, read) is var inside && ReferenceEquals(inside, quotient.Dividend) ? quotient : inside / divisor,
                    var other => read(other)
                };
                (changed, terms[i]) = (changed || !ReferenceEquals(term, terms[i]), term);
            }
            return changed ? terms.Aggregate(static (left, right) => left + right) : sum;
        }

        /// <summary>A sum of exponents simplified, where a symbol or a number is in it more than once.</summary>
        private static Entity Gathered(Entity exponent)
            => exponent.Nodes.GroupBy(static node => node is Number ? Integer.One : node is Variable ? node : null)
                .Any(static group => group.Key is { } && group.Skip(1).Any())
                ? exponent.Simplify() : exponent.InnerSimplified;

        /// <summary>Whether a power with <paramref name="x"/> in its base has another symbol, and not <paramref name="x"/>, in its exponent.</summary>
        internal static bool HoldsASymbolicPower(Entity expr, Variable x)
            => expr.Nodes.Any(node => node is Powf(var @base, var exponent) && @base.ContainsNode(x)
                                      && !exponent.ContainsNode(x) && exponent.Vars.Any());

        /// <summary>
        /// The orders <c>m</c> for which the modulus of <paramref name="expr"/> near <paramref name="dest"/> is at most the
        /// sum of the <c>|t|^Re(m)</c>, up to a constant and a power of <c>ln|t|</c>, with <c>t</c> as in
        /// <see cref="SolveByTheOrdersOfTheFactors"/>; or <see langword="null"/>. The other part is the condition on the symbols
        /// under which it is also at least that, or <see langword="null"/> where that is not known, and
        /// <paramref name="conditions"/> gets those the orders themselves need: x + a in a divisor is of order 0 for a not 0.
        /// </summary>
        private static (IReadOnlyList<Entity> Orders, Entity? ExactWhere)? OrdersAt(Entity expr, Variable x, Entity dest, ApproachFrom side, List<Entity> conditions)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled is Number { IsFinite: false } ? null
                    : (new Entity[] { Integer.Zero }, expr.Evaled is Complex ? Entity.Boolean.True : !expr.EqualTo(Integer.Zero));
            switch (expr)
            {
                case Variable when !dest.IsFinite || dest.Evaled is Complex { IsZero: true }:
                    return (new Entity[] { Integer.One }, Entity.Boolean.True);
                case Powf(var @base, var exponent) when !exponent.ContainsNode(x):
                    if (OrdersAt(@base, x, dest, side, conditions) is not var (ofTheBase, exactWhere))
                        return null;
                    if (exponent.Evaled is not Real { IsNegative: false, IsNaN: false })
                    {
                        if (exactWhere is null)
                            return null;
                        // (a x)^b is 0 for an a of 0 too, where b has a positive real part.
                        if (exactWhere != Entity.Boolean.True)
                            Ask(exponent.Evaled is Complex ? exactWhere : exactWhere | new Ref(exponent) > 0);
                        exactWhere = Entity.Boolean.True;
                    }
                    return (ofTheBase.Select(order => order == Integer.Zero ? order : order * exponent).ToList(), exactWhere);
                case Mulf or Divf:
                    IReadOnlyList<Entity> product = new Entity[] { Integer.Zero };
                    Entity? allExactWhere = Entity.Boolean.True;
                    foreach (var factor in Mulf.LinearChildren(expr))
                    {
                        if (OrdersAt(factor, x, dest, side, conditions) is not var (ofTheFactor, factorIsExactWhere) || product.Count * ofTheFactor.Count > 8)
                            return null;
                        allExactWhere = allExactWhere is null || factorIsExactWhere is null ? null
                            : allExactWhere == Entity.Boolean.True ? factorIsExactWhere
                            : factorIsExactWhere == Entity.Boolean.True ? allExactWhere : allExactWhere & factorIsExactWhere;
                        product = product.SelectMany(_ => ofTheFactor, static (left, right)
                            => left == Integer.Zero ? right : right == Integer.Zero ? left : left + right).ToList();
                    }
                    return (product, allExactWhere);
                // The logarithm of what vanishes or grows as a power of t is a multiple of ln(t), and what is bounded beside it.
                case Logf(var logBase, var antilogarithm) when !logBase.ContainsNode(x)
                        && OrdersAt(antilogarithm, x, dest, side, conditions) is ({ Count: 1 } ofTheAntilogarithm, { } positiveWhere)
                        && ofTheAntilogarithm[0].Evaled is Real { IsZero: false }:
                    Ask(positiveWhere);
                    return (new Entity[] { Integer.Zero }, Entity.Boolean.True);
                case Sumf or Minusf when HoldsASymbolicPower(expr, x):
                    Entity rest = Integer.Zero;
                    var symbolic = new List<Entity>();
                    foreach (var term in Sumf.LinearChildren(expr))
                        if (HoldsASymbolicPower(term, x))
                            symbolic.Add(term);
                        else
                            rest += term;
                    if (rest != Integer.Zero)
                        symbolic.Add(rest.InnerSimplified);
                    return TermByTerm(symbolic);
                case var _ when HoldsASymbolicPower(expr, x):
                    return null;
                default:
                    return OrderByItsLimits(expr, x, dest, side) is var (order, limit) ? OfOneOrder(order, limit)
                        // x ln(x) - x has no order without its logarithm, and each of its terms does.
                        : expr is Sumf or Minusf ? TermByTerm(Sumf.LinearChildren(expr)) : null;
            }

            (IReadOnlyList<Entity>, Entity?)? TermByTerm(IReadOnlyList<Entity> terms)
            {
                var sum = new List<Entity>();
                foreach (var term in terms)
                    if (OrdersAt(term, x, dest, side, conditions) is var (ofTheTerm, _))
                        sum.AddRange(ofTheTerm);
                    else
                        return null;
                return (sum.Distinct().ToList(), null);
            }

            // Of a function over t^m with this limit, where the limit has a value, and exactly where that is not 0.
            (IReadOnlyList<Entity>, Entity?) OfOneOrder(Entity order, Entity limit)
            {
                if (limit.Evaled is Complex)
                    return (new[] { order }, Entity.Boolean.True);
                Ask(limit.DomainCondition);
                return (new[] { order }, !limit.EqualTo(Integer.Zero));
            }

            void Ask(Entity condition)
            {
                if (condition != Entity.Boolean.True)
                    conditions.Add(condition);
            }
        }

        /// <summary>
        /// The order of <paramref name="expr"/> as the <c>m</c> of a short list for which <c>expr / t^m</c> has a finite limit,
        /// and that limit.
        /// </summary>
        private static (Entity Order, Entity Limit)? OrderByItsLimits(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (LimitOver(Integer.Zero) is not { } bare)
                return null;
            if (Settles(bare))
                return Settled(Integer.Zero, bare);
            // Vanishing at a point, or growing at an infinity, it has a positive order, and a negative one otherwise.
            var vanishes = bare.Evaled is Complex { IsZero: true };
            var sign = vanishes == dest.IsFinite ? 1 : -1;
            if (LimitOver(sign) is not { } first)
                return null;
            if (Settles(first))
                return Settled(sign, first);
            // Of an order further from 0 where over the first it still does what it does bare, and of a nearer one otherwise.
            var isFurther = first.Evaled is Complex { IsZero: true } == vanishes;
            foreach (var order in isFurther ? new Entity[] { 2 * sign, 3 * sign, 4 * sign } : new Entity[] { Rational.Create(sign, 2) })
                if (LimitOver(order) is { } limit && Settles(limit))
                    return Settled(order, limit);
            return null;

            Entity? LimitOver(Entity order)
                => LimitFunctional.ComputeLimit(
                       order == Integer.Zero ? expr
                       : (expr / MathS.Pow(dest.IsFinite ? x - dest : x, order)).InnerSimplified, x, dest, side) is { } limit
                   && !limit.ContainsNode(x) && !limit.Evaled.IsNaN && !limit.Nodes.Any(static node => node is Limitf or Providedf or Piecewise)
                    ? limit : null;

            static bool Settles(Entity limit)
                => limit.Evaled is Complex number ? number.IsFinite && !number.IsZero : limit.IsFinite;

            static (Entity, Entity) Settled(Entity order, Entity limit) => (order.Evaled, limit);
        }

        private static bool VanishesAtInfinity(Entity expr, Variable x)
            => LimitFunctional.ComputeLimit(expr, x, Real.PositiveInfinity) is { } limit
               && limit.Evaled is Real { IsZero: true };

        private static bool DivergesAtInfinity(Entity expr, Variable x)
            => LimitFunctional.ComputeLimit(expr, x, Real.PositiveInfinity) is { } limit
               && limit.Evaled is Real { IsFinite: false, IsNaN: false };

        /// <summary>
        /// Whether the expression stays within some finite bound as x grows, established without
        /// asking what it tends to. Nothing is claimed for a shape not listed here.
        /// </summary>
        /// <remarks>
        /// Deliberately not "has a finite limit": that is the case the rest of the machinery
        /// already covers, and asking for it here would only repeat work while missing the
        /// factors this exists for, which have no limit at all.
        /// </remarks>
        private static bool IsBoundedAtInfinity(Entity expr, Variable x)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled is Number { IsFinite: true };
            switch (expr)
            {
                // A sine and a cosine never exceed 1 in magnitude;
                // an arctangent and an arccotangent stay within an interval of angles. Each of
                // those is a fact about a real argument, and none of them holds otherwise:
                // sin(i * t) is i * sinh(t), which grows without bound.
                case Sinf or Cosf or Arctanf or Arccotanf:
                    return IsRealValued(expr.DirectChildren[0], x);
                // z/abs(z) is of modulus 1, or 0 at 0, whatever z is.
                case Signumf:
                    return true;
                case Absf(var argument):
                    return IsBoundedAtInfinity(argument, x);
                case Mulf(var multiplier, var multiplicand):
                    return IsBoundedAtInfinity(multiplier, x) && IsBoundedAtInfinity(multiplicand, x);
                case Sumf(var augend, var addend):
                    return IsBoundedAtInfinity(augend, x) && IsBoundedAtInfinity(addend, x);
                case Minusf(var minuend, var subtrahend):
                    return IsBoundedAtInfinity(minuend, x) && IsBoundedAtInfinity(subtrahend, x);
                default:
                    return Enclosure(expr, x) is { };
            }
        }

        /// <summary>
        /// Whether the expression is real wherever it is defined, given that x is. The question
        /// differentiation asks about a modulus and a sign, so it is answered in one place.
        /// </summary>
        private static bool IsRealValued(Entity expr, Variable x)
            => TreeAnalyzer.IsRealValued(expr, x);

        /// <summary>
        /// Whether the logarithm of something tending to <paramref name="argumentLimit"/>
        /// diverges, which is where the argument tends to zero or to an infinity.
        /// </summary>
        /// <remarks>
        /// Read off the value wherever the limit has one, and off its form only where it does
        /// not. A limit comes back in whatever form the reading that found it left it in, and
        /// the substitution leaves the expression with +oo put in for x: cos(1/x) tends to
        /// <c>cos(1 / +oo)</c>, which has an infinity in it and is 1. Read off the form, its
        /// logarithm diverged, so ln(x) / ln(cos(x)) at 0+ -- -oo over a divisor vanishing from
        /// below, which is +oo -- was taken for oo/oo and differentiated into
        /// (1/x) / (-tan(x)), and answered -oo. l'Hopital's rule says nothing about a quotient
        /// whose divisor vanishes and whose dividend does not.
        /// https://github.com/asc-community/AngouriMath/issues/2267
        /// <para/>
        /// A limit that is not a finite number -- <c>+oo * a</c>, or an infinity with an
        /// imaginary part -- is still read off its form.
        /// </remarks>
        private static bool LogarithmDiverges(Entity argumentLimit)
            => argumentLimit.Evaled is Complex { IsFinite: true } value
                ? value == Integer.Zero
                : argumentLimit.Nodes.Any(child => child == Real.PositiveInfinity || child == Real.NegativeInfinity);

        internal static Entity? SolveAsLogarithmDivision(Entity expr, Variable x)
        {
            if (expr is Divf(Logf(var upperLogBase, var upperLogArgument), Logf(var lowerLogBase, var lowerLogArgument)))
            {
                if (lowerLogBase.ContainsNode(x) || upperLogBase.ContainsNode(x)) return null;
                MultithreadingFunctional.ExitIfCancelled();
                var upperLogLimit = LimitFunctional.ComputeLimit(upperLogArgument, x, Real.PositiveInfinity);
                var lowerLogLimit = LimitFunctional.ComputeLimit(lowerLogArgument, x, Real.PositiveInfinity);
                if (upperLogLimit is null || lowerLogLimit is null) return null;
                MultithreadingFunctional.ExitIfCancelled();
                if (LogarithmDiverges(upperLogLimit) && LogarithmDiverges(lowerLogLimit))
                {
                    // Nor through a step that jumps all the way in, for the reason l'Hopital's rule
                    // itself declines it: ln(floor(x)) / ln(x) answered 0.
                    // https://github.com/asc-community/AngouriMath/issues/2281
                    if (LimitFunctional.HasAStepThatJumpsNear(upperLogArgument, x, Real.PositiveInfinity, ApproachFrom.BothSides)
                        || LimitFunctional.HasAStepThatJumpsNear(lowerLogArgument, x, Real.PositiveInfinity, ApproachFrom.BothSides))
                        return null;
                    var upperDerivative = upperLogArgument.Differentiate(x).InnerSimplified;
                    var lowerDerivative = lowerLogArgument.Differentiate(x).InnerSimplified;
                    // A derivative the library cannot compute comes back *unevaluated* rather than
                    // as NaN (https://github.com/asc-community/AngouriMath/issues/958). Handing one
                    // to ComputeLimit asks the very question that could not be answered, and the
                    // factorial reaches here through Stirling, so this technique declines instead
                    // of recurring. NaN used to end the recursion by poisoning the quotient, which
                    // stopped the loop for the wrong reason -- it also asserted the derivative did
                    // not exist.
                    if (upperDerivative.Nodes.Any(node => node is Derivativef)
                        || lowerDerivative.Nodes.Any(node => node is Derivativef))
                        return null;
                    // (u'/u) / (v'/v) asked as the one quotient u' v / (u v'): asked as a quotient of
                    // quotients, the limit of ln(x - 1) / ln(ln(x)) at 1 from the left took twelve
                    // seconds over (1/(x - 1)) / ((1/x) / ln(x)), where x ln(x) / (x - 1) takes a
                    // hundredth of one. It took 14 ms before #2275 sent it to this rule.
                    // A part that settles at a finite number other than 0 is that number in the limit,
                    // and left in it is differentiated with the rest: the derivative of x + tanh(x),
                    // 1 + 1/cosh(x)^2 written through exponentials, tends to 2, and multiplied into
                    // the quotient ln(x + tanh(x)) / ln(x - pi) did not finish in a minute.
                    var ratio = (Settled(upperDerivative) * Settled(lowerLogArgument)
                        / (Settled(upperLogArgument) * Settled(lowerDerivative))).InnerSimplified;
                    return LimitFunctional.ComputeLimit(ratio, x, Real.PositiveInfinity);
                    Entity Settled(Entity part)
                        => part.ContainsNode(x)
                           && LimitFunctional.ComputeLimit(part, x, Real.PositiveInfinity) is { } limit
                           && limit.Evaled is Real { IsFinite: true, IsNaN: false, IsZero: false }
                            ? limit
                            : part;
                }
                else

                {
                    if (LimitFunctional.ArrivesOnTheCutOffTheRealLine(upperLogArgument, upperLogLimit, x, Real.PositiveInfinity)
                        || LimitFunctional.ArrivesOnTheCutOffTheRealLine(lowerLogArgument, lowerLogLimit, x, Real.PositiveInfinity))
                        return null;
                    var div = (MathS.Ln(upperLogLimit) / MathS.Ln(lowerLogLimit));
                    var divEvaled = div.Evaled;
                    return divEvaled switch
                    {
                        { Evaled.IsNaN: true } => null,
                        { } res when res.ContainsNode("+oo") || res.ContainsNode("-oo") => div.InnerSimplified,
                        { Evaled: Complex } limit => limit,
                        // The logarithm is continuous, so the quotient tends to the quotient of the
                        // limits' logarithms, not of the limits: ln(y + x) / ln(z + x) at 0 answered
                        // y / z -- https://github.com/asc-community/AngouriMath/issues/2271.
                        _ => div.InnerSimplified,
                    };
                }
            }

            return null;
        }
    }
}
