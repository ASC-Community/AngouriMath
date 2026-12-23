//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// An inequality holds only where its expression has a value. The solver reads a quotient after
    /// a factor its numerator and denominator share has cancelled, so its answer had the points where
    /// that factor is zero, at which the quotient is 0/0: <c>(4x - x^3)/x &gt; 0</c> was
    /// <c>(-2; 2)</c>, with 0 in it, and <c>x/x &gt; 0</c> was <c>RR</c>. Found by a cross-check of
    /// rational inequalities against their exact values; no issue was filed.
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnInequalityHasNoSolutionWhereItHasNoValueTest
    {
        [Theory]
        [InlineData("(4x - x^3)/x > 0", "1", true)]
        [InlineData("(4x - x^3)/x > 0", "0", false)]
        [InlineData("x/x > 0", "5", true)]
        [InlineData("x/x > 0", "0", false)]
        [InlineData("(-x + 2x^2 - x^3)/x <= 0", "-3", true)]
        [InlineData("(-x + 2x^2 - x^3)/x <= 0", "0", false)]
        [InlineData("(x^2 - 1)/(x - 1) >= 0", "-1", true)]
        [InlineData("(x^2 - 1)/(x - 1) >= 0", "1", false)]
        [InlineData("(x^2 - 1)/(x^2 - 1) < 2", "1", false)]
        [InlineData("(x^2 - 1)/(x^2 - 1) < 2", "-1", false)]
        [InlineData("(x^2 - 1)/(x^2 - 1) < 2", "0", true)]
        public void APointWithoutAValueIsNotASolution(string inequality, string at, bool solves)
        {
            var answer = (Set)inequality.ToEntity().Solve("x");
            Assert.True(answer.TryContains(at.ToEntity(), out var contains), $"{at} undecided in {answer}");
            Assert.Equal(solves, contains);
        }

        /// <summary>
        /// A number is compared with a number only where both are real: at -1, <c>sqrt(x) + 1 > sqrt(x)</c> is
        /// <c>1 + i > i</c>. Solved through the difference of its sides, in which the root cancels, it was <c>RR</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3082">#3082</a>
        /// </summary>
        [Theory]
        [InlineData("sqrt(x) + 1 > sqrt(x)", "-1", false)]
        [InlineData("sqrt(x) + 1 > sqrt(x)", "0", true)]
        [InlineData("sqrt(x) + 1 > sqrt(x)", "4", true)]
        [InlineData("x^2 + sqrt(x) <= sqrt(x) + 4", "-2", false)]
        [InlineData("x^2 + sqrt(x) <= sqrt(x) + 4", "-1", false)]
        [InlineData("x^2 + sqrt(x) <= sqrt(x) + 4", "0", true)]
        [InlineData("x^2 + sqrt(x) <= sqrt(x) + 4", "2", true)]
        [InlineData("x^2 + sqrt(x) <= sqrt(x) + 4", "3", false)]
        [InlineData("x + sqrt(x) <= sqrt(x)", "-1", false)]
        [InlineData("x + sqrt(x) <= sqrt(x)", "0", true)]
        [InlineData("x + sqrt(x) <= sqrt(x)", "1", false)]
        [InlineData("x + sqrt(x^2 - 4) > sqrt(x^2 - 4)", "-3", false)]
        [InlineData("x + sqrt(x^2 - 4) > sqrt(x^2 - 4)", "1", false)]
        [InlineData("x + sqrt(x^2 - 4) > sqrt(x^2 - 4)", "2", true)]
        [InlineData("x + sqrt(x^2 - 4) > sqrt(x^2 - 4)", "5", true)]
        [InlineData("x + sqrt(-x^2 - 1) > sqrt(-x^2 - 1)", "-1", false)]
        [InlineData("x + sqrt(-x^2 - 1) > sqrt(-x^2 - 1)", "1", false)]
        [InlineData("arcsin(x) >= arcsin(x)", "-2", false)]
        [InlineData("arcsin(x) >= arcsin(x)", "-1", true)]
        [InlineData("arcsin(x) >= arcsin(x)", "1", true)]
        [InlineData("arcsin(x) >= arcsin(x)", "2", false)]
        [InlineData("x + arcsin(x) > arcsin(x)", "-1/2", false)]
        [InlineData("x + arcsin(x) > arcsin(x)", "0", false)]
        [InlineData("x + arcsin(x) > arcsin(x)", "1", true)]
        [InlineData("x + arcsin(x) > arcsin(x)", "2", false)]
        [InlineData("x + arccos(x) > arccos(x)", "1/2", true)]
        [InlineData("x + arccos(x) > arccos(x)", "1", true)]
        [InlineData("x + arccos(x) > arccos(x)", "2", false)]
        [InlineData("1/sqrt(x) >= 1/sqrt(x)", "-1", false)]
        [InlineData("1/sqrt(x) >= 1/sqrt(x)", "0", false)]
        [InlineData("1/sqrt(x) >= 1/sqrt(x)", "1", true)]
        [InlineData("x - 3 * sqrt(1 - x) < 2 - 3 * sqrt(1 - x)", "-5", true)]
        [InlineData("x - 3 * sqrt(1 - x) < 2 - 3 * sqrt(1 - x)", "1", true)]
        [InlineData("x - 3 * sqrt(1 - x) < 2 - 3 * sqrt(1 - x)", "3/2", false)]
        [InlineData("x - 3 * sqrt(1 - x) < 2 - 3 * sqrt(1 - x)", "3", false)]
        [InlineData("x + sqrt(x) + sqrt(x - 1) > sqrt(x) + sqrt(x - 1)", "1/2", false)]
        [InlineData("x + sqrt(x) + sqrt(x - 1) > sqrt(x) + sqrt(x - 1)", "1", true)]
        [InlineData("x + sqrt(x) + sqrt(x - 1) > sqrt(x) + sqrt(x - 1)", "2", true)]
        [InlineData("x + sqrt(x) - sqrt(x - 1) > sqrt(x) - sqrt(x - 1)", "1", true)]
        [InlineData("x + sqrt(x) - sqrt(x - 1) > sqrt(x) - sqrt(x - 1)", "2", true)]
        [InlineData("x + x * sqrt(x - 1) >= x * sqrt(x - 1)", "1/2", false)]
        [InlineData("x + x * sqrt(x - 1) >= x * sqrt(x - 1)", "1", true)]
        [InlineData("x + x * sqrt(x - 1) >= x * sqrt(x - 1)", "2", true)]
        [InlineData("x + x^(1/3) < x^(1/3)", "-8", true)]
        [InlineData("x + x^(1/3) < x^(1/3)", "-1", true)]
        [InlineData("x + x^(1/3) < x^(1/3)", "1", false)]
        [InlineData("x + i > i", "1", false)]
        [InlineData("x + i > i", "-1", false)]
        public void Issue3082_APointWhereASideIsNotRealIsNotASolution(string inequality, string at, bool solves)
        {
            foreach (var codomain in new[] { Domain.Complex, Domain.Real })
            {
                using var _ = MathS.Settings.Codomain.Set(codomain);
                var answer = (Set)inequality.ToEntity().Solve("x");
                Assert.True(answer.TryContains(at.ToEntity(), out var contains), $"{at} undecided in {answer}");
                Assert.Equal(solves, contains);
            }
        }

        /// <summary>
        /// Over the complex numbers a side is read by its value, whatever its parts are: <c>sqrt(x)/sqrt(x)</c> is 1 at
        /// -2, and <c>x sqrt(x - 1)</c> is 0 at 0. The sign of the quotient was read from the product of its parts,
        /// which is <c>-2</c> at -2, and the answer had -2 and not -1/2.
        /// </summary>
        [Theory]
        [InlineData("sqrt(x)/sqrt(x) + x > 0", "-2", false)]
        [InlineData("sqrt(x)/sqrt(x) + x > 0", "-1/2", true)]
        [InlineData("sqrt(x)/sqrt(x) + x > 0", "3", true)]
        [InlineData("x + x * sqrt(x - 1) >= x * sqrt(x - 1)", "0", true)]
        [InlineData("sqrt(x)^2 > -5", "-1", true)]
        public void Issue3082_OverTheComplexNumbersASideIsReadByItsValue(string inequality, string at, bool solves)
        {
            var answer = (Set)inequality.ToEntity().Solve("x");
            Assert.True(answer.TryContains(at.ToEntity(), out var contains), $"{at} undecided in {answer}");
            Assert.Equal(solves, contains);
        }

        /// <summary>Sides made of x and real numbers by arithmetic are real everywhere, and their answers do not change.</summary>
        [Theory]
        [InlineData("x + 1 > x", "RR")]
        [InlineData("x^2 >= 4", "(-oo; -2] \\/ [2; +oo)")]
        [InlineData("x + 1/x > 1/x", "(0; +oo)")]
        [InlineData("x + a > a", "(0; +oo)")]
        [InlineData("x + sin(x) > sin(x)", "(0; +oo)")]
        [InlineData("piecewise(-x + 5 provided x >= -4, 2 * x + 1) > 0", "[-4; 5)")]
        public void Issue3082_AnInequalityBetweenRealSidesIsAnsweredAsBefore(string inequality, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified, inequality.ToEntity().Solve("x").InnerSimplified);

        /// <summary>
        /// Where a part that is not polynomial cancels, an inequality that is not strict includes the roots of what is
        /// left, exactly. The equation's roots were decimals of <c>-+sqrt(2)</c>, inside the open interval or beside it.
        /// https://github.com/asc-community/AngouriMath/issues/3094
        /// </summary>
        [Theory]
        [InlineData("x^2 + sin(x) <= sin(x) + 2", "[-sqrt(2); sqrt(2)]")]
        [InlineData("2 <= x^2 + sin(x) - sin(x)", "(-oo; -sqrt(2)] \\/ [sqrt(2); +oo)")]
        [InlineData("x^2 - 3 + 2^x <= 2^x + 2 * x + 2", "[1 - sqrt(6); sqrt(6) + 1]")]
        [InlineData("3 - x^2 + e^(-x) <= e^(-x) - 2", "(-oo; -sqrt(5)] \\/ [sqrt(5); +oo)")]
        [InlineData("cos(x) - (x^2 - 2) >= cos(x)", "[-sqrt(2); sqrt(2)]")]
        [InlineData("x^2 + sin(x)^2 <= sin(x)^2 + 2", "[-sqrt(2); sqrt(2)]")]
        [InlineData("sin(x) + x <= sin(x) + pi", "(-oo; pi]")]
        // The end -sqrt(3) holds, and at -2 the arcsine's argument is 1.
        [InlineData("x^2 - 6 + arcsin(-2 * x - 3) >= arcsin(-2 * x - 3) - 3", "[-2; -sqrt(3)]")]
        // -sqrt(2) is a root of what is left, and sqrt(x) is not real there.
        [InlineData("x^2 + sqrt(x) <= sqrt(x) + 2", "[0; sqrt(2)]")]
        // A strict inequality keeps its open ends.
        [InlineData("x^2 + sin(x) < sin(x) + 2", "(-sqrt(2); sqrt(2))")]
        [InlineData("x^2 + sin(x) <= sin(x) + 4", "[-2; 2]")]
        [InlineData("x^2 + sin(x) <= sin(x)", "{ 0 }")]
        [InlineData("x^2 + sin(x) <= sin(x) - 1", "{ }")]
        [InlineData("sin(x) <= sin(x)", "RR")]
        public void Issue3094_TheEndsOfWhatIsLeftAreIncluded(string inequality, string expected)
        {
            foreach (var codomain in new[] { Domain.Complex, Domain.Real })
            {
                using var _ = MathS.Settings.Codomain.Set(codomain);
                Assert.Equal(expected.ToEntity().InnerSimplified, inequality.ToEntity().Solve("x").InnerSimplified);
            }
        }

        // x + a <= x is a <= 0, and was answered for a < 0 alone.
        [Theory]
        [InlineData("x + a <= x", "0", true)]
        [InlineData("x + a <= x", "-1", true)]
        [InlineData("x + a <= x", "1", false)]
        [InlineData("x + a < x", "0", false)]
        [InlineData("(x + a)^2 >= x^2 + 2 a x", "0", true)]
        [InlineData("x in [abs(x); x + a]", "0", true)]
        public void TheUnknownCancelsWithASymbolLeft(string inequality, string value, bool holds)
        {
            var solved = (Set)inequality.ToEntity().Solve("x").Substitute("a", value).InnerSimplified;
            Assert.True(solved.TryContains(3, out var contains));
            Assert.Equal(holds, contains);
        }
    }
}
