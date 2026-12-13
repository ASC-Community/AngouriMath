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
    /// A vector product or a transpose not yet carried out is a matrix, and times 0 it is a zero matrix, not the
    /// number 0: <c>cross([1, 2, 3], a) * 0 + 5</c> was 5, where <c>cross([1, 2, 3], [a, b, c]) * 0 + 5</c> is
    /// <c>[5, 5, 5]</c>. A vector product is a column of three, so its zero is written; a transpose of a name has a
    /// size nothing says, so its zero is left as a product, and so are 0 over it and it to the power 0.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2931">#2931</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AMatrixNotWrittenOutTimesZeroIsAMatrixTest
    {
        [Theory]
        [InlineData("cross([1, 2, 3], a) * 0", "[0, 0, 0]")]
        [InlineData("0 * cross([1, 2, 3], a)", "[0, 0, 0]")]
        [InlineData("cross([1, 2, 3], a) * 0 + 5", "[5, 5, 5]")]
        [InlineData("cross(a, b) * 0", "[0, 0, 0]")]
        [InlineData("2 * cross(a, b) * 0", "[0, 0, 0]")]
        [InlineData("cross([1 / x, 2, 3], a) * 0", "[0, 0, 0] provided not x = 0")]
        // A row times a matrix times a column is an entry, whatever the matrix in the middle, and an entry is a number.
        [InlineData("[1, 0]T * transpose(A) * [0, 1] * 0", "0")]
        [InlineData("0 * ([1, 0]T * transpose(A) * [0, 1])", "0")]
        [InlineData("[1, 2, 3]T * cross([1, 2, 3], a) * 0", "0")]
        public void ItIsTheZeroOfItsShape(string expr, string expected)
        {
            Assert.Equal(expected.ToEntity().InnerSimplified, expr.ToEntity().Simplify());
            Assert.Equal(expected.ToEntity().InnerSimplified, expr.ToEntity().Evaled);
        }

        [Theory]
        [InlineData("transpose(A) * 0")]
        [InlineData("0 * transpose(A)")]
        [InlineData("transpose(A) * 0 + 5")]
        [InlineData("transpose(A) * 0 + [[1, 2], [3, 4]]")]
        [InlineData("0 * (2 * transpose(A))")]
        [InlineData("[[1, 2], [3, 4]] * transpose(A) * 0 + 5")]
        // 0 over a matrix is 0 times its inverse, and a vector has none; a matrix to the power 0 is an identity.
        [InlineData("0 / transpose(A)")]
        [InlineData("0 / cross([1, 2, 3], a)")]
        [InlineData("transpose(A) ^ 0")]
        [InlineData("cross([1, 2, 3], a) ^ 0")]
        public void ItIsLeftWrittenWhereItsSizeIsNotKnown(string expr)
        {
            foreach (var result in new[] { expr.ToEntity().Simplify(), expr.ToEntity().Evaled })
            {
                Assert.IsNotType<Entity.Providedf>(result);
                Assert.Contains(result.Nodes, node => node is Entity.Transposef or Entity.CrossProductf);
            }
        }

        // A determinant, a trace and a scalar product are numbers, and so is a name.
        [Theory]
        [InlineData("0 * det(transpose(A))")]
        [InlineData("0 * trace(transpose(A))")]
        [InlineData("0 * dot([1, 2, 3], a)")]
        [InlineData("A * 0")]
        public void ANumberTimesZeroIsStillZero(string expr)
        {
            Assert.Equal(Entity.Number.Integer.Zero, expr.ToEntity().Simplify());
            Assert.Equal(Entity.Number.Integer.Zero, expr.ToEntity().Evaled);
        }
    }
}
