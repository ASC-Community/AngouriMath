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
    /// Over the reals a root written in Ferrari's or Cardano's radicals that is not real is not answered:
    /// <c>sqrt(-3 + 2x) - sqrt(3 + 5x + x^2) = -1</c> was answered with two roots worth
    /// <c>-0.256 -+ 1.640i</c>. Each takes the square root of a number that is <c>-10.755</c>, reached
    /// through complex cube roots, so its interval crossed the negative real axis and the root was not
    /// decided. A real root written through complex radicals, as each root of <c>x^3 - 3x + 1</c> is,
    /// is kept.
    /// https://github.com/asc-community/AngouriMath/issues/2891
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsARootNotRealInRadicalsTest
    {
        private static Set OverTheReals(string equation)
        {
            using (MathS.Settings.Codomain.Set(Domain.Real))
                return equation.ToEntity().Solve("x");
        }

        [Theory]
        [InlineData("sqrt(-3 + 2 * x) - sqrt(3 + 5 * x + x^2) = -1")]
        public void Issue2891_HasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        /// <summary>Over the complex numbers the two roots are kept.</summary>
        [Fact]
        public void Issue2891_OverTheComplexNumbersTheRootsAreKept()
        {
            var roots = Assert.IsType<FiniteSet>("sqrt(-3 + 2 * x) - sqrt(3 + 5 * x + x^2) = -1".ToEntity().Solve("x"));
            Assert.Equal(2, roots.Count);
            Assert.All(roots, root => Assert.True(
                (root.Evaled is Number.Complex value) && System.Math.Abs(value.ImaginaryPart.AsDouble()) > 1.6));
        }

        /// <summary>
        /// Real roots written through the square root of a negative number and complex cube roots, the
        /// three of casus irreducibilis among them, are kept, with rational coefficients and without.
        /// </summary>
        [Theory]
        [InlineData("x^3 - 3 * x + 1 = 0", 3)]
        [InlineData("x^3 - 3 * sqrt(2) * x + 1 = 0", 3)]
        [InlineData("x^3 - 7 * x + 7 = 0", 3)]
        [InlineData("x^3 - 3 * x + 4 = 0", 1)]
        // (x^2 + sqrt(2) x - 3)(x^2 - sqrt(3) x - 2): four real roots, by Ferrari's formula.
        [InlineData("x^4 + (sqrt(2) - sqrt(3)) * x^3 + (-sqrt(6) - 5) * x^2 + (3 * sqrt(3) - 2 * sqrt(2)) * x + 6 = 0", 4)]
        // (x^2 + 2x + 1 + 10^-80)(x^2 - sqrt(3) x - 5): the roots -1 -+ 10^-40 i are not real, and are
        // told from the axis in twice the digits.
        [InlineData("x^4 + (2 - sqrt(3)) * x^3 + (-4 - 2 * sqrt(3) + 10^(-80)) * x^2 + (-10 - sqrt(3) * (1 + 10^(-80))) * x - 5 * (1 + 10^(-80)) = 0", 2)]
        public void Issue2891_ARealRootIsKept(string equation, int count)
        {
            var roots = Assert.IsType<FiniteSet>(OverTheReals(equation));
            Assert.Equal(count, roots.Count);
            Assert.All(roots, root => Assert.IsAssignableFrom<Number.Real>(root.Evaled));
        }

        /// <summary>
        /// A root whose imaginary part is smaller than a hundred digits resolve, where no count of the real
        /// roots checks what is kept, is not answered over the reals: its interval holds 0 in a hundred
        /// digits and leaves it out in more. The real roots beside it are kept.
        /// </summary>
        [Theory]
        // sqrt(2) -+ 10^-150 i.
        [InlineData("x^2 - 2 * sqrt(2) * x + 2 + 10^(-300) = 0", new string[0])]
        // -sqrt(2), and a pair 1/sqrt(2) -+ 4.1e-121 i.
        [InlineData("x^3 - 3/2 * x + (2 + 10^(-240)) / (2 * sqrt(2)) = 0", new[] { "-sqrt(2)" })]
        // (x - sqrt(2)) ((x - sqrt(2))^2 + 10^-300): sqrt(2), and sqrt(2) -+ 10^-150 i.
        [InlineData("x^3 - 3 * sqrt(2) * x^2 + (6 + 10^(-300)) * x - 2 * sqrt(2) - 10^(-300) * sqrt(2) = 0", new[] { "sqrt(2)" })]
        // x^2 - 2 sqrt(2) x + 2 + 10^-300 = 0 once squared.
        [InlineData("sqrt(x^2 + 2) = sqrt(2 * sqrt(2) * x - 10^(-300))", new string[0])]
        // sqrt(2) -+ (sqrt(2) - 1)^300 i, about 10^-115 off the axis, with a power of powers each to the tenth
        // or less, whose size is read from its value.
        // https://github.com/asc-community/AngouriMath/issues/2891
        [InlineData("x^2 - 2 * sqrt(2) * x + 2 + (((sqrt(2) - 1)^10)^10)^6 = 0", new string[0])]
        // -sqrt(2), and a pair 1/sqrt(2) -+ 2e-129 i, with a product of powers each to the tenth or less, near 10^-257.
        [InlineData("x^3 - 3/2 * x + (2 + ((sqrt(2) - 1)^10)^10 * ((sqrt(3) - 1)^10)^10 * ((2 - sqrt(3))^10)^10 * ((sqrt(5) - 2)^10)^10 * ((pi - 3)^10)^10) / (2 * sqrt(2)) = 0", new[] { "-sqrt(2)" })]
        // The two real roots sqrt(2) -+ (sqrt(2) - 1)^300 are kept.
        [InlineData("x^2 - 2 * sqrt(2) * x + 2 - (((sqrt(2) - 1)^10)^10)^6 = 0", new[] { "sqrt(2)", "sqrt(2)" })]
        // sqrt(2) -+ 2.9e-137 i, off the axis by the square root of 1 - erf(25), near 8.3e-274: a sum of
        // ordinary numbers, whose size is read from an enclosure of it alone.
        // https://github.com/asc-community/AngouriMath/issues/2891
        [InlineData("x^2 - 2 * sqrt(2) * x + 2 + (1 - erf(25)) = 0", new string[0])]
        [InlineData("sqrt(x^2 + 2) = sqrt(2 * sqrt(2) * x - (1 - erf(25)))", new string[0])]
        // -sqrt(2), and a pair 1/sqrt(2) -+ 1.2e-137 i.
        [InlineData("x^3 - 3/2 * x + (2 + (1 - erf(25))) / (2 * sqrt(2)) = 0", new[] { "-sqrt(2)" })]
        // The two real roots sqrt(2) -+ 2.9e-137 are kept, and so is the double root of a sum that is 0.
        [InlineData("x^2 - 2 * sqrt(2) * x + 2 - (1 - erf(25)) = 0", new[] { "sqrt(2)", "sqrt(2)" })]
        [InlineData("x^2 - 2 * sqrt(2) * x + 2 + (arctan(2) + arctan(1/2) - pi/2) = 0", new[] { "sqrt(2)" })]
        // sqrt(2) -+ 8.1e-172 i: 1 - erf(28), near 6.6e-343, is past the digits an enclosure of erf(28) is
        // worked out to, and erf(28) was simplified to 1, so the equation was x^2 - 2 sqrt(2) x + 2 = 0.
        [InlineData("x^2 - 2 * sqrt(2) * x + 2 + (1 - erf(28)) = 0", new string[0])]
        [InlineData("sqrt(x^2 + 2) = sqrt(2 * sqrt(2) * x - (1 - erf(28)))", new string[0])]
        [InlineData("x^2 - 2 * sqrt(2) * x + 2 + (erf(28) - 1) = 0", new[] { "sqrt(2)", "sqrt(2)" })]
        [InlineData("x^2 - 2 * sqrt(3) * x + 3 + (erfc(-30) - 2) = 0", new[] { "sqrt(3)", "sqrt(3)" })]
        // -sqrt(2), and a pair 1/sqrt(2) -+ 2.1e-197 i; with the sign turned, three real roots.
        [InlineData("x^3 - 3/2 * x + (2 + (1 - erf(30))) / (2 * sqrt(2)) = 0", new[] { "-sqrt(2)" })]
        [InlineData("x^3 - 3/2 * x + (2 + (erf(30) - 1)) / (2 * sqrt(2)) = 0", new[] { "-sqrt(2)", "sqrt(2) / 2", "sqrt(2) / 2" })]
        // Ferrari's formula, 4 x^4 - 4 sqrt(2) x + 3 = 4 (x - 1/sqrt(2))^2 (x^2 + sqrt(2) x + 3/2) moved by d: a pair
        // 1/sqrt(2) -+ sqrt(d / 12) i, 2.4e-274 i for d = (1 - erf(25))^2 and 8.3e-138 i for d = 1 - erf(25), and real
        // for d below 0. The argument of the last square root was rounding, and each was answered { sqrt(2)/2 }.
        [InlineData("4 * x^4 - 4 * sqrt(2) * x + 3 + (1 - erf(25))^2 = 0", new string[0])]
        [InlineData("4 * x^4 - 4 * sqrt(2) * x + 3 + (1 - erf(15)) * (sqrt(2) - 1) = 0", new string[0])]
        [InlineData("4 * x^4 - 4 * sqrt(2) * x + 3 + (1 - erf(25)) * (sqrt(2) - 1) = 0", new string[0])]
        [InlineData("4 * x^4 - 4 * sqrt(2) * x + 3 + (1 - erf(25)) = 0", new string[0])]
        [InlineData("4 * x^4 - 4 * sqrt(2) * x + 3 - (1 - erf(25))^2 = 0", new[] { "sqrt(2) / 2", "sqrt(2) / 2" })]
        public void Issue2891_ARootJustOffTheAxisIsNotReal(string equation, string[] expected)
        {
            var roots = Assert.IsType<FiniteSet>(OverTheReals(equation));
            Assert.Equal(expected.Length, roots.Count);
            foreach (var root in expected)
                Assert.Contains(roots, found => found.Evaled is Number.Real value
                    && ((Entity)value - root).Evaled is Number.Real difference
                    && difference.Abs().EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-50")) < 0);
        }

        /// <summary>
        /// A quartic with a term whose coefficient is 0 only because rounding made it so is another quartic without that
        /// term, and is left unsolved rather than answered as that other one, by whichever route reaches it.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        [Theory]
        // 4 (x - 1/sqrt(2)) (x - 1/sqrt(2) - (1 - erf(25))) (x^2 + sqrt(2) x + 3/2) written out: the coefficient of x^3,
        // -4 (1 - erf(25)), was 0, and the quartic without it has no real root where this one has two.
        [InlineData("4 * x^4 + (4 * sqrt(2) + (-(2 * (sqrt(2)/2) + (1 - erf(25)))) * 4) * x^3 + (6 + (-(2 * (sqrt(2)/2) + (1 - erf(25)))) * (4 * sqrt(2)) + ((sqrt(2)/2) * ((sqrt(2)/2) + (1 - erf(25)))) * 4) * x^2 + ((-(2 * (sqrt(2)/2) + (1 - erf(25)))) * (6) + ((sqrt(2)/2) * ((sqrt(2)/2) + (1 - erf(25)))) * (4 * sqrt(2))) * x + (((sqrt(2)/2) * ((sqrt(2)/2) + (1 - erf(25)))) * (6)) = 0")]
        // 4 (x^2 + sqrt(2) x + 3/2) (x^2 - sqrt(2) x + 1/2 + c^2), c = (1 - erf(15)) (sqrt(2) - 1), written out: no real
        // root, and the coefficient of x^2, 4 c^2, was 0.
        [InlineData("4 * x^4 + (4 * sqrt(2) + (-2 * (sqrt(2)/2)) * 4) * x^3 + (6 + (-2 * (sqrt(2)/2)) * (4 * sqrt(2)) + (((sqrt(2)/2)^2 + ((1 - erf(15)) * (sqrt(2) - 1))^2)) * 4) * x^2 + ((-2 * (sqrt(2)/2)) * (6) + (((sqrt(2)/2)^2 + ((1 - erf(15)) * (sqrt(2) - 1))^2)) * (4 * sqrt(2))) * x + ((((sqrt(2)/2)^2 + ((1 - erf(15)) * (sqrt(2) - 1))^2)) * (6)) = 0")]
        // (x - sqrt(3)) (x - sqrt(3) - (1 - erf(25))) (x^2 - 3) written out: real roots only, and the coefficient of x^2,
        // sqrt(3) (1 - erf(25)), was 0, so that two roots were written sqrt(3) -+ 9.3 10^(-92) i and dropped.
        [InlineData("1 * x^4 + (0 + (-(2 * (sqrt(3)) + (1 - erf(25)))) * 1) * x^3 + (-3 + (-(2 * (sqrt(3)) + (1 - erf(25)))) * (0) + ((sqrt(3)) * ((sqrt(3)) + (1 - erf(25)))) * 1) * x^2 + ((-(2 * (sqrt(3)) + (1 - erf(25)))) * (-3) + ((sqrt(3)) * ((sqrt(3)) + (1 - erf(25)))) * (0)) * x + (((sqrt(3)) * ((sqrt(3)) + (1 - erf(25)))) * (-3)) = 0")]
        // x (x + 1 - erf(25)): 0 and erf(25) - 1, of which the second was dropped.
        [InlineData("x^2 + (1 - erf(25)) * x = 0")]
        public void Issue2891_ARoundedAwayTermIsNotAnswered(string equation)
            => Assert.IsNotType<FiniteSet>(OverTheReals(equation));

        /// <summary>
        /// An error function of a real number is strictly between -1 and 1, and is not simplified onto either: <c>erf(28)</c>
        /// is <c>1 - 6.6e-343</c>, which the enclosures of it to the digits they take could not tell from 1, where one of
        /// <c>erfc(28)</c> tells its distance from 1 from 0.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        [Theory]
        [InlineData("erf(28)")]
        [InlineData("1 - erf(28)")]
        [InlineData("2 + (1 - erf(28))")]
        [InlineData("4 * erf(40) - 4")]
        [InlineData("erf(-33) + 1")]
        [InlineData("erfc(-30) - 2")]
        public void Issue2891_AnErrorFunctionIsNotSimplifiedOntoItsLimit(string expression)
        {
            var simplified = expression.ToEntity().InnerSimplified;
            Assert.IsNotType<Number.Integer>(simplified);
            Assert.Contains(simplified.Nodes, node => node is Erff or Erfcf);
        }

        /// <summary>
        /// Over the complex numbers the four roots of a quartic with a pair <c>1/sqrt(2) -+ 2.4e-274 i</c>: the constant
        /// term <c>(3 + (1 - erf(25))^2) / 4</c> was simplified to <c>3/4</c>, and the pair answered as the one root
        /// <c>sqrt(2)/2</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        [Fact]
        public void Issue2891_AQuarticWithAPairJustOffTheAxisHasFourRoots()
        {
            var roots = Assert.IsType<FiniteSet>("4 * x^4 - 4 * sqrt(2) * x + 3 + (1 - erf(25))^2 = 0".ToEntity().Solve("x"));
            Assert.Equal(4, roots.Count);
            var offTheAxis = roots.Select(root => Assert.IsType<Number.Complex>(root.Evaled))
                .Where(value => value.RealPart.EDecimal.Sign > 0).ToList();
            Assert.Equal(2, offTheAxis.Count);
            foreach (var value in offTheAxis)
                Assert.Equal("2.39605343415", value.ImaginaryPart.EDecimal.Abs().ToString().Substring(0, 13));
        }

        /// <summary>
        /// <c>(x - r)^2 (x^2 + x + 1) + t</c> written out, <c>r = sqrt(2)/2</c> and <c>t</c> a tail of an error function,
        /// is positive at every real x. The pair <c>r -+ i sqrt(t / (r^2 + r + 1))</c> was answered as the real root
        /// <c>sqrt(2)/2</c>: the quartic's discriminant, which decides whether the pair is real, passed the cap on
        /// expansion before its terms near 1 cancelled, and evaluated to rounding.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        [Theory]
        [InlineData("1 * x^4 + (1 - 2 * (sqrt(2)/2) * 1) * x^3 + (1 - 2 * (sqrt(2)/2) * (1) + (sqrt(2)/2)^2 * 1) * x^2 + ((sqrt(2)/2)^2 * (1) - 2 * (sqrt(2)/2) * (1)) * x + ((sqrt(2)/2)^2 * (1) + (1 - erf(15))) = 0")]
        [InlineData("1 * x^4 + (1 - 2 * (sqrt(3)) * 1) * x^3 + (1 - 2 * (sqrt(3)) * (1) + (sqrt(3))^2 * 1) * x^2 + ((sqrt(3))^2 * (1) - 2 * (sqrt(3)) * (1)) * x + ((sqrt(3))^2 * (1) + (1 - erf(25))^2) = 0")]
        public void Issue2891_APairJustOffTheAxisIsNotADoubleRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        /// <summary>
        /// <c>(x - r)(x - r - d)(x^2 + x + 1)</c> written out, <c>r = sqrt(2)/2</c> and <c>d = 1 - erf(25)</c>, near
        /// <c>8.3 10^(-274)</c>, has the two real roots <c>r</c> and <c>r + d</c>, and was answered with one: read past
        /// its cancellation, the discriminant of the quartic tells them apart. Evaluated to 800 digits, the two answered
        /// are <c>r</c> and <c>r + d</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        [Fact]
        public void Issue2891_TwoRealRootsCloseTogetherAreBothAnswered()
        {
            var roots = Assert.IsType<FiniteSet>(OverTheReals("1 * x^4 + (1 + (-(2 * (sqrt(2)/2) + (1 - erf(25)))) * 1) * x^3 + (1 + (-(2 * (sqrt(2)/2) + (1 - erf(25)))) * (1) + ((sqrt(2)/2) * ((sqrt(2)/2) + (1 - erf(25)))) * 1) * x^2 + ((-(2 * (sqrt(2)/2) + (1 - erf(25)))) * (1) + ((sqrt(2)/2) * ((sqrt(2)/2) + (1 - erf(25)))) * (1)) * x + (((sqrt(2)/2) * ((sqrt(2)/2) + (1 - erf(25)))) * (1)) = 0"));
            Assert.Equal(2, roots.Count);
            // The roots are written with terms that cancel to d^2, near 10^(-547), so they are evaluated to 800 digits.
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(PeterO.Numbers.EContext.ForPrecision(800).WithExponentRange(-100000, 100000));
            PeterO.Numbers.EDecimal Value(Entity number) => Assert.IsAssignableFrom<Number.Complex>(number.EvalNumerical()).RealPart.EDecimal;
            var values = roots.Select(Value).OrderBy(value => value).ToList();
            var (r, d) = (Value("sqrt(2) / 2"), Value("1 - erf(25)"));
            var near = PeterO.Numbers.EDecimal.FromString("1E-600");
            Assert.True(values[0].Subtract(r).Abs().CompareTo(near) < 0);
            Assert.True(values[1].Subtract(r).Subtract(d).Abs().CompareTo(near) < 0);
        }

        /// <summary>
        /// <c>(x - sqrt(3))^3 (x + sqrt(3)) - pi 10^(-200)</c> written out has two real roots, near <c>-sqrt(3)</c> and
        /// <c>sqrt(3) + 2.1 10^(-67)</c>, and was answered <c>{ }</c>: with the three roots near <c>sqrt(3)</c> read
        /// exactly, the sum of Ferrari's resolvent with the square root's sign taken cancelled to 0, and was divided by.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        [Fact]
        public void Issue2891_ATripleRootPerturbedKeepsItsRealRoots()
        {
            var roots = Assert.IsType<FiniteSet>(OverTheReals("1 * x^4 + (0 - 2 * (sqrt(3)) * 1) * x^3 + (-3 - 2 * (sqrt(3)) * (0) + (sqrt(3))^2 * 1) * x^2 + ((sqrt(3))^2 * (0) - 2 * (sqrt(3)) * (-3)) * x + ((sqrt(3))^2 * (-3) + -pi * 10^(-200)) = 0"));
            Assert.Equal(2, roots.Count);
            Assert.Contains(roots, root => root.EvalNumerical() is Number.Real value && value.EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("-1.7320508075688772")) < 0);
            Assert.Contains(roots, root => root.EvalNumerical() is Number.Real value && value.EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1.7320508075688772")) > 0);
        }

        /// <summary>
        /// A number within a tail of an error function near its limit of a rational is not simplified onto the rational:
        /// <c>(3 + (1 - erf(25))^2) / 4</c> is <c>3/4 + 1.7 10^(-547)</c>, and the root of Ferrari's resolvent for
        /// <c>4 x^4 - 4 sqrt(2) x + 3 + (1 - erf(25)) (sqrt(2) - 1) = 0</c>, below, is <c>1 + 3.8 10^(-275)</c>. Each was.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        [Theory]
        [InlineData("(3 + (1 - erf(25))^2) / 4")]
        [InlineData("(1/8 + sqrt(1/64 - ((3 + (1 - erf(25)) * (sqrt(2) - 1)) / 4)^3 / 27))^(1/3) + (3 + (1 - erf(25)) * (sqrt(2) - 1)) / 4 / (3 * (1/8 + sqrt(1/64 - ((3 + (1 - erf(25)) * (sqrt(2) - 1)) / 4)^3 / 27))^(1/3))")]
        public void Issue2891_ATailInAProductIsNotSimplifiedAway(string expression)
            => Assert.IsNotType<Number.Rational>(expression.ToEntity().InnerSimplified);
    }
}
