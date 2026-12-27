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
    /// Two set builders are written in one bound name, and that name is not one the other has free:
    /// the union of <c>{ x : x > y }</c> and <c>{ y : y &lt; x }</c> was read with <c>x &lt; x</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3175
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class SetBuildersWithDifferentNamesTest
    {
        [Theory]
        [InlineData("3 in ({ x : x > y } /\\ { y : y < x })", "x=5;y=1", "true")]
        [InlineData("0 in ({ x : x > y } \\/ { y : y < x })", "x=5;y=1", "true")]
        [InlineData("3 in ({ x : x > y } \\ { y : y < x })", "x=5;y=1", "false")]
        [InlineData("7 in ({ x : x > y } /\\ { y : y < x })", "x=5;y=1", "false")]
        public void AMemberIsTheSameBeforeAndAfter(string input, string substitutions, string expected)
        {
            Entity At(Entity entity)
            {
                foreach (var part in substitutions.Split(';'))
                    entity = entity.Substitute(part.Split('=')[0], part.Split('=')[1].ToEntity());
                return entity.Evaled;
            }
            var entity = input.ToEntity();
            Entity right = expected.ToEntity();
            Assert.Equal(right, At(entity));
            Assert.Equal(right, At(entity.InnerSimplified));
            Assert.Equal(right, At(entity.Simplify()));
        }

        [Fact]
        public void TheIntersectionIsNotEmpty()
            => Assert.IsNotType<Entity.Set.FiniteSet>("{ x : x > y } /\\ { y : y < x }".ToEntity().Simplify());

        [Theory]
        [InlineData("{ x : x > x }", "{ y : x > y }", false)]
        [InlineData("{ x : x = x }", "{ y : x = y }", false)]
        [InlineData("{ x : x > 0 }", "{ y : y > 0 }", true)]
        [InlineData("{ x : x > y }", "{ z : z > y }", true)]
        public void AreEqual(string left, string right, bool expected)
            => Assert.Equal(expected, left.ToEntity() == right.ToEntity());

        [Fact]
        public void AFilterDoesNotCapture()
        {
            var filtered = new Entity.Set.ConditionalSet("x", "x > 0").Filter("y > x", "y");
            Assert.True(((Entity)filtered).Substitute("x", 3).InnerSimplified is Entity.Set set && set.Contains(5) && !set.Contains(2));
        }
    }
}
