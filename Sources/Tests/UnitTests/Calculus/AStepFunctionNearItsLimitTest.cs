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

        // A step of a quotient that tends to a whole number at an infinity, or to a half for round: x / (x + 1) is below
        // 1 at +oo and above it at -oo, so its floor is 0 and 1 there. The side is the sign of (x - (x + 1)) / (x + 1), and
        // for x / sqrt(x^2 + 1) that of x^2 - (x^2 + 1). Each step was left unevaluated, and a power of one that is 0 was
        // read as 0^0 and was 1. https://github.com/asc-community/AngouriMath/issues/2849
        [Theory]
        [InlineData("floor(x/(x+1))", "+oo", "0")]
        [InlineData("ceil(x/(x+1))", "+oo", "1")]
        [InlineData("floor(x/(x+1))", "-oo", "1")]
        [InlineData("floor(x/(x-1))", "-oo", "0")]
        [InlineData("ceil((2*x+1)/x)", "+oo", "3")]
        [InlineData("round((x+1)/(2*x))", "+oo", "1")]
        [InlineData("round((x-1)/(2*x))", "+oo", "0")]
        [InlineData("floor(tanh(x))", "+oo", "0")]
        [InlineData("sgn(x/(x+1) - 1)", "+oo", "-1")]
        [InlineData("floor(x/(x+1))^(1/x)", "+oo", "0")]
        [InlineData("floor(x/(x+1))^x * floor(1/x) * x", "+oo", "0")]
        [InlineData("floor(x/sqrt(x^2+1))^(1/x)", "+oo", "0")]
        [InlineData("ceil(x/sqrt(x^2+1))^(-1/x)", "-oo", "0")]
        [InlineData("ceil(x/(x+1))^2 + ceil(x/sqrt(x^2+1))^(-1/x)", "-oo", "4")]
        [InlineData("round(1/x) / ceil(ln(x+1)/ln(x))^x", "+oo", "0")]
        [InlineData("floor(sqrt(x^2+x)-x)^(1/x)", "+oo", "0")]
        [InlineData("floor(x+sqrt(x^2+1))^(-1/x)", "-oo", "0")]
        public void Issue2849_AQuotientsStepAtAnInfinity(string expression, string destination, string limit)
            => Assert.Equal(limit.ToEntity(), expression.ToEntity().Limit("x", destination.ToEntity()).Simplify());

        // With that step put in as 0, these are 0^(-x) 0, 0 / 0^x and 0 / 0^2, which have no value on the way to +oo. The
        // second was 0, with only ceil(-1/x) put in. https://github.com/asc-community/AngouriMath/issues/2849
        [Theory]
        [InlineData("floor(x/(x+1))^(-x) * ceil(-1/x)")]
        [InlineData("ceil(-1/x) / floor(x/(x+1))^x")]
        [InlineData("floor(e^x/(e^x+1)) / floor(x/sqrt(x^2+1))^2")]
        // 0^(-1/x) - 2 for x > 0, which has no value; it was -1.
        [InlineData("floor(sqrt(x^2+x)-x)^(-1/x) + sgn(sqrt(x^2+x)-x-1) * 2")]
        public void Issue2849_NoValueWithAQuotientsStepAtAnInfinity(string expression)
            => Assert.IsType<Entity.Limitf>(expression.ToEntity().Limit("x", Entity.Number.Real.PositiveInfinity).Simplify());

        // The step is 0 for x > 0, so the power is 0 there. In a sum the term's limit is asked first, below the outermost
        // limit, where the step was left in and the power read as 0^0, and each was 2.
        // https://github.com/asc-community/AngouriMath/issues/2849
        [Theory]
        [InlineData("floor(sqrt(x^2+x)-x)^(1/x) + 1", "+oo", "1")]
        [InlineData("ceil(x-sqrt(x^2+x))^(1/x) + 1", "+oo", "1")]
        [InlineData("floor(x+sqrt(x^2+1))^(-1/x) + round(e^x) * x", "-oo", "0")]
        // round(x / sqrt(x^2 + 1)) is -1 at -oo; it was left unevaluated, and the power was read as 0^0 and was 1.
        [InlineData("round(x/sqrt(x^2+1))", "-oo", "-1")]
        [InlineData("(1 + round(x/sqrt(x^2+1)))^(1/ln(-x))", "-oo", "0")]
        public void Issue2849_AStepInATermAtAnInfinity(string expression, string destination, string limit)
            => Assert.Equal(limit.ToEntity(), expression.ToEntity().Limit("x", destination.ToEntity()).Simplify());

        // With the step put in, each base is 0 once its terms cancel: (x + 1) - floor(x + 1) - x is x + 1 - 1 - x on
        // (0, 1). Raised to a power that is not positive, or divided by, it has no value there, and each was +oo.
        // https://github.com/asc-community/AngouriMath/issues/2849
        [Theory]
        [InlineData("((x+1) - floor(x+1) - x)^(-x)", "0", ApproachFrom.Right)]
        [InlineData("abs((x+1) - floor(x+1) - x)^(1/ln(x))", "0", ApproachFrom.Right)]
        [InlineData("sqrt((x+1) - floor(x+1) - x)^(x*ln(x))", "0", ApproachFrom.Right)]
        [InlineData("1/abs((x+1) - floor(x+1) - x)", "0", ApproachFrom.Right)]
        [InlineData("((x + floor(x))/x - 1)^(-x)", "0", ApproachFrom.Right)]
        [InlineData("(x - floor(x) - x + 2)^(2-x)", "2", ApproachFrom.Right)]
        [InlineData("(1/x + floor(1/x) - 1/x)^(-1/x)", "+oo", ApproachFrom.BothSides)]
        [InlineData("(x + floor(-1/x) - x)^(1/x)", "-oo", ApproachFrom.BothSides)]
        public void Issue2849_NoValueWhereAStepCancelsToZero(string expression, string destination, ApproachFrom side)
            => Assert.IsType<Entity.Limitf>(expression.ToEntity().Limit("x", destination.ToEntity(), side).Simplify());

        // To a positive power the same bases are 0, as they were.
        [Theory]
        [InlineData("((x+1) - floor(x+1) - x)^x", "0", ApproachFrom.Right, "0")]
        [InlineData("abs((x+1) - floor(x+1) - x)^sqrt(x) + 1", "0", ApproachFrom.Right, "1")]
        [InlineData("((x + floor(x))/x - 1)^x + 2", "0", ApproachFrom.Right, "2")]
        [InlineData("(1/x + floor(1/x) - 1/x)^(1/x) + 1", "+oo", ApproachFrom.BothSides, "1")]
        public void Issue2849_ZeroWhereAStepCancelsToZero(string expression, string destination, ApproachFrom side, string limit)
            => Assert.Equal(limit.ToEntity(), expression.ToEntity().Limit("x", destination.ToEntity(), side).Simplify());
    }
}
