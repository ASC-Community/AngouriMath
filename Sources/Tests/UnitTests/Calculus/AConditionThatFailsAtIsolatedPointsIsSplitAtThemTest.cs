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
    /// <c>(x^3 - x)/(x^2 - 1)</c> simplifies to <c>x provided not x^2 - 1 = 0</c>, and the split of a definite integral at
    /// a condition's boundaries read only a comparison of the variable with a number, so the integral over
    /// <c>[-2, 2]</c> was left unevaluated where it is 0. An equation's solutions are its boundaries. They are kept as
    /// written, as are a comparison's, so that a piece ends at <c>sqrt(2)</c> and not at a decimal of it.
    /// https://github.com/asc-community/AngouriMath/issues/2654
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AConditionThatFailsAtIsolatedPointsIsSplitAtThemTest
    {
        [Theory]
        [InlineData("(x^3 - x)/(x^2 - 1)", "-2", "2", "0")]
        [InlineData("(x^3 - x)/(x^2 - 1)", "0", "3", "9/2")]
        [InlineData("(x^4 - 1)/(x^2 - 1)", "-2", "2", "28/3")]
        [InlineData("sin(x) cos(x)^0", "0", "pi", "2")]
        [InlineData("sin(x)^4 cos(x)^0", "0", "pi", "3/8 pi")]
        [InlineData("piecewise(x provided x < sqrt(2), 1)", "0", "2", "3 - sqrt(2)")]
        // Over an infinite range as well.
        [InlineData("(x^3 - x)/(x^2 - 1) e^(-x^2)", "0", "+oo", "1/2")]
        [InlineData("(x^2 + x)/(x + 1) e^(-x)", "0", "+oo", "1")]
        public void TheIntegralIsExact(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            // Exact: no decimal stands in for a point the range was split at.
            Assert.DoesNotContain(integral.Nodes, node => node is Number.Real and not Number.Rational);
            Assert.Equal(Number.Integer.Zero, (integral - expected.ToEntity()).Simplify());
        }

        /// <summary>Over an infinite range, checked against mpmath's quadrature at 30 digits.</summary>
        [Fact]
        public void DownToMinusInfinity()
        {
            var integral = "(-x - 1)/(x^3 + 3x^2 + x - 1)".ToEntity().Integrate("x", "-oo".ToEntity(), -3).Simplify();
            Assert.True((integral - "-0.623225240140230513394020080251".ToEntity()).EvalNumerical().Abs() < 1e-12, $"was {integral}");
        }

        /// <summary>A condition that fails on an interval leaves no value there.</summary>
        [Fact]
        public void AConditionThatFailsOnAnIntervalAnswersNothing()
            => Assert.Contains("(x provided x > 1/2)".ToEntity().Integrate("x", 0, 1).Simplify().Nodes, node => node is Integralf);
    }
}
