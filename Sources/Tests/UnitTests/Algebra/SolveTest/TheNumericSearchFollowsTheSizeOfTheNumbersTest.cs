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
    /// The numeric search starts from a grid from -10 to 10, and its tolerances are made for roots of about unit size.
    /// <c>10^k arcsin(x / 10^k) = x pi / 3</c> has the roots of <c>arcsin(t) = t pi / 3</c> times <c>10^k</c>, and was
    /// answered with 0 alone at k = 20. It is searched at the sizes of its numbers as well now.
    /// https://github.com/asc-community/AngouriMath/issues/2643
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class TheNumericSearchFollowsTheSizeOfTheNumbersTest
    {
        [Theory]
        [InlineData("arcsin(x / 10^({0})) * 10^({0}) = x pi / 3", 0.5)]
        [InlineData("arctan(x / 10^({0})) * 10^({0}) = x / 2", 2.331122370414422)]
        [InlineData("tanh(x / 10^({0})) * 10^({0}) = x / 2", 1.915008048154537)]
        public void TheRealRootsScaleWithTheEquation(string written, double positiveRoot)
        {
            foreach (var k in new[] { -30, -20, -12, -6, -3, 3, 6, 12, 20, 30 })
            {
                var equation = string.Format(written, k);
                var roots = Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"))
                    .Select(root => (Number.Complex)root.Evaled)
                    .Where(root => root.ImaginaryPart.IsZero)
                    .Select(root => root.RealPart.EDecimal.ScaleByPowerOfTen(-k).ToDouble())
                    .ToList();
                foreach (var expected in new[] { -positiveRoot, 0, positiveRoot })
                    Assert.True(roots.Any(root => System.Math.Abs(root - expected) <= 1e-9 * System.Math.Max(1, System.Math.Abs(expected))),
                        $"{equation}: {expected} * 10^{k} is not among [{string.Join(", ", roots)}] (each over 10^{k})");
            }
        }
    }
}
