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
    /// <c>ln(x)/(1 + x^2)</c> has no elementary antiderivative, and its integral over <c>[0, +oo)</c> was left unevaluated.
    /// It is 0: <c>x -> 1/x</c> maps it onto its own negative. Likewise <c>ln(x) R(x)</c> for any rational <c>R</c> with
    /// <c>R(a^2/x) a^2/x^2 = R(x)</c> is <c>ln(a)</c> times the integral of <c>R</c>, where the integral converges.
    /// https://github.com/asc-community/AngouriMath/issues/2638
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALogarithmOverASymmetricRationalFunctionTest
    {
        /// <summary>Values from mpmath's quadrature at 30 digits.</summary>
        [Theory]
        [InlineData("ln(x)/(1 + x^2)", "0")]
        [InlineData("ln(x)/(x^2 + x + 1)", "0")]
        [InlineData("x ln(x)/(1 + x^2)^2", "0")]
        [InlineData("ln(x) (1 + x^2)/(1 + x^4)", "0")]
        [InlineData("ln(x)/(4 + x^2)", "0.544396522575900532625172224559")]
        [InlineData("ln(x)/(9 + x^2)", "0.575232049203867110238970097303")]
        [InlineData("ln(x)/(x^2 + 2x + 4)", "0.419076638473456469623951562782")]
        [InlineData("ln(x)/(x^2 + 3)", "0.498165567681529093555754443278")]
        public void TheIntegralOverTheHalfLineIsItsValue(string integrand, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", 0, "+oo".ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12,
                $"{integrand} over [0, +oo) was {integral}, not {expected}");
        }

        /// <summary>
        /// The symmetry without convergence says nothing: <c>ln(x)/x</c> has it and diverges, and with a pole on the
        /// half-line, or a denominator not of degree two more, no value is given by it.
        /// </summary>
        [Theory]
        [InlineData("ln(x)/x")]
        [InlineData("ln(x)/(x^2 - 3x + 1)")]
        [InlineData("ln(x) x/(x^2 + 1)")]
        public void ADivergentIntegralIsNotZero(string integrand)
        {
            var integral = integrand.ToEntity().Integrate("x", 0, "+oo".ToEntity()).Simplify();
            Assert.False(integral.Evaled is Number.Complex { IsFinite: true }, $"{integrand} over [0, +oo) was {integral}");
        }
    }
}
