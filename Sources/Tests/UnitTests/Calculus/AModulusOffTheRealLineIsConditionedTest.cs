//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The integrator reads <c>abs(u)^2</c> as <c>u^2</c>, <c>abs(u)</c> as <c>sgn(u) u</c> and <c>sgn(u)</c> as a
    /// constant, which they are only for a real <c>u</c>. <c>abs(sqrt(x))^2</c> was answered <c>x^2/2</c>, whose
    /// derivative at <c>x = -2</c> is -2 where the integrand is 2, and <c>abs(ln(x))</c> was answered
    /// <c>x abs(ln(x)) - x sgn(ln(x))</c>, whose derivative at <c>x = -2</c> is <c>2.9207 - 0.9111i</c> where the
    /// integrand is <c>3.2172</c>. The answer is now conditioned on <c>u</c> being real.
    /// https://github.com/asc-community/AngouriMath/issues/2797
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AModulusOffTheRealLineIsConditionedTest
    {
        private static readonly string[] Points = { "-7.3", "-2", "-0.83", "-0.31", "0.37", "0.71", "1.9", "4.6" };

        /// <summary>
        /// The derivative of the answer, by a central difference, is the integrand at every point where the answer has
        /// a value, and the answer has one at <paramref name="answered"/>, where <c>u</c> is real.
        /// </summary>
        [Theory]
        [InlineData("abs(sqrt(x))^2", "0.71")]
        [InlineData("abs(sqrt(x + 1))^2", "0.71")]
        [InlineData("x abs(sqrt(x + 1))", "0.71")]
        [InlineData("abs(ln(x))", "1.9")]
        [InlineData("sgn(ln(x))", "1.9")]
        [InlineData("abs(ln(x))^2", "1.9")]
        [InlineData("abs(ln(2 x + 1))", "1.9")]
        [InlineData("abs(log(10, x))", "1.9")]
        [InlineData("abs(arcsin(x))^2", "0.37")]
        [InlineData("abs(arccos(x / 2))^2", "0.37")]
        // https://github.com/asc-community/AngouriMath/issues/2808
        [InlineData("exp(x) Im(sqrt(x))", "0.71")]
        [InlineData("exp(x) arg(sqrt(x))", "0.71")]
        [InlineData("conj(x sqrt(x))", "0.71")]
        public void TheAnswerIsAnAntiderivativeWhereverItHasAValue(string integrand, string answered)
        {
            var expr = integrand.ToEntity();
            var antiderivative = expr.Integrate("x").Substitute("C", 0);
            Assert.DoesNotContain(antiderivative.Nodes, node => node is Integralf);
            var step = 1e-8.ToNumber();
            var compared = 0;
            foreach (var at in Points.Append(answered))
            {
                var point = at.ToEntity();
                if (expr.Substitute("x", point).EvalNumerical() is not Number.Complex { IsFinite: true, IsNaN: false } value)
                    continue;
                if (antiderivative.Substitute("x", point + step).EvalNumerical() is not Number.Complex { IsFinite: true, IsNaN: false } above
                    || antiderivative.Substitute("x", point - step).EvalNumerical() is not Number.Complex { IsFinite: true, IsNaN: false } below)
                {
                    Assert.NotEqual(answered, at);
                    continue;
                }
                var slope = ((above - below) / (2 * step)).EvalNumerical();
                Assert.True((slope - value).EvalNumerical().Abs() < 1e-5,
                    $"{integrand} was answered {antiderivative}, whose derivative at {at} is {slope} where the integrand is {value}");
                compared++;
            }
            Assert.True(compared > 0, $"{integrand} was answered {antiderivative}, with a value nowhere");
        }

        /// <summary>
        /// Where <c>u</c> is real nowhere there is no condition to keep the answer to, and the answer through a real
        /// <c>u</c> is not given: <c>abs(x + i)</c> was <c>sgn(x + i)(x + i)^2/2</c>, whose derivative at 1/2 is
        /// <c>0.8944 + 0.4472i</c> where the integrand is <c>1.1180</c>. Either left as written, or an antiderivative at
        /// every point.
        /// https://github.com/asc-community/AngouriMath/issues/2810
        /// </summary>
        [Theory]
        [InlineData("abs(x + i)")]
        [InlineData("sgn(x + i)")]
        [InlineData("sgn(x + i)^2")]
        [InlineData("abs(exp(i x))^2")]
        [InlineData("x^2 abs(exp(i x))^2")]
        [InlineData("exp(x) sgn(x^2 + i)")]
        [InlineData("sgn(exp(i x))")]
        [InlineData("abs(i x + 1)^3")]
        [InlineData("x sgn(i x + 1)")]
        [InlineData("abs(x + i a)")]
        public void Issue2810_AnArgumentRealNowhereIsNotReadAsReal(string integrand)
        {
            var expr = integrand.ToEntity();
            var antiderivative = expr.Integrate("x").Substitute("C", 0);
            if (antiderivative.Nodes.Any(node => node is Integralf))
                return;
            Assert.DoesNotContain(antiderivative.Vars, variable => variable.Name == "a");
            var step = 1e-8.ToNumber();
            foreach (var at in Points)
            {
                var point = at.ToEntity();
                var value = expr.Substitute("x", point).EvalNumerical();
                var slope = ((antiderivative.Substitute("x", point + step) - antiderivative.Substitute("x", point - step)) / (2 * step))
                    .EvalNumerical();
                Assert.True((slope - value).EvalNumerical().Abs() < 1e-5,
                    $"{integrand} was answered {antiderivative}, whose derivative at {at} is {slope} where the integrand is {value}");
            }
        }

        /// <summary>Where <c>u</c> is real wherever it has a value the answer carries no condition, as before.</summary>
        [Theory]
        [InlineData("abs(2 x - 1)")]
        [InlineData("x abs(2 x - 1)")]
        [InlineData("sgn(cos(2 x + 1))")]
        [InlineData("abs(sinh(x))^2")]
        [InlineData("sgn(e^x)")]
        public void ARealArgumentIsNotConditioned(string integrand)
        {
            var antiderivative = integrand.ToEntity().Integrate("x");
            Assert.DoesNotContain(antiderivative.Nodes, node => node is Integralf or Providedf);
        }
    }
}
