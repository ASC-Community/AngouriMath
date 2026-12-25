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
    /// Over the reals, a base of modulus 1 to a real power runs round the unit circle, so an equation in it has a family
    /// of real roots, where one root or none was answered: <c>(-1)^x = 1</c> was <c>{ 0 }</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3189
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class TheRealRootsOfAPowerOfModulusOneTest
    {
        private static bool HasRoot(string equation, string at)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.True(equation.ToEntity().Solve("x").TryContains(at, out var contains));
            return contains;
        }

        [Theory]
        [InlineData("(-1)^x = 1", "0")]
        [InlineData("(-1)^x = 1", "2")]
        [InlineData("(-1)^x = 1", "-14")]
        [InlineData("(-1)^x = 1 and x > 0 and x < 7", "4")]
        [InlineData("(-1)^x = -1", "7")]
        [InlineData("(-1)^(2 x) = 1", "3")]
        [InlineData("2 * (-1)^x + 1 = 3", "8")]
        [InlineData("i^x = 1", "8")]
        [InlineData("i^x = -1", "-6")]
        // Lambert's function of a number off the real line answered none.
        [InlineData("(-1)^x + x = 0", "1")]
        [InlineData("(-1)^x * x = 3", "-3")]
        [InlineData("(-1)^x + x = 5", "4")]
        public void ARoot(string equation, string root) => Assert.True(HasRoot(equation, root));

        [Theory]
        [InlineData("(-1)^x = 1", "1")]
        [InlineData("(-1)^x = 1", "1/2")]
        [InlineData("(-1)^x = -1", "2")]
        [InlineData("(-1)^x = 2", "0")]
        [InlineData("i^x = 1", "2")]
        public void NotARoot(string equation, string point) => Assert.False(HasRoot(equation, point));
    }
}
