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
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// A row of a system with a parameter in it was given for the members at which an equation has no value as well:
    /// <c>sin(x) ln(y) = 0</c>, <c>y = x</c> had the row <c>[2 pi n, 2 pi n]</c>, with <c>ln(0)</c> at <c>n = 0</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3109
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARowOfASystemIsAwayFromItsPolesTest
    {
        [Theory]
        [InlineData("sin(x) * ln(y)", "y - x", "n", 0)]
        [InlineData("sin(x) * ln(x)", "y - x", "n", 0)]
        [InlineData("sin(x) / y", "y - x", "n", 0)]
        [InlineData("sin(x) * ln(y)", "y - x^2", "n", 0)]
        [InlineData("sin(x)", "y - 1/x", "n", 0)]
        [InlineData("sin(x)", "y - ln(x)", "n", 0)]
        [InlineData("floor(x) * ln(y)", "y - x", "t", 0)]
        [InlineData("floor(x) / y", "y - x", "t", 0)]
        public void TheMemberAtThePoleIsLeftOut(string first, string second, string prefix, int left)
        {
            var solved = MathS.Equations(first, second).SolveWithParameters("x", "y")!;
            var row = Enumerable.Range(0, solved.Rows.RowCount).Select(index => (X: solved.Rows[index, 0], Y: solved.Rows[index, 1]))
                .First(pair => pair.X.Vars.Any(name => name.Name.StartsWith(prefix) && Bare(pair.X).Substitute(name, left).Evaled == 0));
            var parameter = row.X.Vars.Single();
            foreach (var entry in new[] { row.X, row.Y })
            {
                var condition = Assert.IsType<Providedf>(entry).Predicate;
                Assert.Equal(Boolean.False, condition.Substitute(parameter, left).Evaled);
                Assert.Equal(Boolean.True, condition.Substitute(parameter, prefix == "n" ? 1 : Rational.Create(1, 2)).Evaled);
            }
        }

        [Theory]
        [InlineData("sin(x) * ln(y)", "y - x")]
        [InlineData("sin(x) * ln(y)", "y - x - pi")]
        [InlineData("sin(x) * ln(y - 1)", "y - x - 1")]
        [InlineData("sin(pi * x) * (y - 3)!", "y - x")]
        [InlineData("sin(pi * x) / (y + 2)", "y - x")]
        [InlineData("tan(x) * ln(y)", "y - x")]
        [InlineData("cos(x) / y", "y - x + pi/2")]
        public void EachMemberIsASolution(string first, string second)
        {
            var solved = MathS.Equations(first, second).SolveWithParameters("x", "y")!;
            var families = 0;
            for (var index = 0; index < solved.Rows.RowCount; index++)
            {
                var row = new[] { solved.Rows[index, 0], solved.Rows[index, 1] };
                var parameter = row[0].Vars.SingleOrDefault();
                if (parameter is null)
                    continue;
                families++;
                var over = solved.Parameters.Single(pair => pair.Parameter == parameter).Domain;
                var members = 0;
                for (var at = -4; at <= 4; at++)
                {
                    var isLeftOut = row[0] is Providedf(_, var condition) && condition.Substitute(parameter, at).Evaled == Boolean.False;
                    Assert.Equal(isLeftOut, !over.Contains(at));
                    if (isLeftOut)
                        continue;
                    members++;
                    var (x, y) = (Bare(row[0]).Substitute(parameter, at), Bare(row[1]).Substitute(parameter, at));
                    foreach (var equation in new[] { first, second })
                    {
                        var residual = Assert.IsAssignableFrom<Complex>(equation.ToEntity().Substitute("x", x).Substitute("y", y).Evaled);
                        Assert.True(residual.IsFinite && residual.Abs() < 1e-40, $"{equation} at {x.Stringize()}, {y.Stringize()} is {residual.Stringize()}");
                    }
                }
                Assert.True(members >= 2);
            }
            Assert.True(families > 0);
        }

        /// <summary>The parameter that is left is not named as a symbol of the system is.</summary>
        [Fact]
        public void TheNewParameterIsNoSymbolOfTheSystem()
        {
            var solved = MathS.Equations("sin(x) * ln(y)", "y - x", "z - n_2 - n_3").SolveWithParameters("x", "y", "z")!;
            for (var index = 0; index < solved.Rows.RowCount; index++)
                Assert.DoesNotContain(solved.Rows[index, 0].Vars, name => name == "n_2" || name == "n_3");
            Assert.DoesNotContain(solved.Parameters, pair => pair.Parameter == "n_2" || pair.Parameter == "n_3");
        }

        /// <summary>A member that is a solution at some values of a letter only is a row of its own.</summary>
        [Fact]
        public void AMemberUnderAConditionIsWrittenBesideTheFamily()
        {
            var solved = MathS.Equations("sin(x) * y^a", "y - x").Solve("x", "y")!;
            Assert.Equal("0 provided Re(a) > 0".ToEntity(), solved[0, 0]);
            Assert.Equal("0 provided Re(a) > 0".ToEntity(), solved[0, 1]);
        }

        [Theory]
        [InlineData("sin(x)", "y - x", "[[2 * pi * n_1, 2 * pi * n_1], [pi + 2 * pi * n_1, pi + 2 * pi * n_1]]")]
        [InlineData("sin(x) * ln(y - 1)", "y - x", "[[2 * pi * n_1, 2 * pi * n_1], [pi + 2 * pi * n_1, pi + 2 * pi * n_1], [2, 2]]")]
        public void ARowThatMeetsNoPoleIsAsItWas(string first, string second, string expected)
            => Assert.Equal(expected, MathS.Equations(first, second).Solve("x", "y")!.Stringize());

        private static Entity Bare(Entity entry) => entry is Providedf(var value, _) ? value : entry;
    }
}
