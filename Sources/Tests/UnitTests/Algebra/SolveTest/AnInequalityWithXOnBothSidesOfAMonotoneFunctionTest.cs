//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// An inequality with <c>x</c> on both sides of a logarithm, an exponential or a square root threw
    /// <c>NotSufficientlySupportedException</c>: <c>sqrt(x + 5) &lt;= x</c> and <c>exp(x) &gt; exp(3x - 1)</c> had no answer.
    /// The same increasing function on both sides compares its arguments, where they are defined, and a square root
    /// against an expression is squared where both sides are nonnegative.
    /// https://github.com/asc-community/AngouriMath/issues/2660
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnInequalityWithXOnBothSidesOfAMonotoneFunctionTest
    {
        [Theory]
        [InlineData("sqrt(x + 5) <= x", "[(1 + sqrt(21))/2; +oo)")]
        [InlineData("sqrt(4 - x) <= x - 1", "[(1 + sqrt(13))/2; 4]")]
        [InlineData("exp(x) > exp(3x - 1)", "(-oo; 1/2)")]
        [InlineData("ln(x) < ln(4 - x)", "(0; 2)")]
        [InlineData("sqrt(x) < sqrt(2 - x)", "[0; 1)")]
        public void TheAnswerIsTheSetItHoldsOn(string inequality, string expected)
            => Assert.Equal(expected.ToEntity().Simplify(), inequality.ToEntity().Solve("x").Simplify());

        /// <summary>
        /// Checked at points on both sides of each endpoint against the inequality evaluated there, rather than by how
        /// the answer prints.
        /// </summary>
        [Theory]
        [InlineData("sqrt(x + 5) <= x")]
        [InlineData("sqrt(x + 5) >= x")]
        [InlineData("sqrt(2 - x) < x")]
        [InlineData("sqrt(2 - x) > x")]
        [InlineData("x - 1 >= sqrt(x + 1)")]
        [InlineData("exp(2x) <= exp(x + 1)")]
        [InlineData("(1/2)^x < (1/2)^(3 - x)")]
        [InlineData("ln(2x + 1) > ln(x + 3)")]
        // Answered as two adjacent intervals, [-3; 0) and [0; (1 + sqrt(13))/2), and checked as a set.
        [InlineData("sqrt(x + 3) > x")]
        [InlineData("x < sqrt(x + 3)")]
        public void TheAnswerHoldsExactlyWhereTheInequalityDoes(string inequality)
        {
            Variable x = "x";
            var solved = (Set)inequality.ToEntity().Solve(x).Simplify();
            foreach (var point in new Entity[] { -7, -5, -3, "-5/2".ToEntity(), -2, "-3/2".ToEntity(), -1, "-1/2".ToEntity(), 0,
                                                 "1/4".ToEntity(), "1/2".ToEntity(), 1, "3/2".ToEntity(), 2, "5/2".ToEntity(),
                                                 3, "7/2".ToEntity(), 4, 5, 7, 11 })
            {
                var holds = inequality.ToEntity().Substitute(x, point).Simplify();
                if (holds is not Boolean truth)
                    continue; // no value there: neither in nor out says anything
                Assert.True(solved.Contains(point) == (bool)truth,
                    $"{inequality} solved to {solved}, which disagrees with it at x = {point}");
            }
        }
    }
}
