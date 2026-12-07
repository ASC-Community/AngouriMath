//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// <c>ln(u)</c> is taken of <c>abs(u)</c> in an antiderivative only where it stands alone, with a constant
    /// coefficient, so that the <c>i pi</c> dropped is a constant dropped. <c>ln(x)</c> over <c>[-2, -1]</c>, whose
    /// antiderivative is <c>x ln(x) - x</c>, was <c>2 ln(2) - 1</c>, without its <c>i pi</c>. And an antiderivative
    /// through the modulus or the sign of an argument off the real line is not one: <c>abs(ln(x))</c> over
    /// <c>[-1, 1]</c> was 0. Expected values from mpmath <c>quad</c> at 50 digits.
    /// https://github.com/asc-community/AngouriMath/issues/2715
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALogarithmOfANegativeNumberKeepsItsImaginaryPartTest
    {
        [Theory]
        [InlineData("ln(x)", "-2", "-1", "0.38629436111989061883", "3.14159265358979323846")]
        [InlineData("ln(x)", "-1", "1", "-2", "3.14159265358979323846")]
        [InlineData("ln(x)^2", "-2", "-1", "-9.68128709549273700717", "2.42715905403482204508")]
        [InlineData("x ln(x)", "-1", "0", "0.25", "-1.57079632679489661923")]
        [InlineData("ln(x - 3)", "0", "1", "0.90954250488443845535", "3.14159265358979323846")]
        [InlineData("log(10, x)", "-2", "-1", "0.16776550942471056278", "1.36437635384184134749")]
        [InlineData("artanh(x)", "2", "3", "0.43152310867767139116", "1.57079632679489661923")]
        // li(u) is Ei(ln(u)), and Ei(u) tends to i pi, not 0, as Re u tends to -oo above the real line.
        // https://github.com/asc-community/AngouriMath/issues/2716
        [InlineData("li(x)", "-2", "-1", "0.060089396701437629672", "3.5802459733906890014")]
        [InlineData("li(-x)", "0", "1", "0.051107250300079418347", "3.2700886281150946206")]
        [InlineData("li(x^3)", "-1", "0", "0.027700673331155747902", "3.2025626003599038676")]
        public void TheImaginaryPartIsKept(string integrand, string from, string to, string real, string imaginary)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var value = integral.EvalNumerical();
            Assert.True((value - (real.ToEntity() + MathS.i * imaginary.ToEntity()).EvalNumerical()).Abs() < 1e-12,
                $"{integrand} from {from} to {to} was {integral}");
        }

        /// <summary>Where <c>ln</c> stands alone the integral is real and written without <c>i</c>, as #2611 has it.</summary>
        [Theory]
        [InlineData("1/x", "-2", "-1", "-ln(2)")]
        [InlineData("1/x + 2/(x - 3)", "-2", "-1", "-ln(2) + 2 ln(4/5)")]
        public void ALogarithmStandingAloneIsStillReal(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf || node == MathS.i);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{integrand} was {integral}");
        }

        /// <summary>Ei(u) is -E1(-u) + i pi sgn(Im u), and E1(-u) tends to 0 as Re u tends to -oo.</summary>
        [Theory]
        [InlineData("Ei(2 ln(-x))", "0", ApproachFrom.Right, "i pi")]
        [InlineData("Ei(x - i)", "-oo", ApproachFrom.Right, "-i pi")]
        [InlineData("Ei(x)", "-oo", ApproachFrom.Right, "0")]
        public void EiOffTheRealLineTendsToIPi(string expr, string to, ApproachFrom side, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, expr.ToEntity().Limit("x", to.ToEntity(), side).Evaled);

        /// <summary>Not answered, or answered right: never 0, and never negative for a modulus.</summary>
        [Theory]
        [InlineData("abs(ln(x))", "-1", "1", "4.40923181907942097759", "0")]
        [InlineData("abs(ln(x - 1/2))", "-pi", "pi", "13.9351086733895198694", "0")]
        [InlineData("abs(ln(x)) / sqrt(x)", "-pi", "pi", "4.96814638521873812564", "-12.9643399414702057786")]
        [InlineData("sgn(ln(x)) / sqrt(x)", "-pi", "pi", "2.73855019241837458621", "0.55570052002308297149")]
        [InlineData("abs(ln(x))", "-2", "-1", "3.17133738865163960783", "0")]
        [InlineData("x abs(ln(x))", "-2", "-1", "-4.76364310000200523221", "0")]
        [InlineData("sgn(ln(x))", "-2", "-1", "0.12137098118218687754", "0.99067389768703830198")]
        [InlineData("sgn(ln(x))", "-1", "1", "-1.26763916548962773913", "0.93494324364136330711")]
        [InlineData("x abs(sqrt(x - 1))", "-2", "-1", "-2.39415767547737832330", "0")]
        [InlineData("abs(arcsin(x))", "0", "2", "2.40253061887369152602", "0")]
        public void AModulusOffTheRealLineIsNotReadAsReal(string integrand, string from, string to, string real, string imaginary)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            if (integral.Nodes.Any(node => node is Integralf))
                return;
            var value = integral.EvalNumerical();
            Assert.True((value - (real.ToEntity() + MathS.i * imaginary.ToEntity()).EvalNumerical()).Abs() < 1e-10,
                $"{integrand} from {from} to {to} was {integral}");
        }

        /// <summary>A sign whose argument keeps one phase over the range is a constant there, and is integrated.</summary>
        [Theory]
        [InlineData("x sgn(sqrt(x - 1))", "-2", "-1", "-3/2 * i")]
        [InlineData("x sgn(sqrt(2 x + 1))", "-3", "-1/2", "-35/8 * i")]
        public void ASignOfConstantPhaseIsIntegrated(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{integrand} was {integral}");
        }
    }
}
