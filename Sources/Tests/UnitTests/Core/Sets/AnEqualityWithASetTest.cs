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
    /// An equality with a set on one side is one statement, not a set of the comparisons with its members.
    /// https://github.com/asc-community/AngouriMath/issues/3131
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class AnEqualityWithASetTest
    {
        [Theory]
        [InlineData("x = { x }")]
        [InlineData("{ x } = x")]
        [InlineData("x = { x, 1 }")]
        [InlineData("x = { 1, 2 }")]
        [InlineData("{ 1, 2 } = 1")]
        [InlineData("x + 1 = { x }")]
        public void StaysAStatement(string input)
        {
            Assert.Equal(input.ToEntity(), input.ToEntity().InnerSimplified);
            Assert.IsType<Entity.Equalsf>(input.ToEntity().Simplify());
        }

        [Theory]
        [InlineData("x = { x }", "{ x : x = { x } }")]
        [InlineData("{ x } = x", "{ x : { x } = x }")]
        [InlineData("x = { 1 }", "{ { 1 } }")]
        [InlineData("x = { y }", "{ { y } }")]
        [InlineData("x = { 1 } or x = { 2 }", "{ { 1 }, { 2 } }")]
        [InlineData("x = { 1 } and x = { 2 }", "{ }")]
        public void IsSolved(string input, string expected)
            => Assert.Equal(expected.ToEntity(), input.ToEntity().Solve("x"));
    }
}
