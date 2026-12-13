//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The antiderivative of <c>sin(x/2)^2/(5/4 + sin(3x/2))</c> is a sum over the roots of a sextic,
    /// <c>sum(c(r) ln(tan(x/4) - r), r)</c>. Its breaks were read as if the sum's terms were <c>ln(x - r)</c>, so the
    /// poles of <c>tan(x/4)</c> went unlisted, and the integral over a whole number of its periods was the
    /// antiderivative at the bounds alone: 0, for a positive integrand. Over <c>[0, 2 pi]</c>, whose upper bound is a
    /// pole, the limit there took the sum apart and did not finish.
    /// https://github.com/asc-community/AngouriMath/issues/2868
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ASumOverRootsOfAHalfAngleTangentIntegralTest
    {
        /// <summary>Values from mpmath's quadrature.</summary>
        [Theory]
        [InlineData("sin(x/2)^2/(5/4 + sin(3x/2))", "-3pi", "5pi", "16.7551608191455639384674")]
        [InlineData("sin(x/2)^2/(5/4 + sin(3x/2))", "5pi", "-3pi", "-16.7551608191455639384674")]
        [InlineData("sin(x/2)^2/(5/4 + sin(3x/2))", "0", "8pi", "16.7551608191455639384674")]
        [InlineData("sin(x/2)^2/(5/4 + sin(3x/2))", "0", "2pi", "4.89623813232650157324187")]
        [InlineData("sin(x/2)^2/(5/4 + sin(3x/2))", "0", "pi", "2.44811906616325078662094")]
        [InlineData("cos(x/3)^2/(3/2 + cos(x - pi/2))", "0", "8pi", "9.74000319006807147390729")]
        // A pole of tan(x/6) at the bound 3 pi is not a break inside the range.
        [InlineData("cos(x/3)^2/(5/4 + sin(x - pi/2))", "3pi", "0", "-6.28318530717958647692529")]
        public void Issue2868_TheIntegralAcrossThePolesOfTheTangentIsItsValue(string integrand, string from, string to, string expected)
        {
            var integral = $"integral({integrand}, x, {from}, {to})".ToEntity().Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var value = integral.EvalNumerical();
            Assert.True((value - expected.ToEntity().EvalNumerical()).Abs() < 1e-12,
                $"{integrand} over [{from}, {to}] was {integral}, {value}, not {expected}");
        }

        /// <summary>Evaluated rather than simplified, which the report also found 0.</summary>
        [Fact]
        public void Issue2868_TheEvaluatedIntegralOverWholePeriodsIsNotZero()
        {
            var value = "integral(sin(x/2)^2/(5/4 + sin(3x/2)), x, 0, 8pi)".ToEntity().Evaled.EvalNumerical();
            Assert.True((value - "16.7551608191455639384674".ToEntity().EvalNumerical()).Abs() < 1e-12, $"was {value}");
        }
    }
}
