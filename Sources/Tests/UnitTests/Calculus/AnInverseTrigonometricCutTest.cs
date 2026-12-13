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
    /// A limit reaching the cut of an inverse trigonometric function takes the side the argument arrives from, and
    /// along the real line the side the function's own value takes there. This library reads arcsin and arccos
    /// counter-clockwise continuous, as mpmath does, past 1 from below and below -1 from above: arcsin(2) =
    /// pi/2 - 1.317i, arcsin(-2) = -pi/2 + 1.317i, arccos(-2) = pi - 1.317i. Values by mpmath, 10^-30 off the cut.
    /// https://github.com/asc-community/AngouriMath/issues/2709
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnInverseTrigonometricCutTest
    {
        private const double ArcoshOfTwo = 1.3169578969248167;
        private const double ArtanhOfOneHalf = 0.5493061443340548;
        private const double HalfPi = 1.5707963267948966;

        private static void AssertNear(double re, double im, Entity limit)
        {
            Assert.IsNotType<Entity.Limitf>(limit);
            var value = Assert.IsAssignableFrom<Complex>(limit.Evaled);
            Assert.Equal(re, value.RealPart.AsDouble(), 10);
            Assert.Equal(im, value.ImaginaryPart.AsDouble(), 10);
        }

        // Approached from the side the value is not taken from: arcsin(2 + i/x) at x = 1e30 is pi/2 + 1.317i.
        [Theory]
        [InlineData("arcsin(2 + i/x)", HalfPi, ArcoshOfTwo)]
        [InlineData("arccos(2 + i/x)", 0, -ArcoshOfTwo)]
        [InlineData("arcsin(-2 - i/x)", -HalfPi, -ArcoshOfTwo)]
        [InlineData("arccos(-2 - i/x)", 2 * HalfPi, ArcoshOfTwo)]
        [InlineData("arcsec(1/2 - i/x)", 0, -ArcoshOfTwo)]
        [InlineData("arcsec(-1/2 + i/x)", 2 * HalfPi, ArcoshOfTwo)]
        [InlineData("arccosec(1/2 - i/x)", HalfPi, ArcoshOfTwo)]
        [InlineData("arccosec(-1/2 + i/x)", -HalfPi, -ArcoshOfTwo)]
        [InlineData("arccotan(i/2 + 1/x)", HalfPi, -ArtanhOfOneHalf)]
        [InlineData("arccotan(-i/2 - 1/x)", -HalfPi, ArtanhOfOneHalf)]
        public void Issue2709_TakesTheSideApproachedFrom(string input, double re, double im)
            => AssertNear(re, im, MathS.FromString(input).Limit("x", Real.PositiveInfinity));

        // From the side the value is taken from, and along the cut itself, the value there is the limit.
        [Theory]
        [InlineData("arcsin(2 - i/x)", HalfPi, -ArcoshOfTwo)]
        [InlineData("arcsin(-2 + i/x)", -HalfPi, ArcoshOfTwo)]
        [InlineData("arccos(-2 + i/x)", 2 * HalfPi, -ArcoshOfTwo)]
        [InlineData("arcsec(1/2 + i/x)", 0, ArcoshOfTwo)]
        [InlineData("arcsec(-1/2 - i/x)", 2 * HalfPi, -ArcoshOfTwo)]
        [InlineData("arccosec(-1/2 - i/x)", -HalfPi, ArcoshOfTwo)]
        [InlineData("arccotan(i/2 - 1/x)", -HalfPi, -ArtanhOfOneHalf)]
        [InlineData("arccotan(i/2 + i/x)", -HalfPi, -ArtanhOfOneHalf)]
        public void Issue2709_TakesTheValueFromItsSide(string input, double re, double im)
            => AssertNear(re, im, MathS.FromString(input).Limit("x", Real.PositiveInfinity));

        // arcsin(-2 + i x) at 0 from the left comes from below, to -pi/2 - 1.317i, where arcsin(-2) = -pi/2 + 1.317i.
        [Fact]
        public void Issue2709_TakesTheSideApproachedFromAtAFinitePoint()
        {
            AssertNear(2 * HalfPi, -ArcoshOfTwo, MathS.FromString("arccos(-2 + i x)").Limit("x", 0, ApproachFrom.Right));
            AssertNear(-HalfPi, -ArcoshOfTwo, MathS.FromString("arcsin(-2 + i x)").Limit("x", 0, ApproachFrom.Left));
            AssertNear(-HalfPi, ArcoshOfTwo, MathS.FromString("arcsin(-2 + i x)").Limit("x", 0, ApproachFrom.Right));
            AssertNear(HalfPi, ArcoshOfTwo, MathS.FromString("arcsin(2 + i x)").Limit("x", 0, ApproachFrom.Right));
            AssertNear(HalfPi, -ArcoshOfTwo, MathS.FromString("arcsin(2 + i x)").Limit("x", 0, ApproachFrom.Left));
        }

        // Growing without bound on the other side of the cut, the imaginary part grows with the other sign:
        // arcsin(1e30 + i) is pi/2 + 69.77i, where arcsin(1e30) = pi/2 - 69.77i, and arcsin(-1e30 - i) is
        // -pi/2 - 69.77i, where arcsin(-1e30) = -pi/2 + 69.77i.
        [Theory]
        [InlineData("arcsin(x + i)", HalfPi, double.PositiveInfinity)]
        [InlineData("arcsin(-x + i/x)", -HalfPi, double.PositiveInfinity)]
        [InlineData("arccos(x + i/x)", 0, double.NegativeInfinity)]
        [InlineData("arccos(-x + i)", 2 * HalfPi, double.NegativeInfinity)]
        [InlineData("arcsin(x - i)", HalfPi, double.NegativeInfinity)]
        [InlineData("arcsin(-x - i)", -HalfPi, double.NegativeInfinity)]
        [InlineData("arccos(-x - i)", 2 * HalfPi, double.PositiveInfinity)]
        public void Issue2709_GrowsOnTheSideApproachedFrom(string input, double re, double im)
        {
            var value = Assert.IsAssignableFrom<Complex>(MathS.FromString(input).Limit("x", Real.PositiveInfinity).Evaled);
            Assert.Equal(re, value.RealPart.AsDouble(), 10);
            Assert.Equal(im, value.ImaginaryPart.AsDouble());
        }

        // A logarithm of a negative argument tends to +oo + i pi, above the cut: arcsin(ln(1 + x)) at x = -1e1000 is
        // 1.569 + 8.435i and arccos of it 0.001 - 8.435i, by mpmath.
        [Theory]
        [InlineData("arcsin(ln(1 + x))", "-oo", ApproachFrom.BothSides, HalfPi, double.PositiveInfinity)]
        [InlineData("arccos(ln(1 + x))", "-oo", ApproachFrom.BothSides, 0, double.NegativeInfinity)]
        [InlineData("arcsin(-ln(1 + x))", "-oo", ApproachFrom.BothSides, -HalfPi, double.NegativeInfinity)]
        [InlineData("arcsin(ln(ln(x)))", "0", ApproachFrom.Right, HalfPi, double.PositiveInfinity)]
        [InlineData("arcsin(arcsin(ln(1 + x)))", "-oo", ApproachFrom.BothSides, 0, double.PositiveInfinity)]
        [InlineData("erf(exp(1/x)) - arcsin(ln(ln(x)))", "0", ApproachFrom.Right, 1 - HalfPi, double.NegativeInfinity)]
        public void Issue2709_ReadsTheSideOfALogarithmOfANegativeArgument(string input, string destination, ApproachFrom side, double re, double im)
        {
            var value = Assert.IsAssignableFrom<Complex>(MathS.FromString(input).Limit("x", destination, side).Evaled);
            Assert.Equal(re, value.RealPart.AsDouble(), 10);
            Assert.Equal(im, value.ImaginaryPart.AsDouble());
        }

        // A factorial of an argument real on the approach is real, and its arcsine takes the value there:
        // arcsin(gamma(1/e)) = pi/2 - 1.530i and arcsin(pi/2 gamma(pi/2)) = pi/2 - 0.866i, by mpmath.
        [Theory]
        [InlineData("arcsin(gamma(exp(-x)))", "1", ApproachFrom.Left, HalfPi, -1.5302403227076945)]
        [InlineData("arcsin(x * gamma(x * sin(x)))", "pi / 2", ApproachFrom.Right, HalfPi, -0.8658806897036168)]
        [InlineData("arcsin(gamma(exp(x)))", "+oo", ApproachFrom.BothSides, HalfPi, double.NegativeInfinity)]
        public void Issue2709_ReadsAFactorialAsRealOnTheApproach(string input, string destination, ApproachFrom side, double re, double im)
        {
            var limit = MathS.FromString(input).Limit("x", destination, side);
            Assert.IsNotType<Entity.Limitf>(limit);
            var value = Assert.IsAssignableFrom<Complex>(limit.Evaled);
            Assert.Equal(re, value.RealPart.AsDouble(), 10);
            if (double.IsInfinity(im))
                Assert.Equal(im, value.ImaginaryPart.AsDouble());
            else
                Assert.Equal(im, value.ImaginaryPart.AsDouble(), 10);
        }

        // An arcsine or arccosine of an argument real on the approach and past 1 or -1 is on the cut from below or from
        // above: arccos(-1 - x) at 0 from the right is pi - i arcosh(1 + x), so arcsin of it comes from below, to
        // arcsin(pi) = pi/2 - 1.812i, and arcsin(x^(1/3)) at -oo tends to -pi/2 + ooi. An imaginary part of a root real on the side approached is read
        // too, and an odd root of a negative argument is real. Values by mpmath at 10^-30 from the destination.
        [Theory]
        [InlineData("arcsin(arccos(-1 - x))", "0", ApproachFrom.Right, HalfPi, -1.8115262724608531)]
        [InlineData("arccos(arccos(-1 - x))", "0", ApproachFrom.Right, 0, 1.8115262724608531)]
        [InlineData("arcsin(arcsin(1 + sqrt(x)))", "0", ApproachFrom.Right, HalfPi, -1.0232274785475506)]
        [InlineData("arcsin(-2 + i sqrt(x))", "0", ApproachFrom.Right, -HalfPi, ArcoshOfTwo)]
        [InlineData("arcsin(x^(1/3))", "-oo", ApproachFrom.BothSides, -HalfPi, double.PositiveInfinity)]
        // An arcsine off the real line is on its argument's side of it: arcsin(-1 - h + i h) is above.
        [InlineData("arcsin(arcsin(-x + i (x - 1)))", "1", ApproachFrom.Right, -HalfPi, 1.0232274785475506)]
        [InlineData("arcsin(arcsin(-x - i (x - 1)))", "1", ApproachFrom.Right, -HalfPi, -1.0232274785475506)]
        public void Issue2709_ReadsTheSideOfAnArgumentRealOnTheApproach(string input, string destination, ApproachFrom side, double re, double im)
            => Issue2709_ReadsAFactorialAsRealOnTheApproach(input, destination, side, re, im);

        // A side that keeps changing is not read.
        [Fact]
        public void Issue2709_IsLeftUnevaluatedWithoutASide()
            => Assert.IsType<Entity.Limitf>(MathS.FromString("arcsin(2 + i sin(x) / x)").Limit("x", Real.PositiveInfinity));

        // Two sides arriving from either side of the cut tend to different values, so there is no two-sided limit.
        [Fact]
        public void Issue2709_HasNoTwoSidedLimitAcrossTheCut()
            => Assert.Equal(MathS.NaN, MathS.FromString("arccos(2 + i x)").Limit("x", 0, ApproachFrom.BothSides));

        // Along the negative half of the cut the readings through derivatives take the side the value does: arccos(-x)
        // is pi - i arcosh(x), and eval(arccos(-1e30) / ln(1e30)) = 0.045 - 1.010i.
        [Theory]
        [InlineData("arccos(-x) / ln(x)", "+oo", ApproachFrom.BothSides, 0, -1)]
        [InlineData("arcsin(-x) / ln(x)", "+oo", ApproachFrom.BothSides, 0, 1)]
        [InlineData("arcsec(-x) / ln(x)", "0", ApproachFrom.Right, 0, 1)]
        [InlineData("arccosec(-x) / ln(x)", "0", ApproachFrom.Right, 0, -1)]
        [InlineData("(arcsin(-1 - x) + pi / 2) / sqrt(x)", "0", ApproachFrom.Right, 0, 1.4142135623730950)]
        [InlineData("(arcsin(-2 + x) - arcsin(-2)) / x", "0", ApproachFrom.Left, 0, -0.5773502691896258)]
        [InlineData("(arccos(-2 + x) - arccos(-2)) / x", "0", ApproachFrom.Right, 0, 0.5773502691896258)]
        [InlineData("arcsin(x) / ln(x)", "+oo", ApproachFrom.BothSides, 0, -1)]
        [InlineData("arccos(x) / ln(x)", "+oo", ApproachFrom.BothSides, 0, 1)]
        public void Issue2709_TakesTheValuesSideAlongTheRealLine(string input, string destination, ApproachFrom side, double re, double im)
            => AssertNear(re, im, MathS.FromString(input).Limit("x", destination, side));

        // (1/x) / arccos(1/x) at 0 from the left: arccos(1/x) is pi - i arcosh(-1/x) there.
        [Fact]
        public void Issue2709_GrowsOnTheValuesSideAlongTheRealLine()
        {
            Assert.Equal(Complex.Create(Integer.Zero, Real.NegativeInfinity),
                MathS.FromString("(1/x) / arccos(1/x)").Limit("x", 0, ApproachFrom.Left));
            Assert.Equal(Complex.Create(Integer.Zero, Real.PositiveInfinity),
                MathS.FromString("(1/x) / arcsin(1/x)").Limit("x", 0, ApproachFrom.Left));
        }

        // arccos(-x) is pi - arccos(x) past -1, and the pi goes after the terms that vary, where the rates of
        // arcosh(-e^x), about x + i pi, and arccos(x), about i ln(2x), are compared: the sum tends to +oo.
        [Fact]
        public void Issue2709_KeepsTheConstantOutOfTheComparedTerms()
            => Assert.Equal(Real.PositiveInfinity,
                MathS.FromString("arcosh(-exp(x)) + arccos(-x)").Limit("x", Real.PositiveInfinity).Evaled);

        // Read as the odd function it is on its cut, arcsin(-t) = -arcsin(t), a term below -1 cancels against one past 1,
        // and where the two diverge in opposite directions, the real and imaginary parts are compared apart: sqrt(-x) +
        // arccos(-x) is i sqrt(x) + pi - i arcosh(x), whose imaginary part tends to +oo. Each value by mpmath at 10^30,
        // or 10^-30 from 0: arccos(x) + arccos(-x) = pi, i ln(x) + arccos(-x) = pi - 0.693i, arcsin(e^x) - arccos(-x) =
        // -pi/2 - 10^30 i, arccsc(-10^-30) = -pi/2 + 69.77i.
        [Theory]
        [InlineData("arccos(x) + arccos(-x)", "+oo", ApproachFrom.BothSides, 2 * HalfPi, 0)]
        [InlineData("arcsin(x) - arccos(-x)", "+oo", ApproachFrom.BothSides, -HalfPi, 0)]
        [InlineData("i ln(x) + arccos(-x)", "+oo", ApproachFrom.BothSides, 2 * HalfPi, -0.6931471805599453)]
        [InlineData("sqrt(-x) + arccos(-x)", "+oo", ApproachFrom.BothSides, 2 * HalfPi, double.PositiveInfinity)]
        [InlineData("sqrt(1 - x) + arccos(-x)", "+oo", ApproachFrom.BothSides, 2 * HalfPi, double.PositiveInfinity)]
        [InlineData("arcsin(exp(x)) - arccos(-x)", "+oo", ApproachFrom.BothSides, -HalfPi, double.NegativeInfinity)]
        [InlineData("arccosec(x)", "0", ApproachFrom.Left, -HalfPi, double.PositiveInfinity)]
        [InlineData("arcsec(x)", "0", ApproachFrom.Left, 2 * HalfPi, double.NegativeInfinity)]
        public void Issue2709_ComparesTheTermsOnEachHalfOfTheCut(string input, string destination, ApproachFrom side, double re, double im)
            => Issue2709_ReadsAFactorialAsRealOnTheApproach(input, destination, side, re, im);

        // A factorial of an argument growing without bound tends to +oo, and nothing evaluates it: gamma(1000^1000) does
        // not fit in a factorial's int32. Si of it tends to pi/2, and erf to 1.
        [Theory]
        [InlineData("Si(gamma(x^x))", 1.5707963267948966)]
        [InlineData("erf(gamma(x^x))", 1)]
        public void Issue2709_AFactorialGrowingWithoutBoundIsNotEvaluated(string input, double expected)
        {
            var limit = MathS.FromString(input).Limit("x", Real.PositiveInfinity);
            Assert.IsNotType<Entity.Limitf>(limit);
            Assert.Equal(expected, Assert.IsAssignableFrom<Real>(limit.Evaled).AsDouble(), 10);
        }

        // Each side of x arcsin(-Ei(x)) at 0 stops at 0 (pi/2 - ooi), a product whose rates were not compared, and so is
        // undecided rather than absent: the limit is 0 from each side, where arcsin(-Ei(x)) grows like ln|ln|x||, and
        // x (arcsin(-Ei(x)) - 3) is -1.43e-5 - 3.08e-5 i at x = 1e-5 by mpmath. Both were NaN, which says there is none.
        // https://github.com/asc-community/AngouriMath/issues/2762
        [Theory]
        [InlineData("x * arcsin(-Ei(x))")]
        [InlineData("x * (arcsin(-Ei(x)) - 3)")]
        public void Issue2762_AProductStoppedAtAComplexInfinityIsNotWithoutALimit(string input)
        {
            var limit = MathS.FromString(input).Limit("x", 0);
            Assert.NotEqual(MathS.NaN, limit.Evaled);
            if (limit is not Entity.Limitf)
                Assert.Equal(Integer.Zero, limit.Evaled);
        }
    }
}
