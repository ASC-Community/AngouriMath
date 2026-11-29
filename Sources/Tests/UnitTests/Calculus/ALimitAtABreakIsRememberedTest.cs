//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Linq;
using System.Threading.Tasks;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The antiderivative of <c>1/(a + sin(x))</c> has a case for each sign of <c>a^2 - 1</c>, and a pole of
    /// <c>tan(x/2)</c> at <c>pi</c> in each, where its limits with <c>a</c> unknown are undecided after seconds. Those
    /// limits were taken outside the cache of the limits at a bound, so every candidate
    /// <c>Simplify</c> tried took them again, and the simplification of the integral over <c>[0, 2 pi]</c> did not
    /// finish. Without an assumption on <c>a</c> it is left unevaluated: it is <c>2 pi / sqrt(a^2 - 1)</c> for
    /// <c>a &gt; 1</c> and diverges for <c>|a| &lt;= 1</c>. https://github.com/asc-community/AngouriMath/issues/2658
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitAtABreakIsRememberedTest
    {
        [Theory]
        [InlineData("1/(a + sin(x))", "0", "2 pi")]
        [InlineData("1/(a + cos(x))", "0", "pi")]
        public void AParametricIntegralAcrossAPoleIsLeftUnevaluatedInTime(string integrand, string from, string to)
        {
            var task = Task.Run(() => integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify());
            Assert.True(task.Wait(TimeSpan.FromSeconds(60)), $"{integrand} over [{from}, {to}] did not finish");
            Assert.Contains(task.Result.Nodes, node => node is Integralf);
        }

        /// <summary>At a numeric parameter the same integral has its value.</summary>
        [Fact]
        public void AtANumericParameterItIsAnswered()
            => Assert.Equal(Number.Integer.Zero,
                ("integral(1/(3 + cos(x)), x, 0, 2 pi) - 2 pi / sqrt(8)").ToEntity().Simplify());
    }
}
