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
    /// Factorize took a common factor out of a sum of products of matrices as though matrices commuted:
    /// <c>factorize(M P + Q M)</c> with <c>M = [[1, 2], [3, 4]]</c>, <c>P = [[0, 1], [1, 0]]</c> and
    /// <c>Q = [[1, 1], [0, 1]]</c> was <c>[[3, 4], [7, 10]]</c>, which is <c>M (P + Q)</c>, where the sum is
    /// <c>[[6, 7], [7, 7]]</c>. <c>A B - B A</c> was 0 and <c>A^2 - B^2</c> was <c>(A - B)(A + B)</c> for
    /// transposes, and the polynomial layer read a transpose as a number. Each answer is checked by its value against
    /// the expression it came from, with matrices for the names under a transpose and numbers for the others, since a
    /// bare name is a number.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2952">#2952</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class FactorizingAProductOfMatricesTest
    {
        private static readonly string[][] Points =
        {
            new[] { "2", "3", "5", "7" },
            new[] { "-1/2", "5/3", "-3", "1/7" },
            new[] { "0", "-2", "11/5", "4" },
        };

        private static readonly string[] Matrices =
            { "[[1, 2], [3, 4]]", "[[0, 1], [1, 0]]", "[[2, -1], [5, 3]]", "[[1, 1], [0, 2]]" };

        // A name under a transpose is a matrix and any other a number, each point a different assignment.
        private static Entity At(Entity expr, ISet<string> matrices, int point)
        {
            var number = 0;
            var matrix = point;
            foreach (var name in new SortedSet<string>(System.Linq.Enumerable.Select(expr.Vars, v => v.Name)))
                expr = expr.Substitute(name, matrices.Contains(name)
                    ? Matrices[matrix++ % Matrices.Length].ToEntity()
                    : Points[point][number++ % Points[point].Length].ToEntity());
            return expr.Evaled;
        }

        private static void AssertSameValue(Entity expected, Entity actual)
        {
            var matrices = new HashSet<string>();
            foreach (var node in expected.Nodes)
                if (node is Entity.Transposef transposed)
                    foreach (var name in transposed.Vars)
                        matrices.Add(name.Name);
            for (var point = 0; point < Points.Length; point++)
            {
                var (e, a) = (At(expected, matrices, point), At(actual, matrices, point));
                Assert.True(e is Entity.Matrix, $"{expected} is not a matrix at point {point}: {e}");
                Assert.Equal(e, a);
            }
        }

        [Theory]
        [InlineData("[[1, 2], [3, 4]] * [[0, 1], [1, 0]] + [[1, 1], [0, 1]] * [[1, 2], [3, 4]]")]
        [InlineData("[[1, 2], [3, 4]] * [[0, 1], [1, 0]] - [[0, 1], [1, 0]] * [[1, 2], [3, 4]]")]
        [InlineData("[[1, 2], [3, 4]] ^ 2 - [[0, 1], [1, 0]] ^ 2")]
        [InlineData("transpose(A) * transpose(B) + transpose(C) * transpose(A)")]
        [InlineData("transpose(B) * transpose(A) + transpose(A) * transpose(C)")]
        [InlineData("transpose(A) * transpose(B) - transpose(C) * transpose(A)")]
        [InlineData("transpose(A) * transpose(B) - transpose(B) * transpose(A)")]
        [InlineData("transpose(A) * transpose(B) + transpose(B) * transpose(A)")]
        [InlineData("transpose(A) ^ 2 - transpose(B) ^ 2")]
        [InlineData("transpose(A) ^ 4 - transpose(B) ^ 2")]
        [InlineData("transpose(A) ^ 2 - 4")]
        [InlineData("transpose(A) ^ 2 - x ^ 2")]
        // Not x ^ 2 itself: at x = 0 the expression evaluates to a negated matrix not carried out.
        [InlineData("(x + 1) ^ 2 - transpose(A) ^ 2")]
        [InlineData("transpose(A) ^ 4 - transpose(A) ^ 2")]
        [InlineData("transpose(A) ^ 2 * transpose(B) ^ 2")]
        [InlineData("x ^ 2 * transpose(A) ^ 2")]
        [InlineData("transpose(A) + transpose(A) * transpose(B)")]
        [InlineData("transpose(A) + transpose(B) * transpose(A)")]
        [InlineData("transpose(A) - transpose(A) * transpose(B)")]
        [InlineData("transpose(A) * transpose(B) - transpose(A)")]
        [InlineData("transpose(A) * x + transpose(A) * transpose(B)")]
        [InlineData("transpose(B) * transpose(A) + transpose(A) * transpose(C) + transpose(D)")]
        [InlineData("transpose(B) * transpose(A) * transpose(C) + transpose(D) * transpose(A) + x")]
        [InlineData("transpose(A) * x + transpose(A) * y + transpose(A) * transpose(B)")]
        [InlineData("transpose(X) * transpose(A) * transpose(Y) + transpose(Z) * transpose(A) * transpose(W) + transpose(A)")]
        public void AFactorizationKeepsTheValue(string expr)
        {
            AssertSameValue(expr, expr.ToEntity().Factorize());
            AssertSameValue(expr, expr.ToEntity().Simplify());
        }

        // A factor on the same side of every term still comes out, to that side.
        [Theory]
        [InlineData("transpose(A) * transpose(B) + transpose(A) * transpose(C)")]
        [InlineData("transpose(B) * transpose(A) + transpose(C) * transpose(A)")]
        [InlineData("transpose(B) * transpose(A) - transpose(C) * transpose(A)")]
        [InlineData("transpose(A) * transpose(X) + transpose(B) * transpose(X)")]
        [InlineData("transpose(A) * transpose(B) + transpose(A) * transpose(C) + transpose(A) * transpose(D)")]
        [InlineData("transpose(B) * transpose(A) + transpose(C) * transpose(A) + transpose(D) * transpose(A)")]
        [InlineData("transpose(A) * x + transpose(A) * y")]
        [InlineData("x * transpose(A) + x * transpose(B)")]
        // A bare name is a number, and commutes with a matrix.
        [InlineData("transpose(A) + transpose(A) * x")]
        [InlineData("x * transpose(A) + transpose(B) * x")]
        [InlineData("transpose(A) * x + y * transpose(A)")]
        [InlineData("transpose(A) * B + C * transpose(A)")]
        public void ACommonFactorOnOneSideComesOut(string expr)
        {
            var factored = expr.ToEntity().Factorize();
            Assert.IsType<Entity.Mulf>(factored);
            AssertSameValue(expr, factored);
        }
    }
}
