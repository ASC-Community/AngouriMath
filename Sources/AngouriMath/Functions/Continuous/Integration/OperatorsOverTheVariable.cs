//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using static AngouriMath.Entity;

namespace AngouriMath.Functions.Algebra
{
    /// <summary>
    /// Integrands that hold the variable under an operator left unevaluated, one that differentiates by a variable or
    /// binds one: <c>derivative(abs(a + x^3), x)</c>, which has no closed form for a symbol <c>a</c> that may be
    /// complex, or <c>integral(e^(t x), t, 0, 1)</c>.
    /// </summary>
    /// <remarks>
    /// The rules of the integrator rewrite an integrand node by node, and a rewriting inside such an operator changes what
    /// it says: under <c>u = x^3</c>, <c>derivative(abs(a + x^3), x)</c> was read as <c>derivative(abs(a + u), x)</c>,
    /// which is 0, and a factor <c>e^(t x)</c> taken from under the integral over <c>t</c> left a <c>t</c> that nothing
    /// binds. So the operators are named here, each as an unknown function of the variable, and two rules are asked: a sum
    /// term by term, and the chain rule under the function a derivative is of.
    /// https://github.com/asc-community/AngouriMath/issues/3160
    /// </remarks>
    internal static class OperatorsOverTheVariable
    {
        /// <summary>Whether <paramref name="expr"/> holds <paramref name="x"/> under such an operator.</summary>
        internal static bool Holds(Entity expr, Variable x)
        {
            foreach (var node in expr.Nodes)
                if (IsAnOperator(node) && node.ContainsNode(x))
                    return true;
            return false;
        }

        /// <summary>
        /// The integral of an <paramref name="expr"/> for which <see cref="Holds"/>, or <see langword="null"/>.
        /// </summary>
        internal static Entity? Integrated(Entity expr, Variable x, bool integrateByParts)
        {
            if (Mulf.LinearChildren(expr).Any(factor => factor is Sumf or Minusf) || expr is Sumf or Minusf or Divf)
                if (IndefiniteIntegralSolver.SolveBySplittingSum(expr, x, integrateByParts) is { } termByTerm)
                    return termByTerm;

            var names = new Dictionary<Entity, Entity>();
            var named = Named(expr);
            foreach (var u in expr.Nodes.OfType<Derivativef>().Select(derivative => derivative.Expression).Distinct().ToList())
            {
                if (!u.ContainsNode(x) || MayJump(u, x))
                    continue;
                var duDx = Named(u.Differentiate(x).InnerSimplified);
                if (duDx.Evaled is Number.Complex { IsZero: true })
                    continue;
                var uSub = Variable.CreateUnique(expr, "u_sub");
                var inU = Functions.PartialFractions.Bare(
                    Functions.SingleQuotient.Combine(named.Substitute(Named(u), uSub) / duDx.Substitute(Named(u), uSub)).Simplify(1));
                if (inU.ContainsNode(x) || inU.Nodes.Any(node => node == MathS.NaN))
                    continue;
                if (Integration.ComputeIndefiniteIntegral(inU, uSub, integrateByParts) is { } answer)
                    return answer.Substitute(uSub, u);
            }
            return null;

            Entity Named(Entity e) => e.Replace(node =>
            {
                if (!IsAnOperator(node) || !node.ContainsNode(x))
                    return node;
                if (!names.TryGetValue(node, out var name))
                    names[node] = name = Variable.CreateUnique(names.Values.Aggregate(expr, (all, next) => all + next), "f_operator").Apply(x);
                return name;
            });
        }

        /// <summary>
        /// <paramref name="expr"/> with 0 for each derivative of a <c>sgn(u)</c> or an <c>arg(u)</c>, which for a real
        /// <c>u</c> are constant between their jumps. That <c>u</c> is real is <see cref="ModulusOffTheRealLine"/>'s to ask.
        /// </summary>
        internal static Entity WithoutTheDerivativesOfSigns(Entity expr, Variable x)
            => expr.Replace(node => node is Derivativef { Expression: Signumf or Argf } derivative && derivative.Var == x ? Number.Integer.Zero : node);

        private static bool IsAnOperator(Entity node)
            => node is CalculusOperator or Lambda or Quantifier or Set.ConditionalSet or Set.IndexedSetOperation;

        /// <summary>
        /// Whether <paramref name="u"/> may jump in <paramref name="x"/>, as a sign or a floor does. Its derivative is 0
        /// on both sides of the jump, and <paramref name="u"/> is not the integral of that across it.
        /// </summary>
        private static bool MayJump(Entity u, Variable x)
            => u.Nodes.Any(node => node.ContainsNode(x) && node is not (Variable or Sumf or Minusf or Mulf or Divf or Powf or Logf
                or TrigonometricFunction or Absf or Minf or Maxf or Factorialf or Polygammaf or Zetaf or IncompleteGammaf
                or Application or Derivativef or PartialDerivativef or Integralf));
    }
}
