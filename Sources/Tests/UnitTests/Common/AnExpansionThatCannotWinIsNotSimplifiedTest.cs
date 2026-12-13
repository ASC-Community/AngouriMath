//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Threading.Tasks;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// A power of a sum holding a quotient multiplies out into a sum of hundreds of quotients, and
    /// <c>Simplify</c> simplified that expansion as a candidate, gathering it a pair of fractions at
    /// a time, before ranking it last: <c>((x + tanh(-2) - 2y)^2)^3</c> took 10 s and came back as it
    /// went in. A letter in place of <c>tanh(-2)</c> stays one atom and took 0.01 s.
    /// https://github.com/asc-community/AngouriMath/issues/2722
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class AnExpansionThatCannotWinIsNotSimplifiedTest
    {
        /// <summary>
        /// A backstop, not a measurement: these take under 0.6 s on a loaded desktop, and 14 s to
        /// more than 20 s before the fix.
        /// </summary>
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(15);

        [Theory]
        [InlineData("((x + tanh(-2) - 2 * y)^2)^3")]
        [InlineData("(((x + tanh(-2) - 2 * y)^2)^2)^2")]
        [InlineData("((x + tanh(-2) - 2 * y + z)^2)^3")]
        [InlineData("((x + (b - 1) / (b + 1) - 2 * y)^2)^3")]
        public void ItFinishesWithTheSameValue(string input)
        {
            var expression = input.ToEntity();
            var task = Task.Run(() => expression.Simplify());
            Assert.True(task.Wait(Budget), $"{input} did not simplify within {Budget.TotalSeconds} s");
            var at = new (string Name, double Value)[] { ("x", 0.7), ("y", -0.3), ("z", 1.1), ("b", 2.5) };
            Entity before = expression, after = task.Result;
            foreach (var (name, value) in at)
            {
                before = before.Substitute(name, value);
                after = after.Substitute(name, value);
            }
            var expected = before.EvalNumerical().RealPart.EDecimal.ToDouble();
            var actual = after.EvalNumerical().RealPart.EDecimal.ToDouble();
            Assert.True(Math.Abs(expected - actual) <= 1e-9 * Math.Max(1, Math.Abs(expected)),
                $"{input} became {after.Stringize()}: {actual} where it was {expected}");
        }
    }
}
