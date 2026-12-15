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
    /// Over the reals an exponential equation is solved in <c>e ^ x</c>, each power <c>c ^ (p x + q)</c>
    /// written as <c>c ^ q (e ^ x) ^ (p ln(c))</c>, provided <c>c</c> is not 0. A power with no
    /// <c>x</c> in it, as <c>a ^ 2</c>, was written so as well, with <c>p = 0</c>, and the condition
    /// <c>not a = 0</c> was carried to every root: <c>e ^ (2x) + e ^ x + a ^ 2 + cos(b) = 0</c> lost
    /// its root <c>ln((sqrt(5) - 1) / 2)</c> at <c>a = 0</c>, <c>b = pi</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2977
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAConstantPowerIsNotAnExponentialTest
    {
        /// <summary>
        /// The answer, over the reals, at <paramref name="a"/> and <paramref name="b"/> has the
        /// real root <paramref name="root"/>, which mpmath computes to 30 digits.
        /// </summary>
        [Theory]
        [InlineData("e^(2 * x) + e^x + a^2 + cos(b) = 0", "0", "pi", "-0.481211825059603447497758913424")]
        [InlineData("e^(2 * x) + e^x + (a + b)^2 + cos(b) = 0", "2", "-2", "-1.1514493344065907253927157469")]
        [InlineData("e^(2 * x) + e^x + a^4 - 1 = 0", "0", "0", "-0.481211825059603447497758913424")]
        [InlineData("e^(2 * x) + e^x + a^3 - 1 = 0", "0", "0", "-0.481211825059603447497758913424")]
        [InlineData("e^(2 * x) + (a^2 - 1) * e^x - 1 = 0", "0", "0", "0.481211825059603447497758913424")]
        [InlineData("e^(2 * x) + e^x + a^2 - 1 = 0", "1/2", "0", "-0.693147180559945309417232121458")]
        public void KeepsTheRealRoot(string equation, string a, string b, string root)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var expected = (double)Assert.IsAssignableFrom<Number.Real>(root.ToEntity().EvalNumerical());
            foreach (var solved in new[] { equation.ToEntity().Solve("x"), equation.ToEntity().SolveEquation("x") })
            {
                var roots = Assert.IsType<FiniteSet>(solved);
                Assert.DoesNotContain(roots, member => member is Providedf(_, var condition)
                    && condition.Nodes.OfType<Equalsf>().Any(equality => equality.Left is Variable || equality.Right is Variable));
                var values = roots.Select(member => member.Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity()).EvalNumerical()).ToList();
                Assert.Contains(values, value => value is Number.Complex { IsFinite: true } number
                    && System.Math.Abs((double)number.RealPart - expected) < 1e-12 && System.Math.Abs((double)number.ImaginaryPart) < 1e-12);
            }
        }
    }
}
