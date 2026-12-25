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
    /// A closed end taken out of the set is taken out of the image: <c>union({ x^2 }, x in [0; 1] \ {0})</c>
    /// is <c>(0; 1]</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3181
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class TheImageLeavesOutARemovedEndTest
    {
        [Theory]
        [InlineData("union({ x^2 }, x in [0; 1] \\ {0})", "(0; 1]")]
        [InlineData("0 in union({ x^2 }, x in [0; 1] \\ {0})", "false")]
        [InlineData("union({ x }, x in [0; 1] \\ {0})", "(0; 1]")]
        [InlineData("union({ x^2 + x }, x in [0; 1] \\ {0, 1/2})", "(0; 3/4) \\/ (3/4; 2]")]
        [InlineData("union({ x }, x in (0; 1] \\ {1})", "(0; 1)")]
        [InlineData("union({ 1/x }, x in [1; 2] \\ {1})", "[1/2; 1)")]
        [InlineData("union({ x^2 }, x in [0; 1] \\ {0, 1})", "(0; 1)")]
        [InlineData("union({ x^2 }, x in [0; sqrt(8)] \\ {2 * sqrt(2)})", "[0; 8)")]
        [InlineData("union({ x^2 }, x in [0; 1] \\ {5})", "[0; 1]")]
        [InlineData("union({ x }, x in RR \\ {0})", "(-oo; 0) \\/ (0; +oo)")]
        public void IsWithoutIt(string input, string expected)
        {
            var entity = input.ToEntity();
            Entity right = expected.ToEntity();
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified);
            Assert.Equal(right, entity.Simplify());
        }
    }
}
