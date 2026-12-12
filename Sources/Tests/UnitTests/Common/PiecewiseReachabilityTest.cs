//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// The two reachability patterns asked for by
    /// https://github.com/asc-community/AngouriMath/issues/327.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A piecewise takes its first matching case, and both rules follow from that alone --
    /// neither needs any predicate to be decidable, which is what makes them applicable
    /// where the existing true/false reduction is not.
    /// </para>
    /// <para>
    /// <b>A repeated predicate</b>: if <c>c</c> guards an earlier case, then wherever
    /// <c>c</c> holds that earlier case is taken, so a later case guarded by the same
    /// <c>c</c> can never be reached.
    /// </para>
    /// <para>
    /// <b>A repeated expression</b>: two *consecutive* cases with the same expression are
    /// one case guarded by either predicate. Consecutive matters -- an intervening case
    /// with a different expression could match between them, and merging across it would
    /// change which value is taken.
    /// </para>
    /// </remarks>
    [Trait("Area", "Common")]
    public sealed class PiecewiseReachabilityTest
    {
        [Theory]
        // A later case with an already-seen predicate is unreachable.
        [InlineData("piecewise(a provided c, b provided c)", "piecewise(a provided c)")]
        [InlineData("piecewise(a provided c, b provided d, g provided c)",
                    "piecewise(a provided c, b provided d)")]
        [InlineData("piecewise(a provided c, b provided c, g provided c)", "piecewise(a provided c)")]
        // Consecutive cases with one expression merge their predicates.
        [InlineData("piecewise(a provided b, a provided c)", "piecewise(a provided b or c)")]
        [InlineData("piecewise(k provided h, a provided b, a provided c)",
                    "piecewise(k provided h, a provided b or c)")]
        [InlineData("piecewise(a provided b, a provided c, a provided d)",
                    "piecewise(a provided b or c or d)")]
        public void ThePatternApplies(string from, string to)
            => Assert.Equal(to.ToEntity().InnerSimplified, from.ToEntity().InnerSimplified);

        [Theory]
        // Different predicates and different expressions: nothing to do.
        [InlineData("piecewise(a provided c, b provided d)")]
        // The same expression, but not consecutive -- b provided d could be taken between
        // them, so merging the two `a` cases would change the value where d holds.
        [InlineData("piecewise(a provided c, b provided d, a provided f)")]
        public void ThePatternDoesNotApply(string expr)
            => Assert.Equal(expr.ToEntity().InnerSimplified, expr.ToEntity().InnerSimplified);

        /// <summary>
        /// The rules must not change which value the piecewise takes at any point. Checked
        /// by substituting every combination of truth values into the predicates and
        /// comparing the two forms, rather than by trusting the rewrite.
        /// </summary>
        [Theory]
        [InlineData("piecewise(a provided c, b provided c)")]
        [InlineData("piecewise(a provided c, b provided d, g provided c)")]
        [InlineData("piecewise(a provided b, a provided c)")]
        [InlineData("piecewise(k provided h, a provided b, a provided c)")]
        [InlineData("piecewise(a provided c, b provided d, a provided f)")]
        public void TheValueIsUnchangedForEveryAssignment(string expr)
        {
            var original = expr.ToEntity();
            var simplified = original.InnerSimplified;
            var predicates = new[] { "b", "c", "d", "f", "h" };
            for (var mask = 0; mask < 1 << predicates.Length; mask++)
            {
                Entity before = original, after = simplified;
                for (var i = 0; i < predicates.Length; i++)
                {
                    Entity truth = (mask & (1 << i)) != 0 ? MathS.Boolean.True : MathS.Boolean.False;
                    before = before.Substitute(predicates[i], truth);
                    after = after.Substitute(predicates[i], truth);
                }
                Assert.Equal(before.InnerSimplified, after.InnerSimplified);
            }
        }

        // A condition on a case's value is not a condition for taking the case: where the predicate holds and the
        // condition fails, the case is taken and has no value. Joined to the predicate, x = -1, y = 1 fell through
        // to the next case and gave 1. https://github.com/asc-community/AngouriMath/issues/2829
        [Theory]
        [InlineData("piecewise((x provided x > 0) provided y > 0, y)", "-1", "1", null)]
        [InlineData("piecewise((x provided x > 0) provided y > 0, y)", "2", "1", "2")]
        [InlineData("piecewise((x provided x > 0) provided y > 0, y)", "-1", "-3", "-3")]
        [InlineData("piecewise((x provided x > 0) provided y > 0, 1 provided x < 5, y)", "-1", "1", null)]
        // A condition the predicate forces is the case's own, and dropped.
        [InlineData("piecewise((x provided x > 0) provided x > 1, 7)", "1/2", "0", "7")]
        [InlineData("piecewise((x provided x > 0) provided x > 1, 7)", "2", "0", "2")]
        public void Issue2829_AConditionOnACaseValueStaysOnTheValue(string written, string x, string y, string? expected)
        {
            var expression = written.ToEntity();
            foreach (var form in new[] { expression.Simplify(), expression.Evaled, expression.InnerSimplified })
            {
                var value = form.Substitute("x", x.ToEntity()).Substitute("y", y.ToEntity()).Evaled;
                if (expected is null)
                    Assert.True(value.IsNaN, $"{form} is {value} at x = {x}, y = {y}");
                else
                    Assert.Equal(expected.ToEntity().Evaled, value);
            }
        }

        // Two spellings of one bound were ordered by their decimals, and sqrt(2) sqrt(3) evaluates one unit in the last
        // digit above sqrt(6): x >= sqrt(2) sqrt(3) was read as forcing x > sqrt(6). The middle case is the value at
        // x = sqrt(6), and the outer condition leaves no value there. https://github.com/asc-community/AngouriMath/issues/2894
        [Theory]
        [InlineData("piecewise(1 provided x > sqrt(6), 2 provided x >= sqrt(2)*sqrt(3), 3)")]
        [InlineData("piecewise(1 provided x < sqrt(6), 2 provided x <= sqrt(2)*sqrt(3), 3)")]
        [InlineData("piecewise(1 provided x > ln(6), 2 provided x >= ln(2) + ln(3), 3)")]
        [InlineData("piecewise(1 provided x > 6^(1/3), 2 provided x >= 2^(1/3)*3^(1/3), 3)")]
        [InlineData("piecewise(1 provided x > sqrt(2/3), 2 provided sqrt(2)/sqrt(3) <= x, 3)")]
        public void Issue2894_ACaseAtABoundSpelledTwoWaysIsKept(string written)
        {
            var expression = written.ToEntity();
            foreach (var form in new[] { expression.InnerSimplified, expression.Simplify() })
                Assert.Contains(((Entity.Piecewise)form).Cases, @case => @case.Expression == 2);
        }

        [Theory]
        [InlineData("(5 provided x >= sqrt(2)*sqrt(3)) provided x > sqrt(6)")]
        [InlineData("(5 provided x <= sqrt(2)*sqrt(3)) provided x < sqrt(6)")]
        [InlineData("(5 provided x >= ln(2) + ln(3)) provided x > ln(6)")]
        public void Issue2894_AStrictConditionAtABoundSpelledTwoWaysIsKept(string written)
        {
            var expression = written.ToEntity();
            foreach (var form in new[] { expression.InnerSimplified, expression.Simplify() })
                Assert.Contains(((Entity.Providedf)form).Predicate.Nodes, node => node is Entity.Greaterf or Entity.Lessf);
        }

        // What is proven is still decided: a bound equal to another as written over the primes, and two bounds 10^(-60) apart.
        [Theory]
        [InlineData("(5 provided x >= sqrt(6)) provided x > sqrt(2)*sqrt(3)")]
        [InlineData("(5 provided x >= ln(6)) provided x > ln(2) + ln(3)")]
        [InlineData("(5 provided x >= sqrt(8)) provided x > 2 sqrt(2)")]
        [InlineData("(5 provided x > sqrt(2)) provided x >= sqrt(2) + 10^(-60)")]
        [InlineData("(5 provided x < sqrt(2)) provided x <= sqrt(2) - 10^(-60)")]
        public void Issue2894_AProvenBoundStillDecides(string written)
        {
            var expression = written.ToEntity();
            foreach (var form in new[] { expression.InnerSimplified, expression.Simplify() })
                Assert.Single(((Entity.Providedf)form).Predicate.Nodes.OfType<Entity.ComparisonSign>());
        }

        // Rounding made 1 - e^(-200) the integer 1, so x > 1 - e^(-200) was read as forcing x >= 1, and kept in its place.
        [Fact]
        public void Issue2894_ABoundRoundingMadeRationalIsOrderedByItsEnclosure()
        {
            var expression = "(5 provided x >= 1) provided x > 1 - e^(-200)".ToEntity();
            foreach (var form in new[] { expression.InnerSimplified, expression.Simplify() })
                Assert.Equal("x >= 1".ToEntity(), ((Entity.Providedf)form).Predicate);
        }

        // A condition not e = 0 is dropped where the expression has no value at the zeros of e. A zero side, or the
        // expression at the root of a linear e, that only rounding made 0 decided it: 1/x has a value at
        // sqrt(2) - sqrt(2 + 10^(-80)), and 1/(x^2 - 2) at sqrt(2) + 10^(-80). https://github.com/asc-community/AngouriMath/issues/2894
        [Theory]
        [InlineData("(1/x) provided not x = sqrt(2) - sqrt(2 + 10^(-80))", true)]
        [InlineData("(1/(x^2 - 2)) provided not x - sqrt(2) - 10^(-80) = 0", true)]
        [InlineData("(1/(x - sqrt(2))) provided not x - sqrt(2) - 10^(-80) = 0", true)]
        [InlineData("(1/(x^2 - 2)) provided not x - sqrt(2) - e^(-1000) = 0", true)]
        [InlineData("(1/(x^2 - 2)) provided not x - sqrt(2) = 0", false)]
        [InlineData("(1/(x^2 - x - 1)) provided not x - (1 + sqrt(5))/2 = 0", false)]
        [InlineData("(1/x) provided not x = 0", false)]
        public void Issue2894_AConditionAtAPointRoundingMadeAZeroIsKept(string written, bool kept)
            => Assert.Equal(kept, written.ToEntity().Simplify() is Entity.Providedf);
    }
}
