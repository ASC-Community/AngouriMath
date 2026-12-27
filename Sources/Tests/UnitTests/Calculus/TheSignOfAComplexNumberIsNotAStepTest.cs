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
    /// The sign of a real number is a step, and that of a complex one, <c>z/abs(z)</c>, moves with it: <c>sgn(1 + i/x)</c> tends
    /// to 1 and is not 1, and its power to x tends to e^i.
    /// https://github.com/asc-community/AngouriMath/issues/3204
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class TheSignOfAComplexNumberIsNotAStepTest
    {
        [Theory]
        [InlineData("limit(sgn(1 + i/x)^x, x, +oo)")]
        [InlineData("limit((sgn(1 + i/x) - 1) * x, x, +oo)")]
        [InlineData("limitright((sgn(1 + i*x) - 1)/x, x, 0)")]
        [InlineData("limitright((sgn(2 + 3*i*x) - 1)/x, x, 0)")]
        [InlineData("limit((sgn(1 + i*x) - 1)/x, x, 0)")]
        public void IsNotPutInAsItsLimit(string input)
        {
            Assert.Contains(input.ToEntity().InnerSimplified.Nodes, node => node is Entity.Limitf);
            Assert.NotEqual(MathS.NaN, input.ToEntity().Evaled);
            Assert.NotEqual(MathS.NaN, input.ToEntity().Simplify());
        }

        [Theory]
        [InlineData("limit(sgn(1 + 1/x)^x, x, +oo)", "1")]
        [InlineData("limit((sgn(1 + 1/x) - 1) * x, x, +oo)", "0")]
        [InlineData("limitright(sgn(x)/x, x, 0)", "+oo")]
        [InlineData("limitright((sgn(sqrt(x)) - 1)/x, x, 0)", "0")]
        [InlineData("limitright((sgn(ln(x)) + 1)/x, x, 0)", "0")]
        [InlineData("limitright((sgn(e^x - 1) - 1)/x, x, 0)", "0")]
        [InlineData("limitright((sgn(arcsin(x)) - 1)/x, x, 0)", "0")]
        [InlineData("limitright((sgn(arccos(x)) - 1)/x, x, 0)", "0")]
        [InlineData("limitright((sgn(x^x) - 1)/x, x, 0)", "0")]
        [InlineData("limit(sgn(1 + i/x), x, +oo)", "1")]
        [InlineData("limit(x + sgn(1 + i/x), x, +oo)", "+oo")]
        [InlineData("limit(sgn(x), x, 0)", "NaN")]
        [InlineData("limit(sgn(x - i) * sin(x)/x, x, +oo)", "0")]
        [InlineData("limit(sgn((1/x)^x), x, 0)", "1")]
        public void IsPutInForARealArgument(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);
    }
}
