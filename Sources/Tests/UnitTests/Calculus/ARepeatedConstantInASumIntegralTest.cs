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
    /// A sum written back in the order the integrand writes it was matched by its set of terms,
    /// and as a set <c>x - 1 - 1</c> is <c>x - 1</c>: <c>integrate(1/(x^2 sqrt((x - 1)(x - 1 - 1))))</c>
    /// was answered as if the radicand were <c>(x - 1)^2</c>, with a derivative of <c>0.0556</c> at
    /// <c>x = 3</c>, where the integrand is <c>0.0786</c>.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2996">#2996</a>
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ARepeatedConstantInASumIntegralTest
    {
        private static readonly double[] Points = { -2.3, -0.4, 0.5, 2.7, 3.5, 6.1 };

        // Declined, or right at every point where the integrand is real.
        private static bool IsRightOrDeclined(string integrand)
        {
            var integral = integrand.ToEntity().Integrate("x").Substitute("C", 0);
            if (integral.Stringize().Contains("integral("))
                return false;
            var derivative = integral.Differentiate("x");
            var original = integrand.ToEntity();
            var checkedPoints = 0;
            foreach (var at in Points)
            {
                var want = original.Substitute("x", at).EvalNumerical();
                if (want.IsNaN || Math.Abs((double)want.ImaginaryPart) > 1e-12)
                    continue;
                checkedPoints++;
                var got = derivative.Substitute("x", at).EvalNumerical();
                Assert.False(got.IsNaN, $"d/dx of {integral.Stringize()} has no value at x = {at}, where {integrand} is {want}");
                Assert.True(Math.Abs((double)(got - want).RealPart) + Math.Abs((double)(got - want).ImaginaryPart)
                            < 1e-9 * Math.Max(1, Math.Abs((double)want.RealPart)),
                    $"d/dx of {integral.Stringize()} is {got} at x = {at}, where {integrand} is {want}");
            }
            Assert.True(checkedPoints >= 2, $"{integrand} was real at fewer than two of the points");
            return true;
        }

        [Theory]
        [InlineData("1/(x^2*sqrt((x - 1)*(x - 1 - 1)))")]
        [InlineData("1/(x^2*sqrt((x - 1 - 1)*(x - 1)))")]
        [InlineData("1/(x^3*sqrt((x - 1)*(x - 1 - 1)))")]
        [InlineData("1/(x^2*sqrt((x + 1)*(x + 1 + 1)))")]
        [InlineData("1/(x^2*sqrt((x - 3)*(x - 3 - 3)))")]
        [InlineData("1/(x^2*sqrt((x - 1/2)*(x - 1/2 - 1/2)))")]
        [InlineData("1/(x^2*sqrt(2*(x - 1)*(x - 1 - 1)))")]
        // A genuine square stays one.
        [InlineData("1/(x^2*sqrt((x - 1 - 1)*(x - 1 - 1)))")]
        public void Issue2996_TheSameTermTwiceIsNotOnce(string integrand)
            => Assert.True(IsRightOrDeclined(integrand), $"{integrand} was declined");

        [Theory]
        // An elliptic integral: declined, where it was answered as if one factor were squared.
        [InlineData("1/(x^2*sqrt((x - 1)*(x - 1 - 1)*(x + 3)))")]
        public void Issue2996_NotAnsweredAsASquare(string integrand)
            => IsRightOrDeclined(integrand);
    }
}
