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
    /// The answer to an inequality with a symbol in its leading coefficient has a case for the coefficient being 0. For
    /// one that is not strict that case includes the points where both sides are equal, which the roots, written over
    /// that coefficient, do not add. https://github.com/asc-community/AngouriMath/issues/3163
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ANonStrictInequalityWhereASymbolIsZeroTest
    {
        private static readonly string[] points = { "-7", "-2", "-1", "-1/2", "0", "1/2", "1", "2", "5/2", "7" };

        // The answer with the symbols put in holds at a point exactly where the inequality does.
        [Theory]
        [InlineData("a x + b >= 0", "0", "0")]
        [InlineData("a x + b >= 0", "0", "1")]
        [InlineData("a x + b >= 0", "0", "-1")]
        [InlineData("a x + b >= 0", "2", "1")]
        [InlineData("a x + b >= 0", "-2", "1")]
        [InlineData("a x + b <= 0", "0", "0")]
        [InlineData("a x + b > 0", "0", "0")]
        [InlineData("a x >= b x", "1", "1")]
        [InlineData("a x^2 + b x >= 0", "0", "0")]
        [InlineData("a x^2 + b x >= 0", "0", "-2")]
        [InlineData("a x^2 >= b", "0", "0")]
        [InlineData("1/(a x + b) >= 0", "0", "0")]
        [InlineData("(a x + b)/(x - 1) >= 0", "0", "0")]
        [InlineData("(a x + b)/(x - 1) >= a", "1", "-1")]
        public void OfTwoSymbols(string inequality, string a, string b) => HoldsWhereTheInequalityDoes(inequality, a, b);

        [Theory]
        [InlineData("a x <= a", "0")]
        [InlineData("a x <= a", "1")]
        [InlineData("a x <= a", "-1")]
        [InlineData("a x <= 1", "0")]
        [InlineData("a x >= 0", "0")]
        [InlineData("a x > 0", "0")]
        [InlineData("a x^2 + x - 2 >= 0", "0")]
        [InlineData("a x^2 + x - 2 >= 0", "1")]
        [InlineData("a x^2 + x - 2 >= 0", "-1/8")]
        [InlineData("a x^2 + x - 2 <= 0", "0")]
        [InlineData("a x^2 + x >= 0", "0")]
        [InlineData("a x^2 >= 0", "0")]
        [InlineData("a x^2 <= 0", "0")]
        [InlineData("a (x - 1) (x - 2) <= 0", "0")]
        [InlineData("(x - a)/(x - 1) >= 1", "1")]
        [InlineData("(x - a)/(x - 1) >= 1", "2")]
        [InlineData("1/(a x) >= 0", "0")]
        [InlineData("x/(a x + 1) >= 0", "0")]
        [InlineData("a/x >= 0", "0")]
        [InlineData("not (a x > 0)", "0")]
        [InlineData("x^2 >= a", "0")]
        public void OfOneSymbol(string inequality, string a) => HoldsWhereTheInequalityDoes(inequality, a, "0");

        private static void HoldsWhereTheInequalityDoes(string inequality, string a, string b)
        {
            Entity With(Entity expr) => expr.Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity());
            var solutions = Assert.IsAssignableFrom<Set>(With(inequality.ToEntity().Solve("x")).Simplify());
            var asked = With(inequality.ToEntity());
            foreach (var point in points)
            {
                Assert.True(solutions.TryContains(point.ToEntity(), out var contained), $"{point} in {solutions}");
                // Where a side has no value the inequality does not hold.
                Assert.True(contained == (asked.Substitute("x", point.ToEntity()).Evaled == Boolean.True), $"{point} in {solutions}");
            }
        }
    }
}
