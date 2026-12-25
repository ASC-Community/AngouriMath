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
    /// A substitution <c>u = x^3</c> went inside <c>derivative(abs(a + x^3), x)</c>, which became
    /// <c>derivative(abs(a + u), x)</c>, 0. By parts leaves such a derivative of every modulus with a symbol in it, so
    /// <c>ln(1 + abs(a + x^3))</c> was integrated as a constant.
    /// https://github.com/asc-community/AngouriMath/issues/3160
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ADerivativeLeftStandingIsNotSubstitutedIntoIntegralTest
    {
        /// <summary>The derivative of the answer is the integrand, or the integral is left as written.</summary>
        [Theory]
        [InlineData("ln(1 + abs(a + x^3))", false)]
        [InlineData("x ln(1 + abs(a + x^2))", false)]
        [InlineData("x ln(2 + abs(a + x^2))", false)]
        [InlineData("ln(x) abs(a + x^3)", false)]
        [InlineData("abs(a + x^3) e^x", false)]
        [InlineData("abs(x^2 - a) arctan(x)", false)]
        [InlineData("abs(x^3 + a) arctan(x)", false)]
        [InlineData("arctan(abs(a x)) / x^(1/3)", false)]
        [InlineData("x abs(a + x^2)", true)]
        [InlineData("x^2 abs(a + x^3)", true)]
        [InlineData("x^5 abs(a + x^3)", true)]
        [InlineData("x^2 ln(abs(a + x^3))", true)]
        [InlineData("abs(a + x)^3", false)]
        public void TheDerivativeOfTheAnswerIsTheIntegrand(string integrand, bool answered)
        {
            var antiderivative = integrand.ToEntity().Integrate("x");
            if (antiderivative.Nodes.Any(node => node is Integralf))
            {
                Assert.False(answered, $"{integrand} was left as written");
                return;
            }
            Entity step = "10^(-20)".ToEntity();
            foreach (var a in new[] { "1", "-1/2" })
                foreach (var at in new[] { "1/3", "5/4", "11/4" })
                {
                    var atZero = antiderivative.Substitute("C", 0).Substitute("a", a.ToEntity());
                    var expected = integrand.ToEntity().Substitute("a", a.ToEntity()).Substitute("x", at.ToEntity()).EvalNumerical();
                    var slope = ((atZero.Substitute("x", at.ToEntity() + step) - atZero.Substitute("x", at.ToEntity() - step)) / (2 * step)).EvalNumerical();
                    Assert.True((slope - expected).Abs() < 1e-8 * (1 + (double)expected.Abs()), $"{antiderivative} has the derivative {slope} at x = {at}, a = {a}, not {expected}");
                }
        }

        /// <summary>The chain rule read backwards, for a derivative that has no closed form.</summary>
        [Theory]
        [InlineData("derivative(abs(a + x^3), x)", "abs(a + x^3)")]
        [InlineData("2 derivative(abs(a + x^3), x)", "2 abs(a + x^3)")]
        [InlineData("derivative(abs(a + x^3), x) + x", "abs(a + x^3) + x^2 / 2")]
        [InlineData("derivative(abs(a + x^3), x) abs(a + x^3)", "abs(a + x^3)^2 / 2")]
        [InlineData("derivative(abs(a + x^3), x) / (1 + abs(a + x^3))", "ln(1 + abs(a + x^3))")]
        [InlineData("derivative(apply(f, x), x) cos(apply(f, x))", "sin(apply(f, x))")]
        [InlineData("derivative(apply(f, x), x) / apply(f, x)", "ln(apply(f, x))")]
        public void OfAFunctionTimesItsDerivative(string integrand, string expected)
        {
            var antiderivative = integrand.ToEntity().Integrate("x");
            Assert.Equal(expected.ToEntity().Simplify(), antiderivative.Substitute("C", 0).Simplify());
        }

        /// <summary>
        /// Nothing under an operator is taken out of it: not a power of x from a derivative by x, and not a factor that
        /// holds the variable an inner integral is over.
        /// </summary>
        [Theory]
        [InlineData("x derivative(abs(a + x^3), x)")]
        [InlineData("x^2 derivative(abs(a + x^3), x)")]
        [InlineData("x derivative(abs(a + x^2), x)")]
        [InlineData("x integral(e^(t^3 x^2) sin(t), t, 0, 1)")]
        [InlineData("x^2 integral(e^(x^3 t^3) cos(t), t)")]
        public void IsLeftAsWritten(string integrand)
            => Assert.Contains(integrand.ToEntity().Integrate("x").Nodes, node => node is Integralf { Var: Variable { Name: "x" } });

        /// <summary>
        /// The derivative of a sign or an <c>arg</c> of something real is 0 between its jumps, and those are the bounds' to
        /// count.
        /// </summary>
        [Theory]
        [InlineData("e^x sgn(a + x^3)", "e^x sgn(a + x^3)")]
        [InlineData("ln(x) sgn(a + x^2)", "x sgn(a + x^2) (ln(x) - 1)")]
        [InlineData("arctan(x) sgn(a + x^3)", "sgn(a + x^3) (x arctan(x) - ln(1 + x^2) / 2)")]
        [InlineData("e^x arg(sqrt(x))", "e^x arg(sqrt(x))")]
        [InlineData("e^x arg(a + x^2)", "e^x arg(a + x^2)")]
        [InlineData("ln(x) arg(x^2 - 1)", "x arg(x^2 - 1) (ln(x) - 1)")]
        [InlineData("derivative(sgn(a + x^3), x)", "0")]
        public void ASignIsAConstantBetweenItsJumps(string integrand, string expected)
        {
            var antiderivative = integrand.ToEntity().Integrate("x");
            Assert.DoesNotContain(antiderivative.Nodes, node => node is Integralf);
            foreach (var at in new[] { "1/3", "3/4", "11/4" })
            {
                var difference = (antiderivative.Substitute("C", 0) - expected.ToEntity()).Substitute("a", "-1/2".ToEntity()).Substitute("x", at.ToEntity());
                Assert.True(difference.EvalNumerical().Abs() < 1e-12, $"{antiderivative}, not {expected}");
            }
        }

        /// <summary>Checked with mpmath's quad, split at the jumps.</summary>
        [Theory]
        [InlineData("e^x arg(x^2 - 1)", "-2", "2", "pi (e - e^(-1))")]
        [InlineData("e^x arg(x - 1)", "0", "3", "pi (e - 1)")]
        [InlineData("e^x arg(1 - x)", "0", "3", "pi (e^3 - e)")]
        [InlineData("e^x arg(x)", "-1", "2", "pi (1 - e^(-1))")]
        [InlineData("ln(x) arg(x^2 - 2)", "1", "3", "pi (sqrt(2) ln(2) / 2 - sqrt(2) + 1)")]
        public void AcrossTheJumpsOfAnArgument(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity());
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{integral}, not {expected}");
        }

        /// <summary>The value was <c>ln(1 + abs(1 + a))</c>, 1.0986 at a = 1, for 0.8035.</summary>
        [Fact]
        public void OverARange()
        {
            var integral = "ln(1 + abs(a + x^3))".ToEntity().Integrate("x", 0, 1);
            Assert.Contains(integral.Nodes, node => node is Integralf);
        }
    }
}
