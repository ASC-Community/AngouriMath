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
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a cubic with a name among its coefficients kept the two roots Cardano's formula
    /// writes with a primitive cube root of unity, which are real only where all three roots are:
    /// <c>x^3 + x + b = 0</c> was answered with <c>0.34116 -+ 1.16154 i</c> beside <c>-0.68233</c> at
    /// <c>b = 1</c>. https://github.com/asc-community/AngouriMath/issues/2967
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsCardanosRootsAreKeptWhereTheyAreRealTest
    {
        private static Set Solved(string equation, Domain codomain)
        {
            using (MathS.Settings.Codomain.Set(codomain))
                return (equation.Contains('=') ? equation : equation + " = 0").ToEntity().Solve("x");
        }

        private static Entity Difference(string equation)
            => equation.ToEntity() is Equalsf(var left, var right) ? left - right : equation.ToEntity();

        /// <summary>The values of the members of <paramref name="roots"/> whose conditions hold at <paramref name="at"/>.</summary>
        private static List<Number.Complex> Members(Set roots, IReadOnlyDictionary<string, Entity> at)
        {
            var values = new List<Number.Complex>();
            foreach (var member in Assert.IsType<FiniteSet>(roots))
            {
                var (body, condition) = member is Providedf(var expression, var predicate) ? (expression, predicate) : (member, (Entity)Boolean.True);
                foreach (var (name, value) in at)
                {
                    body = body.Substitute(name, value);
                    condition = condition.Substitute(name, value);
                }
                var holds = condition.Simplify().Evaled;
                Assert.True(holds is Boolean, $"{member} has the condition {holds} at {Show(at)}");
                if (holds == Boolean.True)
                    values.Add(Assert.IsAssignableFrom<Number.Complex>(body.EvalNumerical()));
            }
            return values;
        }

        private static bool IsReal(Number.Complex value)
            => System.Math.Abs((double)value.ImaginaryPart) <= 1e-20 * System.Math.Max(1, System.Math.Abs((double)value.RealPart));

        private static bool Near(Number.Complex a, Number.Complex b)
            => ((Number.Complex)(a - b).EvalNumerical()).Abs() <= 1e-20 * System.Math.Max(1, (double)a.Abs());

        private static string Show(IReadOnlyDictionary<string, Entity> at)
            => string.Join(", ", at.Select(pair => $"{pair.Key} = {pair.Value}"));

        private static double[] RealParts(Set roots, string name, Entity value)
            => Members(roots, new Dictionary<string, Entity> { [name] = value }).Select(root => (double)root.RealPart).OrderBy(root => root).ToArray();

        /// <summary><c>x^3 + x + b</c>, one real root at every real <c>b</c>: -0.68233 at <c>b = 1</c>.</summary>
        [Fact]
        public void Issue2967_OneRealRoot()
        {
            var roots = Solved("x^3 + x + b = 0", Domain.Real);
            var root = Assert.Single(RealParts(roots, "b", 1));
            Assert.Equal(-0.6823278038280193, root, 12);
            Assert.Equal(new[] { 0.0 }, RealParts(roots, "b", 0));
            Assert.DoesNotContain(Assert.IsType<FiniteSet>(Solved("x^3 + x + b = 0", Domain.Complex)), member => member is Providedf);
        }

        /// <summary>
        /// <c>x^3 - 3x + b</c>: one real root at <c>b = 8</c>, -2.49203; three at <c>b = 1</c>, <c>2 cos(2 pi/9)</c>,
        /// <c>2 cos(4 pi/9)</c> and <c>2 cos(8 pi/9)</c>, written through <c>sqrt(-2187)</c>; and at <c>b = 2</c>, where
        /// <c>(q/2)^2 + (p/3)^3 = 0</c>, the simple root -2 and the double root 1.
        /// </summary>
        [Fact]
        public void Issue2967_ThreeRealRootsWhereTheDiscriminantIsNotNegative()
        {
            var roots = Solved("x^3 - 3x + b = 0", Domain.Real);
            Assert.Equal(-2.4920333011718166, Assert.Single(RealParts(roots, "b", 8)), 12);
            var three = RealParts(roots, "b", 1);
            var expected = new[] { 8, 4, 2 }.Select(k => 2 * System.Math.Cos(k * System.Math.PI / 9)).OrderBy(root => root).ToArray();
            Assert.Equal(3, three.Length);
            for (var i = 0; i < 3; i++)
                Assert.Equal(expected[i], three[i], 12);
            Assert.Equal(new[] { -2.0, 1.0 }, RealParts(roots, "b", 2).Select(root => System.Math.Round(root, 12)).Distinct());
        }

        /// <summary>
        /// At each value of the symbols, the members kept over the reals are the real members of the
        /// answer over the complex numbers, and each of them a root.
        /// </summary>
        [Theory]
        [InlineData("x^3 + x + b = 0")]
        [InlineData("x^3 - 3x + b = 0")]
        [InlineData("x^3 - 12x + b = 0")]
        [InlineData("2 x^3 - 6 x + b = 0")]
        [InlineData("x^3 + x^2 + x + b = 0")]
        [InlineData("x^3 - 3 x^2 + b = 0")]
        [InlineData("x^3 - b x^2 + 2 = 0")]
        [InlineData("x^3 + a x + 1 = 0")]
        [InlineData("x^3 + a x + b = 0")]
        [InlineData("x^3 + a x^2 + b x + 1 = 0")]
        [InlineData("a x^3 + x + 1 = 0")]
        public void Issue2967_KeepsTheRealMembers(string equation)
        {
            var real = Solved(equation, Domain.Real);
            var complex = Solved(equation, Domain.Complex);
            var difference = Difference(equation);
            foreach (var a in new Entity[] { -3, "-1/4", 1, 2 })
                foreach (var b in new Entity[] { -16, -3, -2, "-1/2", 0, "1/3", 1, 2, 3, 16 })
                {
                    var at = new Dictionary<string, Entity> { ["a"] = a, ["b"] = b };
                    var kept = Members(real, at);
                    foreach (var value in kept)
                    {
                        Assert.True(IsReal(value), $"{value} is not real at {Show(at)}: {real}");
                        var residual = Assert.IsAssignableFrom<Number.Complex>(difference.Substitute("a", a).Substitute("b", b).Substitute("x", value).EvalNumerical());
                        Assert.True(residual.Abs() < 1e-20, $"{value} is no root at {Show(at)}: {residual}");
                    }
                    foreach (var value in Members(complex, at).Where(IsReal))
                        Assert.True(kept.Any(member => Near(member, value)), $"{value} is lost at {Show(at)}: {real}");
                }
        }
    }
}
