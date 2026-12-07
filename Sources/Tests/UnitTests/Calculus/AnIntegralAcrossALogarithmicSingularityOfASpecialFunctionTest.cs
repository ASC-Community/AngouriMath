//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// <c>Ei</c>, <c>Ci</c> and <c>Chi</c> are <c>ln(abs(u))</c> plus a continuous part near <c>u = 0</c>, and <c>li</c>
    /// near <c>u = 1</c>; <c>Ci</c>, <c>Chi</c> and <c>li</c> also step by <c>i pi</c> there or at <c>u = 0</c>. A
    /// definite integral was taken through them as though they were continuous, so the integral of <c>e^x/x</c> over
    /// <c>[-1, 2]</c> was <c>Ei(2) - Ei(-1)</c> where it diverges, and that of <c>x li(sqrt(x))</c> over <c>[-2, 2]</c>
    /// was <c>pi/2</c> off in its imaginary part. Values checked against mpmath.
    /// https://github.com/asc-community/AngouriMath/issues/2716
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnIntegralAcrossALogarithmicSingularityOfASpecialFunctionTest
    {
        [Theory]
        [InlineData("exp(x)/x", "-1", "2")]
        [InlineData("exp(2x)/x", "-1", "2")]
        [InlineData("exp(-x)/x", "-1", "1")]
        [InlineData("exp(x + 1)/(1 + x)", "-2", "2")]
        [InlineData("1/ln(x)", "1/2", "3/2")]
        [InlineData("1/ln(x)", "1/2", "2")]
        [InlineData("x/ln(x)", "1/2", "2")]
        [InlineData("cos(x)/x", "-1", "1")]
        [InlineData("cos(x)/x", "-1", "2")]
        [InlineData("cosh(x)/x", "-1", "2")]
        [InlineData("cos(x^2)/x", "-pi", "pi")]
        public void ADivergentIntegralHasNoValue(string integrand, string from, string to)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.True(integral.Evaled.IsNaN, $"{integrand} over [{from}, {to}] was {integral}");
        }

        [Theory]
        [InlineData("exp(x)/x", "0", "2", "+oo")]
        [InlineData("exp(x)/x", "-2", "0", "-oo")]
        [InlineData("cos(x)/x", "0", "1", "+oo")]
        public void AnIntegralDivergingToOneSideIsThatInfinity(string integrand, string from, string to, string expected)
            => Assert.Equal(expected.ToEntity().Evaled,
                integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify().Evaled);

        [Theory]
        [InlineData("sin(x)/x", "-1", "1", "1.89216614073437", "0")]
        [InlineData("sinh(x)/x", "-1", "2", "3.55881830873070", "0")]
        [InlineData("(exp(x) - 1)/x", "-1", "2", "4.48047110983747", "0")]
        [InlineData("Ei(x)", "-1", "1", "-0.674668505327186", "0")]
        [InlineData("Ci(x)", "-1", "1", "-1.00813412381386", "3.14159265358979")]
        [InlineData("Chi(x)", "-1", "1", "-0.674668505327186", "3.14159265358979")]
        [InlineData("li(x)", "0", "2", "-0.877257534804065", "0")]
        [InlineData("x * li(sqrt(x))", "-2", "2", "-3.33120060698478", "-5.91009570163854")]
        [InlineData("x * li(sqrt(x))", "0", "2", "-2.22050315016790", "0")]
        [InlineData("Ci(sqrt(x))", "-1", "1", "0.161377014376582", "1.57079632679490")]
        [InlineData("x * Ci(sqrt(x))", "-1", "1", "-0.166759267132961", "-0.785398163397448")]
        [InlineData("abs(x - 1/2) * Chi(-x)", "-1", "1", "-0.195621447040727", "0.785398163397448")]
        [InlineData("ln(ln(x))", "0", "2", "-1.77818962128082", "3.14159265358979")]
        public void AConvergentIntegralIsItsValue(string integrand, string from, string to, string re, string im)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral.EvalNumerical() - Number.Complex.Create(re.ToEntity().EvalNumerical().RealPart,
                im.ToEntity().EvalNumerical().RealPart)).Abs();
            Assert.True(difference < 1e-12, $"{integrand} over [{from}, {to}] was {integral}");
        }

        /// <summary>
        /// A logarithm in the antiderivative was taken of its argument's modulus wherever the argument was negative in
        /// the range, which drops <c>i pi</c> times its coefficient. That is a constant between the breaks only where the
        /// coefficient is one. Through the breaks at the singularities of <c>li(2x)</c>, the integral of
        /// <c>ln(x) li(2x)</c> over <c>[-pi, pi]</c> was <c>pi (li(-2 pi) + li(2 pi)) (ln(pi) - 1)</c>, 1.784 + 2.217i.
        /// Left unevaluated is not wrong; a value must be the right one.
        /// </summary>
        [Theory]
        [InlineData("ln(x) * li(2x)", "-pi", "pi", "-34.8874626534103", "2.17066986260916")]
        [InlineData("ln(x) * li(2x)", "-pi", "-1", "-29.4941728019125", "5.26934525790215")]
        [InlineData("ln(x) * li(2x)", "-1", "-1/2", "-5.63414529648856", "-0.446022010501057")]
        [InlineData("x * ln(x)", "-2", "-1", "-0.636294361119891", "-4.71238898038469")]
        [InlineData("ln(x)", "-2", "-1", "0.386294361119891", "3.14159265358979")]
        [InlineData("1/x", "-2", "-1", "-0.693147180559945", "0")]
        public void ALogarithmWithACoefficientKeepsItsImaginaryPart(string integrand, string from, string to, string re, string im)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            if (integral.Nodes.Any(node => node is Integralf))
                return;
            var difference = (integral.EvalNumerical() - Number.Complex.Create(re.ToEntity().EvalNumerical().RealPart,
                im.ToEntity().EvalNumerical().RealPart)).Abs();
            Assert.True(difference < 1e-12, $"{integrand} over [{from}, {to}] was {integral}");
        }

        /// <summary>
        /// The limits the integrals above are taken through, at the singular point from a side where the argument is
        /// off the positive reals.
        /// </summary>
        [Theory]
        [InlineData("Ei(2 ln(-x))", "0", ApproachFrom.Right, "i pi")]
        [InlineData("Ei(5 ln(sqrt(x)))", "0", ApproachFrom.Left, "i pi")]
        [InlineData("Ei(-1/x + i)", "0", ApproachFrom.Right, "i pi")]
        [InlineData("Ei(-1/x - i)", "0", ApproachFrom.Right, "-i pi")]
        [InlineData("li(x)", "0", ApproachFrom.Left, "i pi")]
        [InlineData("li(x)", "0", ApproachFrom.Right, "0")]
        [InlineData("x li(-x) + Ei(2 ln(-x))", "0", ApproachFrom.Right, "i pi")]
        [InlineData("Ci(x)", "0", ApproachFrom.Left, "-oo")]
        [InlineData("Chi(x)", "0", ApproachFrom.Left, "-oo")]
        [InlineData("Ci(x) - ln(x)", "0", ApproachFrom.Left, "eulergamma")]
        [InlineData("Chi(x) - ln(x)", "0", ApproachFrom.Left, "eulergamma")]
        public void ALimitThroughTheSingularity(string expr, string dest, ApproachFrom side, string expected)
        {
            var limit = expr.ToEntity().Limit("x", dest.ToEntity(), side);
            Assert.DoesNotContain(limit.Nodes, node => node is Limitf);
            Assert.True(limit.Evaled == expected.ToEntity().Evaled
                || (limit - expected.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{expr} at {dest} from the {side} was {limit}");
        }

        /// <summary>
        /// The side of the real line an argument tending to an infinity is on is read at points beside the destination,
        /// and was read exactly: <c>gamma(x^x)</c> at 100 asked for the factorial of <c>100^100 - 1</c>, and the limit
        /// threw where it is <c>pi/2</c>. Read in decimals it is past the exponents, and an argument real by its
        /// structure is not read at all. Each value checked against mpmath at 50 digits.
        /// </summary>
        [Theory]
        [InlineData("Si(gamma(x^x))", "+oo", ApproachFrom.BothSides, "pi/2")]
        [InlineData("erf(gamma(x^x))", "+oo", ApproachFrom.BothSides, "1")]
        [InlineData("erfc(gamma(x^x))", "+oo", ApproachFrom.BothSides, "0")]
        [InlineData("Ei(-gamma(x^x))", "+oo", ApproachFrom.BothSides, "0")]
        [InlineData("Chi(gamma(gamma(x)))", "+oo", ApproachFrom.BothSides, "+oo")]
        [InlineData("Si(-exp(exp(x)))", "+oo", ApproachFrom.BothSides, "-pi/2")]
        [InlineData("Si(ln(-gamma(x^x)))", "+oo", ApproachFrom.BothSides, "pi/2")]
        [InlineData("Ci(ln(-gamma(x^x)))", "+oo", ApproachFrom.BothSides, "0")]
        [InlineData("Ei(i - gamma(-1/x))", "0", ApproachFrom.Left, "i pi")]
        [InlineData("Ei(-i - gamma(1/x))", "0", ApproachFrom.Right, "-i pi")]
        public void AnArgumentPastTheExponentsIsNotComputed(string expr, string dest, ApproachFrom side, string expected)
            => ALimitThroughTheSingularity(expr, dest, side, expected);

        /// <summary>
        /// Where the side cannot be read the limit is left as it is. <c>Shi(gamma(x^x) - i)</c> tends to an infinity in
        /// the direction <c>e^(-i)</c> and was <c>+oo</c>; <c>-x^x</c> at <c>-oo</c> changes sign at every integer, and
        /// <c>li</c> of it, which has no limit, was <c>i pi</c> from the even points 100 and 1000.
        /// </summary>
        [Theory]
        [InlineData("Shi(gamma(x^x) - i)", "+oo", ApproachFrom.BothSides)]
        [InlineData("Ei(gamma(x^x) - i)", "+oo", ApproachFrom.BothSides)]
        [InlineData("erfi(-i - gamma(1/x))", "0", ApproachFrom.Right)]
        [InlineData("li(-x^x)", "-oo", ApproachFrom.BothSides)]
        public void AnArgumentWhoseSideIsNotReadIsLeftUnevaluated(string expr, string dest, ApproachFrom side)
        {
            var limit = expr.ToEntity().Limit("x", dest.ToEntity(), side);
            Assert.Contains(limit.Nodes, node => node is Limitf);
        }

        /// <summary>
        /// An integral diverging off the real line is the infinity in the direction its value takes for every way the
        /// bounds go, and has no value where that direction depends on how they go. The imaginary part of
        /// <c>x^2 artanh(x + 1)</c> over <c>[-R1, R2]</c> grows like <c>pi (R1^3 + R2^3) / 6</c> and the real part like
        /// <c>(R2^2 - R1^2) / 2</c>, of either sign, so the direction is <c>i</c>; it was <c>-oo + +ooi</c>, the parts of the
        /// two ends added one by one. <c>sqrt(x)</c> over <c>[-R1, R2]</c> is <c>2/3 (R2^(3/2) + i R1^(3/2))</c>, whose
        /// direction is any between 1 and <c>i</c>, and was <c>+oo + +ooi</c>. Checked against mpmath over <c>[-R, a R]</c>
        /// for several <c>a</c>.
        /// </summary>
        [Theory]
        [InlineData("x^2 * artanh(x + 1)", "-oo", "+oo")]
        [InlineData("x^2 * artanh(x + 1)", "-oo", "-2")]
        [InlineData("x^2 * artanh(1 - x)", "3", "+oo")]
        [InlineData("x + i * x^2", "-oo", "+oo")]
        public void AnIntegralDivergingUpTheImaginaryAxisIsPlusInfinityTimesI(string integrand, string from, string to)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.True(integral.Evaled is Number.Complex { RealPart.IsFinite: true, ImaginaryPart: { IsFinite: false, IsPositive: true } },
                $"{integrand} over [{from}, {to}] was {integral}");
        }

        [Theory]
        [InlineData("sqrt(x)", "-oo", "+oo")]
        [InlineData("x^2 * sqrt(x)", "-oo", "+oo")]
        public void AnIntegralDivergingInADirectionTheBoundsDecideHasNoValue(string integrand, string from, string to)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.True(integral.Evaled.IsNaN, $"{integrand} over [{from}, {to}] was {integral}");
        }

        /// <summary>
        /// A step function's integral over a unit interval, found for every step at once, was 0 times an infinity at
        /// one step.
        /// </summary>
        [Theory]
        [InlineData("floor(x)/x", "0", "1", "0")]
        [InlineData("floor(x)/x", "0", "3", "1.50407739677627")]
        [InlineData("floor(x) * Si(1/x)", "-pi", "pi", "5.79731491914639")]
        public void AStepTimesAPoleAtItsZeroIsItsValue(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12,
                $"{integrand} over [{from}, {to}] was {integral}");
        }
    }
}
