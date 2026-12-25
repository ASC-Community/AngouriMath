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
    /// The power of ten of a number past the decimals' range can be past an <see cref="int"/> too, and the enclosures work
    /// to it: the logarithm of <c>(e^e^27)^(3/2)</c>, about <c>10^(3.5 10^11)</c>, threw an
    /// <see cref="System.OverflowException"/>. So did the quadrature's bounds, past a <see cref="long"/>.
    /// The finite values are mpmath's.
    /// https://github.com/asc-community/AngouriMath/issues/3214
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class AnExponentPastAnIntIsReadTest
    {
        [Theory]
        [InlineData("((e^e^27)^(3/2))^(1/3)", "+oo")]
        [InlineData("((e^e^27)^(3/2))^(1/2)", "+oo")]
        [InlineData("((e^e^27)^(-3/2))^(1/3)", "0")]
        [InlineData("((sqrt(e^e^27))^(3/2))^(5/3)", "+oo")]
        [InlineData("((e^(5*10^9))^(3/2))^(3/2)", "+oo")]
        [InlineData("0 * ((e^e^27)^(3/2))^(1/3)", "0")]
        // Not past the int, or not read by an enclosure: as before.
        [InlineData("((e^e^22)^(3/2))^(1/3)", "+oo")]
        [InlineData("((e^e^27)^2)^(1/3)", "+oo")]
        [InlineData("(e^e^27)^(1/3)", "+oo")]
        public void Issue3214_APowerOfANumberPastTheRange(string expression, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, expression.ToEntity().Evaled);

        /// <summary>Numbers within the range, made of one whose power of ten is past an int.</summary>
        [Theory]
        [InlineData("((ln(e^e^27))^(1/2))^(-1/2)", "0.0011708796207911744009502200917992734213718328977581")]
        [InlineData("(ln(e^e^27) + 1)^(-3/2)", "2.5767571091477163142646029188761140703846014789112 * 10^-18")]
        [InlineData("(ln(e^e^20))^(3/2)", "10686474581524.462146990468650741401650024495005473")]
        public void Issue3214_ANumberWithinTheRange(string expression, string expected)
        {
            var value = Assert.IsAssignableFrom<Number.Real>(expression.ToEntity().Evaled);
            var relative = (value / expected.ToEntity() - 1).Abs().Evaled;
            Assert.True(Assert.IsAssignableFrom<Number.Real>(relative).EDecimal.CompareTo(EDecimal.FromString("1E-40")) < 0, $"{expression} is {value}");
        }

        [Theory]
        [InlineData("integral(im(sqrt(x)), x, -10^20, 10^20)", "2/3 * 10^30")]
        [InlineData("integral(re(sqrt(x)), x, 0, 10^30)", "2/3 * 10^45")]
        [InlineData("integral(im(sqrt(x)), x, -10^18, 10^18)", "2/3 * 10^27")]   // as before
        [InlineData("integral(im(sqrt(x)), x, -1, 1)", "2/3")]                    // as before
        public void Issue3214_BoundsPastALong(string integral, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, integral.ToEntity().Evaled);
    }
}
