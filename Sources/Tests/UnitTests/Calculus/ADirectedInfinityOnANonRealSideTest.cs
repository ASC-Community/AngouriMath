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
    /// A limit on a side where the expression is not real, whose modulus grows without bound while its argument
    /// settles, is the infinity in that direction, as ln(x) at 0 from the left already is -oo: x^(x - 1) at
    /// x = -1e-20 is -1.0E+20 + 3.1i, and its limit there is -oo. Where the argument keeps turning, as pi/x does
    /// for x^(1/x) at 0 from the left, there is no direction, and the limit is left unevaluated. Values by mpmath.
    /// https://github.com/asc-community/AngouriMath/issues/2697
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ADirectedInfinityOnANonRealSideTest
    {
        private static readonly Complex PositiveImaginaryInfinity = Complex.Create(Integer.Zero, Real.PositiveInfinity);
        private static readonly Complex NegativeImaginaryInfinity = Complex.Create(Integer.Zero, Real.NegativeInfinity);

        // The argument settles at pi, or at 0 from below: sin(x)^(x - 2) at x = -1e-20 is 1.0E+40 - 3.1E+20i.
        [Theory]
        [InlineData("x^(x - 1)", "-oo")]
        [InlineData("(e^x - 1)^(x - 1)", "-oo")]
        [InlineData("x^(x - 2)", "+oo")]
        [InlineData("sin(x)^(x - 2)", "+oo")]
        [InlineData("sin(x)^(x - 1)", "-oo")]
        public void Issue2697_TendsToARealDirection(string input, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", 0, ApproachFrom.Left));

        // The argument settles at -pi/2 or pi/2: x^(x - 1/2) at x = -1e-20 is -3.1E-10 - 1.0E+10i, and
        // x^(x - 3/2) is 3.1E+10 + 1.0E+30i. The same directions as sqrt(x) / x at 0 from the left.
        [Fact]
        public void Issue2697_TendsToAnImaginaryDirection()
        {
            Assert.Equal(NegativeImaginaryInfinity, MathS.FromString("x^(x - 1/2)").Limit("x", 0, ApproachFrom.Left));
            Assert.Equal(PositiveImaginaryInfinity, MathS.FromString("x^(x - 3/2)").Limit("x", 0, ApproachFrom.Left));
        }

        // x^(1/x) was +oo: its argument pi/x keeps turning, and the modulus of x^(1/x) and x^(2/x) grows
        // without a direction. x^(x - 1/3) settles at -pi/3, which no infinity the library writes points along.
        [Theory]
        [InlineData("x^(1/x)")]
        [InlineData("x^(2/x)")]
        [InlineData("x^(x - 1/3)")]
        public void Issue2697_IsLeftUnevaluatedWithoutADirectionOnAnAxis(string input)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", 0, ApproachFrom.Left));

        // A root or a logarithm of an argument tending to -oo off the real line takes its value from the side of
        // the cut the argument comes from: (-x)^(x - 1) at x = 1e-20 is -1.0E+20 - 3.1i, below the cut, and its root
        // tends to -ooi, where the root of -oo is +ooi. Where the side is not read, the limit is left unevaluated.
        [Theory]
        [InlineData("sqrt(x^(x - 1))", ApproachFrom.Left)]
        public void Issue2697_IsLeftUnevaluatedOnTheCut(string input, ApproachFrom side)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", 0, side));

        // The power is e^((x - 1) ln(-x)), whose exponent's imaginary part pi (x - 1) wraps to -pi (1 - x): the root
        // is read from its modulus and that phase, tending to -pi/2 (1.6e-10 - 1.0e+10i at x = 1e-20, by mpmath), and
        // the power to 3/2 to -3 pi/2, which is pi/2 (-4.7e+10 + 1.0e+30i). https://github.com/asc-community/AngouriMath/issues/2895
        [Fact]
        public void Issue2895_ARootOnTheCutIsReadFromThePhase()
        {
            Assert.Equal(NegativeImaginaryInfinity, MathS.FromString("sqrt((-x)^(x - 1))").Limit("x", 0, ApproachFrom.Right));
            Assert.Equal(PositiveImaginaryInfinity, MathS.FromString("((-x)^(x - 1))^(3/2)").Limit("x", 0, ApproachFrom.Right));
        }

        // The logarithm of an infinity in any direction is +oo. ln(sqrt(x) / x) at 0 from the left was ln(-ooi).
        [Theory]
        [InlineData("ln(1 / sqrt(x))", "+oo")]
        [InlineData("ln(sqrt(x) / x)", "+oo")]
        [InlineData("ln(x^(x - 1/2))", "+oo")]
        [InlineData("log(1/2, 1 / sqrt(x))", "-oo")]
        public void Issue2697_TheLogarithmOfADirectedInfinity(string input, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", 0, ApproachFrom.Left));

        // Two sides tending to one infinity, one of them as a power of a negative base to an exponent that moves,
        // are not compared: x^(x - 1) / x is +oo from each side, and the two-sided limit is left unevaluated, as one
        // agreed on a finite value off the real line is. It was NaN, which says there is no limit.
        // https://github.com/asc-community/AngouriMath/issues/2807
        [Theory]
        [InlineData("x^(x - 1) / x")]
        [InlineData("ln(x^(x - 1))")]
        [InlineData("x^(x - 2)")]
        public void Issue2697_ASideThatIsNotRealIsNotComparedOnAnInfinity(string input)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", 0, ApproachFrom.BothSides));

        // arctan(u) tends to pi/4 - ooi as u tends to -i from below the real axis, and its sine and cosine grow along
        // e^(-i pi/4) and e^(i pi/4): sin(arctan(-i + x^2)) is 5.0E+4 - 5.0E+4i at x = 1e-5, by mpmath. Read at the
        // destination, arctan(-i) is -ooi without its real part, and they were -ooi and +oo. No infinity the library
        // writes points along those directions, so the limits are left unevaluated.
        // https://github.com/asc-community/AngouriMath/issues/2807
        [Theory]
        [InlineData("sin(arctan(-i + x^2))", ApproachFrom.BothSides)]
        [InlineData("sin(arctan(x - i))", ApproachFrom.Right)]
        [InlineData("cos(arctan(-i + x^2))", ApproachFrom.BothSides)]
        [InlineData("sin(arctan(-i + (1 + i) x^2))", ApproachFrom.Right)]
        [InlineData("cos(arctan(i + i x))", ApproachFrom.Right)]
        [InlineData("sinh(artanh(-1 + i x^2))", ApproachFrom.Right)]
        public void Issue2807_AnInfinityOffTheAxesIsLeftUnevaluated(string input, ApproachFrom side)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", 0, side));

        // The directions that are on an axis are kept, as is one whose phase settles on it slowly: ln(x) + 5i at 0 from
        // the right is -13.8 + 5i at x = 1e-6 and -69 + 5i at 1e-30, and arcsin(ln(ln(x))) keeps a bounded real part
        // while its imaginary part grows as ln(ln(ln(1/x))).
        // The expected value is a real part, to 30 digits, and the sign of an imaginary part that is an infinity, 0 where
        // there is none.
        [Theory]
        [InlineData("sin(i / x)", ApproachFrom.Right, "0", 1)]
        [InlineData("arcsin(ln(ln(x)))", ApproachFrom.Right, "pi/2", 1)]
        [InlineData("ln(x) + 5i", ApproachFrom.Right, "-oo", 0)]
        [InlineData("arctan(-i + x^2)", ApproachFrom.BothSides, "0", -1)]
        // A phase that settles on the axis at the rate of a logarithm: ln(ln(x)) is ln(-ln(x)) + pi i at 0 from the right.
        [InlineData("(1/x) * ln(ln(x))", ApproachFrom.Right, "+oo", 0)]
        [InlineData("(1/x^2) / ln(ln(x))", ApproachFrom.Left, "+oo", 0)]
        [InlineData("ln(abs(x)) * ln(ln(x))", ApproachFrom.Left, "-oo", 0)]
        [InlineData("(1/sqrt(x)) * ln(ln(x))", ApproachFrom.Left, "0", -1)]
        public void Issue2807_AnInfinityOnAnAxisStands(string input, ApproachFrom side, string realPart, int imaginaryInfinity)
        {
            var real = (Real)MathS.FromString(realPart).Evaled;
            var actual = Assert.IsAssignableFrom<Complex>(MathS.FromString(input).Limit("x", 0, side).Evaled);
            if (imaginaryInfinity is 0)
                Assert.True(actual.ImaginaryPart.IsZero, $"{actual}");
            else
                Assert.Equal(imaginaryInfinity > 0 ? Real.PositiveInfinity : Real.NegativeInfinity, actual.ImaginaryPart);
            if (real.IsFinite)
                Assert.True(actual.RealPart.EDecimal.Subtract(real.EDecimal).Abs()
                    .CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0, $"{actual}");
            else
                Assert.Equal(real, actual.RealPart);
        }

        // At +oo: the angle of ln(x) (1 + i ln(ln(x))) to the imaginary axis is arctan(1 / ln(ln(x))), which settles. And a
        // reading at a large point that the evaluation refuses is not a crash: gamma(floor(x)) there is the factorial of
        // an integer past an int32.
        [Theory]
        [InlineData("ln(x) * (1 + i * ln(ln(x)))", "0", 1)]
        [InlineData("ln(-ln(x)) * x", "+oo", 0)]
        [InlineData("arctan(gamma(floor(x)))", "pi/2", 0)]
        public void Issue2807_AtInfinityAnAxisLimitStands(string input, string realPart, int imaginaryInfinity)
        {
            var real = (Real)MathS.FromString(realPart).Evaled;
            var actual = Assert.IsAssignableFrom<Complex>(MathS.FromString(input).Limit("x", Real.PositiveInfinity).Evaled);
            if (imaginaryInfinity is 0)
                Assert.True(actual.ImaginaryPart.IsZero, $"{actual}");
            else
                Assert.Equal(imaginaryInfinity > 0 ? Real.PositiveInfinity : Real.NegativeInfinity, actual.ImaginaryPart);
            if (real.IsFinite)
                Assert.True(actual.RealPart.EDecimal.Subtract(real.EDecimal).Abs()
                    .CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0, $"{actual}");
            else
                Assert.Equal(real, actual.RealPart);
        }

        // Sides that agree on an infinity off the real line, or stop at one or at a pole, are not a limit that does not
        // exist: sinh(ln(-x^2)) is +oo from each side, sqrt(1 / (-x^2)) is +ooi, sqrt(1 / ((1 + i) x^2)) stops at
        // sqrt(+oo - +ooi) and grows along e^(-i pi/8), and cos(cot(i x)) and cos(tan(pi/2 + i x)) are cosh(coth(x)), +oo
        // from each side. Each was NaN.
        // https://github.com/asc-community/AngouriMath/issues/2807
        [Theory]
        [InlineData("sinh(ln(-x^2))")]
        [InlineData("sqrt(1 / (-x^2))")]
        [InlineData("sqrt(1 / ((1 + i) x^2))")]
        [InlineData("sqrt(arctan(i - i x^2))")]
        [InlineData("cos(cot(i x))")]
        [InlineData("cos(tan(pi/2 + i x))")]
        public void Issue2807_SidesAgreeingOnAnInfinityOffTheRealLineAreNotNaN(string input)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", 0, ApproachFrom.BothSides));

        // l'Hopital's rule is a theorem about real functions: x / (x + x^2 e^(i/x^2)) at 0 from the right tends to 1
        // (1.0 - 7.8E-9i at x = 1e-8, by mpmath), while the quotient of the derivatives tends to 0.
        [Theory]
        [InlineData("x / (x + x^2 * e^(i / x^2))")]
        [InlineData("sin(x) / (x + x^2 * e^(i / x^2))")]
        public void Issue2697_LHopitalsRuleIsNotAppliedToAComplexDenominator(string input)
            => Assert.NotEqual(Entity.Number.Integer.Zero, MathS.FromString(input).Limit("x", 0, ApproachFrom.Right));

        // A finite limit on a side that is not real, and a two-sided limit with such a side, are as they were.
        [Theory]
        [InlineData("x^x", "0", ApproachFrom.Left, "1")]
        [InlineData("sin(x)^x", "0", ApproachFrom.Left, "1")]
        [InlineData("ln(-x) - ln(x)", "+oo", ApproachFrom.BothSides, "i pi")]
        [InlineData("(x - 5)^x / x^x", "-oo", ApproachFrom.BothSides, "e^(-5)")]
        [InlineData("x^(x - 1)", "0", ApproachFrom.BothSides, "NaN")]
        [InlineData("ln(x)", "0", ApproachFrom.Left, "-oo")]
        [InlineData("ln(x)", "0", ApproachFrom.BothSides, "-oo")]
        public void Issue2697_IsAsItWas(string input, string destination, ApproachFrom side, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", destination, side));
    }
}
