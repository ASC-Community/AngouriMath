//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using Xunit;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The limit of arg, re or im of a number is read off the limits of its two parts, and of their ratio where both
    /// grow. -x - i x^2 at +oo tends to -oo - ooi, whose argument has no value, and arg(-x - i x^2)/2 was NaN where the
    /// number points along -i and the limit is -pi/4. Values by mpmath at 1e12, or 1e-12 from the point.
    /// https://github.com/asc-community/AngouriMath/issues/2841
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ArgumentReadOffThePartsTest
    {
        private static void AssertLimit(string expected, string input, string destination, ApproachFrom side)
        {
            var limit = MathS.FromString(input).Limit("x", MathS.FromString(destination), side);
            Assert.IsNotType<Entity.Limitf>(limit);
            var difference = (limit - MathS.FromString(expected)).Evaled;
            Assert.True(difference is Complex number && !number.IsNaN && Complex.Abs(number).EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0,
                $"{input} at {destination}: expected {expected}, got {limit}");
        }

        [Theory]
        [InlineData("arg(-x - i*x^2)/2", "+oo", "-pi/4")]
        [InlineData("arg(-x - i*x^2)", "+oo", "-pi/2")]
        [InlineData("arg(-x - i*x^2) + 1", "+oo", "1 - pi/2")]
        [InlineData("arg(x + i*x^2)/2", "+oo", "pi/4")]
        // The real part grows faster and is negative, and the imaginary part is negative: towards -pi from below.
        [InlineData("arg(-x^2 - i*x)", "+oo", "-pi")]
        [InlineData("arg(-x^2 + i*x)", "+oo", "pi")]
        // Both parts grow at the same rate, so the direction is off the axes: arg(-2 - 2i) = -3/4 pi.
        [InlineData("arg(-2*x^3 - 2*i*x^3)", "+oo", "-3/4 * pi")]
        [InlineData("arg(x^3 + 3*i*x^3)", "+oo", "arctan(3)")]
        // At -oo, -x^3 grows to +oo and -2 i x to +ooi, slower: towards 0 from above.
        [InlineData("arg(-x^3 - 2*i*x)", "-oo", "0")]
        // Divided by a number off the real line: (3 x^2 - i x^2) / (3 i) is -x^2/3 - i x^2, arg -> arctan(3) - pi.
        [InlineData("cos(arg((3*x^2 - i*x^2) / (3*i)))", "+oo", "-1/sqrt(10)")]
        [InlineData("cos(arg(i*x/2 + x^3/2))", "-oo", "-1")]
        public void Issue2841_TheArgumentSettlesInADirection(string input, string destination, string expected)
            => AssertLimit(expected, input, destination, ApproachFrom.BothSides);

        // On the cut the side the imaginary part arrives from decides: pi from above, -pi from below.
        [Theory]
        [InlineData("arg(-x + i)", "+oo", ApproachFrom.BothSides, "pi")]
        [InlineData("arg(-x - i)", "+oo", ApproachFrom.BothSides, "-pi")]
        [InlineData("arg(-1 + i*x)", "0", ApproachFrom.Right, "pi")]
        [InlineData("arg(-1 + i*x)", "0", ApproachFrom.Left, "-pi")]
        [InlineData("arg(x)", "0", ApproachFrom.Left, "pi")]
        [InlineData("arg(x)", "0", ApproachFrom.Right, "0")]
        public void Issue2841_OnTheCutTheSideDecides(string input, string destination, ApproachFrom side, string expected)
            => AssertLimit(expected, input, destination, side);

        // re and im are the limits of the parts: re((3x + i)/x) at 0 is 3, and was 0.
        [Theory]
        [InlineData("re((3*x + i)/x)", "0", "3")]
        [InlineData("re((x + i)/(x - i))", "+oo", "1")]
        [InlineData("im((x + i)^2/x^2)", "+oo", "0")]
        [InlineData("im((x + i)^2/x)", "+oo", "2")]
        public void Issue2841_TheParts(string input, string destination, string expected)
            => AssertLimit(expected, input, destination, ApproachFrom.BothSides);

        // Where the two sides of the cut disagree there is no limit: arg(3 i x^3 - 1/2) at 0 is -pi from the left and pi
        // from the right, and was pi / 2 two-sidedly.
        [Theory]
        [InlineData("arg(3*i*x^3 - 1/2)/2")]
        [InlineData("arg(-1 + i*x)")]
        public void Issue2841_TwoSidesOfTheCutHaveNoLimit(string input)
        {
            var limit = MathS.FromString(input).Limit("x", 0, ApproachFrom.BothSides);
            Assert.True(limit is Entity.Limitf || limit.Evaled == MathS.NaN, $"{input} at 0: got {limit}");
        }
    }
}
