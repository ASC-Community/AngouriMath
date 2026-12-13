//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Multithreading;
using AngouriMath.Extensions;
using PeterO.Numbers;
using System.Collections.Generic;
using System.Linq;

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    using static AngouriMath.Entity.Set;
    using static Entity;
    internal static class TrigonometricSolver
    {
        /// <summary>
        /// Rewrites an equation that mixes <c>sin(u)</c> and <c>cos(u)</c> into one written
        /// in a single function, by way of <c>cos(u)^2 = 1 - sin(u)^2</c> or its mirror.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Without this the equation reaches the exponential solver, which writes both
        /// functions in terms of <c>e^(i u)</c> -- so <c>cos(a x)^2 + sin(a x) + c = 0</c>,
        /// which is a quadratic in <c>sin(a x)</c>, becomes a *quartic* in <c>e^(i a x)</c>
        /// and is answered with pages of nested radicals where there are two arcsines.
        /// https://github.com/asc-community/AngouriMath/issues/270
        /// </para>
        /// <para>
        /// Nothing new is needed to solve what comes out: the replacement machinery in
        /// <see cref="AnalyticalEquationSolver"/> already reduces a polynomial in
        /// <c>sin(u)</c> to a polynomial in a fresh variable and inverts the arcsine
        /// afterwards, which is why <c>sin(x)^2 + sin(x) = 0</c> has always answered well.
        /// The mixed form simply never became one.
        /// </para>
        /// <para>
        /// Only whole even powers are rewritten, and the rewrite is kept only if it removes
        /// the other function entirely. An odd power leaves a square root of a square behind
        /// -- <c>sin(x) + cos(x)</c> is not a polynomial in either function -- so those are
        /// declined here and left to the solvers that already handle them.
        /// </para>
        /// </remarks>
        internal static bool TryRewriteInOneFunction(Entity expr, Variable x, out Entity rewritten)
        {
            rewritten = expr;
            static bool Mentions<T>(Entity where, Variable x) where T : Entity
                => where.Nodes.Any(node => node is T && node.DirectChildren[0].ContainsNode(x));

            if (!Mentions<Sinf>(expr, x) || !Mentions<Cosf>(expr, x))
                return false;

            var asSine = expr.Replace(node => node switch
            {
                Powf(Cosf(var arg), Integer { IsPositive: true } power)
                    when power.EInteger.IsEven && arg.ContainsNode(x)
                    => MathS.Pow(1 - MathS.Pow(MathS.Sin(arg), 2),
                                 Integer.Create(power.EInteger.Divide(2))),
                _ => node
            });
            if (!Mentions<Cosf>(asSine, x))
            {
                // Folded, because the halved power is often 1 and `(1 - sin(x)^2)^1` is not
                // recognised as a polynomial in sin(x) by the replacement machinery that has
                // to solve it -- the rewrite fired and then bought nothing.
                rewritten = asSine.InnerSimplified;
                return true;
            }

            var asCosine = expr.Replace(node => node switch
            {
                Powf(Sinf(var arg), Integer { IsPositive: true } power)
                    when power.EInteger.IsEven && arg.ContainsNode(x)
                    => MathS.Pow(1 - MathS.Pow(MathS.Cos(arg), 2),
                                 Integer.Create(power.EInteger.Divide(2))),
                _ => node
            });
            if (!Mentions<Sinf>(asCosine, x))
            {
                rewritten = asCosine.InnerSimplified;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Solves an equation in sines and cosines of <c>a x + b</c>, the tangent and the
        /// cotangent among them, for <paramref name="variable"/>, as a polynomial in
        /// <c>t = e^(i u x)</c>.
        /// </summary>
        /// <remarks>
        /// <c>e^(i a x)</c> is <c>t^(a / u)</c> only where <c>a / u</c> is a whole number: a power
        /// of <c>t</c> that is not is its principal value, one of several, so the roots in <c>t</c>
        /// were put back with the period of <c>e^(i x)</c> whatever the arguments' periods were.
        /// <c>(cos(x/2 + 1) - 1) / tan(x) = 0</c> was answered <c>-2 + 2 pi n</c>, where the roots are
        /// <c>-2 + 4 pi n</c>, and <c>sin(x/2) - sin(x/3) = 0</c> was answered <c>2 pi n</c>. So
        /// <c>u</c> is <c>1</c> where every slope <c>a</c> is a whole number, as it always was, and
        /// otherwise the largest that each slope is a whole multiple of. Where two slopes have a
        /// ratio that is not rational, <c>sin(2x/pi) / sec(2x + 1/2)</c>, there is no such
        /// <c>u</c>, and the equation is not one polynomial in a single <c>t</c>; it is left to
        /// the routes after this one.
        /// https://github.com/asc-community/AngouriMath/issues/2882
        /// </remarks>
        internal static bool TrySolveLinear(Entity expr, Variable variable, out Set res)
            => TrySolveLinear(expr, variable, out res, out _);

        /// <summary>
        /// <see cref="TrySolveLinear(Entity, Variable, out Set)"/>, and whether the equation is a
        /// polynomial in <c>t</c> whose coefficients are constants and whose roots were not found.
        /// Its roots are then infinitely many families in <c>x</c>, none of which a route after
        /// this one writes, and a numerical search in <c>x</c> answered finitely many points of
        /// some of them: <c>sin(3x) + cos(x/2 + pi/4) = 0</c>, whose polynomial in
        /// <c>t = e^(i x/2)</c> has a double root, came back as nine numbers, two of them near-copies.
        /// https://github.com/asc-community/AngouriMath/issues/2888
        /// </summary>
        internal static bool TrySolveLinear(Entity expr, Variable variable, out Set res, out bool unsolvedPolynomial)
        {
            res = Empty;
            unsolvedPolynomial = false;
            var replacement = Variable.CreateTemp(expr.Vars);
            expr = expr.Replace(Patterns.NormalTrigonometricForm);
            if (CommonPeriodUnit(expr, variable) is not var (unit, exponents))
                return false;
            expr = expr.Replace(Patterns.TrigonometricToExponentialRules(variable, replacement,
                exponents is null ? null : slope => exponents.TryGetValue(slope, out var power) ? power : slope));
            MultithreadingFunctional.ExitIfCancelled();
            // if there is still original variable after replacements,
            // equation is not in a form f(sin(x), cos(x), tan(x), cot(x))
            if (expr.ContainsNode(variable))
                return false;

            if (AnalyticalEquationSolver.Solve(expr, replacement) is FiniteSet els)
            {
                MultithreadingFunctional.ExitIfCancelled();
                if (MathS.Pow(MathS.e, MathS.i * variable).InvertEach(els, variable) is not { } inverted)
                    return false;
                // The roots of e^(i u x) = t are those of e^(i x) = t over u.
                if (exponents is null)
                    res = inverted;
                else if (inverted is FiniteSet roots && (1 / unit).Simplify() is var reciprocal)
                    res = roots.Select(root => (root * reciprocal).InnerSimplified).ToSet();
                else
                    return false;
                return true;
            }
            unsolvedPolynomial = AnalyticalEquationSolver.DistinctRootsAtMost(expr, replacement) is > 0;
            return false;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is a rational function of sines, cosines, tangents,
        /// cotangents, secants and cosecants of <c>a x + b</c>, with every slope <c>a</c> a real
        /// number, and mentions <paramref name="x"/> nowhere else. Such an equation that has a
        /// root has infinitely many, so finitely many numbers are never all of them.
        /// </summary>
        /// <remarks>
        /// Each sine and cosine of <c>a x + b</c> is a polynomial in <c>e^(i a x)</c> and its
        /// inverse, so the expression is <c>f(x) = F(e^(i a_1 x), ..., e^(i a_k x))</c> for a
        /// rational <c>F</c>. For real slopes there are arbitrarily large real <c>T</c> with every
        /// <c>a_j T</c> as near a multiple of <c>2 pi</c> as wished: Dirichlet's simultaneous
        /// approximation where the slopes are incommensurate, a common period where they are
        /// not. Along such <c>T</c>, <c>f(x + T)</c> tends to <c>f(x)</c> uniformly near any point
        /// where <c>f</c> has a value, and by Hurwitz's theorem a root <c>x_0</c> of <c>f</c> that is
        /// not a root of every <c>x</c> is the limit of roots of <c>f(x + T)</c>, so <c>f</c> has
        /// roots near <c>x_0 + T</c> for every such <c>T</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2882
        /// </remarks>
        internal static bool IsPeriodicInRealLinearArguments(Entity expr, Variable x)
        {
            var mentioned = false;
            bool Walk(Entity node)
            {
                if (!node.ContainsNode(x))
                    return true;
                switch (node)
                {
                    case Sinf(var arg): return Linear(arg);
                    case Cosf(var arg): return Linear(arg);
                    case Tanf(var arg): return Linear(arg);
                    case Cotanf(var arg): return Linear(arg);
                    case Secantf(var arg): return Linear(arg);
                    case Cosecantf(var arg): return Linear(arg);
                    case Sumf(var a, var b): return Walk(a) && Walk(b);
                    case Minusf(var a, var b): return Walk(a) && Walk(b);
                    case Mulf(var a, var b): return Walk(a) && Walk(b);
                    case Divf(var a, var b): return Walk(a) && Walk(b);
                    case Powf(var @base, Integer): return Walk(@base);
                    default: return false;
                }
            }
            bool Linear(Entity argument)
            {
                if (!TreeAnalyzer.TryGetPolyLinear(argument, x, out var slope, out var shift)
                    || shift.ContainsNode(x)
                    || slope.Evaled is not Real { IsZero: false })
                    return false;
                mentioned = true;
                return true;
            }
            return Walk(expr) && mentioned;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is one of <see cref="IsPeriodicInRealLinearArguments"/>
        /// with two slopes whose ratio is not shown rational, so that it has no period and no
        /// <c>u</c> makes it a polynomial in <c>e^(i u x)</c>.
        /// </summary>
        internal static bool HasIncommensurateSlopes(Entity expr, Variable x)
            => IsPeriodicInRealLinearArguments(expr, x)
               && CommonPeriodUnit(expr.Replace(Patterns.NormalTrigonometricForm), x) is null;

        /// <summary>
        /// The <c>u</c> <see cref="TrySolveLinear(Entity, Variable, out Set)"/> writes <c>t = e^(i u x)</c> with, and the
        /// whole power <c>a / u</c> of <c>t</c> for each slope <c>a</c> of an argument
        /// <c>a x + b</c>; <see langword="null"/> powers where every slope is a whole number and
        /// <c>u</c> is <c>1</c>. <see langword="null"/> where two slopes have a ratio that is not
        /// shown rational.
        /// </summary>
        private static (Entity Unit, Dictionary<Entity, Entity>? Exponents)? CommonPeriodUnit(Entity expr, Variable x)
        {
            var slopes = new List<Entity>();
            foreach (var node in expr.Nodes)
            {
                var argument = node switch { Sinf(var arg) => arg, Cosf(var arg) => arg, _ => null };
                if (argument is not null && argument.ContainsNode(x)
                    && TreeAnalyzer.TryGetPolyLinear(argument, x, out var a, out _)
                    && a.InnerSimplified is var slope && !slopes.Contains(slope))
                    slopes.Add(slope);
            }
            if (slopes.All(slope => slope is Integer))
                return (Integer.One, null);
            // Each slope as a rational multiple p/q of the first; then u is the first over the least
            // common multiple of the qs, and each slope is (p/q) lcm u.
            var first = slopes[0];
            var ratios = new List<Rational>(slopes.Count);
            var denominators = EInteger.One;
            foreach (var slope in slopes)
            {
                var quotient = (slope / first).InnerSimplified;
                if (quotient is not Rational && !quotient.Vars.Any())
                    quotient = quotient.Simplify();
                if (quotient is not Rational ratio)
                    return null;
                ratios.Add(ratio);
                denominators = denominators.Lcm(ratio.ERational.Denominator);
            }
            var exponents = new Dictionary<Entity, Entity>();
            for (var i = 0; i < slopes.Count; i++)
                exponents[slopes[i]] = Integer.Create(ratios[i].ERational.Numerator.Multiply(denominators)
                    .Divide(ratios[i].ERational.Denominator));
            return ((first / Integer.Create(denominators)).InnerSimplified, exponents);
        }
    }
}