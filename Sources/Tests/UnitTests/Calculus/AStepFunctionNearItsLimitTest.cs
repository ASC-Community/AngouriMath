//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// <c>floor</c>, <c>ceil</c>, <c>round</c> and <c>sgn</c> take only whole values, so one that has a limit from a side is
    /// equal to it on an interval on that side. <c>floor(x) ^ x</c> at 0+ is 0 to a positive power on <c>(0, 1)</c>, and was
    /// read as the form <c>0^0</c> and answered 1. No issue was filed; found by work/limitcheck at seed 11.
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AStepFunctionNearItsLimitTest
    {
        [Theory]
        [InlineData("floor(x)^x", "0")]
        [InlineData("floor(x)^tanh(x)", "0")]
        [InlineData("floor(x)^sin(x)", "0")]
        [InlineData("ceil(x)^x", "1")]
        [InlineData("x^sgn(x)", "0")]
        public void FromTheRight(string expression, string limit)
            => Assert.Equal(limit.ToEntity(), expression.ToEntity().Limit("x", 0, ApproachFrom.Right).Simplify());

        // floor(x) is -1 on (-1, 0), and (-1)^x tends to 1.
        [Fact]
        public void FromTheLeft()
            => Assert.Equal(1, "floor(x)^x".ToEntity().Limit("x", 0, ApproachFrom.Left).Simplify());

        // 1 from the left and 0 from the right: no limit.
        [Fact]
        public void BothSidesDiffer()
            => Assert.Equal(MathS.NaN, "floor(x)^x".ToEntity().Limit("x", 0).Simplify());

        // An infinity is approached from one side. floor(1/x) is 0 for x > 1, so floor(1/x)^(1/x) is 0 there, and it was
        // read as the form 0^0 and answered 1. https://github.com/asc-community/AngouriMath/issues/2849
        [Theory]
        [InlineData("floor(1/x)^(1/x)", "+oo", "0")]
        [InlineData("floor(1/x)^(1/ln(x))", "+oo", "0")]
        [InlineData("floor(e^(-x))^(1/x)", "+oo", "0")]
        [InlineData("ceil(-1/x)^(1/x)", "+oo", "0")]
        [InlineData("floor(1/x)^(1/x) + 1", "+oo", "1")]
        [InlineData("ceil(1/x)^(-1/x)", "-oo", "0")]
        [InlineData("floor(1/x)^x", "+oo", "0")]
        public void Issue2849_AtAnInfinity(string expression, string destination, string limit)
            => Assert.Equal(limit.ToEntity(), expression.ToEntity().Limit("x", destination.ToEntity()).Simplify());

        // A step that is 0 there, to a power that is not positive, has no value on the way in: 0^(-x) and 0^0. Each was 0,
        // read through 0^(-x), which is 0 provided -x > 0. https://github.com/asc-community/AngouriMath/issues/2849
        [Theory]
        [InlineData("floor(1/x)^(-x)", "+oo")]
        [InlineData("round(-2/x)^(-x) + 1", "+oo")]
        [InlineData("round(-1/x)^round(-1/2 + 1/ln(-x))", "-oo")]
        public void Issue2849_NoValueAtAnInfinity(string expression, string destination)
            => Assert.IsType<Entity.Limitf>(expression.ToEntity().Limit("x", destination.ToEntity()).Simplify());

        [Fact]
        public void Issue2849_NoValueFromTheRight()
            => Assert.IsType<Entity.Limitf>("floor(x)^(-x)".ToEntity().Limit("x", 0, ApproachFrom.Right).Simplify());

        // The same at a finite point from both sides. round(x^3), floor(1 - x^2), floor(cos(x)) and round(x) are 0 on either
        // side of 0, so these are 0^(-x^2) 0 and 0 / 0^abs(x), which have no value there, and each was 0: the rules that
        // answered read the expression without its steps put in. https://github.com/asc-community/AngouriMath/issues/2849
        [Theory]
        [InlineData("round(x^3)^(-x^2) * floor(1 - x^2)")]
        [InlineData("round(x^3)^(-x^2) * floor(cos(x))")]
        [InlineData("floor(cos(x)) / round(x)^abs(x)")]
        public void Issue2849_NoValueOnEitherSide(string expression)
            => Assert.IsType<Entity.Limitf>(expression.ToEntity().Limit("x", 0).Simplify());
    }
}
