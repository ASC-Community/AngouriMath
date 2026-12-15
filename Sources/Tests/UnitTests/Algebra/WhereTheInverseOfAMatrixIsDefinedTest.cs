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
    /// A quotient by a matrix, and a negative power of one, has a value where the matrix has an inverse: where it is
    /// square and its determinant is not 0. Its domain condition was "the divisor is not 0" worked out entry by entry,
    /// a matrix rather than a statement: <c>1 / [[a, b], [c, d]]</c> was defined under
    /// <c>[[not a = 0, not b = 0], [not c = 0, not d = 0]]</c>, and <c>0 / [1, 2, 3]</c>, which has no value, under
    /// <c>[True, True, True]</c>. A power of a square matrix to a whole number that is not negative has a value
    /// everywhere, and of one that is not square nowhere.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2935">#2935</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class WhereTheInverseOfAMatrixIsDefinedTest
    {
        [Theory]
        [InlineData("0 / [1, 2, 3]")]
        [InlineData("1 / [x, y]")]
        [InlineData("[1, 2, 3] ^ (-1)")]
        [InlineData("1 / [[1, 2], [2, 4]]")]
        [InlineData("[[1, 2], [2, 4]] ^ (-1)")]
        [InlineData("[[1, 2], [2, 4]] / [[1, 2], [2, 4]]")]
        [InlineData("0 / [1, 2, 3] + 5")]
        [InlineData("1 / (1 / [1, 2, 3])")]
        [InlineData("[1, 2, 3] ^ 2")]
        // Singular without its determinant being written as 0.
        [InlineData("[[e ^ x, e ^ (2 x)], [1, e ^ x]] ^ (-1)")]
        public void ItHasNoValueWhereThereIsNoInverse(string expr)
            => Assert.Equal(Entity.Boolean.False, expr.ToEntity().DomainCondition);

        [Theory]
        [InlineData("1 / [[1, 2], [3, 4]]")]
        [InlineData("1 / ([[1, 2], [3, 4]] ^ (-1))")]
        [InlineData("[[0, 0], [0, 0]] ^ 0")]
        [InlineData("[[x, 0], [0, y]] ^ 2")]
        [InlineData("(x + [[1, 2], [3, 4]]) ^ (-1)")]
        public void ItHasAValueWhereThereIsOne(string expr)
            => Assert.Equal(Entity.Boolean.True, expr.ToEntity().DomainCondition);

        // The condition is a statement, and it holds exactly where the determinant is not 0.
        [Theory]
        [InlineData("1 / [[a, b], [c, d]]", "a * d - b * c")]
        [InlineData("[[a, b], [c, d]] ^ (-1)", "a * d - b * c")]
        [InlineData("[[a, b], [c, d]] ^ (-2)", "a * d - b * c")]
        [InlineData("x / [[a, b], [c, d]]", "a * d - b * c")]
        [InlineData("[[1, a], [a, 1]] ^ (-1)", "1 - a ^ 2")]
        [InlineData("[[a, 0], [0, b]] ^ (-1)", "a * b")]
        [InlineData("1 / (a * [[1, 2], [3, 4]])", "-2 * a ^ 2")]
        [InlineData("[[1, a], [a, 1]] ^ (-1) + 1 / b", "(1 - a ^ 2) * b")]
        public void ItHasAValueWhereTheDeterminantIsNotZero(string expr, string determinant)
        {
            var condition = expr.ToEntity().DomainCondition;
            Assert.IsNotType<Entity.Matrix>(condition);
            var points = new (int a, int b, int c, int d)[] { (0, 1, 1, 0), (1, 1, 1, 1), (1, 2, 3, 4), (-1, 0, 2, 0), (0, 0, 0, 0), (2, -1, 1, 3) };
            foreach (var (a, b, c, d) in points)
            {
                Entity At(Entity e) => e.Substitute("a", a).Substitute("b", b).Substitute("c", c).Substitute("d", d);
                var hasAnInverse = !At(determinant.ToEntity()).Evaled.Equals(Entity.Number.Integer.Zero);
                Assert.Equal((Entity)hasAnInverse, At(condition).Evaled);
            }
        }

        // A one by one matrix is read as its entry, as before.
        [Theory]
        [InlineData("1 / [[x]]", "not x = 0")]
        [InlineData("[[x]] ^ (-1)", "not x = 0")]
        public void AOneByOneMatrixIsItsEntry(string expr, string condition)
            => Assert.Equal(condition.ToEntity().InnerSimplified, expr.ToEntity().DomainCondition);
    }
}
