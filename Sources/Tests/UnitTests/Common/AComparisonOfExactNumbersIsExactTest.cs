//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// A comparison of two evaluated numbers went through their hundred-digit decimals: <c>10^(-200) &lt; 2 * 10^(-200)</c>
    /// was <c>False</c>, both sides below the decimals' least exponent, and <c>1000! * 2 &lt; 1001!</c> was <c>False</c>,
    /// the two rounding to one decimal. Two rationals are ordered exactly; a decimal decides only where it separates the
    /// two sides; and a side flushed to 0 or saturated to an infinity decides nothing, so the comparison stays written.
    /// https://github.com/asc-community/AngouriMath/issues/2664
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class AComparisonOfExactNumbersIsExactTest
    {
        [Theory]
        [InlineData("10^(-200) < 2 * 10^(-200)", true)]
        [InlineData("10^(-300) > 0", true)]
        [InlineData("10^(-1490) <= 0", false)]
        [InlineData("10^(2360) > 10^(1175)", true)]
        [InlineData("-10^(400) > -10^(400) - 1", true)]
        [InlineData("1000! * 2 < 1001!", true)]
        [InlineData("10^(590) >= 10^(590) + 10^(440)", false)]
        [InlineData("10^(-1694) < 10^(-1694) * (1 + 10^(-150))", true)]
        [InlineData("pi > 3", true)]
        [InlineData("sqrt(2) < 3/2", true)]
        [InlineData("exp(-300) > exp(-400)", true)]
        [InlineData("10^(-20) = 2 * 10^(-20)", false)]
        // A side was flushed to 0 or saturated to +oo, so these stayed written, until the exponents
        // reached a hundred thousand. https://github.com/asc-community/AngouriMath/issues/2668
        [InlineData("exp(-1000.5) > exp(-3002.5)", true)]
        [InlineData("exp(6000) >= exp(6100)", false)]
        [InlineData("exp(-2000) = exp(-2000.5)", false)]
        // exp(-300002.5) is flushed to 0, and is read beside the other side, 2.2e-43430, as the numbers below it.
        // https://github.com/asc-community/AngouriMath/issues/2851
        [InlineData("exp(-100000.5) > exp(-300002.5)", true)]
        public void TheComparisonIsDecided(string comparison, bool expected)
            => Assert.Equal(Boolean.Create(expected), comparison.ToEntity().Evaled);

        /// <summary>Where the decimals cannot tell the sides apart, or made a side 0 or infinite, nothing is answered.</summary>
        [Theory]
        [InlineData("exp(600000) >= exp(610000)")]
        [InlineData("exp(-240000) = exp(-240000.5)")]
        [InlineData("sqrt(2) < sqrt(2) + 10^(-150)")]
        [InlineData("sqrt(5)^1000 = 5^500")]
        public void AnUndecidedComparisonStaysWritten(string comparison)
            => Assert.IsNotType<Boolean>(comparison.ToEntity().Evaled);
    }
}
