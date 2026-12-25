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
    /// The jump of an antiderivative was taken half way at a bound that is there for one value of a symbol, as <c>sgn(0)</c>
    /// is, where <c>arccotan(0)</c> is the limit from above: the integral of <c>x arccotan(x - 1)</c> from <c>a</c> to 2 was off
    /// by <c>pi/4</c> at <c>a = 1</c>. https://github.com/asc-community/AngouriMath/issues/3164
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AJumpAtASymbolicBoundIntegralTest
    {
        /// <summary>The values, from mpmath's quad with <c>atan(1/u)</c> for <c>arccotan(u)</c>.</summary>
        [Theory]
        [InlineData("x * arccotan(x - 1)", "a", "2", "1", 1.631971753677421)]
        [InlineData("x * arccotan(x - 1)", "a", "2", "0", 1.0)]
        [InlineData("x * arccotan(x - 1)", "a", "2", "3/2", 0.8102558338994126)]
        [InlineData("x * arccotan(x - 1)", "a", "2", "2", 0.0)]
        [InlineData("x * arccotan(x - 1)", "a", "2", "3", -1.473763279645808)]
        [InlineData("x * arccotan(x - 1)", "0", "a", "1", -0.631971753677421)]
        [InlineData("x * arccotan(x - 1)", "0", "a", "1/2", -0.1233954043471291)]
        [InlineData("x * arccotan(x - 1)", "0", "a", "2", 1.0)]
        [InlineData("x^3 * arccotan(x - 1)", "a", "2", "1", 3.796828741826954)]
        [InlineData("x^3 * arccotan(x - 1)", "a", "2", "0", 3.452064830064115)]
        [InlineData("x * arccotan(1 - x)", "a", "2", "1", -1.631971753677421)]
        [InlineData("x * arccotan(1 - x)", "a", "2", "0", -1.0)]
        [InlineData("x * arccotan(1 - x)", "a", "2", "3/2", -0.8102558338994126)]
        [InlineData("x * arccotan(x - a)", "1", "a", "1", 0.0)]
        [InlineData("x * arccotan(x - a)", "1", "a", "0", -0.5)]
        [InlineData("x * arccotan(x - a)", "1", "a", "2", -1.763943507354842)]
        [InlineData("arccotan(x)^2 / (1 + x^2)", "a", "1", "0", 1.130437170635931)]
        [InlineData("arccotan(x)^2 / (1 + x^2)", "a", "1", "-1", 2.260874341271862)]
        [InlineData("arccotan(x)^2 / (1 + x^2)", "a", "1", "1/2", 0.2908819271800846)]
        [InlineData("sin(x) * cos(x) * arccotan(sin(x))", "1", "a", "pi", -0.3794378915572016)]
        [InlineData("sin(x) * cos(x) * arccotan(sin(x))", "1", "a", "3", -0.3647298948825492)]
        [InlineData("sin(x) * cos(x) * arccotan(sin(x))", "1", "a", "4", -0.6982303644695412)]
        [InlineData("sqrt((x + 1/2)^2) * e^(a x)", "-1", "-a", "1/2", 0.08254983372245235)]
        [InlineData("sqrt((x + 1/2)^2) * e^(a x)", "-1", "-a", "1/4", 0.1302908452196285)]
        [InlineData("sqrt((x + 1/2)^2) * e^(a x)", "-1", "-a", "3/4", 0.04820105662057929)]
        [InlineData("sqrt(x^2) * e^x", "-1", "a", "0", 0.2642411176571154)]
        [InlineData("sqrt(x^2) * e^x", "-1", "a", "1", 1.264241117657115)]
        [InlineData("sqrt(x^2) * e^x", "-1", "a", "-1/2", 0.1740371072260655)]
        [InlineData("x * sgn(x - 1)", "a", "2", "1", 1.5)]
        [InlineData("x * sgn(x - 1)", "a", "2", "0", 1.0)]
        [InlineData("x * sgn(x - 1)", "a", "2", "3", -2.5)]
        public void AtAValueOfTheSymbol(string integrand, string from, string to, string a, double expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity());
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var value = integral.Substitute("a", a.ToEntity()).EvalNumerical();
            Assert.True((value - expected).Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, which is {value} at a = {a}, not {expected}");
        }

        /// <summary>
        /// Which of its limits <c>arccotan(b x + c)</c> has where it jumps is as the sign of <c>b</c>. The value is the integral's,
        /// or there is none.
        /// </summary>
        [Theory]
        [InlineData("1", "-1", null)]
        [InlineData("-1", "1", 0.631971753677421)]
        [InlineData("1", "0", 0.5)]
        [InlineData("-1", "0", -0.5)]
        public void WhereTheSideIsAsTheSignOfASymbol(string b, string c, double? expected)
        {
            var value = "arccotan(b x + c) * x".ToEntity().Integrate("x", 0, 1).Substitute("b", b.ToEntity()).Substitute("c", c.ToEntity()).Evaled;
            if (expected is { } number)
                Assert.True((value.EvalNumerical() - number).Abs() < 1e-12, $"{value}, not {number}");
            else
                Assert.True(value.IsNaN, $"{value}");
        }
    }
}
