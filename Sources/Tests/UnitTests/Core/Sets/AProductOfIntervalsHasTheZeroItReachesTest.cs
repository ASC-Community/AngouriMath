//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Core.Sets
{
    /// <summary>
    /// A closed end at 0 gives the product 0 with every member of the other interval: 0 is in <c>[0; 1] * (2; 3)</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3180
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class AProductOfIntervalsHasTheZeroItReachesTest
    {
        [Theory]
        [InlineData("[0; 1] * (2; 3)", "[0; 3)")]
        [InlineData("0 in [0; 1] * (2; 3)", "true")]
        [InlineData("(2; 3) * [0; 1]", "[0; 3)")]
        [InlineData("[-1; 0] * (2; 3)", "(-3; 0]")]
        [InlineData("[0; 1] / (2; 3)", "[0; 1/2)")]
        [InlineData("[-1; 0] / (2; 3)", "(-1/2; 0]")]
        [InlineData("[0; 1] * (0; 1)", "[0; 1)")]
        [InlineData("(0; 1) * (2; 3)", "(0; 3)")]
        [InlineData("(0; 1] * [2; 3)", "(0; 3)")]
        public void IsClosed(string input, string expected)
        {
            var entity = input.ToEntity();
            Entity right = expected.ToEntity();
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified);
            Assert.Equal(right, entity.Simplify());
        }

        /// <summary>An end only rounding makes 0 is not 0.</summary>
        [Fact]
        public void AnEndRoundedToZeroIsNotReached()
            => Assert.Equal(Entity.Boolean.False, "0 in [e^(-400000); 1] * (2; 3)".ToEntity().Simplify());
    }
}
