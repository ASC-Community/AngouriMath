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
using Domain = AngouriMath.Core.Domain;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a range of solutions, which one factor or the terms left after others cancel give, holds only numbers at
    /// which the whole equation has a real value, and a row of a system is where each of its equations has one.
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARangeOfRealSolutionsIsWhereTheEquationIsRealTest
    {
        private static bool Has(Set solved, string point) => (bool)Assert.IsType<Entity.Boolean>(point.ToEntity().In(solved).Evaled);

        [Theory]
        [InlineData("(abs(x) - x) * sqrt(5 - x) = 0", "0 1 5", "-1 51/10 6")]
        [InlineData("(abs(x) - x) * ln(x) = 0", "1/10 1 7", "-1 0")]
        [InlineData("sqrt(abs(x)^2 - x^2) * ln(x) = 0", "1/10 1 7", "-1 0")]
        [InlineData("0 * ln(x) = 0", "1/10 1 7", "-1 0")]
        [InlineData("0 * ln(x) / (x - 2) = 0", "1/10 1 7", "-1 0 2")]
        [InlineData("sqrt(x)^2 = x", "0 1/10 7", "-1 -1/10")]
        [InlineData("(abs(x) - x) * sqrt(5 - x) = 0 and x > 1", "2 5", "0 1 6")]
        public void ThePointsOutsideAreNoSolutions(string equation, string members, string others)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = equation.ToEntity().Solve("x")!;
            Assert.All(members.Split(' '), point => Assert.True(Has(solved, point), $"{point} in {solved}"));
            Assert.All(others.Split(' '), point => Assert.False(Has(solved, point), $"{point} in {solved}"));
            if (equation.Contains("and"))
                return;
            var sides = equation.Split('=');
            solved = MathS.SolveEquation($"{sides[0]} - ({sides[1]})", "x");
            Assert.All(members.Split(' '), point => Assert.True(Has(solved, point), $"{point} in {solved}"));
            Assert.All(others.Split(' '), point => Assert.False(Has(solved, point), $"{point} in {solved}"));
        }

        [Theory]
        [InlineData("x / x = 1", Domain.Real, "{ x : not x = 0 and x in CC }")]
        [InlineData("x - x = 0", Domain.Real, "CC")]
        [InlineData("abs(x) = x", Domain.Real, "[0; +oo)")]
        [InlineData("0 * ln(x) = 0", Domain.Complex, "{ x : not x = 0 and x in CC }")]
        public void ARangeThatIsRightIsWrittenAsItWas(string equation, Domain codomain, string expected)
        {
            using var _ = MathS.Settings.Codomain.Set(codomain);
            Assert.Equal(expected.ToEntity(), equation.ToEntity().Solve("x"));
        }

        // sqrt(x - 1) is not real at (-sqrt(5), -sqrt(5)), which is a solution over the complex numbers.
        [Theory]
        [InlineData("sqrt(x - 1) * (y - x)", "x * y - 5", "1, 5; 2.236068, 2.236068")]
        [InlineData("sqrt(y) * (x - 1)", "y - x + 2", "2, 0")]
        [InlineData("y * ln(x)", "x^4 - y^4 - 1", "1, 0")]
        [InlineData("sqrt(x - y) * (y - 1)", "x + y - 1", "0.5, 0.5")]
        [InlineData("x^(1/3) + y", "y - 2", "-8, 2")]
        [InlineData("sqrt(x - 1) * (y - x)", "x^2 + y^2", "")]
        public void ARowIsWhereEachEquationIsReal(string one, string other, string rows)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = MathS.Equations(one.ToEntity(), other.ToEntity()).Solve("x", "y");
            var found = Enumerable.Range(0, solved?.RowCount ?? 0).Select(row => (X: Value(solved![row, 0]), Y: Value(solved[row, 1]))).OrderBy(row => row.X);
            Assert.Equal(rows, string.Join("; ", found.Select(row => System.FormattableString.Invariant($"{row.X}, {row.Y}"))));

            static double Value(Entity entry) => System.Math.Round(((Number.Real)entry.Evaled).EDecimal.ToDouble(), 6) + 0.0;
        }
    }
}
