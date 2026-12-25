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

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// Integrals with a real root and a principal one of the same radicand, <c>x^(1/3)</c> beside
    /// <c>sqrt(x)</c>: at -8 the first is -2 and the second is on the imaginary axis, and no whole power
    /// of the principal <c>x^(1/6)</c> is both. Each answer is differentiated back at points on both
    /// sides of the zeros of its radicands.
    /// https://github.com/asc-community/AngouriMath/issues/3155
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ARealRootBesideAPrincipalRootIntegralTest
    {
        private static readonly string[] Points = { "-19/2", "-27/10", "-13/10", "-7/10", "-1/10", "3/20", "9/10", "17/10", "57/5" };

        private static (double Re, double Im)? At(Entity expression, string point)
            => expression.Substitute("x", point.ToEntity()).Evaled is Entity.Number.Complex { IsFinite: true } value
                ? (value.RealPart.EDecimal.ToDouble(), value.ImaginaryPart.EDecimal.ToDouble())
                : null;

        private static bool Close((double Re, double Im) one, (double Re, double Im) other)
            => System.Math.Abs(one.Re - other.Re) + System.Math.Abs(one.Im - other.Im)
                <= 1e-9 * (1 + System.Math.Abs(other.Re) + System.Math.Abs(other.Im));

        private static Entity Answered(string integrand)
        {
            var antiderivative = integrand.ToEntity().Integrate("x").InnerSimplified;
            Assert.DoesNotContain(antiderivative.Nodes, node => node is Entity.Integralf);
            return antiderivative;
        }

        [Theory]
        // Roots of products, real below -1 where both factors are negative.
        [InlineData("sqrt((1 + x^(1/3)) * x)")]
        [InlineData("sqrt(x + x^(4/3))")]
        [InlineData("sqrt((2 + x^(1/3)) * x)")]
        [InlineData("sqrt((1 + x^(1/3)) * 2 * x)")]
        [InlineData("sqrt((1 + x^(1/3)) * x^3)")]
        [InlineData("sqrt(x^(1/3) * (1 + x^(1/3)))")]
        [InlineData("x * sqrt((1 + x^(1/3)) * x)")]
        [InlineData("((1 + x^(1/3)) * x)^(3/2)")]
        [InlineData("((1 + x^(1/3)) * x)^(1/4)")]
        [InlineData("sqrt((1 + x^(1/5)) * x)")]
        // And the products of roots they are.
        [InlineData("sqrt(x) * sqrt(1 + x^(1/3))")]
        [InlineData("x^(1/6) * sqrt(1 + x^(1/3))")]
        [InlineData("1 / (sqrt(x) * sqrt(1 + x^(1/3)))")]
        // Such a root beside another power of x, and to a power past 1.
        [InlineData("x^(1/3) * sqrt((1 + x^(1/3)) * x)")]
        [InlineData("sqrt((1 + x^(1/3)) * x) / x^(1/3)")]
        [InlineData("x^(1/6) * sqrt((1 + x^(1/3)) * x)")]
        [InlineData("x^(1/3) / sqrt(x + x^(4/3))")]
        [InlineData("((1 + x^(1/3)) * x^(1/3))^(3/2)")]
        [InlineData("((1 + x^(1/3)) / x^(1/3))^(3/2)")]
        [InlineData("((1 + x^(1/3)) * x^(1/3))^(-3/2)")]
        [InlineData("((3 + x^(1/5)) * x)^(2/3)")]
        // A constant of a monomial, sqrt(-x^(1/3))/x^(1/6), beside it.
        [InlineData("sqrt(-x^(1/3)) * (2 + 3 * x^(1/3))")]
        [InlineData("sqrt(-x^(1/3)) / (1 + x^(1/3))")]
        // Another radicand.
        [InlineData("x * sqrt(x^2 - 1) * sqrt(1 + (x^2 - 1)^(1/3))")]
        [InlineData("((1 + x) * sqrt(x))^(2/3)")]
        // A quotient and a sum, imaginary or complex at a negative x.
        [InlineData("1 / (sqrt(x) + x^(1/3))")]
        [InlineData("1 / (sqrt(1 - x) + (1 - x)^(1/3))")]
        [InlineData("1 / (x^(1/4) + x^(1/3))")]
        [InlineData("sqrt(x) / (1 + x^(1/3))")]
        [InlineData("sqrt(x) / (1 + x^(1/7))")]
        [InlineData("x^(1/3) / (1 + sqrt(x))")]
        [InlineData("x^(1/6) / (1 + x^(1/3))")]
        [InlineData("x / (sqrt(x + 1) + (x + 1)^(1/3))")]
        [InlineData("arctan(sqrt(x)) * x^(1/3)")]
        [InlineData("ln(x) * sqrt(x) * x^(1/3)")]
        // Two linears, where t is the quotient of their roots.
        [InlineData("1 / ((x - 1)^(1/2) * (x + 1)^(1/2) + (x - 1)^(1/3) * (x + 1)^(2/3))")]
        public void DifferentiatesBackOnTheWholeLine(string integrand)
        {
            var f = integrand.ToEntity();
            var antiderivative = Answered(integrand);
            var derivative = antiderivative.Differentiate("x");
            foreach (var point in Points)
            {
                var (expected, actual) = (At(f, point), At(derivative, point));
                Assert.NotNull(expected);
                Assert.True(actual is { } value && Close(value, expected!.Value),
                    $"{integrand} integrated to {antiderivative}: {expected} against {actual} at x = {point}");
            }
        }

        /// <summary>The same of a linear, at the points where the integrand is real.</summary>
        [Theory]
        [InlineData("sqrt((1 + (2*x + 1)^(1/3)) * (2*x + 1))")]
        [InlineData("sqrt((1 + (2*x + 1)^(1/3)) * (2*x + 1)) / (2*x + 1)^(1/3)")]
        [InlineData("((1/2 + 2 * (2*x + 3)^(1/3)) / (2*x + 3)^(1/3))^(3/2)")]
        public void DifferentiatesBackWhereTheIntegrandIsReal(string integrand)
        {
            var f = integrand.ToEntity();
            var antiderivative = Answered(integrand);
            var derivative = antiderivative.Differentiate("x");
            var real = Points.Select(point => (point, Value: At(f, point)!.Value)).Where(at => at.Value.Im == 0).ToList();
            Assert.True(real.Count(at => at.point.StartsWith("-")) >= 2);
            foreach (var (point, expected) in real)
                Assert.True(At(derivative, point) is { } value && Close(value, expected),
                    $"{integrand} integrated to {antiderivative}, wrong at x = {point}");
        }

        /// <summary>
        /// Where the principal <c>x^(1/6)</c> stands in a sum with a real root, it is a power of the root of
        /// both only up to a constant that does not come out: the answer holds where the radicand is
        /// not negative and has no value elsewhere, not another one.
        /// </summary>
        [Theory]
        [InlineData("1 / (x^(1/6) + x^(1/3))")]
        [InlineData("x^(2/3) / (1 + x^(1/6))")]
        [InlineData("x^(1/8) / (1 + x^(1/9))")]
        [InlineData("x^(2/5) / (1 + x^(1/6))")]
        public void HasNoWrongValueWhereItsConditionFails(string integrand)
        {
            var f = integrand.ToEntity();
            var derivative = Answered(integrand).Differentiate("x");
            foreach (var point in Points)
            {
                var (expected, actual) = (At(f, point), At(derivative, point));
                Assert.NotNull(expected);
                Assert.True(actual is { } value ? Close(value, expected!.Value) : point.StartsWith("-"),
                    $"{integrand}: {expected} against {actual} at x = {point}");
            }
        }

        // By tanh-sinh quadrature of the integrand.
        [Theory]
        [InlineData("sqrt((1 + x^(1/3)) * x)", "-3", "-2", 0.9421758041190935, 0)]
        [InlineData("sqrt((1 + x^(1/3)) * x)", "0", "1", 0.8981110178223086, 0)]
        [InlineData("sqrt(x) * sqrt(1 + x^(1/3))", "-3", "-2", -0.9421758041190935, 0)]
        [InlineData("1 / (sqrt(x) + x^(1/3))", "-2", "-1", -0.41321505436696154, -0.4394600969023789)]
        [InlineData("1 / (sqrt(x) + x^(1/3))", "0", "1", 0.841116916640328, 0)]
        [InlineData("sqrt(x) / (1 + x^(1/3))", "-3", "-2", 0, -4.506580284572441)]
        [InlineData("sqrt(x * (1 + x^(1/3))^2)", "-3", "-2", 0, 0.5654548642113256)]
        public void ADefiniteIntegralOnEitherSideOfTheZero(string integrand, string from, string to, double re, double im)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(integrand.ToEntity().Integrate("x", from, to).Evaled);
            Assert.Equal(re, value.RealPart.EDecimal.ToDouble(), 9);
            Assert.Equal(im, value.ImaginaryPart.EDecimal.ToDouble(), 9);
        }

        /// <summary>
        /// A root of a product whose last factor is a power of x is not the power of x alone:
        /// <c>sqrt((1 + x) sqrt(x))</c> was answered <c>x^(5/4)/(5/4)</c>, without the <c>1 + x</c>. It has
        /// no elementary antiderivative, and an answer to one that does has to be right.
        /// </summary>
        [Theory]
        [InlineData("sqrt((1 + x) * sqrt(x))")]
        [InlineData("sqrt((1 + x) * x^(1/3))")]
        [InlineData("((1 + x) * sqrt(x))^(1/3)")]
        [InlineData("sqrt((1 + x^2) * x^(1/3))")]
        [InlineData("sqrt((1 + x) * x^(4/3))")]
        [InlineData("sqrt(sin(x) * x^(1/3))")]
        [InlineData("((1 + x) * sqrt(x))^(2/3)")]
        public void ARootOfAProductKeepsEveryFactor(string integrand)
        {
            var f = integrand.ToEntity();
            var antiderivative = f.Integrate("x").InnerSimplified;
            if (antiderivative.Nodes.Any(node => node is Entity.Integralf))
                return;
            var derivative = antiderivative.Differentiate("x");
            foreach (var point in new[] { "3/20", "9/10", "17/10" })
                Assert.True(At(derivative, point) is { } value && Close(value, At(f, point)!.Value),
                    $"{integrand} integrated to {antiderivative}, wrong at x = {point}");
        }

        [Fact]
        public void ARootOfAProductWithASymbolicPowerKeepsEveryFactor()
        {
            var antiderivative = "sqrt((1 + x) * x^n)".ToEntity().Integrate("x").InnerSimplified;
            if (antiderivative.Nodes.Any(node => node is Entity.Integralf))
                return;
            var derivative = antiderivative.Differentiate("x").Substitute("n", 3);
            Assert.True(Close(At(derivative, "9/10")!.Value, At("sqrt((1 + x) * x^3)", "9/10")!.Value), antiderivative.Stringize());
        }
    }
}
