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

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// A root of a modulus is real and not negative, so raising <c>sqrt(abs(x)) = -1</c> to
    /// <c>abs(x) = 1</c> adds the circle <c>e^(i r)</c>, none of whose members is a root. The equation
    /// has <c>x</c> only inside the modulus, so one member decides the family.
    /// https://github.com/asc-community/AngouriMath/issues/2712
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARadicalOfAModulusIsNeverNegativeTest
    {
        [Theory]
        [InlineData("sqrt(abs(x)) = -1")]
        [InlineData("sqrt(abs(x - 4) - 3) = -5")]
        [InlineData("sqrt(abs(x)) + 1 = 0")]
        [InlineData("sqrt(abs(x) + 1) = -1")]
        [InlineData("2 sqrt(abs(x)) + 3 = 0")]
        [InlineData("abs(x) ^ (1/4) = -1")]
        [InlineData("abs(x) ^ (3/4) = -1")]
        [InlineData("abs(x) ^ (3/2) = -8")]
        [InlineData("sqrt(abs(x)) * abs(x) = -8")]
        public void HasNoRoot(string equation)
            => Assert.Equal(Set.Empty, equation.ToEntity().Solve("x"));

        // Each answer is one family, every member of which is a root: |x| = 4 and |x| = 0, and not
        // the |x| = 1 and |x| = 1/4 the squares add.
        [Theory]
        [InlineData("sqrt(abs(x)) - abs(x) + 2", 4)]
        [InlineData("sqrt(abs(x)) + 2 abs(x)", 0)]
        [InlineData("sqrt(abs(x)) + abs(x)", 0)]
        [InlineData("sqrt(abs(x)) - 2", 4)]
        [InlineData("abs(x) ^ (3/2) - 8", 4)]
        public void HasOneCircleOfRoots(string residual, int modulus)
        {
            var root = Assert.Single(Assert.IsType<Set.FiniteSet>(residual.ToEntity().Equalizes(0).Solve("x")));
            foreach (var angle in new[] { "0", "1/3", "2", "-5/2" })
            {
                var member = root.Vars.Aggregate(root, (at, parameter) => at.Substitute(parameter, angle.ToEntity()));
                Assert.Equal(0, ((Entity.Number.Complex)(MathS.Abs(member) - modulus).Evaled).Abs().EDecimal.ToDouble(), 12);
                Assert.Equal(0, ((Entity.Number.Complex)residual.ToEntity().Substitute("x", member).Evaled).Abs().EDecimal.ToDouble(), 12);
            }
        }
    }
}
