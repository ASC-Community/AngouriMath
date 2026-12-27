//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Core
{
    /// <summary>
    /// Whole numbers cut by an interval whose end is a name, <c>ZZ+ /\ [4; n]</c>, have a member or none by the value of
    /// the name, so a statement about their members is not read off their least one.
    /// https://github.com/asc-community/AngouriMath/issues/3177
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class AQuantifierOverWholeNumbersCutAtASymbolTest
    {
        [Theory]
        [InlineData("exists k in (ZZ+ /\\ [4; n]) : k = k", "true")]
        [InlineData("exists k in (ZZ+ /\\ [4; n]) : 1 = 1", "true")]
        [InlineData("forall k in (ZZ+ /\\ [4; n]) : 1 = 2", "false")]
        [InlineData("forall k in (ZZ+ /\\ [1; n]) : 2^k > 5", "false")]
        [InlineData("forall k in (ZZ /\\ [1; n]) : 2^k > 5", "false")]
        public void IsNotDecided(string input, string wrong)
        {
            var entity = input.ToEntity();
            Entity notThis = wrong.ToEntity();
            Assert.NotEqual(notThis, entity.Evaled);
            Assert.NotEqual(notThis, entity.InnerSimplified);
            Assert.NotEqual(notThis, entity.Simplify());
        }

        [Theory]
        [InlineData("exists k in (ZZ+ /\\ [4; 9]) : k = k", "true")]
        [InlineData("exists k in (ZZ+ /\\ [4; +oo)) : k = k", "true")]
        [InlineData("exists k in (ZZ+ /\\ [4; 3]) : k = k", "false")]
        [InlineData("forall k in (ZZ+ /\\ [4; 3]) : 1 = 2", "true")]
        [InlineData("forall k in (ZZ+ /\\ [1; +oo)) : 2^k > 5", "false")]
        [InlineData("forall k in (ZZ+ /\\ [1; 5]) : 2^k > 5", "false")]
        [InlineData("forall k in (ZZ+ /\\ [4; n]) : 1 = 1", "true")]
        public void IsStillDecided(string input, string expected)
        {
            var entity = input.ToEntity();
            var right = expected.ToEntity().Evaled;
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified.Evaled);
            Assert.Equal(right, entity.Simplify().Evaled);
        }
    }
}
