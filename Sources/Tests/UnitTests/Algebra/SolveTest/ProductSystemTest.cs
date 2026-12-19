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

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Systems with an equation that is a product in more than one unknown, which the
    /// elimination solved for one unknown as if the other factors were not zero: <c>x y = 0</c>
    /// for <c>y</c> is <c>0</c>, and the branch <c>x = 0</c> was lost. Each is now solved once
    /// for each factor.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2128">#2128</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ProductSystemTest
    {
        private static Entity.Matrix? Solve(params string[] equations)
            => MathS.Equations(equations.Select(e => e.ToEntity()).ToArray()).Solve("x", "y");

        /// <summary>
        /// Each row satisfies each equation, at several values of what is left in it: an
        /// integer parameter at whole numbers, anything else at values of both signs.
        /// </summary>
        private static void EveryRowHolds(Entity.Matrix solutions, params string[] equations)
        {
            for (var row = 0; row < solutions.RowCount; row++)
                foreach (var equation in equations)
                {
                    var residual = equation.ToEntity().Substitute("x", solutions[row, 0]).Substitute("y", solutions[row, 1]);
                    foreach (var at in new[] { -1, 0, 2 })
                    {
                        var pinned = residual;
                        foreach (var symbol in residual.Vars.ToList())
                            pinned = pinned.Substitute(symbol, symbol.Name.StartsWith("n_") ? at : at + 0.3);
                        var value = Assert.IsAssignableFrom<Entity.Number.Complex>(pinned.Evaled);
                        Assert.True(((Entity.Number.Real)value.Abs()).EDecimal.ToDouble() < 1e-9, $"{equation} at row {row}, {at}: {value}");
                    }
                }
        }

        private static bool HasRow(Entity.Matrix solutions, string x, string y)
            => Enumerable.Range(0, solutions.RowCount).Any(row =>
                (solutions[row, 0] - x).Simplify() == 0 && (solutions[row, 1] - y).Simplify() == 0);

        /// <summary>
        /// The branch the elimination lost: <c>(0, 1)</c> for the first two, where <c>x</c> is
        /// zero, and <c>(1, e)</c> for the third, where <c>x - 1</c> is. The first has two rows,
        /// <c>(0, 1)</c> and <c>(pi / 2 + 2 pi n, 0)</c>: it had three while <c>sin(x) = 1</c> listed
        /// <c>pi / 2</c> and <c>pi - pi / 2</c>, one root twice
        /// (https://github.com/asc-community/AngouriMath/issues/2581).
        /// </summary>
        [Theory]
        [InlineData("x * y", "sin(x) + y - 1", 2, "0", "1")]
        [InlineData("x * y", "y - cos(x)", 3, "0", "1")]
        [InlineData("(x - 1) * (y - 2)", "e^x - y", 2, "1", "e")]
        // Over the complex numbers e^x = 2 is a family, its whole parameter free in the row.
        // https://github.com/asc-community/AngouriMath/issues/2319
        [InlineData("(x - 1) * (y - 2)", "e^x - y", 2, "ln(2) + 2 * pi * i * n_1", "2")]
        public void EachFactorIsABranch(string first, string second, int rows, string x, string y)
        {
            var solutions = Solve(first, second);
            Assert.NotNull(solutions);
            Assert.Equal(rows, solutions!.RowCount);
            Assert.True(HasRow(solutions, x, y), $"({x}, {y}) is not among {solutions}");
            EveryRowHolds(solutions, first, second);
        }

        /// <summary>
        /// <c>x e^y = 0</c> and <c>x^2 y = 0</c> hold wherever <c>x</c> is zero, which was
        /// answered as the one point <c>(0, 0)</c>.
        /// </summary>
        [Fact]
        public void ABranchThatLeavesAnUnknownFreeIsAFamily()
        {
            var solutions = Solve("x * e^y", "x^2 * y");
            Assert.NotNull(solutions);
            Assert.Contains(Enumerable.Range(0, solutions!.RowCount),
                row => solutions[row, 0] == 0 && solutions[row, 1] is Entity.Variable);
            EveryRowHolds(solutions, "x * e^y", "x^2 * y");
        }

        /// <summary>
        /// The branch <c>x = 0</c> of <c>x ln(y) = 0</c> with <c>x = y</c> is <c>(0, 0)</c>,
        /// where <c>ln(0)</c> is not a number and the product is not zero.
        /// </summary>
        [Fact]
        public void AFactorZeroWhereAnotherIsUndefinedIsNoSolution()
        {
            var solutions = Solve("x * ln(y)", "x - y");
            Assert.NotNull(solutions);
            Assert.Equal(1, solutions!.RowCount);
            Assert.True(HasRow(solutions, "1", "1"));
        }

        /// <summary>
        /// A branch can leave an unknown that no equation mentions, and so can a caller. It is
        /// a parameter, as in a system with fewer equations than unknowns; the elimination had
        /// no equation to take it from and answered nothing.
        /// </summary>
        [Fact]
        public void AnUnknownNoEquationMentionsIsAParameter()
        {
            var solutions = Solve("x - 1", "x^2 - 1");
            Assert.NotNull(solutions);
            Assert.Equal(1, solutions!.RowCount);
            Assert.Equal(Entity.Number.Integer.Create(1), solutions[0, 0]);
            Assert.IsType<Entity.Variable>(solutions[0, 1]);
        }

        /// <summary>
        /// A branch whose equations leave an unknown that none of them mentions once another is
        /// eliminated: <c>x, x, x + y + z - 1</c>, solved for <c>z</c> first, leaves <c>x, x</c> in
        /// <c>x</c> and <c>y</c>. That was answered as no solutions, and <c>x y, x z, x + y + z - 1</c>
        /// came back as three points without the line <c>x = 0, y + z = 1</c>, in that order of the
        /// unknowns only. Each system is solved in every order of its unknowns, and every point
        /// listed must be in the answer, the ones on a family at a value of its parameters.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2907">#2907</a>
        /// </summary>
        [Theory]
        [InlineData("x; x; x + y + z - 1", "x y z", "0 3/10 7/10")]
        [InlineData("x * y; x * z; x + y + z - 1", "x y z", "0 3/10 7/10; 1 0 0")]
        [InlineData("(x - 1) * (y - 2); (x - 1) * (z - 3); x + y + z - 7", "x y z", "1 5/2 7/2; 2 2 3")]
        [InlineData("(x - 1) * y; (x - 1) * z; y + z - 1", "x y z", "1 3/10 7/10")]
        [InlineData("x * (y - z); x * (y + z - 2); x + y + z - 2", "x y z", "0 1/2 3/2")]
        [InlineData("(x - 1) * (y - 1); (x - 1) * (z - 1); (x - 1) * (w - 1); y + z + w - 3", "x y z w", "1 1/2 1/4 9/4; 5/8 1 1 1")]
        [InlineData("(y - 2) * (y + 2); -x - y - 2 * z + 2; (y - 2) * (-x + 2 * y + z - 2)", "x y z", "-3/4 2 3/8; -8/3 -2 10/3")]
        public void Issue2907_AFamilyInABranchIsKeptInEveryOrder(string system, string unknowns, string points)
        {
            var equations = system.Split(';').Select(equation => equation.ToEntity()).ToArray();
            var names = unknowns.Split(' ');
            var expected = points.Split(';').Select(point => point.Trim().Split(' ').Select(value => value.ToEntity()).ToArray()).ToList();
            foreach (var order in Orders(names.Length))
            {
                var vars = order.Select(index => (Entity.Variable)names[index]).ToArray();
                var solutions = MathS.Equations(equations).Solve(vars);
                Assert.NotNull(solutions);
                foreach (var point in expected)
                    Assert.True(Enumerable.Range(0, solutions!.RowCount).Any(row => Reaches(solutions, row, order.Select(index => point[index]).ToArray())),
                        $"({string.Join(", ", (object[])point)}) is not among {solutions} for {string.Join(", ", (object[])vars)}");
                for (var row = 0; row < solutions!.RowCount; row++)
                    foreach (var equation in equations)
                    {
                        var residual = equation;
                        for (var column = 0; column < vars.Length; column++)
                            residual = residual.Substitute(vars[column], solutions[row, column]);
                        foreach (var symbol in residual.Vars.ToList())
                            residual = residual.Substitute(symbol, "13/10");
                        Assert.Equal(Entity.Number.Integer.Zero, residual.Simplify());
                    }
            }
        }

        /// <summary>
        /// The branch <c>x = 0</c> of <c>x y z = 0</c> left <c>ln(y) + 2x + y - ln(2) - 4</c> to be
        /// solved for <c>y</c> before <c>x</c> was 0, which is not solved, and the branch was
        /// answered as having no solutions. It is <c>y + ln(y) = ln(2) + 4</c>, so
        /// <c>y = W(2 e^4)</c> and <c>z = 3 - y</c> (mpmath, 40 digits). The branch <c>z = 0</c> is
        /// <c>(1, 2, 0)</c> at <c>n_1 = -1</c> and <c>(2.5936.., 0.4063.., 0)</c> at <c>n_1 = 0</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3022">#3022</a>
        /// </summary>
        [Fact]
        public void Issue3022_TheBranchOfAFactorInAnUnknownSolvedLaterIsKept()
        {
            var equations = new Entity[] { "x y z", "x + y + z - 3", "ln(y) + x - z - ln(2) - 1" };
            var solutions = MathS.Equations(equations).Solve("x", "y", "z");
            Assert.NotNull(solutions);
            static double Part(Entity value) => ((Entity.Number.Complex)value.Evaled).RealPart.EDecimal.ToDouble();
            var expected = new[]
            {
                new[] { 0, 3.4537008223267778779, -0.4537008223267778779 },
                new[] { 1d, 2, 0 },
                new[] { 2.5936242600400400923, 0.4063757399599599077, 0 },
            };
            foreach (var point in expected)
                Assert.True(Enumerable.Range(0, solutions!.RowCount).Any(row => new[] { 0, -1 }.Any(n =>
                    Enumerable.Range(0, 3).All(column =>
                    {
                        var value = solutions[row, column].Substitute("n_1", n);
                        if (value is Entity.Providedf(var bare, var condition))
                        {
                            if (condition.Evaled is not Entity.Boolean { Value: true })
                                return false;
                            value = bare;
                        }
                        return value.Evaled is Entity.Number.Complex number && number.ImaginaryPart.EDecimal.ToDouble() == 0
                            && System.Math.Abs(Part(value) - point[column]) < 1e-12;
                    }))), $"({string.Join(", ", point)}) is not among {solutions}");
        }

        /// <summary>
        /// Another unknown is eliminated first only where an equation holds it alone, which none
        /// here does. Trying every unknown first gave, over the reals, seven rows each within
        /// <c>2e-8</c> of the solution <c>(1/2, 2/3, -1)</c> and none of them it. Whatever is
        /// answered holds; master declines it, and so does this.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3022">#3022</a>
        /// </summary>
        [Fact]
        public void Issue3022_GuessesAtAMultipleRootInAnotherOrderAreNotAnswered()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solutions = MathS.Equations(new Entity[] { "ln(y) + x - z - (ln(2/3) + 3/2)", "x*y*z + 1/3", "sqrt(x) + y*z - (-2/3 + sqrt(2)/2)" }).Solve("x", "y", "z");
            if (solutions is null)
                return;
            for (var row = 0; row < solutions.RowCount; row++)
                foreach (var equation in new Entity[] { "ln(y) + x - z - (ln(2/3) + 3/2)", "x*y*z + 1/3", "sqrt(x) + y*z - (-2/3 + sqrt(2)/2)" })
                {
                    var residual = equation.Substitute("x", solutions[row, 0]).Substitute("y", solutions[row, 1]).Substitute("z", solutions[row, 2]);
                    Assert.True(((Entity.Number.Real)((Entity.Number.Complex)residual.Evaled).Abs()).EDecimal.ToDouble() < 1e-20, $"{equation} at row {row}: {residual.Evaled}");
                }
        }

        /// <summary>Every order of <paramref name="count"/> indices.</summary>
        private static System.Collections.Generic.IEnumerable<int[]> Orders(int count)
            => count == 1
                ? new[] { new[] { 0 } }
                : Orders(count - 1).SelectMany(rest => Enumerable.Range(0, count).Select(at =>
                    rest.Take(at).Append(count - 1).Concat(rest.Skip(at)).ToArray()));

        /// <summary>
        /// Whether <paramref name="row"/> is <paramref name="point"/> at some value of its
        /// parameters, each of which is the whole of one entry.
        /// </summary>
        private static bool Reaches(Entity.Matrix solutions, int row, Entity[] point)
        {
            var values = Enumerable.Range(0, solutions.ColumnCount).Select(column => solutions[row, column]).ToArray();
            for (var column = 0; column < values.Length; column++)
                if (values[column] is Entity.Variable parameter)
                    for (var other = 0; other < values.Length; other++)
                        values[other] = values[other].Substitute(parameter, point[column]);
            return values.Zip(point, (value, wanted) => (value - wanted).Simplify() == 0).All(equal => equal);
        }
    }
}
