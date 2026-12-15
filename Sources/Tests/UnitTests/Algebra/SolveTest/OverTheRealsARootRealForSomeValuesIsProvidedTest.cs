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
    /// Over the reals a root that is real for some values of the other names and not for others is
    /// provided where it is real: <c>e^x = a</c> was <c>{ ln(a) }</c>, <c>pi i</c> at <c>a = -1</c>,
    /// <c>x^2 + a^2 = 0</c> was <c>{ -i a, i a }</c>, and <c>x^2 + sin(a) = 0</c> kept two square roots of
    /// <c>-sin(a)</c> with no condition. https://github.com/asc-community/AngouriMath/issues/2975
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsARootRealForSomeValuesIsProvidedTest
    {
        private static Set Solved(string equation, Domain codomain)
        {
            using (MathS.Settings.Codomain.Set(codomain))
                return equation.ToEntity().Solve("x");
        }

        private static Entity Difference(string equation)
            => equation.ToEntity() is Equalsf(var left, var right) ? left - right : equation.ToEntity();

        /// <summary>The finite values of the members of <paramref name="roots"/> whose conditions hold at <paramref name="at"/>.</summary>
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
                if (holds == Boolean.True && body.EvalNumerical() is Number.Complex { IsFinite: true } number)
                    values.Add(number);
            }
            return values;
        }

        private static bool IsReal(Number.Complex value)
            => System.Math.Abs((double)value.ImaginaryPart) <= 1e-20 * System.Math.Max(1, System.Math.Abs((double)value.RealPart));

        private static bool Near(Number.Complex a, Number.Complex b)
            => ((Number.Complex)(a - b).EvalNumerical()).Abs() <= 1e-20 * System.Math.Max(1, (double)a.Abs());

        private static string Show(IReadOnlyDictionary<string, Entity> at)
            => string.Join(", ", at.Select(pair => $"{pair.Key} = {pair.Value}"));

        /// <summary><c>e^x = a</c> has <c>ln(a)</c> where <c>a &gt; 0</c>, and no root at <c>a = -1</c>.</summary>
        [Fact]
        public void Issue2975_TheLogarithmWhereTheArgumentIsPositive()
        {
            var roots = Solved("e^x = a", Domain.Real);
            Assert.Empty(Members(roots, new Dictionary<string, Entity> { ["a"] = -1 }));
            var root = Assert.Single(Members(roots, new Dictionary<string, Entity> { ["a"] = 2 }));
            Assert.True(System.Math.Abs((double)root.RealPart - System.Math.Log(2)) < 1e-12, $"{root}");
        }

        /// <summary><c>x^2 + a^2 = 0</c> has the root 0 at <c>a = 0</c> and none elsewhere.</summary>
        [Fact]
        public void Issue2975_ARootThroughIIsRealWhereItsImaginaryPartIsZero()
        {
            var roots = Solved("x^2 + a^2 = 0", Domain.Real);
            Assert.Empty(Members(roots, new Dictionary<string, Entity> { ["a"] = 3 }));
            Assert.Equal(0.0, (double)Assert.Single(Members(roots, new Dictionary<string, Entity> { ["a"] = 0 })).RealPart);
        }

        /// <summary>
        /// <c>2^x = ln(a) + sqrt(a) - 3</c>, whose right side is real where <c>a &gt; 0</c>, has no root at
        /// <c>a = 1</c>, where it is -2, and its logarithm at <c>a = 16</c>.
        /// </summary>
        [Fact]
        public void Issue2975_TheLogarithmOfWhatIsRealWhereTheNamesArePositive()
        {
            var roots = Solved("2^x + 3 - ln(a) - sqrt(a) = 0", Domain.Real);
            Assert.Empty(Members(roots, new Dictionary<string, Entity> { ["a"] = 1 }));
            var root = Assert.Single(Members(roots, new Dictionary<string, Entity> { ["a"] = 16 }));
            Assert.True(System.Math.Abs((double)root.RealPart - System.Math.Log(System.Math.Log(16) + 1, 2)) < 1e-12, $"{root}");
        }

        /// <summary>
        /// At each value of the names, the members kept over the reals are real, are roots, and are each
        /// real member of the answer over the complex numbers; where that is a family, as
        /// <c>ln(a) + 2 pi i n</c>, whose only member that can be real is the one at <c>n = 0</c>, each real value
        /// of a member kept with its condition dropped.
        /// </summary>
        [Theory]
        [InlineData("e^x = a")]
        [InlineData("e^(2 * x) - a = 0")]
        [InlineData("e^x + e^(-x) = a")]
        [InlineData("x^2 + a^2 = 0")]
        [InlineData("cosh(x) = a")]
        [InlineData("x^2 + sin(a) = 0")]
        [InlineData("x^2 + x + e^a = 0")]
        [InlineData("x^2 + a * x + e^a = 0")]
        [InlineData("2^x = a")]
        [InlineData("x^2 = ln(a)")]
        [InlineData("x^2 + abs(a) = 0")]
        [InlineData("e^x = a - b")]
        [InlineData("x^2 + 2 x + a^2 + 1 = 0")]
        [InlineData("x^3 + cos(a) = 0")]
        [InlineData("x^4 = 2^a - 3")]
        [InlineData("e^(2 x) + e^x = a")]
        [InlineData("x - ln(a) = 0")]
        [InlineData("x^2 - x + e^a = 0")]
        [InlineData("e^x = ln(a)")]
        [InlineData("e^x = sqrt(a) - 1")]
        public void Issue2975_KeepsTheRealMembers(string equation)
        {
            var real = Solved(equation, Domain.Real);
            var complex = Solved(equation, Domain.Complex) as FiniteSet
                ?? new FiniteSet(Assert.IsType<FiniteSet>(real).Select(member => member is Providedf(var expression, _) ? expression : member));
            var difference = Difference(equation);
            foreach (var a in new Entity[] { -3, -2, "-1/2", 0, "1/2", 1, 2, 3, 10 })
                foreach (var b in new Entity[] { -2, 0, 1 })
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
