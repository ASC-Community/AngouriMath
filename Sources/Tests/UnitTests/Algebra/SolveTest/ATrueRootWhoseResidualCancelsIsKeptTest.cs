//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// Over the reals the roots of <c>|x^3 - 10 x + 10^-70| = 10^-71</c> near <c>±sqrt(10)</c> were dropped as
    /// spurious: at them <c>x^3</c> and <c>10 x</c>, near 31.6, cancel to about <c>10^-70</c>, which evaluation took for
    /// zero, so the residual read as large beside the terms <c>10^-71</c>, and the equation was answered <c>{ }</c>.
    /// The roots are checked against mpmath at 350 digits.
    /// https://github.com/asc-community/AngouriMath/issues/2783
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ATrueRootWhoseResidualCancelsIsKeptTest
    {
        private static System.Collections.Generic.List<EDecimal> RealRoots(string equation)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solved = Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"));
            return solved.Select(root => Assert.IsAssignableFrom<Number.Real>(root.Evaled).EDecimal).ToList();
        }

        private static bool Agrees(EDecimal value, string expected)
            => value.Subtract(EDecimal.FromString(expected)).Abs().CompareTo(EDecimal.FromString("1E-90")) < 0;

        [Theory]
        [InlineData("abs(x^3 - 10 x + 10^(-70)) - 10^(-71) = 0",
            "-3.162277660168379331998893544432718533719555139325216826857504852792594444139238221344248108379300295",
            "-3.162277660168379331998893544432718533719555139325216826857504852792594443139238221344248108379300295",
            "3.162277660168379331998893544432718533719555139325216826857504852792594433139238221344248108379300295",
            "3.162277660168379331998893544432718533719555139325216826857504852792594434139238221344248108379300295")]
        [InlineData("abs(x^3 - 10 x + 10^(-50)) - 10^(-51) = 0",
            "-3.162277660168379331998893544432718533719555139325217376857504852792594438639238221344248108379300295",
            "-3.162277660168379331998893544432718533719555139325217276857504852792594438639238221344248108379300295",
            "3.162277660168379331998893544432718533719555139325216276857504852792594438639238221344248108379300295",
            "3.162277660168379331998893544432718533719555139325216376857504852792594438639238221344248108379300295")]
        public void EveryRootNearTheCancellationIsKept(string equation, params string[] roots)
        {
            var found = RealRoots(equation);
            foreach (var root in roots)
                Assert.Contains(found, value => Agrees(value, root));
        }

        // Two roots 10^-152 apart, which a hundred digits do not tell apart, are each the root found to a hundred digits.
        [Fact]
        public void ARootCloserThanTheDigitsIsKept()
        {
            const string sqrt10 = "3.162277660168379331998893544432718533719555139325216826857504852792594438639238221344248108379300295";
            var found = RealRoots("abs(x^3 - 10 x + 10^(-150)) - 10^(-151) = 0");
            Assert.Contains(found, value => Agrees(value, sqrt10));
            Assert.Contains(found, value => Agrees(value, "-" + sqrt10));
        }

        // A modulus plus a positive number has no root, however much the inside cancels.
        [Theory]
        [InlineData("abs(x^3 - 10 x) + 10^(-71) = 0")]
        [InlineData("abs(x^3 - 10 x + 10^(-70)) + abs(x^3 - 10 x - 10^(-70)) - 10^(-71) = 0")]
        public void NoRootIsMadeWhereThereIsNone(string equation)
            => Assert.Empty(RealRoots(equation));
    }
}
