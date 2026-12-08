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
        // the cut the argument comes from, which is not read: (-x)^(x - 1) at x = 1e-20 is -1.0E+20 - 3.1i, below
        // the cut, and its root tends to -ooi, where the root of -oo is +ooi.
        [Theory]
        [InlineData("sqrt((-x)^(x - 1))", ApproachFrom.Right)]
        [InlineData("sqrt(x^(x - 1))", ApproachFrom.Left)]
        public void Issue2697_IsLeftUnevaluatedOnTheCut(string input, ApproachFrom side)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", 0, side));

        // The logarithm of an infinity in any direction is +oo. ln(sqrt(x) / x) at 0 from the left was ln(-ooi).
        [Theory]
        [InlineData("ln(1 / sqrt(x))", "+oo")]
        [InlineData("ln(sqrt(x) / x)", "+oo")]
        [InlineData("ln(x^(x - 1/2))", "+oo")]
        [InlineData("log(1/2, 1 / sqrt(x))", "-oo")]
        public void Issue2697_TheLogarithmOfADirectedInfinity(string input, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", 0, ApproachFrom.Left));

        // Two sides tending to one infinity, one of them as a power of a negative base to an exponent that moves,
        // are not compared: x^(x - 1) / x is +oo from each side, and NaN two-sided.
        [Theory]
        [InlineData("x^(x - 1) / x")]
        [InlineData("ln(x^(x - 1))")]
        public void Issue2697_ASideThatIsNotRealIsNotComparedOnAnInfinity(string input)
            => Assert.Equal(MathS.NaN, MathS.FromString(input).Limit("x", 0, ApproachFrom.BothSides));

        // l'Hopital's rule is a theorem about real functions: x / (x + x^2 e^(i/x^2)) at 0 from the right tends to 1
        // (1.0 - 7.8E-9i at x = 1e-8, by mpmath), while the quotient of the derivatives tends to 0.
        [Theory]
        [InlineData("x / (x + x^2 * e^(i / x^2))")]
        [InlineData("sin(x) / (x + x^2 * e^(i / x^2))")]
        public void Issue2697_LHopitalsRuleIsNotAppliedToAComplexDenominator(string input)
            => Assert.NotEqual(Entity.Number.Integer.Zero, MathS.FromString(input).Limit("x", 0, ApproachFrom.Right));

        // A finite limit on a side that is not real, and a two-sided limit with such a side, are as they were, but for
        // (-x)^x at 0, whose sides agree on 1. https://github.com/asc-community/AngouriMath/issues/2804
        [Theory]
        [InlineData("x^x", "0", ApproachFrom.Left, "1")]
        [InlineData("sin(x)^x", "0", ApproachFrom.Left, "1")]
        [InlineData("ln(-x) - ln(x)", "+oo", ApproachFrom.BothSides, "i pi")]
        [InlineData("(x - 5)^x / x^x", "-oo", ApproachFrom.BothSides, "e^(-5)")]
        [InlineData("x^(x - 1)", "0", ApproachFrom.BothSides, "NaN")]
        [InlineData("x^(x - 2)", "0", ApproachFrom.BothSides, "NaN")]
        [InlineData("(-x)^x", "0", ApproachFrom.BothSides, "1")]
        [InlineData("ln(x)", "0", ApproachFrom.Left, "-oo")]
        [InlineData("ln(x)", "0", ApproachFrom.BothSides, "-oo")]
        public void Issue2697_IsAsItWas(string input, string destination, ApproachFrom side, string expected)
            => Assert.Equal(MathS.FromString(expected), MathS.FromString(input).Limit("x", destination, side));
    }
}
