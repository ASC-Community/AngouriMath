//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// The limit of <c>x t</c> at +oo is infinite but at <c>x = 0</c>, where it is 0. Read as <c>x * (+oo)</c>, which has no value
    /// there, an inequality of it left out the 0, and so did a quantifier over it.
    /// https://github.com/asc-community/AngouriMath/issues/3220
    /// </summary>
    [Trait("Area", "Solve")]
    public sealed class AnInequalityOfALimitWithTheUnknownTest
    {
        [Theory]
        [InlineData("limit(x t, t, +oo) < 5")]
        [InlineData("limit(x t, t, +oo) <= 5")]
        [InlineData("limit(x t, t, +oo) > -5")]
        [InlineData("5 > limit(x t, t, +oo)")]
        [InlineData("limit(x t, t, +oo) + x < 5")]
        [InlineData("not limit(x t, t, +oo) >= 5")]
        [InlineData("limit(x^2 t, t, +oo) < 5")]
        [InlineData("integral(x, t, 0, +oo) < 5")]
        [InlineData("limit(x t, t, +oo) in (-5; 5)")]
        [InlineData("limit(x t, t, +oo) in [0; +oo)")]
        [InlineData("limit(x t, t, +oo) < 5 and x > -3")]
        public void HasTheZeroOfItsCoefficient(string statement)
        {
            var solved = statement.ToEntity().Solve("x");
            Assert.Contains(solved.Nodes, node => node is Entity.Set.ConditionalSet);
            Assert.Equal(Entity.Boolean.True, ((Entity)0).In(solved).Evaled);
        }

        [Theory]
        [InlineData("exists x in [0; 1] : limit(x t, t, +oo) < 5", true)]
        [InlineData("exists x in [0; 1] : limit(x t, t, +oo) in (-5; 5)", true)]
        [InlineData("exists x in RR : limit(x^2 t, t, +oo) < 5", true)]
        [InlineData("exists x in ZZ : limit(x t, t, +oo) = 0", true)]
        [InlineData("forall x in RR : limit(x^2 t, t, +oo) > 5", false)]
        [InlineData("forall x in RR : limit(x t, t, +oo) < 5 implies x < 0", false)]
        [InlineData("forall x in RR : integral(x^2, t, 0, +oo) > 5", false)]
        [InlineData("forall x in { 0 } : limit(x t, t, +oo) < 5", true)]
        public void IsAskedByAQuantifier(string statement, bool expected)
            => Assert.Equal((Entity)expected, statement.ToEntity().InnerSimplified);

        [Theory]
        [InlineData("forall x in [-2; -1] : limit(x t, t, +oo) < 5")]
        [InlineData("forall x in RR : limit(x + t, t, +oo) > 5")]
        [InlineData("exists x in RR : limit(x t, t, +oo) < 5")]
        [InlineData("forall x in RR : limit(x/t, t, +oo) < 5")]
        public void IsStillDecided(string statement)
            => Assert.Equal(Entity.Boolean.True, statement.ToEntity().InnerSimplified);

        [Theory]
        [InlineData("x * (+oo) < 5", "(-oo; 0)")]
        [InlineData("x + (+oo) > 5", "(-oo; +oo)")]
        [InlineData("limit(x + t, t, +oo) > 5", "(-oo; +oo)")]
        [InlineData("limit(x + 1/t, t, +oo) < 5", "(-oo; 5)")]
        [InlineData("limit((x t + 1)/(t + 2), t, +oo) <= 3", "(-oo; 3]")]
        public void IsStillSolved(string statement, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, statement.ToEntity().Solve("x").Evaled);
    }
}
