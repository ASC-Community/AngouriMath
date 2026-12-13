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
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals the symbols of an equation are real, and a root not real at any real value of
    /// them is not a root: <c>x^2 + a^2 + 1 = 0</c> was answered
    /// <c>{ sqrt(-(a^2 + 1)), -sqrt(-(a^2 + 1)) }</c>. A root real at some value of them is kept.
    /// https://github.com/asc-community/AngouriMath/issues/2921
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsARootRealAtNoValueOfItsSymbolsTest
    {
        private static Set Solved(string equation, Domain codomain)
        {
            using (MathS.Settings.Codomain.Set(codomain))
                return (equation.Contains('=') ? equation : equation + " = 0").ToEntity().Solve("x");
        }

        private static Set SolvedAsAnEquation(string equation, Domain codomain)
        {
            using (MathS.Settings.Codomain.Set(codomain))
                return equation.ToEntity().SolveEquation("x");
        }

        /// <summary>
        /// Each left side is positive at every real <c>x</c>, <c>a</c> and <c>b</c>, or the roots
        /// answered are a number that is not a positive real: <c>ln(-(a^2 + 1))</c>, <c>arcsin(a^2 + 2)</c>,
        /// and <c>ln((-(a^2 + 1) &#177; sqrt((a^2 + 1)^2 - 4)) / 2)</c>, where the root is smaller than
        /// <c>a^2 + 1</c> or is imaginary.
        /// </summary>
        [Theory]
        [InlineData("x^2 + a^2 + 1")]
        [InlineData("x^2 + a^2 + 1 = 0")]
        [InlineData("-x^2 = (a - b)^2 + 3")]
        [InlineData("x^4 + a^4 + 2")]
        [InlineData("x^6 + e^a")]
        [InlineData("3 * x^2 + a^2 * b^2 + 1/2")]
        [InlineData("x^2 + 2 * a * x + a^2 + (a - b)^2 + 3")]
        [InlineData("x^2 - x + a^2 + a + 1")]
        [InlineData("x^2 + a * x + a^4 + 2")]
        [InlineData("e^x + a^2 + 1")]
        [InlineData("e^(2 * x) + abs(a) + 1")]
        [InlineData("2^x + (a + 1)^2 + 1")]
        [InlineData("x - ln(-(a^2 + a + 1))")]
        [InlineData("e^x + e^(-x) + a^2 + 1")]
        [InlineData("e^x + e^(-x) + a^2 + b^2 + 1")]
        [InlineData("sin(x) = a^2 + 2")]
        [InlineData("cos(x) = -(e^a + 2)")]
        public void HasNoRealRoot(string equation)
        {
            Assert.Equal(Empty, Solved(equation, Domain.Real));
            Assert.Equal(Empty, SolvedAsAnEquation(equation, Domain.Real));
            Assert.NotEqual(Empty, Solved(equation, Domain.Complex));
        }

        /// <summary>
        /// <c>x^3 = -(a^2 + 1)</c> has one real root, the real cube root, at every real <c>a</c>; the
        /// other two are it times a cube root of 1 that is not real.
        /// </summary>
        [Fact]
        public void KeepsTheRealCubeRoot()
        {
            var roots = Assert.IsType<FiniteSet>(Solved("x^3 + a^2 + 1", Domain.Real));
            var root = Assert.Single(roots);
            var value = Assert.IsAssignableFrom<Number.Complex>(root.Substitute("a", 2).EvalNumerical());
            Assert.True(System.Math.Abs((double)value.RealPart + System.Math.Cbrt(5)) < 1e-12 && value.ImaginaryPart.IsZero, $"{root} is {value} at a = 2");
        }

        /// <summary><c>x^4 = a^2 + 1</c> has two real roots, and two that are <c>&#177;i</c> times them.</summary>
        [Fact]
        public void KeepsTheRealFourthRoots()
            => Assert.Equal(2, Assert.IsType<FiniteSet>(Solved("x^4 - (a^2 + 1)", Domain.Real)).Count);

        /// <summary>
        /// Each root here is real at some real value of the symbols, at <c>a = 0</c> alone for
        /// <c>&#177;sqrt(-a^2)</c> and the roots of <c>x^4 = -a^4</c>, and where <c>a^2 &gt;= 4 e^a</c>
        /// for those of <c>x^2 + a x + e^a</c>, so the answer is the one over the complex numbers.
        /// </summary>
        [Theory]
        [InlineData("x^2 - a")]
        [InlineData("x^2 + a")]
        [InlineData("x^2 + a^2")]
        [InlineData("x^2 + a^2 + b^2")]
        [InlineData("x^4 + a^4")]
        [InlineData("x^6 - a")]
        [InlineData("x^2 + a * x + e^a")]
        [InlineData("x^2 - x + e^a")]
        [InlineData("x^2 + a * x + (a - b)^2 + 3")]
        [InlineData("x^2 + b * x + a^2")]
        [InlineData("x - ln(a)")]
        [InlineData("sin(x) - a")]
        [InlineData("cos(x) - a^2")]
        public void KeepsARootRealSomewhere(string equation)
        {
            Assert.Equal(Solved(equation, Domain.Complex), Solved(equation, Domain.Real));
            Assert.Equal(SolvedAsAnEquation(equation, Domain.Complex), SolvedAsAnEquation(equation, Domain.Real));
        }
    }
}
