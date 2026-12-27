//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// An entry that is 0 at every sampled point between -3 and 3 may be another number past them, and the rank for
    /// general values of the symbols counts it as a pivot: <c>1 + sgn(x - 5)</c> is 2 above 5.
    /// https://github.com/asc-community/AngouriMath/issues/3183
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnEntryZeroNearTheOriginIsAPivotTest
    {
        [Theory]
        [InlineData("[[1, sgn(x - 5)], [1, -1]]", 2)]
        [InlineData("[[1, iverson(x > 3)], [1, 0]]", 2)]
        [InlineData("[[1, piecewise(1 provided x > 3, 0)], [1, 0]]", 2)]
        [InlineData("[[1, iverson(x > 3 and x < 4)], [1, 0]]", 2)]
        [InlineData("[[1, sgn(x + 5000)], [1, 1]]", 2)]
        [InlineData("[[1, sgn(x / 1000 - 5)], [1, -1]]", 2)]
        [InlineData("[[1, abs(re(x) - 5)], [1, 5 - re(x)]]", 2)]
        [InlineData("[[ln((x + 5)^2), 2 * ln(x + 5)], [1, 1]]", 2)]
        [InlineData("[[sqrt((x + 5)^2), x + 5], [1, 1]]", 2)]
        [InlineData("[[1, sgn(x - 5)], [2, 2 * sgn(x - 5)]]", 1)]
        [InlineData("[[sgn(x) * sgn(y), sgn(x * y)], [1, 1]]", 1)]
        [InlineData("[[sin(2 x), 2 sin(x)], [cos(x), 1]]", 1)]
        [InlineData("[[2^(x + 5), 32 * 2^x], [1, 1]]", 1)]
        public void HasTheRank(string matrix, int rank)
            => Assert.Equal(rank, ((Entity.Matrix)matrix.ToEntity()).Rank);

        [Theory]
        [InlineData("[[1, sgn(x - 5)], [1, -1]]")]
        [InlineData("[[1, iverson(x > 3)], [1, 0]]")]
        [InlineData("[[1, piecewise(1 provided x > 3, 0)], [1, 0]]")]
        public void HasTheReducedFormOfAnInvertibleMatrix(string matrix)
            => Assert.Equal(MathS.IdentityMatrix(2), ((Entity.Matrix)matrix.ToEntity()).ReducedRowEchelonForm.InnerSimplified);
    }
}
