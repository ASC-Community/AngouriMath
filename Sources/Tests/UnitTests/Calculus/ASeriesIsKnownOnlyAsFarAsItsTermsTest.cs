//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Functions.Algebra;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The series Gruntz's algorithm expands in takes at most a fixed number of powers of what is left once the
    /// leading term is out -- in a binomial, geometric, exponential or logarithmic series, or a Taylor series --
    /// and it claimed the order it was asked for whether or not those powers reached it. sqrt(1 + w) asked for
    /// to w^32 had its terms only to w^23, and the ones missing were read as known to be 0. Two writings of one
    /// function then disagreed past w^23, and a coefficient that is 0,
    /// (sqrt(x) + sqrt(x + 1)) / (sqrt(x) (1 + sqrt(1 + 1/x))) - 1, was read as positive from a w^25 term of
    /// 2^-50, so the difference quotient of arsinh at sqrt(x) with the step e^(-x) had the limit +oo.
    /// https://github.com/asc-community/AngouriMath/issues/2850
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ASeriesIsKnownOnlyAsFarAsItsTermsTest
    {
        /// <summary>
        /// The quotient tends to arsinh'(u) = 1 / sqrt(1 + u^2), which at u = sqrt(x) is 1 / sqrt(1 + x) and at
        /// u = x + 1 is 1 / sqrt(1 + (x + 1)^2), both 0. mpmath, at 50 digits, has the first 0.30150937 at x = 10,
        /// 0.15617376 at x = 40 and 0.09950384 at x = 100. Each was +oo.
        /// </summary>
        [Theory]
        [InlineData("(arsinh(sqrt(x) + e^(-x)) - arsinh(sqrt(x))) / e^(-x)")]
        [InlineData("(arsinh(x + 1 + e^(-x)) - arsinh(x + 1)) / e^(-x)")]
        public void Issue2850_ADifferenceQuotientOfArsinhTendsToTheDerivative(string expression) =>
            Assert.Equal(Number.Integer.Zero, expression.ToEntity().Limit("x", "+oo".ToEntity()).Evaled);

        /// <summary>
        /// A series that cancels to every order it is known to is that order of a vanishing quantity, and tends to 0:
        /// the quotients of tanh lead with e^(2/x^2) / e^(2/x^2) - 1, which is 0, and tend to tanh'(u) = sech(u)^2,
        /// which is 0. Each was unevaluated, and (tanh(ln(x) + 1/x) - tanh(ln(x))) * x, the same but for the slower u,
        /// is no longer +oo.
        /// </summary>
        [Theory]
        [InlineData("(tanh(x + 1/x^2) - tanh(x)) / (1/x^2)")]
        [InlineData("(tanh(x + 1 + 1/x^3) - tanh(x + 1)) * x^3")]
        [InlineData("(tanh(sqrt(x) + 1/x^2) - tanh(sqrt(x))) / (1/x^2)")]
        public void Issue2850_ASeriesThatCancelsToItsOrderVanishes(string expression) =>
            Assert.Equal(Number.Integer.Zero, expression.ToEntity().Limit("x", "+oo".ToEntity()).Evaled);

        [Fact]
        public void Issue2850_ATanhQuotientAtALogarithmIsNotPlusInfinity()
        {
            var limit = "(tanh(ln(x) + 1/x) - tanh(ln(x))) * x".ToEntity().Limit("x", "+oo".ToEntity());
            Assert.True(limit is Limitf || limit.Evaled == Number.Integer.Zero, limit.Stringize());
        }

        /// <summary>
        /// The same quotient with arsinh written as the logarithm <c>Simplify</c> writes it in. Its limit is 0 as
        /// well, and the algorithm cannot tell the coefficient above from 0 at any order it carries the series to,
        /// so it is left unevaluated rather than answered +oo.
        /// </summary>
        [Fact]
        public void Issue2850_TheLogarithmicFormIsNotPlusInfinity()
        {
            var limit = "(ln(sqrt(x) + e^(-x) + sqrt((sqrt(x) + e^(-x))^2 + 1)) - ln(sqrt(x) + sqrt(x + 1))) / e^(-x)"
                .ToEntity().Limit("x", "+oo".ToEntity());
            Assert.True(limit is Limitf || limit.Evaled == Number.Integer.Zero, limit.Stringize());
        }

        /// <summary>
        /// The series itself: sqrt(1 + w) to w^32 has 24 terms, w^0 to w^23, and says it is known that far and no
        /// further. Below the order it does claim, its square is 1 + w exactly.
        /// </summary>
        [Fact]
        public void Issue2850_ASeriesCutShortByItsTermsSaysSo()
        {
            var w = Variable.CreateTemp(new Variable[] { "x" });
            var series = AsymptoticSeries.Expand(MathS.Sqrt(1 + w), w, -(Entity)"x", SeriesExponent.Of(32));
            Assert.NotNull(series);
            Assert.True(series!.Order.CompareTo(SeriesExponent.Of(24)) <= 0, series.Order.ToString());
            var square = series.Multiply(series);
            foreach (var term in square.Terms)
                Assert.Equal(
                    term.Key.CompareTo(SeriesExponent.Of(1)) <= 0 ? Number.Integer.One : Number.Integer.Zero,
                    term.Value.Evaled);
        }
    }
}
