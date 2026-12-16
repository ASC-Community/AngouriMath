//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// An expression with a part that has no value has none itself: x + 0/0 and x + NaN are NaN for every x, and log(0, x)
    /// has no value for any x, since 0 is not a base. The limit read the constant part as finite, or put the point in for
    /// the variable, and answered +oo for x + 0/0 at +oo and 0 for log(0, x) at 2.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2889">#2889</a>
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitWhereThereIsNoValueTest
    {
        [Theory]
        [InlineData("x + 0/0", "+oo", ApproachFrom.BothSides)]
        [InlineData("x + 0^0", "+oo", ApproachFrom.BothSides)]
        [InlineData("x + log(1, pi)", "+oo", ApproachFrom.BothSides)]
        [InlineData("log(0, x)", "2", ApproachFrom.BothSides)]
        [InlineData("log(0, x - 1)", "+oo", ApproachFrom.BothSides)]
        [InlineData("(0/0) / x", "+oo", ApproachFrom.BothSides)]
        [InlineData("x * log(0, 3)", "+oo", ApproachFrom.BothSides)]
        [InlineData("x * log(1, 3)", "0", ApproachFrom.Right)]
        [InlineData("log(1, x)", "+oo", ApproachFrom.BothSides)]
        [InlineData("sin(x) / x + 1/0", "0", ApproachFrom.Left)]
        [InlineData("x * log(0, a)", "-oo", ApproachFrom.BothSides)]
        [InlineData("piecewise(x + 0/0 provided x > 0, x)", "+oo", ApproachFrom.BothSides)]
        [InlineData("piecewise(log(0, x) provided x > 0, x)", "+oo", ApproachFrom.BothSides)]
        [InlineData("x + NaN", "+oo", ApproachFrom.BothSides)]
        [InlineData("x + (+oo - +oo)", "+oo", ApproachFrom.BothSides)]
        public void Issue2889_HasNoLimitWhereItHasNoValue(string expression, string destination, ApproachFrom side)
        {
            var answer = expression.ToEntity().Limit("x", destination.ToEntity(), side);
            Assert.True(answer == MathS.NaN, $"{expression} at {destination} {side} is {answer}");
        }

        /// <summary>Without a side named, as well.</summary>
        [Theory]
        [InlineData("x + 0/0", "+oo")]
        [InlineData("log(0, x)", "2")]
        public void Issue2889_HasNoLimitWithoutASide(string expression, string destination)
        {
            var answer = expression.ToEntity().Limit("x", destination.ToEntity());
            Assert.True(answer == MathS.NaN, $"{expression} at {destination} is {answer}");
        }

        /// <summary>
        /// A part with no value only in a case not taken or in a condition, and ln(0), which evaluates to -oo, keep their
        /// limits.
        /// </summary>
        [Theory]
        [InlineData("piecewise(x + 0/0 provided x < 0, x)", "+oo", "+oo")]
        [InlineData("piecewise(NaN provided x < 3, x)", "+oo", "+oo")]
        [InlineData("piecewise(x provided 0/0 = 0, x^2)", "+oo", "+oo")]
        [InlineData("x + ln(0)", "2", "-oo")]
        [InlineData("x + 2", "+oo", "+oo")]
        [InlineData("log(2, x)", "2", "1")]
        [InlineData("log(x, 0)", "+oo", "-oo")]
        public void Issue2889_KeepsTheLimitWhereThereIsAValue(string expression, string destination, string expected)
        {
            var answer = expression.ToEntity().Limit("x", destination.ToEntity(), ApproachFrom.BothSides);
            Assert.True(answer == expected.ToEntity(), $"{expression} at {destination} is {answer}");
        }
    

        /// <summary>
        /// A base that is 0 once its terms cancel, to a power that is not positive, and a divisor that is, have no value
        /// beside the point, and each was +oo. They are read as the 0 they are, and so as 0^(-1/x) and 1/0 are: there is
        /// no limit. https://github.com/asc-community/AngouriMath/issues/2985
        /// </summary>
        [Theory]
        [InlineData("(x - x)^(-1/x)", "+oo")]
        [InlineData("(x + 1 - 1 - x)^(-1/x)", "+oo")]
        [InlineData("(x - x)^(-1/x) + 1", "+oo")]
        [InlineData("abs(1/x - 1/x)^(-1)", "0")]
        [InlineData("(e^x*e^(-x) - 1)^(-1/x)", "+oo")]
        [InlineData("(x/x - 1)^(-x^2)", "0")]
        public void Issue2985_ABaseThatCancelsToZeroHasNoValue(string expression, string destination)
        {
            var answer = expression.ToEntity().Limit("x", destination.ToEntity());
            Assert.True(answer == MathS.NaN, $"{expression} at {destination} is {answer}");
        }

        /// <summary>
        /// To a positive power the same base is 0, where it was left unevaluated, was NaN, or from a side was 1, the 0^0
        /// it was read as. In a case not taken it does not count.
        /// </summary>
        [Theory]
        [InlineData("((x+1)^2 - x^2 - 2*x - 1)^(x^2)", "0", "0")]
        [InlineData("(2*x - x - x)^((x-1)^2) + 1", "1", "1")]
        [InlineData("(x - x)^(1/x) + 1", "+oo", "1")]
        [InlineData("(x - x)^(-1/x)", "-oo", "0")]
        [InlineData("piecewise((x - x)^(-1) provided x < 0, x)", "+oo", "+oo")]
        public void Issue2985_KeepsTheLimitWhereThereIsAValue(string expression, string destination, string expected)
        {
            var answer = expression.ToEntity().Limit("x", destination.ToEntity(), ApproachFrom.BothSides);
            Assert.True(answer == expected.ToEntity(), $"{expression} at {destination} is {answer}");
        }
    }
}
