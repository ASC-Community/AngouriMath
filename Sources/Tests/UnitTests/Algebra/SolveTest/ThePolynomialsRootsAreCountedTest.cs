//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Extensions;
using PeterO.Numbers;
using System.Linq;
using Xunit;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// The different roots of a polynomial with rational coefficients can be counted without rounding, so an answer
    /// that is short of one is seen, and completed.
    /// https://github.com/asc-community/AngouriMath/issues/3238
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ThePolynomialsRootsAreCountedTest
    {
        private static Entity[] Roots(string equation, Domain codomain, int digits = 100)
        {
            using var _ = MathS.Settings.Codomain.Set(codomain);
            using var __ = MathS.Settings.DecimalPrecisionContext.Set(MathS.Settings.DecimalPrecisionContext.Value.WithPrecision(digits));
            return Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x")).ToArray();
        }

        // The equation in 200 digits at each root, so that an error in a root shows.
        private static void AllAreRoots(string polynomial, Entity[] roots)
        {
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(MathS.Settings.DecimalPrecisionContext.Value.WithPrecision(200));
            foreach (var root in roots)
            {
                var value = Assert.IsAssignableFrom<Complex>(polynomial.ToEntity().Substitute("x", root).Evaled);
                Assert.True(value.Abs().EDecimal.CompareTo(EDecimal.FromString("1e-60")) < 0, $"{polynomial} is {value} at {root}");
            }
            Assert.Equal(roots.Length, roots.Select(root => root.Evaled).Distinct().Count());
        }

        // 14 of the 16 were given.
        [Theory]
        [InlineData("((((4-x)^2-x)^2-x)^2-x)^2-x", 16, 16)]
        public void TheTermsCancelNearTheRoots(string polynomial, int roots, int real)
        {
            var all = Roots(polynomial + " = 0", Domain.Complex);
            Assert.Equal(roots, all.Length);
            AllAreRoots(polynomial, all);
            Assert.Equal(real, all.Count(root => root.Evaled is Real));
        }

        [Theory]
        [InlineData(Domain.Complex, 16)]
        [InlineData(Domain.Real, 12)]
        public void TheRoot0(Domain codomain, int count)
        {
            const string Polynomial = "(x-1)*(x-2)*(x-3)*(x-4)*(x+1)*(x+2)*(x+3)*(x+4)*(x+5)*(x+6)*x*(x^5-2/9) - 8/5*x";
            var roots = Roots(Polynomial + " = 0", codomain);
            Assert.Equal(count, roots.Length);
            Assert.Contains(Integer.Zero, roots);
            AllAreRoots(Polynomial, roots);
        }

        // With other numbers than fractions: 15, 4, 14 and 15 of these were given over the complex numbers.
        [Theory]
        [InlineData("((((4-x)^2-x)^2-x)^2-x)^2 - sqrt(2)*x", 16, 16)]
        [InlineData("(((-5-x)^3-x)^4-x+pi)^2 - x", 24, 0)]
        [InlineData("(x-1)*(x-2)*(x-3)*(x-4)*(x+1)*(x+2)*(x+3)*(x+4)*(x+5)*(x+6)*x*(x^5-2/9) - pi*x", 16, 12)]
        [InlineData("(x-1)*(x-2)*(x-3)*(x-4)*(x+1)*(x+2)*(x+3)*(x+4)*(x+5)*(x+6)*x*(x^5-sqrt(2)) - 8/5*x", 16, 12)]
        public void WithNumbersThatAreNoFractions(string polynomial, int count, int real)
        {
            var all = Roots(polynomial + " = 0", Domain.Complex);
            Assert.Equal(count, all.Length);
            AllAreRoots(polynomial, all);
            Assert.Equal(real, all.Count(root => root.Evaled is Real));
            if (real > 0)
                Assert.Equal(real, Roots(polynomial + " = 0", Domain.Real).Length);
        }

        // A repeated root is no missing one.
        [Theory]
        [InlineData("(x - pi)^2 * (x - 1) = 0", 2)]
        [InlineData("x^2 - 2*pi*x + pi^2 = 0", 1)]
        [InlineData("(x^2 - 2*pi*x + pi^2)*(x^3 - x - 1) = 0", 4)]
        [InlineData("pi*x^3 - pi*x^3 + x^2 - pi = 0", 2)]
        public void ARepeatedRootBesideNumbersThatAreNoFractions(string equation, int count)
            => Assert.Equal(count, Roots(equation, Domain.Complex).Length);

        // A list that is complete stays as it is written.
        [Theory]
        [InlineData("x^2 - 2 = 0", "{ sqrt(2), -sqrt(2) }")]
        [InlineData("(x - 1)^5 * (x - 2) = 0", "{ 1, 2 }")]
        [InlineData("(x^2 + 1) * (x - 1/3) = 0", "{ i, -i, 1/3 }")]
        public void ACompleteAnswerIsKept(string equation, string answer)
            => Assert.Equal(answer.ToEntity().Evaled, new FiniteSet(Roots(equation, Domain.Complex)).Evaled);

        [Theory]
        [InlineData("x^4 + 1 = 0", 0)]
        [InlineData("(x^2 + 1)^3 * (x - 1) = 0", 1)]
        [InlineData("(x - i) * (x^5 - x - 1) = 0", 1)]
        [InlineData("(x - 2 - i) * (x - 3 + i) = 0", 0)]
        public void OnlyRealRootsAreMissedOverTheReals(string equation, int count)
            => Assert.Equal(count, Roots(equation, Domain.Real).Length);

        // These lost a right answer in earlier versions of this repair.
        [Theory]
        [InlineData("((x-1)*(x+2)+(x-1)^3)^7 + i*(x-1)*(x+3) = 0", 100, "1")]
        [InlineData("(((x^2+x+3)^2+x)^2+x)^3*x + x = 0", 100, "0")]
        public void ARealRootIsKept(string equation, int digits, string root)
            => Assert.Equal(new Entity[] { root.ToEntity() }, Roots(equation, Domain.Real, digits));

        [Fact]
        public void RealRootsBesideOthersWithPi()
        {
            const string P = "(x-4-pi*i)*(x-1-pi)*(x-1-pi*i)", Q = "(x-2/3)*(x+3-sqrt(3))*(x+1-sqrt(2)*i)*(x-4-sqrt(2)*i)";
            Assert.Equal(3, Roots($"({P}+{Q})^2 - ({P}-{Q})^2 = 0", Domain.Real, 20).Length);
        }

        /// <summary>
        /// The real roots of a multiplied-out polynomial with <c>pi</c> or a root and <c>i</c> in its coefficients. They were found with an
        /// imaginary part near <c>10^-198</c>, which is rounding, and left out over the reals: the first had no root at all.
        /// </summary>
        [Theory]
        [InlineData("(x-1-pi)*(x-2-sqrt(2))*(x+1-sqrt(3))*(x-pi*i)*(x-1-i)", "1+pi", "2+sqrt(2)", "sqrt(3)-1")]
        [InlineData("(x^2-pi)*(x^3-i*sqrt(2))", "sqrt(pi)", "-sqrt(pi)")]
        [InlineData("(x-1-pi)*(x^5-i*pi*x-1)", "1+pi")]
        [InlineData("x*(x-3)*(x-sqrt(2))*(x-2/3)*(x-1-i)*(x+2-i*sqrt(2))", "0", "3", "sqrt(2)", "2/3")]
        [InlineData("x*(x-pi)*(x^4-i*sqrt(2)*x-1)", "0", "pi")]
        public void ARealRootBesideOthersIsReal(string product, params string[] expected)
        {
            var polynomial = product.ToEntity().Expand().InnerSimplified;
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var roots = Assert.IsType<Entity.Set.FiniteSet>(polynomial.EqualTo(0).Solve("x")).Select(root => ((Complex)root.Evaled).RealPart.EDecimal.ToDouble()).ToArray();
            Assert.Equal(expected.Length, roots.Length);
            foreach (var root in expected)
                Assert.Contains(roots, found => System.Math.Abs(found - ((Complex)root.ToEntity().Evaled).RealPart.EDecimal.ToDouble()) < 1e-12);
        }

        /// <summary>One whose imaginary part is small and not rounding is no real root.</summary>
        [Fact]
        public void ARootBesideTheRealAxisIsNotReal()
        {
            var polynomial = "(x-pi)*(x-1-sqrt(2)-i/10^40)*(x-3*i)".ToEntity().Expand().InnerSimplified;
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Single(Assert.IsType<Entity.Set.FiniteSet>(polynomial.EqualTo(0).Solve("x")));
        }
    }
}
