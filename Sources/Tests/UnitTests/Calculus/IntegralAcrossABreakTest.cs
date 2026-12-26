//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A definite integral whose antiderivative breaks between the bounds is taken piece by
    /// piece, each piece with its limit at the break from its own side. The antiderivative
    /// <c>-1/x</c> taken at the bounds alone made the integral of the positive <c>1/x^2</c> over
    /// <c>[-1, 1]</c> equal to <c>-2</c>.
    /// https://github.com/asc-community/AngouriMath/issues/1508
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class IntegralAcrossABreakTest
    {
        private static Entity Definite(string integrand, string from, string to)
            => MathS.Integral(integrand.ToEntity(), "x", from.ToEntity(), to.ToEntity()).Simplify();

        /// <summary>A pole the integral diverges across is <c>+oo</c> or <c>-oo</c>, with the range's direction.</summary>
        [Theory]
        [InlineData("1/x^2", "-1", "1", "+oo")]
        [InlineData("1/(x - 2)^2", "0", "3", "+oo")]
        [InlineData("tan(x)^2", "0", "3", "+oo")]
        [InlineData("sec(x)^2", "0", "pi", "+oo")]
        [InlineData("1/x^2", "1", "-1", "-oo")]
        public void APoleInsideTheRangeDiverges(string integrand, string from, string to, string value)
            => Assert.Equal(value.ToEntity(), Definite(integrand, from, to));

        /// <summary>
        /// Where the pieces diverge in opposite directions the integral has no value, and not
        /// the finite one the antiderivative at the bounds gave.
        /// </summary>
        [Theory]
        [InlineData("1/x", "-1", "1")]
        [InlineData("1/(x - 2)", "0", "3")]
        [InlineData("tan(x)", "0", "3")]
        [InlineData("x/(x^2 - 1)", "0", "2")]
        [InlineData("1/(x^2 - 4)", "-3", "3")]
        public void OppositeDivergencesHaveNoValue(string integrand, string from, string to)
            => Assert.Equal(MathS.NaN, Definite(integrand, from, to));

        /// <summary>
        /// A singularity the integral converges across is joined from both sides: <c>x ln|x| - x</c>
        /// tends to 0 at 0 from either one.
        /// </summary>
        [Fact]
        public void AnIntegrableSingularityKeepsItsValue() => Assert.Equal(-2, Definite("ln(abs(x))", "-1", "1"));

        /// <summary>
        /// A jump in the antiderivative where the integrand is continuous is not counted.
        /// <c>1/(2 + cos(x))</c> over <c>[0, 2 pi]</c>, through the half-angle antiderivative's
        /// <c>tan(x/2)</c>, which jumps from <c>+oo</c> to <c>-oo</c> at <c>pi</c>, was <c>0</c>.
        /// </summary>
        [Fact]
        public void AJumpInTheAntiderivativeIsNotCounted()
            => Assert.Equal("2 * pi / sqrt(3)".ToEntity().Simplify(), Definite("1/(2 + cos(x))", "0", "2 * pi"));

        /// <summary>A break outside the range, or at a bound, changes nothing.</summary>
        [Theory]
        [InlineData("1/x^2", "1", "2", "1/2")]
        [InlineData("1/(x^2 + 1)", "-1", "1", "pi / 2")]
        [InlineData("tan(x)", "0", "1", "-ln(cos(1))")]
        public void ABreakOutsideTheRangeChangesNothing(string integrand, string from, string to, string value)
            => Assert.Equal(value.ToEntity().Simplify(), Definite(integrand, from, to));

        private static void AgreesWith(Entity got, double real, double imaginary, string what)
        {
            Assert.DoesNotContain(got.Nodes, node => node is Entity.Integralf);
            var value = got.EvalNumerical();
            var error = System.Math.Abs((double)value.RealPart - real) + System.Math.Abs((double)value.ImaginaryPart - imaginary);
            Assert.True(error < 1e-12 * System.Math.Max(1, System.Math.Abs(real) + System.Math.Abs(imaginary)),
                $"{what} is {got} = {value}, where it is {real} + {imaginary}i");
        }

        /// <summary>
        /// A complex constant takes the antiderivative's argument off the real line, and there it can cross a branch
        /// cut where the integrand is continuous: <c>arctan(x - 3i)</c> meets <c>arctan</c>'s cut at <c>-3i</c> and
        /// jumps by <c>pi</c>, which <c>F(b) - F(a)</c> counted. The values are mpmath's quadrature to thirty digits.
        /// https://github.com/asc-community/AngouriMath/issues/2460
        /// </summary>
        [Theory]
        [InlineData("1/(1 + (x - 3i)^2)", "-2", "2", -0.321750554396642193, 0)]
        [InlineData("1/(1 + (x + 3i)^2)", "-2", "2", -0.321750554396642193, 0)]
        [InlineData("1/(1 + (x - 3i)^2)", "2", "-2", 0.321750554396642193, 0)]
        [InlineData("1/(1 + (x - 3i)^2)", "-oo", "+oo", 0, 0)]
        [InlineData("1/(1 + (x - 2i)^2)", "-oo", "+oo", 0, 0)]
        // Within the strip |Im| < 1 the path does not meet the cut.
        [InlineData("1/(1 + (x - i/2)^2)", "-oo", "+oo", System.Math.PI, 0)]
        [InlineData("1/(1 + (x - i/2)^2)", "-2", "2", 2.25311288166964470, 0)]
        // A bound on the cut takes the value from inside the range.
        [InlineData("1/(1 + (x - 3i)^2)", "0", "2", -0.160875277198321097, 0.117500907311433888)]
        [InlineData("1/(1 + (x - 3i)^2)", "-2", "0", -0.160875277198321097, -0.117500907311433888)]
        [InlineData("1/(1 + (x - 3i)^2)", "0", "+oo", 0, 0.346573590279972655)]
        [InlineData("1/(1 + ((2 - i) x - 3i)^2)", "-2", "2", -0.119090420546762822, -0.0923407433318177927)]
        // The logarithm's cut, the negative real axis, by a linear argument, by a quadratic one, and under a cosine
        // and a sine.
        [InlineData("1/((1 + i) x - 5 - 3i)", "0", "5", -1.59062445440680808, -0.520591372658672695)]
        [InlineData("x/(1 + (x - 3i)^2)", "-2", "2", 0, 0.283794109208327846)]
        // A power whose base crosses the negative real axis only outside the range.
        [InlineData("sqrt((1 + i) x - 5 - 3i)", "0", "2", 0.957866108597855882, -4.10504061682829902)]
        [InlineData("tan(x + i)", "0", "1", 0.176464319095173717, 0.870327424991119277)]
        [InlineData("tan(x + i)", "0", "4", 0.137574017201678, 3.86425535734661)]
        [InlineData("tan(x - i/2)", "-4", "4", 0, -7.2657696334242)]
        [InlineData("cot(x + i)", "-2", "1", -0.0276416386049222, -3.02215428925017)]
        // A complex slope: the imaginary part of the cosine's argument is zero at one point, and its real part at
        // multiples of pi.
        [InlineData("tan((1 + i) x)", "0", "1", 0.306505456801632903, 0.563821968189486374)]
        [InlineData("tan((1 + i) x)", "0", "4", 0.346432013793773035, 3.65323607730064999)]
        [InlineData("tan((2 - i) x + 1/2)", "0", "2", 0.330209656421608542, -2.0810570895816348)]
        [InlineData("cot((1 + i) x + 1)", "0", "3", 0.0240825030271072548, -2.45573766107787857)]
        [InlineData("tan(i x + 1)", "-2", "2", 1.96643859505754655, 0)]
        public void Issue2460_ACrossingOfABranchCutIsCounted(string integrand, string from, string to, double real, double imaginary)
            => AgreesWith(Definite(integrand, from, to), real, imaginary, $"the integral of {integrand} from {from} to {to}");

        /// <summary>
        /// Where a crossing cannot be placed or its jump settled, the integral is left as written: a power's jump is
        /// not a constant, a bound that is not a number cannot say whether the crossing is in the range, and a symbol
        /// beside the complex constant cannot say where it is. Each of these answered <c>F(b) - F(a)</c>, and
        /// <c>1/(1 + (x - i)^2)</c>, which has a pole at 0, answered a finite value for the range across it.
        /// https://github.com/asc-community/AngouriMath/issues/2460
        /// </summary>
        [Theory]
        [InlineData("sqrt((1 + i) x - 5 - 3i)", "0", "5")]
        [InlineData("1/(1 + (x - 3i)^2)", "0", "s")]
        [InlineData("1/(1 + (x - y - 3i)^2)", "-2", "2")]
        [InlineData("1/(1 + (x - i)^2)", "-1", "1")]
        public void Issue2460_ACrossingThatCannotBeSettledIsNotAnswered(string integrand, string from, string to)
            => Assert.Contains(Definite(integrand, from, to).Nodes, node => node is Entity.Integralf);

        /// <summary>
        /// The antiderivative of <c>1/(x^2 + y^2)</c> is a case split on <c>y</c>, and its case <c>y = 0</c>, <c>-1/x</c>,
        /// has a pole at 0 that was not looked for, since the breaks were read on the whole split and the logarithm of
        /// the case <c>y^2 &lt; 0</c> could not be listed: the integral over <c>[-1, 1]</c> was <c>-2</c> at
        /// <c>y = 0</c>. Each case is now taken across the range by itself, and that one diverges, as <c>1/x^2</c> does.
        /// https://github.com/asc-community/AngouriMath/issues/2461
        /// </summary>
        [Theory]
        [InlineData("1/(x^2 + y^2)", "-1", "1", "+oo")]
        [InlineData("1/(x^2 + y^2)", "-oo", "+oo", "+oo")]
        [InlineData("1/(x^2 + y^2)", "1", "2", "1/2")]
        [InlineData("1/(x^2 + y^2)", "1", "-1", "-oo")]
        public void Issue2461_TheCaseOfAParameterIsTakenAcrossTheRangeByItself(string integrand, string from, string to, string atZero)
            => Assert.Equal(atZero.ToEntity().Simplify(), Definite(integrand, from, to).Substitute("y", 0).Simplify());

        /// <summary>And the other cases are as they were: <c>2 arctan(1/|y|)/|y|</c> over <c>[-1, 1]</c> for a real <c>y</c>.</summary>
        [Theory]
        [InlineData(0.5)]
        [InlineData(-0.7)]
        [InlineData(2)]
        public void Issue2461_ANonzeroParameterKeepsItsValue(double y)
            => AgreesWith(Definite("1/(x^2 + y^2)", "-1", "1").Substitute("y", y).Simplify(),
                2 * System.Math.Atan(1 / System.Math.Abs(y)) / System.Math.Abs(y), 0, $"the integral of 1/(x^2 + y^2) over [-1, 1] at y = {y}");

        /// <summary>
        /// An antiderivative whose argument leaves the real line with no complex constant in it can cross a branch cut
        /// between two real points, and was taken across it as <c>F(b) - F(a)</c>. <c>arctan(ln(x))</c>, the
        /// antiderivative of <c>1/((1 + ln(x)^2) x)</c>, meets <c>arctan</c>'s cut at <c>x = -1</c>, where
        /// <c>ln(x) = i pi</c>, and the integral over <c>[-2, -1/2]</c> was <c>-2.9944</c> where it is <c>0.1472</c>.
        /// The antiderivative of <c>(-x/sqrt(1 - x^2) - arccos(x))/x^2</c> holds a logarithm whose argument runs along
        /// the negative real axis below 1 and leaves it above, and the integral over <c>[1/2, 4]</c> was
        /// <c>-2.0944 - 2.6257i</c> where it is <c>-2.0944 + 0.5159i</c>. The values are mpmath's.
        /// https://github.com/asc-community/AngouriMath/issues/2809
        /// </summary>
        [Theory]
        [InlineData("1/((1 + ln(x)^2) x)", "-2", "-1/2", 0.147193543245031919, 0)]
        [InlineData("1/((1 + ln(x)^2) x)", "-1/2", "-2", -0.147193543245031919, 0)]
        // A bound on the cut takes the value from inside the range.
        [InlineData("1/((1 + ln(x)^2) x)", "-1", "-1/2", 0.0735967716225159595, -0.0179997585579747884)]
        [InlineData("1/((1 + ln(x)^2) x)", "-2", "-1", 0.0735967716225159595, 0.0179997585579747884)]
        // A bound where the argument has no value, and an infinite one.
        [InlineData("1/((1 + ln(x)^2) x)", "-2", "0", 0.0735967716225159595, -0.311765556398724319)]
        [InlineData("1/((1 + ln(x)^2) x)", "-oo", "-1/2", 0.0735967716225159595, 0.311765556398724319)]
        [InlineData("1/((1 + ln(x)^2) x)", "-oo", "0", 0, 0)]
        // No crossing where the argument stays on the real line.
        [InlineData("1/((1 + ln(x)^2) x)", "1/2", "3", 1.43846484379365272, 0)]
        [InlineData("((-1)/sqrt(1 - x^2) * x - arccos(x)) / x^2", "1/2", "4", -2.09439510239319549, 0.515859267223890115)]
        [InlineData("((-1)/sqrt(1 - x^2) * x - arccos(x)) / x^2", "1", "3", 0, 0.587582391346361999)]
        public void Issue2809_ACutCrossedByAnArgumentLeavingTheRealLineIsCounted(string integrand, string from, string to, double real, double imaginary)
            => AgreesWith(Definite(integrand, from, to), real, imaginary, $"the integral of {integrand} from {from} to {to}");

        /// <summary>
        /// Where such a crossing's jump is not a constant multiple of a unit, the integral is left as written:
        /// <c>sqrt(-sqrt(x) - 2)</c> leaves the negative real axis at 0, below it, and changes sign there, and the
        /// integral of its derivative over <c>[-1, 1]</c> was <c>-0.3436 + 3.1874i</c> where it is
        /// <c>-0.3436 + 0.3590i</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2809
        /// </summary>
        [Fact]
        public void Issue2809_ACrossingWhoseJumpIsNotAConstantIsNotAnswered()
            => Assert.Contains(Definite("-1/(4 sqrt(x) sqrt(-sqrt(x) - 2))", "-1", "1").Nodes, node => node is Entity.Integralf);

        /// <summary>
        /// <c>arctan</c> is infinite where its argument is <c>±i</c>, the ends of its cut, and the integrand has a pole
        /// there: <c>2 arctan(sqrt(x - 1))</c>, the antiderivative of <c>1/(x sqrt(x - 1))</c>, has <c>sqrt(x - 1) = i</c> at
        /// 0, where the integrand is about <c>-i/x</c>, so its parts on either side are <c>+ooi</c> and <c>-ooi</c>. Across
        /// it the integral was <c>-2 arctan(sqrt(-2))</c>, finite.
        /// https://github.com/asc-community/AngouriMath/issues/2857
        /// </summary>
        [Theory]
        [InlineData("1/(x sqrt(x - 1))", "-1", "1")]
        [InlineData("1/(x sqrt(x - 1))", "1", "-1")]
        [InlineData("1/((x + 1) sqrt(x - 1))", "-2", "0")]
        public void Issue2857_APoleWhereArctansArgumentIsIHasNoValue(string integrand, string from, string to)
            => Assert.Equal(MathS.NaN, Definite(integrand, from, to));

        /// <summary>Each part on its own grows along <c>-i</c> or <c>+i</c>, as before.</summary>
        [Fact]
        public void Issue2857_EachPartOnItsOwnDivergesAlongTheImaginaryAxis()
        {
            var above = Assert.IsAssignableFrom<Entity.Number.Complex>(Definite("1/(x sqrt(x - 1))", "0", "1").Evaled);
            var below = Assert.IsAssignableFrom<Entity.Number.Complex>(Definite("1/(x sqrt(x - 1))", "-1", "0").Evaled);
            Assert.True(above.RealPart.EDecimal.IsFinite && above.ImaginaryPart.EDecimal.IsNegativeInfinity(), $"{above}");
            Assert.True(below.RealPart.EDecimal.IsFinite && below.ImaginaryPart.EDecimal.IsPositiveInfinity(), $"{below}");
        }

        /// <summary>A range where the argument is never <c>±i</c> keeps its value.</summary>
        [Theory]
        [InlineData("1/(x sqrt(x - 1))", "2", "5", "2 arctan(2) - pi/2")]
        [InlineData("1/(x^2 + 1)", "-1", "1", "pi/2")]
        public void Issue2857_ARangeAwayFromThePoleKeepsItsValue(string integrand, string from, string to, string value)
            => Assert.Equal(value.ToEntity().Simplify(), Definite(integrand, from, to));

        /// <summary>
        /// A power's exponent is negative by its value, whatever it is written as: <c>1 - pi</c> is no number node, and the
        /// integral of <c>x^(-pi)</c> over <c>[-1, 1]</c>, which diverges at 0, was <c>-0.0454 - 0.2009i</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3079
        /// </summary>
        [Theory]
        [InlineData("x^(-pi)", "-1", "1")]
        [InlineData("x^(-sqrt(5))", "-1", "1")]
        [InlineData("(x - 1)^(-pi)", "0", "2")]
        [InlineData("(1 - x)^(-e)", "0", "2")]
        [InlineData("x*(x^2 - 1)^(-sqrt(3))", "0", "2")]
        [InlineData("abs(x)^(-pi)", "-1", "2")]
        public void Issue3079_APoleOfAPowerWithAConstantExponentIsNotIntegratedAcross(string integrand, string from, string to)
            => HasNoFiniteValue(Definite(integrand, from, to), $"the integral of {integrand} from {from} to {to}");

        /// <summary>The same power away from its pole, or with an exponent above -1 across it, keeps its value.</summary>
        [Theory]
        [InlineData("x^(-pi)", "1", "2", 0.361119344572897, 0)]
        [InlineData("x^(pi)", "0", "1", 0.241453007005224, 0)]
        [InlineData("abs(x)^(-pi/4)", "-1", "1", 9.31958473265098, 0)]
        public void Issue3079_ThePowerElsewhereKeepsItsValue(string integrand, string from, string to, double real, double imaginary)
            => AgreesWith(Definite(integrand, from, to), real, imaginary, $"the integral of {integrand} from {from} to {to}");

        private static void HasNoFiniteValue(Entity got, string what)
            => Assert.True(got.Nodes.Any(node => node is Entity.Integralf) || got.Evaled is Entity.Number.Complex { IsFinite: false },
                $"{what} is {got}, where it diverges");

        /// <summary>
        /// The breaks of an antiderivative were not listed over an infinite range, for a periodic function of an argument
        /// that is not linear, nor past 64 of them, and the integral was then <c>F(b) - F(a)</c> across them:
        /// <c>1/(e^x - 2)</c> over <c>[0, +oo)</c> was 0, and <c>1/sinh(x)^2</c> over the line -2. The values are
        /// mpmath's, by two quadratures.
        /// https://github.com/asc-community/AngouriMath/issues/3073
        /// </summary>
        [Theory]
        [InlineData("x/(2 + cos(x^2))", "0", "2", 1.29387755162952, 0)]
        [InlineData("x/(2 + cos(x^2))", "2", "0", -1.29387755162952, 0)]
        [InlineData("x*sgn(sin(x^2))", "1", "2", 0.641592653589793, 0)]
        [InlineData("e^x/(2 + cos(e^x))", "0", "2", 3.67004026513196, 0)]
        [InlineData("1/(2 + cos(x))", "0", "405", 233.717708461466, 0)]
        [InlineData("1/(2 + cos(x))", "405", "0", -233.717708461466, 0)]
        [InlineData("1/(2 + cos(x))", "0", "395", 228.247097728059, 0)]
        [InlineData("e^(1/x)/(x^2 (1 + e^(1/x))^2)", "-1", "1", 0.537882842739990, 0)]
        [InlineData("e^(1/x)/(x^2 (1 + e^(1/x))^2)", "-oo", "+oo", 1, 0)]
        // The zeros of e^x - x - 2 are not listed, and the antiderivative is a function of it alone.
        [InlineData("(e^x - 1)/(2 + cos(e^x - x - 2))", "0", "4", 28.7195169639275, 0)]
        [InlineData("(e^x - 1)*abs(e^x - x - 2)", "2", "-2", -5.73369280140515, 0)]
        [InlineData("e^(-x)*tan(e^(-x))", "0", "+oo", 0.615626470386014, 0)]
        // The multiples of pi that x^4 - x passes are, and x^3 - 3x turns between the bounds, as x ln(abs(x)) does.
        [InlineData("(4x^3 - 1)/(2 + cos(x^4 - x))", "1", "3", 44.8289949085153, 0)]
        [InlineData("(3x^2 - 3)/(2 + cos(x^3 - 3x))", "0", "3", 10.5878396489793, 0)]
        [InlineData("sinh(x)/(2 + cos(cosh(x)))", "-3", "2", -3.6462750859969, 0)]
        [InlineData("2x/cos(x^2)^2", "-1", "1/2", -1.30206580343387, 0)]
        [InlineData("(1 + ln(abs(x)))*tan(x*ln(abs(x)))", "-3/2", "1/3", -0.129015719397172, 0)]
        // A unit interval at a time, for a pole of tan(x + n) is in some of them.
        [InlineData("tan(x) - floor(x)", "0", "1", 0.615626470386014, 0)]
        [InlineData("tan(x) - floor(x)", "2", "4", -5.451524110256, 0)]
        // No zero of x + e^x, which is written through the Lambert function, is in this range.
        [InlineData("(1 + e^x)/(x + e^x)", "0", "1", 1.31326168751822, 0)]
        public void Issue3073_AJumpOfAKindNotListedBeforeIsNotCounted(string integrand, string from, string to, double real, double imaginary)
            => AgreesWith(Definite(integrand, from, to), real, imaginary, $"the integral of {integrand} from {from} to {to}");

        [Theory]
        [InlineData("e^x/(e^x - 2)^2", "0", "+oo", "+oo")]
        [InlineData("1/sinh(x)^2", "-oo", "+oo", "+oo")]
        [InlineData("1/(e^x - 2)", "0", "+oo", "NaN")]
        [InlineData("1/(e^x - 1)", "-1", "+oo", "NaN")]
        [InlineData("x/cos(x^2)^2", "0", "3/2", "+oo")]
        [InlineData("1/cos(x)^2", "0", "300", "+oo")]
        [InlineData("1/cos(x)^2", "300", "0", "-oo")]
        [InlineData("1/(2 + cos(x))", "0", "+oo", "+oo")]
        [InlineData("(1 + ln(abs(x)))/(x*ln(abs(x)))^2", "-3/2", "-1/2", "+oo")]
        // Crossed one way, and both ways.
        [InlineData("cos(x)/cos(4sin(x))^2", "0", "2", "+oo")]
        [InlineData("cos(x)/cos(4sin(x))^2", "0", "3", "NaN")]
        [InlineData("(3x^2 - 3)/cos(x^3 - 3x)^2", "0", "3", "NaN")]
        [InlineData("(3x^2 - 3)*tan(x^3 - 3x)", "+oo", "0", "NaN")]
        [InlineData("(e^x - 1)*tan(e^x - x - 2)", "-2", "3", "NaN")]
        [InlineData("tan(x) - floor(x)", "0", "2", "NaN")]
        public void Issue3073_APoleOfAKindNotListedBeforeDiverges(string integrand, string from, string to, string value)
            => Assert.Equal(value.ToEntity().Evaled, Definite(integrand, from, to).Evaled);

        /// <summary>
        /// Where a break cannot be listed, and enclosures do not show that there is none, there is no answer: the first two of
        /// these have a pole at a root of a transcendental equation, and were finite.
        /// https://github.com/asc-community/AngouriMath/issues/3073
        /// </summary>
        [Theory]
        [InlineData("(e^x - 3)/(e^x - 3x)^2", "0", "1")]
        [InlineData("(1 + e^x)/(x + e^x)", "-1", "1")]
        // Infinitely many jumps in each period.
        [InlineData("sec(x)^2/(3 - 2 sin(tan(x)))", "-4", "4")]
        public void Issue3073_AnAntiderivativeNotShownToBeContinuousIsNotTakenAtTheBounds(string integrand, string from, string to)
            => HasNoFiniteValue(Definite(integrand, from, to), $"the integral of {integrand} from {from} to {to}");

        /// <summary>
        /// With a symbol in a bound or beside the variable, what the antiderivative jumps by between the bounds is taken off
        /// for every value of the symbol. <c>1/(2 + cos(x))</c> over <c>[0, a]</c> was right for <c>|a| &lt; pi</c> alone.
        /// The values are mpmath's quadrature of the integrand with the symbol at the value given.
        /// https://github.com/asc-community/AngouriMath/issues/3074
        /// </summary>
        [Theory]
        [InlineData("1/(2 + cos(x))", "0", "a", "7", 3.873534908459607)]
        [InlineData("1/(2 + cos(x))", "0", "a", "-10", -5.9881361205530597)]
        [InlineData("1/(2 + cos(x))", "0", "a", "-1", -0.35279779326504838)]
        [InlineData("1/(2 + cos(x))", "0", "a", "40", 22.818650224480987)]
        [InlineData("1/(1 + sin(x)^2)", "0", "a", "3", 2.0807801515311954)]
        [InlineData("1/(1 + sin(x)^2)", "0", "a", "-2", -1.3320286651191592)]
        [InlineData("1/(1 + sin(x)^2)", "0", "a", "1", 0.80935281733529451)]
        [InlineData("1/(1 + tan(x)^2)", "0", "a", "3", 1.4301461254502685)]
        [InlineData("1/(1 + tan(x)^2)", "0", "a", "-9", -4.312253188307081)]
        [InlineData("1/(3 + 2*sin(x))", "a", "2*a", "4", 2.0548762328916353)]
        [InlineData("1/(3 + 2*sin(x))", "a", "2*a", "-4", -1.6974323339892305)]
        [InlineData("1/(2 + cos(x + a))", "0", "2*pi", "3", 3.6275987284684357)]
        [InlineData("1/(2 + cos(x + a))", "0", "2*pi", "-1", 3.6275987284684357)]
        [InlineData("1/(2 + cos(a*x))", "0", "2*pi", "3", 3.6275987284684357)]
        [InlineData("1/(2 + cos(a*x))", "0", "2*pi", "-2", 3.6275987284684357)]
        [InlineData("x/(2 + cos(x^2))", "0", "a", "3", 2.5143215366450474)]
        [InlineData("x/(2 + cos(x^2))", "0", "a", "1", 0.17639889663252419)]
        [InlineData("x/(2 + cos(x^2))", "0", "a", "-2", 1.2938775516295236)]
        [InlineData("sqrt((x - a)^2)", "0", "a", "3", 4.5)]
        [InlineData("sqrt((x - a)^2)", "0", "a", "-2", -2.0)]
        [InlineData("sqrt((x - a)^2)", "0", "1", "1/2", 0.25)]
        [InlineData("sqrt((x - a)^2)", "0", "1", "2", 1.5)]
        [InlineData("sqrt((x - a)^2)", "0", "1", "-1", 1.5)]
        [InlineData("sqrt((x - a)^2)", "-a", "a", "3", 18.0)]
        [InlineData("sqrt((x - a)^2)", "-a", "a", "-2", -8.0)]
        [InlineData("sqrt((x - 1)^2)", "0", "a", "3", 2.5)]
        [InlineData("sqrt((x - 1)^2)", "0", "a", "1/2", 0.375)]
        [InlineData("sqrt((x - 1)^2)", "0", "a", "-2", -4.0)]
        [InlineData("sgn(x)*e^x", "-1", "a", "1", 1.0861612696304876)]
        [InlineData("sgn(x)*e^x", "-1", "a", "-1/2", -0.2386512185411911)]
        [InlineData("sgn(x)*e^x", "-1", "a", "-3", 0.31809237280357838)]
        [InlineData("sgn(x)*e^x", "0", "a", "1", 1.7182818284590452)]
        [InlineData("sgn(x)*e^x", "0", "a", "-3", 0.95021293163213606)]
        [InlineData("abs(x)*e^x", "-1", "a", "1", 1.2642411176571154)]
        [InlineData("abs(x)*e^x", "-1", "a", "-2", -0.32975303263304657)]
        [InlineData("1/(2 + cos(x)) + 1/(x + a)", "0", "2*pi", "3", 4.7571911720117293)]
        [InlineData("1/(2 + cos(x)) + 1/(x + a)", "0", "2*pi", "-7", 1.3487506596779649)]
        [InlineData("1/(x - a)^2", "0", "1", "2", 0.5)]
        [InlineData("1/(x - a)^2", "0", "1", "-1", 0.5)]
        [InlineData("1/x", "1", "a", "3", 1.0986122886681097)]
        [InlineData("tan(x)", "-a", "a", "1", 0.0)]
        [InlineData("tan(x)", "-a", "a", "-1", 0.0)]
        [InlineData("tan(x)", "2", "a", "4", -0.45152411025600182)]
        [InlineData("1/cos(a*x)^2", "0", "1", "1", 1.5574077246549022)]
        [InlineData("1/cos(a*x)^2", "0", "1", "-1", 1.5574077246549022)]
        [InlineData("1/(x^2 - a)", "0", "1", "2", -0.62322524014023051)]
        [InlineData("1/(x^2 - a)", "0", "1", "-3", 0.30229989403903631)]
        [InlineData("x/(x^2 - a)", "-1", "2", "5", -0.69314718055994531)]
        [InlineData("x/(x^2 - a)", "-1", "2", "-3", 0.27980789396771134)]
        [InlineData("cos(x)/(a + sin(x))", "0", "1", "1", 0.61056470049750281)]
        [InlineData("cos(x)/(a + sin(x))", "0", "1", "-2", -0.54599607050024291)]
        [InlineData("x^a", "-1", "1", "2", 0.66666666666666667)]
        public void Issue3074_TheAnswerIsRightAtTheValuesOfTheSymbol(string integrand, string from, string to, string value, double expected)
            => AgreesWith(Definite(integrand, from, to).Substitute("a", value.ToEntity()), expected, 0,
                $"the integral of {integrand} from {from} to {to} at a = {value}");

        /// <summary>
        /// Where a pole is between the bounds at a value of the symbol, the answer has no value there: it was finite, and
        /// for <c>1/x^2</c> over <c>[-a, a]</c> negative, for a positive integrand.
        /// https://github.com/asc-community/AngouriMath/issues/3074
        /// </summary>
        [Theory]
        [InlineData("1/x^2", "-a", "a", "3")]
        [InlineData("1/x", "1", "a", "-2")]
        [InlineData("1/(x - a)^2", "0", "1", "1/2")]
        [InlineData("1/(x - a)", "0", "1", "1/3")]
        [InlineData("1/(x^2 (x + a))", "-1", "1", "3")]
        [InlineData("1/x^2 + 1/(x + a)", "-1", "1", "3")]
        [InlineData("1/(2 + cos(x)) + 1/(x + a)", "0", "2*pi", "-1")]
        [InlineData("tan(x)", "-a", "a", "2")]
        [InlineData("tan(x)", "2", "a", "1")]
        [InlineData("tan(x)", "2", "a", "5")]
        [InlineData("1/cos(a*x)^2", "0", "1", "2")]
        [InlineData("1/cos(a*x)^2", "0", "1", "-5")]
        [InlineData("1/(x^2 - a)", "0", "1", "1/2")]
        [InlineData("x/(x^2 - a)", "-1", "2", "3")]
        [InlineData("cos(x)/(a + sin(x))", "0", "1", "-1/2")]
        [InlineData("x^a", "-1", "1", "-3")]
        [InlineData("1/(e^x - a)", "0", "1", "2")]
        public void Issue3074_AcrossAPoleThereIsNoValue(string integrand, string from, string to, string value)
            => HasNoFiniteValue(Definite(integrand, from, to).Substitute("a", value.ToEntity()),
                $"the integral of {integrand} from {from} to {to} at a = {value}");

        /// <summary>
        /// An integrand that leaves the real line inside the range, in either codomain: right, or left as written, and never
        /// the difference across a crossing. The first moves a term of a sum over the roots of <c>r^4 + r + 1</c> across the
        /// logarithm's cut. The values are mpmath's quadrature.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </summary>
        [Theory]
        [InlineData("1/(x^2 + 1 + sqrt(x))", "-1", "0", 0.637940912553572, -0.295782867849562)]
        [InlineData("1/(x^2 + 1 + sqrt(x))", "-2", "3", 1.79839984254664, -0.40558001347494)]
        [InlineData("1/(x^3 + sqrt(x) + 5)", "-1", "4", 0.548521430013371, -0.0300725643273394)]
        [InlineData("1/(x^2 + 1 + (x + 1)^(3/2))", "-2", "1/2", 1.10183170255506, 0.0276785132676965)]
        public void Issue3227_ATermOfASumOverRootsIsNotTakenAcrossItsCut(string integrand, string from, string to, double real, double imaginary)
        {
            foreach (var domain in new[] { AngouriMath.Core.Domain.Real, AngouriMath.Core.Domain.Complex })
            {
                using var _ = MathS.Settings.Codomain.Set(domain);
                var got = Definite(integrand, from, to);
                if (!got.Nodes.Any(node => node is Entity.Integralf))
                    AgreesWithin(got, real, imaginary, $"the integral of {integrand} from {from} to {to}");
            }
        }

        /// <summary>
        /// The same sums where no term crosses keep their value.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </summary>
        [Theory]
        [InlineData("1/(x^2 + 1 + sqrt(x))", "0", "1", 0.537195928262582, 0)]
        [InlineData("1/(x^3 + sqrt(x) + 5)", "0", "4", 0.342280837972232, 0)]
        public void Issue3227_ASumOverRootsThatCrossesNoCutKeepsItsValue(string integrand, string from, string to, double real, double imaginary)
            => AgreesWithin(Definite(integrand, from, to), real, imaginary, $"the integral of {integrand} from {from} to {to}");

        /// <summary>
        /// A pole where a root on the way is <c>i</c> is one over the reals too, where <c>sqrt(x) = i</c> has no root: these
        /// were <c>3.1416 - 1.0657i</c>, 0, <c>2.4836 - 1.2490i</c> and <c>-1.0986i</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </summary>
        [Theory]
        [InlineData("sqrt(x)/(x + 1)", "-2", "0")]
        [InlineData("1/(x*sqrt(x^2 - 4))", "-1", "1")]
        [InlineData("sqrt(x - 2)/(2*x + 1)", "-3", "1/2")]
        [InlineData("1/(x*sqrt(x - 1))", "-3", "+oo")]
        public void Issue3227_APoleWhereARootIsImaginaryIsOneOverTheRealsToo(string integrand, string from, string to)
        {
            foreach (var domain in new[] { AngouriMath.Core.Domain.Real, AngouriMath.Core.Domain.Complex })
            {
                using var _ = MathS.Settings.Codomain.Set(domain);
                HasNoFiniteValue(Definite(integrand, from, to), $"the integral of {integrand} from {from} to {to}");
            }
        }

        /// <summary>
        /// Where the integral converges across such a point, it keeps its value over the reals.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </summary>
        [Fact]
        public void Issue3227_AcrossAnIntegrableOneItKeepsItsValue()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            AgreesWithin(Definite("arctan(sqrt(-2 - x))", "-2", "0"), 1.5707963267949, 2.29558714939264, "the integral of arctan(sqrt(-2 - x)) from -2 to 0");
        }

        /// <summary>
        /// The imaginary part beside a divergent real one, where the logarithm's argument is negative on the way to the pole:
        /// it was <c>pi</c> less in the first and the second, 0 in the third, and <c>pi/4</c> less in the next two.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </summary>
        [Theory]
        [InlineData("sqrt(x)/(x - 1)", "-1", "1", false, -0.429203673205103)]
        [InlineData("1/(x*sqrt(x + 1))", "-2", "0", false, 1.5707963267949)]
        [InlineData("1/sqrt(x^2 + x)", "-oo", "0", true, -3.14159265358979)]
        [InlineData("1/((2*x - 2)*(sqrt(x) - 1))", "-2", "1", true, 0.241956048666739)]
        [InlineData("1/((2*x - 2)*(sqrt(x) - 1))", "-2", "4", true, 0.241956048666739)]
        [InlineData("sqrt(x)/(x - 1)", "0", "1", false, 0)]
        public void Issue3227_AnInfinityKeepsTheImaginaryPartBesideIt(string integrand, string from, string to, bool positive, double imaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(Definite(integrand, from, to).Evaled);
            Assert.Equal(positive ? Entity.Number.Real.PositiveInfinity : Entity.Number.Real.NegativeInfinity, value.RealPart);
            Assert.True(System.Math.Abs((double)value.ImaginaryPart - imaginary) < 1e-12, value.Stringize());
        }

        /// <summary>
        /// <c>1/ln(1/x)</c> goes to 0 from below the real line along the negative axis, and its integral from <c>-oo</c> to
        /// <c>-oo</c>: it was <c>+oo</c>. And that of <c>arcsin(x)</c> up to <c>+oo</c> has both parts infinite, the
        /// imaginary one faster: no finite real part is beside it, where -1 was. The last is real nowhere on <c>[-1, 0]</c>, and
        /// had the real part <c>-pi</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </summary>
        [Fact]
        public void Issue3227_AnInfinityHasTheDirectionOfTheIntegral()
        {
            foreach (var (from, to) in new[] { ("-oo", "0"), ("-oo", "-1") })
                Assert.False(Definite("1/ln(1/x)", from, to).Evaled is Entity.Number.Complex { RealPart: { IsFinite: false, IsNegative: false } });
            Assert.Equal("-oo * i".ToEntity().Evaled, Definite("arcsin(x)", "0", "+oo").Evaled);
            Assert.Equal("+oo * i".ToEntity().Evaled, Definite("1/(x sqrt(x - 1))", "-1", "0").Evaled);
        }

        /// <summary>
        /// <c>sqrt(x^2 + x)</c> is off the real line on <c>[-1, 0]</c> alone, between the points that were asked: over the reals
        /// the integral across it was <c>+oo</c>, without the <c>-i pi</c> of that interval.
        /// https://github.com/asc-community/AngouriMath/issues/3227
        /// </summary>
        [Fact]
        public void Issue3227_AShortIntervalOffTheRealLineIsSeen()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            Assert.NotEqual(Entity.Number.Real.PositiveInfinity, Definite("1/sqrt(x^2 + x)", "-oo", "2").Evaled);
            Assert.Equal(Entity.Number.Real.PositiveInfinity, Definite("1/sqrt(x^2 + x)", "-oo", "-1").Evaled);
        }

        // As close as the quadrature is given to.
        private static void AgreesWithin(Entity got, double real, double imaginary, string what)
        {
            Assert.DoesNotContain(got.Nodes, node => node is Entity.Integralf);
            var value = got.EvalNumerical();
            Assert.True(System.Math.Abs((double)value.RealPart - real) + System.Math.Abs((double)value.ImaginaryPart - imaginary) < 1e-10,
                $"{what} is {got} = {value}, where it is {real} + {imaginary}i");
        }
    }
}
