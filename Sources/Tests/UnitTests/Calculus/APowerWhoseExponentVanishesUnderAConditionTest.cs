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
    /// <c>x^a</c> tends to 0 where the real part of a is positive, and <c>x^(x^a)</c> then to 1. Its base and exponent put in at
    /// their limits are the form 0^0, which has no value.
    /// https://github.com/asc-community/AngouriMath/issues/3203
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class APowerWhoseExponentVanishesUnderAConditionTest
    {
        [Theory]
        [InlineData("limitright(x^(x^a), x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(sin(x)^(x^a), x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(e^(x^a*ln(x)), x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(x^(sin(x)^a), x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(x^(x^a) + 1, x, 0)", "2 provided Re(a) > 0")]
        public void IsReadThroughItsExponent(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);

        [Theory]
        [InlineData("limitright((1 + x^a)^(1/x^b), x, 0)", "1 provided Re(a) > 0 and -Re(b) > 0")]
        public void KeepsTheConditionOfItsBase(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);

        [Theory]
        [InlineData("limitright(x^(x^2), x, 0)", "1")]
        [InlineData("limitright(x^x, x, 0)", "1")]
        [InlineData("limitright(2^(x^a*ln(x)), x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright((2 + x)^(x^a), x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limit((x^a)^(1/x), x, +oo)", "1")]
        public void IsStillRead(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);
    }
}
