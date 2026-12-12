//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Extensions;
using System.Linq;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a system's rows are real: the solver answered the rows it finds over the
    /// complex numbers whatever the codomain, as a root of one equation is not.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2908">#2908</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARealSystemHasRealRowsTest
    {
        private static Entity.Matrix? Solve(params string[] equations)
            => MathS.Equations(equations.Select(e => e.ToEntity()).ToArray()).Solve("x", "y");

        private static void AssertRows(Entity.Matrix? solved, params (string X, string Y)[] rows)
        {
            Assert.NotNull(solved);
            Assert.Equal(rows.Length, solved!.RowCount);
            foreach (var (x, y) in rows)
                Assert.Contains(Enumerable.Range(0, solved.RowCount), row =>
                    (solved[row, 0] - x.ToEntity()).Simplify() == 0 && (solved[row, 1] - y.ToEntity()).Simplify() == 0);
        }

        /// <summary>
        /// The line <c>x + y = 2</c> is <c>sqrt(2)</c> from the origin, so it misses the unit
        /// circle: both rows go through <c>sqrt(-2)</c>, and the answer is none, which a system
        /// says with <see langword="null"/>.
        /// </summary>
        [Fact]
        public void Issue2908_ALineMissingTheCircleHasNoRealRow()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Null(Solve("x^2 + y^2 - 1", "x + y - 2"));
        }

        [Fact]
        public void Issue2908_TheComplexCubeRootsOfOneAreDropped()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            AssertRows(Solve("x^3 - 1", "y - x"), ("1", "1"));
        }

        /// <summary>
        /// <c>[t_1, i t_1]</c> is real at <c>t_1 = 0</c> alone, and so is <c>[t_1, -i t_1]</c>:
        /// the one real solution is the origin.
        /// </summary>
        [Fact]
        public void Issue2908_AFamilyRealAtOnePointIsThatPoint()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            AssertRows(Solve("x^2 + y^2", "x^3 + x * y^2"), ("0", "0"));
        }

        /// <summary>
        /// The three real roots of <c>x^3 - 3x + 1</c> are each written through <c>sqrt(-2187)</c>,
        /// and are kept; an odd root of a negative number is real, and is kept.
        /// </summary>
        [Theory]
        [InlineData("x^3 - 3x + 1", 3)]
        [InlineData("x^3 + 8", 1)]
        public void Issue2908_ARealRowWrittenThroughNonRealNumbersIsKept(string equation, int rows)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = Solve(equation, "y - x");
            Assert.NotNull(solved);
            Assert.Equal(rows, solved!.RowCount);
        }

        /// <summary>A family real at every value of its parameter is kept as it is.</summary>
        [Fact]
        public void Issue2908_AFamilyRealEverywhereIsKept()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = MathS.Equations("x + y - 1").Solve("x", "y");
            Assert.NotNull(solved);
            Assert.Equal(1, solved!.RowCount);
            Assert.NotEmpty(solved[0, 1].Vars);
        }

        /// <summary>
        /// <c>x = y^3</c> is <c>[t_1, t_1^(1/3)]</c> and the two rows through the complex cube
        /// roots of 1, each real at <c>t_1 = 0</c> alone, which is the row <c>[0, 0]</c>.
        /// </summary>
        [Fact]
        public void Issue2908_AFamilyThroughAComplexCubeRootOfOneIsItsRealMember()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = MathS.Equations("x - y^3").Solve("x", "y");
            Assert.NotNull(solved);
            Assert.Equal(2, solved!.RowCount);
            Assert.Equal(new Entity[] { Entity.Number.Integer.Zero, Entity.Number.Integer.Zero }, new[] { solved[1, 0], solved[1, 1] });
        }

        /// <summary>Over the complex numbers each row is answered, as before.</summary>
        [Fact]
        public void Issue2908_OverTheComplexNumbersEveryRowIsKept()
        {
            Assert.Equal(2, Solve("x^2 + y^2 - 1", "x + y - 2")!.RowCount);
            Assert.Equal(3, Solve("x^3 - 1", "y - x")!.RowCount);
            Assert.Equal(3, Solve("x^2 + y^2", "x^3 + x * y^2")!.RowCount);
        }
    }
}
