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
    /// The antiderivative of <c>(x + 2)/(x^4 - 2x^3 - 2x + 3)</c> is <c>-3/4 ln(x - 1)</c> plus a sum over the roots of a
    /// cubic that grows like <c>3/4 ln(x)</c> at <c>+oo</c>. The two cancel only together, and a sum over roots was
    /// taken at <c>+oo</c> only when it vanished alone, so the integral over <c>[3, +oo)</c> was left unevaluated.
    /// https://github.com/asc-community/AngouriMath/issues/2636
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ASumOverRootsCancelsWithALogarithmBesideItTest
    {
        /// <summary>Values from mpmath's quadrature at 30 digits.</summary>
        [Theory]
        [InlineData("(x + 2)/(x^4 - 2x^3 - 2x + 3)", "3", "0.169292631535099354480362331081")]
        [InlineData("(2x + 1)/(x^4 + 2x^3 + x^2 - x - 1)", "1", "0.641214919954003672766224690615")]
        [InlineData("(2x^2 + 2x - 2)/(x^4 + 2x^3 - 3x^2 - x - 3)", "2", "0.993381234988709602364110923287")]
        [InlineData("(x^2 + x - 1)/(x^5 - 2x^4 + x^3 - 2x^2 + x + 1)", "2", "0.558021773663943264758932892579")]
        public void TheIntegralUpToInfinityIsItsValue(string integrand, string from, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), "+oo".ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} over [{from}, +oo) was {integral}, not {expected}");
        }

        /// <summary>Where the growths do not cancel the integral diverges, and is +oo.</summary>
        [Fact]
        public void ADivergentOneIsInfinite()
            => Assert.Equal(Number.Real.PositiveInfinity,
                "(x^3 + 2)/(x^4 - 2x^3 - 2x + 3)".ToEntity().Integrate("x", 3, "+oo".ToEntity()).Simplify().Evaled);
    }
}
