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
    /// The rules for a power of <c>x</c> beside a logarithm read <c>(d x)^m</c> as <c>d^m x^m</c>. Where <c>d</c> and
    /// <c>x</c> are both negative the two differ by the factor <c>e^(2 pi i m)</c>, which is -1 for a half-odd <c>m</c>:
    /// <c>sqrt(-x) ln(-x)</c> had the negative of an antiderivative for every <c>x</c> below 0.
    /// https://github.com/asc-community/AngouriMath/issues/3158
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class APowerOfANegativeMultipleBesideALogarithmIntegralTest
    {
        /// <summary>The values, by mpmath's quad at 25 digits.</summary>
        [Theory]
        [InlineData("sqrt(-x) * ln(-x)", "-4", "-1", "4.282458814861641866")]
        [InlineData("sqrt(-x) * ln(-x)", "-1", "0", "-4/9")]
        [InlineData("sqrt(-x) / ln(-x)", "-4", "-2", "3.250600385949862547")]
        [InlineData("(-x)^(3/4) * ln(-x)", "-2", "-1", "0.560479737018215461")]
        [InlineData("ln(-x) / sqrt(-x)", "-4", "-1", "1.545177444479562475")]
        [InlineData("sqrt(abs(x)) * ln(abs(x))", "-2", "-1", "0.494376580293257741")]
        [InlineData("sqrt(x) * ln(x)", "1", "4", "4.282458814861641866")]
        public void OverARange(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, not {expected}");
        }

        /// <summary>Each of the four rules, for a number and for a symbol <c>d</c>, on the side where it is real.</summary>
        [Theory]
        [InlineData("sqrt(-x) * ln(-x)")]
        [InlineData("sqrt(-x) * ln(3 x^2)")]
        [InlineData("sqrt(-x) * ln(-x)^2")]
        [InlineData("sqrt(-x) * (1 + x) * ln(-x)")]
        [InlineData("(-2 x)^(3/4) * (3 + 2 ln(x^2))^2")]
        [InlineData("sqrt(-x) * x * sqrt(ln(-90 x))")]
        [InlineData("(-x)^(3/2) / ln(-x)^2")]
        [InlineData("(1 + x) / (sqrt(-x) * (5 + 2 ln(-x)))")]
        [InlineData("sqrt(-x) * e^(-ln(-x)^2)")]
        [InlineData("(-x)^a * ln(-x)")]
        [InlineData("(-2 x)^a / ln(-x)")]
        [InlineData("sqrt(b x) * ln(x^2)")]
        [InlineData("sqrt(b x) * ln(b x)")]
        [InlineData("(b x)^a * ln(b x)^2")]
        [InlineData("(b x)^a / ln(b x)")]
        [InlineData("(b x)^a * sqrt(ln(90 x^2))")]
        [InlineData("(b x)^a * e^(-ln(b x)^2)")]
        [InlineData("(b x)^(-1) * ln(b x)")]
        public void AnAntiderivativeWhereXIsNegative(string integrand)
        {
            var antiderivative = integrand.ToEntity().Integrate("x");
            Assert.DoesNotContain(antiderivative.Nodes, node => node is Integralf);
            Entity Pinned(Entity entity) => entity.Substitute("a", "1/2".ToEntity()).Substitute("b", "-3".ToEntity()).Substitute("C", 0);
            foreach (var at in new[] { "-7/2", "-2", "-1/2", "-1/5" })
            {
                Entity step = "10^(-20)".ToEntity();
                var slope = ((Pinned(antiderivative).Substitute("x", at.ToEntity() + step) - Pinned(antiderivative).Substitute("x", at.ToEntity() - step)) / (2 * step)).EvalNumerical();
                var expected = Pinned(integrand.ToEntity()).Substitute("x", at.ToEntity()).EvalNumerical();
                Assert.True((slope - expected).Abs() < 1e-8 * (1 + (double)expected.Abs()), $"{antiderivative} has the derivative {slope} at {at}, not {expected}");
            }
        }
    }
}
