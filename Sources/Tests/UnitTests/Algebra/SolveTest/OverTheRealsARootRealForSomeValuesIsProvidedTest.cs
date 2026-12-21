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
        /// <c>sinh(x)^2 = -(a^2 + 1)</c> has no real root: its four logarithms are of
        /// <c>(sqrt(-4 (a^2 + 1)) -+ sqrt(sqrt(-4 (a^2 + 1))^2 + 4)) / 2</c> and the like, which are not real and
        /// positive at any real <c>a</c>. <c>sinh(x)^2 = 4</c> has the two roots <c>-+ arsinh(2)</c>.
        /// </summary>
        [Fact]
        public void Issue2975_TheLogarithmOfANestedRadicalWhereItIsRealAndPositive()
        {
            foreach (var a in new Entity[] { 0, "1/2", 3 })
                Assert.Empty(Members(Solved("sinh(x)^2 = -(a^2 + 1)", Domain.Real), new Dictionary<string, Entity> { ["a"] = a }));
            var roots = Members(Solved("sinh(x)^2 = a", Domain.Real), new Dictionary<string, Entity> { ["a"] = 4 }).Select(root => (double)root.RealPart).OrderBy(root => root).ToList();
            Assert.Equal(2, roots.Count);
            var arsinh2 = System.Math.Log(2 + System.Math.Sqrt(5));
            Assert.True(System.Math.Abs(roots[0] + arsinh2) < 1e-12 && System.Math.Abs(roots[1] - arsinh2) < 1e-12, string.Join(", ", roots));
        }

        /// <summary>
        /// <c>sqrt(x) = ln(a)</c> is answered with <c>ln(a)^2</c>, which is not real at <c>a = -2</c>. At <c>a = -1</c> it is
        /// <c>-pi^2</c>, which solves the equation only through <c>sqrt(-pi^2) = pi i</c>, a value that is not real, so
        /// over the reals it is no root, as <c>sqrt(x) = pi i</c> has none
        /// (https://github.com/asc-community/AngouriMath/issues/2886, https://github.com/asc-community/AngouriMath/issues/3010).
        /// At <c>a = e</c> the root is 1.
        /// </summary>
        [Fact]
        public void Issue2975_AWholePowerOfALogarithmWhereItIsReal()
        {
            var roots = Solved("sqrt(x) = ln(a)", Domain.Real);
            Assert.Empty(Members(roots, new Dictionary<string, Entity> { ["a"] = -2 }));
            Assert.Empty(Members(roots, new Dictionary<string, Entity> { ["a"] = -1 }));
            var root = Assert.Single(Members(roots, new Dictionary<string, Entity> { ["a"] = MathS.e }));
            Assert.True(System.Math.Abs((double)root.RealPart - 1) < 1e-12 && IsReal(root), $"{root}");
        }

        /// <summary>
        /// <c>x^4 = cos(b) + sqrt(a) + ln(a)</c>: at a negative <c>a</c> the right side has the imaginary part
        /// <c>sqrt(-a) + pi</c>, and there is no real root; at <c>a = 1</c>, <c>b = 0</c> the roots are <c>-+ 2^(1/4)</c>.
        /// </summary>
        [Fact]
        public void Issue2975_ARootOfALogarithmAndASquareRootTogether()
        {
            var roots = Solved("x^4 = cos(b) + sqrt(a) + ln(a)", Domain.Real);
            Assert.Empty(Members(roots, new Dictionary<string, Entity> { ["a"] = "-1/2", ["b"] = 0 }));
            var kept = Members(roots, new Dictionary<string, Entity> { ["a"] = 1, ["b"] = 0 }).Select(root => (double)root.RealPart).OrderBy(root => root).ToList();
            Assert.Equal(2, kept.Count);
            Assert.True(System.Math.Abs(kept[0] + System.Math.Pow(2, 0.25)) < 1e-12 && System.Math.Abs(kept[1] - System.Math.Pow(2, 0.25)) < 1e-12, string.Join(", ", kept));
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
        [InlineData("sinh(x)^2 = -(a^2 + 1)")]
        [InlineData("sinh(x)^2 = a")]
        [InlineData("cosh(x) = 1/2 - sqrt(a^2 + 1)")]
        [InlineData("2^(x^2) = 1/2 - 1/sqrt(a^2 + 1)")]
        [InlineData("sqrt(x) = ln(a)")]
        [InlineData("sqrt(x) = 2 ln(a) - 1")]
        [InlineData("sqrt(x + 1) = ln(a) + sqrt(a)")]
        [InlineData("x^4 = cos(b) + sqrt(a) + ln(a)")]
        [InlineData("x^6 = sqrt(a) + a b + ln(a)")]
        [InlineData("2^x = ln(a) + sqrt(a) + b")]
        [InlineData("x^2 = arcsin(a)")]
        [InlineData("e^x = arccos(a)")]
        [InlineData("x = arcsin(sqrt(a))")]
        [InlineData("sqrt(x) = arcsin(a)")]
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
