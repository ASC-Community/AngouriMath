//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// <c>tan(w) = i</c> is <c>e^(2 i w) = 0</c>, so <c>tan</c> never takes <c>i</c> or <c>-i</c>, nor
    /// does <c>cotan</c>; <c>sec</c> and <c>cosec</c> never take 0, nor does a power of a number that
    /// is not 0. An equation in x through one of them alone, at such a value, has no roots, whatever
    /// is inside. <c>tan(arcsin(x)) = i</c> was answered with two points of size 10^8, found by
    /// Newton's method on <c>x - i cos(arcsin(x))</c>, which is <c>1 / (2x)</c> there.
    /// https://github.com/asc-community/AngouriMath/issues/2763
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AValueAFunctionNeverTakesHasNoRootsTest
    {
        [Theory]
        [InlineData("tan(arcsin(x)) = i")]
        [InlineData("tan(arcsin(x)) = -i")]
        [InlineData("cotan(arccos(x)) = i")]
        [InlineData("2 tan(arcsin(x)) = 2i")]
        [InlineData("tan(arcsin(x))^2 = -1")]
        [InlineData("tan(x^2 + 1) = i")]
        [InlineData("tan(sqrt(x)) = -i")]
        [InlineData("sec(x^2) = 0")]
        [InlineData("2^(x^2 + x) = 0")]
        public void HasNoRoots(string equation)
            => Assert.True(Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x")).IsSetEmpty);

        /// <summary>
        /// A root of a value only one of whose roots is omitted is still solved for the other:
        /// <c>(tan(x) - i)(tan(x) - 1) = 0</c> is <c>tan(x) = 1</c>, <c>x = pi/4 + pi n</c>.
        /// </summary>
        [Fact]
        public void AnotherValueIsStillSolved()
        {
            var roots = "(tan(x) - i)(tan(x) - 1) = 0".ToEntity().Solve("x");
            Assert.False(roots is Entity.Set.FiniteSet { IsSetEmpty: true });
            Assert.Contains("pi / 4", roots.ToString());
        }

        /// <summary>
        /// Newton's method keeps a point only where the step from it is short. <c>x - i cos(arcsin(x))</c>
        /// has no root, since <c>x = i sqrt(1 - x^2)</c> squares to <c>0 = -1</c>, and is <c>1 / (2x)</c>
        /// far out, under the search's tolerance but with a step as long as the point; and in double it
        /// is 0 there outright. Left unsolved, which is honest; the points are not roots.
        /// </summary>
        [Fact]
        public void APointWhereTheFunctionOnlyTendsToZeroIsNotARoot()
        {
            var roots = "x - i cos(arcsin(x)) = 0".ToEntity().Solve("x");
            Assert.False(roots is Entity.Set.FiniteSet { IsSetEmpty: false });
        }

        /// <summary>The search still answers a genuine root: <c>cos(x) = x</c> at 0.7390851332151607.</summary>
        [Fact]
        public void AGenuineRootIsStillFound()
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>("cos(x) = x".ToEntity().Solve("x"));
            Assert.Contains(roots, root => root.EvalNumerical() is var value
                && System.Math.Abs(value.RealPart.EDecimal.ToDouble() - 0.7390851332151607) < 1e-12
                && value.ImaginaryPart.IsZero);
        }
    }
}
