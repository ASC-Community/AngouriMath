//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// The <c>x</c> in a set that mentions <c>x</c> are those in the set of that <c>x</c>, and not the set as written:
    /// <c>x in { 1, x^2 }</c> holds at 0 and 1, and was answered <c>{ 1, x^2 }</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3108
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AMemberOfASetThatMentionsItTest
    {
        [Theory]
        [InlineData("x in {x + 1}", "", "0 1 -1")]
        [InlineData("x in {1, x^2}", "0 1", "2 -1 1/2")]
        [InlineData("x in {1, 2x - 3}", "1 3", "0 2")]
        [InlineData("x in {1, x}", "0 1 -7/2", "")]
        [InlineData("x in {1/x}", "1 -1", "0 2")]
        [InlineData("x in [0; x]", "0 1/2 7", "-1")]
        [InlineData("x in [x^2; 1]", "0 1/2 1", "-1 2")]
        [InlineData("x in (x; 5)", "", "0 5 6")]
        [InlineData("x in {y : y > x}", "", "0 1 -1")]
        [InlineData("x in {y : y^2 = x}", "0 1", "2 -1")]
        [InlineData("x in {1, x^2} \\/ [2; x]", "0 1 2 9", "-1 3/2")]
        [InlineData("x in RR \\ {x^2}", "2 -1", "0 1")]
        [InlineData("x in RR /\\ {x^2, 3}", "0 1 3", "2 -1")]
        [InlineData("x in {1, x^2} and x > 0", "1", "0 2")]
        [InlineData("x in {1, x^2} or x = 5", "0 1 5", "2")]
        [InlineData("not (x in {1, x^2})", "2 -1", "0 1")]
        [InlineData("not (x in [0; x])", "-1", "0 1")]
        [InlineData("not (x in RR \\ {x^2})", "0 1", "2")]
        // A set that is not solved for x is left as the statement, and decides a number.
        [InlineData("x in [sin(x); 1]", "0 1", "-1 2")]
        [InlineData("x in (0; 1) \\/ [sin(x); 1]", "0 1/2 1", "-1 2")]
        [InlineData("x in RR \\ [0; x]", "-1", "0 1")]
        // Newton's method lists some of the members to leave out.
        [InlineData("x > 10 and x in RR \\ {floor(x)}", "21/2", "11 12 5")]
        [InlineData("x in RR \\ {abs(x)}", "-1", "2")]
        // The bound x is not the unknown.
        [InlineData("x in {x : x > 2}", "3", "2 0")]
        [InlineData("x in {x : x > 2} \\/ {x^2}", "3 0 1", "2 -1")]
        public void Issue3108_TheUnknownInASetThatMentionsIt(string statement, string inside, string outside)
        {
            foreach (var codomain in new[] { Domain.Complex, Domain.Real })
            {
                using var _ = MathS.Settings.Codomain.Set(codomain);
                var solved = MathS.FromString(statement, useCache: false).Solve("x");
                Assert.DoesNotContain((Variable)"x", solved.FreeVariables);
                foreach (var (points, expected) in new[] { (inside, true), (outside, false) })
                    foreach (var point in points.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                    {
                        Assert.True(solved.TryContains(point.ToEntity(), out var contains), $"{solved} does not decide {point}");
                        Assert.True(expected == contains, $"{point} in {solved.Stringize()} is {contains}");
                    }
            }
        }

        [Theory]
        [InlineData("x in {1, 2}", "{ 1, 2 }")]
        [InlineData("x in ZZ", "ZZ")]
        [InlineData("x in {a, 2}", "{ a, 2 }")]
        [InlineData("x in {x : x > 2}", "{ x : x > 2 }")]
        public void Issue3108_ASetThatDoesNotMentionTheUnknownIsTheAnswer(string statement, string set)
            => Assert.Equal(set.ToEntity(), statement.ToEntity().Solve("x"));

        /// <summary><c>{ x : x in S }</c> is <c>S</c> only where <c>S</c> does not mention <c>x</c>.</summary>
        [Fact]
        public void Issue3108_ASetBuilderOverASetThatMentionsItsNameIsNotThatSet()
        {
            Assert.Equal("{ 1, 2 }".ToEntity(), "{ x : x in { 1, 2 } }".ToEntity().Simplify());
            var simplified = "{ x : x in { 1, x^2 } }".ToEntity().Simplify();
            Assert.DoesNotContain((Variable)"x", simplified.FreeVariables);
            Assert.True(((Set)simplified).TryContains(0, out var zero) && zero);
            Assert.True(((Set)simplified).TryContains(4, out var four) && !four);
        }
    }
}
