//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.PatternsTest
{
    /// <summary>
    /// <c>phi(p^k) = p^(k - 1) (p - 1)</c> holds for a whole <c>k</c> from 1 on: <c>phi(2^0)</c> is 1 and not 1/2.
    /// https://github.com/asc-community/AngouriMath/issues/3179
    /// </summary>
    [Trait("Area", "PatternsTest")]
    public sealed class PhiOfAPowerOfAPrimeTest
    {
        [Theory]
        [InlineData("phi(2^x)", "x=0", "1")]
        [InlineData("phi(2^x)", "x=5", "16")]
        [InlineData("phi(3^n)", "n=0", "1")]
        [InlineData("phi(7^n) * 2", "n=0", "2")]
        [InlineData("phi(3^(n + 1))", "n=-1", "1")]
        [InlineData("phi(2^x) / 2^x", "x=0", "1")]
        [InlineData("phi(2^x) / 2^x", "x=3", "1/2")]
        public void HasTheSameValueSimplified(string input, string substitutions, string expected)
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
        [InlineData("forall n in ZZ+: phi(2^n) = 2^(n - 1)", "true")]
        [InlineData("forall n in ZZ*: phi(3^(n + 1)) = 2 * 3^n", "true")]
        [InlineData("forall n in ZZ+: phi(5^n) / 5^n = 4/5", "true")]
        [InlineData("forall n in ZZ*: phi(2^n) = 2^(n - 1)", "false")]
        public void IsUsedWhereTheExponentIsKnownToBeOne(string input, string expected)
            => Assert.Equal(expected.ToEntity(), input.ToEntity().Simplify());
    }
}
