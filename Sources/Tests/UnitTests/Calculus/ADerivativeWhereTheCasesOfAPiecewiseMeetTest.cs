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
    /// Where one case of a piecewise gives way to another it has a derivative only if the two meet in value and in slope.
    /// The derivative was the piecewise of the cases' derivatives there too.
    /// https://github.com/asc-community/AngouriMath/issues/3165
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ADerivativeWhereTheCasesOfAPiecewiseMeetTest
    {
        [Theory]
        [InlineData("piecewise(x provided x > 0, x^2 provided true)", "0")]
        [InlineData("piecewise(x provided x >= 0, x^2 provided true)", "0")]
        [InlineData("piecewise(5 provided x = 1, x^2 provided true)", "1")]
        [InlineData("piecewise(1 provided x > 0, 0 provided true)", "0")]
        [InlineData("piecewise(x provided x > 0, -x provided true)", "0")]
        [InlineData("piecewise(x^2 provided x > 1, 0 provided true)", "1")]
        [InlineData("piecewise(x provided x in [0; 1], x^2 provided true)", "1")]
        [InlineData("piecewise(2 provided x in {3, 4}, x provided true)", "4")]
        [InlineData("piecewise(1 provided x in ZZ, 0 provided true)", "7")]
        [InlineData("piecewise(x provided x^2 > 4, 4 x provided true)", "-2")]
        [InlineData("piecewise(x provided 1/x > 0, 0 provided true)", "0")]
        [InlineData("piecewise(sin(x) provided sin(x) > 0, 0 provided true)", "0")]
        [InlineData("piecewise(x sin(1/x) provided not x = 0, 0 provided true)", "0")]
        [InlineData("piecewise(2 provided x = 0, sin(x)/x provided true)", "0")]
        [InlineData("piecewise(x provided x > pi, pi provided true)", "pi")]
        public void HasNoDerivativeWhereTheyDoNot(string piecewise, string at)
        {
            Assert.Equal(MathS.NaN, piecewise.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled);
            Assert.Equal(MathS.NaN, $"derivative({piecewise}, x)".ToEntity().Simplify().Substitute("x", at.ToEntity()).Evaled);
        }

        [Theory]
        [InlineData("piecewise(x^2 provided x > 0, -x^2 provided true)", "0", "0")]
        [InlineData("piecewise(x^2 provided x > 1, 2 x - 1 provided true)", "1", "2")]
        [InlineData("piecewise(ln(x) provided x > 1, x - 1 provided true)", "1", "1")]
        [InlineData("piecewise(x^2 sin(1/x) provided not x = 0, 0 provided true)", "0", "0")]
        [InlineData("piecewise(sin(x)/x provided not x = 0, 1 provided true)", "0", "0")]
        [InlineData("piecewise(sin(x) provided x < pi/2, 1 provided true)", "pi/2", "0")]
        [InlineData("piecewise(sin(x)^2 provided sin(x) > 0, 0 provided true)", "0", "0")]
        [InlineData("piecewise(x (x - 1) provided x > 0, x^2 provided 1/x > 0, -x provided true)", "0", "-1")]
        // A case that holds at the point alone does not say the slope there, which was 0.
        [InlineData("piecewise(1 provided x = 1, x^2 provided true)", "1", "2")]
        [InlineData("piecewise((e^x - 1)/x provided not x = 0, 1 provided true)", "0", "1/2")]
        // Off the points where the cases meet, and at the edge of the domain.
        [InlineData("piecewise(x provided x > 0, x^2 provided true)", "1", "1")]
        [InlineData("piecewise(x provided x > 0, x^2 provided true)", "-1", "-2")]
        [InlineData("piecewise(1 provided x > 0, 0 provided true)", "-1", "0")]
        [InlineData("piecewise(x^2 provided x >= 1)", "1", "2")]
        public void HasTheDerivativeWhereTheyDo(string piecewise, string at, string derivative)
        {
            Assert.Equal(derivative.ToEntity().Evaled, piecewise.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled);
            Assert.Equal(derivative.ToEntity().Evaled, $"derivative({piecewise}, x)".ToEntity().Simplify().Substitute("x", at.ToEntity()).Evaled);
        }

        // Where the cases meet everywhere, or are not chosen by the variable, the answer is no longer than it was.
        [Theory]
        [InlineData("piecewise(x^2 provided x > 0, -x^2 provided true)", "piecewise(2 x provided x > 0, -2 x provided true)")]
        [InlineData("piecewise(x^2 provided x > a, 2 a x - a^2 provided true)", "piecewise(2 x provided x > a, 2 a provided true)")]
        [InlineData("piecewise(x provided a > 0, x^2 provided true)", "piecewise(1 provided a > 0, 2 x provided true)")]
        [InlineData("piecewise(x provided x > 0, x^2 provided x < 0)", "piecewise(1 provided x > 0, 2 x provided x < 0)")]
        public void AnAnswerThatHoldsAsItIsIsKept(string piecewise, string derivative)
            => Assert.Equal(derivative.ToEntity().Simplify(), piecewise.ToEntity().Differentiate("x").Simplify());

        // Every point is a limit of rational ones and of others, so no case holds around any.
        [Fact]
        public void APredicateThatIsNotReadLeavesTheDerivativeUnevaluated()
        {
            var derivative = "piecewise(1 provided x in QQ, 0 provided true)".ToEntity().Differentiate("x");
            Assert.IsType<Derivativef>(derivative);
            Assert.IsType<Derivativef>(derivative.Simplify());
        }
    }
}
