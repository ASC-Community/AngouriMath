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
    /// Two sides that differ by a number are compared once for every member, which says something only where they are real:
    /// <c>i + 1 &gt; i</c> has no value, so <c>forall x in CC : x + 1 &gt; x</c> is not true.
    /// https://github.com/asc-community/AngouriMath/issues/3209
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class AShiftedComparisonIsOfRealNumbersTest
    {
        [Theory]
        [InlineData("forall x in CC : x + 1 > x", "true")]
        [InlineData("forall x in CC \\ {0} : x + 1 > x", "true")]
        [InlineData("forall x in CC : x^2 + 1 >= x^2", "true")]
        [InlineData("exists x in CC : x > x + 1", "false")]
        [InlineData("forall x in {1, i} : x + 1 > x", "true")]
        [InlineData("forall x in RR : forall y in CC : x + y + 1 > x + y", "true")]
        public void IsNotDecidedOffTheRealLine(string input, string wrong)
        {
            var entity = input.ToEntity();
            Entity notThis = wrong.ToEntity();
            Assert.NotEqual(notThis, entity.Evaled);
            Assert.NotEqual(notThis, entity.InnerSimplified);
            Assert.NotEqual(notThis, entity.Simplify());
        }

        [Theory]
        [InlineData("exists x in CC : x + 1 > x", "true")]
        [InlineData("forall x in RR : x + 1 > x", "true")]
        [InlineData("forall x in RR : x^2 + 1 > x^2", "true")]
        [InlineData("exists x in RR : x > x + 1", "false")]
        [InlineData("forall x in QQ : x + 1 >= x", "true")]
        [InlineData("forall x in RR \\ {1} : x < x + 1", "true")]
        [InlineData("forall x in {1, 2} : x + 1 > x", "true")]
        [InlineData("forall y in RR : forall x in RR : x + y + 1 > x + y", "true")]
        [InlineData("forall x in RR : x + a + 1 > x + a", "true")]
        [InlineData("exists x in RR : forall y in RR : x^2 - y^2 >= 0", "false")]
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
