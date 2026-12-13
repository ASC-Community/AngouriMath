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
    /// A product of matrices not written out is set aside under a name while <c>Simplify</c> runs, and the rules read
    /// that name as a number: <c>transpose(A) * B - transpose(A) * B</c> was the number 0, so adding
    /// <c>[[1, 2], [3, 4]]</c> to it gave <c>[[1, 2], [3, 4]]</c>, and <c>transpose(A) * B + [[1, 2], [3, 4]]</c> was
    /// spread over the entries. The difference is a zero matrix: of its shape where that is known, and otherwise left
    /// written as the product times 0, as <c>transpose(A) * 0</c> is, or as the difference.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2936">#2936</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AMatrixNotWrittenOutMinusItselfIsAMatrixTest
    {
        [Theory]
        [InlineData("transpose(A) * B - transpose(A) * B")]
        [InlineData("2 * (transpose(A) * B) - 2 * (transpose(A) * B)")]
        [InlineData("transpose(A) * B - transpose(A) * B + [[1, 2], [3, 4]]")]
        [InlineData("transpose(A) * B - transpose(A) * B + x")]
        [InlineData("x * transpose(A) * B - x * transpose(A) * B")]
        [InlineData("transpose(A) * [[1, 2], [3, 4]] - transpose(A) * [[1, 2], [3, 4]]")]
        [InlineData("(transpose(A) * B - transpose(A) * B) * C")]
        [InlineData("x * cross(a, b) - x * cross(a, b)")]
        // Three by three, whose zero written out is longer than the difference.
        [InlineData("cross(a, b) * [[1, 2, 3]] - cross(a, b) * [[1, 2, 3]]")]
        [InlineData("transpose(A) - transpose(A)")]
        [InlineData("transpose(A) - transpose(A) + [[1, 2], [3, 4]]")]
        // Added to a written matrix, it is not an entry of it.
        [InlineData("transpose(A) * B + [[1, 2], [3, 4]]")]
        [InlineData("transpose(A) * B * 0 + [[1, 2], [3, 4]]")]
        // To the power 0 it is an identity of a size not known, not the number 1.
        [InlineData("(transpose(A) * B) ^ 0")]
        [InlineData("(transpose(A) * B) ^ 0 + [[1, 2], [3, 4]]")]
        public void ItIsLeftWrittenWhereItsSizeIsNotKnown(string expr)
        {
            var result = expr.ToEntity().Simplify();
            Assert.IsNotType<Entity.Providedf>(result);
            Assert.IsNotType<Entity.Number>(result);
            Assert.IsNotType<Entity.Matrix>(result);
            Assert.Contains(result.Nodes, node => node is Entity.Transposef or Entity.CrossProductf);
        }

        [Theory]
        [InlineData("cross(a, b) - cross(a, b)", "[0, 0, 0]")]
        [InlineData("cross(a, b) - cross(a, b) + 5", "[5, 5, 5]")]
        // A row times a matrix times a column is an entry, and an entry is a number.
        [InlineData("[1, 0]T * transpose(A) * [0, 1] - [1, 0]T * transpose(A) * [0, 1]", "0")]
        [InlineData("[[1, 2, 3]] * cross(a, b) - [[1, 2, 3]] * cross(a, b)", "0")]
        public void ItIsTheZeroOfItsShape(string expr, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified, expr.ToEntity().Simplify());

        // A sum of one product with itself is twice it, as it was.
        [Theory]
        [InlineData("transpose(A) * B + transpose(A) * B", "2 * transpose(A) * B")]
        [InlineData("3 * (transpose(A) * B) - 2 * (transpose(A) * B)", "transpose(A) * B")]
        public void LikeProductsStillCollect(string expr, string expected)
            => Assert.Equal(expected, expr.ToEntity().Simplify().ToString());
    }
}
