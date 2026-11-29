//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Threading.Tasks;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A quotient by a nonzero constant was asked whole before its dividend, through the solvers that rewrite it, so
    /// the limit of <c>4 arctan((6 tan(x/2) + 2)/(4 sqrt(2))) / (4 sqrt(2))</c> at <c>pi</c> took seventeen seconds,
    /// and the integral of <c>1/(3 + sin(x))</c> over a range across <c>pi</c>, which asks it at the pole of
    /// <c>tan(x/2)</c>, did not finish. https://github.com/asc-community/AngouriMath/issues/2648
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ALimitOverAConstantIsTheDividendsLimitTest
    {
        private static Entity Within(Func<Entity> compute, string what)
        {
            var task = Task.Run(compute);
            Assert.True(task.Wait(TimeSpan.FromSeconds(60)), $"{what} did not finish");
            return task.Result;
        }

        /// <summary>Values from mpmath's quadrature at 30 digits.</summary>
        [Theory]
        [InlineData("1/(3 + sin(x))", "0", "2 pi", "2.22144146907918312350794049503")]
        [InlineData("1/(3 + sin(x))", "0", "5", "1.68876091503969438318989039524")]
        public void TheIntegralAcrossThePoleIsAnswered(string integrand, string from, string to, string expected)
        {
            var integral = Within(() => integrand.ToEntity().Integrate("x", from.ToEntity(), to.ToEntity()).Simplify(), integrand);
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            Assert.True((integral - expected.ToEntity()).EvalNumerical().Abs() < 1e-12,
                $"{integrand} over [{from}, {to}] was {integral}, not {expected}");
        }

        /// <summary>
        /// Within a budget of 200 limits asked along the way, which the dividend's limit needs a few dozen of; the
        /// quotient asked whole spent thousands, which is where the seconds went.
        /// </summary>
        [Theory]
        [InlineData("arctan((6 tan(x / 2) + 2) / (4 sqrt(2))) / (4 sqrt(2))", "pi / (8 sqrt(2))")]
        [InlineData("4 arctan((6 tan(x / 2) + 2) / (4 sqrt(2))) / (4 sqrt(2))", "pi / (2 sqrt(2))")]
        public void TheLimitFromTheLeftIsAnswered(string expression, string expected)
        {
            var limit = Within(() => Functions.Algebra.LimitFunctional.WithinABudget(200,
                () => expression.ToEntity().Limit("x", "pi", ApproachFrom.Left)), expression);
            Assert.DoesNotContain(limit.Nodes, node => node is Limitf);
            Assert.True((limit - expected.ToEntity()).EvalNumerical().Abs() < 1e-12, $"{expression} at pi- was {limit}");
        }
    }
}
