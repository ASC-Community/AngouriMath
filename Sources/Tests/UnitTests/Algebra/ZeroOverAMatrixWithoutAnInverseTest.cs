//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// 0 over a matrix is 0 times its inverse, and has a value only where there is one. <c>0 / [1, 2, 3]</c> was
    /// <c>0 provided [True, True, True]</c>, the number 0 under a condition made of a matrix: Simplify tidies the
    /// quotient to <c>0 * [1, 2, 3]^(-1)</c>, and that power, left written for want of an inverse, was read as a
    /// number. A power of a written matrix, or a quotient by one, left written is a matrix not written out, and
    /// times 0 it is left written too. Where the inverse exists, the answer is the zero matrix, under the
    /// conditions its entries have a value under. <a href="https://github.com/asc-community/AngouriMath/issues/2935">#2935</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ZeroOverAMatrixWithoutAnInverseTest
    {
        [Theory]
        [InlineData("0 / [1, 2, 3]")]
        [InlineData("0 / [[1, 2, 3], [4, 5, 6]]")]
        [InlineData("0 / [[1, 2, 3], [4, 5, 6]]T")]
        [InlineData("0 / [[1, 2], [2, 4]]")]
        [InlineData("0 / [[0, 0], [0, 0]]")]
        [InlineData("0 / [a, b]")]
        [InlineData("0 / (2 * [1, 2, 3])")]
        [InlineData("x * 0 / [1, 2, 3]")]
        [InlineData("0 / [1, 2, 3] + 5")]
        [InlineData("0 / [[1, 2], [2, 4]] + [[1, 0], [0, 1]]")]
        [InlineData("0 * [1, 2, 3] ^ (-1)")]
        [InlineData("0 * [[1, 2], [2, 4]] ^ (-1)")]
        [InlineData("0 / [1, 2] ^ 2")]
        [InlineData("0 * [1, 2] ^ 2")]
        [InlineData("([1, 2, 3] ^ (-1)) ^ 0")]
        // Not spread over a written matrix's entries either, as a number would be.
        [InlineData("[1, 2] + 1 / [1, 2, 3]")]
        [InlineData("[[1, 2], [3, 4]] * [[1, 2], [2, 4]] ^ (-1)")]
        public void ItIsLeftWrittenWhereThereIsNoInverse(string expr)
        {
            foreach (var result in new[] { expr.ToEntity().Simplify(), expr.ToEntity().Evaled })
            {
                Assert.DoesNotContain(result.Nodes, node => node is Entity.Providedf);
                Assert.Contains(result.Nodes, node => node is Entity.Divf { Divisor: Entity.Matrix } or Entity.Powf { Base: Entity.Matrix });
            }
        }

        [Fact]
        public void OverAnInvertibleMatrixItIsTheZeroMatrix()
        {
            Assert.Equal(MathS.ZeroMatrix(2, 2), "0 / [[1, 2], [3, 4]]".ToEntity().Simplify());
            Assert.Equal(MathS.ZeroMatrix(2, 2), "0 / [[1, 2], [3, 4]]".ToEntity().Evaled);
        }

        // Where a d - b c is 0 the matrix has no inverse, and that is where the inverse's entries have no value.
        [Theory]
        [InlineData("0 / [[a, b], [c, d]]", "not a * d - b * c = 0")]
        [InlineData("0 * [[a, b], [c, d]] ^ (-1)", "not a * d - b * c = 0")]
        public void OverASymbolicMatrixItIsZeroWhereThereIsAnInverse(string expr, string condition)
        {
            var expected = MathS.ZeroMatrix(2, 2).Provided(condition.ToEntity().InnerSimplified);
            Assert.Equal(expected, expr.ToEntity().Simplify());
            Assert.Equal(expected, expr.ToEntity().Evaled);
        }

        [Fact]
        public void AZeroMatrixKeepsTheConditionsOfTheEntries()
        {
            var expected = MathS.ZeroVector(2).Provided("not x = 0".ToEntity().InnerSimplified);
            Assert.Equal(expected, "0 * [1 / x, 2]".ToEntity().Simplify());
            Assert.Equal(expected, "[1 / x, 2] * 0".ToEntity().Evaled);
            Assert.Equal(MathS.ZeroMatrix(2, 2), "[[1, 2], [3, 4]] * 0".ToEntity().Simplify());
        }

        // The condition the entries carry and the one the product was under are one condition, stated once.
        [Theory]
        [InlineData("[[1, 2], [3, 4]] * det([[1, 0], [0, x]] ^ (-1)) * 0", "[[0, 0], [0, 0]]")]
        [InlineData("([[1, 2], [3, 4]] provided not x = 0) provided not x = 0", "[[1, 2], [3, 4]]")]
        public void AConditionIsStatedOnce(string expr, string matrix)
        {
            var expected = matrix.ToEntity().Provided("not x = 0".ToEntity().InnerSimplified);
            Assert.Equal(expected, expr.ToEntity().InnerSimplified);
            Assert.Equal(expected, expr.ToEntity().Simplify());
        }
    }
}
