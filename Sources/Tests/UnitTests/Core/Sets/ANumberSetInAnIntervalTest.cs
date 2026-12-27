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
    /// A number set is in an interval to <c>+oo</c> that has its least member, where it has one:
    /// 1 for <c>ZZ+</c>, 0 for <c>ZZ*</c> and 2 for <c>PP</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3178
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class ANumberSetInAnIntervalTest
    {
        [Theory]
        [InlineData("ZZ+ subset [1; +oo)", "true")]
        [InlineData("ZZ+ subset (0; +oo)", "true")]
        [InlineData("ZZ+ subset (1; +oo)", "false")]
        [InlineData("ZZ+ subset [1; 5]", "false")]
        [InlineData("ZZ+ subset (-oo; +oo)", "true")]
        [InlineData("ZZ* subset [0; +oo)", "true")]
        [InlineData("ZZ* subset (-1; +oo)", "true")]
        [InlineData("ZZ* subset (0; +oo)", "false")]
        [InlineData("PP subset [2; +oo)", "true")]
        [InlineData("PP subset [3; +oo)", "false")]
        [InlineData("ZZ subset [1; +oo)", "false")]
        [InlineData("ZZ subset (-oo; +oo)", "true")]
        [InlineData("RR subset [0; +oo)", "false")]
        [InlineData("CC subset (-oo; +oo)", "false")]
        [InlineData("ZZ+ in powerset([1; +oo))", "true")]
        [InlineData("ZZ+ /\\ [1; +oo) = ZZ+", "true")]
        public void IsInIt(string input, string expected)
        {
            var entity = input.ToEntity();
            Entity right = expected.ToEntity();
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified);
            Assert.Equal(right, entity.Simplify());
        }
    }
}
