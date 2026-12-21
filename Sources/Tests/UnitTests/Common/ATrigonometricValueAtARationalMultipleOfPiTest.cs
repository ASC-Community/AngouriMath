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
    /// The table of trigonometric values was read by the decimal of the argument, which agrees with a table angle to the
    /// working digits for an angle a rational multiple of <c>pi</c> nearer it than that, and for any angle too large for
    /// its decimal to be reduced by the period; and a rational value of a trigonometric function nearer a rational than an
    /// enclosure to two thousand digits tells was taken as it. <c>sin(pi/10^100)</c> was 0, <c>cos(pi/10^100)</c> 1,
    /// <c>sin(10^100 pi + pi/6)</c> <c>sin(pi/10)</c>, <c>cos(pi/10^1000)</c> 1 and <c>cot(pi + pi/10^100)</c> <c>NaN</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3039
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class ATrigonometricValueAtARationalMultipleOfPiTest
    {
        /// <summary>
        /// The answer is not the number <paramref name="near"/>, and in three thousand digits it is <paramref name="distance"/>
        /// from it, to fifteen digits; the distances are mpmath's, at 2600 digits.
        /// </summary>
        [Theory]
        [InlineData("sin(pi / 10^100)", "0", "3.1415926535897932385e-100")]
        [InlineData("tan(pi / 10^100)", "0", "3.1415926535897932385e-100")]
        [InlineData("tan(pi / 10^300)", "0", "3.1415926535897932385e-300")]
        [InlineData("sin(pi * 10^(-1000))", "0", "3.1415926535897932385e-1000")]
        [InlineData("cos(pi / 10^100)", "1", "-4.9348022005446793094e-200")]
        [InlineData("cos(pi / 10^1000)", "1", "-4.9348022005446793094e-2000")]
        [InlineData("sec(pi * 10^(-1000))", "1", "4.9348022005446793094e-2000")]
        [InlineData("sin(pi/2 + pi / 10^1000)", "1", "-4.9348022005446793094e-2000")]
        [InlineData("sin(pi/6 + pi / 10^100)", "1/2", "2.7206990463513267759e-100")]
        [InlineData("cos(2 * pi * (10^100 + 1) / 10^100)", "1", "-1.9739208802178717238e-199")]
        [InlineData("cos(1 / 10^1000)", "1", "-5.0e-2001")]
        [InlineData("arccos(1 - 10^(-2001))", "0", "4.4721359549995793928e-1001")]
        [InlineData("cot(pi + pi / 10^100)", "0", "3.1830988618379067154e+99")]
        [InlineData("csc(pi + pi / 10^100)", "0", "-3.1830988618379067154e+99")]
        [InlineData("sin(10^100 * pi + pi/7)", "0", "0.43388373911755812048")]
        public void TheValueIsNotTheTablesNorARationalNearIt(string expression, string near, string distance)
        {
            var simplified = expression.ToEntity().Simplify();
            Assert.False(simplified is Number, $"{expression} simplified to the number {simplified}");
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecision(3000));
            // A difference of 10^(-2000) is within the rounding onto a rational at three thousand digits.
            using var __ = MathS.Settings.DowncastingEnabled.Set(false);
            var difference = (simplified - near.ToEntity()).EvalNumerical();
            var expected = EDecimal.FromString(distance);
            // A secant and a cosecant are evaluated through the complex numbers, and come with an imaginary part of 0.
            Assert.True(difference is Number.Complex { ImaginaryPart.IsZero: true } real
                && real.RealPart.EDecimal.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1e-15"))) <= 0,
                $"{expression} - {near} is {difference}, where it is {distance}");
        }

        /// <summary>A rational multiple of <c>pi</c> that is a table angle keeps its exact value, however large.</summary>
        [Theory]
        [InlineData("sin(pi/6)", "1/2")]
        [InlineData("cos(7 * pi/4)", "sqrt(2)/2")]
        [InlineData("tan(-3 * pi/4)", "1")]
        [InlineData("sec(2 * pi/3)", "-2")]
        [InlineData("cot(pi/2)", "0")]
        [InlineData("sin(-pi/12)", "(sqrt(2) - sqrt(6))/4")]
        [InlineData("sin(10^100 * pi + pi/6)", "1/2")]
        [InlineData("cos(10^100 * pi + pi/6)", "sqrt(3)/2")]
        [InlineData("sin(10^95 * pi/3)", "-sqrt(3)/2")]
        [InlineData("cos(10^95 * pi/3)", "-1/2")]
        [InlineData("tan(10^95 * pi/3)", "sqrt(3)")]
        [InlineData("csc(10^95 * pi/3)", "-2/3 * sqrt(3)")]
        [InlineData("cos(pi/3)^2 + sin(pi/6)", "3/4")]
        public void ATableAngleIsAnswered(string expression, string value)
            => Assert.Equal(value.ToEntity().Simplify(), expression.ToEntity().Simplify());

        /// <summary>The poles stay poles.</summary>
        [Theory]
        [InlineData("cot(pi)")]
        [InlineData("csc(2 * pi)")]
        [InlineData("tan(pi/2)")]
        [InlineData("sec(3 * pi/2)")]
        [InlineData("cot(0)")]
        public void APoleIsNaN(string expression)
            => Assert.Equal(MathS.NaN, expression.ToEntity().Simplify());
    }
}
