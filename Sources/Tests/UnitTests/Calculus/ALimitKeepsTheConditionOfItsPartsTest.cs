//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// <c>x^a</c> tends to 0 at 0 from the right where the real part of a is positive, and what is read off that 0 holds there
    /// alone: <c>sin(x^a) / x^a</c> tends to 1 for such an a, and to 0 at <c>a = -1</c>. A condition that the limit does not
    /// depend on is not written.
    /// https://github.com/asc-community/AngouriMath/issues/3219
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitKeepsTheConditionOfItsPartsTest
    {
        [Theory]
        [InlineData("limitright(sin(x^a)/x^a, x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(arctan(x^a)/x^a, x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(ln(1 + x^a)/x^a, x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(ln(1 + x^a)/sin(x^a), x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(tan(x^a)/sin(x^a), x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(2 sin(x^a)/(3 x^a), x, 0)", "2/3 provided Re(a) > 0")]
        [InlineData("limitright(sin(2 x^a)/x^a + 1, x, 0)", "3 provided Re(a) > 0")]
        [InlineData("limitright(e^(sin(x^a)/x^a), x, 0)", "e provided Re(a) > 0")]
        [InlineData("limit(sin(abs(x)^a)/abs(x)^a, x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limit(ln(1 + abs(x)^a)/abs(x)^a, x, 0)", "1 provided Re(a) > 0")]
        public void IsGivenUnderIt(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);

        [Theory]
        [InlineData("limitright(sin(x^a)/x^a, x, 0)", "-1", "0")]
        [InlineData("limitright(sin(x^a)/x^a, x, 0)", "2", "1")]
        [InlineData("limitright(ln(1 + x^a)/x^a, x, 0)", "0", "ln(2)")]
        public void AgreesWithTheLimitAtANumber(string input, string number, string expected)
        {
            var before = input.ToEntity().Substitute("a", number).InnerSimplified.Evaled;
            Assert.Equal(expected.ToEntity().Evaled, before);
            var after = input.ToEntity().InnerSimplified.Substitute("a", number).Evaled;
            Assert.True(after.IsNaN || after == before, $"{after} at {number}, where the limit is {before}");
        }

        // Its parts were read under Re(a) > 0 and -Re(a) > 0, so that the answer said nothing for any a.
        // https://github.com/asc-community/AngouriMath/issues/3146
        [Theory]
        [InlineData("limitright(1/x + 1/x^a, x, 0)", "-1/2", "+oo")]
        [InlineData("limitright(1/x + 1/x^a, x, 0)", "0", "+oo")]
        [InlineData("limitright(1/x + 1/x^a, x, 0)", "-1", "+oo")]
        [InlineData("limitright(1/x + 1/x^a, x, 0)", "2", "+oo")]
        [InlineData("limitright(1/x - 1/x^a, x, 0)", "1/2", "+oo")]
        [InlineData("limitright(1/x - 1/x^a, x, 0)", "2", "-oo")]
        [InlineData("limitright(1/x - 1/x^a, x, 0)", "1", "0")]
        [InlineData("limitright((x + x^a)/(x * x^a), x, 0)", "-1/2", "+oo")]
        public void IsLeftWhereNoNumberMeetsTheConditions(string input, string number, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, input.ToEntity().InnerSimplified.Substitute("a", number).InnerSimplified.Evaled);

        [Theory]
        [InlineData("limit(sin(a x)/(a x), x, 0)", "1")]
        [InlineData("limit(sin(a x)/x, x, 0)", "a")]
        [InlineData("limitright(sin(x^2)/x^2, x, 0)", "1")]
        [InlineData("limitright((e^(x^a) - 1)/x^a, x, 0)", "1 provided Re(a) > 0")]
        [InlineData("limitright(ln(x) * x^a, x, 0)", "0 provided Re(a) > 0")]
        [InlineData("limitright((x^a * x^2)^(e^(-x)), x, 0)", "0 provided 2 + Re(a) > 0")]
        [InlineData("limit(ln(1 + a/x) * x, x, +oo)", "a")]
        [InlineData("limit((1 + a/x)^x, x, +oo)", "e^a")]
        public void IsAsItWas(string input, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified.Evaled, input.ToEntity().InnerSimplified.Evaled);
    }
}
