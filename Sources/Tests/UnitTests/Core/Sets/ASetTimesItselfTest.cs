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
    /// Arithmetic of two sets takes every pair, of two equal ones too: <c>a * a</c> is <c>a^2</c> and <c>a - a</c> is 0
    /// for a number and not for a set, whose power takes the power of each member.
    /// https://github.com/asc-community/AngouriMath/issues/3184
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class ASetTimesItselfTest
    {
        [Theory]
        [InlineData("{1, -1} * {1, -1}", "{1, -1}")]
        [InlineData("{1, 2} * {1, 2}", "{1, 2, 4}")]
        [InlineData("2 in {1, 2} * {1, 2}", "true")]
        [InlineData("[-1; 1] * [-1; 1]", "[-1; 1]")]
        [InlineData("-1 in [-1; 1] * [-1; 1]", "true")]
        [InlineData("(-{1, 2}) * (-{1, 2})", "{1, 2, 4}")]
        [InlineData("gcd({4, 6}, {4, 6})", "{2, 4, 6}")]
        [InlineData("lcm({4, 6}, {4, 6})", "{4, 6, 12}")]
        [InlineData("{1, -1}^2", "{1}")]
        [InlineData("[-1; 1]^2", "[0; 1]")]
        [InlineData("[1; 2] * [1; 2] * [1; 2]", "[1; 8]")]
        public void IsEveryPair(string input, string expected)
        {
            var entity = input.ToEntity();
            Entity right = expected.ToEntity();
            Assert.Equal(right, entity.Evaled);
            Assert.Equal(right, entity.InnerSimplified);
            Assert.Equal(right, entity.Simplify());
        }

        [Fact]
        public void ARemainderIsOfEveryPair()
            => Assert.Equal("{0, 2, 4}".ToEntity(), "{4, 6} mod {4, 6}".ToEntity().Simplify());

        [Theory]
        [InlineData("[1; 2] - [1; 2]")]
        [InlineData("[a; b] - [a; b]")]
        [InlineData("[a; b] / [a; b]")]
        [InlineData("[a; b] * [a; b]")]
        [InlineData("ZZ * ZZ")]
        [InlineData("ZZ - ZZ")]
        [InlineData("x * [-1; 1] * [-1; 1]")]
        [InlineData("sin([0; 1]) - sin([0; 1])")]
        [InlineData("{ x : x > 0 } - { x : x > 0 }")]
        public void IsLeftWhereItIsNotCarriedOut(string input)
        {
            var entity = input.ToEntity();
            Assert.Equal(entity, entity.InnerSimplified);
            Assert.Equal(entity, entity.Simplify());
        }

        [Theory]
        [InlineData("[1; 2] + [1; 2]", "[2; 4]")]
        [InlineData("[a; b] + [a; b]", "[2 * a; 2 * b]")]
        [InlineData("{a, b} - {a, b}", "{0, a - b, b - a}")]
        [InlineData("iverson(1 in [a; 2]) - iverson(1 in [a; 2])", "0")]
        public void IsStillSimplified(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified, input.ToEntity().Simplify());
    }
}
