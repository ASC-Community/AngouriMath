//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A remainder, an Iverson bracket, a count of the primes and a case of a piecewise jump as a floor does, and on each side
    /// of the jump each of them is one expression: <c>a mod b</c> is <c>a - b k</c>, where <c>k</c> is the floor of <c>a / b</c>
    /// there. The substitution read the value at the point, which is the limit from one side at most.
    /// https://github.com/asc-community/AngouriMath/issues/3162
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitAtAJumpInsideAnExpressionTest
    {
        [Theory]
        // The rows of the issue, and those found with them.
        [InlineData("(x mod 1)^2", "3", "1", "0")]
        [InlineData("(x mod 1) + x", "3", "4", "3")]
        [InlineData("(x mod 1) / x", "0", "-oo", "1")]
        [InlineData("e^(x mod 2)", "4", "e^2", "1")]
        [InlineData("iverson(x > 3) * x", "3", "0", "3")]
        [InlineData("primepi(x)^2", "3", "1", "4")]
        // The nodes alone.
        [InlineData("x mod 1", "3", "1", "0")]
        [InlineData("x mod 3", "0", "3", "0")]
        [InlineData("x mod (-3)", "0", "0", "-3")]
        [InlineData("iverson(x >= 3)", "3", "0", "1")]
        [InlineData("primepi(x)", "3", "1", "2")]
        // A dividend that turns round, a divisor that moves, and a step inside another.
        [InlineData("((3 - x) mod 1)^2", "3", "0", "1")]
        [InlineData("(5 mod x) * x", "5", "0", "25")]
        [InlineData("primepi(floor(x)) * x", "3", "3", "6")]
        [InlineData("(floor(x) mod 3) + x", "3", "5", "3")]
        [InlineData("x * (x mod pi)", "pi", "pi^2", "0")]
        // The predicates of a bracket and of a piecewise.
        [InlineData("iverson(x in [3; 5]) * x", "3", "0", "3")]
        [InlineData("iverson(x in (3; 5)) * x", "5", "5", "0")]
        [InlineData("iverson(x > 3 or x < 1) + x", "3", "3", "4")]
        [InlineData("piecewise(x provided x > 3, 1 provided true) + x", "3", "4", "6")]
        [InlineData("piecewise(x provided x in [3; 5], 0 provided true)", "3", "0", "3")]
        // The argument's cut: -1 + i x is above the negative numbers for x > 0 and below them for x < 0.
        [InlineData("2 * arg(-1 + i * x)", "0", "-2 pi", "2 pi")]
        public void EachSideIsAnsweredAndTheTwoSidedLimitIsNot(string input, string at, string fromTheLeft, string fromTheRight)
        {
            var expr = MathS.FromString(input);
            var destination = MathS.FromString(at);
            Assert.Equal(MathS.FromString(fromTheLeft).Evaled, expr.Limit("x", destination, ApproachFrom.Left).Evaled);
            Assert.Equal(MathS.FromString(fromTheRight).Evaled, expr.Limit("x", destination, ApproachFrom.Right).Evaled);
            Assert.Equal(MathS.NaN, expr.Limit("x", destination, ApproachFrom.BothSides).Evaled);
        }

        [Theory]
        // The value at the point alone is not the limit there.
        [InlineData("iverson(x = 3) * x", "3", "0")]
        [InlineData("iverson(x in ZZ) * x", "3", "0")]
        [InlineData("iverson(x in {3, 4}) + x", "3", "3")]
        [InlineData("piecewise(1 provided x = 3, x^2 provided true) * x", "3", "27")]
        // Two jumps that cancel.
        [InlineData("(x mod 1) + (-x mod 1)", "0", "1")]
        // No jump at the point.
        [InlineData("(x mod 1)^2", "5/2", "1/4")]
        [InlineData("(x mod 1) / x", "1/2", "1")]
        [InlineData("(2 x mod x) + x", "3", "3")]
        [InlineData("iverson(x > 3) * x", "4", "4")]
        [InlineData("iverson(x in [3; 5]) * x", "4", "4")]
        [InlineData("primepi(x)^2", "4", "4")]
        [InlineData("piecewise(x provided x > 3, 1 provided true) + x", "2", "3")]
        // A dividend that touches a multiple of the divisor and turns back.
        [InlineData("x^2 mod 1", "0", "0")]
        [InlineData("(x^2 mod 1) / x^2", "0", "1")]
        [InlineData("(-x^2) mod 1", "0", "1")]
        public void TheLimitIsTheOneBothSidesHave(string input, string at, string expected)
        {
            var expr = MathS.FromString(input);
            foreach (var side in new[] { ApproachFrom.Left, ApproachFrom.Right, ApproachFrom.BothSides })
                Assert.Equal(MathS.FromString(expected).Evaled, expr.Limit("x", MathS.FromString(at), side).Evaled);
        }

        // Toward an infinity a remainder or a bracket jumps all the way in or settles, and l'Hopital's rule, which reads the
        // derivative of x mod 1 as 1, says nothing where it does not settle.
        [Theory]
        [InlineData("((3 - 1/x) mod 3) * 2", "6")]
        [InlineData("iverson(1/x > 0) * 3", "3")]
        [InlineData("((x mod 1) + x) / x", "1")]
        [InlineData("(ln(x) + (x mod 1)) / ln(x)", "1")]
        [InlineData("(x + iverson(sin(x) > 0)) / x", "1")]
        [InlineData("(x mod 1) / x", "0")]
        [InlineData("(x mod x^2) / x", "1")]
        public void TheLimitAtInfinity(string input, string expected)
            => Assert.Equal(MathS.FromString(expected).Evaled, MathS.FromString(input).Limit("x", MathS.FromString("+oo")).Evaled);

        // Where the predicate is not decided on the way in, the bound name stays inside the limit.
        [Theory]
        [InlineData("limit(piecewise(x provided sin(1/x) > 0, 1 provided true), x, 0)")]
        [InlineData("limit(piecewise(x provided x > 3, 1 provided true), x, a)")]
        [InlineData("limit(piecewise(x provided sin(1/x) > 0, 1 provided true) + x, x, 0)")]
        public void AnUndecidedCaseLeavesTheLimitUnevaluated(string input)
            => Assert.IsType<Limitf>(MathS.FromString(input).Simplify());

        // Each of these is defined for whole numbers, or jumps where two elements meet, and its value at the point says
        // nothing about the way in.
        [Theory]
        [InlineData("gcd(x, 6) * x")]
        [InlineData("phi(x) * x")]
        [InlineData("mobius(x) * x")]
        [InlineData("card({x, 3}) * x")]
        [InlineData("iverson(3 divides x) * x")]
        public void TheValueAtAWholeNumberIsNotTheLimit(string input)
        {
            foreach (var side in new[] { ApproachFrom.Left, ApproachFrom.Right, ApproachFrom.BothSides })
                Assert.IsType<Limitf>(MathS.FromString(input).Limit("x", 3, side));
        }

        // The name of an integral is its own, and its values are not those near the destination.
        [Fact]
        public void ABoundNameIsNotTheVariableOfTheLimit()
        {
            var expr = MathS.FromString("integral(iverson(t > 3), t, 0, 5) + x");
            Assert.Equal(expr.Substitute("t", "x").Limit("x", 3, ApproachFrom.Left).Evaled, expr.Limit("x", 3, ApproachFrom.Left).Evaled);
        }
    }
}
