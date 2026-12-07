//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// Antiderivatives of products, quotients and powers of fractional powers, and of
    /// <c>e^(a ln u)</c>, where a real root meets a principal power or the power of a power
    /// leaves the strip: each is checked by differentiating it back, at a negative, a positive
    /// and a complex point. <c>x^(1/3) x^(1/2)</c> was answered as <c>x^(11/6)/(11/6)</c>, whose
    /// derivative is <c>-0.866 + 0.5i</c> at x = -1 where the integrand is <c>-i</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2780
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class IntegralsOfPowersKeepTheirReadingTest
    {
        private static Entity.Number.Complex At(Entity expression, string point)
        {
            var value = expression.Substitute("x", point.ToEntity()).Evaled;
            return Assert.IsAssignableFrom<Entity.Number.Complex>(value);
        }

        [Theory]
        [InlineData("x^(1/3) * x^(1/2)", "-1", "7/10", "13/10 + 6/10 * i")]
        [InlineData("x^(7/6) / x^(1/5)", "-1", "7/10", "-12/10 - 7/10 * i")]
        [InlineData("x^(-1/2) / x^(1/6)", "-1", "7/10", "13/10 + 6/10 * i")]
        [InlineData("(1 - x)^(1/3) * (1 - x)^(1/6) * (1 - x)^(1/2)", "-1", "7/10", "2 + 1/2 * i")]
        [InlineData("(-x)^(1/4) / (-x)^(2/3)", "-1", "7/10", "13/10 + 6/10 * i")]
        [InlineData("exp((1/3) * ln(x))", "-8", "7/10", "-12/10 - 7/10 * i")]
        [InlineData("exp(ln(x) / 3)", "-8", "7/10", "13/10 + 6/10 * i")]
        [InlineData("exp((4/3) * ln(x)) * x^(1/2)", "-1", "7/10", "13/10 + 6/10 * i")]
        [InlineData("(x^(5/3))^(5/3)", "-1", "7/10", "-15/10 + 75/100 * i")]
        [InlineData("(x^(2/5))^(3/4)", "-1", "7/10", "-15/10 + 75/100 * i")]
        [InlineData("((-x)^(1/11))^(3/2)", "-1", "7/10", "13/10 + 6/10 * i")]
        [InlineData("sqrt(exp(x))", "-1", "7/10", "4 * i")]
        [InlineData("exp(3 * i * x)^(5/3)", "-1", "7/10", "12/10")]
        [InlineData("(exp(x)^4)^(1/2)", "-1", "7/10", "1/10 + 9/10 * i")]
        [InlineData("cos(x/3)^3 / sqrt(exp(x))", "-1", "7/10", "1/2 + 4 * i")]
        [InlineData("cos(3*x/2) / (3^(3*x))^(1/4)", "-1", "7/10", "1/2 + 3 * i")]
        public void DifferentiatesBackToTheIntegrand(string integrand, string negative, string positive, string complex)
        {
            var f = integrand.ToEntity();
            var antiderivative = f.Integrate("x").InnerSimplified;
            Assert.DoesNotContain(antiderivative.Nodes, node => node is Entity.Integralf);
            var derivative = antiderivative.Differentiate("x");
            foreach (var point in new[] { negative, positive, complex })
            {
                var expected = At(f, point);
                var actual = At(derivative, point);
                var re = expected.RealPart.EDecimal.ToDouble() - actual.RealPart.EDecimal.ToDouble();
                var im = expected.ImaginaryPart.EDecimal.ToDouble() - actual.ImaginaryPart.EDecimal.ToDouble();
                Assert.True(System.Math.Abs(re) + System.Math.Abs(im) < 1e-9,
                    $"{integrand} integrated to {antiderivative}: {expected} against {actual} at x = {point}");
            }
        }
    }
}
