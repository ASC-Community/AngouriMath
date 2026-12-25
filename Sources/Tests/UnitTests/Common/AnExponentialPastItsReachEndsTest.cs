//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Threading.Tasks;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// Without a bound on the exponents <c>e^x</c> takes time growing with the digits <c>x</c> has before its point, and
    /// at <c>x</c> past about <c>10^5000</c> it did not end: in the incomplete gamma function, and in the enclosures of a
    /// function inside another. The values are those of smaller arguments of the same sign.
    /// https://github.com/asc-community/AngouriMath/issues/3214
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class AnExponentialPastItsReachEndsTest
    {
        private static void Has(string expression, string expected, Entity evaluated)
            => Assert.True(expected.ToEntity().Evaled == evaluated, $"{expression} is {evaluated}");

        /// <summary>These did not end, so each is waited for; the wait is for that alone, and no measure of time.</summary>
        [Theory]
        [InlineData("gamma(1/2, e^(10^5))", "0")]
        [InlineData("gamma(3, e^(10^5))", "0")]
        [InlineData("gamma(-2, e^(10^5))", "0")]
        [InlineData("gamma(1/3, e^(10^5))", "0")]
        [InlineData("gamma(1/3, -e^(10^5))", "+oo")]
        [InlineData("gamma(2/3, -e^(10^5))", "-oo")]
        [InlineData("gamma(3, -e^(10^5))", "+oo")]
        [InlineData("sgn(gamma(1/2, e^(10^5)))", "1")]
        [InlineData("tanh(gamma(1/2, e^(10^5)))", "0")]
        [InlineData("tanh(erfc(e^(6*10^9)))", "0")]
        [InlineData("tanh(erfi(e^(6*10^9)))", "1")]
        [InlineData("tanh(Ei(e^(6*10^9)))", "1")]
        [InlineData("tanh(Shi(e^(6*10^9)))", "1")]
        [InlineData("tanh(Chi(e^(6*10^9)))", "1")]
        public void Issue3214_Ends(string expression, string expected)
        {
            var evaluation = Task.Run(() => expression.ToEntity().Evaled);
            Assert.True(evaluation.Wait(TimeSpan.FromMinutes(3)), $"{expression} did not end");
            Has(expression, expected, evaluation.Result);
        }

        /// <summary>The parts are infinite in the directions they are at the numbers beside them within the reach.</summary>
        [Theory]
        [InlineData("gamma(1/2, -e^(10^5))", false, -1)]
        [InlineData("gamma(1/2 + i, -e^(10^5))", true, 1)]     // its phase is that of e^(i 10^5)
        [InlineData("gamma(i, -e^(10^5) + i)", true, -1)]
        public void Issue3214_InTheDirectionItHas(string expression, bool realPartInfinite, int imaginarySign)
        {
            var evaluation = Task.Run(() => expression.ToEntity().Evaled);
            Assert.True(evaluation.Wait(TimeSpan.FromMinutes(3)), $"{expression} did not end");
            var value = Assert.IsAssignableFrom<Number.Complex>(evaluation.Result);
            Assert.Equal(realPartInfinite, value.RealPart == Number.Real.PositiveInfinity);
            Assert.Equal(imaginarySign > 0 ? Number.Real.PositiveInfinity : Number.Real.NegativeInfinity, value.ImaginaryPart);
        }

        /// <summary>Threw an OverflowException before the logarithm took any power of ten.</summary>
        [Theory]
        [InlineData("tanh(gamma(1/2, e^(6*10^9)))", "0")]
        [InlineData("tanh(gamma(-2, e^(6*10^9)))", "0")]
        [InlineData("tanh(li(e^(6*10^9)))", "1")]
        public void Issue3214_ThrewAnOverflow(string expression, string expected)
            => Has(expression, expected, expression.ToEntity().Evaled);

        /// <summary>As before: within the reach, past the range altogether, and decided by an enclosure.</summary>
        [Theory]
        [InlineData("gamma(1/2, e^(10^3))", "0")]
        [InlineData("gamma(1/2, 10^20)", "0")]
        [InlineData("gamma(1/2, e^(6*10^9))", "0")]
        [InlineData("gamma(1/3, -10^900)", "+oo")]
        [InlineData("e^(-10^5000) > 0", "true")]
        [InlineData("e^(-10^5000) = 0", "false")]
        [InlineData("erfc(10^5000) = 0", "false")]
        [InlineData("e^(10^5000) > 5", "true")]
        public void AsBefore(string expression, string expected)
            => Has(expression, expected, expression.ToEntity().Evaled);
    }
}
