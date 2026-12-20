//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using Xunit;
using AngouriMath;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Algebra
{
    [Trait("Area", "Algebra")]
    public sealed class SolveSystem
    {
        internal static void AssertSystemSolvable(Entity[] equations, Entity.Variable[] vars, int rootCount, Integer? ToSub = null)
        {
            ToSub ??= 3;
            var sol = MathS.Equations(equations).Solve(vars);
            if (sol is null)
                if (rootCount == 0)
                    return;
                else throw new Xunit.Sdk.XunitException($"{nameof(sol)} is null but {nameof(rootCount)} is {rootCount}");
            if (rootCount != -1)
                Assert.Equal(rootCount, sol.RowCount);
            var substitutions = new Dictionary<Entity.Variable, Entity>();
            for (int i = 0; i < sol.RowCount; i++)
                foreach (var equation in equations)
                {
                    var eqCopy = equation;
                    Assert.Equal(sol.ColumnCount, vars.Length);
                    substitutions.Clear();
                    for (int rootid = 0; rootid < sol.ColumnCount; rootid++)
                        substitutions.Add(vars[rootid], sol[i, rootid]);
                    eqCopy = eqCopy.Substitute(substitutions);

                    substitutions.Clear();
                    foreach (var uniqvar in eqCopy.Vars)
                        substitutions.Add(uniqvar, ToSub);
                    eqCopy = eqCopy.Substitute(substitutions);
                    var error = eqCopy.EvalNumerical().Abs();
                    Assert.True(error.IsFinite && error < 0.0001,
                        $"\n{nameof(equation)}: {equation.InnerSimplified.Stringize()}\n{nameof(i)}: {i}\n{nameof(error)}: {error.Stringize()}\n{nameof(sol)}: {sol.Stringize()}");
                }
        }

        [Fact]
        public void TestLinSystem2() => AssertSystemSolvable(new Entity[] {
            "x + y - 3",
            "x + 2y - 4"
        }, new Entity.Variable[] { "x", "y" }, 1);

        [Fact]
        public void TestLinSystem3() => AssertSystemSolvable(new Entity[] {
            "x + y - 3",
            "x + 2y - 4z",
            "z + 3x - 0.1y - 1"
        }, new Entity.Variable[] { "x", "y", "z" }, 1);

        [Fact]
        public void TestPolySystem3() => AssertSystemSolvable(new Entity[] {
            "x2 + y3 + z + 4",
            "3y3 - z - 2",
            "x2 - 0.1z + 4x2 + 4y3"
        }, new Entity.Variable[] { "x", "y", "z" }, 6, 5);

        [Fact]
        public void TestTrigSystem2() => AssertSystemSolvable(new Entity[] {
            "cos(x2 + 1)^2 + 3y",
            "y * (-1) + 4cos(x2 + 1)"
        }, new Entity.Variable[] { "x", "y" }, 8); // TODO: Should be 6 solutions according to Wolfram Alpha

        [Fact]
        public void TestTrigSystem3() => AssertSystemSolvable(new Entity[] {
            "a+b-c",
            "3a+3b-2c",
            "3a+4b-4c"
        }, new Entity.Variable[] { "a", "b", "c" }, 1);

        // b * 0 is zero for every b, so b is free and the solutions are (1, t) for every t. This
        // was answered null, because no equation was left to eliminate b from; an unknown that
        // no equation mentions is a parameter now, as it is in a short system.
        // https://github.com/asc-community/AngouriMath/issues/2128
        [Fact]
        public void TestTrigSystem4() => AssertSystemSolvable(new Entity[] {
            "a - 1",
            "b * 0"
        }, new Entity.Variable[] { "a", "b" }, 1);

        // https://www.youtube.com/watch?v=dVs26SSUJSA
        [Fact]
        public void TestSystemFromGermanOlympiad() => AssertSystemSolvable(new Entity[] {
            "x3 + 9 x2 y - 10",
            "y3 + x y2 - 2"
        }, new Entity.Variable[] { "x", "y" }, 9);

        [Fact] // Hint: The above test :)
        public void TestSystemFromSomewhereHmmAnalytical() => AssertSystemSolvable(new Entity[] {
            "x3 - 9 x2 y - f",
            "y3 + x y2 - a"
        }, new Entity.Variable[] { "x", "y" }, 9);

        [Fact]
        public void EquationWithDivisionIsSolved() => AssertSystemSolvable(new Entity[] {
            "x2 + y",
            "y - x - 3"
        }, new Entity.Variable[] { "x", "y" }, 2);


        [Fact]
        public void SystemWithZero() => AssertSystemSolvable(new Entity[] {
            "x - y - 1000",
            "y - 0"
        }, new Entity.Variable[] { "x", "y" }, 1);

        [Fact]
        public void SystemWithZero2() => AssertSystemSolvable(new Entity[] {
            "y - 0",
            "x - y - 1000"            
        }, new Entity.Variable[] { "x", "y" }, 1);

        [Fact]
        public void SystemWithZero3() => AssertSystemSolvable(new Entity[] {
            "y - 0",
            "x - y"
        }, new Entity.Variable[] { "x", "y" }, 1);

        /// <summary>
        /// <c>(0, 0)</c> solves <c>x^2 = a y</c>, <c>y^2 = b x</c> for every <c>a</c> and <c>b</c>,
        /// and was answered <c>(0, 0 provided not a = 0)</c>, from <c>y = x^2/a</c>: at <c>a = 0</c>
        /// the answer had no rows, every other row dividing by <c>a</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3023">#3023</a>
        /// </summary>
        [Theory]
        [InlineData("x^2 - a y", "y^2 - b x")]
        [InlineData("x^2 - a y", "y - b x")]
        [InlineData("x^2 - a y", "y^2 - a x")]
        public void Issue3023_ARowThatHoldsForEveryValueCarriesNoCondition(string first, string second)
        {
            var solutions = MathS.Equations(first, second).Solve("x", "y");
            Assert.NotNull(solutions);
            Assert.Contains(System.Linq.Enumerable.Range(0, solutions!.RowCount),
                row => solutions[row, 0] == Integer.Zero && solutions[row, 1] == Integer.Zero);
            foreach (var a in new Entity[] { 0, "3/2" })
                for (var row = 0; row < solutions.RowCount; row++)
                {
                    var x = solutions[row, 0].Substitute("a", a).Substitute("b", "7/5");
                    var y = solutions[row, 1].Substitute("a", a).Substitute("b", "7/5");
                    if (x.Evaled is not Complex { IsFinite: true } || y.Evaled is not Complex { IsFinite: true })
                    {
                        Assert.Equal(Integer.Zero, a);
                        continue;
                    }
                    foreach (var equation in new[] { first, second })
                    {
                        var residual = ((Entity)equation).Substitute("a", a).Substitute("b", "7/5").Substitute("x", x).Substitute("y", y);
                        Assert.True(((Real)((Complex)residual.Evaled).Abs()).EDecimal.ToDouble() < 1e-9, $"{equation} at row {row}, a = {a}: {residual.Evaled}");
                    }
                }
        }
    }
}
