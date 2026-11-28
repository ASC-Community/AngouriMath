//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// Where rounding reached an exact system solve, a row came out a little off. A row off by a residual of rationals
    /// that every digit evaluated reads as zero was answered, and a row off by a small part of its terms was dropped as
    /// none. Each must be answered as all of the rows or none.
    /// https://github.com/asc-community/AngouriMath/issues/2634
    /// https://github.com/asc-community/AngouriMath/issues/2635
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARoundedRowIsDeclinedNotAnsweredTest
    {
        private static void EveryRowHolds(Entity[] equations, Matrix solutions, int count)
        {
            Assert.Equal(count, solutions.RowCount);
            for (var row = 0; row < solutions.RowCount; row++)
                foreach (var equation in equations)
                {
                    var residual = equation.Substitute("x", solutions[row, 0]).Substitute("y", solutions[row, 1]);
                    var enclosure = AngouriMath.Numerics.PreciseEvaluation.Of(residual, 400);
                    Assert.True(enclosure is { } value
                        && value.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-60")) <= 0
                        && value.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-60")) <= 0,
                        $"row {row} leaves {residual.Evaled} in {equation}");
                    // A row of rationals is checked exactly: within 1e-217 of a solution is not one.
                    if (solutions[row, 0] is Number.Rational && solutions[row, 1] is Number.Rational)
                        Assert.Equal(Number.Integer.Zero, residual.InnerSimplified);
                }
        }

        [Theory]
        [InlineData(3, 2, 1, 190, "1", "-")]
        [InlineData(3, 2, 1, 190, "3", "+")]
        [InlineData(2, 1, 1, 150, "1", "-")]
        [InlineData(2, 1, 1, 200, "1", "+")]
        public void APellSystemAtAHighPower(int d, int u, int w, int n, string c, string sign)
        {
            System.Numerics.BigInteger p = 1, q = 0;
            for (var i = 0; i < n; i++)
                (p, q) = (p * u + q * w * d, p * w + q * u);
            var equations = new[] { $"y^2 - {d}".ToEntity(), $"x^2 + ({p} {sign} {q} * y) * x - {c}".ToEntity() };
            if (MathS.Equations(equations).Solve("x", "y") is { } solutions)
                EveryRowHolds(equations, solutions, 4);
        }

        [Theory]
        [InlineData(45, "1")]
        [InlineData(45, "-3")]
        [InlineData(60, "2")]
        public void ASumAndAProduct(int digits, string c)
        {
            var s = System.Numerics.BigInteger.Pow(10, digits) + 7;
            var equations = new[] { $"x * y - ({c})".ToEntity(), $"x + y - {s}".ToEntity() };
            if (MathS.Equations(equations).Solve("x", "y") is { } solutions)
                EveryRowHolds(equations, solutions, 2);
        }

        // Still answered where nothing rounds.
        [Theory]
        [InlineData(10, "1")]
        [InlineData(20, "-3")]
        public void ASumAndAProductOfModestSize(int digits, string c)
        {
            var s = System.Numerics.BigInteger.Pow(10, digits) + 7;
            var equations = new[] { $"x * y - ({c})".ToEntity(), $"x + y - {s}".ToEntity() };
            var solutions = Assert.IsAssignableFrom<Matrix>(MathS.Equations(equations).Solve("x", "y"));
            EveryRowHolds(equations, solutions, 2);
        }
    }
}
