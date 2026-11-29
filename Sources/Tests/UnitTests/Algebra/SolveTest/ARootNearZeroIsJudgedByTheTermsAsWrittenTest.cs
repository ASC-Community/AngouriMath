//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// tanh, sinh and cosh are written with exponentials, and near 0 the parts of e^u - 1 or e^u - e^(-u) cancel. A
    /// candidate the numeric search found near 0 was judged against those parts, of size 10^3 and more, and kept:
    /// <c>10^3 tanh(x / 10^3) = x / 2</c> was <c>{ 0, 1.1e-13 }</c>, where 1.1e-13 leaves half the size of its terms.
    /// https://github.com/asc-community/AngouriMath/issues/2645
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARootNearZeroIsJudgedByTheTermsAsWrittenTest
    {
        // Every real root is a true one: each is 0 or at least the size the equation's terms put it at.
        [Theory]
        [InlineData("10^3 tanh(x / 10^3) = x / 2", 1e-3)]
        [InlineData("10^6 tanh(x / 10^6) = x / 2", 1e-3)]
        [InlineData("10^6 tanh(x / 10^6) = x / 3", 1e-3)]
        [InlineData("10^20 tanh(x / 10^20) = x / 3", 1e-3)]
        [InlineData("10^6 sinh(x / 10^6) = 2 x", 1e-3)]
        public void NoRootIsANearCopyOfZero(string equation, double smallestTrueRoot)
        {
            var roots = Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"))
                .Select(root => (Number.Complex)root.Evaled).ToList();
            Assert.Contains(roots, root => root.IsZero);
            foreach (var root in roots.Where(root => !root.IsZero))
                Assert.True(root.Abs().EDecimal.ToDouble() >= smallestTrueRoot, $"{equation}: {root} is a near copy of 0");
        }

        // The roots found at unit size are kept, those near 0 among them.
        [Theory]
        [InlineData("tanh(x) = x / 2", 1.915008048154537)]
        [InlineData("sinh(x) = 2 x", 2.177318984965310)]
        [InlineData("sin(x) = x / 2", 1.895494267033981)]
        [InlineData("(sin(x) - x / 2) * 10^(-12) = 0", 1.895494267033981)]
        public void AUnitSizeRootIsKept(string equation, double positive)
        {
            var reals = Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"))
                .Select(root => (Number.Complex)root.Evaled).Where(root => root.ImaginaryPart.IsZero)
                .Select(root => root.RealPart.EDecimal.ToDouble()).ToList();
            foreach (var expected in new[] { -positive, 0, positive })
                Assert.Contains(reals, root => System.Math.Abs(root - expected) < 1e-9);
        }
    }
}
