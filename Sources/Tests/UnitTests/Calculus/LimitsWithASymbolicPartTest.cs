//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// Limits whose value, or whose parts' values, hold another symbol: a quotient 0/0 under a function, and quotients
    /// at a symbolic point. Each answer is compared as a value, at values of the symbol of either sign.
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class LimitsWithASymbolicPartTest
    {
        private static Entity At(string expression, string destination, ApproachFrom side)
            => expression.ToEntity().Limit("x", destination.ToEntity(), side);

        private static void AssertHasTheValuesOf(string expected, Entity limit, params string[] values)
        {
            Assert.DoesNotContain(limit.Nodes, node => node is Entity.Limitf);
            foreach (var value in values)
            {
                var wanted = (Entity.Number.Complex)expected.ToEntity().Substitute("a", value.ToEntity()).EvalNumerical();
                var got = (Entity.Number.Complex)limit.Substitute("a", value.ToEntity()).EvalNumerical();
                Assert.True((wanted - got).Abs().EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1e-30")) < 0,
                    $"{limit} is {got} at a = {value}, and {expected} is {wanted}");
            }
        }

        private static void AssertIsUnevaluated(Entity limit)
        {
            Assert.NotEqual(MathS.NaN, limit.Evaled);
            Assert.Contains(limit.Nodes, node => node is Entity.Limitf);
        }

        /// <summary>https://github.com/asc-community/AngouriMath/issues/3064</summary>
        [Theory]
        [InlineData("(sin(a*x)/x)^2", "0", "a^2")]
        [InlineData("e^(sin(a*x)/x)", "0", "e^a")]
        [InlineData("((1 - cos(a*x))/x^2)^2", "0", "a^4/4")]
        [InlineData("cos(a*x)^(1/x^2)", "0", "e^(-a^2/2)")]
        [InlineData("(1 + sin(a*x))^(1/x)", "0", "e^a")]
        [InlineData("((sin(x) - sin(a))/(x - a))^2", "a", "cos(a)^2")]
        [InlineData("((e^x - e^a)/(x - a))^2", "a", "e^(2*a)")]
        public void Issue3064_AFunctionOfAnIndeterminateQuotientTakesItsLimit(string expression, string destination, string expected)
            => AssertHasTheValuesOf(expected, At(expression, destination, ApproachFrom.BothSides), "3/5", "-7/10", "19/10");

        /// <summary>
        /// The derivative of zeta at 2 is not one the library reads here, so the quotient is left unevaluated, and so is a
        /// function of it. https://github.com/asc-community/AngouriMath/issues/3064
        /// </summary>
        [Theory]
        [InlineData("((zeta(2 + x) - pi^2/6)/x)^2")]
        [InlineData("e^((zeta(2 + x) - pi^2/6)/x)")]
        public void Issue3064_AFunctionOfAnUndecidedQuotientIsUndecided(string expression)
            => AssertIsUnevaluated(At(expression, "0", ApproachFrom.BothSides));

        /// <summary>https://github.com/asc-community/AngouriMath/issues/3066</summary>
        [Theory]
        [InlineData("(x - a)/(tan(x) - tan(a))", "cos(a)^2")]
        [InlineData("(x - a)/(arctan(x) - arctan(a))", "1 + a^2")]
        [InlineData("(sin(x) - sin(a))/(tan(x) - tan(a))", "cos(a)^3")]
        [InlineData("(x^2 - a^2)/(tan(x) - tan(a))", "2*a*cos(a)^2")]
        public void Issue3066_AZeroUnderAConditionInTheDivisorIsZero(string expression, string expected)
        {
            foreach (var side in new[] { ApproachFrom.BothSides, ApproachFrom.Left, ApproachFrom.Right })
                AssertHasTheValuesOf(expected, At(expression, "a", side), "3/5", "-7/10", "19/10");
        }

        /// <summary>
        /// <c>|x^p|</c> is <c>|x|^Re(p)</c> up to a bounded factor on either side of 0 and at an infinity, so a product of
        /// powers tends to 0 where the real parts of its exponents sum to more than 0, or to less at an infinity, and a
        /// logarithm beside one changes nothing. Where they do not the limit is not said to be 0.
        /// https://github.com/asc-community/AngouriMath/issues/3137
        /// https://github.com/asc-community/AngouriMath/issues/3141
        /// </summary>
        [Theory]
        [InlineData("x*x^b", "0", ApproachFrom.Right, "0 -1/2 3", "-1 -3/2")]
        [InlineData("x*x^b", "0", ApproachFrom.Left, "0 -1/2 3", "-1 -3/2")]
        [InlineData("x*x^b", "0", ApproachFrom.BothSides, "0 -1/2 3", "-1 -3/2")]
        [InlineData("x*x^b", "0", ApproachFrom.Right, "-1/2+i 2-5i", "-3/2+i")]
        [InlineData("x*x^a*x^(b-a)", "0", ApproachFrom.Right, "-1/2 2", "-3/2")]
        [InlineData("x^b*sqrt(x)", "0", ApproachFrom.Right, "-1/3 2", "-1/2 -2")]
        [InlineData("x^b*sin(x)", "0", ApproachFrom.Right, "-1/2 2", "-3/2")]
        [InlineData("x^b*(x - sin(x))", "0", ApproachFrom.Right, "-5/2 2", "-7/2")]
        [InlineData("x^b*ln(x)", "0", ApproachFrom.Right, "1/10 2", "0 -1")]
        [InlineData("x^b*ln(x)", "0", ApproachFrom.Left, "1/10 2", "0 -1")]
        [InlineData("x^(b+1)*ln(x)^2", "0", ApproachFrom.Right, "-9/10 2", "-1 -2")]
        [InlineData("x^(b+1)/(b+1)*ln(x) - x^(b+1)/(b+1)^2", "0", ApproachFrom.Right, "-9/10 2", "-2")]
        [InlineData("x^b*ln(x)", "+oo", ApproachFrom.BothSides, "-1/10 -2", "0 1")]
        [InlineData("x^b*ln(x)/x", "+oo", ApproachFrom.BothSides, "9/10 -2", "1 2")]
        [InlineData("x^b*ln(x) + x^b", "+oo", ApproachFrom.BothSides, "-1/10 -2", "0 1")]
        [InlineData("(x-1)*(x-1)^b", "1", ApproachFrom.Right, "-1/2 2", "-3/2")]
        [InlineData("x*x^b/(x + b)", "0", ApproachFrom.Right, "-1/2 2", "0 -3/2")]
        public void Issue3137_AProductOfPowersVanishesWhereItsExponentsSumSaysSo(string expression, string destination, ApproachFrom side, string where, string elsewhere)
        {
            var limit = At(expression, destination, side);
            Assert.DoesNotContain(limit.Nodes, node => node is Entity.Limitf);
            foreach (var value in where.Split(' '))
                Assert.Equal(Entity.Number.Integer.Zero, limit.Substitute("b", value.ToEntity()).Substitute("a", 5).Evaled);
            foreach (var value in elsewhere.Split(' '))
                Assert.NotEqual(Entity.Number.Integer.Zero, limit.Substitute("b", value.ToEntity()).Substitute("a", 5).Evaled);
        }

        /// <summary>
        /// An exponential outgrows every power, and powers whose exponents cancel leave the limit to the rest, from the side
        /// where the base is positive. https://github.com/asc-community/AngouriMath/issues/3141
        /// </summary>
        [Theory]
        [InlineData("x^a*ln(x)*e^(-x)", "+oo", "0")]
        [InlineData("x^a*ln(x)*e^(-1/x)", "0", "0")]
        [InlineData("x^a*x^(1-a)", "0", "0")]
        [InlineData("x^a*x^(-a)", "0", "1")]
        [InlineData("x^a*x^(-a)*sin(x)/x", "0", "1")]
        public void Issue3141_WhereTheSymbolDoesNotMatterThereIsNoCondition(string expression, string destination, string expected)
            => Assert.Equal(expected.ToEntity(), At(expression, destination, destination == "0" ? ApproachFrom.Right : ApproachFrom.BothSides).Evaled);

        /// <summary>
        /// A quotient of powers at 0 is still read as a power of an infinity, which has the value where it grows too, and a
        /// term that is 0 under a condition keeps the condition in a sum: 1/x - x^c is -oo for c = -2.
        /// https://github.com/asc-community/AngouriMath/issues/3137
        /// </summary>
        [Theory]
        [InlineData("x^a/x^b", "1", "0")]
        [InlineData("x^a/x^b", "3", "+oo")]
        [InlineData("1/x - x^(2-b)", "1", "+oo")]
        [InlineData("1/x - x^(2-b)", "4", "NaN")]
        [InlineData("x^2/x^b - x^(1-b)*ln(x)", "1/2", "0")]
        public void Issue3137_TheAnswerIsNotNarrowedNorWidened(string expression, string b, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, At(expression, "0", ApproachFrom.Right).Substitute("a", 2).Substitute("b", b.ToEntity()).Evaled);

        /// <summary>An infinite term decides a sum exactly where it outgrows the powers beside it, of either sign.</summary>
        [Theory]
        [InlineData("1/x - x^b", "-1/2", "+oo")]
        [InlineData("1/x - x^b", "2", "+oo")]
        [InlineData("1/x - x^b", "-2", "NaN")]
        [InlineData("1/x + x^b", "-2", "+oo")]
        [InlineData("x^b - 1/x", "-1/2", "-oo")]
        [InlineData("x^a - (1/x - x^b)", "-1/2", "-oo")]
        [InlineData("1/x - x^b - x^a", "-1/2", "+oo")]
        [InlineData("1/x - x^b - x^a", "-3", "NaN")]
        [InlineData("e^(1/x) - x^b", "-3", "+oo")]
        [InlineData("ln(x) + x^b", "1/2", "-oo")]
        [InlineData("ln(x) + x^b", "-1/2", "NaN")]
        public void Issue3137_AnInfinityBesideAPowerItOutgrows(string expression, string b, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, At(expression, "0", ApproachFrom.Right).Substitute("a", "-1/3".ToEntity()).Substitute("b", b.ToEntity()).Evaled);

        /// <summary>A sum of powers beside an infinity has the infinity's sign only where each of its terms has.</summary>
        [Theory]
        [InlineData("x^2*ln(x)^2 + (ln(x)^2*x^a - 3*ln(x)*x^b)", "1", "+oo")]
        [InlineData("x^2*ln(x)^2 + (ln(x)^2*x^a - 3*ln(x)*x^b)", "3", "NaN")]
        [InlineData("x^2*ln(x)^2 + ln(x)*(ln(x)*x^a - x^b)", "3", "NaN")]
        [InlineData("x^2*ln(x)^2 + (ln(x)^2*x^a + 3*ln(x)*x^b)", "3", "+oo")]
        public void Issue3137_ASumOfPowersBesideAnInfinity(string expression, string b, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, At(expression, "+oo", ApproachFrom.BothSides).Substitute("a", "3/2".ToEntity()).Substitute("b", b.ToEntity()).Evaled);

        /// <summary>A power that is a step of the limit keeps its value where it grows, and a base that is 0 where a is.</summary>
        [Theory]
        [InlineData("a*e^(-(x^a))", "+oo", "2", "1", "0")]
        [InlineData("x*(a*x)^b", "0", "3", "-1/2", "0")]
        [InlineData("x*(a*x)^b", "0", "0", "1", "0")]
        [InlineData("x*(a*x)^b", "0", "0", "-1/2", "NaN")]
        public void Issue3137_AStepIsNotNarrowed(string expression, string destination, string a, string b, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, At(expression, destination, destination == "0" ? ApproachFrom.Right : ApproachFrom.BothSides)
                .Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity()).Evaled);

        /// <summary>https://github.com/asc-community/AngouriMath/issues/3066</summary>
        [Fact]
        public void Issue3066_TheReciprocalOfALogarithmsDifferenceQuotientIsThePoint()
            => AssertHasTheValuesOf("a", At("(x - a)/(ln(x) - ln(a))", "a", ApproachFrom.BothSides), "3/5", "19/10");

        /// <summary>https://github.com/asc-community/AngouriMath/issues/3067</summary>
        [Theory]
        [InlineData("ln(x/a)/(x - a)", "1/a")]
        [InlineData("(x/a - 1)/ln(x/a)", "1")]
        public void Issue3067_TheLogarithmOfAQuotientThatIsOneIsZero(string expression, string expected)
            => AssertHasTheValuesOf(expected, At(expression, "a", ApproachFrom.BothSides), "3/5", "-7/10", "19/10");

        /// <summary>
        /// Gamma's derivative is not read at a symbolic point, and the sides of the last are equal for a positive a and
        /// opposite for a negative one: neither has no limit. https://github.com/asc-community/AngouriMath/issues/3067
        /// </summary>
        [Theory]
        [InlineData("(gamma(x) - gamma(a))/(x - a)")]
        [InlineData("sqrt(x - a)/sqrt(x^2 - a^2)")]
        public void Issue3067_ALimitThatIsThereForSomeValuesIsNotNaN(string expression)
            => AssertIsUnevaluated(At(expression, "a", ApproachFrom.BothSides));

        /// <summary>
        /// Each is finite for a real a, or for a positive one: the coefficient of the infinity is 0 there.
        /// https://github.com/asc-community/AngouriMath/issues/3068
        /// </summary>
        [Theory]
        [InlineData("(sqrt(a^2 + x) - abs(a))/x", "0")]
        [InlineData("(sqrt(a^2 + x) - a)/x", "0")]
        [InlineData("x/(ln(e^a + x) - a)", "0")]
        [InlineData("sqrt(a^2*x^2 + x) - abs(a)*x", "+oo")]
        [InlineData("x/((sqrt(a^2) - abs(a))*x^2 + x)", "+oo")]
        public void Issue3068_AnInfinityTimesWhatMayBeZeroIsUndecided(string expression, string destination)
            => AssertIsUnevaluated(At(expression, destination, destination == "0" ? ApproachFrom.Right : ApproachFrom.BothSides));

        /// <summary>Written so that the coefficient cancels for every a, the same limit has its value.</summary>
        [Theory]
        [InlineData("(sqrt(a^2 + x) - sqrt(a^2))/x", "0", "1/(2*abs(a))")]
        [InlineData("sqrt(a^2*x^2 + x) - sqrt(a^2)*x", "+oo", "1/(2*abs(a))")]
        public void Issue3068_ACoefficientThatCancelsForEveryValueIsZero(string expression, string destination, string expected)
            => AssertHasTheValuesOf(expected, At(expression, destination, ApproachFrom.BothSides), "3/5", "-7/10", "19/10");

        /// <summary>A coefficient that is 0 at a single value is not one that cancels.</summary>
        [Fact]
        public void Issue3068_ACoefficientThatDoesNotCancelIsKept()
        {
            var limit = At("(a - 2)*x", "+oo", ApproachFrom.BothSides);
            Assert.DoesNotContain(limit.Nodes, node => node is Entity.Limitf);
            Assert.Equal(Entity.Number.Real.PositiveInfinity, limit.Substitute("a", 3).Evaled);
            Assert.Equal(Entity.Number.Real.NegativeInfinity, limit.Substitute("a", 1).Evaled);
        }

        /// <summary>
        /// Each side is +oo for every real a other than 0, or a^2, and the library reads neither.
        /// https://github.com/asc-community/AngouriMath/issues/3093
        /// </summary>
        [Theory]
        [InlineData("abs(a*x)/x^2", "0")]
        [InlineData("abs(sin(a*x))/x^2", "0")]
        [InlineData("abs(a*x)/sin(x)^2", "0")]
        [InlineData("(abs(a*x)/x)^2", "0")]
        [InlineData("arctan(abs(a*x)/x^2)", "0")]
        [InlineData("abs(x^2 - a^2)/(x - a)^2", "a")]
        public void Issue3093_SidesThatAreNotKnownAreNotADisagreement(string expression, string destination)
            => AssertIsUnevaluated(At(expression, destination, ApproachFrom.BothSides));

        /// <summary>
        /// The sides are 0 for a negative a and 2 a and -2 a for a positive one, and, with two symbols, for a product of
        /// either sign. https://github.com/asc-community/AngouriMath/issues/3093
        /// </summary>
        [Theory]
        [InlineData("(abs(a*x) + a*abs(x))/x")]
        [InlineData("(abs(a*b*x) + a*b*abs(x))/x")]
        public void Issue3093_SidesThatDifferForSomeValuesOnlyAreUndecided(string expression)
            => AssertIsUnevaluated(At(expression, "0", ApproachFrom.BothSides));

        /// <summary>Where the sides differ for every value of the symbol, or no value is there, NaN stands.</summary>
        [Theory]
        [InlineData("sgn(x)*(sin(a*x)/x)", "0")]
        [InlineData("(x - x)/(x - x)", "0")]
        [InlineData("((x - x)/(x - x))^2", "0")]
        [InlineData("1/x", "0")]
        [InlineData("abs(a*x)/x", "0")]
        [InlineData("abs(a*x)/x*b", "0")]
        [InlineData("abs(a*x)/x^3", "0")]
        [InlineData("e^(abs(a*x)/x)", "0")]
        [InlineData("(gamma(a + x) - gamma(a))/x^2", "0")]
        [InlineData("abs(x - a)/(x - a)", "a")]
        [InlineData("sin(1/(x - a))", "a")]
        public void ALimitThatIsNotThereIsNaN(string expression, string destination)
            => Assert.Equal(MathS.NaN, At(expression, destination, ApproachFrom.BothSides).Evaled);
    }
}
