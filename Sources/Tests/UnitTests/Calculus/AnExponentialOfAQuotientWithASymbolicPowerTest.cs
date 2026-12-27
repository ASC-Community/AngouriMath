//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// <c>x^a / sin(x)</c> tends to 0 at 0 where the real part of a is greater than 1, and e to it to 1. From the right the
    /// exponent was read part by part, as 0/0, and the two sides were taken to differ.
    /// https://github.com/asc-community/AngouriMath/issues/3211
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnExponentialOfAQuotientWithASymbolicPowerTest
    {
        [Theory]
        [InlineData("limit(e^(x^a/sin(x)), x, 0)", "1 provided Re(a) - 1 > 0")]
        [InlineData("limit(2^(x^a/sin(x)), x, 0)", "1 provided Re(a) - 1 > 0")]
        [InlineData("limit(e^(x^a/arctan(x)), x, 0)", "1 provided Re(a) - 1 > 0")]
        [InlineData("limitright(e^(x^a/arctan(x)), x, 0)", "1 provided Re(a) - 1 > 0")]
        [InlineData("limit(e^(x^a/x), x, 0)", "1 provided Re(a) - 1 > 0")]
        public void IsReadThroughItsExponent(string input, string expected)
        {
            Assert.NotEqual(MathS.NaN, input.ToEntity().Evaled);
            Assert.NotEqual(MathS.NaN, input.ToEntity().InnerSimplified);
            Assert.Equal(expected.ToEntity().Simplify(), input.ToEntity().Simplify());
        }

        [Theory]
        [InlineData("limit(e^(x^2/sin(x)), x, 0)", "1")]
        [InlineData("limit(e^(x^3/sin(x)), x, 0)", "1")]
        [InlineData("limit(e^(x/sin(x)), x, 0)", "e")]
        [InlineData("limit(x^a/sin(x), x, 0)", "0 provided Re(a) - 1 > 0")]
        [InlineData("limit(e^(a x/sin(x)), x, 0)", "e^a")]
        public void IsStillRead(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);
    }
}
