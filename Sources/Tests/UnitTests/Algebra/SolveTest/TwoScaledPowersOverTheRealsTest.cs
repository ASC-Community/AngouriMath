//
// Copyright (c) 2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// <c>c a^x = d b^x</c> has the one real root <c>ln(d/c) / ln(a/b)</c>. It was looked for numerically in <c>t = e^x</c>,
    /// where a root past the search's reach was answered with the empty set: <c>e^(2x) = 8 * 4^x</c>, whose root is 3.39,
    /// had none.
    /// https://github.com/asc-community/AngouriMath/issues/3190
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class TwoScaledPowersOverTheRealsTest
    {
        private static Entity.Set.FiniteSet Solved(string equation)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            return Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
        }

        // The numbers are ln(d/c) / ln(a/b), worked out apart.
        [Theory]
        [InlineData("e^(2x) = 2 * 4^(x + 1)", 3.3883370299)]
        [InlineData("e^(2x) - 8 * 4^x = 0", 3.3883370299)]
        [InlineData("5^x = 2 * 4^(x + 1)", 9.3188511585162)]
        [InlineData("pi^x = 2 * 3^x", 15.0299933848)]
        [InlineData("5^x = 2 * 3^x", 1.3569154489)]
        [InlineData("2 * 3^(x + 1) = 7 * 5^(1 - x)", 0.6512392538)]
        // A third term leaves it to the search, which is asked in x where it finds nothing real in e^x.
        [InlineData("e^(2x) = 8 * 4^x + 1", 3.3901888807)]
        [InlineData("5^x = 8 * 4^x + 1", 9.3188525320)]
        public void TheRoot(string equation, double expected)
        {
            var root = Assert.IsAssignableFrom<Entity.Number.Real>(Assert.Single(Solved(equation)).Evaled);
            Assert.Equal(expected, root.EDecimal.ToDouble(), 8);
        }

        [Theory]
        [InlineData("5^x + 2 * 3^x = 0")]
        [InlineData("e^(2x) + 8 * 4^x = 0")]
        [InlineData("9^x + 3^x + 1 = 0")]
        [InlineData("e^(1 - x) * 4^(3x) = -1/2")]
        public void NoRoot(string equation) => Assert.Empty(Solved(equation));
    }
}
