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
    /// An indefinite integral of an integrand holding <c>abs(u)</c>, <c>sgn(u)</c> or a part of <c>u</c> (see
    /// <see cref="ArgumentReadAsReal"/>), where <c>u</c> leaves the real line at a real <c>x</c>, conditioned on <c>u</c>
    /// being real where the antiderivative is not one beyond that.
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
        /// <paramref name="antiderivative"/>, or it on the condition that each modulus, sign and part of
        /// <paramref name="integrand"/> has a real argument where it is shown not to be one beyond that;
        /// <see langword="null"/> where <paramref name="antiderivative"/> is, or where an argument is real nowhere.
        /// </summary>
        internal static Entity? WhereTheArgumentsAreReal(Entity? antiderivative, Entity integrand, Variable x)
        {
            if (antiderivative is null)
                return null;
            var conditions = new List<Entity>();
            foreach (var argument in integrand.Nodes
                         .Select(ArgumentReadAsReal)
                         .Where(argument => argument is not null && argument.ContainsNode(x) && !TreeAnalyzer.IsRealValued(argument, x))
                         .Distinct())
            {
                // Where it is defined with every node read over the reals, it is real there; a condition that is
                // always true says the argument does not leave the real line where it has a value: 1/x, or a x + b.
                // A constant off the line is no node read over the reals, so x + i is defined everywhere and real
                // nowhere: where it is seen off the line where its condition holds, the condition says nothing, and
                // there is no real argument to keep the answer to.
                // https://github.com/asc-community/AngouriMath/issues/2810
                var real = argument!.DomainConditionIn(Domain.Real).InnerSimplified;
                if (IsSeenOffTheLineWhere(argument, real, x))
                    real = Entity.Boolean.False;
                if (real != Entity.Boolean.True && !conditions.Contains(real))
                    conditions.Add(real);
            }
            if (conditions.Count == 0)
                return antiderivative;
            var condition = conditions.Aggregate((left, right) => left & right);
            // With other symbols in it, the points off the line move with them: the answer keeps to the real
            // arguments without being measured, and where there are none it is not given.
            if (integrand.Vars.Concat(antiderivative.Vars).Any(variable => variable != x && variable.Name != "C"))
                return condition.InnerSimplified == Entity.Boolean.False ? null : antiderivative.Provided(condition);
            return HoldsOffTheLine(antiderivative, integrand, condition, x) ? antiderivative
                : condition.InnerSimplified == Entity.Boolean.False ? null
                : antiderivative.Provided(condition);
        }

        /// <summary>
        /// The argument of a node the integrator reads as it reads it for a real argument: <c>abs(u)</c>, <c>sgn(u)</c>,
        /// and the parts <c>Re(u)</c>, <c>Im(u)</c>, <c>arg(u)</c> and <c>conj(u)</c>; <see langword="null"/> for any other
        /// node.
        /// </summary>
        /// <remarks>
        /// None of them is holomorphic, and a substitution <c>t = u</c> that reads <c>Im(t)</c> as the constant 0 or
        /// <c>conj(t)</c> as <c>t</c> holds only where <c>u</c> is real: <c>e^x Im(sqrt(x))</c> was answered
        /// <c>Im(sqrt(x)) e^x</c>, which over <c>[-1, 1]</c> is <c>-1/e</c> where the integral is <c>0.3789</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2808
        /// </remarks>
        internal static Entity? ArgumentReadAsReal(Entity node)
            => node switch
            {
                Absf(var argument) => argument,
                Signumf(var argument) => argument,
                Ref(var argument) => argument,
                Imf(var argument) => argument,
                Argf(var argument) => argument,
                Conjugatef(var argument) => argument,
                _ => null
            };

        /// <summary>
        /// Whether <paramref name="argument"/>, with its other symbols at real sample values, is off the real line at a
        /// sampled point where <paramref name="real"/> holds.
        /// </summary>
        private static bool IsSeenOffTheLineWhere(Entity argument, Entity real, Variable x)
        {
            var others = argument.Vars.Where(variable => variable != x).Distinct().ToList();
            foreach (var at in SamplePoints)
            {
                var point = Real.Create(EDecimal.FromString(at));
                var bound = argument.Substitute(x, point);
                var holds = real.Substitute(x, point);
                for (var k = 0; k < others.Count; k++)
                {
                    var value = Real.Create(EDecimal.FromString(SamplePoints[(k * 5 + 3) % SamplePoints.Length]));
                    bound = bound.Substitute(others[k], value);
                    holds = holds.Substitute(others[k], value);
                }
                if (holds.Evaled is not Entity.Boolean condition || !(bool)condition)
                    continue;
                if (bound.Evaled is Complex { IsFinite: true, IsNaN: false } complex and not Real
                    && complex.ImaginaryPart.EDecimal is { IsFinite: true } imaginary && !imaginary.IsZero
                    && imaginary.Abs().CompareTo(EDecimal.FromString("1e-20")) > 0)
                    return true;
            }
            return false;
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
