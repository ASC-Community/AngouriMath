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
    /// <c>e^(c ln(u^m))</c> is folded to the principal power <c>(u^m)^c</c> before integrating, and
    /// the power inside the logarithm is the argument, not a power the fold wrote: merged into
    /// <c>u^(m c)</c>, <c>e^(ln(x^2)/2)</c>, which is |x|, was integrated as <c>x^2/2</c>.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2901">#2901</a>
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnExponentialOfALogarithmOfAPowerIntegralTest
    {
        private static readonly double[] Points = { -3.7, -2.1, -1.3, -0.6, -0.2, 0.3, 0.8, 1.6, 2.4, 4.1 };

        private static void DerivativeIsTheIntegrand(Entity integrand, Entity antiderivative)
        {
            var derivative = antiderivative.Substitute("C", 0).Differentiate("x");
            var compared = 0;
            foreach (var at in Points)
            {
                var want = integrand.Substitute("x", at).EvalNumerical();
                if (want.IsNaN || Math.Abs((double)want.ImaginaryPart) > 1e-12)
                    continue;
                var got = derivative.Substitute("x", at).EvalNumerical();
                compared++;
                Assert.True(Math.Abs((double)(got - want).RealPart) + Math.Abs((double)(got - want).ImaginaryPart)
                            < 1e-9 * Math.Max(1, Math.Abs((double)want.RealPart)),
                    $"d/dx of {antiderivative.Stringize()} is {got} at x = {at}, where {integrand.Stringize()} is {want}");
            }
            Assert.True(compared >= 6, $"only {compared} points could be compared for {integrand.Stringize()}");
        }

        /// <summary>The issue's own rows: each is answered, and right on both sides of 0.</summary>
        [Theory]
        [InlineData("e^(ln(x^2)/2)")]
        [InlineData("e^(-ln(x^2)/2)")]
        [InlineData("e^(ln(sin(x)^2)/2)")]
        [InlineData("x*e^(ln(x^2)/2)")]
        [InlineData("e^(3/2*ln(x^2))")]
        [InlineData("e^(ln((x - 1)^2)/2)")]
        [InlineData("e^(ln((2*x + 1)^2)/2)")]
        public void Issue2901_AnswersAreRight(string integrand)
        {
            var antiderivative = integrand.ToEntity().Integrate("x");
            Assert.DoesNotContain("integral(", antiderivative.Stringize());
            DerivativeIsTheIntegrand(integrand.ToEntity(), antiderivative);
        }

        /// <summary>
        /// Rows the fold leaves to the rules, which may decline them; an answer is right where the
        /// integrand is real.
        /// </summary>
        [Theory]
        [InlineData("e^(ln(x^2)/4)")]
        [InlineData("sqrt(e^(ln(x^2)))")]
        [InlineData("e^(ln((x^2 - 1)^2)/2)")]
        [InlineData("e^(ln((1 - x)^2)/2)")]
        [InlineData("e^(ln((x^2 - x - 2)^2)/2)")]
        [InlineData("e^(1/3*ln(x^2))")]
        public void Issue2901_AnyAnswerIsRight(string integrand)
        {
            var antiderivative = integrand.ToEntity().Integrate("x");
            if (antiderivative.Stringize().Contains("integral("))
                return;
            DerivativeIsTheIntegrand(integrand.ToEntity(), antiderivative);
        }

        /// <summary>
        /// A power the fold writes itself still multiplies its exponent: <c>e^(n (1/2 ln q))</c>
        /// is <c>q^(n/2)</c>, written flat. <c>e^(k ln(x + 1))</c> is <c>(1 + x)^k</c>.
        /// </summary>
        [Fact]
        public void Issue2901_APowerTheFoldWroteStillMultiplies()
        {
            var antiderivative = "e^(3*(1/2*ln(x + 1)))".ToEntity().Integrate("x");
            Assert.DoesNotContain("integral(", antiderivative.Stringize());
            DerivativeIsTheIntegrand("e^(3*(1/2*ln(x + 1)))", antiderivative);
        }
    }
}
