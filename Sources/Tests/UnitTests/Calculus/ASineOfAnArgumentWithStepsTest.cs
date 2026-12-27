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
    /// A sine has no limit where its argument grows without bound and takes every value on the way. <c>pi floor(x)</c> takes
    /// only multiples of pi, at each of which the sine is 0.
    /// https://github.com/asc-community/AngouriMath/issues/3206
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ASineOfAnArgumentWithStepsTest
    {
        [Theory]
        [InlineData("limit(sin(pi*floor(x)), x, +oo)")]
        [InlineData("limit(cos(2 pi*floor(x)), x, +oo)")]
        [InlineData("limit(sin(pi*floor(x))^2, x, +oo)")]
        [InlineData("limit(sin(pi*ceil(x)), x, -oo)")]
        [InlineData("limitright(sin(pi*floor(1/x)), x, 0)")]
        [InlineData("limit(sin(pi*floor(1/x)), x, 0)")]
        [InlineData("limit(e^sin(pi*floor(x)), x, +oo)")]
        public void IsNotWithoutALimit(string input)
        {
            Assert.Contains(input.ToEntity().InnerSimplified.Nodes, node => node is Entity.Limitf);
            Assert.NotEqual(MathS.NaN, input.ToEntity().Evaled);
            Assert.NotEqual(MathS.NaN, input.ToEntity().Simplify());
        }

        [Theory]
        [InlineData("limit(sin(x), x, +oo)", "NaN")]
        [InlineData("limit(cos(1/x), x, 0)", "NaN")]
        [InlineData("limit(sin(x^2 + 1), x, +oo)", "NaN")]
        [InlineData("limit(sin(abs(x)), x, +oo)", "NaN")]
        [InlineData("limit(sin(sgn(x) x), x, +oo)", "NaN")]
        [InlineData("limit(sin(floor(x)), x, +oo)", "NaN")]
        [InlineData("limit(cos(3*ceil(x^2)/2), x, +oo)", "NaN")]
        [InlineData("limit(sin(floor(x) + 1), x, +oo)", "NaN")]
        [InlineData("limit(sin(1/x + floor(x)), x, +oo)", "NaN")]
        public void StillHasNoLimit(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);

        [Theory]
        [InlineData("limit(sin(floor(x)/x), x, +oo)", "sin(1)")]
        [InlineData("limit(sin(x)/x, x, +oo)", "0")]
        [InlineData("limit(sin(floor(x))/x, x, +oo)", "0")]
        public void StillHasOne(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);
    }
}
