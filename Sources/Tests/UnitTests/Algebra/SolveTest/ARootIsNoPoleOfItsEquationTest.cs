//
// Copyright (c) 2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// A point where an equation has no value is no root of it: 0 / 0 is <c>NaN</c>, and <c>x / x = 1</c> was solved by
    /// every number, as <c>x ((x + a) / x) = a</c> was by 0.
    /// https://github.com/asc-community/AngouriMath/issues/3187
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARootIsNoPoleOfItsEquationTest
    {
        [Theory]
        [InlineData("x / x = 1", "0", "2")]
        [InlineData("x / x - 1 = 0", "0", "-1/2 + i")]
        [InlineData("3 / (x + 3) * (x + 3) = 3", "-3", "0")]
        [InlineData("(x - 1) / (x - 1) + x = 1 + x", "1", "0")]
        [InlineData("a / (x + a) * (x + a) = a", "-a", "1 - a")]
        [InlineData("ln(x) - ln(x) = 0", "0", "-1")]
        [InlineData("gamma(x) = gamma(x)", "-2", "1/2")]
        public void AnIdentityHoldsWhereItHasAValue(string equation, string pole, string other)
        {
            var solved = (Entity.Set)equation.ToEntity().Solve("x").Substitute("a", 5);
            Assert.True(solved.TryContains(pole.ToEntity().Substitute("a", 5).InnerSimplified, out var atThePole) && !atThePole, $"{pole} of {solved}");
            Assert.True(solved.TryContains(other.ToEntity().Substitute("a", 5).InnerSimplified, out var elsewhere) && elsewhere, $"{other} of {solved}");
        }

        [Fact]
        public void NorInAConjunction() => Assert.Equal(Entity.Set.Empty, "x / x = 1 and x = 0".ToEntity().Solve("x").InnerSimplified);

        // The second is a true root at a = 5.
        [Theory]
        [InlineData("x * ((x + a) / x) = a", null)]
        [InlineData("x * ((x + a) / (a * x)) = 1", null)]
        [InlineData("x * ((x^2 + a) / (a * x)) = 1", null)]
        [InlineData("x * (x + a) * ((x + a) / (a * x)) = a", "-10")]
        [InlineData("x * ((x^2 + a * x + 7) / (7 * x)) = 1", "-5")]
        public void NorIsAPoleARootBesideAName(string equation, string? root)
        {
            var solved = (Entity.Set)equation.ToEntity().Solve("x").Substitute("a", 5).InnerSimplified;
            Assert.True(solved.TryContains(0, out var atThePole) && !atThePole, solved.Stringize());
            if (root is { })
                Assert.True(solved.TryContains(root, out var there) && there, solved.Stringize());
        }
    }
}
