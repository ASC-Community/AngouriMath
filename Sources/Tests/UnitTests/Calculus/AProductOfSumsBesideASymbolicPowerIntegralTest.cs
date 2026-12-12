//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A whole power of a binomial in <c>x^n</c> beside a power of another with a symbol in its
    /// exponent, written out with the power kept beside each term: each term is a binomial
    /// differential in Chebyshev's third case. Rubi's 1.1.3.3.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/233">#233</a>
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AProductOfSumsBesideASymbolicPowerIntegralTest
    {
        // Integrated with n written as the number 23/10, so the exponents are numbers the
        // integrator can tell apart; and n past the wrap, so that x^n at a negative x is not
        // confined to a half-plane.
        [Theory]
        [InlineData("(a + b*x^n)^3*(c + d*x^n)^(-4 - 1/n)")]
        [InlineData("(a + b*x^n)^2*(c + d*x^n)^(-4 - 1/n)")]
        public void WrittenOutBesideThePower(string integrand)
        {
            var exact = integrand.ToEntity().Substitute("n", "23/10".ToEntity());
            var integral = exact.Integrate("x");
            var text = integral.Stringize();
            Assert.DoesNotContain("integral(", text);
            Assert.True(text.Length < 10000, $"{text.Length} characters of answer for {integrand}");
            AssertDifferentiatesBack(integrand, integral, exact, new[] { -1.2, -0.7, 0.3, 0.8, 1.3, 2.9 });
        }

        // With n a symbol, an answer that writes x^(1 + 2n) beside (c + d x^n)^(-3 - 1/n) reads a
        // negative x one way for the one and the other way for the other once n is a fraction:
        // at n = 1/6 and x = -1.2 its derivative was 7.08 + 38.7i off the integrand, and at
        // n = 23/10 -1.20 + 4.25i. So any answer is checked there, and none may be the honest one.
        // https://github.com/asc-community/AngouriMath/issues/2895
        [Theory]
        [InlineData("(a + b*x^n)^3*(c + d*x^n)^(-4 - 1/n)")]
        [InlineData("(a + b*x^n)^2*(c + d*x^n)^(-4 - 1/n)")]
        public void OverASymbolicPowerAnAnswerHoldsAtEveryFraction(string integrand)
        {
            var integral = integrand.ToEntity().Integrate("x");
            if (integral.Stringize().Contains("integral("))
                return;
            foreach (var n in new[] { "1/6", "23/10" })
                AssertDifferentiatesBack(integrand, integral.Substitute("n", n.ToEntity()),
                    integrand.ToEntity().Substitute("n", n.ToEntity()), new[] { -1.2, 0.8 });
        }

        private static void AssertDifferentiatesBack(string integrand, Entity integral, Entity exact, double[] points)
        {
            Entity Pinned(Entity e) => e.Substitute("a", 1.3).Substitute("b", 0.7).Substitute("c", 0.4).Substitute("d", 0.3);
            var derivative = Pinned(integral.Substitute("C", 0)).Differentiate("x");
            var original = Pinned(exact);
            var compared = 0;
            foreach (var at in points)
            {
                var want = original.Substitute("x", at).EvalNumerical();
                var got = derivative.Substitute("x", at).EvalNumerical();
                if (want.IsNaN)
                    continue;
                compared++;
                Assert.True(Math.Abs((double)(got - want).RealPart) + Math.Abs((double)(got - want).ImaginaryPart)
                            < 1e-9 * Math.Max(1, Math.Abs((double)want.RealPart) + Math.Abs((double)want.ImaginaryPart)),
                    $"d/dx of the antiderivative of {integrand} is {got} at x = {at}, where the integrand is {want}");
            }
            Assert.True(compared >= points.Length - 1, $"only {compared} points could be compared for {integrand}");
        }
    }
}
