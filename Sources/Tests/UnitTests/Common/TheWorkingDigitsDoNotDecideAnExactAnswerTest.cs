//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using PeterO.Numbers;
using System;
using System.Linq;
using System.Threading;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// An exact answer does not depend on how many digits numbers are evaluated to, nor on how many were set before it was
    /// asked, or on another thread. With ten digits every angle was the first of the table of sines, and <c>sin(pi/2)</c> was
    /// <c>sqrt(3)/2</c>; the table's angles had the digits of its first use, and so had the ends of the ranges of the inverse
    /// functions. https://github.com/asc-community/AngouriMath/issues/3225
    /// </summary>
    /// <remarks>
    /// The digits are set for the scope of one test, and nothing static is worked out with them any more, so a test here
    /// changes no other. <see cref="WhatWasAskedBeforeDoesNotDecide"/> is what would show it: it asks between two settings.
    /// </remarks>
    [Trait("Area", "Common")]
    public sealed class TheWorkingDigitsDoNotDecideAnExactAnswerTest
    {
        private static IDisposable Digits(int digits)
            => MathS.Settings.DecimalPrecisionContext.Set(new EContext(digits, ERounding.HalfUp, -100, 1000, false));

        /// <summary>The distance of an answer from the value of a question, both evaluated to a hundred digits.</summary>
        private static double Distance(Entity answer, Entity question)
            => ((Number.Complex)(answer - question).Evaled).Abs().EDecimal.ToDouble();

        [Theory]
        [InlineData(5), InlineData(6), InlineData(8), InlineData(10), InlineData(11), InlineData(12), InlineData(13)]
        [InlineData(16), InlineData(17), InlineData(18), InlineData(20), InlineData(30), InlineData(100)]
        public void ATableAngleHasItsOwnValue(int digits)
        {
            foreach (var function in new[] { "sin", "cos", "tan", "cotan", "sec", "cosec" })
                foreach (var n in new[] { 1, 2, 3, 4, 5, 6, 8, 10, 12 })
                    for (var k = -n; k <= 2 * n; k++)
                    {
                        var question = $"{function}({k} * pi / {n})".ToEntity();
                        Entity answer;
                        using (Digits(digits))
                            answer = question.Simplify();
                        var atAHundred = question.Simplify();
                        if (atAHundred == MathS.NaN)
                            Assert.Equal(atAHundred, answer);
                        else
                            Assert.True(Distance(answer, question) < 1e-60, $"{question} was {answer} with {digits} digits");
                    }
        }

        [Theory]
        [InlineData("sin(pi/2)", "1"), InlineData("sin(pi/3)", "sqrt(3)/2"), InlineData("cos(2 * pi/3)", "-1/2")]
        [InlineData("sin(7 * pi/6)", "-1/2"), InlineData("tan(pi/4)", "1"), InlineData("cotan(pi/2)", "0")]
        [InlineData("cos(pi/5)", "(sqrt(5) + 1)/4"), InlineData("sin(2 * arcsin(1/2))", "sqrt(3)/2")]
        public void ATableValueIsExactWithAnyDigits(string question, string value)
        {
            var expected = value.ToEntity().Simplify();
            foreach (var digits in new[] { 6, 8, 10, 12, 16, 30, 100, 8, 100 })
                using (Digits(digits))
                    Assert.Equal(expected, question.ToEntity().Simplify());
        }

        [Fact]
        public void AnAngleNearATableOneIsNotIt()
        {
            foreach (var digits in new[] { 6, 8, 10, 12, 16, 30, 100 })
                using (Digits(digits))
                    foreach (var near in new[] { "sin(pi/6 + 10^(-20))", "sin(pi/6 + 10^(-5))", "sin(pi/6 + 10^(-60))", "sin(5236/10000)" })
                        Assert.NotEqual("1/2".ToEntity().InnerSimplified, near.ToEntity().Simplify());
        }

        [Fact]
        public void WhatWasAskedBeforeDoesNotDecide()
        {
            var questions = new[] { "sin(pi/2)", "cos(pi/3)", "tan(pi/3)", "sin(pi/12)" }.Select(MathS.FromString).ToArray();
            var equations = new[] { "arccos(x) = pi", "arcsin(x) = pi/2", "arcsin(x) = -pi/2", "arccotan(x) = pi/2" }.Select(MathS.FromString).ToArray();
            string[] Ask()
                => questions.Select(q => q.Simplify().Stringize()).Concat(equations.Select(e => e.Solve("x").Stringize())).ToArray();
            var expected = new[] { "1", "1/2", "sqrt(3)", "sin(pi/12)".ToEntity().Simplify().Stringize(), "{ -1 }", "{ 1 }", "{ -1 }", "{ 0 }" };
            foreach (var digits in new[] { 100, 50, 8, 100, 30, 100, 12, 6, 100 })
                using (Digits(digits))
                    Assert.Equal(expected, Ask());
        }

        [Fact]
        public void AnotherThreadDoesNotDecide()
        {
            var settings = new[] { 6, 100, 10, 50, 8, 30 };
            var wrong = new string?[settings.Length];
            var threads = settings.Select((digits, at) => new Thread(() =>
            {
                using var _ = Digits(digits);
                for (var round = 0; round < 20 && wrong[at] is null; round++)
                    foreach (var (question, value) in new[] { ("sin(pi/2)", "1"), ("cos(2 * pi/3)", "-1/2"), ("tan(pi/4)", "1") })
                        if (question.ToEntity().Simplify() is var answer && answer != value.ToEntity().InnerSimplified)
                            wrong[at] = $"{question} was {answer} with {digits} digits";
            }) { IsBackground = true }).ToArray();
            foreach (var thread in threads)
                thread.Start();
            foreach (var thread in threads)
                thread.Join();
            Assert.All(wrong, Assert.Null);
        }

        [Theory]
        [InlineData("arccos(x) = pi", "-1"), InlineData("arcsin(x) = pi/2", "1"), InlineData("arccotan(x) = pi/2", "0")]
        [InlineData("arccos(x) = 4"), InlineData("arcsin(x) = 2"), InlineData("arcsin(x) = pi/2 + 10^(-5)"), InlineData("arccotan(x) = 1.6")]
        [InlineData("x^2 = 2", "sqrt(2)", "-sqrt(2)"), InlineData("x^3 = 1", "1", "-1/2 + sqrt(3)/2 * i", "-1/2 - sqrt(3)/2 * i")]
        public void NoRootIsLostOrAdded(string equation, params string[] roots)
        {
            foreach (var digits in new[] { 8, 10, 12, 16, 30, 100, 50, 100 })
            {
                Set answer;
                using (Digits(digits))
                    answer = equation.ToEntity().Solve("x");
                var found = Assert.IsType<FiniteSet>(answer);
                Assert.Equal(roots.Length, found.Count);
                foreach (var root in roots)
                    Assert.Contains(found, one => Distance(one, root) < 1e-60);
            }
        }

        [Fact]
        public void ASetHoldsItsMembersUnderOtherDigits()
        {
            foreach (var made in new[] { 20, 30, 100 })
            {
                FiniteSet set;
                using (Digits(made))
                    set = Assert.IsType<FiniteSet>("{ sqrt(2), 5, sqrt(3) }".ToEntity().Simplify());
                foreach (var asked in new[] { 20, 50, 100 })
                    using (Digits(asked))
                    {
                        Assert.True(set.Contains("sqrt(2)"), $"made with {made} digits, asked with {asked}");
                        Assert.True(set.Contains("sqrt(12)/2"), $"made with {made} digits, asked with {asked}");
                        Assert.False(set.Contains("sqrt(5)"));
                        Assert.Equal("{ sqrt(2), 5, sqrt(3) }".ToEntity().Simplify(), set);
                    }
            }
        }

        [Fact]
        public void AFamilyOverTheRationalsIsNotListedAtItsWholeIndices()
        {
            Assert.IsType<Entity.Set.Intersectionf>(@"union({ x }, x in QQ) /\ [0; 1]".ToEntity().Simplify());
            Assert.Equal("{ 1, 2, 3 }".ToEntity(), @"union({ x }, x in ZZ+) /\ [0; 3]".ToEntity().Simplify());
            foreach (var digits in new[] { 8, 16, 30, 100 })
                using (Digits(digits))
                    Assert.Equal(Entity.Boolean.True, "100 in image(9 c / 5 + 32, c in (0; 100))".ToEntity().Evaled);
        }
    }
}
