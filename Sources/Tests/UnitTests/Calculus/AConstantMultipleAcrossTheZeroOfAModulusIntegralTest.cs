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
    /// Whether one function is a constant multiple of another was decided at 0.29, 0.61, 1.43 and 3.17. The multiple of
    /// <c>abs(x - 5)</c> to <c>x - 5</c> is -1 at all four and 1 above 5, so the antiderivative of
    /// <c>sqrt(abs(2 x - 10)) abs(x - 5)</c> was the negative of one there.
    /// https://github.com/asc-community/AngouriMath/issues/3159
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AConstantMultipleAcrossTheZeroOfAModulusIntegralTest
    {
        /// <summary>The values, exact or by mpmath's quad at 25 digits.</summary>
        [Theory]
        [InlineData("sqrt(abs(2 x - 10)) * abs(x - 5)", "5", "6", "2 sqrt(2)/5")]
        [InlineData("sqrt(abs(2 x - 10)) * abs(x - 5)", "3", "8", "16/5 + 18 sqrt(6)/5")]
        [InlineData("sqrt(abs(2 x + 2)) * abs(x + 1)", "-2", "-1", "2 sqrt(2)/5")]
        [InlineData("sqrt(abs(2 x + 2)) * abs(x + 1)", "-2", "1", "16/5 + 2 sqrt(2)/5")]
        [InlineData("abs(x - 5) * abs(5 - x)^(3/2)", "5", "6", "2/7")]
        [InlineData("sqrt(abs(x + 2)) * sin(sgn(x + 2))", "-3", "-2", "-2 sin(1)/3")]
        [InlineData("sqrt(abs(x - 5)) * sgn(x - 5)", "0", "7", "4 sqrt(2)/3 - 10 sqrt(5)/3")]
        [InlineData("abs(x - 5) * sgn(x - 5)^3", "6", "7", "3/2")]
        [InlineData("abs(x - 1) * sgn(x - 1)^3", "6", "7", "11/2")]
        public void OverARange(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, not {expected}");
        }

        /// <summary>
        /// The derivative on both sides of every zero, for a linear, a polynomial and a logarithm under the modulus. An
        /// integral left as written is right too, and <paramref name="answered"/> says which are answered.
        /// </summary>
        [Theory]
        [InlineData("sqrt(abs(2 x - 10)) * abs(x - 5)", false)]
        [InlineData("sqrt(abs(2 x + 2)) * abs(x + 1)", false)]
        [InlineData("abs(x - 5) / sqrt(abs(2 x - 10))", false)]
        [InlineData("1 / (sqrt(abs(x - 5)) * sgn(x - 5))", true)]
        [InlineData("((x + 7)^2)^(3/4) * abs(x + 7)", true)]
        [InlineData("sqrt(abs(x^2 - 16)) * x * sgn(x^2 - 16)", true)]
        [InlineData("sqrt(abs(x^3 - 30)) * x^2 * sgn(x^3 - 30)", true)]
        [InlineData("sqrt(abs(x)) * x", true)]
        [InlineData("abs(x^2 - 16) * x", true)]
        [InlineData("abs(5 - x) * sqrt(abs(x - 5))", false)]
        [InlineData("sqrt(abs(x + 1)) * (x + 1) * sgn(3 x + 3)", false)]
        [InlineData("sqrt(abs(ln(x) - 3)) / x", false)]
        [InlineData("1 / abs(6 - x) * sqrt(abs(x - 6))", false)]
        public void AnAntiderivativeOnEitherSideOfTheZero(string integrand, bool answered)
        {
            var antiderivative = integrand.ToEntity().Integrate("x");
            if (antiderivative.Nodes.Any(node => node is Integralf))
            {
                Assert.False(answered, $"{integrand} was left as written");
                return;
            }
            var atZero = antiderivative.Substitute("C", 0);
            foreach (var at in new[] { "-31/4", "-13/4", "-9/8", "1/3", "9/4", "21/4", "15/2", "25" })
            {
                var expected = integrand.ToEntity().Substitute("x", at.ToEntity()).EvalNumerical();
                if (expected is not Number.Real)
                    continue;
                Entity step = "10^(-20)".ToEntity();
                var slope = ((atZero.Substitute("x", at.ToEntity() + step) - atZero.Substitute("x", at.ToEntity() - step)) / (2 * step)).EvalNumerical();
                Assert.True((slope - expected).Abs() < 1e-8 * (1 + (double)expected.Abs()), $"{antiderivative} has the derivative {slope} at {at}, not {expected}");
            }
        }
    }
}
