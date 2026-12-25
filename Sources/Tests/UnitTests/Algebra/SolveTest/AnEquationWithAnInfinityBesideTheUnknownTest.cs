//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// Two infinite sides are equal where they have one sign, and <c>(1/2)^(+oo)</c> is 0. Neither is found by subtracting,
    /// dividing or taking a root, so an equation with an infinite number beside the unknown is left as it is.
    /// https://github.com/asc-community/AngouriMath/issues/3199
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnEquationWithAnInfinityBesideTheUnknownTest
    {
        [Theory]
        [InlineData("x + (+oo) = +oo")]
        [InlineData("+oo = x + (+oo)")]
        [InlineData("x * (+oo) = +oo")]
        [InlineData("x * (+oo) = -oo")]
        [InlineData("(+oo) / x = +oo")]
        [InlineData("(+oo)^x = 0")]
        [InlineData("x^(+oo) = 0")]
        [InlineData("2^(x * (+oo)) = 0")]
        [InlineData("e^(x - (+oo)) = 0")]
        [InlineData("1/(x + (+oo)) = 0")]
        [InlineData("arctan(x * (+oo)) = pi/2")]
        [InlineData("sgn(x * (+oo)) = 1")]
        [InlineData("x + ln(0) = ln(0)")]
        [InlineData("limit(e^(x t), t, +oo) = 0")]
        [InlineData("limit(e^(x t), t, +oo) = 1")]
        [InlineData("limit(t^x, t, +oo) = 0")]
        [InlineData("limit(x^t, t, +oo) = 0")]
        [InlineData("limit(x t, t, +oo) = +oo")]
        [InlineData("limit(x t, t, +oo) = 0")]
        [InlineData("limit(x t - t, t, +oo) = 0")]
        [InlineData("integral(e^(-x t), t, 0, +oo) = 2")]
        public void IsLeftUnsolved(string statement)
            => Assert.Contains(statement.ToEntity().Solve("x").Nodes, node => node is Entity.Set.ConditionalSet);

        [Theory]
        [InlineData("x = +oo", "{ }")]
        [InlineData("x + 1 = +oo", "{ }")]
        [InlineData("x^2 = +oo", "{ }")]
        [InlineData("e^x = +oo", "{ }")]
        [InlineData("2/x = +oo", "{ }")]
        [InlineData("ln(x) = -oo", "{ }")]
        [InlineData("x + a = +oo", "{ }")]
        [InlineData("x * (+oo) = 3", "{ }")]
        [InlineData("x + (+oo) = 3", "{ }")]
        [InlineData("x + (+oo) = x", "{ }")]
        [InlineData("(+oo)^x = 2", "{ }")]
        [InlineData("x^(+oo) = 2", "{ }")]
        [InlineData("e^(ln(x) * ln(0)) = 2", "{ }")]
        [InlineData("x / (+oo) = 1", "{ }")]
        [InlineData("limit(x + t, t, +oo) = 3", "{ }")]
        [InlineData("x / (+oo) = 0", "CC")]
        [InlineData("limit(1/(t x), t, +oo) = 0", "CC")]
        [InlineData("limit(x + 1/t, t, +oo) = 3", "{ 3 }")]
        [InlineData("limit((x t + 1)/(t + 2), t, +oo) = 3", "{ 3 }")]
        public void IsStillSolved(string statement, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, statement.ToEntity().Solve("x").Evaled);

        [Theory]
        [InlineData("x * (+oo) = +oo", "2", true)]
        [InlineData("x * (+oo) = +oo", "-2", false)]
        [InlineData("x ^ (+oo) = 0", "1/2", true)]
        [InlineData("limit(e^(x t), t, +oo) = 0", "-1", true)]
        [InlineData("limit(e^(x t), t, +oo) = 0", "1", false)]
        public void MembershipIsReadOffTheEquation(string statement, string number, bool isMember)
            => Assert.Equal((Entity)isMember, ((Entity)number).In(statement.ToEntity().Solve("x")).Evaled);

        [Theory]
        [InlineData("x * (+oo) - (+oo)")]
        [InlineData("x ^ (+oo)")]
        public void SolveEquationLeavesItToo(string expression)
            => Assert.IsType<Entity.Set.ConditionalSet>(expression.ToEntity().SolveEquation("x"));
    }
}
