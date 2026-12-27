//
// Copyright (c) 2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals the roots found beside a factor left unsolved are real, as they are where the factor is solved.
    /// https://github.com/asc-community/AngouriMath/issues/3191
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class RealRootsBesideAnUnsolvedFactorTest
    {
        [Theory]
        [InlineData("(x^2 + 1) * (sin(x) + sin(pi * x) - 1/3) = 0", "i")]
        [InlineData("(x^3 - 8) * (sin(x) + sin(pi * x) - 1/3) = 0", "-1 + sqrt(3) * i")]
        [InlineData("(e^x + 1) * (sin(x) + sin(pi * x) - 1/3) = 0", "pi * i")]
        [InlineData("(cos(x) - 2) * (sin(x) + sin(pi * x) - 1/3) = 0", "arccos(2)")]
        public void BesideAnUnsolvedFactorOnlyRealRoots(string equation, string nonReal)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = equation.ToEntity().Solve("x");
            Assert.DoesNotContain(solved.Nodes.OfType<Entity.Set.FiniteSet>().SelectMany(set => set),
                member => member.Evaled is Entity.Number.Complex and not Entity.Number.Real || member == nonReal.ToEntity());
            Assert.DoesNotContain(solved.Nodes, node => node is Entity.Set.IndexedUnionf);
        }

        [Fact]
        public void TheRealRootsStay()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = "(x^2 - 3) * (x^2 + 1) * (sin(x) + sin(pi * x) - 1/3) = 0".ToEntity().Solve("x");
            Assert.True(solved.TryContains("sqrt(3)", out var one) && one);
            Assert.True(solved.TryContains("-sqrt(3)", out var other) && other);
        }
    }
}
