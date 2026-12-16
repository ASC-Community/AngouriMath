//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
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
        /// No real root, where the sign of a part is read from a bound rather than from its terms:
        /// <c>2 + sin(a)</c> is at least 1 and <c>3^a</c> is positive; where a radicand is negative or
        /// not real, as <c>(-1 + sqrt(1 - 4 e^a)) / 2</c> in the roots of <c>x^4 + x^2 + e^a</c>;
        /// where a logarithm's argument is below 1, as <c>1/2 - 1/(a^2 + 1)</c> under
        /// <c>sqrt(log(2, _))</c>; and where <c>v + k sqrt(w)</c> has <c>v</c> and <c>k</c> negative, as in
        /// <c>ln((-1 - sqrt(1 - 4 (2 + sin(a)))) / 2)</c>.
        /// </summary>
        [Theory]
        [InlineData("x^2 + 2 + sin(a)")]
        [InlineData("x^4 + 2 - cos(a)")]
        [InlineData("x^2 + 3^a")]
        [InlineData("e^x + 2 + sin(a)")]
        [InlineData("2^x = -(3^a)")]
        [InlineData("e^x + e^(-x) + 2 - cos(a)")]
        [InlineData("x^2 + x + 2 + sin(a)")]
        [InlineData("(3^a) * x^2 + 1")]
        [InlineData("sin(x) = 3 + sin(a)")]
        [InlineData("x^4 + x^2 + e^a")]
        [InlineData("x^4 + x^2 + abs(a) + 1")]
        [InlineData("2^(x^2) = 1/2 - 1/(a^2 + 1)")]
        [InlineData("e^(2 * x) + e^x + 2 + sin(a)")]
        public void HasNoRealRootWhereABoundDecides(string equation) => HasNoRealRoot(equation);

        /// <summary>
        /// No real root, where the root is the logarithm of a sum of two terms each real or imaginary at
        /// every real value of the symbols, not positive where both are real: <c>sinh(x)^2 = -(a^2 + 1)</c>'s
        /// <c>ln((sqrt(-4 (a^2 + 1)) &#177; sqrt(4 - 4 (a^2 + 1))) / 2)</c>, an imaginary root plus one real
        /// or imaginary, and <c>cosh(x) = 1/2 - sqrt(a^2 + 1)</c>'s <c>ln((c &#177; sqrt(c^2 - 4)) / 2)</c> with
        /// <c>c</c> at most -1. And where a square root's bound decides, <c>sqrt(a^2 + 1)</c> being at least 1:
        /// <c>cos(x)^2 = 1 + sqrt(a^2 + 1)</c> is <c>arccos(&#177;sqrt(1 + sqrt(a^2 + 1)))</c>, of a number
        /// outside [-1, 1].
        /// </summary>
        [Theory]
        [InlineData("sinh(x)^2 = -(a^2 + 1)")]
        [InlineData("sinh(x)^2 + e^a = 0")]
        [InlineData("sinh(x)^2 + 2 + sin(a) = 0")]
        [InlineData("sinh(x)^2 = -((a + b)^2 + 1)")]
        [InlineData("cosh(x) = 1/2 - sqrt(a^2 + 1)")]
        [InlineData("cosh(x) = -(a^2 + b^2)")]
        [InlineData("2^(x^2) = 1/2 - 1/sqrt(a^2 + 1)")]
        [InlineData("cos(x)^2 = 1 + sqrt(a^2 + 1)")]
        [InlineData("cos(x)^2 = 2 + a^2")]
        [InlineData("x^2 + x + sqrt(a^2 + 1) = 0")]
        [InlineData("e^(2 * x) + e^x + a^2 + abs(a) = 0")]
        public void Issue2921_HasNoRealRootWhereImaginaryOrARootDecides(string equation) => HasNoRealRoot(equation);

        /// <summary>
        /// The real members of each answer at real values of <c>a</c>, conditions decided there: the
        /// roots of <c>sinh(x)^2 = s</c> are <c>&#177;arsinh(sqrt(s))</c> for <c>s &gt;= 0</c>, and those of
        /// <c>cosh(x)^2 = s</c> <c>&#177;arcosh(sqrt(s))</c> for <c>s &gt;= 1</c>. Two of each answer's four
        /// logarithms are real at no real <c>a</c> and are dropped, and none that is real is; <c>cosh(x)^2 = a^2</c>
        /// is <c>cosh(x) = &#177;a</c>, four logarithms each real at some <c>a</c>. The ones
        /// kept are not real where <c>s</c> is below their range, and are kept there with no condition:
        /// that is #2975's, a root real at some values only, so a value off the real line is passed over here.
        /// </summary>
        [Theory]
        [InlineData("sinh(x)^2 = a", false, "a", 2)]
        [InlineData("sinh(x)^2 = a^2 - 1", false, "a^2 - 1", 2)]
        [InlineData("sinh(x)^2 = -a^2", false, "-a^2", 2)]
        [InlineData("sinh(x)^2 = 1 - sqrt(a^2 + 1)", false, "1 - sqrt(a^2 + 1)", 2)]
        [InlineData("cosh(x)^2 = a", true, "a", 2)]
        [InlineData("cosh(x)^2 = a^2", true, "a^2", 4)]
        public void Issue2921_KeepsEveryRealRootOfASquaredHyperbolicFunction(string equation, bool cosh, string side, int count)
        {
            foreach (var a in new[] { -3, -1, 0, 1, 2 })
            {
                var s = (double)((Number.Complex)side.ToEntity().Substitute("a", a).EvalNumerical()).RealPart;
                var expected = (cosh ? s >= 1 : s >= 0) ? new[] { -1, 1 }.Select(sign => sign * (cosh
                    ? System.Math.Log(System.Math.Sqrt(s) + System.Math.Sqrt(s - 1))
                    : System.Math.Log(System.Math.Sqrt(s) + System.Math.Sqrt(s + 1)))).Distinct().ToList() : new List<double>();
                foreach (var solved in new[] { Solved(equation, Domain.Real), SolvedAsAnEquation(equation, Domain.Real) })
                {
                    Assert.Equal(count, Assert.IsType<FiniteSet>(solved).Count);
                    var values = new List<double>();
                    foreach (var member in Assert.IsType<FiniteSet>(solved))
                    {
                        var (body, condition) = member is Providedf(var expression, var predicate) ? (expression, predicate) : (member, (Entity)Boolean.True);
                        var holds = condition.Substitute("a", a).Simplify().Evaled;
                        Assert.True(holds is Boolean, $"{member} has the condition {holds} at a = {a}");
                        if (holds != Boolean.True || body.Substitute("a", a).EvalNumerical() is not Number.Complex { IsFinite: true } value)
                            continue;
                        if (value.ImaginaryPart.IsZero)
                            values.Add((double)value.RealPart);
                    }
                    foreach (var root in expected)
                        Assert.True(values.Any(value => System.Math.Abs(value - root) < 1e-12), $"{root} is missing from {solved} at a = {a}");
                    Assert.All(values, value => Assert.Contains(expected, root => System.Math.Abs(value - root) < 1e-12));
                }
            }
        }

        /// <summary>
        /// <c>sinh(x) = a</c> has one real root at every real <c>a</c>, <c>ln((2 a + sqrt(4 a^2 + 4)) / 2)</c>;
        /// the other, the logarithm of <c>(2 a - sqrt(4 a^2 + 4)) / 2</c>, is of a negative number.
        /// </summary>
        [Fact]
        public void KeepsTheRealInverseSineHyperbolic()
        {
            foreach (var solved in new[] { Solved("sinh(x) = a", Domain.Real), SolvedAsAnEquation("sinh(x) = a", Domain.Real) })
            {
                var root = Assert.Single(Assert.IsType<FiniteSet>(solved));
                foreach (var a in new[] { -3, 0, 2 })
                {
                    var value = Assert.IsAssignableFrom<Number.Complex>(root.Substitute("a", a).EvalNumerical());
                    Assert.True(value.ImaginaryPart.IsZero && System.Math.Abs((double)value.RealPart - System.Math.Log(a + System.Math.Sqrt(a * a + 1))) < 1e-12,
                        $"{root} is {value} at a = {a}");
                }
            }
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
        /// Each root here is real at some real value of the symbols, so the answer is the one over the
        /// complex numbers. A root that is a power of a real, a logarithm, or a number off the real line
        /// times a real is provided where it is real instead, as <c>x^2 + a x + e^a</c>'s where
        /// <c>a^2 &gt;= 4 e^a</c>: see <see cref="OverTheRealsARadicalRootIsKeptWhereItIsRealTest"/> and
        /// <see cref="OverTheRealsARootRealForSomeValuesIsProvidedTest"/>.
        /// </summary>
        [Theory]
        [InlineData("sin(x) - a")]
        [InlineData("cos(x) - a^2")]
        public void KeepsARootRealSomewhere(string equation)
        {
            Assert.Equal(Solved(equation, Domain.Complex), Solved(equation, Domain.Real));
            Assert.Equal(SolvedAsAnEquation(equation, Domain.Complex), SolvedAsAnEquation(equation, Domain.Real));
        }
    }
}
