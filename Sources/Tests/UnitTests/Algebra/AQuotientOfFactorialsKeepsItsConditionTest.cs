//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// <c>x! / (x - 1)!</c> is <c>x</c> where <c>(x - 1)!</c> has a value, and at 0 it has none.
    /// https://github.com/asc-community/AngouriMath/issues/3185
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AQuotientOfFactorialsKeepsItsConditionTest
    {
        [Theory]
        [InlineData("x! / (x - 1)!")]
        [InlineData("(x + 1)! / x!")]
        [InlineData("x! / (x + 1)!")]
        [InlineData("(x + 2)! / x!")]
        [InlineData("(x + 1)! / (x - 1)!")]
        [InlineData("x! / (x + 3)!")]
        [InlineData("(1 + x)! / (3 + x)!")]
        [InlineData("x * (x - 1)!")]
        [InlineData("(x + 1) * x!")]
        [InlineData("(x + 3) * (2 + x)!")]
        [InlineData("x! * (x + 1) / x")]
        [InlineData("(2 x)! / (2 x - 1)!")]
        [InlineData("gamma(x + 1) / gamma(x)")]
        public void HasTheValuesItHadBefore(string input)
        {
            var expr = input.ToEntity();
            var simplified = expr.Simplify();
            var expanded = expr.Expand();
            foreach (var x in new[] { "-5", "-4", "-3", "-2", "-1", "0", "1", "2", "3", "-7/2", "-1/2", "1/2", "5/2" })
            {
                var value = expr.Substitute("x", x).Evaled;
                Assert.True(IsNear(value, simplified.Substitute("x", x).Evaled), $"{simplified} at {x} is not {value}");
                Assert.True(IsNear(value, expanded.Substitute("x", x).Evaled), $"{expanded} at {x} is not {value}");
            }

            static bool IsNear(Entity one, Entity other)
                => one.IsNaN && other.IsNaN || one is Entity.Number.Complex a && other is Entity.Number.Complex b && (a - b).Abs() < 1e-50;
        }

        [Theory]
        [InlineData("x! / (x - 1)!", "x provided x in ZZ implies x >= 1")]
        [InlineData("(x + 1) * x!", "(1 + x)! provided not x + 1 = 0")]
        [InlineData("(x - 1)! / (x + 1)!", "1 / (x * (x + 1)) provided x in ZZ implies x >= 1")]
        [InlineData("5! / 3!", "20")]
        public void IsStillShortened(string input, string expected)
        {
            var simplified = input.ToEntity().Simplify();
            Assert.True(simplified.Complexity <= expected.ToEntity().Complexity, simplified.Stringize());
        }
    }
}
