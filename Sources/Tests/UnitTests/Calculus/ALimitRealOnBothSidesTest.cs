//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// Under the complex codomain two agreeing one-sided limits were not taken for the two-sided one, since <c>x^x</c> has a
    /// limit from the left only through its complex values. <c>(x^2)^x</c> is real on both sides of 0 and tends to 1 from
    /// each, and its two-sided limit was NaN, the claim that there is none. No issue was filed; found by work/limitcheck at
    /// seed 11.
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitRealOnBothSidesTest
    {
        [Theory]
        [InlineData("(x^2)^x", "1")]
        [InlineData("(x*x)^(x - 1)", "+oo")]
        [InlineData("(x^4)^(x - 1)", "+oo")]
        public void IsWhereItsSidesAgree(string expression, string limit)
            => Assert.Equal(limit.ToEntity().Evaled, expression.ToEntity().Limit("x", 0).Evaled);

        // Negative on the left, where the values are complex and still tend to 1, as they do on the right.
        // https://github.com/asc-community/AngouriMath/issues/2804
        [Theory]
        [InlineData("x^x")]
        [InlineData("(x/pi)^x")]
        public void IsWhereOneSideIsComplexAndTheSidesAgree(string expression)
            => Assert.Equal(MathS.FromString("1"), expression.ToEntity().Limit("x", 0).Evaled);

        /// <summary>
        /// A two-sided limit is the two one-sided ones agreeing, and that holds where the function is not real on a side:
        /// <c>x Ci(x)</c> at 0 is 0 from the left, where Ci(x) is Ci(|x|) + i pi, and from the right, and was NaN. So are
        /// <c>x ln(x)</c> and <c>x^x</c>, whose left sides are not real either. mpmath: x Ci(x) is 4.5e-19 - 3.1e-20i at
        /// -1e-20 and -4.5e-19 at 1e-20. https://github.com/asc-community/AngouriMath/issues/2804
        /// </summary>
        [Theory]
        [InlineData("x * Ci(x)", "0")]
        [InlineData("x * Chi(x)", "0")]
        [InlineData("sin(x) * Ci(sin(x))", "0")]
        [InlineData("(x + i x) * ln(x + i x)", "0")]
        [InlineData("x * ln(x)", "0")]
        [InlineData("(-x)^x", "1")]
        public void Issue2804_ATwoSidedLimitIsWhatBothSidesAgreeOn(string expression, string expected)
        {
            var limit = expression.ToEntity().Limit("x", 0);
            Assert.True((limit - expected.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{expression} at 0 is {limit}");
        }

        // Sides that differ still have no limit, and an infinity agreed on where the function is not real is a direction
        // and is not promoted: x^(x - 1) / x is +oo from each side, as 1e40 - 3.1e20i at -1e-20.
        [Theory]
        [InlineData("x^(x - 1) / x")]
        [InlineData("exp(1/x) * x^x")]
        public void Issue2804_NotWhereTheSidesDifferOrAnInfinityIsADirection(string expression)
            => Assert.Equal(MathS.NaN, expression.ToEntity().Limit("x", 0).Evaled);
    }
}
