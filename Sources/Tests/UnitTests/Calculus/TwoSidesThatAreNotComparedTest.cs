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
    /// The sides of <c>sqrt(a/x - 1)</c> at 0 are <c>sqrt((-oo) a)</c> and <c>sqrt((+oo) a)</c>, and at no value of a do both have
    /// one, so that comparing their values compares nothing. They were taken for equal.
    /// https://github.com/asc-community/AngouriMath/issues/3210
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class TwoSidesThatAreNotComparedTest
    {
        [Theory]
        [InlineData("limit(sqrt(a/x - 1), x, 0)")]
        [InlineData("limit(sqrt(1 - a/x), x, 0)")]
        [InlineData("limit(sqrt(a x - a/x), x, 0)")]
        [InlineData("limit((a x - a/x)^(1/4), x, 0)")]
        [InlineData("limit(abs(x) * integral(cos(t)^cos(t), t, 0, 1)/x, x, 0)")]
        public void DoNotAgree(string input)
        {
            Assert.Contains(input.ToEntity().InnerSimplified.Nodes, node => node is Entity.Limitf);
            Assert.NotEqual(MathS.NaN, input.ToEntity().Evaled);
            Assert.NotEqual(MathS.NaN, input.ToEntity().Simplify());
        }

        [Theory]
        [InlineData("limit(sqrt(a/x^2 - 1), x, 0)", "sqrt((+oo) * a)")]
        [InlineData("limit(sqrt(a + x), x, 0)", "sqrt(a)")]
        [InlineData("limit((1 + a x)^(1/x), x, 0)", "e^a")]
        [InlineData("limit((x^2 - a^2)/(x - a), x, a)", "2 a")]
        [InlineData("limit(sqrt(a/x) * x, x, 0)", "0")]
        public void StillAgree(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);

        [Theory]
        [InlineData("limit(a/x, x, 0)", "NaN")]
        [InlineData("limit(e^(a/x), x, 0)", "NaN")]
        [InlineData("limit(abs(a x)/x, x, 0)", "NaN")]
        [InlineData("limit(abs(x)/x, x, 0)", "NaN")]
        public void StillDiffer(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);
    }
}
