//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A geometric sum with a shifted exponent was summed as the shift's power of the base times
    /// the unshifted sum: <c>sum(y^(k - 2), k, 3, n)</c> was <c>(y^3 - y^(n + 1)) / (y^2 (1 - y))</c>,
    /// which has no value at <c>y = 0</c>, where every term is 0. Every power of the base in a
    /// closed form is now one the sum has or one above it. The values were checked by exact
    /// summation in SymPy.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2928">#2928</a>
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AGeometricSumAtABaseOfZeroTest
    {
        private static void AssertValue(string sum, string at, string expected)
        {
            foreach (var closed in new[] { sum.ToEntity().Simplify(), sum.ToEntity().Evaled })
            {
                Assert.DoesNotContain("sum(", closed.Stringize());
                var value = closed;
                foreach (var assignment in at.Split(','))
                {
                    var parts = assignment.Split('=');
                    value = value.Substitute(parts[0].Trim(), parts[1].Trim().ToEntity());
                }
                Assert.Equal(expected.ToEntity(), value.Evaled);
            }
        }

        [Theory]
        [InlineData("sum(y ^ (k - 2), k, 3, n)", "y = 0, n = 4", "0")]
        [InlineData("sum(y ^ (k - 2), k, 3, n)", "y = 0, n = 3", "0")]
        [InlineData("sum(y ^ (k - 2), k, 3, n)", "y = 0, n = 2", "0")]
        [InlineData("sum(y ^ (k - 2), k, 3, n)", "y = 2, n = 5", "14")]
        [InlineData("sum(y ^ (k - 2), k, 3, n)", "y = 1, n = 5", "3")]
        [InlineData("sum(y ^ (k - 1), k, 2, n)", "y = 0, n = 4", "0")]
        [InlineData("sum(y ^ (k - 1), k, 2, n)", "y = 3, n = 4", "39")]
        [InlineData("sum(y ^ (2 * k - 3), k, 2, n)", "y = 0, n = 4", "0")]
        [InlineData("sum(y ^ (2 * k - 3), k, 2, n)", "y = 2, n = 4", "42")]
        [InlineData("sum(y ^ (2 * k - 3), k, 2, n)", "y = -1, n = 4", "-3")]
        [InlineData("sum(y ^ (k + c), k, 0, n)", "y = 0, c = 1, n = 3", "0")]
        [InlineData("sum(y ^ (k + c), k, 0, n)", "y = 2, c = 1, n = 3", "30")]
        public void AShiftedExponentKeepsTheValueAtZero(string sum, string at, string expected)
            => AssertValue(sum, at, expected);

        // The empty range is 0 even where its neighbours have no value at y = 0: the first term
        // of sum(y^(k - 2), k, 1, n) is y^(-1).
        [Theory]
        [InlineData("sum(y ^ (k - 2), k, 1, n)", "y = 0, n = 0", "0")]
        [InlineData("sum(y ^ (k - 2), k, 1, n)", "y = 2, n = 0", "0")]
        [InlineData("sum(y ^ (k - 2), k, 1, n)", "y = 2, n = 3", "7/2")]
        [InlineData("sum(y ^ k, k, a, n)", "y = 0, a = -1, n = -2", "0")]
        [InlineData("sum(y ^ k, k, a, n)", "y = 2, a = 1, n = 3", "14")]
        // Each had no value: the two powers of the closed form are y^0 there.
        // https://github.com/asc-community/AngouriMath/issues/3193
        [InlineData("sum(y ^ (k - 1), k, 1, n)", "y = 0, n = 0", "0")]
        [InlineData("sum(y ^ k, k, 0, n)", "y = 0, n = -1", "0")]
        [InlineData("sum((1 - y) ^ k, k, 0, n)", "y = 1, n = -1", "0")]
        [InlineData("sum(y ^ (1 - k), k, 2, n)", "y = 0, n = 1", "0")]
        [InlineData("sum(k * y ^ (k - 1), k, 1, n)", "y = 0, n = 0", "0")]
        [InlineData("sum(y ^ (k - 1), k, 1, n)", "y = 3, n = 0", "0")]
        [InlineData("sum(y ^ (k - 1), k, 1, n)", "y = 3, n = 3", "13")]
        [InlineData("sum(y ^ (k - 1), k, 1, n)", "y = 0, n = 3", "1")]
        public void TheEmptyRangeIsZero(string sum, string at, string expected)
            => AssertValue(sum, at, expected);

        // With the index negated in the exponent the lowest power is the last term's, and the
        // closed form is the same series read backwards, not one over the ratio 1/y.
        [Theory]
        [InlineData("sum(y ^ (5 - k), k, 0, n)", "y = 0, n = 3", "0")]
        [InlineData("sum(y ^ (5 - k), k, 0, n)", "y = 0, n = 4", "0")]
        [InlineData("sum(y ^ (5 - k), k, 0, n)", "y = 2, n = 3", "60")]
        [InlineData("sum(y ^ (5 - k), k, 0, n)", "y = 1, n = 3", "4")]
        [InlineData("sum(k * y ^ (5 - k), k, 0, n)", "y = 0, n = 3", "0")]
        [InlineData("sum(k * y ^ (5 - k), k, 0, n)", "y = 0, n = 4", "0")]
        [InlineData("sum(k * y ^ (5 - k), k, 0, n)", "y = 2, n = 3", "44")]
        [InlineData("sum(k * y ^ (5 - k), k, 0, n)", "y = 1, n = 3", "6")]
        public void ANegatedIndexIsSummedFromTheLowestPower(string sum, string at, string expected)
            => AssertValue(sum, at, expected);

        [Theory]
        [InlineData("sum(k * y ^ (k - 2), k, 3, n)", "y = 0, n = 4", "0")]
        [InlineData("sum(k * y ^ (k - 2), k, 3, n)", "y = 2, n = 5", "62")]
        [InlineData("sum(k * y ^ (k - 2), k, 3, n)", "y = 1, n = 5", "12")]
        [InlineData("sum(k * y ^ (k - 2), k, 1, n)", "y = 0, n = 0", "0")]
        [InlineData("sum(k * y ^ (k - 2), k, 1, n)", "y = 2, n = 3", "17/2")]
        [InlineData("sum(k ^ 2 * y ^ (k - 2), k, 3, n)", "y = 0, n = 4", "0")]
        [InlineData("sum(k ^ 2 * y ^ (k - 2), k, 3, n)", "y = 2, n = 4", "82")]
        public void APolynomialTimesAShiftedPowerKeepsTheValueAtZero(string sum, string at, string expected)
            => AssertValue(sum, at, expected);

        [Theory]
        [InlineData("sum(y ^ (k - 2), k, 3, +oo)", "y = 0", "0")]
        [InlineData("sum(y ^ (k - 2), k, 3, +oo)", "y = 1/2", "1")]
        [InlineData("sum(k * y ^ (k - 2), k, 3, +oo)", "y = 0", "0")]
        [InlineData("sum(k * y ^ (k - 2), k, 3, +oo)", "y = 1/2", "4")]
        [InlineData("sum(x ^ (k + 3) / (k + 3)!, k, 0, +oo)", "x = 0", "0")]
        [InlineData("sum(x ^ (k + 5) / (k + 3)!, k, 0, +oo)", "x = 0", "0")]
        [InlineData("sum(k * x ^ (k + 3) / (k + 3)!, k, 0, +oo)", "x = 0", "0")]
        public void ASeriesKeepsTheValueAtZero(string sum, string at, string expected)
            => AssertValue(sum, at, expected);

        // A power below the factorial's shift divides by x, and the value at x = 0 is the one
        // term with x^0 -- or 0, or none where a term below it has a negative power.
        [Theory]
        [InlineData("sum(x ^ k / (k + 3)!, k, 0, +oo)", "x = 0", "1/6")]
        [InlineData("sum(x ^ (k + 1) / (k + 3)!, k, 0, +oo)", "x = 0", "0")]
        [InlineData("sum(x ^ k / (k + 3)!, k, 1, +oo)", "x = 0", "0")]
        [InlineData("sum(k * x ^ k / (k + 2)!, k, 0, +oo)", "x = 0", "0")]
        [InlineData("sum((k + 1) * x ^ k / (k + 2)!, k, 0, +oo)", "x = 0", "1/2")]
        [InlineData("sum(x ^ k / (k + 3)!, k, 0, +oo)", "x = 1", "e - 5/2")]
        public void AFactorialSeriesHasItsValueAtZero(string sum, string at, string expected)
        {
            foreach (var closed in new[] { sum.ToEntity().Simplify(), sum.ToEntity().Evaled })
            {
                Assert.DoesNotContain("sum(", closed.Stringize());
                var parts = at.Split('=');
                var value = closed.Substitute(parts[0].Trim(), parts[1].Trim().ToEntity()).EvalNumerical();
                var want = expected.ToEntity().EvalNumerical();
                Assert.True((value - want).Abs() < 1e-20, $"{closed.Stringize()} at {at} is {value.Stringize()}, not {expected}");
            }
        }
    }
}
