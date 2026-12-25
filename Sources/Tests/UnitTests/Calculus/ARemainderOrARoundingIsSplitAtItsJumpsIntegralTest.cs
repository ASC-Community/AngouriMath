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
    /// A definite integral of a remainder or a rounding is split where it jumps, as that of a floor is. It went through an
    /// antiderivative with the jumps in it, and the integral of <c>(x mod 1)^2</c> over <c>[0, 3]</c> was 0.
    /// https://github.com/asc-community/AngouriMath/issues/3161
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ARemainderOrARoundingIsSplitAtItsJumpsIntegralTest
    {
        [Theory]
        [InlineData("(x mod 1)^2", "0", "3", "1")]
        [InlineData("(x mod 1)^2", "0", "3/2", "3/8")]
        [InlineData("(x mod 1)^2", "1/4", "3/4", "13/96")]
        [InlineData("(x mod 1)^2", "-3/2", "1", "23/24")]
        [InlineData("x mod 1", "0", "3", "3/2")]
        [InlineData("(x mod 3) * x", "3", "0", "-9")]
        [InlineData("(3 - x) mod 1", "0", "3", "3/2")]
        [InlineData("sin(x mod 1)", "0", "3", "3 - 3 cos(1)")]
        [InlineData("(x mod 1) * e^x", "0", "3", "1 + e + e^2")]
        [InlineData("(x mod 5) * e^x", "0", "2", "1 + e^2")]
        [InlineData("(x mod (-1)) * x", "0", "2", "-5/6")]
        [InlineData("x mod pi", "0", "10", "50 - 30 pi + 6 pi^2")]
        [InlineData("a (x mod 1)^2", "0", "3", "a")]
        [InlineData("round(x) * e^x", "0", "3", "3 e^3 - e^(1/2) - e^(3/2) - e^(5/2)")]
        [InlineData("round(x)", "0", "3", "9/2")]
        [InlineData("round(x)^2", "-3/2", "5/2", "6")]
        [InlineData("abs(x - round(x))", "0", "3", "3/4")]
        [InlineData("round(3 sin(x)) * cos(x)", "0", "2", "3 sin(2) - 3/2")]
        [InlineData("floor(x) * (x mod 3)", "0", "4", "8")]
        [InlineData("floor(x + 1/2) * e^x", "0", "3", "3 e^3 - e^(1/2) - e^(3/2) - e^(5/2)")]
        public void OverARange(string integrand, string from, string to, string expected)
        {
            var integral = integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity());
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var difference = (integral - expected.ToEntity()).Substitute("a", 2).EvalNumerical();
            Assert.True(difference.Abs() < 1e-12, $"{integrand} from {from} to {to} was {integral}, not {expected}");
        }

        /// <summary>Which jumps are between the bounds is not known, and over a half line they are not listed.</summary>
        [Theory]
        [InlineData("(x mod 1)^2", "0", "a")]
        [InlineData("(x mod a)^2", "0", "1")]
        [InlineData("round(x) * e^(-x)", "0", "+oo")]
        public void IsLeftAsWritten(string integrand, string from, string to)
            => Assert.IsType<Integralf>(integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()));
    }
}
