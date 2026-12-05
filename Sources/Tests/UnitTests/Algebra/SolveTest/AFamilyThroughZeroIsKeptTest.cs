//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// A family of roots <c>c n</c>, with no offset, has its member at <c>n = 0</c> where the
    /// periodic function is 0 or 1. Through <c>1/u</c> that member is <c>1/0</c>, and through a root
    /// it carries <c>arg(0)</c> in its condition; a family is judged by that member, and both
    /// dropped it whole: <c>tan(1/x) = 0</c> and <c>cos(sqrt(x)) = 1</c> were <c>{ }</c>. And
    /// <c>cos(pi/x) = 1</c> kept its family with the member <c>pi/0</c> in it.
    /// https://github.com/asc-community/AngouriMath/issues/2710
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AFamilyThroughZeroIsKeptTest
    {
        private static Set Solve(string statement) => statement.ToEntity().Solve("x");

        [Theory]
        [InlineData("tan(1/x) = 0", "1/pi", "-1/pi", "1/(3pi)")]
        [InlineData("cos(1/x) = 1", "1/(2pi)", "-1/(2pi)", "1/(4pi)")]
        [InlineData("sin(1/x) = 0", "1/(2pi)", "-1/(2pi)", "1/pi")]
        [InlineData("cos(1/x^2) = 1", "sqrt(1/(2pi))", "-sqrt(1/(2pi))", "-sqrt(1/(4pi))")]
        [InlineData("cos(sqrt(x)) = 1", "0", "4pi^2", "16pi^2")]
        [InlineData("tan(sqrt(x)) = 0", "0", "pi^2", "4pi^2")]
        [InlineData("sin(sqrt(x)) = 0", "0", "pi^2", "4pi^2")]
        [InlineData("sin(sqrt(x + 1)) = 0", "-1", "pi^2 - 1", "4pi^2 - 1")]
        [InlineData("cos(1/sqrt(x)) = 1", "1/(4pi^2)", "1/(16pi^2)", "1/(36pi^2)")]
        // An odd root of a negative real is real, (-8)^(1/3) = -2.
        [InlineData("cos(x^(1/3)) = 1", "0", "8pi^3", "-8pi^3")]
        [InlineData("cos(x^(-1/3)) = 1", "1/(8pi^3)", "-1/(8pi^3)", "1/(64pi^3)")]
        // And x^(2/3) of a negative real is the square of its real cube root, (-8)^(2/3) = 4.
        [InlineData("cos(x^(2/3)) = 1", "0", "(2pi)^(3/2)", "-(2pi)^(3/2)")]
        [InlineData("tan(x^(2/3)) = 0", "0", "pi^(3/2)", "-pi^(3/2)")]
        public void EveryRootIsInTheAnswer(string equation, string root, string other, string third)
        {
            var solved = Solve(equation);
            foreach (var value in new[] { root, other, third })
                Assert.True(value.ToEntity().In(solved).Simplify() == Entity.Boolean.True,
                    $"{value} is a root of {equation}, missing from {solved.Stringize()}");
        }

        [Fact]
        public void ARootOfAPowerOfERootIsKept()
            => Assert.Equal(Entity.Boolean.True, "0".ToEntity().In(Solve("e^(sqrt(x)) = 1")).Simplify());

        /// <summary>Every member of a family through a reciprocal is a number: none is <c>1/0</c>.</summary>
        [Theory]
        [InlineData("cos(pi/x) = 1")]
        [InlineData("cosh(pi/x) = 1")]
        [InlineData("e^(pi/x) = 1")]
        [InlineData("tan(pi/x) = 0")]
        [InlineData("tan(1/x) = 0")]
        [InlineData("cos(1/x^2) = 1")]
        public void NoMemberIsUndefined(string equation)
        {
            var members = Solve(equation).Members(-3, -2, -1, 0, 1, 2, 3);
            Assert.NotEmpty(members);
            Assert.All(members, member =>
                Assert.True(member.Evaled is Number.Complex { IsFinite: true }, $"{member.Stringize()} has no value"));
        }
    }
}
