//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using Xunit;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A constant to a power, or a gamma function, whose modulus grows without bound while its argument keeps turning
    /// has no direction, and the limit is left unevaluated. The exponent's own limit says how the modulus grows and
    /// nothing about the argument: ln(x)^2 at -oo is +oo, and the argument of exp(ln(x)^2) is 2 pi ln|x|. Values by mpmath.
    /// https://github.com/asc-community/AngouriMath/issues/2708
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class APhaseThatKeepsTurningIsNotADirectionTest
    {
        // arg/pi of exp((1 + i) x) is x/pi; of exp(x + i ln(x)) ln(x)/pi; of gamma(x + i) 0.72, -0.54, 0.20, 0.40
        // at x = 10, 100, 1e3, 1e6. exp(x + i) settles at 1, off the axes.
        [Theory]
        [InlineData("exp((1 + i) * x)")]
        [InlineData("exp(x + i * ln(x))")]
        [InlineData("exp(x + i)")]
        [InlineData("2^((1 + i) * x)")]
        [InlineData("gamma(x + i)")]
        [InlineData("gamma(x + i * ln(x))")]
        public void Issue2708_AtPositiveInfinity(string input)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", Real.PositiveInfinity));

        // arg/pi of exp(ln(x)^2) is 0.05, 0.66, -0.74 at x = -1e10, -1e11, -1e12, and of gamma(ln(x)) -0.88, -0.56,
        // -0.26, 0.04 at x = -1e10 ... -1e10000. x^ln(x), the first spelled otherwise, was already left unevaluated.
        [Theory]
        [InlineData("exp(ln(x)^2)")]
        [InlineData("x^ln(x)")]
        [InlineData("gamma(ln(x))")]
        public void Issue2708_AtNegativeInfinity(string input)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", Real.NegativeInfinity));

        // arg/pi of exp(ln(x)/x) is 0, 0.91, 0.67, 0.77 at x = -1e-3 ... -1.3e-3; x^(1/x) was already unevaluated.
        [Theory]
        [InlineData("exp(ln(x) / x)", ApproachFrom.Left)]
        [InlineData("x^(1/x)", ApproachFrom.Left)]
        [InlineData("exp(ln(x)^2)", ApproachFrom.Left)]
        [InlineData("gamma(-ln(x))", ApproachFrom.Left)]
        [InlineData("gamma(ln(ln(x)))", ApproachFrom.Right)]
        [InlineData("exp(1/x + i/x)", ApproachFrom.Right)]
        public void Issue2708_AtZero(string input, ApproachFrom side)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", 0, side));

        // Where the argument settles on an axis the infinity stays: exp(x + pi i) is -e^x, and exp(x + i/x) has the
        // argument 1/x. A gamma function of an argument real on the way is real.
        [Theory]
        [InlineData("exp(x + pi * i)", "-oo")]
        [InlineData("exp(x + i / x)", "+oo")]
        [InlineData("gamma(x)", "+oo")]
        [InlineData("x!", "+oo")]
        public void Issue2708_ASettledDirectionStays(string input, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", Real.PositiveInfinity));

        [Fact]
        public void Issue2708_ASettledImaginaryDirectionStays()
            => Assert.Equal(Complex.Create(Integer.Zero, Real.PositiveInfinity),
                MathS.FromString("exp(x + pi / 2 * i)").Limit("x", Real.PositiveInfinity));

        [Theory]
        [InlineData("exp(-ln(x))", "-oo")]
        [InlineData("exp(-2 * ln(x))", "+oo")]
        [InlineData("ln(x)", "-oo")]
        [InlineData("x^(x - 1)", "-oo")]
        [InlineData("x^(x - 2)", "+oo")]
        public void Issue2708_OnTheLeftOfZeroADirectionStays(string input, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", 0, ApproachFrom.Left));
    }
}
