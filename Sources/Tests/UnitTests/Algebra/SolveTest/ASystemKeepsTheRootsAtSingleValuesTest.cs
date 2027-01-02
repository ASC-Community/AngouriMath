//
// Copyright (c) 2019-2027 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// At a single value of one unknown an equation can have roots in the other that it has nowhere else: every <c>y</c> is one of
    /// <c>sqrt(x y) = 0</c> at <c>x = 0</c>, and every <c>y &gt;= 0</c> one of <c>sqrt(x^2 + y^2) = x + y</c>. A system lost its solutions there.
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ASystemKeepsTheRootsAtSingleValuesTest
    {
        [Theory]
        [InlineData("sqrt(x * y)", "abs(x - y) - 4", "-4, 0; 0, -4; 0, 4; 4, 0")]
        [InlineData("sqrt(x^2 + y^2) - x - y", "(x - y)^2 - 4", "0, 2; 2, 0")]
        [InlineData("sqrt(x^2 + y^2) - x - y", "x + 2 * y - 4", "0, 2; 4, 0")]
        [InlineData("sqrt((x - 1) * (x - 2) * y)", "x - y - 4", "1, -3; 2, -2; 4, 0")]
        [InlineData("e^(x * y) - 1", "x^2 + y^2 - 1", "-1, 0; 0, -1; 0, 1; 1, 0")]
        [InlineData("x^y - 1", "x + y - 1", "-1, 2; 1, 0")]
        [InlineData("x^y - 1", "y^2 - 4", "-1, -2; -1, 2; 1, -2; 1, 2")]
        // (x - 1) / (y - 1) = 0 has no root in y but at x = 1, where the other equation leaves -1.
        [InlineData("x^2 * y^2 - x^2", "(x - 1) / (y - 1)", "1, -1")]
        [InlineData("sqrt(x * y)", "x * (y - 1) / (y - 1) - 1", "1, 0")]
        [InlineData("arctan(x * y)", "x - y", "0, 0")]
        public void EachRowIsGivenOnce(string one, string other, string rows)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solved = MathS.Equations(one.ToEntity(), other.ToEntity()).Solve("x", "y")!;
            var found = Enumerable.Range(0, solved.RowCount)
                .Select(row => (Text(solved[row, 0]), Text(solved[row, 1])))
                .OrderBy(row => row.Item1).ThenBy(row => row.Item2);
            Assert.Equal(rows, string.Join("; ", found.Select(row => System.FormattableString.Invariant($"{row.Item1}, {row.Item2}"))));

            static double Text(Entity value) => System.Math.Round(((Number.Real)value.Evaled).EDecimal.ToDouble(), 9) + 0.0;
        }

        // Each has a line of solutions or a part of one, as (x, 0) for every x in the first, or a family of them, as (-1, 2 n) where x is -1,
        // which is not found: some of the solutions are not given as all of them.
        [Theory]
        [InlineData("y * (x - 1)", "sqrt(x^2 + y^2) - abs(x)")]
        [InlineData("y * ln(x)", "sqrt(x^2 + y^2) - abs(x)")]
        [InlineData("x - 2", "x * abs(y) - y * abs(x)")]
        [InlineData("x * abs(y) - y * abs(x)", "y - x^2 + 6")]
        [InlineData("sgn(x) + 1", "x^y - 1")]
        [InlineData("x + 1", "x^y - 1")]
        [InlineData("floor(x) - y", "x^2 - y^2")]
        [InlineData("floor(x) - y", "x - y")]
        [InlineData("floor(x)", "sin(x * y)")]
        [InlineData("sqrt(x^2 + y^2) - x + y", "sin(pi * x)")]
        public void ALineOfSolutionsIsNotLeftOut(string one, string other)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            Assert.Null(MathS.Equations(one.ToEntity(), other.ToEntity()).Solve("x", "y"));
        }

        // abs(y) = y at x = 0, where y is -1/a: not 0 alone, but each negative a.
        [Theory]
        [InlineData("-3", 2)]
        [InlineData("3", 1)]
        public void AConditionOnALetterThatHoldsOverARangeIsNotReadAsFalse(string a, int count)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solved = MathS.Equations("sqrt(x^2 + y^2) - x - y", "x - a * y - 1").Solve("x", "y")!;
            var rows = Enumerable.Range(0, solved.RowCount)
                .Select(row => (X: solved[row, 0].Substitute("a", a.ToEntity()).Evaled, Y: solved[row, 1].Substitute("a", a.ToEntity()).Evaled))
                .Where(row => row.X is Number.Real { IsFinite: true } && row.Y is Number.Real { IsFinite: true }).ToList();
            Assert.Equal(count, rows.Count);
            Assert.Contains(rows, row => row.X == (Entity)1 && row.Y == (Entity)0);
            if (count == 2)
                Assert.Contains(rows, row => row.X == (Entity)0 && row.Y == "1/3".ToEntity().Evaled);
        }

        // x y is 2 pi n for each n but 0, or pi + 2 pi n, and the first family was lost.
        [Fact]
        public void TwoFamilies()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            Assert.Equal(2, MathS.Equations("sin(x * y)", "x^2 * y - 1").Solve("x", "y")!.RowCount);
        }
    }
}
