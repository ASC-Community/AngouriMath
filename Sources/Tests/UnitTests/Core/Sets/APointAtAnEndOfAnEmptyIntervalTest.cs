//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Core.Sets
{
    /// <summary>
    /// A point united with an interval closes the interval's end only where the interval is not
    /// empty: <c>{ 2 } \/ (2; 1)</c> was <c>[2; 1)</c>, which is empty, and <c>{ a } \/ (a; b)</c>
    /// was <c>[a; b)</c>, which loses <c>a</c> where <c>b &lt;= a</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2756
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class APointAtAnEndOfAnEmptyIntervalTest
    {
        private static Entity IsIn(string value, Entity set) => $"{value} in ({set.Stringize()})".ToEntity().Simplify();

        /// <summary>Decided at the ends and on both sides of them, not read off the printed shape.</summary>
        [Theory]
        [InlineData("{ 2 } \\/ (2; 1)", "2", "1, 3/2, 0, 3")]
        [InlineData("{ 2 } \\/ [2; 1]", "2", "1, 3/2, 0, 3")]
        [InlineData("{ 1 } \\/ (2; 1)", "1", "2, 3/2, 0, 3")]
        [InlineData("{ 2 } \\/ (2; 1) \\/ { 5 }", "2, 5", "1, 3/2, 3")]
        [InlineData("{ (-sqrt(3)), 22/7, sqrt(2) / 2 } \\/ (sqrt(2) / 2; 1/2)", "-sqrt(3), 22/7, sqrt(2) / 2", "1/2, 3/5, 0, 1")]
        [InlineData("{ 2 } \\/ [2; 2)", "2", "1, 3")]
        [InlineData("{ 1 } \\/ (1; 2)", "1, 3/2", "2, 0")]
        [InlineData("[2; 1] /\\ [0; 2]", "", "2, 1, 0")]
        [InlineData("[1/2; 0] /\\ (-oo; 1/2]", "", "1/2, 0")]
        [InlineData("[0; 1] \\ [2; 1]", "0, 1, 1/2", "2")]
        [InlineData("[0; sqrt(2) / 2] \\/ [1/sqrt(2); 1]", "0, 1/2, sqrt(2) / 2, 1", "-1, 2")]
        public void TheAnswerHasTheMembersOfTheDefinition(string expression, string members, string others)
        {
            var simplified = expression.ToEntity().Simplify();
            foreach (var member in members.Split(", ", System.StringSplitOptions.RemoveEmptyEntries))
                Assert.Equal(Boolean.True, IsIn(member, simplified));
            foreach (var other in others.Split(", "))
                Assert.Equal(Boolean.False, IsIn(other, simplified));
        }

        /// <summary>
        /// With ends that are not numbers the interval may be empty, so the point stays beside it,
        /// and the answer holds the point at every order of the ends.
        /// </summary>
        [Theory]
        [InlineData("{ a } \\/ (a; b)", "a")]
        [InlineData("{ a } \\/ [a; b]", "a")]
        [InlineData("{ b } \\/ (a; b)", "b")]
        [InlineData("{ a } \\/ (b; a)", "a")]
        public void ThePointIsKeptWhereTheIntervalMayBeEmpty(string expression, string point)
        {
            var simplified = expression.ToEntity().Simplify();
            foreach (var (a, b) in new[] { ("1", "2"), ("2", "2"), ("2", "1") })
            {
                var at = simplified.Substitute("a", a).Substitute("b", b);
                Assert.Equal(Boolean.True, IsIn(point.Replace("a", a).Replace("b", b), at));
            }
        }

        /// <summary>An end of an interval is a member only where the interval is not empty.</summary>
        [Fact]
        public void AnEndIsAMemberOnlyOfAnIntervalKnownNotToBeEmpty()
        {
            Assert.False(((Set)"[a; b]".ToEntity()).TryContains("a", out _));
            Assert.False(((Set)"[a; b]".ToEntity()).TryContains("b", out _));
            Assert.True(((Set)"(a; b)".ToEntity()).TryContains("a", out var open) && !open);
            Assert.True(((Set)"[a; +oo)".ToEntity()).TryContains("a", out var ray) && ray);
            Assert.True(((Set)"[a; a]".ToEntity()).TryContains("a", out var point) && point);
            Assert.True(((Set)"[a; 2]".ToEntity()).TryContains("3", out var above) && !above);
        }

        /// <summary>
        /// Numbers that agree with an end to more digits than the evaluation keeps are not the end:
        /// their difference evaluates to 0, which shows nothing, so they are told apart by
        /// enclosures in more digits. <c>pi + 10^(-60) in [0; pi]</c> was decided yes by an
        /// order that took a difference evaluating to 0 for equality.
        /// </summary>
        [Theory]
        [InlineData("pi + 10^(-20)", "[0; pi]", false)]
        [InlineData("pi + 10^(-60)", "[0; pi]", false)]
        [InlineData("pi + 10^(-90)", "[0; pi]", false)]
        [InlineData("pi + 10^(-120)", "[0; pi]", false)]
        [InlineData("pi - 10^(-20)", "(0; pi)", true)]
        [InlineData("pi - 10^(-60)", "(0; pi)", true)]
        [InlineData("pi - 10^(-120)", "(0; pi)", true)]
        [InlineData("-10^(-60)", "[0; pi]", false)]
        [InlineData("10^(-60)", "(0; pi)", true)]
        [InlineData("pi + 10^(-20)", "{ pi }", false)]
        [InlineData("pi + 10^(-60)", "{ pi }", false)]
        [InlineData("pi + 10^(-90)", "{ pi }", false)]
        public void ANumberNearAnEndIsToldApartFromIt(string point, string set, bool member)
        {
            Assert.True(((Set)set.ToEntity()).TryContains(point.ToEntity(), out var contains));
            Assert.Equal(member, contains);
        }

        /// <summary>
        /// Two spellings of one number round apart in their last digits, and are compared by value:
        /// <c>1/sqrt(2) in [0; sqrt(2)/2)</c> was decided yes, and <c>1/sqrt(2) in { sqrt(2)/2 }</c> no.
        /// </summary>
        [Fact]
        public void EqualValuesSpelledApartAreEqual()
        {
            Assert.True(((Set)"[0; sqrt(2) / 2)".ToEntity()).TryContains("1 / sqrt(2)", out var open) && !open);
            Assert.True(((Set)"[0; sqrt(2) / 2]".ToEntity()).TryContains("1 / sqrt(2)", out var closed) && closed);
            Assert.True(((Set)"{ sqrt(2) / 2 }".ToEntity()).TryContains("1 / sqrt(2)", out var listed) && listed);
        }
    }
}
