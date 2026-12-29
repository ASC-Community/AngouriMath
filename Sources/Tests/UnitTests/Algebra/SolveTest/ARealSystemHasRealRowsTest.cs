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
        /// A row with an entry real at some values of the system's symbols only is the row there, and no row
        /// where the others have no value: <c>x^2 + y^2 = 0</c>, <c>x = a</c> was answered <c>[a, -i a]</c> and
        /// <c>[a, i a]</c>, neither real at <c>a = 1</c>. The real solutions are counted at the given values.
        /// </summary>
        [Theory]
        [InlineData("x^2 + y^2", "x - a", "0", "0", 1)]
        [InlineData("x^2 + y^2", "x - a", "1", "0", 0)]
        [InlineData("x^2 + y^2", "x + y - a", "0", "0", 1)]
        [InlineData("x^2 + y^2", "x + y - a", "2", "0", 0)]
        [InlineData("x^2 + 4 * y^2", "x + y - a", "2", "0", 0)]
        [InlineData("x^2 + 2 * y^2", "x + y - a", "2", "0", 0)]
        [InlineData("x^2 + x * y + y^2", "x - a", "2", "0", 0)]
        [InlineData("x^2 + x * y + y^2", "x - a", "0", "0", 1)]
        [InlineData("x^2 + y^2", "x * y - a", "2", "0", 0)]
        [InlineData("x^2 + y^2", "x - a^2 + 4", "2", "0", 1)]
        [InlineData("x^2 + y^2", "x - a^2 + 4", "-2", "0", 1)]
        [InlineData("x^2 + y^2", "x - a^2 + 4", "1", "0", 0)]
        [InlineData("x^2 + y^2", "x - a - b", "2", "-2", 1)]
        [InlineData("x^2 + y^2", "x - a - b", "2", "1", 0)]
        [InlineData("x^2 + (y - b)^2", "x - a", "0", "3", 1)]
        [InlineData("x^2 + (y - b)^2", "x - a", "1", "3", 0)]
        [InlineData("x^2 + a^2", "y - x - b", "0", "3", 1)]
        [InlineData("x^2 + (a^2 - 1)^2", "y - sqrt(a)", "1", "0", 1)]
        [InlineData("x^2 + (a^2 - 1)^2", "y - sqrt(a)", "-1", "0", 0)]
        public void Issue2908_ARowRealAtSomeValuesOfASymbolIsTheRowThere(string first, string second, string a, string b, int points)
            => AssertRealPoints(first, second, "x", "y", a, b, points);

        /// <summary>
        /// An entry through a product, a quotient or two roots is provided where it is real, as a root of one equation is:
        /// <c>b sqrt(a)</c>, <c>1 / sqrt(a)</c> and <c>sqrt(a) + sqrt(b)</c> had no condition.
        /// </summary>
        [Theory]
        [InlineData("x - b * sqrt(a)", "y - 1", "4", "3", 1)]
        [InlineData("x - b * sqrt(a)", "y - 1", "-4", "3", 0)]
        [InlineData("x - b * sqrt(a)", "y - 1", "-4", "0", 1)]
        [InlineData("x - 1 / sqrt(a)", "y - 1", "4", "0", 1)]
        [InlineData("x - 1 / sqrt(a)", "y - 1", "-4", "0", 0)]
        [InlineData("x - sqrt(a) - sqrt(b)", "y - 1", "4", "9", 1)]
        [InlineData("x - sqrt(a) - sqrt(b)", "y - 1", "4", "-9", 0)]
        [InlineData("x^3 - sin(a)^2", "x - y - sqrt(a)", "1", "0", 1)]
        [InlineData("x^3 - sin(a)^2", "x - y - sqrt(a)", "-1", "0", 0)]
        [InlineData("x^2 + y^2", "x * y - a * b", "1", "2", 0)]
        [InlineData("x^2 + y^2", "x * y - a * b", "1", "0", 1)]
        public void Issue2908_ARowThroughAProductOrTwoRootsIsProvidedWhereItIsReal(string first, string second, string a, string b, int points)
            => AssertRealPoints(first, second, "x", "y", a, b, points);

        /// <summary><c>1/a</c> has no value at the one <c>a</c> where <c>x^2 + a^2 = 0</c> has a real root.</summary>
        [Fact]
        public void Issue2908_ARowWithNoValueWhereItIsRealIsNoRow()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Null(Solve("x^2 + a^2", "y - 1 / a"));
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

        /// <summary>
        /// Each left side is positive at every real <c>x</c> and <c>y</c>, <c>x^2 + x y + y^2</c>
        /// being <c>(x + y/2)^2 + 3y^2/4</c>, so there is no real solution; the rows were
        /// families such as <c>[t_1, &#177;sqrt(-(t_1^2 + 1))]</c>, real at no real <c>t_1</c>.
        /// </summary>
        [Theory]
        [InlineData("x^2 + y^2 + 1")]
        [InlineData("x^2 + x * y + y^2 + 1")]
        [InlineData("x^2 + y^4 + 2")]
        [InlineData("e^x + y^2 + 1")]
        [InlineData("(x - 1)^2 + y^2 + 1/2")]
        public void Issue2908_AFamilyRealNowhereHasNoRealRow(string equation)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Null(Solve(equation));
        }

        /// <summary>
        /// <c>x^2 + y^2 + z^2 = -1</c> has no real solution, in two parameters as in one.
        /// </summary>
        [Fact]
        public void Issue2908_AFamilyInTwoParametersRealNowhereHasNoRealRow()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Null(MathS.Equations("x^2 + y^2 + z^2 + 1").Solve("x", "y", "z"));
        }

        /// <summary>
        /// A symbol of the system is real over the reals, so <c>-(a^2 + 1)</c> is negative and
        /// neither <c>x^2</c> nor <c>e^x</c> is it: the rows <c>&#177;sqrt(-(a^2 + 1))</c> and
        /// <c>ln(-(a^2 + 1))</c> are real at no real <c>a</c>.
        /// </summary>
        [Theory]
        [InlineData("x^2 + a^2 + 1", "y - a")]
        [InlineData("e^x + a^2 + 1", "y - x")]
        public void Issue2908_ARowRealAtNoValueOfTheSymbolsIsDropped(string first, string second)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Null(Solve(first, second));
        }

        /// <summary>
        /// <c>e^z = -1</c> and <c>sin(z) = 2</c> have no real <c>z</c>: the rows were
        /// <c>z = pi i + 2 pi i n_1</c>, real only at <c>n_1 = -1/2</c>, and
        /// <c>z = arcsin(2) + 2 pi n_1</c>, whose imaginary part is that of <c>arcsin(2)</c>.
        /// </summary>
        [Theory]
        [InlineData("e^z + 1")]
        [InlineData("e^z + 2")]
        [InlineData("e^z - i")]
        [InlineData("sin(z) - 2")]
        public void Issue2908_ARowInTwoParametersRealNowhereIsDropped(string equation)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Null(MathS.Equations("x + y - z", equation).Solve("x", "y", "z"));
        }

        /// <summary>
        /// <c>x + y = 1</c> and <c>e^x - e^y = e^3 - e^(-2)</c> have the one real solution
        /// <c>(3, -2)</c>. The other row was <c>x = ln((e^3 - e^(-2) - sqrt(D)) / 2)</c> with
        /// <c>D = (e^3 - e^(-2))^2 + 4 e^(1 + 2 pi i n_1)</c>, which is <c>(e^3 + e^(-2))^2</c> at
        /// every whole <c>n_1</c>, so the logarithm is of <c>-e^(-2)</c>.
        /// </summary>
        [Fact]
        public void Issue2908_AWholeTurnInAnExponentDoesNotHideALogarithmOfANegativeNumber()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = Solve("e^(x + y) - e", "e^x - e^y - (e^3 - e^(-2))");
            Assert.NotNull(solved);
            Assert.Equal(1, solved!.RowCount);
            // The row kept is real at n_1 = 0, where it is (3, -2).
            foreach (var (column, expected) in new[] { (0, 3.0), (1, -2.0) })
            {
                var entry = solved[0, column] is Entity.Providedf provided ? provided.Expression : solved[0, column];
                foreach (var parameter in entry.Vars)
                    entry = entry.Substitute(parameter, 0);
                var value = Assert.IsAssignableFrom<Entity.Number.Complex>(entry.EvalNumerical());
                Assert.True(System.Math.Abs((double)value.RealPart - expected) < 1e-12 && System.Math.Abs((double)value.ImaginaryPart) < 1e-12, $"{entry} is {value}");
            }
        }

        /// <summary>
        /// Rows real for some values of their symbols are kept, each still a solution:
        /// <c>[t_1, &#177;sqrt(1 - t_1^2)]</c>, real where <c>|t_1| &lt;= 1</c>, the roots of
        /// <c>x + y = a</c>, <c>x y = b</c>, real where <c>a^2 &gt;= 4b</c>, and <c>z = 2 pi i n_1</c>,
        /// real at <c>n_1 = 0</c>.
        /// </summary>
        [Fact]
        public void Issue2908_ARowRealSomewhereIsKept()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var circle = Solve("x^2 + y^2 - 1");
            Assert.NotNull(circle);
            Assert.Equal(2, circle!.RowCount);
            for (var row = 0; row < circle.RowCount; row++)
                Assert.True("x^2 + y^2 - 1".ToEntity().Substitute("x", Bare(circle[row, 0])).Substitute("y", Bare(circle[row, 1])).Simplify() == 0);
            var vieta = Solve("x + y - a", "x * y - b");
            Assert.NotNull(vieta);
            Assert.Equal(2, vieta!.RowCount);
            for (var row = 0; row < vieta.RowCount; row++)
            {
                Assert.True("x + y - a".ToEntity().Substitute("x", Bare(vieta[row, 0])).Substitute("y", Bare(vieta[row, 1])).Simplify() == 0);
                Assert.True("x * y - b".ToEntity().Substitute("x", Bare(vieta[row, 0])).Substitute("y", Bare(vieta[row, 1])).Simplify() == 0);
            }
            Assert.NotNull(MathS.Equations("x + y - z", "e^z - 1").Solve("x", "y", "z"));
        }

        private static Entity Bare(Entity entry) => entry is Entity.Providedf provided ? provided.Expression : entry;

        /// <summary>
        /// A row real for some values of its symbols only is provided where it is real, as a root of
        /// one equation is: <c>[t_1, &#177;sqrt(1 - t_1^2)]</c> was answered for every real <c>t_1</c>,
        /// and is not real at <c>t_1 = 2</c>; <c>(a &#177; sqrt(a^2 - 4b)) / 2</c> is not real at
        /// <c>a = 0</c>, <c>b = 1</c>; <c>arcsin(a) + 2 pi n_1</c> is not real at <c>a = 2</c>, and
        /// <c>ln(a b)</c> not at <c>a b = -1</c>. At each point below, the row is a real solution where its
        /// conditions hold, and they fail where it is not real.
        /// </summary>
        [Theory]
        [InlineData("x^2 + y^2 - 1", "", "t_1", "1/2", "2")]
        [InlineData("x^2 + y^2 - 13", "", "t_1", "3", "4")]
        [InlineData("x^2 + 2 * y^2 - 3", "", "t_1", "-1", "-2")]
        [InlineData("x + y - a", "x * y - b", "a", "3", "0")]
        [InlineData("y - x^2", "x + y - a", "a", "2", "-1")]
        [InlineData("x^2 + y^2 - 1", "x + y - a", "a", "1", "2")]
        [InlineData("a * x^2 + b * x + 1", "y - x", "a", "1/8", "1")]
        [InlineData("sin(x) - a", "x + y - b", "a", "1/2", "2")]
        [InlineData("cos(x) - a", "y - x", "a", "-1/2", "-3/2")]
        [InlineData("e^x - a * y", "y - b", "a", "2", "-1")]
        [InlineData("abs(x) - a", "y - x", "a", "2", "-1")]
        [InlineData("abs(x - y) - a", "x + y - b", "a", "3", "-1")]
        public void Issue2908_ARowRealOnPartOfItsRangeIsProvidedWhereItIsReal(string first, string second, string symbol, string inside, string outside)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var equations = second.Length == 0 ? new[] { first } : new[] { first, second };
            var solved = Solve(equations);
            Assert.NotNull(solved);
            foreach (var (value, real) in new[] { (inside, true), (outside, false) })
            {
                var provided = 0;
                for (var row = 0; row < solved!.RowCount; row++)
                {
                    // b is 1 wherever it is left in, and so is a whole parameter n_1.
                    Entity At(Entity entry) => entry.Substitute(symbol, value.ToEntity()).Substitute("b", 1).Substitute("n_1", 1);
                    var holds = Enumerable.Range(0, 2).All(column =>
                        solved[row, column] is not Entity.Providedf { Predicate: var condition }
                        || At(condition).Simplify() is Entity.Boolean { Value: true });
                    if (!holds)
                        continue;
                    provided++;
                    var entries = Enumerable.Range(0, 2).Select(column => At(Bare(solved[row, column])).EvalNumerical()).ToList();
                    Assert.True(entries.All(entry => entry is Entity.Number.Real
                        || entry is Entity.Number.Complex complex && System.Math.Abs((double)complex.ImaginaryPart) < 1e-12),
                        $"row {row} at {symbol} = {value} is provided and not real: {solved[row, 0]}, {solved[row, 1]}");
                    foreach (var equation in equations)
                    {
                        var residual = At(equation.ToEntity().Substitute("x", Bare(solved[row, 0])).Substitute("y", Bare(solved[row, 1]))).EvalNumerical();
                        Assert.True(residual is Entity.Number.Complex c && c.Abs() < 1e-10, $"{equation} leaves {residual}");
                    }
                }
                // Inside, a real solution exists and some row says so; outside, none is real and no row holds.
                Assert.True(real ? provided > 0 : provided == 0, $"{provided} rows provided at {symbol} = {value}");
            }
        }

        /// <summary>
        /// Over the reals a system's unknowns and symbols are real while it is solved, so a whole turn
        /// of an exponential and the circle of a modulus are not left in a row: <c>e^(x + y) = e^3</c> was
        /// <c>x + y = 3 + 2 pi i n_1</c>, real at <c>n_1 = 0</c> only, and <c>abs(x - y) = 1</c> was
        /// <c>x - y = e^(i r_1)</c>, real at two <c>r_1</c> only.
        /// </summary>
        [Fact]
        public void Issue2908_AWholeTurnOrACircleIsNotLeftInARealRow()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            AssertRows(Solve("e^(x + y) - e^3", "x - 2 * y - 1"), ("7/3", "2/3"));
            AssertRows(Solve("e^(x - y) - 1", "x + y - 3"), ("3/2", "3/2"));
            AssertRows(Solve("abs(x - y) - 1", "x + y - 3"), ("2", "1"), ("1", "2"));
            // Two rows, each a real solution: e^x - x = e - 1 has the roots 1 and about -1.4966.
            var lambert = Solve("e^x + y - (2 + e)", "e^(x + y) - e^3");
            Assert.NotNull(lambert);
            Assert.Equal(2, lambert!.RowCount);
            for (var row = 0; row < lambert.RowCount; row++)
            {
                Assert.Empty(lambert[row, 0].Vars);
                Assert.True(lambert[row, 0].EvalNumerical() is Entity.Number.Real);
                foreach (var equation in new[] { "e^x + y - (2 + e)", "e^(x + y) - e^3" })
                {
                    var residual = equation.ToEntity().Substitute("x", lambert[row, 0]).Substitute("y", lambert[row, 1]).EvalNumerical();
                    Assert.True(residual is Entity.Number.Complex c && c.Abs() < 1e-10, $"{equation} leaves {residual}");
                }
            }
            // And with a whole parameter the system brings in itself.
            var turns = Solve("sin(x + y) - 1/2", "abs(x - y) - 1");
            Assert.NotNull(turns);
            Assert.Equal(4, turns!.RowCount);
            for (var row = 0; row < turns.RowCount; row++)
                Assert.DoesNotContain(turns[row, 0].Vars, name => name.Name.StartsWith("r_"));
        }

        /// <summary>
        /// A modulus or an exponential whose argument is real as the system wrote it is read there, and
        /// not after an unknown in it is eliminated through a root: <c>x^2 + y^2 = 37/9</c>,
        /// <c>abs(x - y) = 7/3</c> put <c>y = &#177;sqrt(37/9 - x^2)</c> into the modulus, and its rows
        /// went through <c>7/3 e^(i r_1)</c>, real at two <c>r_1</c> only; <c>sqrt(x) + y = sqrt(2) - 1/3</c>,
        /// <c>e^(x + y) = e^(5/3)</c> went through <c>5/3 + 2 pi i n_1</c>, real at <c>n_1 = 0</c> only.
        /// Each row is a real number, a solution, and the rows are all of them.
        /// </summary>
        [Theory]
        [InlineData("x^2 + y^2 - 37/9", "abs(x - y) - 7/3", 4)]
        [InlineData("y^2 + x^2 - 37/9", "abs(y - x) - 7/3", 4)]
        [InlineData("sqrt(x^2 + y^2) - sqrt(82) / 4", "abs(x - y) - 2", 4)]
        [InlineData("sqrt(x) + y - 1", "abs(x - y) - 1/3", 2)]
        [InlineData("sqrt(x) + y - (sqrt(2) - 1/3)", "e^(x + y) - e^(5/3)", 1)]
        [InlineData("y^2 - x - 2", "e^(x - y) - 1", 2)]
        public void Issue2908_AnArgumentRealAsWrittenIsReadWhereItIsReal(string first, string second, int rows)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = Solve(first, second);
            Assert.NotNull(solved);
            Assert.Equal(rows, solved!.RowCount);
            for (var row = 0; row < solved.RowCount; row++)
            {
                Assert.Empty(solved[row, 0].Vars);
                Assert.Empty(solved[row, 1].Vars);
                Assert.IsAssignableFrom<Entity.Number.Real>(solved[row, 0].EvalNumerical());
                Assert.IsAssignableFrom<Entity.Number.Real>(solved[row, 1].EvalNumerical());
                foreach (var equation in new[] { first, second })
                {
                    var residual = equation.ToEntity().Substitute("x", solved[row, 0]).Substitute("y", solved[row, 1]).EvalNumerical();
                    Assert.True(residual is Entity.Number.Complex c && c.Abs() < 1e-10, $"{equation} leaves {residual}");
                }
            }
        }

        /// <summary>
        /// And where the system so read has no real solution, none is answered: <c>|x - y|</c> is at most 2 on
        /// the circle <c>x^2 + y^2 = 2</c>, and the rows went through <c>7/3 e^(i r_1)</c>.
        /// </summary>
        [Theory]
        [InlineData("sqrt(x^2 + y^2) - sqrt(2)", "abs(x - y) - 7/3")]
        [InlineData("x^2 + y^2 - 37/9", "abs(x * y) - 7/3")]
        [InlineData("sqrt(x) + y - 2", "abs(x + y) - 1")]
        public void Issue2908_AnArgumentRealAsWrittenWithNoRealSolutionHasNoRow(string first, string second)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Null(Solve(first, second));
        }

        /// <summary>
        /// One equation over the reals: <c>abs(x) = a</c> was <c>{ a e^(i r_1) }</c>, whose real members
        /// are <c>a</c> and <c>-a</c>, where <c>a &gt;= 0</c>. Whatever <c>a</c> is, a real <c>x</c>
        /// with <c>|x| = a</c> is one of those two.
        /// </summary>
        [Theory]
        [InlineData("abs(x) = a", "2", "2", "-2")]
        [InlineData("abs(x) = a", "0", "0", "0")]
        [InlineData("abs(x) = a", "-1", null, null)]
        [InlineData("abs(2 * x + 1) = a", "3", "1", "-2")]
        [InlineData("abs(2 * x + 1) = a", "-3", null, null)]
        public void Issue2908_OneEquationInAModulusOverTheRealsIsItsTwoSides(string equation, string value, string? first, string? second)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.DoesNotContain(solved, root => root.Vars.Any(name => name.Name.StartsWith("r_")));
            var members = solved.Select(root => root.Substitute("a", value.ToEntity()).Simplify())
                // A member whose condition fails at the value has none there.
                .Where(root => root is not Entity.Providedf && root.Evaled is Entity.Number.Complex { IsFinite: true })
                .Distinct().ToList();
            var expected = new[] { first, second }.OfType<string>().Distinct().Select(root => root.ToEntity()).ToList();
            Assert.Equal(expected.Count, members.Count);
            foreach (var root in expected)
                Assert.Contains(members, member => (member - root).Simplify() == 0);
        }

        /// <summary>
        /// Over the reals one equation's other names are real, as a system's are: <c>abs(x - y) = 2</c> was
        /// <c>{ 2 e^(i r_1) + y }</c>, real at two <c>r_1</c> only, and <c>e^(x y) = 3</c> was
        /// <c>(ln(3) + 2 pi i n) / y</c> for every whole <c>n</c>, real at <c>n = 0</c> only. And a root through
        /// a logarithm divided by a name, <c>ln(y) / y</c> for <c>e^(x y) = y</c>, is real only where the
        /// logarithm is. Each member left at the value of <c>y</c> is checked to be a real root, and the roots
        /// listed to be all of them.
        /// </summary>
        [Theory]
        [InlineData("abs(x - y) = 2", "1", "3", "-1")]
        [InlineData("abs(x - 2 * y) = 3", "-1", "1", "-5")]
        [InlineData("abs(x * y) = 2", "2", "1", "-1")]
        [InlineData("abs(x / y - 1) = y^2", "2", "10", "-6")]
        [InlineData("abs(x^2 - y) = 2", "1", "sqrt(3)", "-sqrt(3)")]
        [InlineData("abs(x^2 - y) = 2", "3", "sqrt(5)", "-sqrt(5)", "1", "-1")]
        [InlineData("e^(x + y) = e^2", "1", "1")]
        [InlineData("e^(x * y) = 3", "2", "ln(3) / 2")]
        [InlineData("e^(x * y) = y", "2", "ln(2) / 2")]
        [InlineData("e^(x * y) = y", "-1")]
        [InlineData("2^(x / y - 1) = y", "4", "12")]
        [InlineData("2^(x / y - 1) = y", "-2")]
        [InlineData("cosh(x - 2 * y) = 3", "1", "ln(3 + 2 sqrt(2)) + 2", "ln(3 - 2 sqrt(2)) + 2")]
        [InlineData("sinh(y * x + 1) = y", "1", "ln(1 + sqrt(2)) - 1")]
        [InlineData("e^(2 (y x + 1)) - 3 e^(y x + 1) = y^2", "1", "ln((3 + sqrt(13)) / 2) - 1")]
        public void Issue2908_OneEquationOverTheRealsHasItsOtherNamesReal(string equation, string y, params string[] roots)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.DoesNotContain(solved, root => root.Vars.Any(name => name.Name.StartsWith("r_") || name.Name.StartsWith("n")));
            var members = solved.Select(root => root.Substitute("y", y.ToEntity()).Simplify())
                // A member whose condition fails at the value has none there.
                .Where(root => root is not Entity.Providedf && root.Evaled is Entity.Number.Complex { IsFinite: true })
                .Distinct().ToList();
            var written = equation.ToEntity() is Entity.Equalsf(var left, var right) ? left - right : equation.ToEntity();
            foreach (var member in members)
            {
                Assert.True(member.Evaled is Entity.Number.Real, $"{member} is not real");
                var residual = written.Substitute("y", y.ToEntity()).Substitute("x", member).EvalNumerical();
                Assert.True(residual.Abs().EDecimal.ToDouble() < 1e-9, $"{member} leaves {residual}");
            }
            Assert.Equal(roots.Length, members.Count);
            foreach (var root in roots)
                Assert.Contains(members, member => (member - root.ToEntity()).EvalNumerical().Abs().EDecimal.ToDouble() < 1e-9);
        }

        /// <summary>
        /// <c>cosh(x y) = -1</c> has no real root, since <c>cosh</c> is at least 1 over the reals. It was answered
        /// <c>(i pi + 2 pi i n) / y</c>, and with <c>y</c> real <c>ln((-1)^(1/y))</c>, the preimage of <c>-1</c> under
        /// <c>u^y</c> for a positive <c>u</c>, which has none.
        /// </summary>
        [Theory]
        [InlineData("cosh(x * y) = -1")]
        [InlineData("cosh(x * y) = -3")]
        public void Issue2908_APowerOfAPositiveNumberIsNotNegative(string equation)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = equation.ToEntity().Solve("x");
            if (solved is Entity.Set.FiniteSet finite)
                Assert.Empty(finite.Select(root => root.Substitute("y", 2).Simplify())
                    .Where(root => root is not Entity.Providedf && root.Evaled is Entity.Number.Complex { IsFinite: true }));
        }

        /// <summary>Over the complex numbers a modulus is a circle, as before.</summary>
        [Fact]
        public void Issue2908_OverTheComplexNumbersAModulusWithAnotherNameIsACircle()
            => Assert.Contains(((Entity.Set.FiniteSet)"abs(x - y) = 2".ToEntity().Solve("x")).Single().Vars, name => name.Name.StartsWith("r_"));

        /// <summary>Over the complex numbers each row is answered, as before.</summary>
        [Fact]
        public void Issue2908_OverTheComplexNumbersEveryRowIsKept()
        {
            Assert.Equal(2, Solve("x^2 + y^2 - 1", "x + y - 2")!.RowCount);
            Assert.Equal(3, Solve("x^3 - 1", "y - x")!.RowCount);
            Assert.Equal(3, Solve("x^2 + y^2", "x^3 + x * y^2")!.RowCount);
            Assert.Equal(2, Solve("x^2 + y^2 + 1")!.RowCount);
            Assert.Equal(2, Solve("x^2 + a^2 + 1", "y - a")!.RowCount);
            Assert.NotNull(MathS.Equations("x + y - z", "e^z + 1").Solve("x", "y", "z"));
        }

        /// <summary>
        /// <c>sqrt(x) + y = 2</c> is <c>x = (2 - y)^2</c> where <c>2 - y = 0</c> or <c>arg(2 - y)</c> is in
        /// <c>(-pi/2; pi/2]</c>, and that condition was read as having no value at <c>y = 2</c>, where
        /// <c>arg(0)</c> has none, though its first half holds there. So <c>(0, 2)</c> was dropped as
        /// outside the real domain.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3002">#3002</a>
        /// </summary>
        [Theory]
        [InlineData("sqrt(x) + y - 2", "2^(x + y) - 4", "y", "x", "0", "2")]
        [InlineData("sqrt(y) + x - 2", "2^(x + y) - 4", "x", "y", "2", "0")]
        [InlineData("sqrt(x) + y - 2", "e^(x + y) - e^2", "y", "x", "0", "2")]
        [InlineData("(x - 2)^(1/4) + 2*y - 6", "(x + y)^3 - 125", "y", "x", "2", "3")]
        [InlineData("(x - 2)^(1/4) + 2*y - 6", "(x + y)^3 - 125", "x", "y", "2", "3")]
        public void Issue3002_TheRowWhereTheRadicandIsZeroIsKept(string first, string second, string firstUnknown, string secondUnknown, string x, string y)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = MathS.Equations(first, second).Solve(firstUnknown, secondUnknown);
            Assert.NotNull(solved);
            var (xAt, yAt) = firstUnknown == "x" ? (0, 1) : (1, 0);
            Assert.Equal(2, solved!.RowCount);
            Assert.Contains(Enumerable.Range(0, solved.RowCount), row =>
                (solved[row, xAt] - x.ToEntity()).Simplify() == 0 && (solved[row, yAt] - y.ToEntity()).Simplify() == 0);
        }

        /// <summary>
        /// <c>x^3 = a y</c>, <c>y^2 = b x</c> has rows through <c>y = (-(-b w)^3 a)^(1/5)</c>, with <c>w</c> a cube
        /// root of unity, and <c>x = w (a y)^(1/3)</c>. That radicand is <c>a b^3</c>, and read as written it was not
        /// told real, so the rows were kept unconditioned over the reals: at <c>a = 3/2</c>, <c>b = 7/5</c> one held
        /// with <c>y = 0.4101 + 1.2621 i</c>. The real solutions are <c>(0, 0)</c> and
        /// <c>y = (a b^3)^(1/5)</c>, <c>x = y^2 / b</c>, and for <c>y^3 = b x</c> instead, <c>(0, 0)</c> and
        /// <c>y = &#177;(a b^3)^(1/8)</c>, <c>x = y^3 / b</c>, where <c>a b^3 &gt; 0</c>. For <c>y^4 = b x</c>, a row is
        /// <c>y = e^(10 pi i / 11) (a b^3)^(1/11)</c>, a radical times a number off the real line, which is real where
        /// <c>a b^3 &lt;= 0</c> and was kept unconditioned too; the real solutions are <c>(0, 0)</c> and
        /// <c>y</c> the real eleventh root of <c>a b^3</c>, <c>x = y^4 / b</c>. <c>a x^3 = y</c> brings a radicand
        /// <c>-(-b w)^3 / a</c>, whose expansion holds only where <c>a</c> is not 0, and <c>x^5 = a y</c> a fifth root of
        /// unity in radicals, whose expansion is not gathered and is simplified instead.
        /// </summary>
        [Theory]
        [InlineData("x^3 - a * y", "y^2 - b * x", "3/2", "7/5", 2)]
        [InlineData("x^3 - a * y", "y^2 - b * x", "-2", "1/3", 2)]
        [InlineData("x^3 - a * y", "y^3 - b * x", "3/2", "7/5", 3)]
        [InlineData("x^3 - a * y", "y^3 - b * x", "-2", "1/3", 1)]
        [InlineData("x^3 - a * y", "y^4 - b * x", "3/2", "7/5", 2)]
        [InlineData("x^3 - a * y", "y^4 - b * x", "-2", "1/3", 2)]
        [InlineData("a * x^3 - y", "y^2 - b * x", "3/2", "7/5", 2)]
        [InlineData("a * x^3 - y", "y^2 - b * x", "-2", "1/3", 2)]
        [InlineData("x^5 - a * y", "y^2 - b * x", "3/2", "7/5", 2)]
        [InlineData("x^5 - a * y", "y^2 - b * x", "-2", "1/3", 2)]
        public void Issue2908_ARadicandWrittenWithARootOfUnityIsReadAsItExpands(string first, string second, string a, string b, int points)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = MathS.Equations(first, second).Solve("y", "x");
            Assert.NotNull(solved);
            Entity At(Entity entry) => entry.Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity());
            var found = new System.Collections.Generic.List<(double Y, double X)>();
            for (var row = 0; row < solved!.RowCount; row++)
            {
                var holds = Enumerable.Range(0, 2).All(column =>
                    solved[row, column] is not Entity.Providedf { Predicate: var condition }
                    || At(condition).Simplify() is Entity.Boolean { Value: true });
                if (!holds)
                    continue;
                var entries = Enumerable.Range(0, 2).Select(column => At(Bare(solved[row, column])).EvalNumerical()).ToList();
                Assert.True(entries.All(entry => entry is Entity.Number.Real
                    || entry is Entity.Number.Complex complex && System.Math.Abs((double)complex.ImaginaryPart) < 1e-12),
                    $"row {row} at a = {a}, b = {b} holds and is not real: {entries[0]}, {entries[1]}");
                foreach (var equation in new[] { first, second })
                {
                    var residual = At(equation.ToEntity().Substitute("y", entries[0]).Substitute("x", entries[1])).EvalNumerical();
                    Assert.True(residual is Entity.Number.Complex c && c.Abs() < 1e-10, $"{equation} leaves {residual}");
                }
                var point = ((double)((Entity.Number.Complex)entries[0]).RealPart, (double)((Entity.Number.Complex)entries[1]).RealPart);
                if (!found.Any(other => System.Math.Abs(other.Y - point.Item1) < 1e-9 && System.Math.Abs(other.X - point.Item2) < 1e-9))
                    found.Add(point);
            }
            Assert.Equal(points, found.Count);
        }

        /// <summary>
        /// <c>x^3 + y^3 = a</c> with <c>y^3 = b x</c> over <c>y, x</c> has rows through Cardano's roots of
        /// <c>u^3 + (-b w)^3 u + ...</c>, <c>u = y^3</c> and <c>w</c> a cube root of unity, whose coefficients are real
        /// only as they expand; with <c>y^3 = b x^2</c> the same. With <c>y^4 = b x</c>, over <c>x, y</c>, the rows are
        /// <c>x = w F</c> for Ferrari's roots <c>F</c> of a quartic whose coefficients are written through <c>w^4</c>, and
        /// over <c>y, x</c> square roots of Ferrari's roots; <c>x^2 + y^2 = a</c>, <c>y^4 = b x</c> over <c>y, x</c> too.
        /// Each was kept over the reals with rows not real: at <c>a = 3/2</c>, <c>b = 7/5</c>,
        /// <c>y = 1.0238 + 0.7227 i</c>, <c>x = -0.3795 + 1.3536 i</c> for the first. The counts of real solutions are those of the polynomial the
        /// system reduces to, at each point.
        /// </summary>
        [Theory]
        [InlineData("x^3 + y^3 - a", "y^3 - b * x", "y", "x", "3/2", "7/5", 1)]
        [InlineData("x^3 + y^3 - a", "y^3 - b * x", "y", "x", "1/2", "-3", 3)]
        [InlineData("x^3 + y^3 - a", "y^3 - b * x^2", "y", "x", "3/2", "7/5", 1)]
        [InlineData("x^3 + y^3 - a", "y^3 - b * x^2", "y", "x", "-1/2", "-3", 3)]
        [InlineData("x^3 + y^3 - a", "y^4 - b * x", "y", "x", "3/2", "7/5", 2)]
        [InlineData("x^3 + y^3 - a", "y^4 - b * x", "y", "x", "-2", "1/3", 0)]
        [InlineData("x^3 + y^3 - a", "y^4 - b * x", "x", "y", "3/2", "7/5", 2)]
        [InlineData("x^3 + y^3 - a", "y^4 - b * x", "x", "y", "-2", "1/3", 0)]
        [InlineData("x^2 + y^2 - a", "y^4 - b * x", "y", "x", "3/2", "7/5", 2)]
        [InlineData("x^2 + y^2 - a", "y^4 - b * x", "y", "x", "-2", "1/3", 0)]
        public void Issue2908_CardanosAndFerrarisRootsThroughARootOfUnityAreReadAsTheyExpand(string first, string second, string u, string v, string a, string b, int points)
            => AssertRealPoints(first, second, u, v, a, b, points);

        /// <summary>
        /// The rows whose conditions hold at <paramref name="a"/> and <paramref name="b"/> are real there, solve the system, and are
        /// <paramref name="points"/> different solutions.
        /// </summary>
        private static void AssertRealPoints(string first, string second, string u, string v, string a, string b, int points)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = MathS.Equations(first, second).Solve(u, v);
            Assert.NotNull(solved);
            Entity At(Entity entry) => entry.Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity());
            var found = new System.Collections.Generic.List<(double U, double V)>();
            for (var row = 0; row < solved!.RowCount; row++)
            {
                var holds = Enumerable.Range(0, 2).All(column =>
                    solved[row, column] is not Entity.Providedf { Predicate: var condition }
                    || At(condition).Simplify() is Entity.Boolean { Value: true });
                if (!holds)
                    continue;
                var entries = Enumerable.Range(0, 2).Select(column => At(Bare(solved[row, column])).EvalNumerical()).ToList();
                Assert.True(entries.All(entry => entry is Entity.Number.Real
                    || entry is Entity.Number.Complex complex && System.Math.Abs((double)complex.ImaginaryPart) < 1e-12),
                    $"row {row} at a = {a}, b = {b} holds and is not real: {entries[0]}, {entries[1]}");
                foreach (var equation in new[] { first, second })
                {
                    var residual = At(equation.ToEntity().Substitute(u, entries[0]).Substitute(v, entries[1])).EvalNumerical();
                    Assert.True(residual is Entity.Number.Complex c && c.Abs() < 1e-10, $"{equation} leaves {residual}");
                }
                var point = ((double)((Entity.Number.Complex)entries[0]).RealPart, (double)((Entity.Number.Complex)entries[1]).RealPart);
                if (!found.Any(other => System.Math.Abs(other.U - point.Item1) < 1e-9 && System.Math.Abs(other.V - point.Item2) < 1e-9))
                    found.Add(point);
            }
            Assert.Equal(points, found.Count);
        }
    }
}
