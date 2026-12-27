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
    /// A positive number to a power is positive where the exponent is real. <c>i x</c> mentions nothing but the whole number
    /// <c>x</c> and is not real, and <c>3^(i pi x / ln(3))</c> is -1 at 1.
    /// https://github.com/asc-community/AngouriMath/issues/3201
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class AnExponentialIsPositiveWhereItsExponentIsRealTest
    {
        [Theory]
        [InlineData("forall x in ZZ* : 3^(i pi x / ln(3)) > 0", "false")]
        [InlineData("forall x in ZZ* : 3 * 2^(i pi x / ln(2)) > 0", "false")]
        [InlineData("forall x in ZZ* : 2^x + (i x)^2 >= 0", "false")]
        public void IsFalseWhereTheExponentIsNotReal(string input, string expected)
        {
            var entity = input.ToEntity();
            var right = expected.ToEntity().Evaled;
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified.Evaled);
            Assert.Equal(right, entity.Simplify().Evaled);
        }

        [Theory]
        [InlineData("forall x in ZZ* : 2^x + 3^(i pi x / ln(3)) * 2^x >= 0", "true")]
        [InlineData("forall n in ZZ* : 2^(i n) > 0", "true")]
        [InlineData("forall n in ZZ* : 2^(sqrt(1 - n)) > 0", "true")]
        [InlineData("forall n in ZZ* : 2^(tan(pi n / 2)) > 0", "true")]
        [InlineData("forall n in ZZ* : 2^n + (1/(n - 1))^2 > 0", "true")]
        public void IsNotProvedWhereTheExponentIsNotReal(string input, string wrong)
        {
            var entity = input.ToEntity();
            Entity notThis = wrong.ToEntity();
            Assert.NotEqual(notThis, entity.Evaled);
            Assert.NotEqual(notThis, entity.InnerSimplified);
            Assert.NotEqual(notThis, entity.Simplify());
        }

        [Theory]
        [InlineData("forall x in ZZ* : 2^(-x) > 0", "true")]
        [InlineData("forall x in ZZ* : 2^x + 3^(x/2) > 0", "true")]
        [InlineData("forall x in ZZ* : 2^(2^x) > 0", "true")]
        [InlineData("forall x in ZZ* : 3^(-x - 1) + x^3 > 0", "true")]
        [InlineData("forall x in ZZ* : 2^(sqrt(x)) > 0", "true")]
        [InlineData("forall x in ZZ* : 2^(1/(x + 1)) > 0", "true")]
        [InlineData("forall x in ZZ+ : 2^(1/x) > 0", "true")]
        [InlineData("forall x in ZZ* : 2^(ln(x + 1)) > 0", "true")]
        [InlineData("forall x in ZZ* : 2^(sin(x)) > 0", "true")]
        [InlineData("forall x in ZZ* : (x + 1)! + 2^x > 0", "true")]
        public void IsStillProved(string input, string expected)
        {
            var entity = input.ToEntity();
            var right = expected.ToEntity().Evaled;
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified.Evaled);
            Assert.Equal(right, entity.Simplify().Evaled);
        }
    }
}
