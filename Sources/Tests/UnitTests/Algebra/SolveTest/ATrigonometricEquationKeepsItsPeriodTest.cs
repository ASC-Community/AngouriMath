//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// An equation in sines and cosines is solved as a polynomial in <c>t = e^(i u x)</c>, and
    /// <c>e^(i a x)</c> is a power of <c>t</c> only where <c>a / u</c> is a whole number. With
    /// <c>u = 1</c> whatever the slopes were, the roots came back with the period of
    /// <c>e^(i x)</c>: <c>(cos(x/2 + 1) - 1) / tan(x) = 0</c> was answered <c>-2 + 2 pi n</c>,
    /// whose member <c>2 pi - 2</c> leaves <c>-2</c> in the numerator.
    /// https://github.com/asc-community/AngouriMath/issues/2882
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ATrigonometricEquationKeepsItsPeriodTest
    {
        [Theory]
        // -2 + 4 pi n.
        [InlineData("(cos(x/2 + 1) - 1) / tan(x) = 0", "-2, 4 pi - 2, -4 pi - 2", "2 pi - 2, -2 pi - 2")]
        // pi^2 n / 2, where the slopes 2/pi and 2 have no common whole multiple.
        [InlineData("sin(2 x / pi) / sec(2 x + 1/2) = 0", "0, pi^2/2, -pi^2", "pi, pi/2")]
        // 2 pi n but for n = 0, where csc(x/pi) has no value; was { }.
        // https://github.com/asc-community/AngouriMath/issues/2852
        [InlineData("sin(x/2) / csc(x/pi) = 0", "2 pi, -2 pi, 6 pi, 4 pi, -4 pi", "0, pi")]
        // pi n but for 3 pi n, where tan(x/3) is 0; was { }.
        [InlineData("sin(x) / tan(x/3) = 0", "pi, 2 pi, -pi, 4 pi", "0, 3 pi, -3 pi")]
        // 12 pi n and 6 pi/5 + 12 pi n / 5.
        [InlineData("sin(x/2) - sin(x/3) = 0", "0, 12 pi, -12 pi", "2 pi, 4 pi")]
        // pi + 4 pi n, -pi/3 + 4 pi n and 7 pi/3 + 4 pi n.
        [InlineData("sin(x/2) + cos(x) = 0", "pi, 5 pi, -pi/3, 7 pi/3", "3 pi, -pi")]
        public void Issue2882_TheRootsHaveTheArgumentsPeriod(string equation, string roots, string notRoots)
        {
            var answer = equation.ToEntity().Solve("x");
            foreach (var root in roots.Split(", "))
                Assert.True(answer.TryContains(root.ToEntity(), out var contains) && contains,
                    $"{root} is a root of {equation}, answered {answer}");
            foreach (var value in notRoots.Split(", "))
                Assert.False(answer.TryContains(value.ToEntity(), out var contains) && contains,
                    $"{value} is not a root of {equation}, answered {answer}");
        }

        /// <summary>
        /// An equation in trigonometric functions of <c>a x + b</c> with real slopes that has a root
        /// has infinitely many, and where two slopes have a ratio that is not rational they have no
        /// common period and are no polynomial in one <c>e^(i u x)</c>. Newton's method answered the
        /// roots it found near 0, <c>sin(x/2) + sin(x/pi) = 0</c> five of them; such an equation is
        /// left unsolved, and so is a quotient whose numerator is one.
        /// https://github.com/asc-community/AngouriMath/issues/2882
        /// </summary>
        [Theory]
        [InlineData("sin(x/2) + sin(x/pi) = 0")]
        [InlineData("sin(x/2) + sin(x/pi) = 1/2")]
        [InlineData("cos(x) + cos(pi * x) = 0")]
        [InlineData("sin(3 * x) + tan(x / pi) = 1/2")]
        [InlineData("2 * sin(-x/2 + 1) - sin(x/pi - 1) = 1/2")]
        [InlineData("cos(x) = sin(2 * x / pi - 1)")]
        [InlineData("(sin(x/2) + sin(x/pi)) / cos(x) = 0")]
        public void Issue2882_IncommensurateSlopesAreNotAnsweredWithFinitelyManyRoots(string equation)
            => Assert.IsType<Set.ConditionalSet>(equation.ToEntity().Solve("x"));

        /// <summary>
        /// What is a product or a quotient of factors that are each solved keeps its answer:
        /// the families of every factor, met with the poles.
        /// https://github.com/asc-community/AngouriMath/issues/2882
        /// </summary>
        [Theory]
        // 3 * pi * n and (2 + 2 * pi * n) / pi.
        [InlineData("sin(x/3) * sin(pi * x / 2 - 1) = 0", "0, 3 * pi, -3 * pi, 2 / pi, (2 + 2 * pi) / pi", "pi, 1")]
        // pi * n but for n = 0, where tan(x/pi) is 0; it has no pole at pi * n.
        [InlineData("sin(x) / tan(x / pi) = 0", "pi, -pi, 2 * pi", "0, pi^2")]
        public void Issue2882_AProductOrQuotientOfIncommensurateFactorsIsStillSolved(string equation, string roots, string notRoots)
            => Issue2882_TheRootsHaveTheArgumentsPeriod(equation, roots, notRoots);

        /// <summary>
        /// In <c>t = e^(i x/6)</c>, <c>cos(3x/2) + 1 / tan(2x/3) = 2</c> is a quotient whose numerator
        /// is of degree 26 with complex rational coefficients, past the degree whose roots the exact
        /// route finds; Newton's method answered 8 families, and 4 of the 8 real roots in a period
        /// were not among them. Each real root in <c>[0, 12 pi)</c> is put here, from sign changes of
        /// the left-hand side refined in mpmath.
        /// https://github.com/asc-community/AngouriMath/issues/2882
        /// </summary>
        [Fact]
        public void Issue2882_EveryRootOfAQuotientInTIsAFamily()
        {
            var answer = Assert.IsType<Set.IndexedUnionf>("cos(3 * x / 2) + 1 / tan(2 * x / 3) = 2".ToEntity().Solve("x"));
            var families = Assert.IsType<Set.FiniteSet>(answer.Body);
            Assert.Equal(26, families.Count);
            var period = 12 * System.Math.PI;
            var members = families.Select(family => family.Substitute(answer.Var, 0).EvalNumerical())
                .Where(value => System.Math.Abs(value.ImaginaryPart.EDecimal.ToDouble()) < 1e-20)
                .Select(value => value.RealPart.EDecimal.ToDouble())
                .Select(value => value - period * System.Math.Floor(value / period)).ToList();
            foreach (var root in new[] { 0.8142342426, 5.357267087, 9.954408789, 14.62007228,
                                         19.38204668, 24.45805734, 29.44059596, 33.99637407 })
                Assert.True(members.Any(member => System.Math.Abs(member - root) < 1e-6), $"{root} is missing from {answer}");
        }

        /// <summary>
        /// With <c>t = e^(i x/6)</c>, <c>cos(3x/2 + 1) - cos(x/3) = 1/2</c> is a polynomial of
        /// degree 18 in <c>t</c> whose coefficients <c>e^(+-i)/2</c> are complex and not exact. No
        /// route took one of those but Newton's method, which is started from finitely many points,
        /// and 8 of the 18 roots came back, 6 of the 12 real families among them. Each of the 12 real
        /// roots in one period <c>[0, 12 pi)</c> is put here, from sign changes of the left-hand side
        /// refined in mpmath.
        /// https://github.com/asc-community/AngouriMath/issues/2888
        /// </summary>
        [Fact]
        public void Issue2888_EveryRootOfThePolynomialInTIsAFamily()
        {
            var answer = Assert.IsType<Set.IndexedUnionf>("cos(3 * x / 2 + 1) - cos(x / 3) = 1/2".ToEntity().Solve("x"));
            var families = Assert.IsType<Set.FiniteSet>(answer.Body);
            Assert.Equal(18, families.Count);
            var period = 12 * System.Math.PI;
            var members = families.Select(family => family.Substitute(answer.Var, 0).EvalNumerical())
                .Where(value => System.Math.Abs(value.ImaginaryPart.EDecimal.ToDouble()) < 1e-20)
                .Select(value => value.RealPart.EDecimal.ToDouble())
                .Select(value => value - period * System.Math.Floor(value / period)).ToList();
            Assert.Equal(12, members.Count);
            foreach (var root in new[] { 3.3110686, 4.027287, 6.6039297, 9.102755, 10.556402, 12.88394,
                                         23.726466, 25.59883, 27.298323, 29.940257, 31.892267, 33.42345 })
                Assert.True(members.Any(member => System.Math.Abs(member - root) < 1e-5), $"{root} is missing from {answer}");
        }

        /// <summary>
        /// A root in <c>t</c> is one family in <c>x</c>, and every family's member at <c>n = 0</c>
        /// is a root. Past degree 32 the iteration that finds every root was not asked, and Newton's
        /// method answered 16 of 34; and a polynomial whose expansion holds only where <c>t</c> is
        /// not 0, which is how <c>t^17 (t^17 + t^(-17))</c> expands, was not read as one at all, and
        /// came back with 2 of 34.
        /// https://github.com/asc-community/AngouriMath/issues/2888
        /// </summary>
        [Theory]
        [InlineData("cos(3 * x / 2 + 1) - cos(x / 3) = 1/2", 18)]
        [InlineData("3 * sin(17/9 * x + 3) + 2 * sin(-11/9 * x + pi/3) = 0", 34)]
        [InlineData("-cos(-17/6 * x - 2) - sin(17/6 * x) + 3 * cos(-13/6 * x + pi/3) = 0", 34)]
        public void Issue2888_EachRootInTIsAFamily(string equation, int families)
        {
            var answer = Assert.IsType<Set.IndexedUnionf>(equation.ToEntity().Solve("x"));
            var members = Assert.IsType<Set.FiniteSet>(answer.Body);
            Assert.Equal(families, members.Count);
            var difference = equation.ToEntity() is Equalsf(var left, var right) ? left - right : equation.ToEntity();
            foreach (var member in members)
            {
                var value = difference.Substitute("x", member.Substitute(answer.Var, 0)).EvalNumerical();
                Assert.True(value.Abs().EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1e-30")) < 0, $"{member} leaves {value}");
            }
        }

        /// <summary>
        /// The polynomial in <c>t</c> itself, as it is written and with its negative powers cleared:
        /// every one of its 18 roots, where Newton's method answered 17 and 8 of them.
        /// https://github.com/asc-community/AngouriMath/issues/2888
        /// </summary>
        [Theory]
        [InlineData("(e^i * t^9 + e^(-i) * t^(-9)) / 2 - (t^2 + t^(-2)) / 2 - 1/2 = 0")]
        [InlineData("e^i * t^18 - t^11 - t^9 - t^7 + e^(-i) = 0")]
        public void Issue2888_EveryRootOfAPolynomialWithInexactComplexCoefficients(string equation)
        {
            var roots = Assert.IsType<Set.FiniteSet>(equation.ToEntity().Solve("t"));
            Assert.Equal(18, roots.Count);
            var difference = equation.ToEntity() is Equalsf(var left, var right) ? left - right : equation.ToEntity();
            foreach (var root in roots)
            {
                var value = difference.Substitute("t", root).EvalNumerical();
                Assert.True(value.Abs().EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1e-30")) < 0, $"{root} leaves {value}");
            }
        }

        // The whole number of a period was left in the answer as n_1, a letter that is not in the equation.
        [Theory]
        [InlineData("sin(x + a*sin(x)) = 1", "{ x : x + a * sin(x) = pi / 2 + 2 * pi * n }", "n")]
        [InlineData("sin(x + n*sin(x)) = 1", "{ x : x + n * sin(x) = pi / 2 + 2 * pi * m }", "m")]
        [InlineData("cos(a*x + e^x) = 0", "{ x : a * x + e ^ x = pi / 2 + 2 * pi * n or a * x + e ^ x = -pi / 2 + 2 * pi * n }", "n")]
        [InlineData("e^(x + a*sin(x)) = 1", "{ x : x + a * sin(x) = 2 * pi * i * n }", "n")]
        public void AnUnsolvedFamilyBindsItsWholeNumber(string equation, string body, string index)
        {
            var family = Assert.IsType<Set.IndexedUnionf>(equation.Solve("x"));
            Assert.Equal(body, family.Body.Stringize());
            Assert.Equal(index, family.Var.Stringize());
            Assert.Equal(MathS.Sets.Z, family.Over);
        }

        // With 0 for a it is sin(x) = 1.
        [Fact]
        public void AMemberOfAnUnsolvedFamily()
        {
            var answer = Assert.IsAssignableFrom<Set>("sin(x + a*sin(x)) = 1".Solve("x").Substitute("a", 0).Evaled);
            Assert.True(answer.TryContains("5*pi/2", out var contains) && contains);
        }
    }
}
