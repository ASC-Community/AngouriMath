//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// An elimination decides whether a pivot is 0 by its values at sampled points. It did not read a conjugate, an
    /// argument or a floor there, so a pivot that is 0 was divided by, and every sample was real, where <c>x - Re(x)</c>
    /// is 0 although it is not for a complex <c>x</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3128
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class TheRankOfAMatrixWithRealPartsAndConjugatesTest
    {
        [Theory]
        // A row is a combination of the others.
        [InlineData("[[1 + y, a + conjugate(x), b + d], [y, conjugate(x), d], [1, a, b]]", 2)]
        [InlineData("[[1 + y, a + floor(x), b + d], [y, floor(x), d], [1, a, b]]", 2)]
        [InlineData("[[1 + y, a + arg(x), b + d], [y, arg(x), d], [1, a, b]]", 2)]
        [InlineData("[[y, a, 2], [3, conjugate(x), 1], [3 + y, a + conjugate(x), 3]]", 2)]
        [InlineData("[[y, x + y, x + floor(x)], [ln(x), y, a], [a y + 2 ln(x), a (x + y) + 2 y, a (x + floor(x)) + 2 a]]", 2)]
        [InlineData("[[1, x conjugate(x)], [1, abs(x)^2]]", 1)]
        [InlineData("[[1, Re(x) + i Im(x)], [1, x]]", 1)]
        // Dependent for a real x, and not for every x.
        [InlineData("[[1, Re(x)], [1, x]]", 2)]
        [InlineData("[[1, Im(x)], [1, 0]]", 2)]
        [InlineData("[[1, abs(x)^2], [1, x^2]]", 2)]
        [InlineData("[[a, abs(a)], [abs(a), a]]", 2)]
        [InlineData("[[1, conjugate(x)], [1, x]]", 2)]
        // 0 at every sample, and 1 at x = 10.
        [InlineData("[[1, round(x/10)], [1, 0]]", 2)]
        public void HasItsRank(string matrix, int rank)
            => Assert.Equal(rank, ((Matrix)matrix.ToEntity()).Rank);

        /// <summary>Over the reals a symbol is real, and is its own real part.</summary>
        [Theory]
        [InlineData("[[1, Re(x)], [1, x]]")]
        [InlineData("[[1, abs(x)^2], [1, x^2]]")]
        [InlineData("[[1, conjugate(x)], [1, x]]")]
        public void OverTheRealsARealPartIsTheNumber(string matrix)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal(1, ((Matrix)matrix.ToEntity()).Rank);
        }
    }
}
