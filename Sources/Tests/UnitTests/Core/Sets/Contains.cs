//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using Xunit;
using static AngouriMath.Entity;
using AngouriMath.Extensions;

namespace AngouriMath.Tests.Core.Sets
{
    [Trait("Area", "Core")]
    public sealed class Contains
    {
        [Theory]
        [InlineData("{}", "2", false)]
        [InlineData("{}", "a", false)]
        [InlineData("{}", "{}", false)]
        [InlineData("{ a }", "a", true)]
        [InlineData("{ a }", "{}", false, false)]
        [InlineData("{ 1, 2, 3 }", "1", true)]
        [InlineData("{ 1, 2, 3 }", "{ 1 }", false)]
        [InlineData("{ 1, 2, 3, 4 }", "3.5", false)]
        [InlineData("{ 1, 2, 3, x^3 }", "x^3", true)]
        [InlineData("{ 1, 2, 3, { x^3 } }", "3", true)]
        [InlineData("{ 1, 2, x, { x^3 } }", "x", true)]
        [InlineData("{ 1, 2, 3, { x^3 } }", "{ x^3 }", true)]
        [InlineData("{ a, b, 1 }", "a", true)]
        [InlineData("{ a, b, { 1 } }", "{ 1 }", true)]
        [InlineData("{ a, b, { 1, b } }", "{ 1, b }", true)]
        [InlineData("{ a, b, { 1, b } }", "2", false, false)]
        [InlineData("{ a, b, { 1, b } }", "x", false, false)]
        [InlineData("{ a, b, { 1, b } }", "x^3", false, false)]
        [InlineData("{ a, b, { 1, b } }", "2b", false, false)]
        [InlineData("{ 1, 2 }", "x^3", false, false)]
        [InlineData("{ 1, 2, { x } }", "x^3", false, false)]
        [InlineData("{ x, 2 sqrt(2) }", "sqrt(2)", false, false)]
        [InlineData("[0; 3)", "2", true)]
        [InlineData("[3; -3]", "0", false)]
        [InlineData("[2; 2]", "2", true)]
        [InlineData("[2; 2)", "2", false)]
        [InlineData("(2; 2)", "2", false)]
        [InlineData("(2; 2]", "2", false)]
        [InlineData("[2; 5)", "5", false)]
        [InlineData("[2; 5]", "5", true)]
        [InlineData("(2; 5)", "2", false)]
        [InlineData("[2; 5)", "2", true)]
        [InlineData("[2; a)", "a", false)]
        // An end is in a closed interval only where the interval is not empty: a in [2; a] holds
        // for a >= 2 alone, and b in [b; a) for b < a, so neither is decided.
        // https://github.com/asc-community/AngouriMath/issues/2756
        [InlineData("[2; a]", "a", false, false)]
        [InlineData("[b; a)", "b", false, false)]
        [InlineData("[a; +oo)", "a", true)]
        [InlineData("[2; a]", "3", false, false)]
        [InlineData("[2; a]", "1", false)]
        [InlineData("(b; a)", "b", false)]
        [InlineData("(b; a)", "x", false, false)]
        [InlineData("({1,2}; {3,4})", "x", false, false)]
        [InlineData("{ x : x > 0 }", "3", true)]
        [InlineData("{ x : x < 0 }", "3", false)]
        [InlineData("{ x : x = a }", "a", true)]
        [InlineData("{ x : x = a }", "b", false, false)]
        [InlineData("RR", "3", true)]
        [InlineData("RR", "-3", true)]
        [InlineData("RR", "-0.3243", true)]
        [InlineData("RR", "3 + i", false)]
        [InlineData("RR", "x", false, false)]
        [InlineData("CC", "3 + i", true)]
        [InlineData("BB", "true", true)]
        [InlineData("BB", "false", true)]
        [InlineData("BB", "3", false)]
        [InlineData("QQ", "3 / 4", true)]
        [InlineData("QQ", "3 / 4 + i", false)]
        [InlineData("ZZ", "3 / 4 + i", false)]
        [InlineData("ZZ", "3 / 4", false)]
        [InlineData("ZZ", "8", true)]
        [InlineData("ZZ", "-8", true)]
        [InlineData("ZZ \\ {-8}", "-8", false)]
        [InlineData("{x} /\\ {y}", "1", false, false)]
        [InlineData("{x} /\\ {y}", "z", false, false)]
        [InlineData("{x} /\\ {1}", "1", false, false)]
        [InlineData("{x} /\\ {1}", "x", false, false)]
        [InlineData("{1} /\\ {1}", "1", true)]
        [InlineData("{x} /\\ {x}", "x", true)]
        [InlineData("{1} \\ {y}", "1", false, false)]
        [InlineData("{1} \\ {y}", "z", false, false)]
        [InlineData("{1} \\ {1}", "1", false)]
        [InlineData("{1} \\ {1}", "x", false, false)] // can't determine x in {1}
        [InlineData("{x} \\ {x}", "1", false, false)] // can't determine 1 in {x}
        [InlineData("{x} \\ {x}", "x", false)]
        [InlineData("{x} \\ {y}", "1", false, false)]
        [InlineData("{x} \\ {y}", "z", false, false)]
        // 1 is in {1}, and so outside the difference whatever x is: decided, by Kleene's and.
        // https://github.com/asc-community/AngouriMath/issues/2219
        [InlineData("{x} \\ {1}", "1", false)]
        [InlineData("{x} \\ {1}", "x", false, false)]

        // A closed non-leaf is not a number and not a boolean, so it is a member of
        // none of the special sets -- and that is decided, not unknown. It used to be
        // a member of every one of them, because TryContains answered with MayContain's
        // deliberately permissive result.
        // https://github.com/asc-community/AngouriMath/issues/995
        [InlineData("BB", "[1, 2]", false)]
        [InlineData("ZZ", "[1, 2]", false)]
        [InlineData("QQ", "[1, 2]", false)]
        [InlineData("RR", "[1, 2]", false)]
        [InlineData("CC", "[1, 2]", false)]
        [InlineData("ZZ /\\ BB", "[1, 2]", false)]
        [InlineData("RR", "{ 1, 2 }", false)]
        [InlineData("RR", "[0; 1]", false)]
        // and the leaves it always decided correctly still are decided correctly
        [InlineData("RR", "2", true)]
        [InlineData("BB", "RR", false)]
        [InlineData("RR", "RR", false)]
        public void Test(string given, string expected, bool containsExpected, bool tryContainsExpected = true)
        {
            var actualRaw = given.ToEntity();
            var actual = Assert.IsAssignableFrom<Set>(actualRaw);
            var simplified = expected.ToEntity().InnerSimplified;
            Assert.Equal(tryContainsExpected, actual.TryContains(simplified, out var containsActual));
            Assert.Equal(containsExpected, containsActual);
        }

        // A finite set keys its members by their hundred-digit evaluations, and one number written
        // two ways can differ in the last digit: a miss on the key was "not a member".
        // https://github.com/asc-community/AngouriMath/issues/2755
        [Theory]
        [InlineData("sqrt(8)", "{ 2 sqrt(2) }", true)]
        [InlineData("1/sqrt(2)", "{ sqrt(2) / 2 }", true)]
        [InlineData("sin(pi/4)", "{ sqrt(2) / 2 }", true)]
        [InlineData("sin(pi/3)", "{ sqrt(3) / 2 }", true)]
        [InlineData("sqrt(3)/3", "{ 1/sqrt(3) }", true)]
        [InlineData("(1 + sqrt(2))^2", "{ 3 + 2 sqrt(2) }", true)]
        [InlineData("1/2 + sqrt(5)/2", "{ (1 + sqrt(5)) / 2 }", true)]
        [InlineData("sqrt(8)", "{ -2 sqrt(2), 2 sqrt(2) }", true)]
        [InlineData("sqrt(-8)", "{ 2 sqrt(2) * i }", true)]
        [InlineData("sqrt(8) - 2 sqrt(2)", "{ 0 }", true)]
        [InlineData("sqrt(8)", "{ x, 2 sqrt(2) }", true)]
        [InlineData("{ sqrt(8) }", "{ { 2 sqrt(2) }, 1 }", true)]
        [InlineData("{ sqrt(8), 1 }", "{ { 2 sqrt(2) }, { 1 } }", false)]
        // Near in the evaluations and different numbers: told apart, not left undecided.
        [InlineData("pi + 10^(-60)", "{ pi }", false)]
        [InlineData("pi * 10^(-80)", "{ e * 10^(-80) }", false)]
        [InlineData("-2 sqrt(2)", "{ 2 sqrt(2) }", false)]
        public void ARespelledMemberIsAMember(string element, string set, bool expected)
        {
            var finite = Assert.IsType<Set.FiniteSet>(set.ToEntity());
            Assert.True(finite.TryContains(element.ToEntity(), out var contains));
            Assert.Equal(expected, contains);
            Assert.Equal(expected ? Boolean.True : Boolean.False, $"{element} in {set}".ToEntity().Evaled);
            Assert.Equal(expected ? Boolean.True : Boolean.False, $"{element} in {set}".ToEntity().Simplify());
        }

        [Theory]
        [InlineData("{ sqrt(8), 2 sqrt(2) }", 1)]
        [InlineData("{ (1 + sqrt(2))^2, 3 + 2 sqrt(2), 1 }", 2)]
        [InlineData("{ 1/sqrt(2) } \\/ { sqrt(2) / 2 }", 1)]
        [InlineData("{ (1 + sqrt(2))^2 } \\ { 3 + 2 sqrt(2) }", 0)]
        [InlineData("{ (1 + sqrt(2))^2, 1 } \\ { 3 + 2 sqrt(2) }", 1)]
        [InlineData("{ (1 + sqrt(2))^2 } /\\ { 3 + 2 sqrt(2) }", 1)]
        [InlineData("{ pi, pi + 10^(-60) }", 2)]
        public void ARespelledMemberIsOneMember(string set, int count)
            => Assert.Equal(count, Assert.IsType<Set.FiniteSet>(set.ToEntity().Simplify()).Count);

        // The members are given one spelling before they are evaluated: as decimals they differ in the last digits.
        // https://github.com/asc-community/AngouriMath/issues/3083
        [Theory]
        [InlineData("{ sqrt(8) } \\ { 2 sqrt(2) }", 0)]
        [InlineData("{ (1 + sqrt(2))^2 } /\\ { 3 + 2 sqrt(2) }", 1)]
        public void AnEvaluatedRespellingIsOneMember(string operation, int count)
            => Assert.Equal(count, Assert.IsType<Set.FiniteSet>(operation.ToEntity().Evaled).Count);

        [Theory]
        [InlineData("{ x : x = a and x > a }", "a", false)]
        public void TestSkip(string given, string expected, bool containsExpected)
            => Test(given, expected, containsExpected);
    }
}
