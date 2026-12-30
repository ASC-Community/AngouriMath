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

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// Cardano's formula divides by a cube root that either sign of a square root serves for, and one of them makes it 0
    /// where the three roots are those of a shifted cube: the roots were <c>0/0</c> for that value of the letter.
    /// https://github.com/asc-community/AngouriMath/issues/3223
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ACubicWithALetterHasItsRootsForEachValueTest
    {
        /// <summary>Each member has a value there, solves the equation, and no two are the same.</summary>
        [Theory]
        [InlineData("x^3 + a*x - 1", "0")]
        [InlineData("x^3 + a*x - 1", "2")]
        [InlineData("x^3 + a*x - 1", "-5")]
        [InlineData("x^3 + a*x + 1", "0")]
        [InlineData("x^3 + a*x + 1", "-5")]
        [InlineData("x^3 + a*x^2 - 1", "0")]
        [InlineData("x^3 + a*x^2 - 1", "-3")]
        [InlineData("x^3 + a*x^2 - 1", "7/2")]
        [InlineData("2*x^3 + (a - 1)*x - 6", "1")]
        [InlineData("x^3 + (a^2 - 3)*x - 2", "sqrt(3)")]
        [InlineData("x^3 + (a^2 - 3)*x - 2", "-sqrt(3)")]
        public void EachValueGivesThreeRoots(string cubic, string value)
        {
            var solutions = Assert.IsType<Set.FiniteSet>($"{cubic} = 0".Solve("x"));
            var roots = solutions.Elements.Select(root => Assert.IsAssignableFrom<Complex>(root.Substitute("a", value).Evaled)).ToList();
            Assert.Equal(3, roots.Count);
            foreach (var root in roots)
            {
                Assert.True(root.IsFinite, $"{root}");
                var left = Assert.IsAssignableFrom<Complex>(cubic.ToEntity().Substitute("a", value).Substitute("x", root).Evaled);
                Assert.True((double)left.Abs().EDecimal < 1e-20, $"{left}");
            }
            for (var i = 0; i < 3; i++)
                for (var j = 0; j < i; j++)
                    Assert.True((double)((Complex)(roots[i] - roots[j]).Evaled).Abs().EDecimal > 1e-3);
        }
    }
}
