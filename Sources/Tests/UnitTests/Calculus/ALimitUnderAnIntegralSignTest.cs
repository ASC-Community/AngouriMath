//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The limit of a definite integral in a parameter is the integral of the limit where the integrand is continuous at the
    /// destination over the whole range, and is not taken to be otherwise.
    /// https://github.com/asc-community/AngouriMath/issues/3113
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitUnderAnIntegralSignTest
    {
        // Each was 0. The values are e^x / x, x / ln(x) and 1.
        [Theory]
        [InlineData("integral(e^(x * t), t, 0, 1)", "+oo", ApproachFrom.BothSides, "+oo")]
        [InlineData("integral(x^t, t, 0, 1)", "+oo", ApproachFrom.BothSides, "+oo")]
        [InlineData("integral(1 / (1 + e^(x * t)), t, -1, 1)", "+oo", ApproachFrom.BothSides, "1")]
        // Continuous there over the whole range.
        [InlineData("integral(cos(x * t^3), t, 0, 1)", "0", ApproachFrom.BothSides, "1")]
        [InlineData("integral(x * cos(t^3) / (t^2 + x^2), t, 1, 2)", "0", ApproachFrom.Right, "0")]
        [InlineData("integral(sin(a * t^3 + x), t, 0, 1)", "0", ApproachFrom.BothSides, "integral(sin(a * t^3), t, 0, 1)")]
        [InlineData("integral(x * cos(t^3) / (t^2 + x^2), t, 0, 1)", "+oo", ApproachFrom.BothSides, "0")]
        [InlineData("integral(x^2 / (x^2 + sin(t)^2), t, 0, 1)", "+oo", ApproachFrom.BothSides, "1")]
        [InlineData("integral(e^(-t^3 / x^2), t, -1, 1)", "+oo", ApproachFrom.BothSides, "2")]
        [InlineData("integral(sin(t^3), t, 0, x)", "1", ApproachFrom.BothSides, "integral(sin(t^3), t, 0, 1)")]
        public void IsTheIntegralOfTheLimitWhereItIsContinuous(string input, string destination, ApproachFrom side, string expected)
            => Assert.Equal(MathS.FromString(expected).InnerSimplified, MathS.FromString(input).Limit("x", destination, side).InnerSimplified);

        // pi/2 for the first four, at 1.5706 by quadrature for x = 10^5 or 10^(-5), and +oo for the fifth; each was 0.
        [Theory]
        [InlineData("integral(arctan(x * sin(t)), t, 0, 1)", "+oo", ApproachFrom.BothSides)]
        [InlineData("integral(x * cos(t^3) / (t^2 + x^2), t, 0, 1)", "0", ApproachFrom.Right)]
        [InlineData("integral(x * cos(t^3) * (t^2 + x^2)^(-1), t, 0, 1)", "0", ApproachFrom.Right)]
        [InlineData("integral(arctan(sin(t) / x), t, 0, 1)", "0", ApproachFrom.Right)]
        [InlineData("integral(e^(x * sin(t)), t, 0, 1)", "+oo", ApproachFrom.BothSides)]
        // 2 - pi/2: the integrand tends to 0 where cos(t) > 0 and to 1 where it is negative.
        [InlineData("integral(1 / (1 + e^(x * cos(t))), t, 1, 2)", "+oo", ApproachFrom.BothSides)]
        public void IsLeftUnevaluatedWhereItIsNot(string input, string destination, ApproachFrom side)
            => Assert.IsType<Limitf>(MathS.FromString(input).Limit("x", destination, side));
    }
}
