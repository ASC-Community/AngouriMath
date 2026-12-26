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
        /// A polynomial past the degree any route here reads, or with more constants than are read, is left unsolved.
        /// A search found 9 and 14 roots of these, of the 128 and 16 there are, and they were answered as all of them.
        /// </summary>
        [Theory]
        [InlineData("(((((((4 - x)^2 - x)^2 - x)^2 - x)^2 - x)^2 - x)^2 - x)^2 - x")]
        [InlineData("((x - sqrt(2)) * (x - sqrt(3)) * (x - sqrt(5)) * (x - sqrt(7)) * (x - pi) * (x - e) * (x - ln(2)) * (x - ln(3)) + x)^2 - x")]
        public void APolynomialThatIsNotReadIsLeftUnsolved(string polynomial)
            => Assert.IsType<Set.ConditionalSet>($"{polynomial} = 0".ToEntity().Solve("x"));

        /// <summary>
        /// So is an equation that is such a polynomial in an exponential or a square root of x, or in a quotient. These were
        /// answered with 11 and 7 numbers of infinitely many, with 3 of 35 and with 2 of 71.
        /// </summary>
        [Theory]
        [InlineData("e^(70x) + e^x - 3")]
        [InlineData("e^(5x) - 2sqrt(2) * e^(4x) + 2e^(3x) + pi * e^(2x) - 2sqrt(2) * pi * e^x + 2pi")]
        [InlineData("x^35 + sqrt(x) - 3")]
        [InlineData("x^70 + x + 1 + 1/(x - 3)")]
        public void AnEquationInAPolynomialWhoseRootsAreNotFoundIsLeftUnsolved(string equation)
            => Assert.IsType<Set.ConditionalSet>($"{equation} = 0".ToEntity().Solve("x"));

        /// <summary>
        /// Over the reals the roots of such an equation are few, and those of a quotient are counted: the first has three, one
        /// of them <c>4 10^-34</c> below 3, and was answered with the other two.
        /// </summary>
        [Fact]
        public void TheRealRootsOfAQuotientAreCounted()
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.IsType<Set.ConditionalSet>("x^70 + x + 1 + 1/(x - 3) = 0".ToEntity().Solve("x"));
            AreRoots("x^70 - x - 1/(x^2 + 1)", 2, RootsOver(Domain.Real, "x^70 - x - 1/(x^2 + 1)"));
            // Its numerator over x - 1 has the root 1 too, where the equation has no value.
            AreRoots("x^70 - x - 1/(x - 1) - (x - 2)/(x - 1)", 2, RootsOver(Domain.Real, "x^70 - x - 1/(x - 1) - (x - 2)/(x - 1)"));
            AreRoots("e^(70x) + e^x - 3", 1, RootsOver(Domain.Real, "e^(70x) + e^x - 3"));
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
        private static void AreRoots(string equation, int count, Set.FiniteSet roots)
        {
            Assert.Equal(count, roots.Count);
            var values = roots.Select(root => root.EvalNumerical()).ToList();
            for (var i = 0; i < values.Count; i++)
            {
                var residual = Complex.Abs(equation.ToEntity().Substitute("x", values[i]).EvalNumerical()).EDecimal;
                Assert.True(residual.CompareTo(EDecimal.FromString("1E-40")) < 0, $"{values[i]} leaves {residual}");
                for (var j = 0; j < i; j++)
                    Assert.True(Complex.Abs(values[i] - values[j]).EDecimal.CompareTo(EDecimal.FromString("1E-20")) > 0, $"{values[i]} is there twice");
            }
        }
    }
}
