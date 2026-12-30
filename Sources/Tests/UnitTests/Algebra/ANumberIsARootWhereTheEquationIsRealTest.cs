//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a root that is a number is one where the names of the equation let every value in it be real:
    /// <c>sqrt(x - a) (x + 1) = 0</c> was answered <c>{ a, -1 }</c>, and -1 is a root for <c>a &lt;= -1</c> alone.
    /// https://github.com/asc-community/AngouriMath/issues/2956
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ANumberIsARootWhereTheEquationIsRealTest
    {
        [Theory]
        [InlineData("sqrt(x - a) * (x + 1) = 0", "-1", "-2", "0")]
        [InlineData("(sqrt(x - a) * (x - 2))^3 = 0", "2", "1", "3")]
        [InlineData("sqrt(x - a) * (x^2 - 1) = 0", "1", "0", "2")]
        [InlineData("arcsin(x - a) * (x - 3) = 0", "3", "2", "0")]
        [InlineData("(x + 1) * x^a = 0", "-1", "2", "1/2")]
        [InlineData("ln(x - a) * (x - 1) = 0", "1", "-3", "2")]
        [InlineData("ln(x) * (x - a) = 0", "a", "2", "-2")]
        [InlineData("ln(ln(x)) * (x - a) = 0", "a", "3", "1/2")]
        [InlineData("(x - a)^2 * ln(x)^3 = 0", "a", "2", "-2")]
        public void WhereItIsOne(string equation, string root, string whereItIs, string whereItIsNot)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var roots = equation.ToEntity().Solve("x");
            Assert.True(Has(whereItIs), $"{roots.Stringize()} at a = {whereItIs}");
            Assert.False(Has(whereItIsNot), $"{roots.Stringize()} at a = {whereItIsNot}");

            bool Has(string value)
            {
                Entity a = value.ToEntity().InnerSimplified;
                var at = root.ToEntity().Substitute("a", a).EvalNumerical();
                return Assert.IsType<Entity.Set.FiniteSet>(roots.Substitute("a", a).InnerSimplified)
                    .Any(member => member.Evaled is Entity.Number.Complex found && (found - at).Abs() < 1e-30);
            }
        }

        /// <summary>A root that is one through the logarithm has no condition of it: ln(-2) is ln(-2).</summary>
        [Fact]
        public void ThroughTheLogarithm()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var roots = "ln(x) = ln(a)".ToEntity().Solve("x").Substitute("a", -2).InnerSimplified;
            Assert.Equal(Entity.Number.Integer.Create(-2), Assert.Single(Assert.IsType<Entity.Set.FiniteSet>(roots)).Evaled);
        }

        /// <summary>A condition that holds for every value is not written, and neither is one over the complex numbers.</summary>
        [Fact]
        public void WhereItAlwaysIs()
        {
            Assert.Equal("{ a, -1 }".ToEntity(), "sqrt(x - a) * (x + 1) = 0".ToEntity().Solve("x"));
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal("{ e ^ a }".ToEntity(), "ln(x) = a".ToEntity().Solve("x"));
            Assert.Equal("{ 1, a }".ToEntity(), "(x - 1) * (x - a) = 0".ToEntity().Solve("x"));
            Assert.DoesNotContain("arcsin(x - a) * (x - 3) = 0".ToEntity().Solve("x").Nodes, node => node == "a - a".ToEntity());
        }
    }
}
