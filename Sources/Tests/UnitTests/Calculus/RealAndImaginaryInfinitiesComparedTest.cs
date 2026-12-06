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
    /// A limit whose real and imaginary parts both grow without bound tends to the infinity of the part that grows
    /// faster, and has no direction on either axis where they grow at the same rate. i x + ln(x) at x = 1e20 is
    /// 46.1 + 1e20 i, and its limit is +ooi, not the real part's +oo. Values by mpmath.
    /// https://github.com/asc-community/AngouriMath/issues/2707
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class RealAndImaginaryInfinitiesComparedTest
    {
        private static readonly Complex PositiveImaginaryInfinity = Complex.Create(Integer.Zero, Real.PositiveInfinity);
        private static readonly Complex NegativeImaginaryInfinity = Complex.Create(Integer.Zero, Real.NegativeInfinity);

        // arcsin(x) ln(x) at 1e20 is 72.3 - 2152.7i, arcsin(x) - ln(ln(x)) is -2.26 - 46.7i: arg/pi tends to -1/2.
        [Theory]
        [InlineData("i * x + ln(x)", true)]
        [InlineData("i * x - ln(x)", true)]
        [InlineData("2 * ln(x) + sqrt(-x)", true)]
        [InlineData("(i * ln(x) + 1) * x", true)]
        [InlineData("arcsin(x) * ln(x)", false)]
        [InlineData("arcsin(x) - ln(ln(x))", false)]
        [InlineData("arcsin(exp(x)) + sqrt(x)", false)]
        [InlineData("sqrt(x) - arcsin(exp(x))", true)]
        [InlineData("arcsin(exp(x)) + ln(ln(x))", false)]
        [InlineData("arccos(exp(x)) + ln(x)", true)]
        [InlineData("ln(1 - x) + arcsin(exp(x))", false)]
        public void Issue2707_TheImaginaryPartGrowsFaster(string input, bool positive)
            => Assert.Equal(positive ? PositiveImaginaryInfinity : NegativeImaginaryInfinity,
                MathS.FromString(input).Limit("x", Real.PositiveInfinity));

        // e^x + sqrt(-x) at 100 is 2.7E+43 + 10i, and was left as +oo + +ooi. arcsin(x) / x^x is not settled either
        // way up, and the quotient of the logarithms is: ln(arcsin(x)) / ln(x^x) tends to 0. Nor is arcsin(e^x) / x^2,
        // and |arcsin(e^x)| is x + ln(2) + o(1), so it is read as ln(e^x): arcsin(e^x) - x^2 at 10 is -98.43 - 10.69i.
        [Theory]
        [InlineData("exp(x) + sqrt(-x)", "+oo")]
        [InlineData("x - i * ln(x)", "+oo")]
        [InlineData("sqrt(-x) - x", "-oo")]
        [InlineData("arcsin(x) + x^x", "+oo")]
        [InlineData("arcsin(x) - x^x", "-oo")]
        [InlineData("arcsin(exp(x)) - x^2", "-oo")]
        [InlineData("arcsin(exp(x)) + x^2", "+oo")]
        [InlineData("x^2 - arcsin(exp(x))", "+oo")]
        [InlineData("arcsin(x) + arcosh(-exp(x))", "+oo")]
        [InlineData("arcsin(x) - arcosh(-exp(x))", "-oo")]
        public void Issue2707_TheRealPartGrowsFaster(string input, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", Real.PositiveInfinity));

        // The direction settles off the axes, at pi/4 for i x + x and at -pi/4 for arcsin(x) + ln(x) and for
        // sqrt(arcsin(x) x): -0.247 pi at 1e40. No infinity the library writes points along it.
        [Theory]
        [InlineData("i * x + x")]
        [InlineData("(1 + i) * x")]
        [InlineData("arcsin(x) + ln(x)")]
        [InlineData("arcsin(exp(x)) + x")]
        [InlineData("2 * ln(x) + arccos(x)")]
        [InlineData("sqrt(arcsin(x) * x)")]
        public void Issue2707_IsLeftUnevaluatedOffTheAxes(string input)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", Real.PositiveInfinity));

        // A real infinity beside a bounded imaginary part, and an imaginary one beside a bounded real part, are as
        // they were.
        [Theory]
        [InlineData("x + i", "+oo")]
        [InlineData("i * x + 1", "1 + +oo * i")]
        [InlineData("arcosh(-x)", "+oo")]
        [InlineData("i * x * ln(x)", "+oo * i")]
        public void Issue2707_IsAsItWas(string input, string expected)
            => Assert.Equal(MathS.FromString(expected).Evaled, MathS.FromString(input).Limit("x", Real.PositiveInfinity).Evaled);
    }
}
