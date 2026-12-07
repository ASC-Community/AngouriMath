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
    /// An antiderivative holding <c>sgn(u)</c> was taken at a bound where <c>u</c> is zero, where <c>sgn(u)</c> is 0,
    /// rather than at its limit from inside the range: <c>e^x sgn(x)</c> over <c>[0, 1/2]</c> was <c>sqrt(e)</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2714
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ASignWhoseZeroIsAtABoundIntegralTest
    {
        /// <summary>The values, checked against mpmath's quad at 50 digits.</summary>
        [Theory]
        [InlineData("exp(x) * sgn(x)", "0", "1/2", "sqrt(e) - 1")]
        [InlineData("exp(x) * sgn(x)", "-1/2", "0", "e^(-1/2) - 1")]
        [InlineData("exp(x) * sgn(x)", "1/2", "0", "1 - sqrt(e)")]
        [InlineData("exp(x) * abs(x)", "0", "1/2", "1 - sqrt(e)/2")]
        [InlineData("abs(ln(x))", "1", "2", "2 ln(2) - 1")]
        [InlineData("abs(ln(x))", "1/2", "1", "1/2 - ln(2)/2")]
        [InlineData("sgn(1 - x^2) * x^2", "0", "1", "1/3")]
        [InlineData("sgn(1 - x^2) * x^2", "-1", "1", "2/3")]
        [InlineData("sgn(x^2 - 1) * x^2", "-2", "1", "5/3")]
        [InlineData("exp(-x) * abs(sin(x))", "0", "pi", "(1 + e^(-pi))/2")]
        [InlineData("exp(-x) * abs(sin(x))", "0", "2 pi", "(1 + e^(-pi))^2/2")]
        [InlineData("sgn(sin(x)) * cosh(x)", "0", "2 pi", "2 sinh(pi) - sinh(2 pi)")]
        [InlineData("Si(x) * sgn(1 - x)", "-1", "1", "0")]
        [InlineData("sqrt(1 - x) * sgn(x + 1)", "-1", "0", "2/3 (2 sqrt(2) - 1)")]
        [InlineData("x * sgn(x - 1)", "0", "1", "-1/2")]
        public void TheSignIsTakenFromInsideTheRange(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, not {expected}");
        }

        /// <summary>
        /// Over a half-line the zeros of <c>sin(x)</c> cannot all be listed, and the jumps of the antiderivative at them
        /// cannot be counted, so the integral is left as written rather than answered as 0.
        /// </summary>
        [Theory]
        [InlineData("exp(-x) * abs(sin(x))", "coth(pi/2)/2")]
        [InlineData("exp(-x) * abs(cos(x))", "0.71726860404734789718844565912759918578575380285527")]
        public void UncountedJumpsAreNotAnswered(string integrand, string value)
        {
            var integral = integrand.ToEntity().Integrate("x", 0, "+oo".ToEntity()).Simplify();
            Assert.True(integral.Nodes.Any(node => node is Integralf)
                || (integral - value.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{integrand} over [0, +oo) was {integral}");
        }
    }
}
