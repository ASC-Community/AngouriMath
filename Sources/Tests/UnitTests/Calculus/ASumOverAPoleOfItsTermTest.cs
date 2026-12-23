//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using System.Linq;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A sum or a product has no value where a term of its range has none, though the closed form is of a term
    /// that has lost its poles: <c>k/k</c> is not 1 at <c>k = 0</c>.
    /// <see href="https://github.com/asc-community/AngouriMath/issues/3072"/>
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ASumOverAPoleOfItsTermTest
    {
        /// <summary>Ranges too long to be written out, over a pole and beside it.</summary>
        [Theory]
        [InlineData("sum(k/k, k, -1, 200)", "NaN")]
        [InlineData("sum(k/k, k, -200, 200)", "NaN")]
        [InlineData("sum(k/k, k, 0, 200)", "NaN")]
        [InlineData("sum(k/k, k, 1, 200)", "200")]
        [InlineData("sum(k/k, k, -200, -1)", "200")]
        [InlineData("sum((k + 1)! / k!, k, -1, 200)", "NaN")]
        [InlineData("sum((k + 1)! / k!, k, 0, 200)", "20301")]
        [InlineData("sum((k + 1/2)! / (k - 1/2)!, k, -200, 200)", "401/2")]
        [InlineData("sum(k^2 / k * 2^(-k), k, 0, +oo)", "NaN")]
        [InlineData("sum(k^2 / k * 2^(-k), k, 1, +oo)", "2")]
        [InlineData("product(k/k, k, -3, 200)", "NaN")]
        [InlineData("product(k/k, k, 1, 200)", "1")]
        [InlineData("product(2^(k/k), k, -3, 200)", "NaN")]
        public void ALongRange(string expression, string expected)
        {
            var (want, got) = (expected.ToEntity().Evaled, expression.ToEntity().Simplify().Evaled);
            if (want.IsNaN)
                Assert.True(got.IsNaN, $"{expression} is {got}");
            else
                Assert.Equal(want, got);
        }

        /// <summary>
        /// Ranges with a symbolic end: the closed form at each end is the range written out, a number where that is one
        /// and with no value where that has none.
        /// </summary>
        [Theory]
        [InlineData("sum(k/k, k, -1, n)")]
        [InlineData("sum(k/k, k, 0, n)")]
        [InlineData("sum(k/k, k, 1, n)")]
        [InlineData("sum(k/k, k, a, n)")]
        [InlineData("sum(k/k, k, n, 1)")]
        [InlineData("sum(k/k, k, n, -1)")]
        [InlineData("sum((k^2 - k)/k, k, -1, n)")]
        [InlineData("sum((k^2 - k)/k, k, a, n)")]
        [InlineData("sum((k + 1)!/k!, k, -3, n)")]
        [InlineData("sum((k + 1)!/k!, k, 0, n)")]
        [InlineData("sum((k + 1)!/k!, k, a, n)")]
        [InlineData("sum((3 - k)!/(2 - k)!, k, a, n)")]
        [InlineData("sum((k/2 + 1)!/(k/2)!, k, -3, n)")]
        [InlineData("sum(k^2/k * x^k, k, 0, n)")]
        [InlineData("sum(k^2/k * binomial(n, k), k, 0, n)")]
        [InlineData("product(k/k, k, -3, n)")]
        [InlineData("product(k/k, k, a, n)")]
        [InlineData("product(k/k, k, 1, n)")]
        [InlineData("product(2^(k/k), k, a, n)")]
        [InlineData("product(x^k, k, 0, n)")]
        [InlineData("product(x^k, k, 1, n)")]
        [InlineData("product(x^k, k, a, n)")]
        [InlineData("product(x^(3 - k), k, 1, n)")]
        [InlineData("product(x^(k + a), k, 0, n)")]
        [InlineData("product(x^(k^2 - 4), k, a, n)")]
        [InlineData("product((x - 1)^(k^2 - 2 k), k, 0, n)")]
        public void ASymbolicRange(string expression)
        {
            Entity written = expression;
            var closed = written.Simplify();
            foreach (var a in new[] { -4, -2, -1, 0, 1, 3 })
                foreach (var n in new[] { -5, -4, -3, -2, -1, 0, 1, 2, 5 })
                    foreach (var x in new[] { 0, 1, 2 })
                    {
                        // The sum of x^k is not asked at x = 0, where 0^0 is a term of it: see the remarks of GeometricSeries.
                        if (x == 0 && expression.StartsWith("sum"))
                            continue;
                        Entity At(Entity of) => of.Substitute("a", a).Substitute("n", n).Substitute("x", x).Evaled;
                        var (want, got) = (At(written), At(closed));
                        Assert.True(want.IsNaN ? got.IsNaN : want == got, $"{expression} at a = {a}, n = {n}, x = {x} is {got}, not {want}");
                    }
        }

        /// <summary>A term with a value at every index keeps its closed form with no condition on the range.</summary>
        [Theory]
        [InlineData("sum(k, k, a, n)")]
        [InlineData("sum(2^k, k, 0, n)")]
        [InlineData("sum(1/(k (k + 1)), k, 1, n)")]
        [InlineData("sum(k * k!, k, 0, n)")]
        [InlineData("product(k, k, 1, n)")]
        [InlineData("product(2^k, k, 0, n)")]
        public void ATermWithNoPoleGainsNoCondition(string expression)
            => Assert.DoesNotContain(expression.ToEntity().Simplify().Nodes, static node => node is Entity.Providedf(_, var condition)
                && condition.Nodes.Any(static part => part is Entity.Notf or Entity.Lessf or Entity.Orf));
    }
}
