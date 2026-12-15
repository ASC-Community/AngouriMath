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
    /// Over the reals a quartic with a name among its coefficients kept Ferrari's non-real roots, and an
    /// equation in <c>x^2</c> or <c>x^3</c> over a cubic kept the roots of Cardano's roots that are not
    /// real: at <c>b = 1</c>, <c>x^4 + x + b = 0</c>, which has no real root, was answered with
    /// <c>-0.727136 -+ 0.430014 i</c> and <c>0.727136 -+ 0.934099 i</c>, and <c>x^6 + x^2 + b = 0</c> with
    /// <c>-+0.826031 i</c> among others. https://github.com/asc-community/AngouriMath/issues/2969
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsFerrarisRootsAreKeptWhereTheyAreRealTest
    {
        private static Set Solved(string equation, Domain codomain)
        {
            using (MathS.Settings.Codomain.Set(codomain))
                return equation.ToEntity().Solve("x");
        }

        private static Entity Difference(string equation)
            => equation.ToEntity() is Equalsf(var left, var right) ? left - right : equation.ToEntity();

        /// <summary>The values of the members of <paramref name="roots"/> that have one and whose conditions hold at <paramref name="at"/>.</summary>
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
                // Where the formula divides 0 by 0, as at the triple root of x^4 - 6x^2 + 8x - 3, the member has
                // no value, and over the complex numbers neither.
                if (body.EvalNumerical() is not Number.Complex { IsFinite: true } evaluated)
                    continue;
                var holds = condition.Simplify().Evaled;
                Assert.True(holds is Boolean, $"{member} has the condition {holds} at {Show(at)}");
                if (holds == Boolean.True)
                    values.Add(evaluated);
            }
            return values;
        }

        private static bool IsReal(Number.Complex value)
            => System.Math.Abs((double)value.ImaginaryPart) <= 1e-20 * System.Math.Max(1, System.Math.Abs((double)value.RealPart));

        private static bool Near(Number.Complex a, Number.Complex b)
            => ((Number.Complex)(a - b).EvalNumerical()).Abs() <= 1e-20 * System.Math.Max(1, (double)a.Abs());

        private static string Show(IReadOnlyDictionary<string, Entity> at)
            => string.Join(", ", at.Select(pair => $"{pair.Key} = {pair.Value}"));

        private static double[] RealParts(Set roots, Entity b)
            => Members(roots, new Dictionary<string, Entity> { ["b"] = b }).Select(root => (double)root.RealPart)
                .Select(root => System.Math.Round(root, 12)).Distinct().OrderBy(root => root).ToArray();

        /// <summary>
        /// <c>x^4 + x + b</c>: no real root at <c>b = 1</c>; two at <c>b = -1</c>, -1.22074 and 0.724492
        /// (mpmath); and -1 and 0 at <c>b = 0</c>.
        /// </summary>
        [Fact]
        public void Issue2969_Quartic()
        {
            var roots = Solved("x^4 + x + b = 0", Domain.Real);
            Assert.Empty(RealParts(roots, 1));
            var two = RealParts(roots, -1);
            Assert.Equal(2, two.Length);
            Assert.Equal(-1.2207440846057596, two[0], 12);
            Assert.Equal(0.7244919590005156, two[1], 12);
            Assert.Equal(new[] { -1.0, 0.0 }, RealParts(roots, 0));
        }

        /// <summary>
        /// <c>x^4 - 2x^2 + x + b</c>: two real roots at <c>b = 1</c>, -1.49022 and -0.524889, and four at
        /// <c>b = 0</c>, <c>-(1 + sqrt(5))/2</c>, 0, <c>(sqrt(5) - 1)/2</c> and 1, written through a resolvent
        /// cubic with three real roots.
        /// </summary>
        [Fact]
        public void Issue2969_QuarticWithFourRealRoots()
        {
            var roots = Solved("x^4 - 2x^2 + x + b = 0", Domain.Real);
            var two = RealParts(roots, 1);
            Assert.Equal(2, two.Length);
            Assert.Equal(-1.4902161200999536, two[0], 12);
            Assert.Equal(-0.5248885986564048, two[1], 12);
            var sqrt5 = System.Math.Sqrt(5);
            Assert.Equal(new[] { -(1 + sqrt5) / 2, 0, (sqrt5 - 1) / 2, 1 }.Select(root => System.Math.Round(root, 12)), RealParts(roots, 0));
        }

        /// <summary>
        /// <c>x^6 + x^2 + b</c>: <c>-+sqrt(y)</c> for <c>y</c> the real root of <c>y^3 + y + b</c>, real where
        /// <c>y &gt;= 0</c>: none at <c>b = 1</c>, <c>-+0.826031</c> at <c>b = -1</c>.
        /// </summary>
        [Fact]
        public void Issue2969_SquareRootsOfCardanosRoots()
        {
            var roots = Solved("x^6 + x^2 + b = 0", Domain.Real);
            Assert.Empty(RealParts(roots, 1));
            var two = RealParts(roots, -1);
            Assert.Equal(2, two.Length);
            Assert.Equal(-0.8260313576541869, two[0], 12);
            Assert.Equal(0.8260313576541869, two[1], 12);
        }

        /// <summary>
        /// At each value of the symbols, the members kept over the reals are the real members of the
        /// answer over the complex numbers, and each of them a root.
        /// </summary>
        [Theory]
        [InlineData("x^4 + x + b = 0")]
        [InlineData("x^4 - 2 x^2 + x + b = 0")]
        [InlineData("x^4 - 5 x^2 + 2 x + b = 0")]
        [InlineData("x^4 - 6 x^2 + 8 x + b = 0")]
        [InlineData("x^4 + b x + 1 = 0")]
        [InlineData("x^4 + a x^2 + x + b = 0")]
        [InlineData("a x^4 + x + 1 = 0")]
        [InlineData("x^6 + x^2 + b = 0")]
        [InlineData("x^6 - 3 x^2 + b = 0")]
        [InlineData("x^6 - 3 x^4 + b = 0")]
        [InlineData("x^9 + x^3 + b = 0")]
        public void Issue2969_KeepsTheRealMembers(string equation)
        {
            var real = Solved(equation, Domain.Real);
            var complex = Solved(equation, Domain.Complex);
            var difference = Difference(equation);
            foreach (var a in new Entity[] { -3, "-1/4", 1 })
                foreach (var b in new Entity[] { -16, -3, -2, "-1/2", 0, "1/3", 1, 2, 3, 24 })
                {
                    var at = new Dictionary<string, Entity> { ["a"] = a, ["b"] = b };
                    var kept = Members(real, at);
                    foreach (var value in kept)
                    {
                        Assert.True(IsReal(value), $"{value} is not real at {Show(at)}: {real}");
                        var residual = Assert.IsAssignableFrom<Number.Complex>(difference.Substitute("a", a).Substitute("b", b).Substitute("x", value).EvalNumerical());
                        Assert.True(residual.Abs() < 1e-20 * System.Math.Max(1, System.Math.Pow((double)value.Abs(), 9)), $"{value} is no root at {Show(at)}: {residual}");
                    }
                    foreach (var value in Members(complex, at).Where(IsReal))
                        Assert.True(kept.Any(member => Near(member, value)), $"{value} is lost at {Show(at)}: {real}");
                }
        }
    }
}
