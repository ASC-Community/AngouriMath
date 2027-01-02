//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// An underdetermined system lost the solutions where the coefficient it divided by was zero.
    /// <c>x y - x</c> for <c>x, y</c> was <c>[[t_1, t_1 / t_1]]</c>: solving for <c>y</c> divided by
    /// <c>x</c>, and every solution with <c>x = 0</c> was left out, as was the family's own point at
    /// <c>t_1 = 0</c>. A factor free of the unknown being solved for is now solved apart, and where
    /// the leading coefficient can be zero the system is solved again with it zero.
    /// https://github.com/asc-community/AngouriMath/issues/2738
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnUnderdeterminedSystemKeepsWhereADivisorIsZeroTest
    {
        private static Matrix? Solve(string[] equations, string[] variables)
            => MathS.Equations(equations.Select(e => e.ToEntity()).ToArray())
                .Solve(variables.Select(v => (Variable)v).ToArray());

        /// <summary>
        /// Whether some row takes the value <paramref name="point"/>: its columns that are a bare
        /// parameter are set from the point, and every other column must then evaluate to it.
        /// </summary>
        private static bool Represents(Matrix solutions, string[] variables, double[] point)
        {
            var unknowns = variables.Select(v => (Variable)v).ToHashSet();
            for (var row = 0; row < solutions.RowCount; row++)
                foreach (var whole in new[] { -1, 0, 1 })
                {
                    var parameters = Enumerable.Range(0, variables.Length)
                        .Where(column => solutions[row, column] is Variable name && !unknowns.Contains(name))
                        .ToDictionary(column => (Variable)solutions[row, column], column => point[column]);
                    var matches = true;
                    for (var column = 0; column < variables.Length && matches; column++)
                    {
                        var value = solutions[row, column];
                        foreach (var (name, at) in parameters)
                            value = value.Substitute(name, at);
                        // An n_1 stands for every whole number, and a few are tried.
                        foreach (var name in value.Vars.Where(name => name.Name.StartsWith("n_")).ToList())
                            value = value.Substitute(name, whole);
                        matches = value.Evaled is Number.Complex { IsNaN: false } number
                            && ((Number.Real)(number - point[column]).Abs()).EDecimal.ToDouble() < 1e-9;
                    }
                    if (matches)
                        return true;
                }
            return false;
        }

        // Each point is a solution, residual 0 by hand, and the first is the one master left out.
        [Theory]
        [InlineData(new[] { "x*y - x" }, new[] { "x", "y" }, new[] { 0.0, 5, 5, 1, 0, 1 })]
        [InlineData(new[] { "x*y - x" }, new[] { "y", "x" }, new[] { 1.0, 5, 5, 0, 1, 0 })]
        [InlineData(new[] { "x*y - 2*x - y + 2" }, new[] { "x", "y" }, new[] { 1.0, 5, 5, 2, 1, 2 })]
        [InlineData(new[] { "x^2*y - x^2" }, new[] { "x", "y" }, new[] { 0.0, 5, 5, 1 })]
        [InlineData(new[] { "x^2 + x*y - x + y - 2" }, new[] { "x", "y" }, new[] { -1.0, 5, 5, -3, -1, 3 })]
        [InlineData(new[] { "x*z + 2*x", "y - 2" }, new[] { "x", "y", "z" }, new[] { 0.0, 2, 5, 5, 2, -2, 0, 2, -2 })]
        [InlineData(new[] { "x*y - x", "2*x*y - 2*x" }, new[] { "x", "y" }, new[] { 0.0, 5, 5, 1 })]
        // No common factor: the leading coefficient x is zero where y is, and then z is free.
        [InlineData(new[] { "x*z + y" }, new[] { "x", "y", "z" }, new[] { 0.0, 0, 5, 2, -4, 2 })]
        [InlineData(new[] { "sin(x)*y - sin(x)" }, new[] { "x", "y" }, new[] { 0.0, 5, 2, 1 })]
        // A square system is eliminated the same way, and lost the same points.
        [InlineData(new[] { "x*y - x", "x + y - 3" }, new[] { "x", "y" }, new[] { 0.0, 3, 2, 1 })]
        [InlineData(new[] { "sqrt(2)*x*y - sqrt(2)*x", "x^2 + y - 4" }, new[] { "x", "y" }, new[] { 0.0, 4, 1.7320508075688772, 1 })]
        [InlineData(new[] { "x*y + x - y/2 - 1/2", "2*x*y + 2*x - y - 1" }, new[] { "x", "y" }, new[] { 0.5, 5, 5, -1 })]
        public void EverySolutionIsInARow(string[] equations, string[] variables, double[] points)
        {
            var solutions = Solve(equations, variables);
            Assert.NotNull(solutions);
            for (var start = 0; start < points.Length; start += variables.Length)
            {
                var point = points.Skip(start).Take(variables.Length).ToArray();
                Assert.True(Represents(solutions!, variables, point), $"({string.Join(", ", point)}) is not in {solutions}");
            }
            // And every row is a solution, wherever it has a value.
            var unknowns = variables.Select(v => (Variable)v).ToHashSet();
            foreach (var at in new[] { 0, 1.37, -2.3 })
                for (var row = 0; row < solutions!.RowCount; row++)
                    foreach (var text in equations)
                    {
                        Entity residual = text.ToEntity();
                        for (var column = 0; column < variables.Length; column++)
                            residual = residual.Substitute(variables[column], solutions[row, column]);
                        foreach (var name in residual.Vars.Where(name => !unknowns.Contains(name) && name.Name.StartsWith("t_")).ToList())
                            residual = residual.Substitute(name, at);
                        if (residual.Vars.Any(name => name.Name.StartsWith("n_")))
                            residual = residual.Substitute(residual.Vars.First(name => name.Name.StartsWith("n_")), 1);
                        var value = Assert.IsAssignableFrom<Number.Complex>(residual.Evaled);
                        if (value.IsNaN && at == 0)
                            continue;
                        Assert.True(((Number.Real)value.Abs()).EDecimal.ToDouble() < 1e-9, $"{residual} in {solutions}");
                    }
        }

        // t_1 / t_1 had no value at t_1 = 0, where the system has a solution. With the common
        // factor solved apart no row divides at all.
        [Theory]
        [InlineData(new[] { "x*y - x" }, new[] { "x", "y" })]
        [InlineData(new[] { "x*y - x" }, new[] { "y", "x" })]
        [InlineData(new[] { "x*y - 2*x - y + 2" }, new[] { "x", "y" })]
        [InlineData(new[] { "x^2 + x*y - x + y - 2" }, new[] { "x", "y" })]
        [InlineData(new[] { "x*z + 2*x", "y - 2" }, new[] { "x", "y", "z" })]
        public void NoRowLosesItsOwnPoint(string[] equations, string[] variables)
        {
            var solutions = Solve(equations, variables);
            Assert.NotNull(solutions);
            Entity all = solutions!;
            foreach (var name in all.Vars.Where(name => name.Name.StartsWith("t_")).ToList())
                all = all.Substitute(name, 0);
            for (var row = 0; row < solutions.RowCount; row++)
                for (var column = 0; column < variables.Length; column++)
                    Assert.False(((Matrix)all)[row, column].Evaled is Number.Complex { IsNaN: true }, $"{solutions}");
        }

        // x = y = pi n as well as x = y = 1; the first was left out.
        [Fact]
        public void APeriodicFactorOfASquareSystemIsKept()
        {
            var solutions = Solve(new[] { "sin(x)*y - sin(x)", "x - y" }, new[] { "x", "y" });
            Assert.NotNull(solutions);
            Assert.Contains(solutions!.Vars, name => name.Name.StartsWith("n_"));
            Assert.True(Represents(solutions, new[] { "x", "y" }, new[] { 1.0, 1 }), $"{solutions}");
        }

        // Every y is a solution at x = 0, and solving for y as 2 pi i n / x cannot say so.
        [Fact]
        public void ARootThatDividesByAnUnknownIsDeclined()
            => Assert.Null(Solve(new[] { "e^(x*y) - 1" }, new[] { "x", "y" }));

        // Over the reals that root is 0 provided not x = 0, and the place it leaves out is solved apart: beside
        // x (x - 1) = 0 the answer was [[1, 0]], without (0, y) for every y.
        [Theory]
        [InlineData(new[] { "e^(x*y) - 1", "x*(x - 1)" }, new[] { 0.0, 5, 1, 0 }, 2)]
        [InlineData(new[] { "e^(x*y) - 1", "x^2 - 4" }, new[] { 2.0, 0, -2, 0 }, 2)]
        [InlineData(new[] { "e^(x*y) - 1" }, new[] { 0.0, 5, 5, 0 }, 2)]
        [InlineData(new[] { "x^y - 1", "2*x + y - 4" }, new[] { 1.0, 2, 2, 0, -1, 6 }, 3)]
        public void ARootLeftOutByItsConditionIsSolvedApartOverTheReals(string[] equations, double[] points, int rows)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solutions = Solve(equations, new[] { "x", "y" });
            Assert.NotNull(solutions);
            Assert.Equal(rows, solutions!.RowCount);
            for (var start = 0; start < points.Length; start += 2)
                Assert.True(Represents(solutions, new[] { "x", "y" }, points.Skip(start).Take(2).ToArray()), $"{solutions}");
        }

        /// <summary>
        /// A root that divides by another unknown is every root where the equation has no solution at a zero of the divisor:
        /// <c>1/x + 1/y = 5</c> has none at <c>x = 0</c> nor at <c>x = 1/5</c>. These were declined for that division. The rows
        /// are the solutions by hand, at n = 0 of a family.
        /// https://github.com/asc-community/AngouriMath/issues/3144
        /// </summary>
        [Theory]
        [InlineData(new[] { "1/x + 1/y - 5", "1/x - 1/y - 1" }, new[] { "x", "y" }, new[] { 1 / 3.0, 0.5 })]
        [InlineData(new[] { "1/x + 1/y - 5", "1/x - 1/y - 1" }, new[] { "y", "x" }, new[] { 0.5, 1 / 3.0 })]
        [InlineData(new[] { "1/x + 1/y - 1/2", "x - 3" }, new[] { "x", "y" }, new[] { 3.0, 6 })]
        [InlineData(new[] { "1/x + 1/y - 0.5", "x - 3" }, new[] { "x", "y" }, new[] { 3.0, 6 })]
        [InlineData(new[] { "2/x + 3/y - 13", "5/x - 4/y + 2" }, new[] { "x", "y" }, new[] { 0.5, 1 / 3.0 })]
        [InlineData(new[] { "1/x + 1/y - 5/6", "1/y + 1/z - 7/12", "1/x + 1/z - 3/4" }, new[] { "x", "y", "z" }, new[] { 2.0, 3, 4 })]
        [InlineData(new[] { "sqrt(x*y) - 3", "x - 9" }, new[] { "x", "y" }, new[] { 9.0, 1 })]
        [InlineData(new[] { "1/x + 1/y - 1/2", "sqrt(x*y) - 5" }, new[] { "x", "y" }, new[] { 10, 2.5, 2.5, 10 })]
        [InlineData(new[] { "a*e^(-5k) - 5", "a - 10" }, new[] { "a", "k" }, new[] { 10, 0.13862943611198906 })]
        [InlineData(new[] { "x*ln(y) - 2", "x - 1" }, new[] { "x", "y" }, new[] { 1, 7.38905609893065 })]
        [InlineData(new[] { "x*e^y - 4", "x - 2" }, new[] { "x", "y" }, new[] { 2, 0.6931471805599453 })]
        public void ARootThatLeavesNoneOutIsTaken(string[] equations, string[] variables, double[] points)
        {
            foreach (var domain in new[] { AngouriMath.Core.Domain.Complex, AngouriMath.Core.Domain.Real })
            {
                using var _ = MathS.Settings.Codomain.Set(domain);
                var solutions = Solve(equations, variables);
                Assert.NotNull(solutions);
                Assert.Equal(points.Length / variables.Length, solutions!.RowCount);
                for (var start = 0; start < points.Length; start += variables.Length)
                    Assert.True(Represents(solutions, variables, points.Skip(start).Take(variables.Length).ToArray()), $"{solutions}");
            }
        }

        /// <summary>
        /// A power of a named base, taken as not 0, is never 0: the roots were <c>log(a, 0) + 2 pi i n / ln(a)</c>, infinities.
        /// https://github.com/asc-community/AngouriMath/issues/3143
        /// </summary>
        [Theory]
        [InlineData("a^x", "{ }")]
        [InlineData("x * a^x", "{ 0 }")]
        [InlineData("(x^2 - 1) * b^(-x)", "{ 1, -1 }")]
        [InlineData("p * (1 + r)^x", "{ }")]
        public void APowerOfANamedBaseIsNeverZero(string equation, string expected)
            => Assert.Equal(expected.ToEntity(), equation.ToEntity().EqualTo(0).Solve("x"));
    }
}
