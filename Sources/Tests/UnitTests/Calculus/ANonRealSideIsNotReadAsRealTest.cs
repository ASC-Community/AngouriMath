//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A power of a base that is negative on the side approached, to an exponent that is not whole there, is not
    /// real on that side, and its limit is not read as though it were. x^(x - 1) at 0 from the left was +oo, where
    /// its principal value tends to -oo + i pi (-1.0E+20 + 3.1415927i at x = -1e-20, by mpmath). Moved out to +oo
    /// it is (-1/x)^(-1/x - 1), and Gruntz's algorithm found its leading term e^(-(i pi - x) - x) / w and took the
    /// exponential for positive, which it is only for a real exponent: e^(-i pi) is -1. Its limit is -oo, the
    /// infinity in the direction its argument settles in (#2697).
    /// <para/>
    /// Two-sided, the comparison of the sides took a side that was NaN to agree with the other, so the same powers
    /// of a base negative on the right of 0 were the left side's +oo.
    /// https://github.com/asc-community/AngouriMath/issues/2693
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ANonRealSideIsNotReadAsRealTest
    {
        // Not +oo: the infinity in the direction the argument settles in, which for these is the real axis.
        // https://github.com/asc-community/AngouriMath/issues/2697
        [Theory]
        [InlineData("x^(x - 1)", "-oo")]
        [InlineData("(e^x - 1)^(x - 1)", "-oo")]
        [InlineData("x^(x - 2)", "+oo")]
        [InlineData("x^(2x - 1)", "-oo")]
        [InlineData("tan(x)^(x - 1)", "-oo")]
        public void Issue2693_IsNotReadAsRealFromTheLeft(string input, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", 0, ApproachFrom.Left));

        // The same powers from the right, where the base is positive and the power real, are +oo as before.
        [Theory]
        [InlineData("x^(x - 1)")]
        [InlineData("(e^x - 1)^(x - 1)")]
        [InlineData("x^(x - 2)")]
        public void Issue2693_IsPositiveInfinityFromTheRight(string input)
            => Assert.Equal(Entity.Number.Real.PositiveInfinity, MathS.FromString(input).Limit("x", 0, ApproachFrom.Right));

        // Two-sided, a side that came back NaN was taken to agree with the other: the numerical comparison of the
        // sides passes over a point where either is NaN. (x^2 - x)^(x - 1) at 0 is +oo from the left and not real
        // from the right, where the base is negative, and it was +oo; it is NaN, as (-x)^x at 0 is.
        [Theory]
        [InlineData("(x^2 - x)^(x - 1)")]
        [InlineData("(x^2 - x)^(2x - 1)")]
        [InlineData("(x^2 - x)^(x - 2) / x")]
        public void Issue2693_ASideThatIsNaNDoesNotAgreeWithTheOther(string input)
            => Assert.Equal(MathS.NaN, MathS.FromString(input).Limit("x", 0, ApproachFrom.BothSides));

        // A power whose principal value tends to 1 from the left still is 1 there: 1.0 - 3.1415927E-20i at
        // x = -1e-20 for x^x, by mpmath. x^(x - 1) * x is the same function, and Gruntz's algorithm answers it.
        [Theory]
        [InlineData("x^x")]
        [InlineData("sin(x)^x")]
        [InlineData("x^(-x)")]
        [InlineData("x^(x - 1) * x")]
        public void Issue2693_AnIndeterminatePowerIsStillReadFromTheLeft(string input)
            => Assert.Equal(Entity.Number.Integer.One, MathS.FromString(input).Limit("x", 0, ApproachFrom.Left));

        // x^x at -oo is (-x)^(-x) at +oo, and written as the exponential e^(-x ln(-x)) its logarithm was read as the
        // exponent, whose imaginary part -pi x leaves (-pi, pi]: x - (x^x)^(1/x) there was 0, where it is about 2 x
        // (-2000001.4 - 2.2i at x = -1000000.7, by mpmath), arsinh(ln(x)) - (x^x)^(1/x) was +oo, where it tends to -oo
        // (-999997.35 - 1.98i), and (x^x)^(1/x) / x was 1, where it is -1.0 - 2.2e-6i. The logarithm is read as the real
        // part and a bounded phase, and a limit that depends on the phase, as ln(x^x) - x ln(-x), whose value is i times
        // the phase, is left unevaluated. https://github.com/asc-community/AngouriMath/issues/2895
        [Theory]
        [InlineData("x - (x^x)^(1/x)", "-oo")]
        [InlineData("arsinh(ln(x)) - (x^x)^(1/x)", "-oo")]
        [InlineData("(x^x)^(1/x) / x", "-1")]
        [InlineData("ln(x^x) / x - ln(x)", "-i * pi")]
        [InlineData("(x^x)^(2/3)", "0")]
        public void Issue2895_ALogarithmOfAPowerKeepsItsPhase(string input, string expected)
            => Assert.Equal(MathS.FromString(expected).Evaled, MathS.FromString(input).Limit("x", Entity.Number.Real.NegativeInfinity, ApproachFrom.BothSides).Evaled);

        // And e^(-x ln(ln(x))) - x there, whose exponent has the imaginary part about pi x / ln(-x): it grows without a
        // direction (2.6e+880 - 8.5e+879i at x = -1000.3, 1.2e+107677 - 7.6e+107678i at x = -100000.7, by mpmath), and
        // was +oo.
        [Theory]
        [InlineData("ln(x^x) - x ln(-x)")]
        [InlineData("e^(-x ln(ln(x))) - x")]
        public void Issue2895_ALimitThatDependsOnThePhaseIsNotAnswered(string input)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", Entity.Number.Real.NegativeInfinity, ApproachFrom.BothSides));
    }
}
