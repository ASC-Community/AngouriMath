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
    /// <summary><c>s or not s</c> and <c>s implies s</c> are true where <c>s</c> has a truth value: <c>y/z = 1</c> has none at <c>z = 0</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3259</summary>
    [Trait("Area", "Discrete")]
    public sealed class AStatementOrItsNegationTest
    {
        [Theory]
        [InlineData("y/z = 1 or not y/z = 1")]
        [InlineData("not y/z = 1 or y/z = 1")]
        [InlineData("y/z = 1 implies y/z = 1")]
        [InlineData("1/z > 0 or not 1/z > 0")]
        [InlineData("abs(1/z) > 0 or not abs(1/z) > 0")]
        [InlineData("ln(z) > 0 or not ln(z) > 0")]
        [InlineData("tan(pi/2 * y) = 1 or not tan(pi/2 * y) = 1")]
        [InlineData("y > 0 implies y > 0")]
        [InlineData("sqrt(y) >= 0 implies sqrt(y) >= 0")]
        [InlineData("(y = 1 or 1/z = 1) implies (y = 1 or 1/z = 1)")]
        [InlineData("(y = 1 and 1/z = 1) implies (y = 1 and 1/z = 1)")]
        [InlineData("y = 1 or not y = 1")]
        public void HasAValueWhereTheStatementHas(string input)
        {
            var expr = input.ToEntity();
            var simplified = expr.Simplify();
            foreach (var y in new[] { "-1", "0", "1", "2", "i" })
                foreach (var z in new[] { "-1", "0", "1" })
                {
                    Entity At(Entity e) => e.Substitute("y", y).Substitute("z", z).Evaled;
                    Assert.True(At(expr) == At(simplified), $"{simplified} at y = {y}, z = {z}");
                }
        }

        [Fact]
        public void IsTrueWhereTheStatementAlwaysHasOne()
            => Assert.Equal(Entity.Boolean.True, "y = 1 or not y = 1".ToEntity().Simplify());
    }
}
