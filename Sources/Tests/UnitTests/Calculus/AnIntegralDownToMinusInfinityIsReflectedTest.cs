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
    /// An antiderivative's sum over roots was taken at <c>+oo</c> but not at <c>-oo</c>, so a rational integral down to
    /// <c>-oo</c> was left unevaluated where its mirror up to <c>+oo</c> was answered. It is that mirror: the integral
    /// of <c>f</c> over <c>(-oo, b]</c> is the integral of <c>f(-t)</c> over <c>[-b, +oo)</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2646
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnIntegralDownToMinusInfinityIsReflectedTest
    {
        /// <summary>Values from mpmath's quadrature at 30 digits.</summary>
        [Theory]
        [InlineData("1/(x^3 + 3x - 1)", "-oo", "-1", "-0.210069487870138069538043374088")]
        [InlineData("(x - 2)/(x^4 + 3x + 1)", "-oo", "-2", "-0.245750699454190650886057045255")]
        [InlineData("1/(x^3 + x + 1)", "-oo", "-1", "-0.455282857458523731560685952094")]
        [InlineData("1/(x^5 + x + 1)", "-oo", "-1", "-0.236966741788900650729018693228")]
        [InlineData("1/(x^4 + x + 1)", "-oo", "0", "1.84767065241331529668108960843")]
        [InlineData("1/(x^4 + x + 1)", "-oo", "+oo", "2.68354824425647647957447074409")]
        [InlineData("x^2/(x^4 + x + 1)", "-oo", "+oo", "2.49678114001004324638111179546")]
        public void TheIntegralIsItsValue(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12,
                $"{integrand} over [{from}, {to}] was {integral}, not {expected}");
        }

        /// <summary>A pole on the line leaves no finite value: the reflection does not jump over it.</summary>
        [Fact]
        public void APoleOnTheLineIsNotJumpedOver()
        {
            var integral = "1/(x^3 + x + 1)".ToEntity().Integrate("x", "-oo".ToEntity(), "+oo".ToEntity()).Simplify();
            Assert.False(integral.Evaled is Number.Complex { IsFinite: true }, $"over the line it was {integral}");
        }
    }
}
