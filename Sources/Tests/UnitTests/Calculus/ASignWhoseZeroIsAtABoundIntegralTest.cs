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
    /// An antiderivative holding <c>sgn(u)</c> was taken at a bound where <c>u</c> is zero, where <c>sgn(u)</c> is 0,
    /// rather than at its limit from inside the range: <c>e^x sgn(x)</c> over <c>[0, 1/2]</c> was <c>sqrt(e)</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2714
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ASignWhoseZeroIsAtABoundIntegralTest
    {
        /// <summary>The values, checked against mpmath's quad at 50 digits.</summary>
        [Theory]
        [InlineData("exp(x) * sgn(x)", "0", "1/2", "sqrt(e) - 1")]
        [InlineData("exp(x) * sgn(x)", "-1/2", "0", "e^(-1/2) - 1")]
        [InlineData("exp(x) * sgn(x)", "1/2", "0", "1 - sqrt(e)")]
        [InlineData("exp(x) * abs(x)", "0", "1/2", "1 - sqrt(e)/2")]
        [InlineData("abs(ln(x))", "1", "2", "2 ln(2) - 1")]
        [InlineData("abs(ln(x))", "1/2", "1", "1/2 - ln(2)/2")]
        [InlineData("sgn(1 - x^2) * x^2", "0", "1", "1/3")]
        [InlineData("sgn(1 - x^2) * x^2", "-1", "1", "2/3")]
        [InlineData("sgn(x^2 - 1) * x^2", "-2", "1", "5/3")]
        [InlineData("exp(-x) * abs(sin(x))", "0", "pi", "(1 + e^(-pi))/2")]
        [InlineData("exp(-x) * abs(sin(x))", "0", "2 pi", "(1 + e^(-pi))^2/2")]
        [InlineData("sgn(sin(x)) * cosh(x)", "0", "2 pi", "2 sinh(pi) - sinh(2 pi)")]
        [InlineData("Si(x) * sgn(1 - x)", "-1", "1", "0")]
        [InlineData("sqrt(1 - x) * sgn(x + 1)", "-1", "0", "2/3 (2 sqrt(2) - 1)")]
        [InlineData("x * sgn(x - 1)", "0", "1", "-1/2")]
        public void TheSignIsTakenFromInsideTheRange(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, not {expected}");
        }

        /// <summary>
        /// The library's <c>arccotan</c> has range <c>(-pi/2, pi/2]</c>, so <c>arccotan(0) = pi/2</c> and it tends to
        /// <c>-pi/2</c> as its argument rises to 0. An antiderivative holding it was taken at a bound where its argument is
        /// 0 rather than at its limit from inside the range: <c>x arccotan(x)</c> over <c>[-1, 0]</c> was <c>(pi + 1)/2</c>.
        /// Checked against mpmath's quad of <c>atan(1/u)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2856
        /// </summary>
        [Theory]
        [InlineData("x * arccotan(x)", "-1", "0", "1/2")]
        [InlineData("x * arccotan(x)", "0", "-1", "-1/2")]
        [InlineData("x^3 * arccotan(x)", "-1", "0", "pi/8 - 1/6")]
        [InlineData("x * arccotan(x^2 - 1)", "0", "1", "-pi/8 - ln(2)/4")]
        [InlineData("x * arccotan(x)", "0", "1", "1/2")]
        [InlineData("x * arccotan(x)", "-1", "1", "1")]
        [InlineData("x * arccotan(x^2 - 1)", "1", "2", "1.05827210484347471110660478521")]
        public void Issue2856_AnArccotanWhoseZeroIsAtABound(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, not {expected}");
        }

        /// <summary>
        /// <c>sgn(u)</c> and <c>abs(u)</c> are integrated as steps of a real <c>u</c>; where <c>u</c> is not real on part
        /// of the range, the antiderivative that holds them constant between zeros is not one. Each was answered wrongly: <c>sgn(ln(x))</c> over <c>[-2, -1]</c> as <c>-i + 2 sgn(ln(-2))</c>. Either left as written
        /// or answered with the value mpmath's quad gives with <c>sgn(z) = z/abs(z)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2791
        /// </summary>
        [Theory]
        [InlineData("1/sqrt(x) * sgn(ln(x))", "-pi", "pi", "2.7385501924194600830", "0.55570052002061706374")]
        [InlineData("sgn(ln(x))", "-2", "-1", "0.12137098118218687754", "0.99067389768703830198")]
        [InlineData("abs(ln(x))", "-2", "-1", "3.1713373886516396078", "0")]
        [InlineData("abs(x + i)", "0", "1", "1.1477935746963190370", "0")]
        [InlineData("sgn(x + i)", "0", "1", "0.41421356237309504880", "0.88137358701954302523")]
        [InlineData("x * sgn(x^2 + i)", "0", "1", "0.20710678118654752440", "0.44068679350977151262")]
        [InlineData("sgn(sqrt(x) - 1)", "-1", "4", "1.1715728752538099024", "0.53283997535355202357")]
        [InlineData("abs(arcsin(x))", "-2", "2", "4.8050612377473830520", "0")]
        public void Issue2791_ASignOfANonRealArgumentIsNotAStep(string integrand, string from, string to, string re, string im)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            if (integral.Nodes.Any(node => node is Integralf))
                return;
            var difference = (integral - (re.ToEntity() + im.ToEntity() * MathS.i)).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}");
        }

        /// <summary>
        /// A sign whose argument keeps one phase off the real line over the range is that phase there, and is integrated
        /// as the constant it is: <c>sgn(sqrt(x))^2</c> over <c>[-2, -1]</c> was 1, through <c>sgn(u)^2 = 1</c>, and
        /// <c>e^x sgn(sqrt(1 - x^2))</c> over <c>[-2, -1]</c> was <c>-i/e^2</c>, through <c>sgn(0)</c> at -1. Checked against
        /// mpmath's quad.
        /// </summary>
        [Theory]
        [InlineData("sgn(sqrt(x))^2", "-2", "-1", "-1")]
        [InlineData("sgn(arccos(x))^2", "2", "5", "-3")]
        [InlineData("exp(x) * sgn(sqrt(1 - x^2))", "-2", "-1", "i (e^(-1) - e^(-2))")]
        [InlineData("exp(x) * sgn(sqrt(x^2 - 1))", "-1", "1", "i (e - e^(-1))")]
        [InlineData("exp(x) * sgn(x sqrt(x))", "-1", "0", "-i (1 - e^(-1))")]
        [InlineData("x * sgn(sqrt(x - 1))", "-2", "-1", "-3/2 * i")]
        [InlineData("sgn(i x)", "0", "2", "2 * i")]
        public void Issue2791_AConstantPhaseIsIntegratedAsItsValue(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, not {expected}");
        }

        /// <summary>
        /// <c>Re</c>, <c>Im</c>, <c>arg</c> and <c>conj</c> of an argument off the real line were integrated as for a real
        /// one: <c>e^x Im(sqrt(x))</c> over <c>[-1, 1]</c> was <c>-1/e</c>, through <c>Im(sqrt(x)) e^x</c>. Along a real
        /// <c>x</c> each commutes with the integral, and <c>arg(u)</c> is <c>Im(ln(u))</c>. Checked against mpmath's quad.
        /// https://github.com/asc-community/AngouriMath/issues/2808
        /// </summary>
        [Theory]
        [InlineData("exp(x) * Im(sqrt(x))", "-1", "1", "0.37894469164098470380394366597", "0")]
        [InlineData("exp(x) * Im(sqrt(x))", "-4", "-1", "0.466505421343968615576101327397", "0")]
        [InlineData("exp(x) * Re(sqrt(x))", "-1", "1", "1.2556300825518636265562388845", "0")]
        [InlineData("conj(x * sqrt(x))", "-1", "0", "0", "0.4")]
        [InlineData("conj(exp(i x))", "0", "1", "0.84147098480789650665250232163", "-0.459697694131860282599063392557")]
        public void Issue2808_APartIsIntegratedByItsValue(string integrand, string from, string to, string re, string im)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - (re.ToEntity() + im.ToEntity() * MathS.i)).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}");
        }

        /// <summary>
        /// Left as written, or answered with the value mpmath's quad gives. <c>e^x arg(sqrt(x) - 1)</c> over
        /// <c>[-1/2, 1/2]</c> was <c>3.6474</c>; <c>e^x arg(x^(1/3))</c> over <c>[-1, 1]</c> was <c>-pi/e</c>, through
        /// <c>arg(x^(1/3)) e^x</c> taken across the step at 0, where it is <c>pi (1 - 1/e)</c>; and the integral of
        /// <c>sqrt(x^2 - 1)/(1 + x^2)</c> over <c>[-1, 1]</c> is answered 0, so its imaginary part is not taken from it.
        /// <c>e^x arg(sqrt(x))</c> over <c>[-1, 1]</c> was <c>-pi/(2 e)</c>.
        /// </summary>
        [Theory]
        [InlineData("exp(x) * arg(sqrt(x) - 1)", "-1/2", "1/2", "3.11186825848822685727680790859")]
        [InlineData("exp(x) * arg(x^(1/3))", "-1", "1", "1.98586530379887")]
        [InlineData("Im(sqrt(x^2 - 1)) / (1 + x^2)", "-1", "1", "1.30129028456857")]
        [InlineData("exp(x) * arg(sqrt(x))", "-1", "1", "0.992932651899435760276275099983")]
        [InlineData("exp(x) * arg(x * sqrt(x))", "-3", "2", "-1.49259098268076954880444340584")]
        [InlineData("Re(ln(x))", "0", "2", "2 ln(2) - 2")]
        public void Issue2808_APartOffTheLineIsNotReadAsReal(string integrand, string from, string to, string value)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            if (integral.Nodes.Any(node => node is Integralf))
                return;
            Assert.True((integral - value.ToEntity()).EvalNumerical().Abs() < 1e-10, $"{integrand} from {from} to {to} was {integral}");
        }

        /// <summary>Where the parts were answered before, they still are.</summary>
        [Theory]
        [InlineData("Im(ln(x))", "-1", "1", "pi")]
        [InlineData("conj(ln(x))", "-1", "1", "-2 - i pi")]
        [InlineData("exp(x) * Re(i x + 1)", "0", "1", "e - 1")]
        [InlineData("Im(ln(x) + i)", "-2", "-1", "pi + 1")]
        [InlineData("conj(ln(x) + i)", "-2", "-1", "2 ln(2) - 1 - i (pi + 1)")]
        public void Issue2808_APartStillAnswered(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}");
        }

        /// <summary>Between bounds that are not numbers, any real <c>x</c> may be in the range, a negative one too.</summary>
        [Fact]
        public void Issue2791_ASignOfALogarithmBetweenSymbolicBounds()
        {
            var integral = "sgn(ln(x))".ToEntity().Integrate("x", "a", "b").Simplify();
            if (integral.Nodes.Any(node => node is Integralf))
                return;
            var value = integral.Substitute("a", -2).Substitute("b", -1).EvalNumerical();
            Assert.True((value - ("0.12137098118218687754".ToEntity() + "0.99067389768703830198".ToEntity() * MathS.i)
                .EvalNumerical()).Abs() < 1e-12, $"sgn(ln(x)) from a to b was {integral}");
        }

        /// <summary>Where the argument is real over the range, the step is integrated as before.</summary>
        [Theory]
        [InlineData("sgn(ln(x))", "1/2", "2", "1/2")]
        [InlineData("abs(ln(x))", "1/2", "2", "3/2 ln(2) - 1/2")]
        [InlineData("abs(arcsin(x))", "-1", "1", "pi - 2")]
        [InlineData("sgn(sqrt(x) - 1)", "0", "4", "2")]
        public void Issue2791_ARealArgumentIsStillAStep(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, not {expected}");
        }

        /// <summary>
        /// Over a half-line the zeros of <c>sin(x)</c> cannot all be listed, and the jumps of the antiderivative at them
        /// cannot be counted, so the integral is left as written rather than answered as 0.
        /// </summary>
        [Theory]
        [InlineData("exp(-x) * abs(sin(x))", "coth(pi/2)/2")]
        [InlineData("exp(-x) * abs(cos(x))", "0.71726860404734789718844565912759918578575380285527")]
        public void UncountedJumpsAreNotAnswered(string integrand, string value)
        {
            var integral = integrand.ToEntity().Integrate("x", 0, "+oo".ToEntity()).Simplify();
            Assert.True(integral.Nodes.Any(node => node is Integralf)
                || (integral - value.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{integrand} over [0, +oo) was {integral}");
        }
    }
}
