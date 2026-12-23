//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A two-sided limit whose sides both stop at a pole with a symbol above it, a / 0, is left unevaluated, as each side
    /// is, and not NaN, which says there is none. https://github.com/asc-community/AngouriMath/issues/3119
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ATwoSidedLimitAtASymbolicPoleTest
    {
        // Each tends to an infinity for every real a other than 0, and was NaN.
        [Theory]
        [InlineData("(x + a) / (1 - cos(x))", "0")]
        [InlineData("(cos(a + x) - 2) / (1 - cos(x))", "0")]
        [InlineData("a / (1 - cos(x)) + 1", "0")]
        [InlineData("(x + a) / sin(x)^2", "0")]
        [InlineData("1 / x^2 - 1 / sin(a * x)", "0")]
        [InlineData("1 / x^2 - 1 / (a * sin(x))", "0")]
        [InlineData("a / x^2 - 1 / sin(x)", "0")]
        [InlineData("(a + x) / (1 + cos(x))", "pi")]
        public void IsNotSaidToHaveNone(string input, string destination)
            => Assert.IsType<Limitf>(MathS.FromString(input).Limit("x", destination));

        // The sides are infinities of opposite sign, or two values.
        [Theory]
        [InlineData("(x + a) / sin(x)")]
        [InlineData("(x + a) / sin(x)^3")]
        [InlineData("a / x")]
        [InlineData("abs(a * x) / x")]
        public void IsNaNWhereTheSidesDiffer(string input)
            => Assert.Equal(MathS.NaN, MathS.FromString(input).Limit("x", 0));

        [Fact]
        public void OverTheRealsTwoSidesThatAgreeAreTheLimit()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal(MathS.FromString("+oo"), MathS.FromString("1 / x^2 - 1 / sin(a * x)").Limit("x", 0));
        }
    }
}
