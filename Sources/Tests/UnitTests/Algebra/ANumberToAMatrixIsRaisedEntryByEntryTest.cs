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
    /// A number raised to a written matrix is a matrix, raised entry by entry, as <c>2 ^ [1, 2, 3]</c> is
    /// <c>[2, 4, 8]</c>. The rules <c>0 ^ x = 0</c> and <c>1 ^ x = 1</c> fired on the matrix first, so
    /// <c>0 ^ [1, 2, 3]</c> was <c>0 provided [True, True, True]</c> and <c>1 ^ [1, 2, 3]</c> was <c>1</c>. The
    /// rules for <c>log(b, 1)</c>, <c>0 mod b</c> and <c>binomial(n, 0)</c> did the same.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2949">#2949</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ANumberToAMatrixIsRaisedEntryByEntryTest
    {
        [Theory]
        [InlineData("0 ^ [1, 2, 3]")]
        [InlineData("1 ^ [1, 2, 3]")]
        [InlineData("0 ^ [[1, 2], [3, 4]]")]
        [InlineData("1 ^ [[1, 2], [3, 4]]")]
        [InlineData("0 ^ [1/2, 2 + i]")]
        [InlineData("1 ^ [1/2, -1, i]")]
        [InlineData("2 ^ [1, 2, 3]")]
        [InlineData("(-1) ^ [1, 2, 3]")]
        [InlineData("i ^ [1, 2, 3, 4]")]
        [InlineData("e ^ [0, 1, 2]")]
        public void APowerIsTakenEntryByEntry(string expr)
        {
            var power = Assert.IsType<Entity.Powf>(expr.ToEntity());
            var exponent = Assert.IsType<Entity.Matrix>(power.Exponent);
            AgreesEntryByEntry(power, exponent.With((_, _, entry) => MathS.Pow(power.Base, entry)));
        }

        [Theory]
        [InlineData("log([2, 3], 1)", "[log(2, 1), log(3, 1)]")]
        [InlineData("log([[2, 3], [4, 5]], 1)", "[[log(2, 1), log(3, 1)], [log(4, 1), log(5, 1)]]")]
        [InlineData("0 mod [2, 3]", "[0 mod 2, 0 mod 3]")]
        [InlineData("[2, 3] mod [2, 3]", "[2 mod 2, 3 mod 3]")]
        [InlineData("binomial([3, 4], 0)", "[binomial(3, 0), binomial(4, 0)]")]
        [InlineData("binomial([3, 4], -1)", "[binomial(3, -1), binomial(4, -1)]")]
        public void SoAreALogarithmARemainderAndABinomial(string expr, string entryByEntry)
            => AgreesEntryByEntry(expr.ToEntity(), Assert.IsType<Entity.Matrix>(entryByEntry.ToEntity()));

        private static void AgreesEntryByEntry(Entity expr, Entity.Matrix entryByEntry)
        {
            foreach (var answer in new[] { expr.Simplify(), expr.Evaled, expr.InnerSimplified })
            {
                var matrix = Assert.IsType<Entity.Matrix>(answer);
                Assert.Equal(entryByEntry.RowCount, matrix.RowCount);
                Assert.Equal(entryByEntry.ColumnCount, matrix.ColumnCount);
                for (var row = 0; row < matrix.RowCount; row++)
                    for (var column = 0; column < matrix.ColumnCount; column++)
                        Assert.Equal(entryByEntry[row, column].EvalNumerical(), matrix[row, column].EvalNumerical());
            }
        }

        // An entry with no value makes the matrix one, as [0 ^ 0, 1] is: 0 ^ [0, 1] has none, where it was 0 under a
        // condition made of a vector.
        [Theory]
        [InlineData("0 ^ [0, 1, 2]")]
        [InlineData("0 ^ [-1, 1, 2]")]
        public void AnEntryWithNoValueIsNoValue(string expr)
        {
            Assert.True(expr.ToEntity().Simplify().IsNaN);
            Assert.True(expr.ToEntity().Evaled.IsNaN);
        }

        // A symbolic entry keeps its own condition: 0 ^ x is 0 where Re(x) > 0, and 1 ^ x is 1.
        [Fact]
        public void ASymbolicEntryKeepsItsCondition()
        {
            var zero = Assert.IsType<Entity.Matrix>("0 ^ [x, 2]".ToEntity().Simplify());
            Assert.Equal(Entity.Number.Integer.Zero, zero[0].Substitute("x", 3).Evaled);
            Assert.True(zero[0].Substitute("x", -3).Evaled.IsNaN);
            Assert.Equal(Entity.Number.Integer.Zero, zero[1].Evaled);
            var one = Assert.IsType<Entity.Matrix>("1 ^ [x, y]".ToEntity().Simplify());
            Assert.Equal(Entity.Number.Integer.One, one[0].Substitute("x", 3).Evaled);
            Assert.Equal(Entity.Number.Integer.One, one[1].Substitute("y", -3).Evaled);
        }

        // A matrix under a condition is taken apart first, and the condition kept on the whole.
        [Fact]
        public void AMatrixUnderAConditionIsRaisedEntryByEntry()
            => Assert.Equal("[0, 0, 0] provided a > 0".ToEntity().InnerSimplified, "0 ^ ([1, 2, 3] provided a > 0)".ToEntity().Simplify());

        // A vector of ones is a vector: times a row it is an outer product, not the row.
        [Fact]
        public void AVectorOfOnesIsAVector()
            => Assert.Equal("[[1, 2], [1, 2]]".ToEntity(), "(1 ^ [1, 2]) * [1, 2]T".ToEntity().Simplify());

        // A matrix not written out has no entries to spread over: to it, of it or by it is left written.
        [Theory]
        [InlineData("0 ^ transpose(A)")]
        [InlineData("1 ^ transpose(A)")]
        [InlineData("log(transpose(A), 1)")]
        [InlineData("binomial(transpose(A), 0)")]
        [InlineData("0 mod transpose(A)")]
        public void AMatrixNotWrittenOutIsLeftWritten(string expr)
        {
            Assert.Equal(expr.ToEntity(), expr.ToEntity().Simplify());
            Assert.Equal(expr.ToEntity(), expr.ToEntity().Evaled);
        }

        // Numbers are unchanged.
        [Theory]
        [InlineData("0 ^ 2", "0")]
        [InlineData("1 ^ 5", "1")]
        [InlineData("x ^ 1", "x")]
        [InlineData("log(3, 1)", "0")]
        [InlineData("0 mod 3", "0")]
        [InlineData("binomial(3, 0)", "1")]
        public void ANumberIsUnchanged(string expr, string expected)
            => Assert.Equal(expected.ToEntity(), expr.ToEntity().Simplify());
    }
}
