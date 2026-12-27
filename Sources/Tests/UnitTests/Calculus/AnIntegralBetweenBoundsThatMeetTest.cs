//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The integral of <c>t^t/t</c> from x to 2 x tends to ln(2) at 0 and not to the integral from 0 to 0. Where the integrand is
    /// bounded around the point the bounds meet at, the integral tends to 0.
    /// https://github.com/asc-community/AngouriMath/issues/3202
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnIntegralBetweenBoundsThatMeetTest
    {
        [Theory]
        [InlineData("limitright(integral(t^t/t, t, x, 2 x), x, 0)")]
        [InlineData("limitright(integral(cos(t)^cos(t)/t, t, x, 2 x), x, 0)")]
        [InlineData("limitright(integral(t^t, t, 0, x)/x, x, 0)")]
        [InlineData("limit(integral(e^sin(t), t, 0, x)/x, x, 0)")]
        [InlineData("limitright(integral(e^(1/t)*t^t, t, x, 2 x), x, 0)")]
        public void IsNotTheIntegralOverAPoint(string input)
        {
            Assert.Contains(input.ToEntity().InnerSimplified.Nodes, node => node is Entity.Limitf);
            Assert.NotEqual(MathS.NaN, input.ToEntity().Evaled);
            Assert.NotEqual(MathS.NaN, input.ToEntity().Simplify());
        }

        [Theory]
        [InlineData("limit(integral(cos(t)^cos(t), t, 0, x), x, 0)", "0")]
        [InlineData("limit(integral(cos(t)^cos(t), t, x, x^2), x, 1)", "0")]
        [InlineData("limit(integral(e^sin(t), t, a, x), x, a)", "0")]
        [InlineData("limitright(integral(sqrt(t)*e^sin(t), t, x^2, x), x, 0)", "0")]
        public void IsZeroOfABoundedIntegrand(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);

        [Theory]
        [InlineData("limitright(integral(t^t, t, x, 1), x, 0)", "integral(t^t, t, 0, 1)")]
        [InlineData("limit(integral(e^sin(t), t, 0, x), x, 1)", "integral(e^sin(t), t, 0, 1)")]
        [InlineData("limit(integral(t^t, t, x, x + 1), x, 1)", "integral(t^t, t, 1, 2)")]
        [InlineData("limitright(integral(1/t, t, x, 2 x), x, 0)", "ln(2)")]
        public void IsStillTheIntegralBetweenTheLimitsOfItsBounds(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);
    }
}
