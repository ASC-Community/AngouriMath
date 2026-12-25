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
    /// A power of a whole number repeats modulo m where the exponent is not negative. <c>4^(20 - x)</c> is 1/4 at 21, whose
    /// residue modulo 3 is 1/4.
    /// https://github.com/asc-community/AngouriMath/issues/3208
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class AResidueOfAPowerWithANegativeExponentTest
    {
        [Theory]
        [InlineData("forall x in ZZ* : 4^(20 - x) mod 3 = 1", "true")]
        [InlineData("exists x in ZZ* : 2^(x - 20) mod 3 = 2", "false")]
        [InlineData("forall x in ZZ* : 3 divides 4^(20 - x) - 1", "true")]
        [InlineData("exists x in ZZ* : 2^(x^2 - 5 x) mod 3 = 2", "false")]
        public void IsNotReadOffTheFirstPeriod(string input, string wrong)
        {
            var entity = input.ToEntity();
            Entity notThis = wrong.ToEntity();
            Assert.NotEqual(notThis, entity.Evaled);
            Assert.NotEqual(notThis, entity.InnerSimplified);
            Assert.NotEqual(notThis, entity.Simplify());
        }

        [Theory]
        [InlineData("forall x in ZZ* : 4^x mod 3 = 1", "true")]
        [InlineData("forall x in ZZ+ : 4^(x - 1) mod 3 = 1", "true")]
        [InlineData("forall x in ZZ* : 4^(x - 1) mod 3 = 1", "false")]
        [InlineData("forall x in ZZ* : 2^(x^2 - x) mod 3 = 1", "true")]
        [InlineData("forall x in ZZ* : 3 divides 7^x - 4^x", "true")]
        [InlineData("forall x in ZZ+ : 5 divides 2^(4 x - 4) - 1", "true")]
        [InlineData("exists x in ZZ* : 2^(2 x) mod 3 = 2", "false")]
        [InlineData("forall x in ZZ* : 2 divides (-1)^(3 - x) + 1", "true")]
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
