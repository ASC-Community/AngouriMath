//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using AngouriMath.Functions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a polynomial equation is answered with its real roots alone: <c>x^3 = 2</c>
    /// was answered with all three cube roots of 2, and <c>x^2 + 1 = 0</c> with <c>{ i, -i }</c>.
    /// A real root written through non-real intermediates is still a real root.
    /// https://github.com/asc-community/AngouriMath/issues/2789
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAPolynomialHasOnlyItsRealRootsTest
    {
        /// <summary>The roots' values, worked out over the complex numbers, sorted.</summary>
        private static Complex[] Values(Set roots)
        {
            var finite = Assert.IsType<FiniteSet>(roots);
            return finite.Select(root => Assert.IsAssignableFrom<Complex>(root.EvalNumerical()))
                .OrderBy(value => value.RealPart.EDecimal.ToDouble()).ToArray();
        }

        private static void AreTheRealNumbers(Set roots, params double[] expected)
        {
            var values = Values(roots);
            Assert.Equal(expected.Length, values.Length);
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i], values[i].RealPart.EDecimal.ToDouble(), 9);
                Assert.Equal(0, values[i].ImaginaryPart.EDecimal.ToDouble(), 9);
            }
        }

        // The real roots, by mpmath at 50 digits.
        [Theory]
        [InlineData("x^2 + 1 = 0", new double[0])]
        [InlineData("x^2 = -4", new double[0])]
        [InlineData("x^3 - 2 = 0", new[] { 1.2599210498948731648 })]
        [InlineData("x^4 - 2 = 0", new[] { -1.1892071150027210667, 1.1892071150027210667 })]
        [InlineData("(x^2 + 1)(x - 3) = 0", new[] { 3.0 })]
        [InlineData("x^3 - 1 - 10^(-20) = 0", new[] { 1.0 })]
        [InlineData("x^2 - 2x + 1 + 10^(-20) = 0", new double[0])]
        [InlineData("x^2 - 2x + 1 + 10^(-300) = 0", new double[0])]
        // The casus irreducibilis: three real roots, each written through sqrt(-2187).
        [InlineData("x^3 - 3x + 1 = 0", new[] { -1.8793852415718167681, 0.34729635533386069770, 1.5320888862379560704 })]
        [InlineData("(x^3 - 3x + 1)(x^2 + 1) = 0", new[] { -1.8793852415718167681, 0.34729635533386069770, 1.5320888862379560704 })]
        public void OverTheRealsOnlyTheRealRootsAreAnswered(string equation, double[] roots)
        {
            Set solved;
            using (MathS.Settings.Codomain.Set(Domain.Real))
                solved = equation.ToEntity().Solve("x");
            AreTheRealNumbers(solved, roots);
        }

        [Fact]
        public void SolveEquationAnswersTheRealRootAlone()
        {
            Set solved;
            using (MathS.Settings.Codomain.Set(Domain.Real))
                solved = "x^3 - 2".ToEntity().SolveEquation("x");
            AreTheRealNumbers(solved, 1.2599210498948731648);
        }

        /// <summary>Over the complex numbers, the default, every root is still answered.</summary>
        [Fact]
        public void OverTheComplexNumbersEveryRootIsAnswered()
            => Assert.Equal(3, Assert.IsType<FiniteSet>("x^3 - 2 = 0".ToEntity().Solve("x")).Count);

        [Theory]
        [InlineData(new[] { "1", "0", "1" }, 0)]                 // x^2 + 1
        [InlineData(new[] { "1", "-2", "1" }, 1)]                // (x - 1)^2
        [InlineData(new[] { "-2", "0", "0", "1" }, 1)]           // x^3 - 2
        [InlineData(new[] { "1", "-3", "0", "1" }, 3)]           // x^3 - 3x + 1
        [InlineData(new[] { "1", "-5", "0", "0", "0", "1" }, 3)] // x^5 - 5x + 1
        [InlineData(new[] { "-1", "1", "0", "0", "1" }, 2)]      // x^4 + x - 1
        public void SturmCountsTheDistinctRealRoots(string[] lowestFirst, int count)
            => Assert.Equal(count, RationalPolynomial.Create(lowestFirst.Select(ERational.FromString).ToArray()).DistinctRealRootCount());

        [Fact]
        public void SturmCountsNoRootJustOffTheLine()
        {
            // x^2 - 2x + 1 + 10^-300, whose roots are 1 +- 10^-150 i.
            var constant = ERational.One.Add(ERational.Create(EInteger.One, EInteger.FromInt32(10).Pow(300)));
            Assert.Equal(0, RationalPolynomial.Create(new[] { constant, ERational.FromInt32(-2), ERational.One }).DistinctRealRootCount());
        }
    }
}
