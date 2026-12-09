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
    /// A system with more equations than unknowns, some of them multiples of others, was refused. The
    /// elimination solved one equation for the last unknown and put the root into the rest, which left
    /// <c>2x - 2x</c>. That still mentions <c>x</c>, solving it for <c>x</c> gave <c>CC</c>, and an unknown
    /// whose equations gave no roots ended the elimination as undecided. An equation that is zero for every
    /// value constrains nothing, and is dropped.
    /// https://github.com/asc-community/AngouriMath/issues/2601
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARedundantEquationConstrainsNothingTest
    {
        private static Matrix? Solve(string[] equations, string[] variables)
            => MathS.Equations(equations.Select(e => e.ToEntity()).ToArray())
                .Solve(variables.Select(v => (Variable)v).ToArray());

        [Theory]
        [InlineData(new[] { "x - y", "2x - 2y", "3x - 3y" }, new[] { "x", "y" }, 1)]
        [InlineData(new[] { "x + 2y - 3", "2x + 4y - 6", "3x + 6y - 9" }, new[] { "x", "y" }, 1)]
        [InlineData(new[] { "x + y + z - 1", "2x + 2y + 2z - 2", "3x + 3y + 3z - 3" }, new[] { "x", "y", "z" }, 2)]
        [InlineData(new[] { "sin(x) - y", "2 sin(x) - 2y", "3 sin(x) - 3y" }, new[] { "x", "y" }, 1)]
        [InlineData(new[] { "x - y", "2x - 2y", "x + y - 2" }, new[] { "x", "y" }, 0)]
        // Was [[0, 0, 0]], one point of a curve of solutions: x = t, y = -t/(1 + t), z = x y.
        [InlineData(new[] { "x y - z", "2 x y - 2 z", "x + y + z" }, new[] { "x", "y", "z" }, 1)]
        public void IsAnsweredAsTheFamilyOfTheRest(string[] equations, string[] variables, int freedom)
        {
            var solutions = Solve(equations, variables);
            Assert.NotNull(solutions);
            Assert.Equal(1, solutions!.RowCount);
            var unknowns = variables.Select(v => (Variable)v).ToHashSet();
            var parameters = solutions.Nodes.OfType<Variable>().Where(v => !unknowns.Contains(v)).Distinct().ToList();
            // As many parameters as the system leaves free: none is lost, and none is made up.
            Assert.Equal(freedom, parameters.Count);
            var samples = new[] { 1.37, -1.7, 2.3, -0.61 };
            foreach (var text in equations)
            {
                Entity residual = text.ToEntity();
                for (var column = 0; column < variables.Length; column++)
                    residual = residual.Substitute(variables[column], solutions[0, column]);
                for (var shift = 0; shift < samples.Length; shift++)
                {
                    var pinned = residual;
                    for (var i = 0; i < parameters.Count; i++)
                        pinned = pinned.Substitute(parameters[i], samples[(shift + i) % samples.Length]);
                    var value = Assert.IsAssignableFrom<Number.Complex>(pinned.Evaled);
                    Assert.True(((Number.Real)value.Abs()).EDecimal.ToDouble() < 1e-9, $"{residual} at {pinned} is {value}");
                }
            }
        }

        // A copy dropped is not an inconsistency dropped: 0 = 1 is left after x = y, and there is no solution.
        [Theory]
        [InlineData(new[] { "x - y", "2x - 2y", "x - y - 1" }, new[] { "x", "y" })]
        [InlineData(new[] { "x + y + z - 1", "2x + 2y + 2z - 2", "x + y + z - 2" }, new[] { "x", "y", "z" })]
        [InlineData(new[] { "sin(x) - y", "2 sin(x) - 2y", "sin(x) - y - 1" }, new[] { "x", "y" })]
        public void AnInconsistentOneStillHasNoSolution(string[] equations, string[] variables)
            => Assert.Null(Solve(equations, variables));

        // A term whose coefficient cancels without being written 0 constrains nothing either. Eliminating
        // y from a x + a y = 1 left x + y = 2 as x + (1 - a x)/a - 2, solved for x by dividing by
        // 1 - a/a: the row was no number for any a, and was answered.
        // https://github.com/asc-community/AngouriMath/issues/2825
        [Theory]
        [InlineData(new[] { "a*x + a*y - 1", "x + y - 2" }, new[] { "x", "y" })]
        [InlineData(new[] { "a*x + a*y + a*z - 1", "x + y + z - 2", "x - y" }, new[] { "x", "y", "z" })]
        [InlineData(new[] { "b*x + b*y - b + 1", "a*x/b + a*y/b" }, new[] { "x", "y" })]
        // y + z = a and y + z = -1
        [InlineData(new[] { "x*(y + z + 1) - 1", "y + z - a", "y + z + 1 + b*(y + z - a)" }, new[] { "x", "y", "z" })]
        // the third is a times the second plus 1/x: the coefficient that cancels is over a denominator in x
        [InlineData(new[] { "x*(c*x + y + z + 2) - 1", "b*y + b*z + x - a", "a*b*y + a*b*z + a*x - a^2 + c*x + y + z + 2" }, new[] { "x", "y", "z" })]
        public void Issue2825_ACancelledCoefficientLeavesNoSolution(string[] equations, string[] variables)
            => Assert.Null(Solve(equations, variables));

        [Theory]
        // x = -1, y = 3, z = -2 for every a other than 0 and 1
        [InlineData(new[] { "a*y + a*z - a", "a*x + a*y + a*z - x - 1", "y + 2*z - x" }, new[] { "x", "y", "z" }, new[] { -1.0, 3, -2 })]
        // x = 1, y = 1 for every a other than 0
        [InlineData(new[] { "a*x + a*y - 2*a", "x - y" }, new[] { "x", "y" }, new[] { 1.0, 1 })]
        public void Issue2825_ACancelledCoefficientIsNotDividedBy(string[] equations, string[] variables, double[] expected)
            => AreTheRow(equations, variables, expected);

        // The third equation is the sum of the first two, so x is free. Eliminating left an equation in x whose
        // coefficient Simplify does not show to be zero, -3 + ((3 a c^2 - a^3)/c - a^2 + a (3 - 3c) + 3c)/(a + c) + a^2/c,
        // and the row was NaN for every a and c.
        [Fact]
        public void Issue2825_ACoefficientSimplifyMissesIsTakenOut()
        {
            var equations = new[] { "a^2*x + a*c*y + c*z - c", "c*y - 3*x - z", "a^2*x + a*c*y + c*y + c*z - c - 3*x - z" };
            var variables = new[] { "x", "y", "z" };
            var solutions = Solve(equations, variables);
            Assert.NotNull(solutions);
            Assert.Equal(1, solutions!.RowCount);
            var unknowns = variables.Select(v => (Variable)v).ToHashSet();
            var parameter = Assert.Single(solutions.Nodes.OfType<Variable>().Where(v => !unknowns.Contains(v) && v.Name != "a" && v.Name != "c").Distinct());
            foreach (var (a, c, t) in new[] { (1.37, 0.61, 2.23), (-0.83, 1.91, -1.13) })
                foreach (var text in equations)
                {
                    Entity residual = text.ToEntity();
                    for (var column = 0; column < variables.Length; column++)
                        residual = residual.Substitute(variables[column], solutions[0, column]);
                    var value = Assert.IsAssignableFrom<Number.Complex>(residual.Substitute("a", a).Substitute("c", c).Substitute(parameter, t).Evaled);
                    Assert.True(((Number.Real)value.Abs()).EDecimal.ToDouble() < 1e-9, $"{text} leaves {value}");
                }
        }

        private static void AreTheRow(string[] equations, string[] variables, double[] expected)
        {
            var solutions = Solve(equations, variables);
            Assert.NotNull(solutions);
            Assert.Equal(1, solutions!.RowCount);
            foreach (var a in new[] { 1.37, -0.61, 2.23 })
                for (var column = 0; column < variables.Length; column++)
                {
                    var value = Assert.IsAssignableFrom<Number.Complex>(solutions[0, column].Substitute("a", a).Evaled);
                    Assert.True(((Number.Real)(value - expected[column]).Abs()).EDecimal.ToDouble() < 1e-9,
                        $"{variables[column]} = {solutions[0, column]} is {value} at a = {a}, not {expected[column]}");
                }
        }
    }
}
