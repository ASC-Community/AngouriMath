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
    }
}
