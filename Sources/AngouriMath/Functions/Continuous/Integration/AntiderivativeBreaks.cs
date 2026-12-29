//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Numerics;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions.Algebra
{
    /// <summary>
    /// The points strictly inside a numeric range where an antiderivative can stop being
    /// continuous, so that a definite integral is taken through it piece by piece.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>F(b) - F(a)</c> is the integral only where <c>F</c> is continuous on <c>[a, b]</c>. A pole
    /// of the integrand between the bounds is a point where <c>F</c> is not even defined: the
    /// integral of <c>1/x^2</c> over <c>[-1, 1]</c> came back as <c>-1/x</c> at 1 less <c>-1/x</c>
    /// at -1, which is <c>-2</c>, a negative answer for a positive integrand whose integral
    /// diverges. An antiderivative can also jump where the integrand is continuous, and the
    /// answer through it is then wrong by the jump: <c>arccot(x)</c> jumps at 0 in this library's
    /// convention, and a half-angle substitution writes <c>tan(x/2)</c>.
    /// </para>
    /// <para>
    /// The places read are where a node of the antiderivative stops being continuous: the zeros
    /// of a denominator, of a base raised to a negative power, of a logarithm's argument, of the
    /// argument of <c>sgn</c>, <c>arccot</c>, <c>arcsec</c>, <c>arccsc</c>, <c>Ei</c>, <c>Ci</c> and
    /// <c>Chi</c>, the zeros of the argument of <c>li</c> and where it is 1, and the zeros of the
    /// cosine or the sine under a tangent, secant, cotangent or cosecant.
    /// Where one of them cannot be listed, and is not shown by enclosures to be zero nowhere in the
    /// range -- a root with a symbol in it, one of a transcendental equation, more breaks than
    /// <see cref="MostBreaks"/> -- the caller is told so.
    /// </para>
    /// <para>
    /// A break is carried as its exact point, where the one-sided limits are taken, and its
    /// decimal value, which only orders the breaks and places them in the range.
    /// https://github.com/asc-community/AngouriMath/issues/1508
    /// </para>
    /// </remarks>
    internal static class AntiderivativeBreaks
    {
        /// <summary>
        /// More breaks than this in one range are not listed: a tangent over a thousand
        /// periods has no integral to find, and listing its poles would be all the work.
        /// </summary>
        private const int MostBreaks = 64;

        /// <summary>
        /// The points strictly between <paramref name="lower"/> and <paramref name="upper"/>,
        /// ascending, where <paramref name="antiderivative"/> may break, or
        /// <see langword="null"/> where one of them cannot be listed; with <paramref name="overTheReals"/>, those alone where
        /// something real is zero.
        /// </summary>
        internal static List<(Entity At, Real Value)>? Inside(Entity antiderivative, Variable x, Real lower, Real upper, bool overTheReals = false)
        {
            // Over the complex numbers whatever the codomain, since the point is real where what is zero there need not be
            // built of real parts: sqrt(x) = i at -1. Over the reals that equation has no root, the pole of sqrt(x)/(x + 1)
            // was not among the breaks of its antiderivative, and the integral over [-2, 0] was 3.1416 - 1.0657i, where it
            // diverges. https://github.com/asc-community/AngouriMath/issues/3227
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? Domain.Real : Domain.Complex);
            var breaks = new List<(Entity At, Real Value)>();
            // A sum over the roots of a polynomial, sum(c(r) ln(x - r)), breaks where x is one of its real roots,
            // which are the zeros of the polynomial in x. Its terms are read no further: ln(x - r) has the bound r in
            // it, whose zeros the solver cannot list, and so the root sum's breaks were never listed, and the integral
            // of 1/(x^3 + x + 1) over [-1, 0] was taken across the pole at its real root as a complex number.
            // https://github.com/asc-community/AngouriMath/issues/2624
            // One of sum(c(r) ln(u - r)), as a half-angle substitution writes with u = tan(x/2), breaks where u is a
            // real root and where u itself breaks. Read as one in x, the poles of the tangent were hidden, and the
            // integral of sin(x/2)^2/(5/4 + sin(3x/2)), positive, over [-3 pi, 5 pi] was 0.
            // https://github.com/asc-community/AngouriMath/issues/2868
            if (antiderivative.Nodes.Any(node => node is SumOverSetf sum && sum.ContainsNode(x)))
            {
                foreach (var sum in antiderivative.Nodes.OfType<SumOverSetf>().Where(sum => sum.ContainsNode(x)).Distinct())
                {
                    if (RootPolynomial(sum, x) is not { } polynomial || ArgumentOfTheRoots(sum, x) is not { } argument)
                        return null;
                    if (argument == x)
                    {
                        if (!ZerosOf(polynomial, x, lower, upper, breaks))
                            return null;
                    }
                    else if (!ZerosOf(polynomial.Substitute(x, argument), x, lower, upper, breaks)
                             || Inside(argument, x, lower, upper) is not { } ofTheArgument)
                        return null;
                    else
                        // Not a break of u at a bound, which can evaluate a hair inside it: the antiderivative is taken
                        // there from inside the range. https://github.com/asc-community/AngouriMath/issues/2858
                        breaks.AddRange(ofTheArgument.Where(point => !Coincide(point.Value, lower) && !Coincide(point.Value, upper)));
                }
                var standIn = Variable.CreateUnique(antiderivative, "s");
                antiderivative = antiderivative.Replace(node => node is SumOverSetf sum && sum.ContainsNode(x) ? standIn : node);
            }
            // A subexpression repeated in the antiderivative is read once.
            var read = new HashSet<Entity>();
            foreach (var node in antiderivative.Nodes)
            {
                if (!read.Add(node))
                    continue;
                // arctan and arccot are infinite where their argument is ±i, the ends of their cuts, and the integrand
                // has a pole there: 2 arctan(sqrt(x - 1)), the antiderivative of 1/(x sqrt(x - 1)), has sqrt(x - 1) = i
                // at 0, and the integral over [-1, 1] was -2 arctan(sqrt(-2)), where it diverges.
                // https://github.com/asc-community/AngouriMath/issues/2857
                var listed = node switch
                    {
                        Arctanf(var argument) when argument.ContainsNode(x) => EndsOfTheCut(argument, x, lower, upper, breaks),
                        Arccotanf(var argument) when argument.ContainsNode(x) => EndsOfTheCut(argument, x, lower, upper, breaks),
                        _ when GammaArgument(node) is { } argument && argument.ContainsNode(x) => PolesOfGamma(argument, x, lower, upper, breaks),
                        _ => true
                    }
                    && ZeroAtItsBreaks(node, x).All(zero => ZerosOf(zero, x, lower, upper, breaks));
                if (!listed || breaks.Count > MostBreaks)
                    return null;
            }
            breaks.Sort((a, b) => a.Value.CompareTo(b.Value));
            // The same point from two nodes -- a pole of -ln(cos(x)) is also a zero of the
            // cosine's -- is one break.
            var distinct = new List<(Entity At, Real Value)>();
            foreach (var point in breaks)
                if (distinct.Count == 0 || !Coincide(distinct[distinct.Count - 1].Value, point.Value))
                    distinct.Add(point);
            return distinct;
        }

        /// <summary>
        /// The expressions one of which is zero wherever <paramref name="node"/>, read on the real line, stops being
        /// continuous though its arguments do not; none where it is continuous wherever they are.
        /// </summary>
        internal static IEnumerable<Entity> ZeroAtItsBreaks(Entity node, Variable x)
        {
            var zeros = node switch
            {
                Divf(_, var denominator) => new[] { denominator },
                // By the exponent's value: 1 - pi is negative and no number node, and x^(-pi) over [-1, 1], which
                // diverges at 0, was finite. https://github.com/asc-community/AngouriMath/issues/3079
                Powf(var @base, var exponent) when !exponent.ContainsNode(x) && exponent.Evaled is Real { IsNegative: true } => new[] { @base },
                Logf(_, var antilogarithm) => new[] { antilogarithm },
                Signumf(var argument) => new[] { argument },
                // The phase of a real argument is a step, 0 above zero and pi below it, as its sign is: e^x arg(x^(1/3))
                // over [-1, 1] was -pi/e, through arg(x^(1/3)) e^x taken across 0, where it is pi (1 - 1/e).
                // https://github.com/asc-community/AngouriMath/issues/2808
                Argf(var argument) => new[] { argument },
                Arccotanf(var argument) => new[] { argument },
                Arcsecantf(var argument) => new[] { argument },
                Arccosecantf(var argument) => new[] { argument },
                // Ei, Ci and Chi are ln(abs(u)) plus a continuous part near u = 0, and Ci and Chi take i pi more
                // below it; li(u) = Ei(ln(u)) is ln(abs(u - 1)) plus a continuous part near u = 1, and steps by
                // i pi at u = 0. Taken across one, the integral of e^x/x over [-1, 2] was Ei(2) - Ei(-1), and that
                // of cos(x)/x over [-1, 1] was -i pi, where both diverge.
                // https://github.com/asc-community/AngouriMath/issues/2716
                Eif(var argument) => new[] { argument },
                Cif(var argument) => new[] { argument },
                Chif(var argument) => new[] { argument },
                Lif(var argument) => new[] { argument, (argument - 1).InnerSimplified },
                Tanf(var argument) => new[] { MathS.Cos(argument) },
                Secantf(var argument) => new[] { MathS.Cos(argument) },
                Cotanf(var argument) => new[] { MathS.Sin(argument) },
                Cosecantf(var argument) => new[] { MathS.Sin(argument) },
                // One case ends and another begins where the two sides of a comparison are equal: the antiderivative of
                // sqrt((x - 1)^2) + 1 is x^2/2 for x > 1 and 2x - x^2/2 for the rest, 1/2 and 3/2 at 1.
                // https://github.com/asc-community/AngouriMath/issues/3111
                Piecewise piecewise => piecewise.Cases.SelectMany(@case => SidesOf(@case.Predicate, x) ?? Enumerable.Empty<Entity>()).ToArray(),
                _ => null
            };
            return zeros?.Where(zero => zero.ContainsNode(x)) ?? Enumerable.Empty<Entity>();
        }

        /// <summary>
        /// The differences of the two sides of each comparison with <paramref name="x"/> in <paramref name="predicate"/>, one of
        /// which is 0 where it stops or starts to hold; <see langword="null"/> where it is not built of comparisons.
        /// </summary>
        internal static IEnumerable<Entity>? SidesOf(Entity predicate, Variable x)
        {
            if (!predicate.ContainsNode(x))
                return Enumerable.Empty<Entity>();
            return predicate switch
            {
                Greaterf(var left, var right) => new[] { (left - right).InnerSimplified },
                GreaterOrEqualf(var left, var right) => new[] { (left - right).InnerSimplified },
                Lessf(var left, var right) => new[] { (left - right).InnerSimplified },
                LessOrEqualf(var left, var right) => new[] { (left - right).InnerSimplified },
                Equalsf(var left, var right) => new[] { (left - right).InnerSimplified },
                Notf(var inner) => SidesOf(inner, x),
                Andf(var left, var right) => SidesOf(left, x) is { } ofLeft && SidesOf(right, x) is { } ofRight ? ofLeft.Concat(ofRight) : null,
                Orf(var left, var right) => SidesOf(left, x) is { } ofLeft && SidesOf(right, x) is { } ofRight ? ofLeft.Concat(ofRight) : null,
                _ => null
            };
        }

        /// <summary>
        /// The argument at which <paramref name="node"/> has the poles of the gamma function, at 0 and every negative whole
        /// number: <c>u + 1</c> of <c>u!</c>, and that of a polygamma function.
        /// </summary>
        internal static Entity? GammaArgument(Entity node)
            => node switch
            {
                Factorialf(var argument) => (argument + 1).InnerSimplified,
                Polygammaf(_, var argument) => argument,
                _ => null
            };

        /// <summary>
        /// Adds the points strictly inside the range where <paramref name="argument"/> is 0 or a negative whole number; false
        /// where they cannot all be listed. <c>polygamma(1, x)</c>, positive, over <c>[-1/2, 1/2]</c> was -2.
        /// https://github.com/asc-community/AngouriMath/issues/3124
        /// </summary>
        private static bool PolesOfGamma(Entity argument, Variable x, Real lower, Real upper, List<(Entity At, Real Value)> breaks)
        {
            if (argument.Vars.Any(variable => variable != x))
                return false;
            EDecimal least;
            if (TreeAnalyzer.TryGetPolyLinear(argument, x, out var slope, out _) && slope.Evaled is Real { IsFinite: true, IsZero: false } linear)
            {
                if (argument.Substitute(x, linear.IsNegative ? upper : lower).Evaled is not Real { IsNaN: false } atTheLowerEnd)
                    return false;
                least = atTheLowerEnd.EDecimal;
            }
            else if (Numerics.IntervalEvaluation.RangeOver(argument, x, lower, upper) is { Low: var low })
                least = EDecimal.FromDouble(low);
            else
                return false;
            if (least.IsInfinity())
                return false;
            for (var pole = 0; least.CompareTo(-pole) <= 0; pole++)
                if (pole > MostBreaks || !ZerosOf((argument + pole).InnerSimplified, x, lower, upper, breaks))
                    return false;
            return true;
        }

        /// <summary>
        /// Whether <paramref name="antiderivative"/> holds a power with a symbol in its exponent whose base is zero strictly
        /// inside the range, or is not shown not to be.
        /// </summary>
        internal static bool MayBreakAtAPowerWithASymbol(Entity antiderivative, Variable x, Real lower, Real upper)
            => antiderivative.Nodes.Any(node => node is Powf(var @base, var exponent) && @base.ContainsNode(x)
                && !exponent.ContainsNode(x) && exponent.Vars.Any()
                && new List<(Entity At, Real Value)>() is var zeros && (!ZerosOf(@base, x, lower, upper, zeros) || zeros.Count > 0));

        /// <summary>Whether <paramref name="antiderivative"/> holds a trigonometric function of what is not linear in <paramref name="x"/>.</summary>
        internal static bool HoldsAPeriodicFunctionOfACurve(Entity antiderivative, Variable x)
            => antiderivative.Nodes.Any(node => node is Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf && node.ContainsNode(x)
                && !TreeAnalyzer.TryGetPolyLinear(node.DirectChildren[0], x, out _, out _));

        /// <summary>
        /// The factors of <paramref name="expression"/> holding <paramref name="x"/> that are zero where it is, read as
        /// <see cref="ZerosOf"/> reads it.
        /// </summary>
        internal static IEnumerable<Entity> FactorsAtZero(Entity expression, Variable x)
            => !expression.ContainsNode(x) ? Enumerable.Empty<Entity>() : expression switch
            {
                // sin(u)/cos(u) and cos(u)/sin(u), whose poles are read as breaks of their own; 1/cos(u) and 1/sin(u) are
                // zero nowhere.
                Tanf(var argument) => new[] { MathS.Sin(argument) },
                Cotanf(var argument) => new[] { MathS.Cos(argument) },
                Secantf or Cosecantf => Enumerable.Empty<Entity>(),
                Absf(var inner) => FactorsAtZero(inner, x),
                Powf(var inner, var power) when !power.ContainsNode(x) && power.Evaled is Real { IsPositive: true } => FactorsAtZero(inner, x),
                Mulf(var left, var right) => FactorsAtZero(left, x).Concat(FactorsAtZero(right, x)),
                // A quotient is zero where its numerator is; its denominator is read as one.
                Divf(var numerator, _) => FactorsAtZero(numerator, x),
                _ => new[] { expression }
            };

        /// <summary>
        /// A <c>T &gt; 0</c> for which <c>F(x + T) = F(x) + c</c> with one constant <c>c</c> wherever
        /// <paramref name="antiderivative"/> <c>F</c> is defined, or <see langword="null"/> where none is read off it.
        /// </summary>
        /// <remarks>
        /// Read where <c>x</c> stands under trigonometric functions of linear arguments whose slopes are rational multiples
        /// of one another, and otherwise in a term <c>c x</c> alone. <c>T</c> is a period of each of the functions, not
        /// always the least of the whole.
        /// </remarks>
        internal static Entity? PeriodOf(Entity antiderivative, Variable x)
        {
            // Each function's period over pi, times the first's slope.
            Entity? slope = null;
            ERational? common = null;
            var periodic = true;
            var standIn = Variable.CreateUnique(antiderivative, "u");
            var outside = antiderivative.Replace(node =>
            {
                var (argument, halfTurns) = node switch
                {
                    Sinf(var inner) => (inner, 2),
                    Cosf(var inner) => (inner, 2),
                    Secantf(var inner) => (inner, 2),
                    Cosecantf(var inner) => (inner, 2),
                    Tanf(var inner) => (inner, 1),
                    Cotanf(var inner) => (inner, 1),
                    _ => (null, 0)
                };
                if (argument is null || !argument.ContainsNode(x))
                    return node;
                if (!TreeAnalyzer.TryGetPolyLinear(argument, x, out var a, out _) || a.Evaled is not Real { IsFinite: true, IsZero: false })
                {
                    periodic = false;
                    return node;
                }
                slope ??= a;
                if ((a / slope).InnerSimplified is not Rational { ERational: var ratio })
                {
                    periodic = false;
                    return node;
                }
                // The least common multiple of two fractions in lowest terms is that of their numerators over the greatest
                // common divisor of their denominators.
                var here = ERational.Create(halfTurns, 1).Divide(ratio.Abs()).ToLowestTerms();
                common = common is null ? here
                    : ERational.Create(common.Numerator.Multiply(here.Numerator).Divide(common.Numerator.Gcd(here.Numerator)),
                        common.Denominator.Gcd(here.Denominator)).ToLowestTerms();
                return standIn;
            });
            if (!periodic || slope is null || common is null)
                return null;
            if (outside.ContainsNode(x)
                && (!TreeAnalyzer.TryGetPolyLinear(outside, x, out var linear, out _) || linear.ContainsNode(standIn)))
                return null;
            return (Rational.Create(common) * MathS.pi / MathS.Abs(slope)).InnerSimplified;
        }

        /// <summary>
        /// Adds the real points strictly inside the range where <paramref name="argument"/> is <c>i</c> or <c>-i</c>, where
        /// they can all be listed; false where they cannot in an argument that is not seen to be real and holds no other
        /// symbol.
        /// </summary>
        /// <remarks>
        /// Where they cannot -- a root with a parameter in it, as <c>arctan((a tan(x/2) + 1)/sqrt(a^2 - 1))</c> has --
        /// none is added, and the node is read as it was before they were looked for. Declining the whole list there
        /// instead takes the integral at the bounds alone, across the poles of <c>tan(x/2)</c> that are listed: the
        /// integral of <c>1/(a + sin(x))</c> over <c>[0, 2 pi]</c> came out as 0.
        /// </remarks>
        private static bool EndsOfTheCut(Entity argument, Variable x, Real lower, Real upper, List<(Entity At, Real Value)> breaks)
        {
            var ends = new List<(Entity At, Real Value)>();
            if (ZerosOf((argument - MathS.i).InnerSimplified, x, lower, upper, ends)
                && ZerosOf((argument + MathS.i).InnerSimplified, x, lower, upper, ends))
            {
                breaks.AddRange(ends);
                return true;
            }
            return TreeAnalyzer.IsRealValued(argument, x) || argument.Vars.Any(variable => variable != x);
        }

        /// <summary>
        /// The one subexpression <c>u</c> of <paramref name="sum"/>'s terms that holds <paramref name="x"/> and not the
        /// root, as in <c>sum(c(r) ln(u - r))</c>, or <see langword="null"/> where there is not exactly one.
        /// </summary>
        internal static Entity? ArgumentOfTheRoots(SumOverSetf sum, Variable x)
        {
            if (sum.Var is not Variable root)
                return null;
            var found = new HashSet<Entity>();
            Collect(sum.Expression);
            return found.Count == 1 ? found.First() : null;

            void Collect(Entity expr)
            {
                if (!expr.ContainsNode(x))
                    return;
                if (!expr.ContainsNode(root))
                {
                    found.Add(expr);
                    return;
                }
                foreach (var child in expr.DirectChildren)
                    Collect(child);
            }
        }

        /// <summary>
        /// The polynomial in <paramref name="x"/> whose roots <paramref name="sum"/> runs over, read off its set
        /// <c>{ r : p(r) = q(r) }</c> as <c>p(x) - q(x)</c>, or <see langword="null"/> where the set is not that shape.
        /// </summary>
        internal static Entity? RootPolynomial(SumOverSetf sum, Variable x)
            => sum.Over is ConditionalSet { Var: Variable setVariable, Predicate: Equalsf(var left, var right) }
               && !left.ContainsNode(x) && !right.ContainsNode(x)
                ? (left - right).Substitute(setVariable, x)
                : null;

        /// <summary>
        /// Adds the real zeros of <paramref name="expression"/> strictly inside the range, and
        /// says whether they could all be listed. A cosine or a sine is zero on a periodic set,
        /// which the solver writes with an integer parameter, so it is listed across the range
        /// instead: <c>-ln(cos(x))</c>, the antiderivative of <c>tan(x)</c>, has no tangent in it
        /// to read. The modulus and a positive power are zero where what they hold is, a product
        /// where one of its factors is, and a quotient where its numerator is.
        /// </summary>
        internal static bool ZerosOf(Entity expression, Variable x, Real lower, Real upper, List<(Entity At, Real Value)> breaks)
            => !expression.ContainsNode(x) ? SolvedZeros(expression, x, lower, upper, breaks)
                : FactorsAtZero(expression, x).All(factor => factor switch
                {
                    Cosf(var argument) => PeriodicZeros(argument, x, lower, upper, halfPeriodShift: true, breaks),
                    Sinf(var argument) => PeriodicZeros(argument, x, lower, upper, halfPeriodShift: false, breaks),
                    _ => SolvedZeros(factor, x, lower, upper, breaks)
                });

        /// <summary>The real zeros the solver lists for <paramref name="expression"/>, strictly inside the range.</summary>
        private static bool SolvedZeros(Entity expression, Variable x, Real lower, Real upper, List<(Entity At, Real Value)> breaks)
        {
            // Shown by enclosures to be zero nowhere in the range, as x + e^x is over [0, 1], whose zeros the solver writes
            // through the Lambert function or not at all. https://github.com/asc-community/AngouriMath/issues/3073
            if (IntervalEvaluation.IsNeverZero(expression, x, lower, upper))
                return true;
            // With a family's parameter free, so that its real members can be read off it below.
            if (EquationSolver.Solve(expression, x) is not FiniteSet families)
                return false;
            var roots = new List<Entity>();
            foreach (var family in families)
                if (!RealMembers(family, expression, x, lower, upper, roots))
                    return false;
            foreach (var root in roots)
            {
                if (root.ContainsNode(x) || root.Vars.Any())
                    return false;
                switch (root.Evaled)
                {
                    case Real { EDecimal.IsFinite: true } value:
                        if (StrictlyInside(value, lower, upper))
                            breaks.Add((root, value));
                        break;
                    // A real root written through i, ln(r) / i + 2 pi n, evaluates with an imaginary
                    // part that is rounding alone.
                    case Complex { RealPart.EDecimal.IsFinite: true } nearlyReal when IsRounding(nearlyReal.ImaginaryPart):
                        if (StrictlyInside(nearlyReal.RealPart, lower, upper))
                            breaks.Add((root, nearlyReal.RealPart));
                        break;
                    case Complex { ImaginaryPart.IsZero: false }:
                        break;
                    default:
                        return false;
                }
            }
            return true;
        }

        /// <summary>
        /// The members of a root family <c>p + q n</c>, one for each whole <c>n</c>, that can lie
        /// strictly inside the range, added to <paramref name="roots"/>; a root with no parameter
        /// is added as it is. False where the family is not linear in one parameter with numeric
        /// <c>p</c> and <c>q</c>, or has more members in the range than <see cref="MostBreaks"/>, as one with a real step
        /// has in an infinite range. One with a step off the real line has one real member at most, in any range.
        /// </summary>
        /// <remarks>
        /// Over the complex numbers <c>e ^ x = 2</c> is <c>ln(2) + 2 pi i n</c>, real at <c>n = 0</c>
        /// alone, and a trigonometric equation solved through <c>e ^ (i x)</c> is a family with a
        /// real step. Read as a root with a symbol in it, either declined the breaks, and the
        /// integral was taken across a pole: 1/(e^x - 2) over [0, 1] came back finite.
        /// https://github.com/asc-community/AngouriMath/issues/2319
        /// </remarks>
        private static bool RealMembers(Entity family, Entity expression, Variable x, Real lower, Real upper, List<Entity> roots)
        {
            var parameters = family.Vars.Where(v => v != x && !expression.Vars.Contains(v)).Distinct().ToList();
            if (parameters.Count == 0)
            {
                roots.Add(family);
                return true;
            }
            if (parameters.Count > 1 || !TreeAnalyzer.TryGetPolyLinear(family, parameters[0], out var step, out var start)
                || step.Evaled is not Complex { IsFinite: true, IsZero: false } q
                || start.Evaled is not Complex { IsFinite: true } p)
                return false;
            Entity Member(EInteger n) => family.Substitute(parameters[0], Integer.Create(n)).InnerSimplified;
            if (!q.ImaginaryPart.IsZero)
            {
                // Real at most where the imaginary parts cancel, n = -Im(p) / Im(q).
                var at = (-p.ImaginaryPart / q.ImaginaryPart).EDecimal;
                var whole = at.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.HalfEven));
                if (at.Subtract(whole).Abs().CompareTo(EDecimal.Create(1, -30)) < 0)
                    roots.Add(Member(whole.ToEInteger()));
                return true;
            }
            if (!IsRounding(p.ImaginaryPart))
                return true;
            // A real step: n runs over the whole numbers between the ends mapped back, of which an infinite range holds
            // infinitely many.
            if (!lower.EDecimal.IsFinite || !upper.EDecimal.IsFinite)
                return false;
            var (atLower, atUpper) = ((lower - p.RealPart) / q.RealPart, (upper - p.RealPart) / q.RealPart);
            var (from, to) = atLower < atUpper ? (atLower, atUpper) : (atUpper, atLower);
            var first = from.EDecimal.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.Floor)).ToEInteger();
            var last = to.EDecimal.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.Ceiling)).ToEInteger();
            if ((last - first).CompareTo(EInteger.FromInt32(MostBreaks)) > 0)
                return false;
            for (var n = first; n.CompareTo(last) <= 0; n += EInteger.One)
                roots.Add(Member(n));
            return true;
        }

        /// <summary>
        /// Whether a break's decimal <paramref name="value"/> is strictly inside the range, and not a bound however it
        /// rounds.
        /// </summary>
        /// <remarks>
        /// A zero at a bound is not a break inside: the antiderivative is taken there from inside the range. Its exact
        /// spelling and the bound's evaluate a few units in the last digit apart, and where the zero's fell inside it
        /// was counted as one, and the integral took a jump the range does not hold: 2 pi under <c>sin(2x)</c> fell a
        /// hair below 2 pi, and the integral of <c>x sgn(sin(2x))</c> over <c>[pi, 2 pi]</c> was <c>-9/4 pi^2</c>, where
        /// it is <c>-pi^2/4</c>. Two rational multiples of pi that differ at all differ by far more than the tolerance.
        /// https://github.com/asc-community/AngouriMath/issues/2858
        /// </remarks>
        private static bool StrictlyInside(Real value, Real lower, Real upper)
            => value > lower && value < upper && !Coincide(value, lower) && !Coincide(value, upper);

        private static bool IsRounding(Real part) => part.EDecimal.Abs().CompareTo(EDecimal.Create(1, -30)) < 0;

        /// <summary>
        /// Adds the zeros of the cosine (<paramref name="halfPeriodShift"/>) or the sine of
        /// <paramref name="argument"/> strictly inside the range: where it is <c>pi/2 + k pi</c>,
        /// or <c>k pi</c>, for a whole <c>k</c>. An argument that is not linear is solved for each of them that its
        /// enclosure over the range holds.
        /// </summary>
        private static bool PeriodicZeros(Entity argument, Variable x, Real lower, Real upper, bool halfPeriodShift, List<(Entity At, Real Value)> breaks)
        {
            if (!TreeAnalyzer.TryGetPolyLinear(argument, x, out var a, out var b)
                || a.Evaled is not Real { EDecimal.IsFinite: true, IsZero: false } slope
                || b.Evaled is not Real { EDecimal.IsFinite: true } intercept
                || MathS.pi.Evaled is not Real pi)
                return PeriodicZerosOffTheRealLine(argument, x, lower, upper, halfPeriodShift, breaks)
                    ?? PeriodicZerosOfACurve(argument, x, lower, upper, halfPeriodShift, breaks);
            if (!lower.EDecimal.IsFinite || !upper.EDecimal.IsFinite)
                return false;
            // x = (c + k pi - b)/a, so k runs over the whole numbers between the ends mapped back.
            var shift = halfPeriodShift ? pi / 2 : Integer.Zero;
            var atLower = (slope * lower + intercept - shift) / pi;
            var atUpper = (slope * upper + intercept - shift) / pi;
            var (from, to) = atLower < atUpper ? (atLower, atUpper) : (atUpper, atLower);
            var first = from.EDecimal.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.Floor)).ToEInteger();
            var last = to.EDecimal.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.Ceiling)).ToEInteger();
            if ((last - first).CompareTo(EInteger.FromInt32(MostBreaks)) > 0)
                return false;
            for (var k = first; k.CompareTo(last) <= 0; k += EInteger.One)
            {
                var at = ((halfPeriodShift ? MathS.pi / 2 : Integer.Zero) + Integer.Create(k) * MathS.pi - b) / a;
                if (at.InnerSimplified.Evaled is Real { EDecimal.IsFinite: true } value && StrictlyInside(value, lower, upper))
                    breaks.Add((at.InnerSimplified, value));
            }
            return true;
        }

        /// <summary>
        /// <see cref="PeriodicZeros"/> for an <paramref name="argument"/> <c>a x + b</c> that is off the real line but at one
        /// point at most, as <c>(1 + i) x</c> is and <c>x + i</c> is nowhere on it: a zero of the sine or the cosine is
        /// real. <see langword="null"/> where the argument is another.
        /// </summary>
        private static bool? PeriodicZerosOffTheRealLine(Entity argument, Variable x, Real lower, Real upper, bool halfPeriodShift, List<(Entity At, Real Value)> breaks)
        {
            if (!TreeAnalyzer.TryGetPolyLinear(argument, x, out var a, out var b)
                || a.Evaled is not Complex { IsFinite: true, IsZero: false } slope || b.Evaled is not Complex { IsFinite: true } intercept
                || slope.ImaginaryPart.IsZero && intercept.ImaginaryPart.IsZero)
                return null;
            if (slope.ImaginaryPart.IsZero)
                return true;
            var at = (-MathS.Im(b) / MathS.Im(a)).InnerSimplified;
            if (at.Evaled is not Real { IsFinite: true } value)
                return null;
            if (StrictlyInside(value, lower, upper)
                && ((a * at + b) / MathS.pi - (halfPeriodShift ? Rational.Create(1, 2) : Integer.Zero)).Evaled is Complex halfTurns
                && IsRounding((Real)(halfTurns.RealPart - halfTurns.RealPart.EDecimal.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.HalfEven))).Evaled))
                breaks.Add((at, value));
            return true;
        }

        /// <summary>
        /// <see cref="PeriodicZeros"/> for an <paramref name="argument"/> that is not linear: the solutions in the range
        /// of <c>argument = pi/2 + k pi</c>, or <c>k pi</c>, for each whole <c>k</c> the argument can reach there.
        /// </summary>
        /// <remarks>
        /// The antiderivative of <c>x/(2 + cos(x^2))</c> holds <c>tan(x^2/2)</c>, which jumps at <c>sqrt(pi)</c>, and
        /// <c>F(b) - F(a)</c> over <c>[0, 2]</c> was -0.52 where the integral of the positive integrand is 1.29.
        /// https://github.com/asc-community/AngouriMath/issues/3073
        /// </remarks>
        private static bool PeriodicZerosOfACurve(Entity argument, Variable x, Real lower, Real upper, bool halfPeriodShift, List<(Entity At, Real Value)> breaks)
        {
            if (IntervalEvaluation.RangeOver(argument, x, lower, upper) is not { } range)
                return false;
            var shift = halfPeriodShift ? 0.5 : 0;
            var (first, last) = (System.Math.Floor(range.Low / System.Math.PI - shift), System.Math.Ceiling(range.High / System.Math.PI - shift));
            if (!(last - first <= MostBreaks) || System.Math.Abs(first) > int.MaxValue / 2)
                return false;
            var listed = new List<(Entity At, Real Value)>();
            for (var k = (int)first; k <= (int)last; k++)
                if (!SolvedZeros(argument - ((halfPeriodShift ? Rational.Create(2 * k + 1, 2) : Integer.Create(k)) * MathS.pi).InnerSimplified,
                        x, lower, upper, listed))
                    return false;
            breaks.AddRange(listed);
            return true;
        }

        /// <summary>
        /// The points of <c>[<paramref name="lower"/>, <paramref name="upper"/>]</c> where a node of
        /// <paramref name="antiderivative"/> whose argument leaves the real line crosses its branch cut, each with the
        /// node, the point, its decimal value and the unit its jump there is a whole multiple of; an empty list where no
        /// argument leaves the real line, or none crosses a cut; and <see langword="null"/> where a crossing cannot be
        /// ruled out or its jump cannot be settled. Bounds that are not numbers are passed as <see langword="null"/>, and
        /// any crossing at all is then one that cannot be placed.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="Inside"/> reads the real line with the parameters real, where <c>arctan</c> and the logarithm of a
        /// real argument have no cut to cross. A complex constant takes the argument off the line, and the path then
        /// can cross a cut where the integrand is continuous: <c>arctan(t - 3i)</c>, the antiderivative of
        /// <c>1/(1 + (t - 3i)^2)</c>, meets the imaginary axis at <c>-3i</c>, on <c>arctan</c>'s cut, and jumps by
        /// <c>pi</c> there, so its values at -2 and 2 differ by <c>pi</c> more than the integral between them does.
        /// https://github.com/asc-community/AngouriMath/issues/2460
        /// </para>
        /// <para>
        /// The cuts placed are <c>arctan</c>'s, the imaginary axis beyond <c>±i</c>, and the logarithm's, the negative
        /// real axis: for an argument that is a polynomial with numeric coefficients, where its real or its imaginary
        /// part, a real polynomial, is zero; and for the logarithm of the cosine or the sine of <c>a t + b</c>, which
        /// <c>tan</c> and <c>cot</c> integrate to, where its imaginary part is zero (see
        /// <see cref="TrigonometricCrossings"/>). Their jumps are whole multiples of <c>pi</c> and of
        /// <c>2 pi i / ln(base)</c>, and which multiple is read from the values a little either side. A power with an
        /// argument off the line is taken where its base does not cross the negative real axis, since its jump there
        /// is not a constant; a tangent, secant, cotangent or cosecant where its argument does not meet the real line,
        /// where its poles are. Anything else with an argument off the line is not read at all.
        /// </para>
        /// <para>
        /// A node whose argument holds no constant off the line, but leaves the line through a logarithm or a root of
        /// something negative, is read along the range instead, between bounds that are numbers (see
        /// <see cref="SampledCrossings"/>). With a letter in it, or in a bound, nothing is read and none is listed: that is asked of
        /// <see cref="WhereNothingStepsAtItsCut"/>.
        /// </para>
        /// </remarks>
        internal static List<(Entity Node, Entity At, Real Value, Entity Unit)>? CutCrossings(Entity antiderivative, Variable x, Real? lower, Real? upper)
        {
            var crossings = new List<(Entity Node, Entity At, Real Value, Entity Unit)>();
            var read = new HashSet<Entity>();
            foreach (var node in antiderivative.Nodes)
            {
                if (!read.Add(node))
                    continue;
                if (node is SumOverSetf sum && CrossesACutInATerm(sum, x, lower, upper))
                    return null;
                if (!node.DirectChildren.Any(child => child.ContainsNode(x) && OffTheRealLine(child)))
                {
                    if (!SampledCrossings(antiderivative, node, x, lower, upper, crossings))
                        return null;
                    continue;
                }
                var settled = node switch
                {
                    Sumf or Minusf or Mulf or Divf or Absf or Signumf or Sinf or Cosf
                        or Erff or Erfcf or Erfif or Sif or Shif or Conjugatef or Ref or Imf => true,
                    // b^g = e^(g ln b) for a constant b, and an integer power of anything, are continuous wherever their
                    // argument is.
                    Powf(var @base, _) when !@base.ContainsNode(x) || !OffTheRealLine(@base) => true,
                    Powf(_, Integer) => true,
                    Powf(var @base, _) => PolynomialCrossings(@base, x, imaginaryAxis: false) is { } points
                        && points.All(point => lower is not null && upper is not null && (point.Value < lower || point.Value > upper)),
                    Tanf(var argument) => MeetsTheRealLine(argument, x) is false,
                    Secantf(var argument) => MeetsTheRealLine(argument, x) is false,
                    Cotanf(var argument) => MeetsTheRealLine(argument, x) is false,
                    Cosecantf(var argument) => MeetsTheRealLine(argument, x) is false,
                    Arctanf(var argument) => Add(node, PolynomialCrossings(argument, x, imaginaryAxis: true), MathS.pi),
                    Logf(var @base, Cosf(var argument)) when !@base.ContainsNode(x) =>
                        Add(node, TrigonometricCrossings(argument, x, lower, upper, cosine: true), 2 * MathS.pi * MathS.i / MathS.Ln(@base)),
                    Logf(var @base, Sinf(var argument)) when !@base.ContainsNode(x) =>
                        Add(node, TrigonometricCrossings(argument, x, lower, upper, cosine: false), 2 * MathS.pi * MathS.i / MathS.Ln(@base)),
                    Logf(var @base, var argument) when !@base.ContainsNode(x) =>
                        Add(node, PolynomialCrossings(argument, x, imaginaryAxis: false), 2 * MathS.pi * MathS.i / MathS.Ln(@base)),
                    _ => false
                };
                if (!settled)
                    return null;
            }
            return crossings;

            bool Add(Entity node, List<(Entity At, Real Value)>? points, Entity unit)
            {
                if (points is null)
                    return false;
                foreach (var (at, value) in points)
                {
                    if (lower is null || upper is null)
                        return false;
                    if (value >= lower && value <= upper)
                        crossings.Add((node, at, value, unit));
                }
                return true;
            }
        }

        /// <summary>
        /// Whether a term of <paramref name="sum"/>, <c>sum(c(r) ln(u - r))</c> over the roots of a polynomial, crosses the
        /// logarithm's cut in the range, or is not shown to cross none.
        /// </summary>
        /// <remarks>
        /// For a real <c>u</c> the imaginary part of <c>u - r</c> is that of <c>-r</c> all along the range, and no term
        /// crosses. A <c>u</c> that leaves the real line can pass left of a root: the antiderivative of
        /// <c>1/(x^2 + 1 + sqrt(x))</c> holds <c>ln(sqrt(x) - r)</c> over the roots of <c>r^4 + r + 1</c>, and over
        /// <c>[-1, 0]</c>, where <c>sqrt(x)</c> goes down the imaginary axis, the term of <c>r = 0.7271 + 0.9341i</c>
        /// moves by <c>2 pi i</c>. The integral was -1.9157 + 0.1629i, where it is 0.6379 - 0.2958i.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </remarks>
        private static bool CrossesACutInATerm(SumOverSetf sum, Variable x, Real? lower, Real? upper)
        {
            if (!sum.ContainsNode(x) || lower is null || upper is null
                || ArgumentOfTheRoots(sum, x) is not { } argument || argument == x || TreeAnalyzer.IsRealValued(argument, x))
                return false;
            if (sum.Var is not Variable root || RootPolynomial(sum, x) is not { } polynomial || SumOverSet.NumericRoots(polynomial, x) is not { } roots)
                return true;
            foreach (var member in roots)
            {
                var term = sum.Expression.Substitute(root, member);
                foreach (var node in term.Nodes.Where(node => node.ContainsNode(x)).Distinct())
                {
                    var crossings = new List<(Entity Node, Entity At, Real Value, Entity Unit)>();
                    if (!SampledCrossings(term, node, x, lower, upper, crossings) || crossings.Count > 0)
                        return true;
                }
            }
            return false;
        }

        /// <summary>Whether <paramref name="expression"/> holds a constant that is not real.</summary>
        private static bool OffTheRealLine(Entity expression)
        {
            foreach (var node in expression.Nodes)
                if (node is Complex { ImaginaryPart.IsZero: false })
                    return true;
            return false;
        }

        /// <summary>
        /// Whether the linear <paramref name="argument"/> takes a real value at a real <paramref name="x"/>, or
        /// <see langword="null"/> where it is not linear with numeric coefficients.
        /// </summary>
        private static bool? MeetsTheRealLine(Entity argument, Variable x)
            => TreeAnalyzer.TryGetPolyLinear(argument, x, out var a, out var b)
               && a.Evaled is Complex { RealPart.EDecimal.IsFinite: true, ImaginaryPart.EDecimal.IsFinite: true } slope
               && b.Evaled is Complex { RealPart.EDecimal.IsFinite: true, ImaginaryPart.EDecimal.IsFinite: true } intercept
                ? !slope.ImaginaryPart.IsZero || intercept.ImaginaryPart.IsZero
                : null;

        /// <summary>
        /// The real <paramref name="x"/> where the polynomial <paramref name="argument"/> crosses the imaginary axis
        /// beyond <c>±i</c> (<paramref name="imaginaryAxis"/>) or the negative real axis, or <see langword="null"/> where
        /// it is not a polynomial with numeric coefficients, its crossings cannot be listed, it runs along the axis, or it
        /// meets the end of the cut, which is a singularity of the integrand.
        /// </summary>
        private static List<(Entity At, Real Value)>? PolynomialCrossings(Entity argument, Variable x, bool imaginaryAxis)
        {
            if (!TreeAnalyzer.TryGetPolynomial(argument, x, out var coefficients))
                return null;
            // The part that is zero on the axis, and the one that decides whether a point of it is on the cut.
            Entity across = Integer.Zero, along = Integer.Zero;
            var acrossIsZero = true;
            foreach (var pair in coefficients)
            {
                var (power, coefficient) = (pair.Key, pair.Value);
                if (power.Sign < 0 || coefficient.Evaled is not Complex { RealPart.EDecimal.IsFinite: true, ImaginaryPart.EDecimal.IsFinite: true } value)
                    return null;
                var (acrossPart, alongPart) = imaginaryAxis ? (value.RealPart, value.ImaginaryPart) : (value.ImaginaryPart, value.RealPart);
                if (!acrossPart.IsZero && !power.IsZero)
                    acrossIsZero = false;
                // x^0 is written as 1, since 0^0 is undefined here and would take the zero at 0 out of the solution.
                Entity monomial = power.IsZero ? Integer.One : MathS.Pow(x, Integer.Create(power));
                if (!acrossPart.IsZero)
                    across += acrossPart * monomial;
                if (!alongPart.IsZero)
                    along += alongPart * monomial;
            }
            // Constant across the axis: off it everywhere, or along it everywhere.
            if (acrossIsZero)
                return across.Evaled is Real { IsZero: true } ? null : new();
            if (EquationSolver.SolveBound(across.InnerSimplified, x) is not FiniteSet roots)
                return null;
            var points = new List<(Entity At, Real Value)>();
            foreach (var root in roots)
            {
                if (root.ContainsNode(x) || root.Vars.Any())
                    return null;
                switch (root.Evaled)
                {
                    case Real { EDecimal.IsFinite: true } at:
                        if (along.Substitute(x, root).Evaled is not Real { EDecimal.IsFinite: true } there)
                            return null;
                        var onTheCut = imaginaryAxis ? there > 1 || there < -1 : there < 0;
                        var atItsEnd = imaginaryAxis ? there >= 1 && there <= 1 || there <= -1 && there >= -1 : there.IsZero;
                        if (atItsEnd)
                            return null;
                        if (onTheCut)
                            points.Add((root, at));
                        break;
                    case Complex { ImaginaryPart.IsZero: false }:
                        break;
                    default:
                        return null;
                }
            }
            return points;
        }

        /// <summary>
        /// The real <paramref name="x"/> in the range where the cosine (<paramref name="cosine"/>) or the sine of
        /// <c>a x + b</c>, with <c>a</c> and <c>b</c> complex numbers, crosses the negative real axis, or
        /// <see langword="null"/> where the argument is not of that shape, the range is not finite where it would have
        /// to be, or the path meets a zero.
        /// </summary>
        /// <remarks>
        /// With <c>p = Re(a x + b)</c> and <c>q = Im(a x + b)</c>, both linear in <c>x</c>,
        /// <c>cos(p + i q) = cos p cosh q - i sin p sinh q</c> is real where <c>sin p = 0</c> or <c>q = 0</c>: at the
        /// multiples of <c>pi</c>, negative at the odd ones, and at the one point where <c>q = 0</c>, negative where
        /// <c>cos p</c> is there. <c>sin(p + i q) = sin p cosh q + i cos p sinh q</c> is real where <c>cos p = 0</c> or
        /// <c>q = 0</c>: negative at <c>-pi/2 + 2 k pi</c>, and where <c>sin p</c> is at the point <c>q = 0</c>. A point
        /// where the value touches the axis without crossing it jumps by no multiple, which the caller reads.
        /// </remarks>
        private static List<(Entity At, Real Value)>? TrigonometricCrossings(Entity argument, Variable x, Real? lower, Real? upper, bool cosine)
        {
            if (lower is null || upper is null
                || !TreeAnalyzer.TryGetPolyLinear(argument, x, out var a, out var b)
                || a.Evaled is not Complex { RealPart.EDecimal.IsFinite: true, ImaginaryPart.EDecimal.IsFinite: true } slope
                || b.Evaled is not Complex { RealPart.EDecimal.IsFinite: true, ImaginaryPart.EDecimal.IsFinite: true } intercept
                || slope.RealPart.IsZero && slope.ImaginaryPart.IsZero
                || MathS.pi.Evaled is not Real pi)
                return null;
            var points = new List<(Entity At, Real Value)>();
            // Where q = 0, if q moves at all: the value there is the real cos p or sin p.
            if (!slope.ImaginaryPart.IsZero)
            {
                var at = (-(Entity)intercept.ImaginaryPart / slope.ImaginaryPart).InnerSimplified;
                if (at.Evaled is not Real { EDecimal.IsFinite: true } value)
                    return null;
                if (value >= lower && value <= upper)
                {
                    var p = (slope.RealPart * (Entity)at + intercept.RealPart).InnerSimplified;
                    if ((cosine ? MathS.Cos(p) : MathS.Sin(p)).EvalNumerical() is not { ImaginaryPart.IsZero: true, RealPart: var there })
                        return null;
                    // A zero on the path is a pole of the integrand's tan or cot.
                    if (there.EDecimal.Abs().CompareTo(EDecimal.Create(1, -30)) < 0)
                        return null;
                    if (there < 0)
                        points.Add((at, value));
                }
            }
            // Where sin p = 0, or cos p = 0, if p moves at all; if it does not, q does and the point above is all.
            if (!slope.RealPart.IsZero)
            {
                if (!lower.EDecimal.IsFinite || !upper.EDecimal.IsFinite)
                    return null;
                // p = c + 2 k pi, so k runs over the whole numbers between the ends mapped back.
                Entity first = cosine ? MathS.pi : -MathS.pi / 2;
                var shift = cosine ? pi : -pi / 2;
                var atLower = (slope.RealPart * lower + intercept.RealPart - shift) / (2 * pi);
                var atUpper = (slope.RealPart * upper + intercept.RealPart - shift) / (2 * pi);
                var (from, to) = atLower < atUpper ? (atLower, atUpper) : (atUpper, atLower);
                var k0 = from.EDecimal.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.Floor)).ToEInteger();
                var k1 = to.EDecimal.RoundToIntegerNoRoundedFlag(EContext.CliDecimal.WithRounding(ERounding.Ceiling)).ToEInteger();
                if ((k1 - k0).CompareTo(EInteger.FromInt32(MostBreaks)) > 0)
                    return null;
                for (var k = k0; k.CompareTo(k1) <= 0; k += EInteger.One)
                {
                    var at = ((first + 2 * Integer.Create(k) * MathS.pi - intercept.RealPart) / slope.RealPart).InnerSimplified;
                    if (at.Evaled is not Real { EDecimal.IsFinite: true } value)
                        return null;
                    // The same point as the one where q = 0 is one crossing.
                    if (value >= lower && value <= upper && !points.Any(point => Coincide(point.Value, value)))
                        points.Add((at, value));
                }
            }
            else if ((cosine ? MathS.Sin(intercept.RealPart) : MathS.Cos(intercept.RealPart)).EvalNumerical() is not { RealPart: var constant }
                     || constant.EDecimal.Abs().CompareTo(EDecimal.Create(1, -30)) < 0)
                // p is constant at a point where the value is real all along the path.
                return null;
            return points;
        }

        /// <summary>The branch cuts read by <see cref="SampledCrossings"/>.</summary>
        private enum Cut
        {
            /// <summary><c>(-oo, 0)</c>: the logarithm's and a power's.</summary>
            NegativeReal,
            /// <summary>The imaginary axis beyond <c>±i</c>: <c>arctan</c>'s.</summary>
            ImaginaryBeyondOne,
            /// <summary>The imaginary axis between <c>±i</c>: <c>arccot</c>'s.</summary>
            ImaginaryWithinOne,
            /// <summary>The real axis beyond <c>±1</c>: <c>arcsin</c>'s and <c>arccos</c>'s.</summary>
            RealBeyondOne,
            /// <summary>The real axis between <c>±1</c>: <c>arcsec</c>'s and <c>arccsc</c>'s.</summary>
            RealWithinOne
        }

        /// <summary>
        /// The argument of <paramref name="node"/> where it is a function with a branch cut, the cut, and the constant its
        /// jump across the cut is a whole multiple of, <see langword="null"/> where the jump is not a constant; or
        /// <see langword="null"/> where <paramref name="node"/> has no cut read here.
        /// </summary>
        private static (Entity Argument, Cut Cut, Entity? Unit)? CutOf(Entity node, Variable x)
            => node switch
            {
                Logf(var @base, var argument) when !@base.ContainsNode(x) => (argument, Cut.NegativeReal, 2 * MathS.pi * MathS.i / MathS.Ln(@base)),
                Logf(_, var argument) => (argument, Cut.NegativeReal, null),
                Powf(var @base, var exponent) when @base.ContainsNode(x) && (exponent is not Integer || exponent.ContainsNode(x))
                    => (@base, Cut.NegativeReal, null),
                Arctanf(var argument) => (argument, Cut.ImaginaryBeyondOne, MathS.pi),
                Arccotanf(var argument) => (argument, Cut.ImaginaryWithinOne, MathS.pi),
                Arcsinf(var argument) => (argument, Cut.RealBeyondOne, null),
                Arccosf(var argument) => (argument, Cut.RealBeyondOne, null),
                Arcsecantf(var argument) => (argument, Cut.RealWithinOne, null),
                Arccosecantf(var argument) => (argument, Cut.RealWithinOne, null),
                _ => null
            };

        /// <summary>
        /// Adds to <paramref name="crossings"/> the points of the range where the argument of
        /// <paramref name="node"/>, which holds no constant off the real line but leaves the line by itself, crosses the
        /// node's branch cut or leaves it; and says whether each such crossing was settled. Nothing is read, and true is
        /// said, where the node has no cut read here, the bounds are not numbers, or the argument is real at every
        /// point read.
        /// </summary>
        /// <remarks>
        /// <para>
        /// An argument with no complex constant in it leaves the real line through a logarithm or a root of something
        /// negative, and can then cross a cut between two real points: <c>arctan(ln(x))</c>, the antiderivative of
        /// <c>1/((1 + ln(x)^2) x)</c>, has <c>ln(x) = ln(-x) + i pi</c> below 0, which meets <c>arctan</c>'s cut at
        /// <c>x = -1</c> and jumps by <c>pi</c> there, so its values at -2 and -1/2 differ by <c>pi</c> more than the
        /// integral between them does. An argument can also run along a cut and leave it: the antiderivative of
        /// <c>-x/sqrt(1 - x^2) - arccos(x)</c> over <c>x^2</c> holds <c>ln((sqrt(1 - x^2) + 1)/(sqrt(1 - x^2) - 1))/2</c>,
        /// whose argument is negative below 1 and leaves the real line below it above 1, where the logarithm drops by
        /// <c>2 pi i</c>. Neither has a polynomial argument for <see cref="PolynomialCrossings"/> to solve.
        /// https://github.com/asc-community/AngouriMath/issues/2809
        /// </para>
        /// <para>
        /// So the argument is read at points spread over the range, an infinite one through <c>s/(1 - s)</c>, each read
        /// as the side of the cut's line it is on (the sign of the part across the line, 0 on it); where two neighbours
        /// differ, the point where it changes
        /// is found by bisection. Where the argument is on the cut there, and not at its end, the cut is crossed or
        /// left. The point is found as a decimal, so only a node that stands in the antiderivative with a constant
        /// coefficient is taken through it: its jump there, which <see cref="Integration"/> reads a little either side,
        /// is then a constant whatever the exact point. A node whose jump is not a constant multiple of a unit -- a root
        /// changing sign, <c>arcsin</c> -- or that stands with a coefficient in <c>x</c> is not settled, and the
        /// integral is not taken through it.
        /// </para>
        /// </remarks>
        private static bool SampledCrossings(Entity antiderivative, Entity node, Variable x, Real? lower, Real? upper,
            List<(Entity Node, Entity At, Real Value, Entity Unit)> crossings)
        {
            if (lower is null || upper is null || lower.IsNaN || upper.IsNaN || !(lower < upper)
                || CutOf(node, x) is not { } cutOf
                || cutOf.Argument.Vars.Any(variable => variable != x)
                || TreeAnalyzer.IsRealValued(cutOf.Argument, x))
                return true;
            var (argument, cut, unit) = cutOf;
            // The range is read through a parameter s over a finite interval: x = s where the bounds are finite, and
            // x = a + s/(1 - s), b - s/(1 - s) over [0, 1], or s/(1 - s^2) over [-1, 1] where they are not.
            var (finiteBelow, finiteAbove) = (lower.EDecimal.IsFinite, upper.EDecimal.IsFinite);
            var (first, last) = (finiteBelow, finiteAbove) switch
            {
                (true, true) => (lower, upper),
                (false, false) => ((Real)Integer.MinusOne, (Real)Integer.One),
                _ => ((Real)Integer.Zero, (Real)Integer.One)
            };
            Real? At(Real s)
                => (finiteBelow, finiteAbove) switch
                {
                    (true, true) => s,
                    _ when s == last || !finiteBelow && !finiteAbove && s == first => null,
                    (true, false) => (Real)(lower + s / (1 - s)).Evaled,
                    (false, true) => (Real)(upper - s / (1 - s)).Evaled,
                    _ => (Real)(s / (1 - s * s)).Evaled
                };
            Complex? ValueAtParameter(Real s) => At(s) is { } point ? ValueAt(argument, x, point) : null;
            const int Pieces = 64;
            var points = new List<Real> { first };
            for (var k = 0; k < Pieces; k++)
                points.Add((Real)(first + (last - first) * Rational.Create(2 * k + 1, 2 * Pieces)).Evaled);
            points.Add(last);
            var values = points.Select(ValueAtParameter).ToList();
            // An argument with no value inside the range, or none that can be read, is not read.
            for (var k = 1; k < values.Count - 1; k++)
                if (values[k] is null)
                    return false;
            if (values.All(value => value is null || IsTiny(value.ImaginaryPart, value)))
                return true;
            // A bound where the argument has no value, as ln(x) at 0, is not a point read.
            if (values[0] is null)
                (points, values) = (points.Skip(1).ToList(), values.Skip(1).ToList());
            if (values[values.Count - 1] is null)
                (points, values) = (points.Take(points.Count - 1).ToList(), values.Take(values.Count - 1).ToList());
            Entity? coefficient = null;
            for (var k = 0; k + 1 < points.Count; k++)
            {
                var (left, right) = (points[k], points[k + 1]);
                var (leftSide, rightSide) = (Side(values[k]!, cut), Side(values[k + 1]!, cut));
                // Every change of side between the two, each found as the first one after the last.
                for (var changes = 0; leftSide != rightSide; changes++)
                {
                    if (changes > 4)
                        return false;
                    var (from, to, toSide) = (left, right, rightSide);
                    for (var step = 0; step < 400 && (to - from).EDecimal.CompareTo(Width(from)) > 0; step++)
                    {
                        var middle = (Real)((from + to) / 2).Evaled;
                        // A middle where the argument has no value, as ln(x) at 0 in [-2, 2], is moved off it.
                        if (ValueAtParameter(middle) is not { } atTheMiddle)
                        {
                            middle = (Real)(from + (to - from) * Rational.Create(3, 7)).Evaled;
                            if (ValueAtParameter(middle) is not { } offTheMiddle)
                                return false;
                            atTheMiddle = offTheMiddle;
                        }
                        var side = Side(atTheMiddle, cut);
                        if (side == leftSide)
                            from = middle;
                        else
                            (to, toSide) = (middle, side);
                    }
                    if ((to - from).EDecimal.CompareTo(Width(from)) > 0)
                        return false;
                    // A point on the line is the point where the side changes; else the change is between the two.
                    var parameter = leftSide == 0 ? from : toSide == 0 ? to : (Real)((from + to) / 2).Evaled;
                    // Within rounding of a point read, as a bound on the line is, it is that point.
                    foreach (var point in new[] { points[k], points[k + 1] })
                        if ((parameter - point).EDecimal.Abs().CompareTo(Width(point).Multiply(4)) <= 0)
                            parameter = point;
                    (left, leftSide) = (to, toSide);
                    // A pole of the argument changes its side through infinity, and a jump of the argument is a break of a
                    // node inside it, as ln(x) jumps at 0: neither is a crossing of this node's cut, and Inside lists both.
                    if (At(parameter) is not { } at || ValueAt(argument, x, at) is not { } there
                        || there.Abs().EDecimal.CompareTo(EDecimal.Create(1, 15)) > 0
                        || !ContinuousAt(argument, x, at, there, at == lower, at == upper))
                        continue;
                    var along = cut is Cut.NegativeReal or Cut.RealBeyondOne or Cut.RealWithinOne ? there.RealPart : there.ImaginaryPart;
                    var size = along.EDecimal.Abs();
                    var end = cut is Cut.NegativeReal ? EDecimal.Zero : EDecimal.One;
                    // At the end of the cut, its branch point, a root, arcsin and arccos are continuous, and a logarithm's
                    // argument is zero, which Inside lists as a break; arctan and arccot are singular at ±i, where the
                    // integrand has a pole.
                    if (size.Subtract(end).Abs().CompareTo(EDecimal.Create(1, -25)) < 0)
                    {
                        if (unit is null || cut is Cut.NegativeReal)
                            continue;
                        return false;
                    }
                    var onTheCut = cut switch
                    {
                        Cut.NegativeReal => along.EDecimal.Sign < 0,
                        Cut.ImaginaryBeyondOne or Cut.RealBeyondOne => size.CompareTo(EDecimal.One) > 0,
                        _ => size.CompareTo(EDecimal.One) < 0
                    };
                    if (!onTheCut)
                        continue;
                    // A node that keeps its value across, as a root does where its argument leaves the negative real axis
                    // above it, does not jump; one whose jump is not a constant multiple of a unit is not settled.
                    if (node.Substitute(x, at).Evaled is not Complex { IsFinite: true, IsNaN: false } atTheNode)
                        return false;
                    if (ContinuousAt(node, x, at, atTheNode, at == lower, at == upper))
                        continue;
                    if (unit is null)
                        return false;
                    if (coefficient is null)
                    {
                        var standIn = Variable.CreateUnique(antiderivative, "u");
                        // The conditions the antiderivative is provided on are on x, and are not its coefficient.
                        coefficient = antiderivative.Substitute(node, standIn).Differentiate(standIn)
                            .Replace(inner => inner is Providedf provided ? provided.Expression : inner);
                        if (coefficient.ContainsNode(x) || coefficient.ContainsNode(standIn))
                            return false;
                    }
                    // A point on the line reached from both sides is one crossing.
                    if (!crossings.Any(crossing => crossing.Node == node && Coincide(crossing.Value, at)))
                        crossings.Add((node, at, at, unit));
                }
            }
            return true;

            static EDecimal Width(Real point) => EDecimal.Create(1, -40).Multiply(EDecimal.Max(point.EDecimal.Abs(), EDecimal.One));
        }

        /// <summary>
        /// Whether <paramref name="argument"/>, which is <paramref name="there"/> at <paramref name="at"/>, has nearly that
        /// value a little either side of it, or on the one side inside the range at a bound.
        /// </summary>
        private static bool ContinuousAt(Entity argument, Variable x, Real at, Complex there, bool atTheLowerBound, bool atTheUpperBound)
        {
            var aside = Rational.Create(EInteger.One, EInteger.FromInt32(10).Pow(20));
            var tolerance = EDecimal.Create(1, -6).Multiply(EDecimal.Max(there.Abs().EDecimal, EDecimal.One));
            foreach (var (side, skipped) in new[] { (-aside, atTheLowerBound), (aside, atTheUpperBound) })
                if (!skipped && (ValueAt(argument, x, (Real)(at + side).Evaled) is not { } near
                        || ((Complex)(near - there).Evaled).Abs().EDecimal.CompareTo(tolerance) > 0))
                    return false;
            return true;
        }

        /// <summary>The value of <paramref name="argument"/> at <paramref name="point"/>, or <see langword="null"/> where it has no finite one.</summary>
        private static Complex? ValueAt(Entity argument, Variable x, Real point)
            => argument.Substitute(x, point).Evaled is Complex { IsFinite: true, IsNaN: false } value ? value : null;

        /// <summary>Whether <paramref name="part"/> is rounding beside <paramref name="value"/>.</summary>
        private static bool IsTiny(Real part, Complex value)
            => part.EDecimal.Abs().CompareTo(EDecimal.Create(1, -40).Multiply(EDecimal.Max(value.Abs().EDecimal, EDecimal.One))) <= 0;

        /// <summary>The sign of the part of <paramref name="value"/> across the line <paramref name="cut"/> is on, 0 on the line.</summary>
        private static int Side(Complex value, Cut cut)
        {
            var across = cut is Cut.NegativeReal or Cut.RealBeyondOne or Cut.RealWithinOne ? value.ImaginaryPart : value.RealPart;
            return IsTiny(across, value) ? 0 : across.EDecimal.Sign;
        }

        /// <summary>
        /// Two decimal values of the same point, reached by different exact spellings.
        /// </summary>
        private static bool Coincide(Real a, Real b)
            => a.EDecimal.Subtract(b.EDecimal).Abs().CompareTo(EDecimal.Create(1, -30)) < 0;
    }
}
