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
    /// <c>log(b, y^p)</c> integrated as <c>p/ln(b) int ln(y)</c> lost the <c>2 pi i k</c> that
    /// <c>ln(y^p)</c> and <c>p ln(y)</c> differ by: <c>integrate(ln((x - 1)^2))</c> was
    /// <c>2 ((x - 1) ln(x - 1) - x)</c>, off by <c>2 pi i x</c> on <c>x &lt; 1</c>.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2900">#2900</a>
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALogarithmOfAPowerIntegralTest
    {
        private static void AssertAntiderivative(string integrand, double[] points, bool realWhereTheIntegrandIs)
        {
            var integral = integrand.ToEntity().Integrate("x").Substitute("C", 0);
            Assert.DoesNotContain("integral(", integral.Stringize());
            var derivative = integral.Differentiate("x");
            var original = integrand.ToEntity();
            var checkedPoints = 0;
            foreach (var at in points)
            {
                var want = original.Substitute("x", at).EvalNumerical();
                // The standard is the integrand's real domain.
                if (want.IsNaN || Math.Abs((double)want.ImaginaryPart) > 1e-12)
                    continue;
                checkedPoints++;
                var got = derivative.Substitute("x", at).EvalNumerical();
                Assert.False(got.IsNaN, $"d/dx of {integral.Stringize()} has no value at x = {at}, where {integrand} is {want}");
                Assert.True(Math.Abs((double)(got - want).RealPart) + Math.Abs((double)(got - want).ImaginaryPart)
                            < 1e-9 * Math.Max(1, Math.Abs((double)want.RealPart)),
                    $"d/dx of {integral.Stringize()} is {got} at x = {at}, where {integrand} is {want}");
                if (realWhereTheIntegrandIs)
                {
                    var value = integral.Substitute("x", at).EvalNumerical();
                    Assert.True(Math.Abs((double)value.ImaginaryPart) < 1e-9,
                        $"{integral.Stringize()} is {value} at x = {at}, where {integrand} is real");
                }
            }
            Assert.True(checkedPoints >= 2, $"{integrand} was real at fewer than two of the points");
        }

        [Theory]
        // An even power of a real function: p ln|y|, real wherever the integrand is.
        [InlineData("ln((x - 1)^2)")]
        [InlineData("ln((x - 1)^4)")]
        [InlineData("log(2, x^2)")]
        [InlineData("log(10, (3 - x)^2)")]
        [InlineData("ln(x^2)")]
        public void Issue2900_AnEvenPowerOfARealFunctionIsRealAndRight(string integrand)
            => AssertAntiderivative(integrand, new[] { -2.3, -0.4, 0.5, 1.7, 2.7 }, realWhereTheIntegrandIs: true);

        [Theory]
        // Any other power, or a function that is not real: the difference is carried as x times it.
        // And even powers whose remainder the rational integrator writes with ln(x - a) for a real a.
        [InlineData("ln((x - 1)^(-2))")]
        [InlineData("ln((x^2 - 4)^2)")]
        [InlineData("ln(ln(x)^2)")]
        [InlineData("ln((x - 1)^(2/3))")]
        [InlineData("ln((x^2 - 1)^(4/5))")]
        [InlineData("ln(sqrt((x^2 - 3*x + 2)^2))")]
        [InlineData("log(2, (x^3)^2)")]
        public void Issue2900_AnyOtherPowerIsRight(string integrand)
            => AssertAntiderivative(integrand, new[] { -2.3, -0.4, 0.3, 0.7, 1.7, 2.7 }, realWhereTheIntegrandIs: false);
    }
}
