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

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A definite integral whose antiderivative is singular at a bound, or whose bound is infinite: its value there is the
    /// limit from inside the range. The numbers are checked against mpmath's quad at 30 digits.
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ADefiniteIntegralAtABoundTest
    {
        private static Entity Integral(string integrand, string from, string to)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            return integral;
        }

        private static void Is(string expected, Entity integral, string because)
        {
            var (value, sought) = (integral.EvalNumerical(), expected.ToEntity().EvalNumerical());
            Assert.True(sought.IsNaN ? value.IsNaN : sought.IsFinite ? (value - sought).Abs() < 1e-12 : value == sought,
                $"{because} was {integral}, {value}, not {expected}");
        }

        /// <summary>
        /// <c>sgn(u)</c> and <c>arccotan(u)</c>, whose range is <c>(-pi/2, pi/2]</c> here, step at a <c>u</c> of 0, which an
        /// infinite bound can be too. https://github.com/asc-community/AngouriMath/issues/3078
        /// </summary>
        [Theory]
        [InlineData("sgn(e^(-x^2))/(1 + x^2)", "-oo", "+oo", "pi")]
        [InlineData("sgn(e^(-x))/(1 + x^2)", "0", "+oo", "pi/2")]
        [InlineData("sgn(1/x)/(1 + x^2)", "1", "+oo", "pi/4")]
        [InlineData("x sgn(1/x)/(1 + x^4)", "-oo", "-1", "pi/8")]
        [InlineData("arccotan(1/x)^2/(1 + x^2)", "-oo", "0", "pi^3/24")]
        [InlineData("arccotan(1/x)^2/(1 + x^2)", "-oo", "+oo", "pi^3/12")]
        [InlineData("arccotan(1/x)^2/(1 + x^2)", "0", "+oo", "pi^3/24")]
        [InlineData("e^arccotan(1/x)/(1 + x^2)", "-oo", "0", "1 - e^(-pi/2)")]
        [InlineData("cos(arccotan(1/x))/(1 + x^2)", "-oo", "0", "1")]
        [InlineData("arccotan(1/x)", "-oo", "0", "-oo")]
        [InlineData("arccotan(1/x)", "0", "+oo", "+oo")]
        [InlineData("arccotan(1/x)", "-oo", "+oo", "NaN")]
        public void Issue3078_AStepAtAnInfiniteBound(string integrand, string from, string to, string expected)
            => Is(expected, Integral(integrand, from, to), $"{integrand} from {from} to {to}");

        [Fact]
        public void Issue3078_AStepAtAnInfiniteBoundBesideASymbol()
            => Is("pi/2 - arctan(2)", Integral("sgn(1/x)/(1 + x^2)", "a", "+oo").Substitute("a", 2), "sgn(1/x)/(1 + x^2) from 2");

        /// <summary>
        /// A logarithm of what is real on the range alone, and <c>Ci</c> and <c>Chi</c>, are taken of the modulus, as the
        /// logarithm of a polynomial is. https://github.com/asc-community/AngouriMath/issues/3080
        /// </summary>
        [Theory]
        [InlineData("1/(sqrt(x) - 1)", "0", "1", "-oo")]
        [InlineData("1/(x^(1/3) - 1)", "0", "1", "-oo")]
        [InlineData("1/(sqrt(x + 1) - 2)", "0", "3", "-oo")]
        [InlineData("1/((x - 1) sqrt(x + 1))", "0", "1", "-oo")]
        [InlineData("sqrt(4 - x)/(1 + x)", "-1", "2", "+oo")]
        [InlineData("x^(1/4)/(x - 2)", "1/3", "2", "-oo")]
        [InlineData("1/(x (ln(x) - 1))", "1", "e", "-oo")]
        [InlineData("1/(sqrt(1 - x^2) (arcsin(x) - 1))", "0", "sin(1)", "-oo")]
        [InlineData("sin(x)/(x - 1)", "0", "1", "-oo")]
        [InlineData("sin(x)/(x + 1)", "-2", "-1", "+oo")]
        [InlineData("cosh(x)/(x - 1)", "0", "1", "-oo")]
        [InlineData("1/(sqrt(x) - 1)", "0", "2", "NaN")]
        // Finite as before, and one whose imaginary part is its own: Ci is off the real line below 0.
        [InlineData("1/(sqrt(x) - 1)", "0", "1/2", "sqrt(2) + 2 ln(1 - sqrt(2)/2)")]
        [InlineData("cos(x)/x", "-2", "-1", "Ci(1) - Ci(2)")]
        [InlineData("Ci(x)", "-1", "0", "Ci(1) + i * pi - sin(1)")]
        public void Issue3080_ARealIntegralDivergingAtABoundIsRealAndInfinite(string integrand, string from, string to, string expected)
            => Is(expected, Integral(integrand, from, to), $"{integrand} from {from} to {to}");

        [Theory]
        [InlineData("1/(x - a)", "0", "a", "-oo", "-oo")]
        [InlineData("1/x", "0", "a", "+oo", "+oo")]
        [InlineData("x/(x - a)", "0", "a", "-oo", "+oo")]
        public void Issue3080_BesideASymbolicBound(string integrand, string from, string to, string positive, string negative)
        {
            Is(positive, Integral(integrand, from, to).Substitute("a", 2), $"{integrand} from {from} to {to} at 2");
            Is(negative, Integral(integrand, from, to).Substitute("a", -2), $"{integrand} from {from} to {to} at -2");
        }

        /// <summary>
        /// A power of a symbol times another, or times a logarithm, has its integral wherever it converges, both orders of
        /// the exponents included, and none is claimed where it does not.
        /// https://github.com/asc-community/AngouriMath/issues/3137
        /// https://github.com/asc-community/AngouriMath/issues/3141
        /// </summary>
        [Theory]
        [InlineData("x^a + x^b", "0", "1", "1", "2", "5/6")]
        [InlineData("x^a + x^b", "0", "1", "2", "1", "5/6")]
        [InlineData("x^a + x^b", "0", "1", "-1/2", "-3/4", "6")]
        [InlineData("x^a + x^b", "0", "1", "2", "-3/2", "NaN")]
        [InlineData("x^a - x^b", "0", "1", "1", "-1/2", "-3/2")]
        [InlineData("x^a + x^b", "0", "2", "2", "1", "14/3")]
        [InlineData("x^a x^b", "0", "1", "-3/2", "2", "2/3")]
        [InlineData("x^a x^b", "0", "1", "-3/2", "1/4", "NaN")]
        [InlineData("x^b sqrt(x)", "0", "1", "0", "-5/4", "4")]
        [InlineData("x^b (1 + x^a)", "0", "1", "1", "-1/2", "8/3")]
        [InlineData("x^a/x^b", "0", "1", "1", "3/2", "2")]
        [InlineData("(1 - x)^a (1 - x)^b", "0", "1", "-3/2", "2", "2/3")]
        [InlineData("x^a + x^b", "1", "+oo", "-2", "-3", "3/2")]
        [InlineData("x^a/x^b", "1", "+oo", "1", "3", "1")]
        [InlineData("x^a ln(x)", "0", "1", "0", "0", "-1")]
        [InlineData("x^a ln(x)", "0", "1", "3", "0", "-1/16")]
        [InlineData("x^a ln(x)", "0", "1", "-1/2", "0", "-4")]
        [InlineData("x^a ln(x)", "0", "1", "-3/2", "0", "NaN")]
        [InlineData("x^a ln(x)", "0", "2", "1", "0", "2 ln(2) - 1")]
        [InlineData("x^a ln(x)", "1", "0", "1", "0", "1/4")]
        [InlineData("x^a ln(x)", "1", "+oo", "-3", "0", "1/4")]
        [InlineData("x^a ln(x)", "1", "+oo", "-1/2", "0", "NaN")]
        [InlineData("x^a ln(x) + x", "0", "1", "1", "0", "1/4")]
        [InlineData("x^a ln(x)^2", "0", "1", "1", "0", "1/4")]
        [InlineData("x^(a - 1) ln(x)", "0", "1", "1/2", "0", "-4")]
        public void Issue3137_PowersWithASymbolInTheExponent(string integrand, string from, string to, string a, string b, string expected)
            => Is(expected, Integral(integrand, from, to).Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity()),
                $"{integrand} from {from} to {to} at a = {a}, b = {b}");

        /// <summary>
        /// With no order between the bounds, the limit at a singular one is taken from both sides.
        /// https://github.com/asc-community/AngouriMath/issues/3075
        /// </summary>
        [Theory]
        [InlineData("ln(x)", "0", "a", "2", "2 ln(2) - 2")]
        [InlineData("ln(x)", "0", "a", "-2", "-2 ln(2) + 2 - 2 * pi * i")]
        [InlineData("ln(x)", "a", "0", "2", "2 - 2 ln(2)")]
        [InlineData("x ln(x)", "0", "a", "2", "2 ln(2) - 1")]
        [InlineData("ln(x)^2", "0", "a", "2", "2 ln(2)^2 - 4 ln(2) + 4")]
        [InlineData("ln(x^2)", "0", "a", "2", "4 ln(2) - 4")]
        [InlineData("ln(x^2)", "0", "a", "-2", "4 - 4 ln(2)")]
        [InlineData("ln(a x)", "0", "a", "2", "4 ln(2) - 2")]
        [InlineData("arctan(1/x)", "0", "a", "2", "2 arctan(1/2) + ln(5)/2")]
        [InlineData("arctan(1/x)", "0", "a", "-2", "2 arctan(1/2) + ln(5)/2")]
        [InlineData("x arctan(1/x)", "0", "a", "2", "5/2 arctan(1/2) + 1 - pi/4")]
        [InlineData("x arctan(1/x)", "0", "a", "-2", "-5/2 arctan(1/2) - 1 + pi/4")]
        [InlineData("ln(x + a)", "-a", "a", "2", "4 ln(4) - 4")]
        [InlineData("ln(x - a)", "a", "a + 1", "2", "-1")]
        [InlineData("sqrt(1 - cos(x))", "0", "a", "2", "2 sqrt(2) (1 - cos(1))")]
        [InlineData("sqrt(1 - cos(x))", "0", "a", "6", "2 sqrt(2) (1 - cos(3))")]
        [InlineData("sqrt(1 - cos(x))", "0", "a", "-2", "-2 sqrt(2) (1 - cos(1))")]
        [InlineData("sqrt(1 + cos(x))", "pi", "a", "2", "2 sqrt(2) (sin(1) - 1)")]
        [InlineData("sqrt(1 + cos(x))", "a", "pi", "2", "2 sqrt(2) (1 - sin(1))")]
        [InlineData("1/(2 + cos(x))", "pi", "a", "2", "2 arctan(tan(1)/sqrt(3))/sqrt(3) - pi/sqrt(3)")]
        [InlineData("1/(2 + cos(x))", "pi", "a", "4", "2 arctan(tan(2)/sqrt(3))/sqrt(3) + pi/sqrt(3)")]
        [InlineData("1/x^2", "0", "a", "2", "+oo")]
        [InlineData("1/x^2", "0", "a", "-2", "-oo")]
        [InlineData("1/(x - a)^2", "0", "a", "2", "+oo")]
        [InlineData("e^(1/x)/x^2", "0", "a", "2", "+oo")]
        [InlineData("e^(1/x)/x^2", "0", "a", "-2", "-e^(-1/2)")]
        [InlineData("cos(x) ln(sin(x))", "0", "a", "2", "sin(2) (ln(sin(2)) - 1)")]
        public void Issue3075_ASingularBoundBesideASymbolicOne(string integrand, string from, string to, string at, string expected)
            => Is(expected, Integral(integrand, from, to).Substitute("a", at.ToEntity()), $"{integrand} from {from} to {to} at {at}");

        /// <summary>
        /// The antiderivative of <c>1/(a + cos(x))</c> steps at <c>pi</c>, which is between the bounds past <c>a = pi</c>:
        /// taken at the bounds alone it was right at 2, and -0.536 where it is 1.087 at 4. Its steps are not counted with
        /// <c>a</c> in it, so it is left as written.
        /// </summary>
        [Fact]
        public void Issue3074_AJumpPlacedByTheIntegrandsOwnSymbolIsNotClaimed()
            => Assert.Contains("1/(a + cos(x))".ToEntity().Integrate("x", 0, "a").Simplify().Nodes, node => node is Integralf);

        /// <summary>
        /// The antiderivative of <c>sqrt(1 - cos(x))</c> steps again at <c>2 pi</c>, so what is read from its limit at 0 is
        /// not the integral past it, and is not claimed there.
        /// </summary>
        [Fact]
        public void Issue3075_NotPastTheNextBreak()
            => Assert.True(Integral("sqrt(1 - cos(x))", "0", "a").Substitute("a", 7).Evaled.IsNaN);

        /// <summary>
        /// The limit at an infinite bound is taken with the parameter a finite number, on the condition that the integrand
        /// has no pole between the bounds. https://github.com/asc-community/AngouriMath/issues/3076
        /// </summary>
        [Theory]
        [InlineData("e^x/(a + e^x)^2", "0", "3", "1/4")]
        [InlineData("e^x/(a + e^x)^2", "0", "-1/2", "2")]
        [InlineData("x/(x + a)^3", "0", "3", "1/6")]
        [InlineData("1/(x + a)^2", "0", "3", "1/3")]
        [InlineData("1/(x + a)^2", "0", "-3", "+oo")]
        [InlineData("1/(x + a)^2", "b", "3", "1/(3 + b)")]
        [InlineData("x/(a + x^2)^2", "0", "3", "1/6")]
        [InlineData("x/(a + x^2)^2", "1", "3", "1/8")]
        [InlineData("x/(a + x^2)^2", "1", "-1/2", "1")]
        [InlineData("1/(x^2 + a)^(3/2)", "0", "3", "1/3")]
        [InlineData("x e^(-a x)", "0", "3", "1/9")]
        [InlineData("x e^(-a x)", "0", "-3", "+oo")]
        [InlineData("x^2 e^(-a x)", "0", "3", "2/27")]
        [InlineData("x^2 e^(-a x^2)", "0", "3", "sqrt(pi)/(12 sqrt(3))")]
        [InlineData("x^2 e^(-a x^2)", "-oo", "3", "sqrt(pi)/(6 sqrt(3))")]
        [InlineData("1/cosh(a x)^2", "0", "3", "1/3")]
        [InlineData("1/cosh(a x)^2", "0", "-3", "1/3")]
        [InlineData("1/cosh(a x)^2", "-oo", "-3", "2/3")]
        [InlineData("e^x/(a + e^x)^2", "-oo", "3", "1/3")]
        [InlineData("1/((x + 1) (x + a))", "0", "3", "ln(3)/2")]
        [InlineData("1/((x + 1) (x + a))", "0", "1", "1")]
        [InlineData("1/((x + 1) (x + a))", "0", "1/2", "2 ln(2)")]
        [InlineData("1/(x^2 + a x + 1)", "0", "3", "ln((3 + sqrt(5))/(3 - sqrt(5)))/sqrt(5)")]
        [InlineData("1/(x^2 + a x + 1)", "0", "2", "1")]
        [InlineData("1/(x^4 + a^4)", "0", "3", "pi/(54 sqrt(2))")]
        [InlineData("1/(x^4 + a^4)", "0", "-3", "pi/(54 sqrt(2))")]
        [InlineData("1/(x^2 + a^2)^2", "0", "3", "pi/108")]
        [InlineData("1/(1 + a x)^2", "0", "3", "1/3")]
        [InlineData("1/(x (x + a))", "1", "3", "ln(4)/3")]
        [InlineData("1/(x^2 + a)^2", "0", "3", "pi/(12 sqrt(3))")]
        [InlineData("1/(x^3 + a^3)", "0", "3", "2 pi/(27 sqrt(3))")]
        // Right before as well.
        [InlineData("e^(-a x)", "0", "3", "1/3")]
        [InlineData("1/(x^2 + a)", "0", "3", "pi/(2 sqrt(3))")]
        [InlineData("e^(-(x - a)^2)", "-oo", "3", "sqrt(pi)")]
        [InlineData("e^x/(a + e^(2 x))", "-oo", "3", "pi/(2 sqrt(3))")]
        public void Issue3076_AParameterAtAnInfiniteBound(string integrand, string from, string at, string expected)
            => Is(expected.Replace("b", "2"), Integral(integrand, from, "+oo").Substitute("a", at.ToEntity()).Substitute("b", 2),
                $"{integrand} from {from} at {at}");

        /// <summary>Where the pole is in the range the integral diverges, and no finite value is claimed.</summary>
        [Theory]
        [InlineData("e^x/(a + e^x)^2", "0", "-3")]
        [InlineData("x/(x + a)^3", "0", "-3")]
        [InlineData("x/(a + x^2)^2", "0", "-3")]
        [InlineData("1/(x^2 + a)^(3/2)", "0", "-3")]
        [InlineData("1/((x + 1) (x + a))", "0", "-1/2")]
        [InlineData("1/((x + 1) (x + a))", "0", "-3")]
        [InlineData("1/(x^2 + a x + 1)", "0", "-3")]
        [InlineData("1/(x (x + a))", "1", "-3")]
        [InlineData("1/(x + a)^2", "b", "-3")]
        public void Issue3076_NothingFiniteWhereThePoleIsInTheRange(string integrand, string from, string at)
            => Assert.False(Integral(integrand, from, "+oo").Substitute("a", at.ToEntity()).Substitute("b", 2).EvalNumerical().IsFinite);

        /// <summary>
        /// The two ends of the line are gone to independently, so an infinity that a parameter leaves standing at one does not
        /// cancel the same expression at the other. https://github.com/asc-community/AngouriMath/issues/3077
        /// </summary>
        [Theory]
        [InlineData("x/(x^2 + a)", "NaN", "NaN")]
        [InlineData("sgn(a x)", "NaN", "NaN")]
        [InlineData("tanh(a x)", "NaN", "NaN")]
        [InlineData("tan(a x)", "NaN", "NaN")]
        [InlineData("sin(a x)", "NaN", "NaN")]
        [InlineData("x e^(-a x^2)", "0", "NaN")]
        [InlineData("x/(x^2 + 1)^a", "0", "NaN")]
        [InlineData("x/(x^2 + a)^2", "0", "NaN")]
        public void Issue3077_TwoInfinitiesWithAParameterDoNotCancel(string integrand, string atThree, string atMinusHalf)
        {
            var integral = Integral(integrand, "-oo", "+oo");
            Is(atThree, integral.Substitute("a", 3), $"{integrand} at 3");
            Is(atMinusHalf, integral.Substitute("a", "-1/2".ToEntity()), $"{integrand} at -1/2");
        }
    }
}
