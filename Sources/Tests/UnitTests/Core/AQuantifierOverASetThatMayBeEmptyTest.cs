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
    /// Whether a set with a name in it has a member is not known, so a statement about its members whose body
    /// is <c>true</c> or <c>false</c> is left as it is: <c>exists x in [a; b] : true</c> is false where <c>b &lt; a</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3177
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class AQuantifierOverASetThatMayBeEmptyTest
    {
        [Theory]
        [InlineData("exists! x in [a; b]: true", "a=1;b=2", "false")]
        [InlineData("exists! x in [a; b]: true", "a=1;b=1", "true")]
        [InlineData("exists x in [a; b]: true", "a=1;b=0", "false")]
        [InlineData("exists x in [a; b]: true", "a=1;b=2", "true")]
        [InlineData("exists x in [a; b]: x = x", "a=1;b=0", "false")]
        [InlineData("exists x in [0; a]: true", "a=-1", "false")]
        [InlineData("forall x in [a; b]: false", "a=1;b=0", "true")]
        [InlineData("forall x in [a; b]: false", "a=0;b=1", "false")]
        [InlineData("exists x in { c provided c > 0 }: true", "c=-1", "false")]
        [InlineData("exists x in { c provided c > 0 }: true", "c=1", "true")]
        [InlineData("exists! x in { c provided c > 0 }: true", "c=-1", "false")]
        [InlineData("{ c provided c > 0 } subset {}", "c=-1", "true")]
        [InlineData("{ c provided c > 0 } subset {}", "c=1", "false")]
        [InlineData("{ c provided c > 0 } = {}", "c=-1", "true")]
        [InlineData("union({5}, x in { c provided c > 0 })", "c=-1", "{}")]
        [InlineData("union({5}, x in { c provided c > 0 })", "c=1", "{5}")]
        [InlineData("union({x}, x in { c provided c > 0 })", "c=-1", "{}")]
        [InlineData("union({x, 5}, x in { c provided c > 0 })", "c=-1", "{}")]
        [InlineData("intersection({x, 2}, x in { c provided c > 0, 2 })", "c=-1", "{2}")]
        public void IsDecidedOnceTheNamesHaveValues(string input, string substitutions, string expected)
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

        [Theory]
        [InlineData("exists x in (a; +oo): true", "true")]
        [InlineData("exists! x in [a; +oo): true", "false")]
        [InlineData("exists! x in [1; 1]: true", "true")]
        [InlineData("exists! x in [1; 2]: true", "false")]
        [InlineData("exists x in {a, b}: true", "true")]
        [InlineData("exists! x in {a}: true", "true")]
        [InlineData("exists x in [2; 1]: true", "false")]
        [InlineData("forall x in [a; b]: true", "true")]
        [InlineData("exists x in [a; b]: false", "false")]
        public void IsStillDecided(string input, string expected)
        {
            var entity = input.ToEntity();
            Entity right = expected.ToEntity();
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified);
            Assert.Equal(right, entity.Simplify());
        }

        [Theory]
        [InlineData("union([0; 1], x in [1; 0])")]
        [InlineData("intersection([0; 1], x in [1; 0])")]
        public void AFamilyOverAnEmptyIntervalHasNoMember(string input)
            => Assert.NotEqual("[0; 1]".ToEntity(), input.ToEntity().Simplify());
    }
}
