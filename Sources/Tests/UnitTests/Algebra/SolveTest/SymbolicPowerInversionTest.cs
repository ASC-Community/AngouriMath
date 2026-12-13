//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// <c>x^p = v</c> with a symbolic exponent was answered <c>{ v^(1/p) }</c>, the principal
    /// candidate alone. At <c>p = 2</c>, <c>v = 4</c> that misses <c>-2</c>; and
    /// <c>x^(1/a) = -1</c> gave <c>(-1)^a</c>, which at <c>a = 2</c> is <c>1</c>, whose square
    /// root is <c>1</c>, not <c>-1</c>. The preimages depend on which values <c>p</c> takes --
    /// how many logarithms <c>(ln(v) + 2 pi i k)/p</c> are principal, and whether <c>p</c> is a
    /// rational the evaluator takes the real root for -- so the equation is left unsolved, as
    /// the set of <c>x</c> for which it holds. A value of 0 has the one preimage 0, which is
    /// still answered.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2938">#2938</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class SymbolicPowerInversionTest
    {
        /// <summary>
        /// The answer is the condition, and at each sample point it holds exactly where the
        /// equation does: at the roots the principal candidate missed, and not at the candidate
        /// where it was no root.
        /// </summary>
        [Theory]
        [InlineData("x^a = b", "a = 2, b = 4", "-2", true)]
        [InlineData("x^a = b", "a = 2, b = 4", "2", true)]
        [InlineData("x^a = b", "a = 1/2, b = -1", "1", false)]
        [InlineData("x^a = 4", "a = 2", "-2", true)]
        [InlineData("x^a = 1", "a = 2", "-1", true)]
        [InlineData("x^(1/a) = -1", "a = 2", "1", false)]
        [InlineData("x^(1/a) = -1", "a = 2/3", "-1/2 + sqrt(3)/2 * i", true)]
        [InlineData("x^(2 a) = b", "a = 1, b = 4", "-2", true)]
        [InlineData("(x + 1)^a = b", "a = 2, b = 4", "-3", true)]
        // A positive x has one preimage for a real exponent, but e^(ln(8) + 2 pi i) is 8 as well,
        // and 8 ^ (1 / a) provided 8 ^ (1 / a) > 0 was the answer.
        [InlineData("x ^ (a provided x > 0) = 8", "a = ln(8) + 2 * pi * i", "e", true)]
        [InlineData("x ^ (a provided x > 0) = 8", "a = 3", "-2", false)]
        public void IsLeftAsTheConditionThatHoldsAtTheRoots(string equation, string at, string x, bool holds)
        {
            var solved = Assert.IsType<Set.ConditionalSet>(equation.ToEntity().Solve("x"));
            var predicate = solved.Predicate.Substitute("x", x.ToEntity());
            foreach (var assignment in at.Split(", "))
            {
                var parts = assignment.Split(" = ");
                predicate = predicate.Substitute(parts[0], parts[1].ToEntity());
            }
            Assert.Equal(Boolean.Create(holds), predicate.Simplify().EvalBoolean());
        }

        /// <summary>0 is the only preimage of 0, wherever it is one, and that is still answered.</summary>
        [Fact]
        public void ZeroIsStillSolved()
        {
            var root = Assert.IsType<Providedf>(Assert.Single(Assert.IsType<Set.FiniteSet>("x^a = 0".ToEntity().Solve("x"))));
            Assert.Equal(Entity.Number.Integer.Zero, root.Expression);
            Assert.Equal(Boolean.True, root.Predicate.Substitute("a", 2).EvalBoolean());
            Assert.Equal(Boolean.False, root.Predicate.Substitute("a", -1).EvalBoolean());
        }

        /// <summary>A numeric exponent is inverted as it was.</summary>
        [Theory]
        [InlineData("x^(1/2) = -1", "{  }")]
        [InlineData("x^2 = 4", "{ 2, -2 }")]
        public void NumericExponentsAreUnchanged(string equation, string expected)
            => Assert.Equal(expected, equation.ToEntity().Solve("x").ToString());
    }
}
