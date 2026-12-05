//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// (1 + u)^(1/u) tends to e with an error of order u, and where that error is multiplied by something that grows the
    /// limit is not the one of e put in its place: (1 + 1/x)^(x^2) / e^x at +oo is e^(-1/2), since x^2 ln(1 + 1/x) - x
    /// tends to -1/2, and it was 1. Values by mpmath at 80 digits.
    /// https://github.com/asc-community/AngouriMath/issues/2706
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class TheCorrectionToTheSecondRemarkableLimitTest
    {
        private static void LimitIs(string input, Entity destination, ApproachFrom side, string expected)
            => Assert.Equal(MathS.FromString(expected).Simplify(),
                MathS.FromString(input).Limit("x", destination, side).Simplify());

        // Gruntz's algorithm took a constant it had not carried the series far enough to see for 0: the exponent
        // x^2 ln(1 + 1/x) - x came back known only to w^0 once its w^(-1) terms cancelled, and its exponential was 1.
        [Theory]
        [InlineData("(1 + 1/x)^(x^2)/exp(x)", "e^(-1/2)")]
        [InlineData("exp(x^2*ln(1 + 1/x) - x)", "e^(-1/2)")]
        [InlineData("(1 + 2/x)^(x^2)/exp(2*x)", "e^(-2)")]
        [InlineData("(1 - 1/x)^(x^2)*exp(x)", "e^(-1/2)")]
        [InlineData("(x/(x + 1))^(x^2)*exp(x)", "e^(1/2)")]
        [InlineData("(1 + 1/x + 1/x^2)^(x^2)/exp(x)", "e^(1/2)")]
        [InlineData("(1 + 1/x)^(x^2)*(1 - 1/x)^(x^2)", "e^(-1)")]
        [InlineData("cos(1/x)^(x^4)*exp(x^2/2)", "e^(-1/12)")]
        public void Issue2706_AtInfinity(string input, string expected)
        {
            LimitIs(input, Entity.Number.Real.PositiveInfinity, ApproachFrom.BothSides, expected);
            if (input != "cos(1/x)^(x^4)*exp(x^2/2)")
                LimitIs(input, Entity.Number.Real.NegativeInfinity, ApproachFrom.BothSides, expected);
        }

        // The second remarkable limit wrote e for (1 + 1/x)^x inside a product, whose other factor grows: the error of
        // that is -e/(2x), and (e - (1 + 1/x)^x) x was 0.
        [Theory]
        [InlineData("(e - (1 + 1/x)^x)*x", "e/2")]
        [InlineData("x*((1 + 1/x)^x - e)", "-e/2")]
        [InlineData("x^2*((1 + 1/x)^x - e + e/(2*x))", "11/24*e")]
        [InlineData("x*ln((1 + 1/x)^x/e)", "-1/2")]
        [InlineData("(1 + 1/x)^(x^2)*exp(-x) + 1", "e^(-1/2) + 1")]
        public void Issue2706_AProductWithAGrowingFactor(string input, string expected)
            => LimitIs(input, Entity.Number.Real.PositiveInfinity, ApproachFrom.BothSides, expected);

        [Theory]
        [InlineData("((1 + x)^(1/x) - e)/x", "-e/2")]
        [InlineData("(e - (1 + x)^(1/x))/ln(1 + x)", "e/2")]
        [InlineData("(1 + x)^(1/x^2)/exp(1/x)", "e^(-1/2)")]
        [InlineData("(1 + x + x^2)^(1/x^2)/exp(1/x)", "e^(1/2)")]
        [InlineData("(1 + x)^(1/x^2)*(1 - x)^(1/x^2)", "e^(-1)")]
        [InlineData("((1 + x)^(1/x)/e)^(1/x)", "e^(-1/2)")]
        public void Issue2706_AtZero(string input, string expected)
        {
            LimitIs(input, 0, ApproachFrom.BothSides, expected);
            LimitIs(input, 0, ApproachFrom.Left, expected);
            LimitIs(input, 0, ApproachFrom.Right, expected);
        }

        // ln(1 + x)/x^3 - 1/x^2 + 1/(2x) tends to 1/3 from either side.
        [Fact]
        public void Issue2706_AThirdOrderCorrection()
            => LimitIs("(1 + x)^(1/x^3)/exp(1/x^2 - 1/(2*x))", 0, ApproachFrom.Right, "e^(1/3)");

        // The floor of a power tending to e, which is not real to the evaluation at 10^6: (1 + 1/x)^x there is a
        // rational power too large to take. It was read as e^(x (1/x)) inside the floor, and left unevaluated once not.
        [Theory]
        [InlineData("floor((1 + 1/x)^x)", "2")]
        [InlineData("floor(2*(1 + 1/x)^x)", "5")]
        [InlineData("ceil((1 - 1/x)^x)", "1")]
        public void Issue2706_AStepOfAPowerTendingToE(string input, string expected)
            => LimitIs(input, Entity.Number.Real.PositiveInfinity, ApproachFrom.BothSides, expected);

        // ln(x^2) / ln(cos(x)), whose divisor is -x^2/2 + O(x^4): the series of its reciprocal is carried past the
        // term the leading one leaves. It was left unevaluated.
        [Fact]
        public void Issue2706_ALogarithmOverALogarithmOfAFunctionTendingToOne()
            => LimitIs("1 / log(x^2, cos(x))", 0, ApproachFrom.BothSides, "+oo");

        // e^(-x) (1 + x)^(1/x) - 1 is -3x/2 + O(x^2), so over x^2 it has no limit from both sides.
        [Fact]
        public void Issue2706_AFirstOrderTermOverASquareHasNoLimit()
            => Assert.Equal(MathS.NaN, MathS.FromString("((1 + x)^(1/x)*(1 - x)^(1/x) - 1)/x^2").Limit("x", 0));
    }
}
