//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Extensions;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// <c>ln</c> takes its imaginary part in <c>(-pi, pi]</c>, so inverting it yields a preimage
    /// only for a value in that strip; and <c>(e ^ a) ^ c</c> is <c>e ^ (a c)</c> only where
    /// <c>a</c> stays in it. https://github.com/asc-community/AngouriMath/issues/2713
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class APrincipalRangeOffTheRealLineTest
    {
        private static Complex Value(Entity expression)
            => Assert.IsAssignableFrom<Complex>(expression.Evaled);

        private static bool IsNear(Entity left, Entity right)
        {
            var difference = Value(left) - Value(right);
            return Value(((Entity)difference).Abs()) is Real { } modulus
                && modulus.EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-20")) < 0;
        }

        /// <summary>The members of a family a condition does not rule out.</summary>
        private static System.Collections.Generic.List<Entity> Kept(Set solved, params int[] indices)
            => solved.Members(indices).Select(member => member switch
            {
                Providedf(var root, var condition) => condition.Simplify() is Entity.Boolean(false) ? null : root,
                _ => member
            }).Where(member => member is not null).Select(member => member!).ToList();

        [Theory]
        [InlineData("e^(ln(x)^2)", "1")]
        [InlineData("e^(ln(x)^2)", "e")]
        [InlineData("e^(ln(x)^2)", "1/2")]
        [InlineData("cos(ln(x)^2)", "1")]
        [InlineData("sin(ln(x)^2)", "1/2")]
        [InlineData("cosh(ln(x)^2)", "2")]
        [InlineData("e^(ln(x + 1)^2)", "1")]
        [InlineData("e^(ln(2x)^2)", "1")]
        [InlineData("e^(log(2, x)^2)", "1")]
        [InlineData("e^(arctan(x)^2)", "1")]
        public void EveryMemberKeptIsARoot(string left, string right)
        {
            var solved = $"{left} = {right}".ToEntity().Solve("x");
            var indices = Enumerable.Range(-12, 25).ToArray();
            var kept = Kept(solved, indices);
            Assert.NotEmpty(kept);
            Assert.True(kept.Count < solved.Members(indices).Count, $"nothing ruled out of {solved.Stringize()}");
            foreach (var root in kept)
                Assert.True(IsNear(left.ToEntity().Substitute("x", root), right.ToEntity()),
                    $"{root.Stringize()} is no root of {left} = {right}");
        }

        [Fact]
        public void APreimageInsideTheStripIsKept()
        {
            // ln(x) = sqrt(2 pi i) is 1.77 + 1.77i, inside the strip, so e ^ sqrt(2 pi i) is a root.
            var kept = Kept("e^(ln(x)^2) = 1".ToEntity().Solve("x"), -3, -2, -1, 0, 1, 2, 3);
            Assert.Contains(kept, root => IsNear(root, "e^sqrt(2 * pi * i)".ToEntity()));
            Assert.Contains(kept, root => IsNear(root, "1".ToEntity()));
        }

        [Theory]
        [InlineData("arctan", "2", "0.3", "1.2")]
        [InlineData("arctan", "3", "0.2", "1.1")]
        [InlineData("arcsin", "2", "0.3", "1.2")]
        [InlineData("arccos", "4", "2.8", "1.2")]
        [InlineData("arccotan", "2", "0.3", "1.2")]
        public void AnInverseTrigonometricValueIsInItsRange(string function, string modulus, string outside, string inside)
        {
            var solved = Assert.IsType<Set.FiniteSet>($"abs({function}(x)) = {modulus}".ToEntity().Solve("x"));
            var member = Assert.Single(solved);
            var (root, condition) = Assert.IsType<Providedf>(member) is var provided ? (provided.Expression, provided.Predicate) : default;
            var parameter = root.Vars.Single();
            Assert.Equal(Entity.Boolean.False, condition.Substitute(parameter, outside.ToEntity()).Simplify());
            Assert.Equal(Entity.Boolean.True, condition.Substitute(parameter, inside.ToEntity()).Simplify());
            var at = root.Substitute(parameter, inside.ToEntity());
            Assert.True(IsNear($"abs({function}(x))".ToEntity().Substitute("x", at), modulus.ToEntity()));
        }

        [Theory]
        [InlineData("ln(x) = abs(a) + 4i")]
        [InlineData("ln(x) = abs(a) - pi * i")]
        [InlineData("ln(x) = 2 abs(a) - 7/2 * i")]
        [InlineData("log(2, x) = abs(a) + 5i")]
        public void AValueOutsideTheStripHasNoPreimage(string equation)
            => Assert.Empty(Assert.IsType<Set.FiniteSet>(equation.ToEntity().Solve("x")));

        [Theory]
        [InlineData("ln(x) = abs(a) + pi * i")]
        [InlineData("ln(x) = abs(a) + 3i")]
        [InlineData("ln(x) = -abs(a) - 3i")]
        public void AValueInsideTheStripKeepsItsPreimage(string equation)
            => Assert.IsNotType<Providedf>(Assert.Single(Assert.IsType<Set.FiniteSet>(equation.ToEntity().Solve("x"))));

        [Theory]
        [InlineData("ln(x) = 2")]
        [InlineData("ln(x)^2 = 4")]
        [InlineData("arctan(x) = 1")]
        [InlineData("arcsin(x) = 1/2")]
        public void ANumericValueIsAnsweredAsBefore(string equation)
            => Assert.All(Assert.IsType<Set.FiniteSet>(equation.ToEntity().Solve("x")), root => Assert.IsNotType<Providedf>(root));

        [Theory]
        [InlineData("sqrt(e^(2x))")]
        [InlineData("(e^(2x))^(1/4)")]
        [InlineData("(e^(2x))^(-1/2)")]
        [InlineData("(e^(i * x))^(1/2)")]
        [InlineData("sqrt(e^(2x)) * e^x")]
        [InlineData("e^x / sqrt(e^(2x))")]
        [InlineData("sqrt(e^(2x)) - e^x")]
        public void APowerOfAnExponentialKeepsItsValue(string expression)
        {
            var original = expression.ToEntity();
            var simplified = original.Simplify();
            foreach (var point in new[] { "2.1 - 1.7i", "4", "-0.3 + 2.5i" })
                Assert.True(IsNear(original.Substitute("x", point.ToEntity()), simplified.Substitute("x", point.ToEntity())),
                    $"{simplified.Stringize()} at {point}");
        }

        [Fact]
        public void OverTheRealsAPowerOfAnExponentialStillMultipliesItsExponents()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal("e^x".ToEntity().Simplify(), "sqrt(e^(2x))".ToEntity().Simplify());
        }
    }
}
