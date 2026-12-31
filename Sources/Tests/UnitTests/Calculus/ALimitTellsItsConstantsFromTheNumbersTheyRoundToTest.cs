//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A constant nearer to 1 or 0 than the working digits tell was read by a limit, and by two rules for powers, as 1 or 0.
    /// https://github.com/asc-community/AngouriMath/issues/3229
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitTellsItsConstantsFromTheNumbersTheyRoundToTest
    {
        [Theory]
        [InlineData("(1 + 10^(-101))^t", "+oo")]
        [InlineData("(1 - 10^(-101))^t", "0")]
        [InlineData("(1 + 10^(-101))^(-t)", "0")]
        [InlineData("(1 + 10^(-900))^t", "+oo")]
        [InlineData("(e^(10^(-120)))^t", "+oo")]
        [InlineData("(1 - 1/pi^300)^t", "0")]
        [InlineData("(1 + 10^(-990))^t", "+oo")]
        [InlineData("(1 - 1/3^3000)^t", "0")]
        [InlineData("erf(20)^t", "0")]
        [InlineData("tanh(200)^t", "0")]
        [InlineData("t * (1 - erf(20))", "+oo")]
        [InlineData("t * (erf(20) - tanh(300))", "-oo")]
        [InlineData("t^(1 - erf(20))", "+oo")]
        [InlineData("(sin(1)^2 + cos(1)^2 + 10^(-150))^t", "+oo")]
        // These are 1.
        [InlineData("(sin(1)^2 + cos(1)^2)^t", "1")]
        [InlineData("(erf(20) + erfc(20))^t", "1")]
        // And these were told from 1 before.
        [InlineData("(1 + 10^(-99))^t", "+oo")]
        [InlineData("(1 - 10^(-60))^t", "0")]
        public void AtInfinity(string of, string expected)
        {
            Assert.Equal(expected.ToEntity().InnerSimplified, of.Limit("t", "+oo"));
            Assert.Equal(expected.ToEntity().InnerSimplified, $"limit({of}, t, +oo)".ToEntity().Evaled);
        }

        [Fact]
        public void TheConstantIsInTheAnswerAsWritten()
            => Assert.Equal("erf(20) * pi", "(t + 1)/t * erf(20) * pi".Limit("t", "+oo").Stringize());

        /// <summary>Nearer to 1 than 10,000 digits tell, or a positive number below every number there is: these limits were 1 and 0.</summary>
        [Theory]
        [InlineData("(1 + 10^(-6000))^t")]
        [InlineData("(1 + e^(-10^20))^t")]
        [InlineData("e^(-10^20) * t")]
        [InlineData("t^(e^(-10^20))")]
        public void LeftWhereNoDigitsTell(string of)
        {
            Assert.Contains(of.Limit("t", "+oo").Nodes, static node => node is Entity.Limitf);
            Assert.Contains($"limit({of}, t, +oo)".ToEntity().Evaled.Nodes, static node => node is Entity.Limitf);
            // Simplified, e^(-10^20) t is t / e^(10^20), whose divisor has an infinity for its decimal.
            Assert.Contains($"limit({of}, t, +oo)".ToEntity().Simplify().Nodes, static node => node is Entity.Limitf);
        }

        /// <summary>The sign of a is not known, and beside the infinity 1 - erf(20) would be read as 0.</summary>
        [Fact]
        public void LeftWhereTheAnswerWouldBeReadRounded()
            => Assert.Contains("limit", "a * (1 - erf(20)) * t".Limit("t", "+oo").Simplify().Stringize());

        [Theory]
        [InlineData("erf(20)^t")]
        [InlineData("2 * tanh(200)^t")]
        [InlineData("t^erf(20)")]
        [InlineData("t^(2 * erf(20))")]
        public void APowerKeepsSuchAConstant(string expr)
        {
            var simplified = expr.ToEntity().Simplify();
            Assert.Contains(simplified.Nodes, static node => node is Entity.Powf(var @base, var exponent)
                && (@base.Vars.Any() || exponent.Vars.Any()) && !(@base is Entity.Number || exponent is Entity.Number));
        }
    }
}
