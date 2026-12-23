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

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// <c>1 - erf(20)</c>, <c>5.4 10^(-176)</c>, evaluates to 0. The rank of <c>[[1, erf(20)], [1, 1]]</c>, whose
    /// determinant it is, was 1, and the inverse threw <c>InvalidCastException</c>, its entries having been simplified to
    /// <c>NaN</c>. https://github.com/asc-community/AngouriMath/issues/3129
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AMatrixWhoseDeterminantIsRoundedToZeroTest
    {
        [Theory]
        [InlineData("[[1, erf(20)], [1, 1]]", 2)]
        [InlineData("[[1 - erf(20), 0], [0, 1]]", 2)]
        [InlineData("[[x * (1 - erf(20)), 0], [0, 1]]", 2)]
        [InlineData("[[1, tanh(60)], [1, 1]]", 2)]
        [InlineData("[[1, erf(20)], [1, erf(21)]]", 2)]
        [InlineData("[[1, sqrt(1 + 10 ^ (-60)), 0], [1, 1, 0], [0, 0, 1]]", 3)]
        // Dependent: nothing is rounded in these, or what is cancels.
        [InlineData("[[1, erf(20)], [2, 2 * erf(20)]]", 1)]
        [InlineData("[[sqrt(2), sqrt(6)], [1, sqrt(3)]]", 1)]
        [InlineData("[[sin(x) ^ 2 + cos(x) ^ 2, 1], [1, 1]]", 1)]
        [InlineData("[[cosh(30) ^ 2 - sinh(30) ^ 2, 1], [1, 1]]", 1)]
        // One with a decimal is no nearer 0 than the decimal is right: 1.4142... is sqrt(2) to forty digits.
        [InlineData("[[sqrt(2), 1.414213562373095048801688724209698078570], [1, 1]]", 1)]
        public void HasItsRank(string matrix, int rank)
            => Assert.Equal(rank, ((Matrix)matrix.ToEntity()).Rank);

        [Theory]
        [InlineData("[[1, erf(20)], [1, 1]]")]
        [InlineData("[[1 - erf(20), 0], [0, 1]]")]
        [InlineData("[[x * (1 - tanh(60)), 1], [1, x]]")]
        [InlineData("[[x * (1 - erf(20)), 1], [0, x]]")]
        [InlineData("[[1, tanh(60)], [1, 1]]")]
        public void TimesItsInverseIsTheIdentity(string matrix)
        {
            foreach (var inverse in new[] { $"({matrix}) ^ (-1)".ToEntity().InnerSimplified, $"({matrix}) ^ (-1)".ToEntity().Simplify(), ((Matrix)matrix.ToEntity()).Inverse })
            {
                var written = Assert.IsType<Matrix>(inverse);
                for (var row = 0; row < 2; row++)
                    for (var column = 0; column < 2; column++)
                    {
                        Entity entry = 0;
                        for (var k = 0; k < 2; k++)
                            entry += ((Matrix)matrix.ToEntity())[row, k] * written[k, column];
                        // Parsed again, so that nothing kept from the working digits is read.
                        var at = entry.Stringize();
                        using var _ = MathS.Settings.DecimalPrecisionContext.Set(new EContext(900, ERounding.HalfUp, -5000, 5000, false));
                        var value = Assert.IsAssignableFrom<Number.Real>(at.ToEntity().Substitute("x", 3).Evaled).EDecimal;
                        Assert.True(value.Subtract(EDecimal.FromInt32(row == column ? 1 : 0)).Abs().CompareTo(EDecimal.FromString("1E-300")) < 0, $"{inverse} [{row}, {column}]: {value}");
                    }
            }
        }
    }
}
