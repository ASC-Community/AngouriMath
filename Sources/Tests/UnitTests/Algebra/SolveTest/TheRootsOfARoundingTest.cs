//
// Copyright (c) 2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// round takes a half to the even neighbour, so round(3/2) and round(5/2) are 2, and the roots of round(x) = 2 are
    /// [3/2; 5/2] with both ends, which were left out. Those of round(x) = 3 are (5/2; 7/2) without them.
    /// https://github.com/asc-community/AngouriMath/issues/3188
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class TheRootsOfARoundingTest
    {
        // Each member is written in a parameter t, the distance from the whole value.
        private static Entity MemberAt(string equation, string t)
        {
            var member = Assert.Single(Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x")));
            return member.Vars.Where(name => name.Name.StartsWith("t")).Aggregate(member, (e, name) => e.Substitute(name, t)).Evaled;
        }

        [Theory]
        [InlineData("round(x) = 2", "1/2", "5/2")]
        [InlineData("round(x) = 2", "-1/2", "3/2")]
        [InlineData("round(x) = 2", "0", "2")]
        [InlineData("round(x) = 0", "-1/2", "-1/2")]
        [InlineData("round(x) = -2", "1/2", "-3/2")]
        [InlineData("round(2 x) = 4", "1/2", "9/4")]
        [InlineData("round(x) = 3", "1/3", "10/3")]
        public void ARoot(string equation, string t, string root)
        {
            Assert.Equal(root.ToEntity().Evaled, MemberAt(equation, t));
            Assert.Equal(Entity.Boolean.True, equation.ToEntity().Substitute("x", root).Evaled);
        }

        [Theory]
        [InlineData("round(x) = 3", "1/2")]
        [InlineData("round(x) = 3", "-1/2")]
        [InlineData("round(x) = -1", "1/2")]
        [InlineData("round(x) = 2", "3/4")]
        public void NotARoot(string equation, string t) => Assert.Equal(MathS.NaN, MemberAt(equation, t));

        // A value with a name in it has the ends where it is even.
        [Theory]
        [InlineData(4, "9/2")]
        [InlineData(3, "NaN")]
        public void OfASymbol(int a, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, MemberAt("round(x) = a", "1/2").Substitute("a", a).Evaled);
    }
}
