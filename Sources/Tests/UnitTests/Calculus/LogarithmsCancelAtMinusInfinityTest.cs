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
    /// At <c>-oo</c> a factor such as <c>x + 1</c> is negative, and its logarithm in the antiderivative is taken as
    /// <c>ln|x + 1|</c>. The logarithms' divergent parts were cancelled only for polynomials, not for their moduli, so
    /// <c>1/(x^5 + 1)</c> over <c>(-oo, -2]</c> was left unevaluated, while over <c>[2, +oo)</c> it was answered.
    /// https://github.com/asc-community/AngouriMath/issues/2633
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class LogarithmsCancelAtMinusInfinityTest
    {
        /// <summary>Values from mpmath's quadrature at 50 digits.</summary>
        [Theory]
        [InlineData("1/(x^5 + 1)", "-oo", "-2", "-0.0158464764791928627633934699598")]
        [InlineData("1/(x^3 + 1)", "-oo", "-2", "-0.131787532408771838087216376644")]
        [InlineData("x/(x^5 + 1)", "-oo", "-2", "0.0421645551880158608736332906964")]
        public void TheIntegralDownToMinusInfinityIsAnswered(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} over [{from}, {to}] was {integral}, not {expected}");
        }
    }
}
