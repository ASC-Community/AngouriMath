//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// <c>e ^ (a + k pi i)</c> for a whole <c>k</c> is the real number <c>(-1)^k e^a</c>. Its enclosure
    /// held a little either side of the negative real axis, so a cube root of it had none, and over the
    /// reals <c>x^3 = e^(2 + pi i)</c> kept all three of its roots, two of them not real.
    /// https://github.com/asc-community/AngouriMath/issues/2961
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnExponentialOfAWholeTurnOfPiIsRealTest
    {
        private static Set OverTheReals(string equation)
        {
            using (MathS.Settings.Codomain.Set(Domain.Real))
                return equation.ToEntity().Solve("x");
        }

        /// <summary>The one real cube root, -e^(a/3) for an odd k and e^(a/3) for an even one.</summary>
        [Theory]
        [InlineData("x^3 = e^(2 + pi * i)", -1.9477340410546757)]
        [InlineData("x^3 = e^(2 - pi * i)", -1.9477340410546757)]
        [InlineData("x^3 = e^(1 + 3 * pi * i)", -1.3956124250860895)]
        [InlineData("x^3 = e^(-1 - 3 * pi * i)", -0.7165313105737893)]
        [InlineData("x^3 = exp(1/2 + pi * i)", -1.1813604128656459)]
        [InlineData("x^3 = e^(3 + 2 * pi * i)", 2.718281828459045)]
        [InlineData("2 * x^3 + 1 = e^(2 + pi * i) + 1", -1.5459175328622323)]
        public void Issue2961_OverTheRealsOnlyTheRealCubeRootIsKept(string equation, double root)
        {
            var roots = Assert.IsType<FiniteSet>(OverTheReals(equation));
            var value = Assert.IsAssignableFrom<Number.Real>(Assert.Single(roots).Evaled);
            Assert.Equal(root, (double)value.EDecimal.ToDouble(), 12);
        }

        /// <summary>Over the complex numbers each of the three is a root, and stays one.</summary>
        [Theory]
        [InlineData("x^3 = e^(2 + pi * i)")]
        [InlineData("x^3 = e^(1 + 3 * pi * i)")]
        public void Issue2961_OverTheComplexNumbersEachCubeRootIsKept(string equation)
        {
            var roots = Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.Equal(3, roots.Count);
            var target = ((Equalsf)equation.ToEntity()).Right.Evaled;
            foreach (var root in roots)
                Assert.True(((Number.Complex)(MathS.Pow(root, 3) - target).Evaled).Abs() < 1e-20);
        }

        /// <summary>
        /// ln(x^3) = 2 + pi i asks ln(x^3) for a value that is not real, which over the reals it has
        /// nowhere, as ln(x) = 2 + pi i and sqrt(x) = i have none: at -e^(2/3), x^3 is -e^2, where ln
        /// has no real value. Its three candidates were all kept.
        /// https://github.com/asc-community/AngouriMath/issues/2886
        /// </summary>
        [Theory]
        [InlineData("ln(x^3) = 2 + pi * i")]
        [InlineData("ln(x^3) = -1 + pi * i")]
        [InlineData("ln(x) = 2 + pi * i")]
        public void Issue2961_HasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));
    }
}
