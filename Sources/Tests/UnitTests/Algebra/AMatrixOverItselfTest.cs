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
    /// Dividing by a matrix multiplies by its inverse, so a matrix over itself is the identity matrix where it has an
    /// inverse and has no value where it has none. The rules for <c>a / a = 1</c> and <c>a / (b / c) = a c / b</c>
    /// took every divisor to be invertible: <c>[[1, 2], [2, 4]] / [[1, 2], [2, 4]]</c>, a singular matrix over itself,
    /// simplified to the number 1. <a href="https://github.com/asc-community/AngouriMath/issues/2948">#2948</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AMatrixOverItselfTest
    {
        // Singular, or not square: there is no inverse, and evaluation leaves each of these written.
        [Theory]
        [InlineData("[[1, 2], [2, 4]] / [[1, 2], [2, 4]]")]
        [InlineData("[[a, b], [2 a, 2 b]] / [[a, b], [2 a, 2 b]]")]
        [InlineData("[1, 2, 3] / [1, 2, 3]")]
        [InlineData("[[1, 2, 3], [4, 5, 6]] / [[1, 2, 3], [4, 5, 6]]")]
        [InlineData("[1, 2, 3] ^ (-1) / [1, 2, 3] ^ (-1)")]
        [InlineData("0 / [1, 2, 3] ^ (-1)")]
        [InlineData("[1, 2, 3] ^ (-1) * [1, 2, 3]")]
        [InlineData("[[1, 2], [2, 4]] * [[1, 2], [2, 4]] ^ (-1)")]
        [InlineData("[[1, 2], [2, 4]] ^ (-1) / [[1, 2], [2, 4]] ^ (-2)")]
        [InlineData("x / (y / [[1, 2], [2, 4]])")]
        [InlineData("x / ([[1, 2], [2, 4]] / y)")]
        [InlineData("[[1, 0], [0, 1]] / (y / [[1, 2], [2, 4]])")]
        [InlineData("(2 * [1, 2, 3] ^ (-1)) / [1, 2, 3] ^ (-1)")]
        [InlineData("[1, 2, 3] ^ (-1) / (2 * [1, 2, 3] ^ (-1))")]
        public void WithoutAnInverseItHasNoValueAndIsLeftWritten(string expr)
        {
            var simplified = expr.ToEntity().Simplify();
            Assert.DoesNotContain(simplified.Nodes, node => node is Entity.Providedf);
            Assert.Contains(simplified.Nodes,
                node => node is Entity.Divf { Divisor: Entity.Matrix } or Entity.Powf { Base: Entity.Matrix });
        }

        [Theory]
        [InlineData("[[1, 2], [3, 4]] / [[1, 2], [3, 4]]")]
        [InlineData("[[2, 1, 0], [0, 1, 0], [1, 0, 3]] / [[2, 1, 0], [0, 1, 0], [1, 0, 3]]")]
        [InlineData("[[1, 2], [3, 4]] * [[1, 2], [3, 4]] ^ (-1)")]
        [InlineData("[[1, 2], [3, 4]] ^ (-1) * [[1, 2], [3, 4]]")]
        public void WithAnInverseItIsTheIdentityMatrix(string expr)
        {
            var size = ((Entity.Matrix)expr.ToEntity().Nodes.First(node => node is Entity.Matrix)).RowCount;
            Assert.Equal(MathS.IdentityMatrix(size), expr.ToEntity().Simplify());
            Assert.Equal(MathS.IdentityMatrix(size), expr.ToEntity().Evaled);
        }

        // Symbolic entries: the identity where a d - b c is not 0, which is where the inverse is.
        [Fact]
        public void ASymbolicMatrixOverItselfIsTheIdentityWhereItHasAnInverse()
        {
            var simplified = "[[a, b], [c, d]] / [[a, b], [c, d]]".ToEntity().Simplify();
            var atAPoint = simplified.Substitute("a", 1).Substitute("b", 2).Substitute("c", 3).Substitute("d", 5).Evaled;
            Assert.Equal(MathS.IdentityMatrix(2), atAPoint);
        }

        // x / (y / M) is x M / y where M has an inverse; checked by value, at x = 2 and y = 5.
        [Fact]
        public void DividingByAQuotientByAnInvertibleMatrixKeepsItsValue()
        {
            var simplified = "x / (y / [[1, 2], [3, 4]])".ToEntity().Simplify();
            var atAPoint = simplified.Substitute("x", 2).Substitute("y", 5).Evaled;
            Assert.Equal("[[2/5, 4/5], [6/5, 8/5]]".ToEntity().Evaled, atAPoint);
        }

        // A number over itself is unchanged: 1 where it is not zero and has a value.
        [Theory]
        [InlineData("x / x", "x")]
        [InlineData("(x + 1) / (x + 1)", "x + 1")]
        [InlineData("ln(x) / ln(x)", "ln(x)")]
        public void ANumberOverItselfIsStillOne(string expr, string divisor)
        {
            var simplified = expr.ToEntity().Simplify();
            Assert.Equal((Entity)1, Assert.IsType<Entity.Providedf>(simplified).Expression);
            Assert.Equal((Entity)1, simplified.Substitute("x", 3).Evaled);
            Assert.True(divisor.ToEntity().Substitute("x", 3).Evaled is Entity.Number.Complex { IsZero: false });
        }
    }
}
