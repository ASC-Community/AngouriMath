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
    /// 0^g is 0 where Re(g) &gt; 0 and has no value where Re(g) &lt; 0, so near a point it is 0 or nothing, by the sign of
    /// the exponent there. Simplifying 0^(-x) gives 0 provided Re(x) &lt; 0, and the limit dropped the condition and
    /// answered 0 at +oo, where the expression has no value for any x &gt; 0; 0^(-1/x) at +oo was read as 0^0 and
    /// answered 1. <a href="https://github.com/asc-community/AngouriMath/issues/2859">#2859</a>
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class APowerOfZeroIsZeroOrNothingTest
    {
        private static Entity LimitOf(string expression, string destination, ApproachFrom side)
            => expression.ToEntity().Limit("x", destination.ToEntity(), side);

        /// <summary>No value throughout the way in, so no limit: NaN, and never the value of the dropped form.</summary>
        [Theory]
        [InlineData("0^(-x)", "+oo", ApproachFrom.BothSides)]
        [InlineData("0^(-x) + 1", "+oo", ApproachFrom.BothSides)]
        [InlineData("x * 0^(-x)", "+oo", ApproachFrom.BothSides)]
        [InlineData("0^(-x^2)", "+oo", ApproachFrom.BothSides)]
        [InlineData("0^x", "-oo", ApproachFrom.BothSides)]
        [InlineData("0^(-1/x)", "+oo", ApproachFrom.BothSides)]
        [InlineData("x * 0^(-1/x)", "+oo", ApproachFrom.BothSides)]
        [InlineData("0^(1/x)", "-oo", ApproachFrom.BothSides)]
        [InlineData("0^(-1/x)", "0", ApproachFrom.Right)]
        [InlineData("0^x", "0", ApproachFrom.Left)]
        [InlineData("0^(-x^2)", "0", ApproachFrom.BothSides)]
        public void Issue2859_HasNoLimitWhereItHasNoValue(string expression, string destination, ApproachFrom side)
        {
            var answer = LimitOf(expression, destination, side);
            Assert.True(answer == MathS.NaN, $"{expression} at {destination} {side} is {answer}");
        }

        /// <summary>A positive exponent is 0 to it, as before.</summary>
        [Theory]
        [InlineData("0^x", "+oo", ApproachFrom.BothSides)]
        [InlineData("0^(-x)", "-oo", ApproachFrom.BothSides)]
        [InlineData("0^(1/x) + 1", "+oo", ApproachFrom.BothSides)]
        [InlineData("0^x", "0", ApproachFrom.Right)]
        [InlineData("0^(x^2)", "0", ApproachFrom.BothSides)]
        [InlineData("0^(sqrt(x))", "+oo", ApproachFrom.BothSides)]
        public void Issue2859_IsZeroToAPositivePower(string expression, string destination, ApproachFrom side)
        {
            var answer = LimitOf(expression, destination, side);
            var expected = expression.EndsWith("+ 1") ? Entity.Number.Integer.One : Entity.Number.Integer.Zero;
            Assert.True(answer == expected, $"{expression} at {destination} {side} is {answer}");
        }

        /// <summary>
        /// 0 from one side and no value on the other: whether that is a two-sided limit is a convention about limits
        /// over a domain, and the limit is left unevaluated rather than answered 0 or NaN.
        /// </summary>
        [Theory]
        [InlineData("0^x", "0")]
        [InlineData("0^(1/x)", "0")]
        [InlineData("0^(x - 1)", "1")]
        public void Issue2859_IsUndecidedWhereOneSideHasNoValue(string expression, string destination)
        {
            var answer = LimitOf(expression, destination, ApproachFrom.BothSides);
            Assert.True(answer.Nodes.Any(node => node is Entity.Limitf), $"{expression} at {destination} is {answer}");
        }
    }
}
