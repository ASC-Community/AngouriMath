//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Numerics;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// The compiled arccotangent was the arctangent of the reciprocal, which 0 does not have: over Complex it was NaN, and over
    /// double -pi/2 at a zero of the other sign, as <c>-x</c> is at 0. Every compiler is asked at both zeros and at both
    /// infinities, for it and for the other functions computed through a reciprocal.
    /// https://github.com/asc-community/AngouriMath/issues/3166
    /// </summary>
    [Trait("Area", "Compilation")]
    public sealed class ACompiledReciprocalAtZeroTest
    {
        [Theory]
        [InlineData("arccotan(x)", 0.0)]
        [InlineData("arccotan(-x)", 0.0)]
        [InlineData("arccotan(x (x - 1))", 0.0)]
        [InlineData("arccotan(x (x - 1))", 1.0)]
        [InlineData("arccotan(x^2)", 0.0)]
        [InlineData("arccotan(sin(x))", 0.0)]
        [InlineData("arccotan(1/x)", double.PositiveInfinity)]
        [InlineData("arccotan(1/x)", double.NegativeInfinity)]
        [InlineData("arctan(x)", double.PositiveInfinity)]
        public void IsHalfOfPi(string expr, double at) => IsEverywhere(expr, at, Math.PI / 2);

        [Theory]
        [InlineData("arccotan(x)", 1.0, Math.PI / 4)]
        [InlineData("arccotan(x)", -1.0, -Math.PI / 4)]
        [InlineData("arccotan(x)", double.PositiveInfinity, 0.0)]
        [InlineData("arccotan(x)", double.NegativeInfinity, 0.0)]
        [InlineData("arctan(x)", double.NegativeInfinity, -Math.PI / 2)]
        [InlineData("arcsec(x)", double.NegativeInfinity, Math.PI / 2)]
        [InlineData("arccosec(x)", double.PositiveInfinity, 0.0)]
        // Without a value at 0, as evaluation has it.
        [InlineData("arcsec(x)", 0.0, double.NaN)]
        [InlineData("arccosec(x)", 0.0, double.NaN)]
        [InlineData("arcsch(x)", 0.0, double.NaN)]
        [InlineData("arsech(x)", 0.0, double.NaN)]
        [InlineData("cotan(x)", 0.0, double.NaN)]
        [InlineData("cotan(-x)", 0.0, double.NaN)]
        [InlineData("cosec(x)", 0.0, double.NaN)]
        [InlineData("cosec(-x)", 0.0, double.NaN)]
        [InlineData("coth(x)", 0.0, double.NaN)]
        [InlineData("csch(x)", 0.0, double.NaN)]
        [InlineData("arctan(1/x)", 0.0, double.NaN)]
        [InlineData("sec(x)", 0.0, 1.0)]
        public void IsWhatEvaluationAnswers(string expr, double at, double expected) => IsEverywhere(expr, at, expected);

        // The reciprocal of a number below 10^(-308) is past the doubles.
        [Theory]
        [InlineData(1e-310, Math.PI / 2)]
        [InlineData(-1e-310, -Math.PI / 2)]
        public void BesideZeroItIsOnTheSideOfTheArgument(double at, double expected)
        {
            Assert.Equal(expected, "arccotan(x)".Compile<double, double>("x")(at));
            Assert.Equal(new Complex(expected, 0), "arccotan(x)".Compile<Complex, Complex>("x")(at));
            Assert.Equal(new Complex(expected, 0), "arccotan(x)".Compile("x").Call(at));
        }

        // On the imaginary axis, which the cut of the arccotangent is on.
        [Theory]
        [InlineData(2.0, 0.0, -0.5493061443340549)]
        [InlineData(-2.0, 0.0, 0.5493061443340549)]
        [InlineData(0.5, -Math.PI / 2, -0.5493061443340549)]
        [InlineData(-0.5, Math.PI / 2, 0.5493061443340549)]
        public void OffTheRealLineItIsAsItWas(double at, double re, double im)
        {
            foreach (var value in new[] { "arccotan(x)".Compile("x").Call(new Complex(0, at)), "arccotan(x)".Compile<Complex, Complex>("x")(new Complex(0, at)) })
                Assert.True((value - new Complex(re, im)).Magnitude < 1e-15, $"{value}");
        }

        // A zero is taken with either sign.
        private static void IsEverywhere(string expr, double at, double expected)
        {
            IsAt(expr, at, expected);
            if (at == 0)
                IsAt(expr, -0.0, expected);
        }

        private static void IsAt(string expr, double at, double expected)
        {
            Close(expected, (double)((Entity.Number.Complex)expr.ToEntity().Substitute("x", at).EvalNumerical()).RealPart, 1e-14);
            foreach (var imaginary in new[] { 0.0, -0.0 })
            {
                Of(expected, expr.Compile("x").Call(new Complex(at, imaginary)));
                Of(expected, expr.Compile<Complex, Complex>("x")(new Complex(at, imaginary)));
            }
            Close(expected, expr.Compile<double, double>("x")(at), 1e-14);
            if (at == (float)at)
                Close(expected, expr.Compile<float, float>("x")((float)at), 1e-6);

            static void Of(double expected, Complex value)
            {
                Close(expected, value.Real, 1e-14);
                if (!double.IsNaN(expected))
                    Assert.Equal(0, value.Imaginary);
            }

            static void Close(double expected, double value, double tolerance)
                => Assert.True(double.IsNaN(expected) ? double.IsNaN(value) : Math.Abs(value - expected) <= tolerance, $"{value} is not {expected}");
        }
    }
}
