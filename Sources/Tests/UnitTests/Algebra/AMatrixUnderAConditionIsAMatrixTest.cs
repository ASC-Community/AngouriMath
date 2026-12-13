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
    /// A matrix under a condition, or a piecewise whose cases are matrices, is a matrix. Asked about whole, it reached
    /// the arms for a number: <c>[[1, 2], [3, 4]] * (1 provided not x = 0) * 0</c> was the number <c>0 provided not
    /// x = 0</c>, where written in the other order it was the zero matrix, and over it or to the power 0 it had a
    /// condition made of a matrix.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2926">#2926</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AMatrixUnderAConditionIsAMatrixTest
    {
        [Theory]
        [InlineData("[[1, 2], [3, 4]] * (1 provided not x = 0) * 0", "[[0, 0], [0, 0]] provided not x = 0")]
        [InlineData("0 * (1 provided not x = 0) * [[1, 2], [3, 4]]", "[[0, 0], [0, 0]] provided not x = 0")]
        [InlineData("([[1, 2], [3, 4]] provided not x = 0) * 0", "[[0, 0], [0, 0]] provided not x = 0")]
        [InlineData("0 * ([[1, 2], [3, 4]] provided not x = 0)", "[[0, 0], [0, 0]] provided not x = 0")]
        [InlineData("[[1, 2], [3, 4]] * det([[1, 0], [0, x]] ^ (-1)) * 0", "[[0, 0], [0, 0]] provided not x = 0")]
        // 0 over a matrix is 0 times its inverse, and a square matrix to the power 0 is the identity.
        [InlineData("0 / ([[1, 2], [3, 4]] provided not x = 0)", "[[0, 0], [0, 0]] provided not x = 0")]
        [InlineData("([[1, 2], [3, 4]] * (1 provided not x = 0) * 0) ^ 0", "[[1, 0], [0, 1]] provided not x = 0")]
        [InlineData("([[0, 0], [0, 0]] provided not x = 0) ^ 0", "[[1, 0], [0, 1]] provided not x = 0")]
        public void ItStaysAMatrix(string expr, string expected)
        {
            Assert.Equal(expected.ToEntity().InnerSimplified, expr.ToEntity().Simplify());
            Assert.Equal(expected.ToEntity().InnerSimplified, expr.ToEntity().Evaled);
        }

        [Theory]
        [InlineData("piecewise([[1, 2], [3, 4]] provided x > 0, [[5, 6], [7, 8]] provided x <= 0) * 0")]
        [InlineData("0 * piecewise([[1, 2], [3, 4]] provided x > 0, [[5, 6], [7, 8]] provided x <= 0)")]
        public void APiecewiseOfMatricesTimesZeroIsTheZeroMatrixInEachCase(string expr)
        {
            var simplified = expr.ToEntity().Simplify();
            Assert.IsType<Entity.Piecewise>(simplified);
            foreach (var @case in ((Entity.Piecewise)simplified).Cases)
                Assert.Equal("[[0, 0], [0, 0]]".ToEntity(), @case.Expression);
        }

        // The shapes still have to agree: a column added to it is left written, not added to a number.
        [Fact]
        public void AColumnIsNotAddedToIt()
            => Assert.IsType<Entity.Sumf>(
                Assert.IsType<Entity.Providedf>("[[1, 2], [3, 4]] * (1 provided not x = 0) * 0 + [[1], [1]]".ToEntity().Simplify()).Expression);

        // A number under a condition is still a number.
        [Theory]
        [InlineData("(x provided x > 0) * 0")]
        [InlineData("(1 provided not x = 0) * 0")]
        public void ANumberUnderAConditionTimesZeroIsStillZero(string expr)
            => Assert.Equal(Entity.Number.Integer.Zero, ((Entity.Providedf)expr.ToEntity().Simplify()).Expression);
    }
}
