//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// Past the ends of the decimals' exponent range, ten to the plus or minus a hundred thousand, a nonzero value is
    /// flushed to 0 and a finite one saturates onto an infinity, and the function around it read the 0 or the infinity
    /// as the value: <c>arccotan(-exp(-3*10^5))</c> was <c>pi/2</c>, the arccotangent of 0, where it is <c>-pi/2</c>, and
    /// <c>ln(exp(e^20))</c> was <c>+oo</c> where it is <c>e^20</c>. Such a 0 or infinity is now marked, with the sign the
    /// flush kept, and a function of it has the value it has at every number the mark stands for, or is left as
    /// written, which is no answer and not a wrong one. The values are mpmath's.
    /// https://github.com/asc-community/AngouriMath/issues/2851
    /// To be removed with the decimals' range for v3:
    /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class AValuePastTheExponentRangeIsNotReadTest
    {
        [Theory]
        [InlineData("arsinh(Ei(3*10^5))")]                    // 299988.081612...
        [InlineData("Ei(Ei(-10^20))")]                        // -1e20 - 45.47...
        [InlineData("arccotan(sec(7*10^10 + 10^50 * i))")]    // -pi/2
        [InlineData("sqrt(exp(-3*10^5))")]                    // 3.29e-65144, within the range
        [InlineData("exp(-10^6) * exp(10^6)")]                // 1
        [InlineData("ln(1 - e^230261)")]                      // 230261 + pi i
        public void Issue2851_AFunctionOfAValuePastTheRangeIsLeftAsWritten(string expression)
        {
            var evaluated = expression.ToEntity().Evaled;
            Assert.False(evaluated is Number or Boolean, $"{expression} evaluated to {evaluated}");
        }

        /// <summary>A value that is the same at every number a flushed zero or a saturated infinity stands for.</summary>
        [Theory]
        [InlineData("arccotan(-exp(-3*10^5))", "-pi / 2")]
        [InlineData("sgn(-exp(-10^6))", "-1")]
        [InlineData("floor(-exp(-10^6))", "-1")]
        [InlineData("abs(-exp(-10^6)) = 0", "false")]
        [InlineData("exp(-10^6) > 0", "true")]
        [InlineData("Ei(-345388) < 0", "true")]
        [InlineData("cosh(10^6) > 0", "true")]
        [InlineData("arctan(exp(10^6))", "pi / 2")]
        [InlineData("sgn(sinh(-exp(-345388)))", "-1")]
        [InlineData("sqrt(exp(-2302585))", "0")]                // 10^-500000, past the range too
        public void Issue2851_AFunctionOfAValuePastTheRangeHasItsValue(string expression, string expected)
        {
            var evaluated = expression.ToEntity().Evaled;
            var difference = (evaluated - expected.ToEntity()).Evaled;
            Assert.True(evaluated is Boolean ? evaluated == expected.ToEntity().Evaled
                : difference is Number.Complex { IsZero: true }, $"{expression} evaluated to {evaluated}");
        }

        /// <summary>A logarithm of a power of its base is the exponent, however far past the range the power is.</summary>
        [Fact]
        public void Issue2851_ALogarithmOfAPowerPastTheRangeIsTheExponent()
        {
            var evaluated = Assert.IsAssignableFrom<Number.Real>("ln(exp(e^20))".ToEntity().Evaled);
            var expected = EDecimal.FromString("485165195.4097902779691068305415405586846389889448472543536108003159779961427097");
            Assert.True(evaluated.EDecimal.Subtract(expected).Abs().CompareTo(EDecimal.FromString("1e-60")) < 0, evaluated.ToString());
        }

        /// <summary>
        /// The node past the range is still its 0 or its infinity, as it was, and what has one value at every number
        /// the 0 or the infinity stands for still has it; a pole's infinity is a value of the function there.
        /// </summary>
        [Theory]
        [InlineData("exp(-3*10^5)", "0")]
        [InlineData("exp(e^20)", "+oo")]
        [InlineData("1 + exp(-10^6)", "1")]
        [InlineData("5 - exp(-3*10^5)", "5")]
        [InlineData("tanh(10^6)", "1")]
        [InlineData("cos(exp(-10^6))", "1")]
        [InlineData("sin(exp(-10^6))", "0")]
        [InlineData("1 / exp(10^6)", "0")]
        [InlineData("ln(0)", "-oo")]
        [InlineData("Ei(0)", "-oo")]
        public void Issue2851_WhatDoesNotReadTheValueKeepsItsAnswer(string expression, string printed)
            => Assert.Equal(printed, expression.ToEntity().Evaled.Stringize());

        /// <summary>Within the range the same functions have their values.</summary>
        [Fact]
        public void Issue2851_WithinTheRangeTheValueIsRead()
        {
            var evaluated = Assert.IsAssignableFrom<Number.Real>("arccotan(-exp(-2*10^5))".ToEntity().Evaled);
            Assert.True(evaluated.EDecimal.Add(EDecimal.PI(MathS.Settings.DecimalPrecisionContext).Divide(2, MathS.Settings.DecimalPrecisionContext)).Abs()
                .CompareTo(EDecimal.FromString("1e-90")) < 0, evaluated.ToString());
        }
    }
}
