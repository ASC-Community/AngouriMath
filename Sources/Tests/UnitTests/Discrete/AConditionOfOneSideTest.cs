//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Discrete
{
    /// <summary>
    /// <c>a or (b provided p)</c> is true where <c>a</c> is, whether <c>p</c> holds or not, and <c>a and (b provided p)</c>
    /// is false where <c>a</c> is. https://github.com/asc-community/AngouriMath/issues/3135
    /// </summary>
    [Trait("Area", "Discrete")]
    public sealed class AConditionOfOneSideTest
    {
        [Theory]
        [InlineData("not y = 0 or x > 0 and x < 0")]
        [InlineData("y = 1 or x > 0 and x < 0")]
        [InlineData("y = 1 and (x > 0 or x <= 0)")]
        [InlineData("y = 1 implies x > 0 or x <= 0")]
        [InlineData("not (y = 1 and (x > 0 or x <= 0))")]
        [InlineData("y = 1 or (true provided x > 0)")]
        [InlineData("y = 1 or (false provided x > 0)")]
        [InlineData("y = 1 and (true provided x > 0)")]
        [InlineData("y = 1 and (false provided x > 0)")]
        [InlineData("(y = 1 provided x > 0) or z = 1")]
        [InlineData("(true provided x > 0) or (true provided x > 1)")]
        [InlineData("(y = 1 provided x > 0) or (z = 1 provided x > 1)")]
        [InlineData("(y = 1 provided x > 0) and (z = 1 provided x > 1)")]
        [InlineData("(y = 1 provided x > 0) and (z = 1 provided x > 0)")]
        [InlineData("x > 0 and (y = 1 provided x > 0)")]
        [InlineData("not x = 0 and x/x = 1")]
        [InlineData("x = 0 or x/x = 1")]
        [InlineData("x = 0 and x/x = 1")]
        public void KeepsTheValues(string input)
        {
            var expr = input.ToEntity();
            var (inner, simplified) = (expr.InnerSimplified, expr.Simplify());
            foreach (var x in new[] { "-1", "0", "1/2", "2", "i" })
                foreach (var y in new[] { "0", "1" })
                    foreach (var z in new[] { "0", "1" })
                    {
                        Entity At(Entity e) => e.Substitute("x", x).Substitute("y", y).Substitute("z", z).Evaled;
                        Assert.True(At(expr) == At(inner), $"{inner} at x = {x}, y = {y}, z = {z}");
                        Assert.True(At(expr) == At(simplified), $"{simplified} at x = {x}, y = {y}, z = {z}");
                    }
        }

        [Fact]
        public void ADerivativeKeepsItsValueOffTheRealLine()
        {
            var derivative = "arccotan(sin(x))".ToEntity().Differentiate("x");
            var expected = (Entity.Number.Complex)derivative.Substitute("x", "1 + i").Evaled;
            var actual = Assert.IsAssignableFrom<Entity.Number.Complex>(derivative.Simplify().Substitute("x", "1 + i").Evaled);
            Assert.True((expected - actual).Abs() < 1e-50);
        }

        /// <summary>
        /// The condition put on the whole has a copy of a side in it, so written at each level of a nested statement
        /// it doubled with each. At 24 levels it has to stay in proportion to the statement.
        /// </summary>
        [Fact]
        public void TheConditionOfANestedStatementDoesNotDouble()
        {
            Entity statement = "x > 0 provided y > 0";
            for (var level = 0; level < 24; level++)
            {
                Entity next = $"x_{level} > {level} provided z_{level} > {level}";
                statement = (level % 2 == 0 ? statement | next : statement & next).InnerSimplified;
            }
            Assert.InRange(statement.Complexity, 1, 5000);
        }
    }
}
