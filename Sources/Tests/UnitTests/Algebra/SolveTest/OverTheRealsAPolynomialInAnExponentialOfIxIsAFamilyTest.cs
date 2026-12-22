//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a polynomial, or a quotient of polynomials, in <c>e ^ (i c x)</c> has a family of
    /// real roots for each root on the unit circle and none for a root off it, and was answered with the
    /// members a numerical search found: <c>e ^ (2 i x) - 2 e ^ (i x) + 1 = 0</c> was <c>{ 0 }</c> where
    /// its roots are <c>2 pi n</c>. https://github.com/asc-community/AngouriMath/issues/3055
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAPolynomialInAnExponentialOfIxIsAFamilyTest
    {
        private static readonly int[] Indices = { -3, -2, -1, 0, 1, 2, 3 };

        /// <summary>
        /// Solved over the reals, every member at <see cref="Indices"/> is real and a root, and the
        /// members are <paramref name="expected"/> (each <c>a + p n</c> as "a;p") at the same indices.
        /// </summary>
        [Theory]
        [InlineData("e^(2 * i * x) - 2 * e^(i * x) + 1 = 0", "0;2 pi")]
        [InlineData("e^(2 * i * x) - (1 + i) * e^(i * x) + i = 0", "0;2 pi", "pi / 2;2 pi")]
        [InlineData("e^(2 * i * x) - 2 * (3/5 + 4/5 * i) * e^(i * x) + (3/5 + 4/5 * i)^2 = 0", "arctan(4/3);2 pi")]
        [InlineData("e^(2 * i * x) - 3 * e^(i * x) + 2 = 0", "0;2 pi")]
        [InlineData("e^(i * x) + e^(-i * x) = 1", "pi / 3;2 pi", "-pi / 3;2 pi")]
        [InlineData("e^(4 * i * x) - 1 = 0", "0;pi / 2")]
        [InlineData("e^(2 * i * x) - 5 * e^(i * x) + 6 = 0")]
        [InlineData("e^(i * x) = 2")]
        public void IsAFamily(string equation, params string[] expected)
        {
            Set roots;
            using (MathS.Settings.Codomain.Set(Domain.Real))
                roots = equation.ToEntity().SolveEquation("x");
            var written = equation.ToEntity() is Equalsf(var left, var right) ? left - right : equation.ToEntity();
            var values = new List<double>();
            foreach (var member in roots.Members(Indices))
            {
                var value = member.EvalNumerical();
                Assert.True(value is Number.Real, $"{member} in {roots} is {value}, not real");
                var residual = written.Substitute("x", value).EvalNumerical();
                Assert.True(residual is Number.Complex { IsFinite: true } r && r.Abs().EDecimal.ToDouble() < 1e-9,
                    $"{value} leaves {residual}");
                values.Add(((Number.Real)value).EDecimal.ToDouble());
            }
            var wanted = expected.SelectMany(family =>
            {
                var parts = family.Split(';');
                var (start, period) = (parts[0].ToEntity(), parts[1].ToEntity());
                return Indices.Select(n => ((Number.Real)(start + n * period).EvalNumerical()).EDecimal.ToDouble());
            }).ToList();
            Assert.True(values.Count == wanted.Count, $"{roots}: {values.Count} members, expected {wanted.Count}");
            foreach (var want in wanted)
                Assert.True(values.Any(value => System.Math.Abs(value - want) < 1e-9), $"{roots} lacks {want}");
        }
    }
}
