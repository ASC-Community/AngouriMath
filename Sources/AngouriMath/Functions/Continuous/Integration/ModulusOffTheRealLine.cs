//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra
{
    /// <summary>
    /// An indefinite integral of an integrand holding <c>abs(u)</c> or <c>sgn(u)</c>, where <c>u</c> leaves the real line
    /// at a real <c>x</c>, conditioned on <c>u</c> being real where the antiderivative is not one beyond that.
    /// </summary>
    /// <remarks>
    /// The rules read <c>abs(u)^2</c> as <c>u^2</c>, <c>abs(u)</c> as <c>sgn(u) u</c>, and <c>sgn(u)</c> as a constant,
    /// which they are only for a real <c>u</c>. <c>abs(sqrt(x))^2</c> was answered <c>x^2/2</c>, whose derivative at
    /// <c>x = -2</c> is <c>-2</c> where the integrand is 2, and <c>abs(ln(x))</c> was answered
    /// <c>x abs(ln(x)) - x sgn(ln(x))</c>, whose derivative at <c>x = -2</c> is <c>2.9207 - 0.9111i</c> where the
    /// integrand is <c>3.2172</c>. Where <c>u</c> is real the answer is right, so it is kept there, on the condition
    /// <c>DomainConditionIn(Domain.Real)</c> gives for <c>u</c>, as <c>abs(sqrt(x))</c> is already answered
    /// <c>provided x &gt;= 0</c>. An answer that differentiates back to the integrand wherever <c>u</c> is sampled off
    /// the line is left as it is: <c>sgn(sqrt(x))</c> is <c>i</c> all along <c>x &lt; 0</c>, a constant there.
    /// https://github.com/asc-community/AngouriMath/issues/2797
    /// </remarks>
    internal static class ModulusOffTheRealLine
    {
        /// <summary>
        /// <paramref name="antiderivative"/>, or it on the condition that each modulus and sign of
        /// <paramref name="integrand"/> has a real argument where it is shown not to be one beyond that;
        /// <see langword="null"/> where <paramref name="antiderivative"/> is.
        /// </summary>
        internal static Entity? WhereTheArgumentsAreReal(Entity? antiderivative, Entity integrand, Variable x)
        {
            if (antiderivative is null)
                return null;
            var conditions = new List<Entity>();
            foreach (var argument in integrand.Nodes
                         .Select(node => node switch { Absf(var measured) => measured, Signumf(var signed) => signed, _ => null })
                         .Where(argument => argument is not null && argument.ContainsNode(x) && !TreeAnalyzer.IsRealValued(argument, x))
                         .Distinct())
            {
                // Where it is defined with every node read over the reals, it is real there; a condition that is
                // always true says the argument does not leave the real line where it has a value: 1/x, or a x + b.
                var real = argument!.DomainConditionIn(Domain.Real).InnerSimplified;
                if (real != Entity.Boolean.True && !conditions.Contains(real))
                    conditions.Add(real);
            }
            if (conditions.Count == 0)
                return antiderivative;
            var condition = conditions.Aggregate((left, right) => left & right);
            // With other symbols in it, the points off the line move with them: the answer keeps to the real
            // arguments without being measured.
            if (integrand.Vars.Concat(antiderivative.Vars).Any(variable => variable != x && variable.Name != "C"))
                return antiderivative.Provided(condition);
            return HoldsOffTheLine(antiderivative, integrand, condition, x) ? antiderivative : antiderivative.Provided(condition);
        }

        /// <summary>
        /// Whether the numerical derivative of <paramref name="antiderivative"/> is <paramref name="integrand"/> at each
        /// sampled point where <paramref name="condition"/> is false and both have a value. A point where the
        /// antiderivative has no value is one it makes no claim at, as where it carries a condition of its own.
        /// </summary>
        /// <remarks>
        /// By a central difference, since the symbolic derivative of <c>abs(u)</c> and <c>sgn(u)</c> is answered only
        /// for a <c>u</c> shown real, which these are not.
        /// </remarks>
        private static bool HoldsOffTheLine(Entity antiderivative, Entity integrand, Entity condition, Variable x)
        {
            using var _ = MathS.Settings.DowncastingEnabled.Set(false);
            var step = EDecimal.FromString("1e-6");
            var tolerance = EDecimal.FromString("1e-6");
            foreach (var at in SamplePoints)
            {
                var point = EDecimal.FromString(at);
                if (condition.Substitute(x, Real.Create(point)).Evaled is not Entity.Boolean holds || (bool)holds)
                    continue;
                if (integrand.Substitute(x, Real.Create(point)).Evaled is not Complex { IsFinite: true, IsNaN: false } value)
                    continue;
                if (antiderivative.Substitute(x, Real.Create(point.Add(step))).Evaled is not Complex { IsFinite: true, IsNaN: false } above
                    || antiderivative.Substitute(x, Real.Create(point.Subtract(step))).Evaled is not Complex { IsFinite: true, IsNaN: false } below)
                    continue;
                var slope = (above - below) / Real.Create(step.Multiply(EDecimal.FromInt32(2)));
                var scale = EDecimal.Max(EDecimal.One, value.Abs().EDecimal);
                if (((Complex)(slope - value).Evaled).Abs().EDecimal.CompareTo(scale.Multiply(tolerance)) > 0)
                    return false;
            }
            return true;
        }

        /// <summary>Points on both sides of 0, away from the integers and halves a linear argument puts a zero at.</summary>
        [AngouriMath.Core.ConstantField]
        private static readonly string[] SamplePoints =
            { "-31.37", "-7.31", "-3.37", "-1.73", "-0.913", "-0.617", "-0.271", "-0.0437", "0.0391", "0.233", "0.571", "0.877", "1.39", "2.71", "6.83", "29.17" };
    }
}
