//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// The decimal of <c>sqrt(8)</c> is one unit in its last digit below twice that of <c>sqrt(2)</c>, and
    /// <c>sqrt(8) mod sqrt(2)</c>, 0, was 1.414. A quotient of 60 digits left no remainder at all:
    /// <c>1 mod (10^(-60) pi)</c> was <c>NaN</c>. https://github.com/asc-community/AngouriMath/issues/3215
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class TheRemainderByADivisorOfAMultipleTest
    {
        [Theory]
        [InlineData("sqrt(8) mod sqrt(2)")]
        [InlineData("sqrt(18) mod sqrt(2)")]
        [InlineData("(-sqrt(8)) mod (-sqrt(2))")]
        [InlineData("ln(125) mod ln(5)")]
        [InlineData("ln(243) mod ln(3)")]
        [InlineData("(1/sqrt(2)) mod sqrt(1/8)")]
        [InlineData("(10^60 * sqrt(8)) mod sqrt(2)")]
        [InlineData("(10^(-60) * sqrt(8)) mod (10^(-60) * sqrt(2))")]
        // The dividend is the divisor but for its last digit.
        [InlineData("(sqrt(8) / 2) mod sqrt(2)")]
        // The cancellation in the dividend left it twenty digits fewer.
        // As they were.
        [InlineData("(3 * sqrt(2)) mod sqrt(2)")]
        [InlineData("(-sqrt(8)) mod sqrt(2)")]
        [InlineData("sqrt(8) mod (-sqrt(2))")]
        [InlineData("ln(8) mod ln(2)")]
        public void OfAMultipleIsZero(string expression)
            => Assert.Equal(Number.Integer.Zero, expression.ToEntity().Evaled);

        [Theory]
        [InlineData("1 mod (10^(-60) * pi)", "2.1617858051633130496562756829706629E-60")]
        [InlineData("(-1) mod (10^(-60) * pi)", "9.7980684842648018898636770030884E-61")]
        [InlineData("10^45 mod (10^(-20) * pi)", "2.4484301640424337746144502204249E-20")]
        // As they were.
        [InlineData("10^60 mod pi", "2.1617858051633130496562756829706629")]
        [InlineData("sqrt(8) mod 1", "0.82842712474619009760337744841939615713934375075389614635335947598")]
        [InlineData("sqrt(8) mod sqrt(3)", "1.09637631717731280407593110999302697")]
        [InlineData("(-sqrt(8)) mod sqrt(3)", "0.6356744903915644895")]
        [InlineData("(10^(-60) * pi) mod 1", "3.1415926535897932384626433832795028841971E-60")]
        public void IsTheDividendLessAMultiple(string expression, string expected)
        {
            var value = Assert.IsAssignableFrom<Number.Real>(expression.ToEntity().Evaled).EDecimal;
            var known = EDecimal.FromString(expected);
            Assert.True(value.Subtract(known).Abs().CompareTo(known.Abs().Multiply(EDecimal.FromString("1E-15"))) < 0, value.ToString());
        }

        /// <summary>Just below the divisor or a multiple of it the remainder is just below the divisor, as far as the digits tell the two apart.</summary>
        [Theory]
        [InlineData("(pi * (1 - 10^(-60))) mod pi", "pi")]
        [InlineData("(pi * (2 - 10^(-60))) mod pi", "pi")]
        [InlineData("(-pi * (1 + 10^(-60))) mod pi", "pi")]
        [InlineData("(1 - 10^(-60)) mod 1", "1")]
        [InlineData("(2 - 10^(-60)) mod 1", "1")]
        public void OfADividendJustBelowAMultipleIsJustBelowTheDivisor(string expression, string divisor)
        {
            var value = Assert.IsAssignableFrom<Number.Real>(expression.ToEntity().Evaled).EDecimal;
            var below = ((Number.Real)divisor.ToEntity().Evaled).EDecimal.Subtract(value);
            Assert.True(below.CompareTo(EDecimal.FromString("9E-61")) > 0 && below.CompareTo(EDecimal.FromString("4E-60")) < 0, below.ToString());
        }

        [Fact]
        public void IsNotRoundedWhereTheDowncastingIsOff()
        {
            using var _ = MathS.Settings.DowncastingEnabled.Set(false);
            Assert.False(Assert.IsAssignableFrom<Number.Real>("sqrt(8) mod sqrt(2)".ToEntity().Evaled).EDecimal.IsZero);
        }

        /// <summary>
        /// A floor, a ceiling and a rounding jump where the remainder does. A quotient next to a whole number below
        /// <c>10^50</c> was that number already, and one next to a half below <c>10^8</c>.
        /// </summary>
        [Theory]
        [InlineData("floor(10^60 * sqrt(8) / sqrt(2)) - 2 * 10^60", 0)]
        [InlineData("ceil(-10^60 * sqrt(8) / sqrt(2)) + 2 * 10^60", 0)]
        [InlineData("Im(floor(i * 10^60 * sqrt(8) / sqrt(2))) - 2 * 10^60", 0)]
        [InlineData("round(sqrt(2) * (10^10 + 1/2) / sqrt(2)) - 10^10", 0)]
        [InlineData("round(sqrt(3) * (10^10 + 3/2) / sqrt(3)) - 10^10", 2)]
        // As they were.
        [InlineData("floor(sqrt(8) / sqrt(2))", 2)]
        [InlineData("floor(sqrt(18) / sqrt(2))", 3)]
        [InlineData("ceil(sqrt(18) / sqrt(2))", 3)]
        [InlineData("floor(-sqrt(8) / sqrt(2))", -2)]
        [InlineData("round(sqrt(50) / sqrt(8))", 2)]
        [InlineData("floor(10^20 * pi) - 314159265358979323846", 0)]
        [InlineData("floor(10^20 * sqrt(2)) - 141421356237309504880", 0)]
        [InlineData("round(10^20 * sqrt(2)) - 141421356237309504880", 0)]
        public void TheRoundingOfAQuotientJumpsWhereItsValueDoes(string expression, int expected)
            => Assert.Equal(Number.Integer.Create(expected), expression.ToEntity().Evaled);

        /// <summary>Of numbers alone it is compiled as its value, where the last bit of a double decided it.</summary>
        [Theory]
        [InlineData("sqrt(18) mod sqrt(2)", 0.0)]
        [InlineData("sqrt(98) mod sqrt(2)", 0.0)]
        [InlineData("ln(8) mod ln(2)", 0.0)]
        [InlineData("floor(sqrt(18) / sqrt(2))", 3.0)]
        [InlineData("floor(sqrt(98) / sqrt(2))", 7.0)]
        [InlineData("ceil(-sqrt(18) / sqrt(2))", -3.0)]
        [InlineData("floor(sqrt(18) / sqrt(2)) / 2", 1.5)]
        // As they were.
        [InlineData("sqrt(8) mod sqrt(2)", 0.0)]
        [InlineData("round(5/2)", 2.0)]
        [InlineData("7.5 mod 2", 1.5)]
        [InlineData("2 mod 0", double.NaN)]
        public void OfNumbersAloneIsCompiledAsItsValue(string expression, double expected)
        {
            var added = expression.ToEntity() + "x";
            Assert.Equal(expected, added.Compile<double, double>("x")(0));
            Assert.Equal((float)expected, added.Compile<float, float>("x")(0));
            Assert.Equal(expected, added.Compile<Complex, Complex>("x")(0).Real);
            Assert.Equal(expected, added.Compile("x").Call(0).Real);
        }

        // The remainder of the two doubles, as the runtime computes it: 4.242640687119286 is above three times 1.4142135623730951.
        [Fact]
        public void OfAnArgumentIsComputedFromItsDouble()
        {
            Assert.Equal(0.3 % 0.1, "x mod 0.1".ToEntity().Compile<double, double>("x")(0.3));
            Assert.Equal(3, "7 mod x".ToEntity().Compile<int, int>("x")(4));
        }
    }
}
