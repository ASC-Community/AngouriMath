//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A sum over no index is 0 whatever its term is. The closed form was used at the empty range <c>to = from - 1</c> as well,
    /// with the condition of the term: <c>sum(1/x, k, 1, n)</c> had no value at <c>n = 0</c>, <c>x = 0</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3072
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnEmptySumIsNothingTest
    {
        [Theory]
        [InlineData("sum(1/x, k, 1, n)", 1)]
        [InlineData("sum(k/x, k, 1, n)", 1)]
        [InlineData("sum(k^2/x, k, m, n)", 4)]
        [InlineData("sum(ln(x), k, 1, n)", 1)]
        [InlineData("sum(2^k/x, k, 1, n)", 1)]
        [InlineData("sum(k*2^k/x, k, 1, n)", 1)]
        [InlineData("sum(a^k/x, k, 1, n)", 1)]
        [InlineData("sum(k*a^k/x, k, 1, n)", 1)]
        [InlineData("sum(k*k!/x, k, 0, n)", 0)]
        public void WhereTheTermHasNoValue(string sum, int from)
        {
            var closed = sum.ToEntity().InnerSimplified;
            Assert.DoesNotContain(closed.Nodes, node => node is Entity.Summationf);
            Entity At(int n) => closed.Substitute("m", from).Substitute("a", 3).Substitute("x", 0).Substitute("n", n).Evaled;
            Assert.Equal(Integer.Zero, At(from - 1));
            Assert.Equal(Integer.Zero, At(from - 2));
            // With a term it has none, 1/0 being one.
            Assert.False(At(from) is Complex { IsFinite: true });
        }

        /// <summary><c>(n + 1)! - a!</c> is no difference where <c>a!</c> has no value.</summary>
        [Fact]
        public void OfAFactorialFromANegativeIndex()
            => Assert.Equal(Integer.Zero, "sum(k*k!, k, a, n)".ToEntity().InnerSimplified.Substitute("a", -2).Substitute("n", -3).Evaled);

        /// <summary>Where the term has a value everywhere the formula covers the empty range, and stays as it was.</summary>
        [Theory]
        [InlineData("sum(k, k, 1, n)", "n >= 0")]
        [InlineData("sum(2^k, k, 1, n)", "n >= 0")]
        [InlineData("sum(k*k!, k, 0, n)", "n >= -1")]
        public void OfATermThatAlwaysHasOne(string sum, string range)
            => Assert.Contains(range.ToEntity(), sum.ToEntity().InnerSimplified.Nodes);

        /// <summary>The terms of a short sum stayed written, and it could not be evaluated to a number.</summary>
        [Theory]
        [InlineData("sum(ln(2), k, 1, 3)", "3 * ln(2)")]
        [InlineData("sum(sqrt(2) * k, k, 1, 3)", "6 * sqrt(2)")]
        [InlineData("sum(ln(2), k, 1, 200)", "200 * ln(2)")]
        [InlineData("product(ln(2), k, 1, 3)", "ln(2)^3")]
        [InlineData("product(ln(2), k, 1, 200)", "ln(2)^200")]
        [InlineData("sum(sum(sin(j), j, 1, 2), k, 1, 3)", "3 * (sin(1) + sin(2))")]
        public void AFiniteSumOfNumbersIsANumber(string operation, string expected)
        {
            var (value, right) = (operation.ToEntity().EvalNumerical(), expected.ToEntity().EvalNumerical());
            Assert.True((value - right).Abs() < 1e-40 * right.Abs(), $"{value.Stringize()} is not {right.Stringize()}");
        }

        /// <summary>And simplified it is as exact as before.</summary>
        [Fact]
        public void SimplifiedItStaysExact()
            => Assert.Equal("3 * ln(2)".ToEntity(), "sum(ln(2), k, 1, 3)".ToEntity().Simplify());
    }
}
