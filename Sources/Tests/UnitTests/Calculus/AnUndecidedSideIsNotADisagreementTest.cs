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
    /// A two-sided limit is NaN only where its sides disagree or one of them has no limit. Where a
    /// side is undecided, the NaN of an indeterminate form the machinery could not read is not that
    /// claim, and the limit is left unevaluated: the difference quotient of abs at a symbolic point
    /// is sgn(a) for every real a other than 0, and was answered NaN.
    /// https://github.com/asc-community/AngouriMath/issues/2667
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnUndecidedSideIsNotADisagreementTest
    {
        [Theory]
        [InlineData("(abs(a + x) - abs(a)) / x", "0")]
        [InlineData("(abs(x) - abs(a)) / (x - a)", "a")]
        [InlineData("(abs(a + x) - abs(a)) * x^(-1)", "0")]
        public void IsLeftUnevaluated(string expression, string destination)
        {
            // Through every entry point: the two-sided overload, the one naming the side, and Simplify of the node.
            foreach (var limit in new[] {
                expression.ToEntity().Limit("x", destination.ToEntity()),
                expression.ToEntity().Limit("x", destination.ToEntity(), AngouriMath.Core.ApproachFrom.BothSides),
                MathS.Limit(expression.ToEntity(), "x", destination.ToEntity()).Simplify() })
            {
                Assert.NotEqual(MathS.NaN, limit.Evaled);
                Assert.Contains(limit.Nodes, node => node is Entity.Limitf);
            }
        }

        /// <summary>Where the sides do disagree, or one has no limit, NaN stands.</summary>
        [Theory]
        [InlineData("abs(x) / x", "0")]
        [InlineData("1 / x", "0")]
        [InlineData("sin(1 / x)", "0")]
        [InlineData("e^(1 / x)", "0")]
        [InlineData("tan(x)", "pi / 2")]
        [InlineData("1 / (x - a)", "a")]
        [InlineData("abs(x + a) / x", "0")]
        public void ADisagreementIsStillNaN(string expression, string destination)
            => Assert.Equal(MathS.NaN, expression.ToEntity().Limit("x", destination.ToEntity()).Evaled);

        /// <summary>And a limit that exists is answered as before.</summary>
        [Fact]
        public void ANumericPointIsAnswered()
            => Assert.Equal(Entity.Number.Integer.One, "(abs(2 + x) - 2) / x".ToEntity().Limit("x", 0).Evaled);
    }
}
