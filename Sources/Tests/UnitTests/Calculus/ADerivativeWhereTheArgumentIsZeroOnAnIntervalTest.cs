//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using Xunit;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The derivative of a modulus, a maximum, a minimum or a sign has a value where its argument is 0 on an interval, and
    /// that of a function with a branch cut where its argument is real through a logarithm to the base x.
    /// https://github.com/asc-community/AngouriMath/issues/3120
    /// https://github.com/asc-community/AngouriMath/issues/3121
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ADerivativeWhereTheArgumentIsZeroOnAnIntervalTest
    {
        private static Entity At(string function, string point)
            => MathS.FromString(function).Differentiate("x").Substitute("x", MathS.FromString(point)).Evaled;

        // Each was NaN; the values are of the difference quotients.
        [Theory]
        [InlineData("max(x, abs(x))", "3", "1")]
        [InlineData("min(x, abs(x))", "3", "1")]
        [InlineData("max(x, min(x, 1))", "1/2", "1")]
        [InlineData("abs(min(x, 0))", "3", "0")]
        [InlineData("abs(max(x, 0))", "-3", "0")]
        [InlineData("sgn(max(x, 0))", "-3", "0")]
        [InlineData("sgn(x - abs(x))", "3", "0")]
        [InlineData("max(floor(x), 0)", "1/2", "0")]
        [InlineData("integral(abs(x - t), t, -1, abs(x))", "3", "4")]
        // and off the interval, as before.
        [InlineData("max(x, abs(x))", "-3", "-1")]
        [InlineData("abs(max(x, 0))", "3", "1")]
        [InlineData("sgn(max(x, 0))", "3", "0")]
        public void HasAValue(string function, string point, string expected)
            => Assert.Equal(MathS.FromString(expected).Evaled, At(function, point));

        [Theory]
        [InlineData("abs(x)", "0")]
        [InlineData("max(x, 0)", "0")]
        [InlineData("sgn(max(x, 0))", "0")]
        [InlineData("max(x, x^2)", "1")]
        [InlineData("abs(abs(x) - x)", "0")]
        public void HasNoneAtACorner(string function, string point)
            => Assert.Equal(MathS.NaN, At(function, point));

        // Each was NaN at every point: the condition that the two sides of a maximum differ held nowhere, and that the
        // dividend of a remainder is off the multiples of the divisor nowhere either.
        // https://github.com/asc-community/AngouriMath/issues/3192
        [Theory]
        [InlineData("max(2 * x - x, x)", "3", "1")]
        [InlineData("min(x, x * 3 / 3)", "3", "1")]
        [InlineData("max(sin(x)^2 + cos(x)^2, 1)", "3", "0")]
        [InlineData("max((x + 1)^2, x^2 + 2 * x + 1)", "3", "8")]
        [InlineData("(x - x) mod 2", "3", "0")]
        [InlineData("floor(x) mod 2", "5/2", "0")]
        [InlineData("(sin(x)^2 + cos(x)^2) mod 1 + x^2", "3", "6")]
        public void HasAValueWhereTheSidesAreEqualThroughout(string function, string point, string expected)
            => Assert.Equal(MathS.FromString(expected).Evaled, At(function, point));

        [Theory]
        [InlineData("floor(x) mod 2", "2")]
        [InlineData("x mod 2", "4")]
        [InlineData("(x / x) mod 1", "0")]
        public void HasNoneAtAJump(string function, string point)
            => Assert.Equal(MathS.NaN, At(function, point));

        // Each was NaN. log(x, 2) is ln(2) / ln(x), real and negative on (0, 1), so its logarithm stays along the cut.
        [Theory]
        [InlineData("ln(log(x, 2))", "1/2", 2.885390081777927, 0)]
        [InlineData("sqrt(log(x, 2))", "1/2", 0, 1.442695040888963)]
        [InlineData("ln(log(1 - x^2, 2))", "1/2", -4.634745995709609, 0)]
        [InlineData("ln(log(x, x + 1))", "1/2", 4.529592390028881, 0)]
        [InlineData("ln(log(x, 2))", "3", -0.303413075542279, 0)]
        public void AlongTheCutThroughALogarithmToTheBaseX(string function, string point, double real, double imaginary)
        {
            var value = Assert.IsAssignableFrom<Complex>(At(function, point));
            Assert.Equal(real, (double)value.RealPart, 12);
            Assert.Equal(imaginary, (double)value.ImaginaryPart, 12);
        }
    }
}
