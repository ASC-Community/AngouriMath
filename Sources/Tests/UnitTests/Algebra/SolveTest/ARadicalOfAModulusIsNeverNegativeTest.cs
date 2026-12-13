//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// A root of a modulus is real and not negative, so raising <c>sqrt(abs(x)) = -1</c> to
    /// <c>abs(x) = 1</c> adds the circle <c>e^(i r)</c>, none of whose members is a root. The equation
    /// has <c>x</c> only inside the modulus, so the family is judged by its members at a few angles, and
    /// dropped where none of those with a value is a root.
    /// https://github.com/asc-community/AngouriMath/issues/2712
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ARadicalOfAModulusIsNeverNegativeTest
    {
        [Theory]
        [InlineData("sqrt(abs(x)) = -1")]
        [InlineData("sqrt(abs(x - 4) - 3) = -5")]
        [InlineData("sqrt(abs(x)) + 1 = 0")]
        [InlineData("sqrt(abs(x) + 1) = -1")]
        [InlineData("2 sqrt(abs(x)) + 3 = 0")]
        [InlineData("abs(x) ^ (1/4) = -1")]
        [InlineData("abs(x) ^ (3/4) = -1")]
        [InlineData("abs(x) ^ (3/2) = -8")]
        [InlineData("sqrt(abs(x)) * abs(x) = -8")]
        public void HasNoRoot(string equation)
            => Assert.Equal(Set.Empty, equation.ToEntity().Solve("x"));

        // Each answer is one family, every member of which is a root: |x| = 4 and |x| = 0, and not
        // the |x| = 1 and |x| = 1/4 the squares add.
        [Theory]
        [InlineData("sqrt(abs(x)) - abs(x) + 2", 4)]
        [InlineData("sqrt(abs(x)) + 2 abs(x)", 0)]
        [InlineData("sqrt(abs(x)) + abs(x)", 0)]
        [InlineData("sqrt(abs(x)) - 2", 4)]
        [InlineData("abs(x) ^ (3/2) - 8", 4)]
        public void HasOneCircleOfRoots(string residual, int modulus)
        {
            var root = Assert.Single(Assert.IsType<Set.FiniteSet>(residual.ToEntity().Equalizes(0).Solve("x")));
            foreach (var angle in new[] { "0", "1/3", "2", "-5/2" })
            {
                var member = root.Vars.Aggregate(root, (at, parameter) => at.Substitute(parameter, angle.ToEntity()));
                Assert.Equal(0, ((Entity.Number.Complex)(MathS.Abs(member) - modulus).Evaled).Abs().EDecimal.ToDouble(), 12);
                Assert.Equal(0, ((Entity.Number.Complex)residual.ToEntity().Substitute("x", member).Evaled).Abs().EDecimal.ToDouble(), 12);
            }
        }

        // Every x on the imaginary axis is as far from 1 as from -1, so these are roots, 0 and i among
        // them. The family the modulus is inverted into, -(e^(i r) + 1) / (1 - e^(i r)), has no value at
        // r = 0, which is no evidence against it, and it is judged at a member that has one.
        [Theory]
        [InlineData("abs((x + 1) / (x - 1)) - 1")]
        [InlineData("abs((x + 2) / (x - 2)) - 1")]
        public void KeepsACircleWithNoValueAtAngleZero(string residual)
        {
            foreach (var x in new[] { "0", "i" })
                Assert.Equal(0, ((Entity.Number.Complex)residual.ToEntity().Substitute("x", x.ToEntity()).Evaled).Abs().EDecimal.ToDouble(), 12);
            var answer = residual.ToEntity().Equalizes(0).Solve("x");
            Assert.NotEqual(Set.Empty, answer);
            var root = Assert.Single(Assert.IsType<Set.FiniteSet>(answer));
            foreach (var angle in new[] { "pi / 2", "1/3", "2", "-5/2" })
            {
                var member = (Entity.Number.Complex)root.Vars.Aggregate(root, (at, parameter) => at.Substitute(parameter, angle.ToEntity())).Evaled;
                Assert.Equal(0, member.RealPart.EDecimal.ToDouble(), 12);
                Assert.Equal(0, ((Entity.Number.Complex)residual.ToEntity().Substitute("x", member).Evaled).Abs().EDecimal.ToDouble(), 12);
            }
        }

        // The inverse of what is inside the modulus is one branch of many, so only some members of the
        // family are roots: tan(2 e^(i r)) at r = 0 is tan(2), and arctan(tan(2)) = 2 - pi, while at
        // r = pi/2 it is i tanh(2), and arctan(i tanh(2)) = 2i. sin(3 e^(i r)) is the same at r = 0
        // and r = pi/2, with arcsin(sin(3)) = pi - 3 and arcsin(i sinh(3)) = 3i.
        [Theory]
        [InlineData("abs(arctan(x)) - 2")]
        [InlineData("abs(arcsin(x)) - 3")]
        public void KeepsACircleWithSomeMembersRoots(string residual)
        {
            var answer = residual.ToEntity().Equalizes(0).Solve("x");
            Assert.NotEqual(Set.Empty, answer);
            var root = Assert.Single(Assert.IsType<Set.FiniteSet>(answer));
            var member = (Entity.Number.Complex)root.Vars.Aggregate(root, (at, parameter) => at.Substitute(parameter, "pi / 2".ToEntity())).Evaled;
            Assert.Equal(0, member.RealPart.EDecimal.ToDouble(), 12);
            Assert.Equal(0, ((Entity.Number.Complex)residual.ToEntity().Substitute("x", member).Evaled).Abs().EDecimal.ToDouble(), 12);
        }
    }
}
