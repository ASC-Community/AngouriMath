//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Numerics;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// The parser spells the hyperbolic functions with exponentials and their inverses with logarithms, and the
    /// compilers compiled those spellings as written, in double precision: <c>tanh(400 + i)</c> divided an infinity
    /// by an infinity and was NaN, <c>coth(10^(-17))</c> divided 2 by 0 and was NaN, <c>arsinh(-10^8)</c> took the
    /// logarithm of a sum that cancelled to 0 and was <c>-oo</c>, and <c>sinh</c>, <c>tanh</c>, <c>arsinh</c> and
    /// <c>artanh</c> at <c>10^(-17)</c> subtracted two numbers that round alike and were 0. <c>sech</c>, <c>csch</c>,
    /// <c>sec</c> and <c>csc</c> divided 1 by an overflow and were NaN where the value is 0 to a double. Every
    /// expected value is mpmath's at 30 digits, taken at the double the test passes.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2826">#2826</a>
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class CompiledHyperbolicFunctionsTest
    {
        private static void AssertClose(Complex expected, Complex actual, string what)
        {
            Assert.False(double.IsNaN(actual.Real) || double.IsNaN(actual.Imaginary), $"{what} is {actual}, expected {expected}");
            Assert.True(Complex.Abs(actual - expected) <= 1e-12 * Complex.Abs(expected), $"{what} is {actual}, expected {expected}");
        }

        private static void AssertEveryCompiler(string expression, Complex at, Complex expected)
        {
            AssertClose(expected, expression.Compile("x").Call(at), $"{expression} at {at} by FastExpression");
            AssertClose(expected, expression.Compile<Complex, Complex>("x")(at), $"{expression} at {at} by LINQ over Complex");
            if (at.Imaginary == 0 && expected.Imaginary == 0)
                AssertClose(expected, expression.Compile<double, double>("x")(at.Real), $"{expression} at {at.Real} over double");
        }

        [Theory]
        [InlineData("sinh(x)", 1e-17, 1e-17)]
        [InlineData("tanh(x)", 1e-17, 1e-17)]
        [InlineData("arsinh(x)", 1e-17, 1e-17)]
        [InlineData("artanh(x)", 1e-17, 1e-17)]
        [InlineData("coth(x)", 1e-17, 1e17)]
        [InlineData("arsinh(x)", -1e8, -19.1138279245123108065611637589)]
        [InlineData("arcoth(x)", 1e8, 1.00000000000000003333333333333e-8)]
        [InlineData("arcsch(x)", -1e-9, -21.4164130175063564035475637558)]
        [InlineData("arsech(x)", 0.9999999, 0.000447213614016162193336405129252)]
        [InlineData("arcosh(x)", 1.0000001, 0.000447213591903734727073764687394)]
        public void OnTheRealLine(string expression, double at, double expected)
            => AssertEveryCompiler(expression, at, expected);

        [Fact]
        public void PastTheRangeOffTheRealLine()
        {
            // 1 + 6.67E-348 i, whose imaginary part is 0 to a double.
            AssertEveryCompiler("tanh(x)", new Complex(400, 1), 1);
            AssertEveryCompiler("sinh(x)", new Complex(1e-17, 1e-17), new Complex(1e-17, 1e-17));
            AssertEveryCompiler("arsinh(x)", new Complex(-1e8, 1), new Complex(-19.1138279245123108565611637589, 9.99999999999999916666666666667e-9));
        }

        [Fact]
        public void ArcoshBetweenMinusOneAndOneIsOnTheImaginaryAxis()
        {
            // arcosh(0.7) = 0.795 i exactly, with no real part to move arccot of it off its cut at -i/0.795.
            AssertEveryCompiler("arccot(arcosh(x))", 0.7, new Complex(-1.57079632679489661923132169164, -1.08595994734166820900889625148));
            AssertEveryCompiler("arsech(x)", -0.5, new Complex(1.31695789692481670862504634731, 3.14159265358979323846264338328));
        }

        [Fact]
        public void TheReciprocalsNearTheirUnderflow()
        {
            AssertEveryCompiler("sech(x)", new Complex(30, 1), new Complex(1.0111890535018027350703822338e-13, -1.57483364301018679412550624289e-13));
            AssertEveryCompiler("csch(x)", new Complex(-30, 2), new Complex(7.78829039216743483863551542148e-14, -1.70177249735425339428584506195e-13));
            AssertEveryCompiler("sec(x)", new Complex(1, 30), new Complex(1.0111890535018027350703822338e-13, 1.57483364301018679412550624289e-13));
            AssertEveryCompiler("csc(x)", new Complex(1, -30), new Complex(1.57483364301018679412550624752e-13, 1.01118905350180273507038220135e-13));
        }

        /// <summary>Where the value is 0 to a double, it is 0 and not NaN.</summary>
        [Theory]
        [InlineData("sech(x)", 1000, 1)]
        [InlineData("csch(x)", -1000, 2)]
        [InlineData("sec(x)", 1, 1000)]
        [InlineData("csc(x)", 1, -1000)]
        public void TheReciprocalsPastTheirUnderflowAreZero(string expression, double re, double im)
        {
            var at = new Complex(re, im);
            Assert.Equal(Complex.Zero, expression.Compile("x").Call(at));
            Assert.Equal(Complex.Zero, expression.Compile<Complex, Complex>("x")(at));
        }
    }
}
