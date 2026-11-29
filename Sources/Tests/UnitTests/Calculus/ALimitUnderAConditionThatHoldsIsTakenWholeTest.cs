//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The antiderivative of <c>ln(1 + 2x)/(1 + x)^2</c> carries the condition <c>2x + 1 != 0</c>, and the limit of an
    /// expression under a condition was not asked of the expression: at <c>+oo</c> it was left unevaluated, where it is
    /// <c>2 ln(2)</c>, so the integral over <c>[0, +oo)</c> was too. Where the condition holds near the point, the limit
    /// is the expression's; where it does not, nothing is claimed.
    /// https://github.com/asc-community/AngouriMath/issues/2652
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitUnderAConditionThatHoldsIsTakenWholeTest
    {
        /// <summary>Values from mpmath's quadrature at 30 digits.</summary>
        [Theory]
        [InlineData("ln(1 + 2x)/(1 + x)^2", "1.38629436111989061883446424292")]
        [InlineData("ln(1 + 3x)/(1 + x)^2", "1.64791843300216453709286785538")]
        public void TheIntegralUpToInfinityIsAnswered(string integrand, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", 0, "+oo".ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{integrand} was {integral}");
        }

        [Theory]
        [InlineData("(ln(1 + 2x) (2 - 1/(1 + x)) - 2 ln(x + 1) provided not 2x + 1 = 0)", "+oo", ApproachFrom.BothSides, "2 ln(2)")]
        [InlineData("(sin(x)/x provided not x = 0)", "0", ApproachFrom.BothSides, "1")]
        [InlineData("(1 provided x > 0)", "0", ApproachFrom.Right, "1")]
        public void TheLimitIsTheExpressions(string expression, string to, ApproachFrom side, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, expression.ToEntity().Limit("x", to.ToEntity(), side).Evaled);

        /// <summary>Where the condition fails on a side, that side's limit is not answered from the expression.</summary>
        [Theory]
        [InlineData("(1 provided x > 0)", ApproachFrom.Left)]
        [InlineData("(1 provided x > 0)", ApproachFrom.BothSides)]
        public void AConditionThatFailsAnswersNothing(string expression, ApproachFrom side)
            => Assert.Contains(expression.ToEntity().Limit("x", 0, side).Nodes, node => node is Limitf);
    }
}
