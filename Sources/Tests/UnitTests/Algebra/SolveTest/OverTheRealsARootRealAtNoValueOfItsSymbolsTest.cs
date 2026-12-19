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
        /// No real root, where the root is an odd root of a radicand that is never real, as <c>(a + i)^(1/3)</c>
        /// and <c>(-(1 - (a^2 + 1/2 + i)^2))^(1/3)</c>, whose imaginary part is <c>2 a^2 + 1</c>; an even root
        /// of <c>v + i m</c> with <c>v</c> negative, real only where it is negative, as
        /// <c>(-1/2 - i (a + 1))^(1/4)</c>; or the logarithm of one with <c>v</c> not positive, as
        /// <c>ln(-1 + i a)</c> and <c>ln(i a)</c>. <c>x^6 + x^3 = a^2 - 9/4 + i a</c> is answered through
        /// <c>sqrt(1 - 4 (-a^2 + 2 - i a + 1/4))</c>, real only at <c>a = 0</c>, where it is <c>sqrt(-8)</c>.
        /// </summary>
        [Theory]
        [InlineData("x^3 = a + i")]
        [InlineData("x^5 = -(a^2 + 1) + i * (a^2 + 1)")]
        [InlineData("x^3 + 1 = (a^2 + 1/2 + i)^2")]
        [InlineData("x^8 + x^4 + a^2 + 2 * a + 5/4 = 0")]
        [InlineData("x^4 = -1/2 - i * (a + 1)")]
        [InlineData("e^x = -1 + i * a")]
        [InlineData("e^x = i * a")]
        [InlineData("x^6 + x^3 = a^2 - 9/4 + i * a")]
        [InlineData("x^6 + x^3 = a^3 - a - 1/4 + i * (2 * a - 1)")]
        public void Issue2921_HasNoRealRootWhereARadicandIsRealOnlyBelowZero(string equation) => HasNoRealRoot(equation);

        /// <summary>
        /// <c>x^6 + x^3 + a^2 + 2 a + 5/4 = 0</c> is <c>x^3 = -1/2 &#177; i (a + 1)</c>, so its real root is
        /// the real cube root of <c>-1/2</c>, at <c>a = -1</c> only. Its other four roots are
        /// <c>(-1/2 &#177; i sqrt(3)/2) (-1/2 &#8723; i (a + 1))^(1/3)</c>, real at no real <c>a</c>: at
        /// <c>a = -1</c> the cube root is the real one, as the evaluator takes it, and a cube root of 1 that
        /// is not real times it is not real. They are left out, and the two that hold the real root are that
        /// root at <c>a = -1</c>, one member (#3008).
        /// </summary>
        [Fact]
        public void Issue2921_KeepsOnlyTheCubeRootsThatAreRealSomewhere()
        {
            const string equation = "x^6 + x^3 + a^2 + 2 * a + 5/4 = 0";
            var cubeRoot = -System.Math.Cbrt(0.5);
            foreach (var solved in new[] { Solved(equation, Domain.Real), SolvedAsAnEquation(equation, Domain.Real) })
            {
                var roots = Assert.IsType<FiniteSet>(solved);
                Assert.Single(roots);
                foreach (var root in roots)
                {
                    var value = Assert.IsAssignableFrom<Number.Complex>(root.Substitute("a", -1).EvalNumerical());
                    Assert.True(value.ImaginaryPart.IsZero && System.Math.Abs((double)value.RealPart - cubeRoot) < 1e-12, $"{root} is {value} at a = -1");
                }
            }
            Assert.Equal(6, Assert.IsType<FiniteSet>(Solved(equation, Domain.Complex)).Count);
        }

        /// <summary>
        /// A number that is not real times a root is kept where the product is real somewhere:
        /// <c>x^4 = -i (a + 1)</c> has the root 0 at <c>a = -1</c>, where each of <c>&#177;1</c> and
        /// <c>&#177;i</c> times <c>(-i (a + 1))^(1/4)</c> is 0; and <c>x^6 - x^3 + a^2 + 1/4 = 0</c> has
        /// the real cube root of <c>1/2</c> at <c>a = 0</c>. Of <c>x^3 = a^2 + 1 + i a</c>'s three roots the
        /// one kept is 1 at <c>a = 0</c>; the other two are a cube root of 1 that is not real times it.
        /// </summary>
        [Theory]
        [InlineData("x^4 = -i * (a + 1)", "-1", "0")]
        [InlineData("x^6 - x^3 + a^2 + 1/4 = 0", "0", "0.7937005259840997")]
        [InlineData("x^6 + x^3 + 1/4 + (a - 2)^2 = 0", "2", "-0.7937005259840997")]
        [InlineData("x^3 = a^2 + 1 + i * a", "0", "1")]
        [InlineData("x^5 = -(a^2 + 1) + i * a", "0", "-1")]
        public void Issue2921_KeepsARootTurnedOffTheRealLineWhereItIsReal(string equation, string a, string root)
        {
            var expected = double.Parse(root, System.Globalization.CultureInfo.InvariantCulture);
            foreach (var solved in new[] { Solved(equation, Domain.Real), SolvedAsAnEquation(equation, Domain.Real) })
                Assert.Contains(Assert.IsType<FiniteSet>(solved), member =>
                    member.Substitute("a", a.ToEntity()).EvalNumerical() is Number.Complex { IsFinite: true } value
                    && value.ImaginaryPart.IsZero && System.Math.Abs((double)value.RealPart - expected) < 1e-12);
        }

        /// <summary>
        /// <c>x^3 + 1 = (a^2 + 1/2 + i a)^2</c> is <c>x^3 = a^4 - 3/4 + i (2 a^3 + a)</c>. Neither part of
        /// the radicand has a sign, but they are coprime, so it is 0 nowhere: a cube root of 1 that is not
        /// real turns its cube root off the real line, and only the cube root itself is kept, real at
        /// <c>a = 0</c>. In <c>x^3 = a^2 - 1 + i (a - 1)</c> both parts are 0 at <c>a = 1</c>, where all
        /// three roots are 0, and the one root 0 is kept there (#3008). <c>x^6 + x^3 = a^2 + 1/4 + i a</c> has the real roots
        /// <c>((-1 &#177; sqrt(2)) / 2)^(1/3)</c> at <c>a = 0</c>, the one value of <c>a</c> where its radicands
        /// are real, and they are 0 nowhere: the four roots a cube root of 1 turns off the real line go.
        /// </summary>
        [Theory]
        [InlineData("x^3 + 1 = (a^2 + 1/2 + i * a)^2", "0", "-0.9085602964160698", 1, 3)]
        [InlineData("x^3 + 1 = (a^2 + 1/2 + i * (a + 1))^2", "-1", "1.0772173450159419", 1, 3)]
        [InlineData("x^3 + 1 = (-a^2 - 1 + i * (a + 1))^2", "-1", "1.4422495703074083", 1, 3)]
        [InlineData("x^3 = a^2 - 1 + i * (a - 1)", "1", "0", 1, 3)]
        [InlineData("x^6 + x^3 = a^2 + 1/4 + i * a", "0", "0.5916498694179722", 2, 6)]
        [InlineData("x^6 + x^3 = a^2 + 1/4 + i * a", "0", "-1.0647522420095384", 2, 6)]
        public void Issue2921_KeepsTheCubeRootOfARadicandWithCoprimeParts(string equation, string a, string root, int count, int complexCount)
        {
            var expected = double.Parse(root, System.Globalization.CultureInfo.InvariantCulture);
            foreach (var solved in new[] { Solved(equation, Domain.Real), SolvedAsAnEquation(equation, Domain.Real) })
            {
                var roots = Assert.IsType<FiniteSet>(solved);
                Assert.Equal(count, roots.Count);
                Assert.Contains(roots, member =>
                    member.Substitute("a", a.ToEntity()).EvalNumerical() is Number.Complex { IsFinite: true } value
                    && value.ImaginaryPart.IsZero && System.Math.Abs((double)value.RealPart - expected) < 1e-12);
            }
            Assert.Equal(complexCount, Assert.IsType<FiniteSet>(Solved(equation, Domain.Complex)).Count);
        }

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
        /// Each root here is real at some real value of the symbols, so it is kept, provided where it is
        /// real, as <c>x^2 + a x + e^a</c>'s are where <c>a^2 &gt;= 4 e^a</c>: see
        /// <see cref="OverTheRealsARadicalRootIsKeptWhereItIsRealTest"/>,
        /// <see cref="OverTheRealsARootRealForSomeValuesIsProvidedTest"/> and
        /// <see cref="OverTheRealsAFamilyThroughANameIsRealTest"/>.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </summary>
        [Theory]
        [InlineData("sin(x) - a", "union({ arcsin(a) + 2 * pi * n provided -1 <= a and a <= 1, pi - arcsin(a) + 2 * pi * n provided -1 <= a and a <= 1 }, n in ZZ)")]
        [InlineData("cos(x) - a^2", "union({ arccos(a ^ 2) + 2 * pi * n provided -1 <= a ^ 2 and a ^ 2 <= 1, -arccos(a ^ 2) + 2 * pi * n provided -1 <= a ^ 2 and a ^ 2 <= 1 }, n in ZZ)")]
        public void KeepsARootRealSomewhere(string equation, string real)
        {
            Assert.Equal(real.ToEntity(), Solved(equation, Domain.Real));
            Assert.Equal(real.ToEntity(), SolvedAsAnEquation(equation, Domain.Real));
        }
    }
}
