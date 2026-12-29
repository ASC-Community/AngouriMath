//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// The logarithm of a modulus is taken from the squares of the parts, which leave the decimals' exponent range,
    /// ten to the plus or minus a hundred thousand, for a part past ten to the fifty thousand.
    /// https://github.com/asc-community/AngouriMath/issues/3261
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class LogarithmOfALargeComplexTest
    {
        [Theory]
        [InlineData("ln(-10^49990)", "49990 * ln(10) + pi * i")]
        [InlineData("ln(-10^50010)", "50010 * ln(10) + pi * i")]
        [InlineData("ln(-10^70000)", "70000 * ln(10) + pi * i")]
        [InlineData("ln(-10^(-70000))", "-70000 * ln(10) + pi * i")]
        [InlineData("ln(10^70000 * i)", "70000 * ln(10) + pi / 2 * i")]
        [InlineData("ln(10^70000 + 10^70000 * i)", "70000 * ln(10) + ln(2) / 2 + pi / 4 * i")]
        [InlineData("ln(3 * 10^(-60001) + 4 * 10^(-60001) * i)", "ln(5) - 60001 * ln(10) + arctan(4/3) * i")]
        [InlineData("ln(1 - e^116000)", "116000 + pi * i")]
        [InlineData("ln(1 - e^230258)", "230258 + pi * i")]
        [InlineData("log(10, -10^70000)", "70000 + pi / ln(10) * i")]
        [InlineData("(10^70002 * i)^(1/3) / 10^23334", "sqrt(3) / 2 + i / 2")]
        [InlineData("(-10^(-70002) * i)^(1/3) * 10^23334", "sqrt(3) / 2 - i / 2")]
        public void IsItsValue(string input, string expected)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(input.ToEntity().Evaled);
            var want = (Entity.Number.Complex)expected.ToEntity().Evaled;
            Assert.True(value.IsFinite && (value - want).Abs() <= want.Abs() * 1e-80, $"{value} is not {want}");
        }
    }
}
