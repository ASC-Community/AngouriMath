//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// A cube shifted, <c>a(x + h)^3 = k</c>, has <c>D0 = b^2 - 3ac = 0</c>, and Cardano's
    /// <c>C^3 = (D1 + sqrt(D1^2 - 4 D0^3)) / 2</c> is then <c>(D1 + |D1|) / 2</c>, which is 0 for a
    /// negative <c>D1</c>. Every root was taken for <c>-b/(3a)</c>, none was one, and
    /// <c>(x + 1)^3 = 2</c> was answered <c>{ }</c>. Found by a cross-check of equations in
    /// logarithms, one of which exponentiates to <c>3x^3 + 9x^2 + 9x + 1</c>; no issue was filed.
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AShiftedCubeTest
    {
        [Theory]
        [InlineData("(x + 1)^3 = 2", "-1", "2")]
        [InlineData("x^3 + 3x^2 + 3x - 1 = 0", "-1", "2")]
        [InlineData("3x^3 + 9x^2 + 9x + 1 = 0", "-1", "2/3")]
        [InlineData("x^3 - 3x^2 + 3x - 3 = 0", "1", "2")]
        // D1 positive, which was answered: (x + 1)^3 = -2.
        [InlineData("x^3 + 3x^2 + 3x + 3 = 0", "-1", "-2")]
        public void ItsRootsAreTheCubeRootsShifted(string equation, string shift, string cube)
        {
            var answer = Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.Equal(3, answer.Count);
            foreach (var unity in new[] { "1", "-1/2 + sqrt(3) / 2 * i", "-1/2 - sqrt(3) / 2 * i" })
            {
                // The real cube root of the cube, times each cube root of unity, shifted.
                var root = $"({shift}) + ({unity}) * sgn({cube}) * abs({cube})^(1/3)".ToEntity();
                Assert.Contains(answer, found => Number.IsZero((found - root).EvalNumerical()));
            }
        }

        /// <summary>
        /// With a name in the coefficients <c>D0</c> is not a number, and it was not read as 0 where it is 0 for every value
        /// of the name: <c>(x + y^2)^3 = 1</c> has <c>D0 = (3 y^2)^2 - 9 (y^2)^2</c> and <c>D1 = -27</c>, so <c>C</c> was the
        /// cube root of <c>(-27 + sqrt(27^2)) / 2</c>, which is 0, and each member divided 0 by it. Its three members had a
        /// value at no <c>y</c>, and the real root <c>1 - y^2</c> was lost, over the complex numbers and the reals alike.
        /// https://github.com/asc-community/AngouriMath/issues/3017
        /// </summary>
        [Theory]
        [InlineData("(x + y^2)^3 = 1", "-y^2", "1")]
        [InlineData("(x - 2 * y)^3 = 2", "2 * y", "2")]
        [InlineData("(x - y)^3 = y^2", "y", "y^2")]
        [InlineData("(2 * x + y)^3 = y", "-y / 2", "y / 8")]
        [InlineData("x^3 + 3 * y * x^2 + 3 * y^2 * x + y^3 - y - 1 = 0", "-y", "y + 1")]
        public void Issue3017_WithANameItsRootsAreTheCubeRootsShifted(string equation, string shift, string cube)
        {
            var answer = Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.Equal(3, answer.Count);
            foreach (var at in new[] { "-5/2", "2/3", "3" })
            {
                var values = answer.Select(found => found.Substitute("y", at).EvalNumerical()).ToList();
                foreach (var unity in new[] { "1", "-1/2 + sqrt(3) / 2 * i", "-1/2 - sqrt(3) / 2 * i" })
                {
                    var root = $"({shift}) + ({unity}) * sgn({cube}) * abs({cube})^(1/3)".ToEntity().Substitute("y", at).EvalNumerical();
                    Assert.Contains(values, value => Number.IsZero((value - root).EvalNumerical()));
                }
            }
        }

        /// <summary>Over the reals the real root of <c>(x + y^2)^3 = 1</c> is answered, and it is <c>1 - y^2</c>.</summary>
        [Fact]
        public void Issue3017_OverTheRealsTheRealRootIsAnswered()
        {
            FiniteSet answer;
            using (MathS.Settings.Codomain.Set(Domain.Real))
                answer = Assert.IsType<FiniteSet>("(x + y^2)^3 = 1".ToEntity().Solve("x"));
            var root = Assert.Single(answer);
            Assert.Equal(Number.Integer.Zero, (root - (1 - MathS.Sqr(MathS.Var("y")))).Simplify());
        }

        [Fact]
        public void ATripleRootIsStillOne()
            => Assert.Equal("{ -1 }".ToEntity(), "x^3 + 3x^2 + 3x + 1 = 0".ToEntity().Solve("x"));
    }
}
