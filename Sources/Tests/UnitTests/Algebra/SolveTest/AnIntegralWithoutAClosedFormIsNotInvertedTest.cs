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
    /// No root of an equation in an integral that has no closed form is written, which is not that it has none:
    /// <c>integral(sqrt(1 + t^4), t, 0, x) = 1</c> has one near 0.93.
    /// https://github.com/asc-community/AngouriMath/issues/3200
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnIntegralWithoutAClosedFormIsNotInvertedTest
    {
        [Theory]
        [InlineData("integral(sqrt(1 + t^4), t, 0, x) = 1")]
        [InlineData("integral(sqrt(1 + t^4), t, 0, x) = 0")]
        [InlineData("integral(t^t, t, 1, x) = 0")]
        [InlineData("integral(sin(t)^t, t, x, 1) = 0")]
        [InlineData("sin(integral(sqrt(1 + t^4), t, 0, x)) = 1/2")]
        [InlineData("(x - 1) * integral(sqrt(1 + t^4), t, 0, x) = 0")]
        public void IsLeftUnsolved(string statement)
            => Assert.Contains(statement.ToEntity().Solve("x").Nodes, node => node is Entity.Set.ConditionalSet);

        [Theory]
        [InlineData("integral(t^2, t, 0, x) = 0", "{ 0 }")]
        [InlineData("integral(x t^2, t, 0, 1) = 9", "{ 27 }")]
        [InlineData("integral(t^t, t, 1, 2) = x", "{ integral(t^t, t, 1, 2) }")]
        [InlineData("x * integral(t^t, t, 1, 2) = 3", "{ 3 / integral(t^t, t, 1, 2) }")]
        public void IsStillSolved(string statement, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, statement.ToEntity().Solve("x").Evaled);

        [Theory]
        [InlineData("exists x in RR : integral(sqrt(1 + t^4), t, 0, x) = 1")]
        [InlineData("forall x in RR : not (integral(t^t, t, 1, x) = 0)")]
        public void AQuantifierIsNotDecidedByIt(string statement)
        {
            Assert.IsNotType<Entity.Boolean>(statement.ToEntity().Evaled);
            Assert.IsNotType<Entity.Boolean>(statement.ToEntity().Simplify());
        }
    }
}
