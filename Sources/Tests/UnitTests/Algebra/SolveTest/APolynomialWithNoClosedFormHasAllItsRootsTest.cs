//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// A polynomial with rational coefficients and no roots in closed form has all its roots, found
    /// by the Durand-Kerner iteration, and is not first written in x to the least of its powers,
    /// which lost roots of its own. Newton's method was started inside a bounded region and
    /// answered the roots it found there as though they were all: <c>x^5 - 30x^4 + 1 = 0</c> has three
    /// real roots, one of them near 30, and two off the real line, and was answered with one of them.
    /// Found following an equation in <c>x^(1/3)</c> that cubes to a polynomial of degree 7 with a
    /// root near 23; no issue was filed.
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class APolynomialWithNoClosedFormHasAllItsRootsTest
    {
        [Theory]
        [InlineData("x^5 - 30x^4 + 1", 5, "29.9")]
        [InlineData("x^7 - 30x^6 + 1", 7, "29.9")]
        [InlineData("x^7 - 5x^6 + 1", 7, "4.9")]
        [InlineData("(x^2 + 3)^3 * x - (3x^2 - 3x + 1)^3", 7, "23.3")]
        public void EveryRootIsThere(string polynomial, int degree, string farRoot)
        {
            var roots = Assert.IsType<Set.FiniteSet>($"{polynomial} = 0".ToEntity().Solve("x"));
            Assert.Equal(degree, roots.Count);
            foreach (var root in roots)
            {
                var at = root.EvalNumerical();
                var size = EDecimal.Max(EDecimal.One, Complex.Abs(at).EDecimal);
                var residual = Complex.Abs(polynomial.ToEntity().Substitute("x", at).EvalNumerical()).EDecimal;
                Assert.True(residual.CompareTo(EDecimal.FromString("1E-17").Multiply(size.Pow(degree))) < 0,
                    $"{root} leaves {residual}");
            }
            Assert.Contains(roots, root => root.EvalNumerical() is Real real && real.EDecimal.CompareTo(EDecimal.FromString(farRoot)) > 0);
        }

        /// <summary>
        /// An equation in powers of x is solved through x to the greatest common divisor of the
        /// powers. Through the least of them, x^4 - 3x^(5/2) + 2 was written in t = x^(5/2) with
        /// x^4 as t^(8/5), which is not x^4 off the positive reals, and two of its four roots were lost.
        /// </summary>
        [Fact]
        public void AnEquationInPowersIsSolvedThroughTheirCommonDivisor()
        {
            var roots = Assert.IsType<Set.FiniteSet>("x^4 - 3*x^(5/2) + 2 = 0".ToEntity().Solve("x"));
            Assert.Equal(4, roots.Count);
            foreach (var root in roots)
            {
                var residual = Complex.Abs("x^4 - 3*x^(5/2) + 2".ToEntity().Substitute("x", root.EvalNumerical()).EvalNumerical()).EDecimal;
                Assert.True(residual.CompareTo(EDecimal.FromString("1E-20")) < 0, $"{root} leaves {residual}");
            }
        }

        /// <summary>Where the polynomial has a closed form, it is still answered in it.</summary>
        [Fact]
        public void APolynomialInACubeIsStillExact()
        {
            var roots = Assert.IsType<Set.FiniteSet>("x^6 + x^3 + 1 = 0".ToEntity().Solve("x"));
            Assert.Equal(6, roots.Count);
            Assert.All(roots, root => Assert.True(root.Nodes.OfType<Complex>().All(number => number.RealPart is Rational && number.ImaginaryPart is Rational),
                $"{root} is in decimals"));
        }

        /// <summary>
        /// The distinct roots of random nested polynomials with whole coefficients, and how many of them are real, as
        /// SymPy counts them: the degree of the square-free part, and <c>count_roots</c>. The iteration that finds all
        /// the roots of a polynomial at once came to rest a little above its tolerance and answered nothing, and the
        /// polynomial, whose expansion is refused for its terms, was not known to have more roots than Newton's method
        /// found: 14 of the 16 of the second, 2 of the 24 of the one before the last.
        /// </summary>
        [Theory]
        [InlineData("((((3 - x)^2 - x)^2 - x)^2 - x)^2 - x", 16, 14)]
        [InlineData("((((4 - x)^2 - x)^2 - x)^2 - x)^2 - x", 16, 16)]
        [InlineData("((((5 - x)^2 - x)^2 - x)^2 - x)^2 - x", 16, 16)]
        [InlineData("(((2 - x)^3 - x - 4)^4 - x)^2 - x", 24, 2)]
        [InlineData("(((-3 - x)^4 - x^2)^2 - x)^3 - 4x", 24, 0)]
        [InlineData("((((5 - x)^2 - x)^2 + x)^2 + 1)^2 + x", 16, 0)]
        [InlineData("((((4 - x)^2 - x - 5)^2 + 2x)^2 + x)^2 + x", 16, 0)]
        [InlineData("(((-3 - x)^3 - 2x^3 + 5)^2 + 2x^3 - 2)^4 + 3x", 24, 4)]
        [InlineData("(((-5 - x)^3 - x)^4 - x + 4)^2 - x", 24, 0)]
        [InlineData("(((-2 - x)^3 - x + 2)^4 - x^2)^2 - x - 4", 24, 2)]
        public void ANestedPolynomialHasAllItsRoots(string polynomial, int distinct, int real)
        {
            AreRoots(polynomial, distinct, RootsOver(Domain.Complex, polynomial));
            var line = RootsOver(Domain.Real, polynomial);
            AreRoots(polynomial, real, line);
            Assert.All(line, root => Assert.IsAssignableFrom<Real>(root.EvalNumerical()));
        }

        /// <summary>The same polynomial written out, which was not answered in a hundred seconds.</summary>
        [Fact]
        public void ANestedPolynomialWrittenOutHasTheSameRoots()
        {
            const string nested = "((((4 - x)^2 - x)^2 - x)^2 - x)^2 - x";
            var roots = RootsOver(Domain.Complex, nested);
            var expanded = "x^16 - 72x^15 + 2396x^14 - 48892x^13 + 684382x^12 - 6964980x^11 + 53287730x^10 - 312539102x^9 + 1419811525x^8"
                + " - 5011645676x^7 + 13698766938x^6 - 28691907662x^5 + 45148155589x^4 - 51607622786x^3 + 40425391105x^2 - 19394592769x + 4294967296";
            AreRoots(nested, 16, RootsOver(Domain.Complex, expanded));
            foreach (var missing in new[] { "2.0628871140676469189", "7.2026362387111333214" })
                Assert.Contains(roots, root => root.EvalNumerical() is Real { EDecimal: var value }
                    && value.Subtract(EDecimal.FromString(missing)).Abs().CompareTo(EDecimal.FromString("1E-18")) < 0);
        }

        /// <summary>
        /// With other constants than whole numbers in it, with a quotient beside it, and past the degree the exact route
        /// takes, the polynomial is read as it is written, and has all its roots as well.
        /// </summary>
        [Theory]
        [InlineData("((((sqrt(2) - x)^2 - x)^2 - x)^2 - x)^2 - x", 16)]
        [InlineData("((((pi - x)^2 - x)^2 - x)^2 - x)^2 - x", 16)]
        [InlineData("(((1 + i - x)^3 - x)^3 - x)^2 - x", 18)]
        [InlineData("(((2 - x)^3 - x - 4)^4 - x)^2 - x + 1/x", 25)]
        [InlineData("(((2 - x)^3 - x - 4)^4 - x)^2 - x + 1/(x - sqrt(2))", 25)]
        [InlineData("(((2 - x^2)^3 - x^2 - 4)^4 - x^2)^2 - x^2", 48)]
        public void APolynomialWithOtherConstantsOrAQuotientHasAllItsRoots(string equation, int distinct)
            => AreRoots(equation, distinct, RootsOver(Domain.Complex, equation));

        /// <summary>A polynomial in <c>e^x</c> has a family of roots for each root of the polynomial, none of which is 0 here.</summary>
        [Fact]
        public void APolynomialInAnExponentialHasAFamilyForEachOfItsRoots()
        {
            var answer = Assert.IsType<Set.IndexedUnionf>("(((2 - e^x)^3 - e^x - 4)^4 - e^x)^2 - e^x = 0".ToEntity().Solve("x"));
            Assert.Equal(24, Assert.IsType<Set.FiniteSet>(answer.Body).Count);
        }

        /// <summary>
        /// Coefficients that are not real leave an imaginary part of rounding on a real root, 1 + 1.2 10^-220 i for 1, and the
        /// root was dropped over the reals.
        /// </summary>
        [Theory]
        [InlineData("((x - 1) * (x + 2) + (x - 1)^3)^7 + i * (x - 1) * (x + 3)", "1")]
        [InlineData("(((x - 1)^3 + x - 1)^3 + x - 1)^3 + i * (x - 1)", "1")]
        [InlineData("(((x - 3)^2 + x - 3)^4 + x - 3)^3 + i * (x - 3)", "3")]
        [InlineData("(((e^x - 1)^3 + e^x - 1)^3 + e^x - 1)^3 + pi * i * (e^x - 1)", "0")]
        [InlineData("x^6 - pi * i * x^5 - x^2 + (pi * i - 1) * x + pi * i", "1.1673039782614186843")]
        public void ARealRootOfAPolynomialThatIsNotRealIsReal(string polynomial, string root)
        {
            var value = Assert.IsAssignableFrom<Real>(Assert.Single(RootsOver(Domain.Real, polynomial)).EvalNumerical());
            Assert.True(value.EDecimal.Subtract(EDecimal.FromString(root)).Abs().CompareTo(EDecimal.FromString("1E-18")) < 0, value.Stringize());
        }

        /// <summary>
        /// And a real part of rounding on an imaginary root: 1.1673 i of the first was lost where the quotient is checked.
        /// </summary>
        [Theory]
        [InlineData("(x^5 - x - i) / (x - 2)", 5)]
        [InlineData("(x^7 + pi * x^5 - x^3 - pi * x - x^2 - pi) / (x^2 + 3)", 7)]
        [InlineData("(x^19 - x - i) / (x - 2)", 19)]
        public void AnImaginaryRootOfAQuotientIsThere(string equation, int distinct)
            => AreRoots(equation, distinct, RootsOver(Domain.Complex, equation));

        /// <summary><c>(x - c) (x^5 - x - sqrt(2))</c> with <c>c = 1 + 10^-40 i</c>: that part is no rounding, and c is not real.</summary>
        [Fact]
        public void ASmallImaginaryPartThatIsThereStays()
        {
            const string polynomial = "x^6 - (1 + i / 10^40) * x^5 - x^2 + (1 + i / 10^40 - sqrt(2)) * x + (1 + i / 10^40) * sqrt(2)";
            var roots = RootsOver(Domain.Complex, polynomial);
            AreRoots(polynomial, 6, roots);
            Assert.Contains(roots, root => root.EvalNumerical() is { ImaginaryPart.EDecimal: var part }
                && part.Subtract(EDecimal.FromString("1E-40")).Abs().CompareTo(EDecimal.FromString("1E-60")) < 0);
            Assert.Single(RootsOver(Domain.Real, polynomial));
        }

        /// <summary>
        /// Where the roots of a polynomial of high degree are not all found, an equation is still answered: it can have few roots
        /// for them. <c>x^(113/100) + sqrt(x) = 4</c> is of degree 113 in <c>x^(1/100)</c>, and one of those 113 is on the
        /// branch that <c>x^(1/100)</c> has; and few roots are real.
        /// </summary>
        [Theory]
        [InlineData(Domain.Complex, "x^1.13 + sqrt(x) - 4", 1)]
        [InlineData(Domain.Complex, "x^0.87 + x - 10", 1)]
        [InlineData(Domain.Complex, "x^1.07 + x^0.5 - 100", 1)]
        [InlineData(Domain.Complex, "x + x^(1/70) - 3", 1)]
        [InlineData(Domain.Real, "(x^2 + x + 1)^70 - x - 5", 2)]
        [InlineData(Domain.Real, "((x - 1) * (x + 2))^40 + x - 3", 4)]
        [InlineData(Domain.Real, "(x + sqrt(x) + 1)^70 - sqrt(x) - 5", 1)]
        [InlineData(Domain.Real, "x^35 + sqrt(x) - 3", 1)]
        [InlineData(Domain.Real, "e^(70x) + e^x - 3", 1)]
        [InlineData(Domain.Real, "x^70 - x - 1/(x^2 + 1)", 2)]
        public void AnEquationWithFewRootsKeepsThem(Domain domain, string equation, int distinct)
            => AreRoots(equation, distinct, RootsOver(domain, equation), "1E-15");

        /// <summary>The same for a polynomial in a sine, over the reals: a family for each arcsine, and one for the other angle.</summary>
        [Theory]
        [InlineData("sin(x)^70 + sin(x) + 1 + 1/(sin(x) - 3)", 4)]
        [InlineData("sin(x)^80 - sin(x) - 1/3 - 1/(sin(x) - 4)", 3)]
        [InlineData("(sin(x)^2 + sin(x) + 1)^70 - sin(x) - 5", 2)]
        public void AnEquationInASineKeepsItsFamilies(string equation, int families)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var answer = Assert.IsType<Set.IndexedUnionf>($"{equation} = 0".ToEntity().Solve("x"));
            Assert.Equal(families, Assert.IsType<Set.FiniteSet>(answer.Body).Count);
        }

        /// <summary>
        /// The root 0 of a polynomial that has x as a factor, written nested or multiplied out. The iteration came to
        /// 2.7 10^-1313 for it, at which every term is as small as the next, and that was read as no root.
        /// </summary>
        [Theory]
        [InlineData(Domain.Complex, "((((4 - x)^2 - x)^2 - x)^2 - x)^2 * x - x", 17)]
        [InlineData(Domain.Complex, "x * ((((4 - x)^2 - x)^2 - x)^2 - x)^2 + x", 17)]
        [InlineData(Domain.Complex, "x^2 * ((((4 - x)^2 - x)^2 - x)^2 - x)^2 - 3 * x^2", 17)]
        [InlineData(Domain.Complex, "x * ((((4 - x)^2 - x)^2 - x)^2 - x)^2 - 3 * x * (x - 1)", 17)]
        [InlineData(Domain.Complex, "((((((4 - x)^2 - x)^2 - x)^2 - x)^2 - x) * x + pi * x)", 17)]
        [InlineData(Domain.Complex, "x * (((x^2 + 1/2 * x + 3)^2 + (1 + i) * x)^5 - e * x) + sqrt(2) * x", 21)]
        [InlineData(Domain.Complex, "x * (((x^2 + pi * x + pi)^2 + i * x)^2 + (1 + i) * x)^3 - 2 * x * (x - i)", 25)]
        [InlineData(Domain.Complex, "(x - 1) * (x - 2) * (x - 3) * (x - 4) * (x + 1) * (x + 2) * (x + 3) * (x + 4) * (x + 5) * (x + 6) * x * (x^5 - 2/9) - 8/5 * x", 16)]
        [InlineData(Domain.Complex, "((((x^2 - 2x)^2 - 2x)^2 - 2x)^2 - 2x)^2 - 2x", 32)]
        [InlineData(Domain.Real, "((((4 - x)^2 - x)^2 - x)^2 - x)^2 * x - x", 17)]
        [InlineData(Domain.Real, "(((x^2 + sqrt(2))^2 + x)^2 + x)^3 * x + x", 1)]
        [InlineData(Domain.Real, "(((x^2 + sqrt(2) * x + 3)^2 + x)^2 + x)^3 * x + x", 1)]
        [InlineData(Domain.Real, "(((x^2 + pi * x + 3)^2 + x)^2 + x)^3 * x + x", 3)]
        [InlineData(Domain.Real, "(((x^2 + pi * x + 5)^2 + x)^2 + 1)^3 * x + x", 1)]
        [InlineData(Domain.Real, "x * (((x^2 + pi * x + 5)^2 + x)^2 + x)^3 + x", 1)]
        [InlineData(Domain.Real, "(((x^2 + pi * x + 5)^2 + x)^2 + x)^2 * x + x", 1)]
        [InlineData(Domain.Real, "((x^2 + pi * x + 5)^2 + x)^5 * x + x", 1)]
        [InlineData(Domain.Real, "((((x^2 + 2)^2 + x)^2 + x)^2 + x)^2 * x + x", 1)]
        [InlineData(Domain.Real, "(((x^2 + x + 3)^2 + x)^2 + x)^3 * x + x", 1)]
        [InlineData(Domain.Real, "x * ((((3 - x)^2 + x)^2 + x)^2 + x)^2 + x", 1)]
        [InlineData(Domain.Real, "((x^2 + sqrt(2) * x + pi)^4 + x)^3 * x + x", 1)]
        [InlineData(Domain.Real, "x * ((((sqrt(2) - x)^2 - x)^2 - x)^2 - x)^2 - x", 11)]
        public void ThePolynomialHasTheRootZeroExactly(Domain domain, string polynomial, int distinct)
        {
            var roots = RootsOver(domain, polynomial);
            AreRoots(polynomial, distinct, roots);
            Assert.Contains(roots, root => root is Integer { IsZero: true });
        }

        /// <summary>And in a statement with another condition beside the equation.</summary>
        [Theory]
        [InlineData("((((x^2 + 2)^2 + x)^2 + x)^2 + x)^2 * x + x = 0 and x < 1", "{ 0 }")]
        [InlineData("((((x^2 + 2)^2 + x)^2 + x)^2 + x)^2 * x + x = 0 or x = 7", "{ 0, 7 }")]
        [InlineData("(((x^2 + x + 3)^2 + x)^2 + x)^3 * x + x = 0 and x >= 0", "{ 0 }")]
        public void TheRootZeroIsThereBesideAnotherCondition(string statement, string roots)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal(roots.ToEntity(), statement.ToEntity().Solve("x").InnerSimplified);
        }

        /// <summary>0 is a root of the Chebyshev and of the logistic map iterated, and not one where it is left out.</summary>
        [Theory]
        [InlineData("((((((((x - 2)^2 - 4) - 2)^2 - 4) - 2)^2 - 4) - 2)^2 - 4) - x = 0 and not x = 0", 15)]
        [InlineData("1 - (1 - 2 * (1 - (1 - 2 * (1 - (1 - 2 * (1 - (1 - 2x)^2))^2))^2))^2 - x = 0 and not x = 0", 15)]
        [InlineData("1 - (1 - 2 * (1 - (1 - 2 * (1 - (1 - 2 * (1 - (1 - 2x)^2))^2))^2))^2 - x = 0 and x >= 0", 16)]
        public void ARootThatIsZeroIsNotANumberCloseToZero(string statement, int distinct)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal(distinct, Assert.IsType<Set.FiniteSet>(statement.ToEntity().Solve("x").InnerSimplified).Count);
        }

        /// <summary>
        /// (x - 1 - 10^-24) (x - 5) (x + 3 - i) (x + 1 - sqrt(2) i) (x - 2 - pi i) multiplied out, with fewer digits than the
        /// distance of a root from 1 asks for.
        /// </summary>
        [Theory]
        [InlineData(16)]
        [InlineData(20)]
        public void WithFewDigitsTheRootsAreStillThere(int digits)
        {
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(new EContext(digits, ERounding.HalfUp, -100, 1000, false));
            Entity product = 1;
            foreach (var root in new[] { "1 + 1/10^24", "5", "-3 + i", "-1 + sqrt(2) * i", "2 + pi * i" })
                product *= "x".ToEntity() - root.ToEntity();
            Assert.Equal(5, Assert.IsType<Set.FiniteSet>(product.Expand().InnerSimplified.Equalizes(0).Solve("x")).Count);
        }

        /// <summary>
        /// Past degree 40 or a bound on the work, the iteration is not carried on, and an equation is answered, or left
        /// unsolved, as fast as it was. The iterations it makes are counted, and no clock is read, so this asks only for the answer.
        /// </summary>
        [Theory]
        [InlineData(48)]
        [InlineData(56)]
        public void ManyCloseRootsAreLeftUnsolved(int degree)
        {
            var product = string.Join(" * ", Enumerable.Range(1, degree).Select(k => $"(x - {k}/20)"));
            Assert.IsType<Set.ConditionalSet>($"{product} + 1/20^{degree} = 0".ToEntity().Solve("x"));
        }

        /// <summary>
        /// The highest power written cancels: <c>(6 - x)^2 - x^2</c> is <c>36 - 12 x</c>. Its coefficient, 0, was taken for
        /// the leading one and divided by, and the solver threw an <see cref="System.ArgumentException"/>.
        /// </summary>
        [Theory]
        [InlineData("(((6 - x)^2 - x^2)^3 - x)^2 - x + 2", 6)]
        [InlineData("(((6 - x)^2 - x^2)^4 - x)^2 - x + 2", 8)]
        public void APolynomialWhoseHighestPowerCancelsHasAllItsRoots(string polynomial, int distinct)
            => AreRoots(polynomial, distinct, RootsOver(Domain.Complex, polynomial));

        private static Set.FiniteSet RootsOver(Domain domain, string equation)
        {
            using var _ = MathS.Settings.Codomain.Set(domain);
            return Assert.IsType<Set.FiniteSet>($"{equation} = 0".ToEntity().Solve("x").InnerSimplified);
        }

        // So many of them, each a root, and no two of them copies of one.
        private static void AreRoots(string equation, int count, Set.FiniteSet roots, string tolerance = "1E-40")
        {
            Assert.Equal(count, roots.Count);
            var values = roots.Select(root => root.EvalNumerical()).ToList();
            for (var i = 0; i < values.Count; i++)
            {
                var residual = Complex.Abs(equation.ToEntity().Substitute("x", values[i]).EvalNumerical()).EDecimal;
                Assert.True(residual.CompareTo(EDecimal.FromString(tolerance)) < 0, $"{values[i]} leaves {residual}");
                for (var j = 0; j < i; j++)
                    Assert.True(Complex.Abs(values[i] - values[j]).EDecimal.CompareTo(EDecimal.FromString("1E-20")) > 0, $"{values[i]} is there twice");
            }
        }
    }
}
