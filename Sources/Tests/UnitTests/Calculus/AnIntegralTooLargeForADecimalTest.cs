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
    /// <c>e^(10^12)</c> is a finite number whose decimal is an infinity, and an integral that is such a number was
    /// simplified to <c>+oo</c>, or to <c>NaN</c> beside a real infinity.
    /// https://github.com/asc-community/AngouriMath/issues/3229
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnIntegralTooLargeForADecimalTest
    {
        [Theory]
        [InlineData("integral(e^x, x, 0, 10^12)", "e^(10^12) - 1")]
        [InlineData("integral(e^x, x, 10^12, 10^13)", "e^(10^13) - e^(10^12)")]
        [InlineData("integral(e^(-x), x, 10^12, 10^13)", "e^(-10^12) - e^(-10^13)")]
        public void IsTheNumberItIs(string input, string expected)
        {
            var answer = input.ToEntity().Simplify();
            Assert.DoesNotContain(answer.Nodes, static node => node is Entity.Number { IsFinite: false });
            Assert.Equal(Entity.Number.Integer.Zero, (answer - expected.ToEntity()).Simplify());
        }

        [Theory]
        [InlineData("integral(e^x - 1/x^2, x, 0, 10^12)", "-oo")]
        [InlineData("integral(1/x - e^x, x, 0, 10^12)", "+oo")]
        [InlineData("integral(e^x + 1/x^2, x, 0, 10^12)", "+oo")]
        [InlineData("integral(e^x, x, 0, +oo)", "+oo")]
        [InlineData("integral(1/x, x, -1, 1)", "NaN")]
        [InlineData("integral(sin(x), x, -1, 1)", "0")]
        [InlineData("limit(e^t, t, +oo)", "+oo")]
        public void KeepsARealInfinity(string input, string expected)
            => Assert.Equal(expected.ToEntity(), input.ToEntity().Simplify());
    }
}
