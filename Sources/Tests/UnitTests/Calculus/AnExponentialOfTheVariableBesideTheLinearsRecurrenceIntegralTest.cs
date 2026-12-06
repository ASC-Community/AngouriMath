//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The recurrence for a negative whole power of a linear beside a power of another took a
    /// factor with a constant base out of the integral as a constant, whatever its exponent:
    /// <c>e^x/(x^2 sqrt(1 + x))</c> was answered as <c>e^x</c> times the antiderivative of the rest.
    /// Below by parts and the reciprocal substitution, that made the antiderivative of
    /// <c>e^(-x) arsinh(sqrt(x))</c> a constant, and its definite integral <c>0</c> on every interval.
    /// https://github.com/asc-community/AngouriMath/issues/2717
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnExponentialOfTheVariableBesideTheLinearsRecurrenceIntegralTest
    {
        private static readonly double[] Points = { 0.3, 0.7, 1.4, 2.1, 3.3 };

        /// <summary>Declined, or an antiderivative whose derivative is the integrand.</summary>
        private static void DeclinedOrDifferentiatesBack(string integrand)
        {
            var integral = integrand.ToEntity().Integrate("x");
            if (integral.Stringize().Contains("integral("))
                return;
            var derivative = integral.Substitute("C", 0).Differentiate("x");
            var original = integrand.ToEntity();
            foreach (var at in Points)
            {
                var want = original.Substitute("x", at).EvalNumerical();
                var got = derivative.Substitute("x", at).EvalNumerical();
                Assert.True(Math.Abs((double)(got - want).RealPart) + Math.Abs((double)(got - want).ImaginaryPart)
                            < 1e-9 * Math.Max(1, Math.Abs((double)want.RealPart)),
                    $"d/dx of the antiderivative of {integrand} is {got} at x = {at}, where the integrand is {want}");
            }
        }

        [Theory]
        [InlineData("exp(x)/(x^2*sqrt(1+x))")]
        [InlineData("exp(-x)/(x^2*sqrt(x+1))")]
        [InlineData("2^x/((x+1)^3*sqrt(x+2))")]
        [InlineData("exp(-1/x)/(x^2*sqrt(1+x))")]
        [InlineData("exp(x)*x/((x+1)^2*sqrt(x))")]
        [InlineData("exp(x)*(x+2)/((x+1)^2*sqrt(x+3))")]
        [InlineData("exp(-x)*arsinh(sqrt(x))")]
        public void Issue2717_AnExponentialOfTheVariableIsNotTakenOutAsAConstant(string integrand)
            => DeclinedOrDifferentiatesBack(integrand);

        /// <summary>The recurrence still answers where every factor is algebraic.</summary>
        [Theory]
        [InlineData("1/(x^2*sqrt(1+x))")]
        [InlineData("x^2/((x+1)^3*sqrt(x+2))")]
        [InlineData("a/(x^2*sqrt(1+x))")]
        public void Issue2717_TheRecurrenceStillAnswersAlgebraicIntegrands(string integrand)
        {
            var integral = integrand.ToEntity().Integrate("x");
            Assert.DoesNotContain("integral(", integral.Stringize());
            DeclinedOrDifferentiatesBack(integrand.Replace("a", "3"));
        }

        /// <summary>
        /// Definite integrals that were answered with the wrong antiderivative's difference, with
        /// their values from mpmath's quadrature: left unevaluated, or the value. The issue's own,
        /// <c>e^(-x) arsinh(sqrt(x))</c> over <c>[0, 1]</c>, was <c>0</c> and is left unevaluated,
        /// after a search too long for this suite.
        /// </summary>
        [Theory]
        [InlineData("integral(exp(x)/(x^2*sqrt(1+x)), x, 1, 2)", 1.33264952598981399)]
        [InlineData("integral(2^x/((x+1)^3*sqrt(x+2)), x, 0, 1)", 0.31295310287820328)]
        public void Issue2717_TheDefiniteIntegralIsItsValueOrLeftUnevaluated(string integral, double value)
        {
            var answer = integral.ToEntity().Simplify();
            if (answer.Stringize().Contains("integral("))
                return;
            var got = answer.EvalNumerical();
            Assert.True(Math.Abs((double)got.RealPart - value) < 1e-9 && Math.Abs((double)got.ImaginaryPart) < 1e-9,
                $"{integral} is {answer}, {got}, where it is {value}");
        }
    }
}
