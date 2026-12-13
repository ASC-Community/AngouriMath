//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Expand multiplied a product of matrices out as one of numbers. A number added to a matrix is added to every
    /// entry, so the a in <c>[[1, 2], [3, 4]] + a</c> is a times the matrix of ones, and distributing it as a number
    /// scaled the other factor instead: <c>expand(([[1, 2], [3, 4]] + a) * ([[0, 1], [1, 0]] + b))</c> was
    /// <c>[[11, 15], [21, 21]]</c> at a = 2, b = 3, where the product is <c>[[25, 24], [39, 38]]</c>. A power of a
    /// matrix was multiplied out by the binomial theorem, and collecting like terms put the factors of a product of
    /// matrices in the order of their names. Each answer is checked by its value against the expression it came from.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2947">#2947</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ExpandingAProductOfMatricesTest
    {
        private static readonly string[][] Points =
        {
            new[] { "2", "3", "5", "7" },
            new[] { "-1/2", "5/3", "-3", "1/7" },
            new[] { "0", "-2", "11/5", "4" },
        };

        private static readonly string[] Matrices =
            { "[[1, 2], [3, 4]]", "[[0, 1], [1, 0]]", "[[2, -1], [5, 3]]", "[[1, 1], [0, 2]]" };

        // Lower-case names are numbers and upper-case ones matrices, each point a different assignment.
        private static Entity At(Entity expr, int point)
        {
            var lower = 0;
            var upper = point;
            foreach (var name in new SortedSet<string>(System.Linq.Enumerable.Select(expr.Vars, v => v.Name)))
                expr = expr.Substitute(name, char.IsUpper(name[0])
                    ? Matrices[upper++ % Matrices.Length].ToEntity()
                    : Points[point][lower++ % Points[point].Length].ToEntity());
            return expr.Evaled;
        }

        private static void AssertSameValue(Entity expected, Entity actual)
        {
            for (var point = 0; point < Points.Length; point++)
            {
                var (e, a) = (At(expected, point), At(actual, point));
                Assert.True(e is Entity.Matrix, $"{expected} is not a matrix at point {point}: {e}");
                Assert.Equal(e, a);
            }
        }

        [Theory]
        [InlineData("([[1, 2], [3, 4]] + a) * ([[0, 1], [1, 0]] + b)")]
        [InlineData("(a + [[1, 2], [3, 4]]) * (b + [[0, 1], [1, 0]])")]
        [InlineData("([[1, 2], [3, 4]] - a) * ([[0, 1], [1, 0]] - b)")]
        [InlineData("([[1, 2], [3, 4]] + a) * [[0, 1], [1, 0]]")]
        [InlineData("[[1, 2], [3, 4]] * ([[0, 1], [1, 0]] + b)")]
        [InlineData("([[x, 1], [0, x]] + a) * ([[0, 1], [1, 0]] + b)")]
        [InlineData("([[x, 1], [0, x]] + 1) * ([[y, 0], [1, y]] + 2)")]
        [InlineData("([[1, 2], [3, 4]] + a) * ([[0, 1], [1, 0]] + b) * ([[2, 0], [1, 1]] + c)")]
        [InlineData("([[1, 2], [3, 4]] + [[0, 1], [1, 0]]) * ([[2, 0], [1, 1]] + a)")]
        [InlineData("([[1, 2], [3, 4]] + a)^2")]
        [InlineData("([[1, 2], [3, 4]] + x)^3")]
        [InlineData("([[1, 2], [3, 4]] + a * [[0, 1], [1, 0]])^2")]
        // One factor a matrix and the other a number, which was right and stays so.
        [InlineData("([[1, 2], [3, 4]] + a) * (x + b)")]
        [InlineData("(x + 1) * ([[1, 2], [3, 4]] + a)")]
        public void AWrittenProductIsExpandedToItsValue(string expr)
        {
            var expanded = expr.ToEntity().Expand();
            Assert.IsType<Entity.Matrix>(expanded);
            AssertSameValue(expr, expanded);
            AssertSameValue(expr, expr.ToEntity().Simplify());
        }

        // A row times a column is a one by one matrix, which is its entry.
        [Fact]
        public void ARowTimesAColumnIsItsEntry()
        {
            Entity expr = "([[1, 2]] + a) * ([[0], [1]] + b)";
            var expanded = expr.Expand();
            for (var point = 0; point < Points.Length; point++)
                Assert.Equal(At(expr, point), At(expanded, point));
        }

        // Products of matrices that are not written out keep their order, and those it is not faithful to multiply
        // out are left whole.
        [Theory]
        [InlineData("transpose(A) * (B + C)")]
        [InlineData("(transpose(A) + B) * (C + D)")]
        [InlineData("(transpose(A) + B)^2")]
        [InlineData("(transpose(A) + 1)^2")]
        [InlineData("(transpose(A) + 1) * (x + 2)")]
        [InlineData("transpose(A) * transpose(B) * (x + 1)")]
        public void AProductNotWrittenOutKeepsItsValue(string expr)
            => AssertSameValue(expr, expr.ToEntity().Expand());
    }
}
