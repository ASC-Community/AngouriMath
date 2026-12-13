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
    /// The elimination's factor <c>-2 b / b</c> was the canonical quotient <c>-2 provided not b = 0</c>, and the entry
    /// made from it, <c>-2 d + 2 - (-2) (d - 1) provided not b = 0</c>, was 0 without anything reading it as 0: it
    /// was taken for a pivot, and the rank of <c>[[b, d - 1], [-2 b, -2 d + 2]]</c> was 2. Every matrix here has
    /// rows that are dependent for every value of the symbols; the ranks and forms are sympy's
    /// (<c>Matrix.rank(simplify=True)</c>, <c>Matrix.rref</c>).
    /// https://github.com/asc-community/AngouriMath/issues/2757
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class APivotsConditionDoesNotHideAZeroRowTest
    {
        [Theory]
        [InlineData("[[b, d - 1], [-2 b, -2 d + 2]]", 1)]
        [InlineData("[[b, d + 1], [-2 b, -2 d - 2]]", 1)]
        [InlineData("[[1, 0, 1], [1, b, d], [-3, -2 b, -2 d - 1]]", 2)]
        [InlineData("[[x, c, x], [x, b, d], [-3 x, -c - 2 b, -2 d - x]]", 2)]
        [InlineData("[[a + 1, a b, a + 1], [a + 1, b, a b], [-3 a - 3, -a b - 2 b, -2 a b - a - 1]]", 2)]
        [InlineData("[[a, b, a b], [a b, a + 1, t^2], [2 a b + 2 a, 2 a + 2 b + 2, 2 a b + 2 t^2]]", 2)]
        [InlineData("[[sin(x), d - 1], [-2 sin(x), -2 d + 2]]", 1)]
        // Dependent rows whose elimination makes entries past the canonical quotient's bound on size.
        [InlineData("[[-2*a*b + c + 3*x, -2*b*d + x^2, t^2 + t/2, 0], [a*(a*b/2 + a*x + t) - c, a*(a/2 + 3*d + 3*t) - 1, -2*a^2*b + a^2*x - t^2 - 2*x^2, a^2*x/2 + 2*a*b + a*t + 2], [c, 1, t^2 + 2*x^2, -2], [a*b/2 + a*x + t, a/2 + 3*d + 3*t, -2*a*b + a*x, (a*x + 4*b + 2*t)/2]]", 3)]
        [InlineData("[[sqrt(b), sqrt(a) + 1, 3*a], [3*sqrt(a) + 3, 3*a*sin(x), -3*(-a*b + t^2)], [sqrt(a) + 1, a*sin(x), a*b - t^2]]", 2)]
        // An entry that is 0 as a canonical quotient is 0 provided its denominator is not.
        [InlineData("[[b / a - b / a, 1], [0, 1]]", 1)]
        // Independent: the rank stays full.
        [InlineData("[[a, a], [1, 2]]", 2)]
        [InlineData("[[a b, b], [1, 1]]", 2)]
        [InlineData("[[x, 1, 0, a], [1, x^2, 1, 0], [b, 1, x, 1], [a, 0, 1, sqrt(x) + b]]", 4)]
        public void HasItsRank(string matrix, int rank)
            => Assert.Equal(rank, ((Matrix)matrix.ToEntity()).Rank);

        [Fact]
        public void TheReducedFormIsSympys()
        {
            var reduced = ((Matrix)"[[x, c, x], [x, b, d], [-3 x, -c - 2 b, -2 d - x]]".ToEntity()).ReducedRowEchelonForm;
            var expected = (Matrix)"[[1, 0, (b x - c d) / (x (b - c))], [0, 1, (d - x) / (b - c)], [0, 0, 0]]".ToEntity();
            for (var row = 0; row < 3; row++)
                for (var column = 0; column < 3; column++)
                {
                    var difference = (reduced[row, column] - expected[row, column]).Simplify();
                    while (difference is Providedf(var inner, _))
                        difference = inner;
                    Assert.Equal(Number.Integer.Zero, difference);
                }
        }
    }
}
