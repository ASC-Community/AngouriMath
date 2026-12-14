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
    /// Over the reals a root with a name in it that is a power of a real, as <c>b^(1/3)</c>, times a
    /// number, is kept where it is real: <c>x^3 = b</c> kept the two cube roots of <c>b</c> that a
    /// primitive cube root of unity multiplies, real at no <c>b</c> but 0, and <c>x^2 = b</c> was
    /// <c>{ sqrt(b), -sqrt(b) }</c> with no <c>b &gt;= 0</c>, where a number written in for <c>b</c> was
    /// answered right. https://github.com/asc-community/AngouriMath/issues/2965
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsARadicalRootIsKeptWhereItIsRealTest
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

        /// <summary><c>x^3 = b</c> has the real cube root alone, -2 at <c>b = -8</c> as well.</summary>
        [Fact]
        public void Issue2965_TheRealCubeRootAlone()
        {
            var root = Assert.Single(Assert.IsType<FiniteSet>(Solved("x^3 = b", Domain.Real)));
            foreach (var (b, cube) in new[] { (-8, -2.0), (8, 2.0), (2, System.Math.Cbrt(2)), (-1, -1.0) })
            {
                var value = Assert.IsAssignableFrom<Number.Complex>(root.Substitute("b", b).EvalNumerical());
                Assert.True(value.ImaginaryPart.IsZero && System.Math.Abs((double)value.RealPart - cube) < 1e-12, $"{root} is {value} at b = {b}");
            }
            Assert.Equal(3, Assert.IsType<FiniteSet>(Solved("x^3 = b", Domain.Complex)).Count);
        }

        /// <summary><c>x^2 = b</c> has its two roots where <c>b &gt;= 0</c>, and none at <c>b = -8</c>.</summary>
        [Fact]
        public void Issue2965_TheSquareRootsWhereTheyAreReal()
        {
            var roots = Solved("x^2 = b", Domain.Real);
            Assert.Empty(Members(roots, new Dictionary<string, Entity> { ["b"] = -8 }));
            Assert.Equal(new[] { -3.0, 3.0 }, Members(roots, new Dictionary<string, Entity> { ["b"] = 9 }).Select(value => (double)value.RealPart).OrderBy(value => value));
            Assert.Equal(Solved("x^2 = b", Domain.Complex), new FiniteSet(Assert.IsType<FiniteSet>(roots).Select(member => ((Providedf)member).Expression)));
        }

        /// <summary>
        /// At each value of the symbols, the members kept over the reals are the real members of the
        /// answer over the complex numbers, and each of them a root.
        /// </summary>
        [Theory]
        [InlineData("x^2 = b")]
        [InlineData("x^3 = b")]
        [InlineData("x^4 = b")]
        [InlineData("x^5 = b")]
        [InlineData("x^6 = b")]
        [InlineData("x^(-3) = b")]
        [InlineData("x^3 = b^2")]
        [InlineData("x^4 = b^2")]
        [InlineData("(x + 1)^2 = b")]
        [InlineData("(x + 1)^3 = b")]
        [InlineData("(x + 1)^4 = b")]
        [InlineData("(x + 1)^5 = b")]
        [InlineData("(2 x)^3 = b")]
        [InlineData("(2 x)^4 = b")]
        [InlineData("x^2 + x + b = 0")]
        [InlineData("x^4 + b x^2 + 1 = 0")]
        [InlineData("x^6 + x^3 + b = 0")]
        [InlineData("x^2 - a")]
        [InlineData("x^2 + a")]
        [InlineData("x^2 + a^2 + b^2")]
        [InlineData("x^4 + a^4")]
        [InlineData("x^6 - a")]
        [InlineData("x^2 + a * x + (a - b)^2 + 3")]
        [InlineData("x^2 + b * x + a^2")]
        public void Issue2965_KeepsTheRealMembers(string equation)
        {
            var real = Solved(equation, Domain.Real);
            var complex = Solved(equation, Domain.Complex);
            var difference = Difference(equation);
            foreach (var a in new Entity[] { -2, 0, 3 })
                foreach (var b in new Entity[] { -8, -2, "-1/2", 0, "1/2", 1, 3, 8 })
                {
                    if (b.Evaled == 0 && equation.Contains("(-3)"))
                        continue;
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
