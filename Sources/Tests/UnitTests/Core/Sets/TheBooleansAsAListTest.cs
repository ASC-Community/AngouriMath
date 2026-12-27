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
    /// <c>BB</c> is the special set with a list of members, <c>{ true, false }</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3182
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class TheBooleansAsAListTest
    {
        [Theory]
        [InlineData("BB = {true, false}", "true")]
        [InlineData("{true, false} = BB", "true")]
        [InlineData("BB subset {true, false}", "true")]
        [InlineData("BB subset {true, false, 1}", "true")]
        [InlineData("BB subset {true}", "false")]
        [InlineData("BB = {true}", "false")]
        [InlineData("ZZ subset {1}", "false")]
        public void IsAList(string input, string expected)
        {
            var entity = input.ToEntity();
            Entity right = expected.ToEntity();
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified);
            Assert.Equal(right, entity.Simplify());
        }
    }
}
