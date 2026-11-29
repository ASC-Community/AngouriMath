//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// An equation solved exactly with its roots near 1 was declined with x written as 10^30 x: the decimals flush a value
    /// under ten to the minus a hundred to 0, and an exact value resting on a flushed part was taken for exact, the quartic
    /// formula branched on a value under a millionth as on 0, and a true root's residual, flushed term by term, was read as
    /// evidence against it. https://github.com/asc-community/AngouriMath/issues/2650
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnExactRootFarBelowOneIsVerifiedTest
    {
        // It was 0. Evaluated without the exponent floor, it is 10^-100.
        [Fact]
        public void AFlushedSquareRootIsNotZero()
        {
            var root = "sqrt(5/10^200 - 4/10^200)".ToEntity().InnerSimplified;
            Assert.NotEqual(Number.Integer.Zero, root);
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(new EContext(100, ERounding.HalfUp, -100000, 100000, false));
            var value = ((Number.Complex)root.Evaled).RealPart.EDecimal;
            Assert.True(Close(value, EDecimal.Create(1, -100).Multiply(EDecimal.One)) && !value.IsZero, $"{value}");
        }

        // The roots of the equation with x written as 10^30 x are those of the equation as written over 10^30.
        [Theory]
        [InlineData("x^4 + x^3 - 7 x^2 + 2 x + 5 = 0")]
        [InlineData("(1 - i) + (1 - 2i) x + 2 x^2 - 3 Im(x) = 0")]
        [InlineData("3 + (2 + i) x^2 + 3 Im(x) = 0")]
        // Q = 0 in the quartic's resolvent: U - P/(3U) divided by a U that evaluated to 0 near 10^-60.
        [InlineData("9 x^4 + 12 x^3 + 4 x - 1 = 0")]
        // Answered { } on the way: the quartic its square gives had no root to check, and then a row of the
        // system for the parts of x, put back in decimals with the exponent floor, was no solution.
        [InlineData("1 - 2 x + x abs(-2 - 3 x) = 0")]
        [InlineData("-2 - 3 x + (2 + 2i x) sgn(-3 + (-1 - i) x) = 0")]
        public void TheRootsScaleWithX(string equation)
        {
            var asWritten = Values(equation.ToEntity().Solve("x"));
            var scaled = Values(System.Text.RegularExpressions.Regex.Replace(equation, "(?<![a-zA-Z])x(?![a-zA-Z])", "(10^30 x)").ToEntity().Solve("x"));
            Assert.NotEmpty(asWritten);
            Assert.Equal(asWritten.Count, scaled.Count);
            foreach (var (re, im) in asWritten)
                Assert.Contains(scaled, root =>
                    Close(root.Re.ScaleByPowerOfTen(30), re) && Close(root.Im.ScaleByPowerOfTen(30), im));
        }

        // Evaluated without the exponent floor, under which the parts of a root near 10^-30 flush.
        private static System.Collections.Generic.List<(EDecimal Re, EDecimal Im)> Values(Set solved)
        {
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(new EContext(100, ERounding.HalfUp, -100000, 100000, false));
            return Assert.IsType<FiniteSet>(solved).Select(root => (Number.Complex)root.Evaled)
                .Select(root => (root.RealPart.EDecimal, root.ImaginaryPart.EDecimal)).ToList();
        }

        // Relative, as the roots are near 10^-30 and the root of the first test near 10^-100.
        private static bool Close(EDecimal a, EDecimal b)
            => b.IsZero ? a.IsZero || a.Abs().CompareTo(EDecimal.Create(1, -100)) <= 0
                : a.Subtract(b).Abs().CompareTo(EDecimal.Create(1, -40).Multiply(b.Abs())) <= 0;
    }
}
