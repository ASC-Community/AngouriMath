//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// Left of 0, <c>x^2 - floor(x) - 1</c> is <c>x^2</c>, whose double root 0 lies on the piece to the right. Newton's
    /// method stops about 10^-8 short of a double root, where the residual, 10^-16, is under its tolerance, and
    /// <c>x^2 - floor(x) = 1</c> was answered with five points between -10^-8 and -2.7 10^-9 beside <c>sqrt(2)</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2855
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ANewtonPointBesideAJumpTest
    {
        [Theory]
        [InlineData("x^2 - floor(x) = 1", new[] { 1.4142135623730950 })]
        [InlineData("cosh(x) - floor(-x) = 1", new[] { -1.3169578969248167, 0 })]
        [InlineData("2cosh(2x - 2) - 2floor(-2x + 2) = 2", new[] { 0.34152105153759165, 1 })]
        // Roots at a jump, on the piece the step takes there, are kept.
        [InlineData("x^2 - floor(x) = 0", new[] { 0.0, 1 })]
        [InlineData("x^3 - floor(x) = 0", new[] { -1.2599210498948732, -1, 0, 1 })]
        public void Issue2855_OnlyTheRootsOverTheReals(string equation, double[] expected)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var roots = RealRoots(equation);
            Assert.Equal(expected.Length, roots.Length);
            foreach (var root in expected)
                Assert.Contains(roots, found => System.Math.Abs(found - root) <= 1e-12);
        }

        [Theory]
        [InlineData("x^2 - floor(x) = 1", new[] { 1.4142135623730950 })]
        [InlineData("cosh(x) - floor(-x) = 1", new[] { -1.3169578969248167, 0 })]
        [InlineData("2cosh(2x - 2) - 2floor(-2x + 2) = 2", new[] { 0.34152105153759165, 1 })]
        public void Issue2855_OnlyTheRealRootsOverTheComplexNumbers(string equation, double[] expected)
        {
            var roots = RealRoots(equation);
            Assert.Equal(expected.Length, roots.Length);
            foreach (var root in expected)
                Assert.Contains(roots, found => System.Math.Abs(found - root) <= 1e-12);
        }

        // Over the complex numbers a floor is the floor of each part, and x^2 = 2 - i with floor(x) = 1 - i is a root.
        [Fact]
        public void Issue2855_ARootOffTheLineIsKept()
        {
            var roots = Assert.IsType<FiniteSet>("x^2 - floor(x) = 1".ToEntity().Solve("x"))
                .Select(root => ((Number.Complex)root.Evaled).ToNumerics()).ToList();
            var expected = System.Numerics.Complex.Sqrt(new System.Numerics.Complex(2, -1));
            Assert.Contains(roots, root => (root - expected).Magnitude <= 1e-12);
        }

        private static double[] RealRoots(string equation)
            => Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"))
                .Select(root => (Number.Complex)root.Evaled)
                .Where(root => root.ImaginaryPart.IsZero)
                .Select(root => root.RealPart.EDecimal.ToDouble())
                .ToArray();
    }
}
