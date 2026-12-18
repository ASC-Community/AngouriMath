//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Core
{
    /// <summary>
    /// <c>true or a</c>, <c>false and a</c> and <c>false implies a</c> evaluate to a truth value
    /// where <c>a</c> has none, and the domain condition of each says so: it asked both sides to
    /// have a value, so <c>y = 0 or arg(y) &lt;= 1</c> was undefined at <c>y = 0</c>.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/3002">#3002</a>
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class AConnectiveDecidedByOneSideHasAValueTest
    {
        private static Entity At(Entity condition, Entity y)
            => condition.Substitute("y", y).Evaled;

        [Theory]
        // Decided by the side that has a value at 0.
        [InlineData("y = 0 or arg(y) <= 1", "0", true)]
        [InlineData("arg(y) <= 1 or y = 0", "0", true)]
        [InlineData("not y = 0 and arg(y) <= 1", "0", true)]
        [InlineData("y = 0 and arg(y) <= 1", "0", false)]
        [InlineData("not y = 0 implies arg(y) <= 1", "0", true)]
        [InlineData("arg(y) <= 1 implies y = 0", "0", true)]
        // Not decided by it: the other side is needed, and has no value.
        [InlineData("not y = 0 or arg(y) <= 1", "0", false)]
        [InlineData("y = 0 implies arg(y) <= 1", "0", false)]
        [InlineData("y = 1 xor arg(y) <= 1", "0", false)]
        // Both sides have a value away from 0.
        [InlineData("y = 0 or arg(y) <= 1", "-1", true)]
        [InlineData("y = 0 and arg(y) <= 1", "2", true)]
        public void TheConditionSaysWhereTheValueIs(string statement, string y, bool hasAValue)
        {
            var entity = statement.ToEntity();
            Assert.Equal(hasAValue, !At(entity, y).IsNaN);
            Assert.Equal(hasAValue, At(entity.DomainCondition, y) == Boolean.True);
            Assert.Equal(hasAValue, At(entity.DomainConditionIn(Domain.Real), y) == Boolean.True);
        }

        /// <summary>The condition a square root's inversion writes, provided on its value.</summary>
        [Fact]
        public void AProvidedValueIsDefinedWhereItsConditionHolds()
        {
            var provided = "(2 - y)^2 provided 2 - y = 0 or -pi/2 < arg(2 - y) and arg(2 - y) <= pi/2".ToEntity();
            Assert.Equal(Boolean.True, At(provided.DomainCondition, 2));
            Assert.Equal(Boolean.True, At(provided.DomainConditionIn(Domain.Real), 2));
            Assert.Equal(Boolean.False, At(provided.DomainCondition, 3));
        }

        [Fact]
        public void TheSquareRootsZeroIsARealRoot()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var roots = "2^(((2 - y)^2 provided 2 - y = 0 or -pi/2 < arg(2 - y) and arg(2 - y) <= pi/2) + y) - 4".ToEntity().SolveEquation("y");
            Assert.Equal(MathS.Sets.Finite(1, 2), roots);
        }
    }
}
