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
    /// A value past the decimals' exponent range evaluates to <c>+oo</c> or flushes to 0, and <c>Simplify</c> took those
    /// for the exact values of the nodes: <c>exp(400000) * exp(-399999)</c> was 0 and <c>e^400000 / e^399999</c> was
    /// <c>NaN</c>, where both are <c>e</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2753
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class ValuesPastTheExponentRangeStayExactTest
    {
        [Theory]
        [InlineData("exp(400000) * exp(-399999)", "e")]
        [InlineData("e^400000 / e^399999", "e")]
        [InlineData("exp(10^6) / exp(10^6 - 1)", "e")]
        [InlineData("exp(-250000) / exp(-250001)", "e")]
        [InlineData("e^400000 / e^400000", "1")]
        [InlineData("gamma(300000.5) / gamma(299999.5)", "599999/2")]
        [InlineData("gamma(600001/2) / gamma(600007/2)", "8/216003240013800015")]
        [InlineData("(-1/2)! / (-3/2)!", "-1/2")]
        public void TheQuotientIsItsExactValue(string expression, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified, expression.ToEntity().Simplify());

        /// <summary>
        /// Neither 0, nor an infinity, nor <c>NaN</c>, nor any number: each is a finite nonzero value that no exact number
        /// short of the expression itself writes.
        /// </summary>
        [Theory]
        [InlineData("exp(-400000)")]
        [InlineData("exp(-400000) + 1")]
        [InlineData("exp(-400000) * x")]
        [InlineData("1 / (e^400000 + 1)")]
        [InlineData("exp(-250000) * 10^100000")]
        [InlineData("sinh(400000) / cosh(400000)")]
        [InlineData("sin(e^400000)")]
        [InlineData("sin(e^(-400000))")]
        [InlineData("cos(e^(-400000))")]
        [InlineData("tan(e^(-400000))")]
        [InlineData("csc(e^(-400000))")]
        [InlineData("arcsin(e^(-400000))")]
        [InlineData("abs(e^400000)")]
        [InlineData("abs(e^(-400000))")]
        [InlineData("floor(e^400000)")]
        [InlineData("gamma(e^400000)")]
        public void TheValueIsNotTakenFromTheDecimals(string expression)
        {
            var simplified = expression.ToEntity().Simplify();
            Assert.False(simplified is Number, $"{expression} simplified to the number {simplified}");
            Assert.False(simplified.IsNaN, $"{expression} simplified to NaN");
        }

        /// <summary>A flushed side is not 0, and two saturated sides are not equal.</summary>
        [Theory]
        [InlineData("e^(-400000) = 0")]
        [InlineData("e^400000 = e^400001")]
        public void AnEqualityIsNotDecidedTrueByTheDecimals(string expression)
            => Assert.NotEqual(Boolean.True, expression.ToEntity().Simplify());

        /// <summary>The sign of such a value is still the sign its parts decide.</summary>
        [Theory]
        [InlineData("sgn(e^400000)", 1)]
        [InlineData("sgn(e^(-400000))", 1)]
        [InlineData("sgn(-e^400000)", -1)]
        [InlineData("sgn(-1 / e^400000)", -1)]
        public void TheSignIsKept(string expression, int sign)
            => Assert.Equal(Number.Integer.Create(sign), expression.ToEntity().Simplify());

        /// <summary>
        /// The whole numbers around such a value are read from its sign and a bound its parts prove, never from the
        /// decimal it flushed to: <c>e^(-400000)</c> is in (0, 1), and its floor is 0 and its ceiling 1.
        /// </summary>
        [Theory]
        [InlineData("floor(e^(-400000))", "0")]
        [InlineData("floor(1 / e^400000)", "0")]
        [InlineData("floor(-e^(-400000))", "-1")]
        [InlineData("floor(3 / e^400000)", "0")]
        [InlineData("floor(pi / e^400000)", "0")]
        [InlineData("floor(e^(-400000) * sqrt(2))", "0")]
        [InlineData("ceil(e^(-400000))", "1")]
        [InlineData("ceil(-e^(-400000))", "0")]
        [InlineData("ceil(-pi / e^400000)", "0")]
        [InlineData("ceil(5 * 2^(-400000))", "1")]
        [InlineData("round(e^(-400000))", "0")]
        [InlineData("round(10^99 / e^400000)", "0")]
        [InlineData("e^(-400000) mod 1", "1 / e^400000")]
        [InlineData("(-e^(-400000)) mod 1", "1 - 1 / e^400000")]
        [InlineData("e^(-1000) mod 1", "1 / e^1000")]
        [InlineData("floor(8 / e^2)", "1")]
        [InlineData("floor(3 / e^2)", "0")]
        public void TheRoundingIsReadFromTheBound(string expression, string expected)
        {
            var simplified = expression.ToEntity().Simplify();
            Assert.Equal(Number.Integer.Zero, (simplified - expected.ToEntity()).Simplify());
        }

        /// <summary>A quotient of factorials too large to write out is still read exactly, and within reach as before.</summary>
        [Theory]
        [InlineData("gamma(20001/2) / gamma(19999/2)", "19999/2")]
        [InlineData("5! / 3!", "20")]
        public void AFactorialQuotientWithinReachIsUnchanged(string expression, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified, expression.ToEntity().Simplify());
    }
}
