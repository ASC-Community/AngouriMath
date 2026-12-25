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
    /// 0 times an infinity has no value, and 0 times a finite number past the decimals' range is 0. The two are told
    /// apart by moving the arguments a little: a pole is finite there. Where the logarithm's base <c>e</c> was in its
    /// antilogarithm as well, the antilogarithm was not moved, and <c>ln(e^ln(0))</c> was taken for such a finite number.
    /// https://github.com/asc-community/AngouriMath/issues/3213
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class ZeroTimesALogarithmOfZeroTest
    {
        [Theory]
        [InlineData("ln(e^ln(0))")]
        [InlineData("ln(1/ln(0))")]
        [InlineData("ln(0^(ln(e)/3))")]
        [InlineData("ln(0^ln(5))")]                 // no infinity below it
        [InlineData("ln(2^ln(0))")]
        [InlineData("ln(sin(e^ln(0)))")]
        [InlineData("ln(erfc(-ln(0)))")]
        [InlineData("ln(ln(1 + e^ln(0)))")]
        public void Issue3213_ZeroTimesAnInfinityHasNoValue(string infinity)
        {
            Assert.Equal(Number.Real.NegativeInfinity, infinity.ToEntity().Evaled);
            Assert.Equal(MathS.NaN, ("0 * " + infinity).ToEntity().Evaled);
        }

        [Theory]
        [InlineData("x * ln(e^ln(x))")]
        [InlineData("x * ln(1/ln(x))")]
        [InlineData("x * ln(x^ln(5))")]
        public void Issue3213_SubstitutedAsWell(string expression)
            => Assert.Equal(MathS.NaN, expression.ToEntity().Substitute("x", 0).Evaled);

        /// <summary>Infinities that were read as such before too.</summary>
        [Theory]
        [InlineData("0 * ln(0)")]
        [InlineData("0 * ln(0^(1/3))")]
        [InlineData("0 * log(2, e^ln(0))")]
        [InlineData("0 * e^(-ln(0))")]
        [InlineData("0 * abs(ln(0))")]
        [InlineData("0 * artanh(1)")]
        [InlineData("0 * ln(1/(+oo))")]
        public void AnInfinityBefore(string expression)
            => Assert.Equal(MathS.NaN, expression.ToEntity().Evaled);

        /// <summary>A finite number that is only past the range, times 0, is 0, and is read as before otherwise.</summary>
        [Theory]
        [InlineData("0 * e^e^27", "0")]
        [InlineData("0 * e^e^20", "0")]
        [InlineData("0 * sinh(e^20)", "0")]
        [InlineData("0 * 10^(10^12)", "0")]
        [InlineData("0 * (e^e^20)^ln(5)", "0")]
        [InlineData("0 * 1/e^(-e^20)", "0")]
        [InlineData("0 * ln(e^(-e^20))", "0")]
        [InlineData("0 * ln(e^e^20)", "0")]
        [InlineData("ln(e^e^20)", "e^20")]
        public void AFiniteNumberPastTheRangeIsStillOne(string expression, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, expression.ToEntity().Evaled);
    }
}
