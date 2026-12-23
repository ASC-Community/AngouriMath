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
    /// Over the reals a root with a name in it is provided where the equation has a real value at it. Where a logarithm is
    /// inside a radicand or an arcsine, the condition had <c>e + u</c> in place of <c>ln(u)</c>: <c>sqrt(ln(x)) (x - a) = 0</c>
    /// was <c>a provided e + a &gt;= 0</c>, where it is <c>a &gt;= 1</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3107
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAConditionThroughALogarithmTest
    {
        private static double[] MembersAt(Entity set, string name, Entity value)
            => ((FiniteSet)set).Select(member =>
            {
                var (root, condition) = member is Providedf(var expression, var predicate) ? (expression, predicate) : (member, (Entity)Boolean.True);
                var holds = condition.Substitute(name, value).Evaled;
                Assert.True(holds is Boolean || holds.IsNaN, $"{member} has the condition {holds} at {name} = {value}");
                return holds == Boolean.True ? root.Substitute(name, value) : null;
            }).Where(root => root is not null).Select(root => (double)((Number.Real)root!.EvalNumerical()).EDecimal.ToDouble()).ToArray();

        private static void AreTheRoots(double[] actual, string[] expected, string solved)
        {
            Assert.True(actual.Length == expected.Length, $"{solved} has the roots {string.Join(", ", actual)}");
            foreach (var root in expected)
            {
                var value = ((Number.Real)root.ToEntity().EvalNumerical()).EDecimal.ToDouble();
                Assert.True(actual.Any(member => System.Math.Abs(member - value) < 1e-9), $"{root} is missing from {solved}");
            }
        }

        [Theory]
        [InlineData("sqrt(ln(x)) * (x - a) = 0", "1/2", "1")]
        [InlineData("sqrt(ln(x)) * (x - a) = 0", "-1", "1")]
        [InlineData("sqrt(ln(x)) * (x - a) = 0", "3", "1", "3")]
        [InlineData("sqrt(5 - ln(x)) * (x - a) = 0", "10", "e^5", "10")]
        [InlineData("sqrt(5 - ln(x)) * (x - a) = 0", "200", "e^5")]
        [InlineData("sqrt(x - ln(x)) * (x - a) = 0", "2", "2")]
        [InlineData("sqrt(log(2, x) - 3) * (x - a) = 0", "7", "8")]
        [InlineData("sqrt(log(2, x) - 3) * (x - a) = 0", "9", "8", "9")]
        [InlineData("(sqrt(5 - ln(x)) * (x - 10))^a = 0", "2", "e^5", "10")]
        [InlineData("arccos(ln(x) / 3) = a", "0", "e^3")]
        [InlineData("arccos(ln(x) / 3) = a", "2", "e^(3 * cos(2))")]
        [InlineData("arccos(ln(x) / 3) = a", "4")]
        // An order can hold through a logarithm that is not real: abs(ln(-2) / 4) is 0.80.
        [InlineData("arccos(ln(x) / 4) * (x - a) = 0", "-2", "e^4")]
        [InlineData("arccos(ln(x) / 4) * (x - a) = 0", "2", "e^4", "2")]
        [InlineData("sqrt(1 + x * ln(x)^2) * (x - a) = 0", "-1")]
        [InlineData("sqrt(1 + x * ln(x)^2) * (x - a) = 0", "2", "2")]
        // The orders inside a logarithm are kept, and the logarithm's own left out (#3010, #2956).
        [InlineData("ln(sqrt(x)) * (x - a) = 0", "-2", "1")]
        [InlineData("ln(sqrt(x)) * (x - a) = 0", "2", "1", "2")]
        public void Issue3107_ARootIsProvidedTheOrderOfTheLogarithm(string equation, string a, params string[] roots)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            foreach (var solved in new Entity[] { MathS.SolveEquation(equation.ToEntity(), "x"), equation.ToEntity().Solve("x") })
                AreTheRoots(MembersAt(solved, "a", a.ToEntity()), roots, $"{solved.Stringize()} at a = {a}");
        }

        /// <summary><c>sin(pi x) sqrt(2 - ln(x)) = 0</c> has the whole numbers 1 to 7 and <c>e^2</c>, 7.389, and nothing else.</summary>
        [Fact]
        public void Issue3107_AFamilysMembersAreThoseWhereTheLogarithmIsWithinTheOrder()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = "sin(pi * x) * sqrt(2 - ln(x)) = 0".ToEntity().Solve("x");
            var families = solved.Nodes.OfType<IndexedUnionf>().ToList();
            Assert.Equal(2, families.Count);
            var members = families.SelectMany(family => family is IndexedUnionf(var n, var over, var body)
                ? Enumerable.Range(-6, 13).Where(k => ((Set)over).TryContains(k, out var within) && within).SelectMany(k => MembersAt(body, n.Stringize(), k)) : new double[0]).ToArray();
            AreTheRoots(members, new[] { "1", "2", "3", "4", "5", "6", "7" }, solved.Stringize());
            Assert.Contains(solved.Nodes, node => node == "e^2".ToEntity());
        }

        /// <summary>A logarithm of a power of its own base is the exponent, so a condition that holds everywhere is not written.</summary>
        [Theory]
        [InlineData("sqrt(ln(x)) = a", "a >= 0")]
        [InlineData("sqrt(ln(2 * x)) = a", "a >= 0")]
        [InlineData("sqrt(ln(x + 1)) = a", "a >= 0")]
        [InlineData("sqrt(log(2, x)) = a", "a >= 0")]
        public void Issue3107_AnOrderThatHoldsEverywhereIsNotAdded(string equation, string condition)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var root = Assert.IsType<Providedf>(Assert.Single((FiniteSet)equation.ToEntity().Solve("x")));
            Assert.Equal(condition.ToEntity(), root.Predicate);
        }

        /// <summary>
        /// The name cancels in the logarithm at the root: <c>ln(e^5 + a - a) - 5 &gt;= 0</c> is <c>0 &gt;= 0</c>, which rounding
        /// could make false at a value of <c>a</c>.
        /// </summary>
        [Theory]
        [InlineData("(ln(x - a) - 5)^(3/2) = 0", "e^5 + a")]
        [InlineData("sqrt(ln(a * x) - 5) = 0", "e^5 / a")]
        [InlineData("arccos(ln(a * x) / 4) = 0", "e^4 / a")]
        [InlineData("arcsin(ln(x - a) / 3) = 0", "1 + a")]
        public void Issue3107_AnOrderTheNameCancelsInIsNotAdded(string equation, string root)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal(root.ToEntity(), Assert.Single((FiniteSet)equation.ToEntity().Solve("x")));
        }
    }
}
