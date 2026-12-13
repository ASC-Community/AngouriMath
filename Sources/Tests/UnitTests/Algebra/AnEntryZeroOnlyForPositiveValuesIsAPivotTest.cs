//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// An entry that is not a rational function is decided 0 by its values at sampled points, and every sample of
    /// the first symbol was positive, so <c>a - abs(a)</c>, which is <c>2 a</c> for <c>a &lt; 0</c>, was 0: the
    /// rank of <c>[[1, abs(a)], [1, a]]</c> was 1, though at <c>a = -2</c> it is <c>[[1, 2], [1, -2]]</c>, and its
    /// determinant is <c>a - abs(a)</c>. Every matrix here has a determinant that is not 0 for negative values.
    /// https://github.com/asc-community/AngouriMath/issues/2925
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnEntryZeroOnlyForPositiveValuesIsAPivotTest
    {
        [Theory]
        [InlineData("[[1, abs(a)], [1, a]]", 2)]
        [InlineData("[[1, sqrt(a^2)], [1, a]]", 2)]
        [InlineData("[[abs(a), 1], [a, 1]]", 2)]
        [InlineData("[[sqrt(a^2), 1], [a, 1]]", 2)]
        [InlineData("[[1, abs(a), b], [1, a, b], [0, b, 1]]", 3)]
        [InlineData("[[1, b, abs(a)], [0, 1, b], [1, b, a]]", 3)]
        // Zero where a and b have the same sign, and only there.
        [InlineData("[[1, abs(a b)], [1, a b]]", 2)]
        // Zero where a is negative and b positive, and only there.
        [InlineData("[[1, (a - abs(a)) (b + abs(b))], [1, 0]]", 2)]
        // Dependent for every value of the symbols: the rank stays where it was.
        [InlineData("[[1, abs(a)], [2, 2 abs(a)]]", 1)]
        [InlineData("[[1, abs(a), b], [2, 2 abs(a), 2 b], [0, b, 1]]", 2)]
        public void HasItsRank(string matrix, int rank)
            => Assert.Equal(rank, ((Matrix)matrix.ToEntity()).Rank);

        [Theory]
        [InlineData("[[1, abs(a)], [1, a]]")]
        [InlineData("[[1, sqrt(a^2)], [1, a]]")]
        [InlineData("[[abs(a), 1], [a, 1]]")]
        [InlineData("[[1, abs(a), b], [1, a, b], [0, b, 1]]")]
        public void TheReducedFormIsTheIdentity(string matrix)
        {
            var reduced = ((Matrix)matrix.ToEntity()).ReducedRowEchelonForm;
            for (var row = 0; row < reduced.RowCount; row++)
                for (var column = 0; column < reduced.ColumnCount; column++)
                {
                    var difference = (reduced[row, column] - (row == column ? 1 : 0)).Simplify();
                    while (difference is Providedf(var inner, _))
                        difference = inner;
                    Assert.Equal(Number.Integer.Zero, difference);
                }
        }
    }
}
