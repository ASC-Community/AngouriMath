//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A limit that comes back as 0 written another way -- <c>sin(a) / cos(a) - tan(a)</c>,
    /// <c>1/2 a + -1/2 a</c> -- is read as 0. Left as written it made the difference quotient of
    /// <c>tan</c> at a symbolic point a constant over a vanishing divisor, which answered NaN.
    /// https://github.com/asc-community/AngouriMath/issues/2639
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AZeroLimitWrittenAnotherWayTest
    {
        [Theory]
        [InlineData("(tan(a + x) - tan(a)) / x", "0", "1 / cos(a)^2")]
        [InlineData("(tan(x) - tan(a)) / (x - a)", "a", "1 / cos(a)^2")]
        [InlineData("(cotan(a + x) - cotan(a)) / x", "0", "-1 / sin(a)^2")]
        [InlineData("(sec(a + x) - sec(a)) / x", "0", "sin(a) / cos(a)^2")]
        [InlineData("(cosh(a * x) - 1) / x^2", "0", "a^2 / 2")]
        [InlineData("(cosh(a * x) - 1) / x", "0", "0")]
        [InlineData("(artanh(a + x) - artanh(a)) / x", "0", "1 / (1 - a^2)")]
        [InlineData("(((a + x)^2)^2 - a^4) / x", "0", "4 * a^3")]
        public void IsTheValue(string expression, string point, string expected)
        {
            foreach (var side in new[] { ApproachFrom.BothSides, ApproachFrom.Left, ApproachFrom.Right })
            {
                var limit = expression.ToEntity().Limit("x", point.ToEntity(), side);
                Assert.DoesNotContain(limit.Nodes, node => node is Entity.Limitf);
                foreach (var value in new[] { "-7/10", "3/5", "19/10" })
                {
                    var got = limit.Substitute("a", value.ToEntity()).Evaled;
                    var want = expected.ToEntity().Substitute("a", value.ToEntity()).Evaled;
                    Assert.True(got is Entity.Number.Complex { IsNaN: false } g && want is Entity.Number.Complex w
                        && ((Entity.Number.Complex)(g - w).Evaled).Abs() < 1e-20,
                        $"{expression} at {point} from {side}: {limit} = {got} at a = {value}, against {want}");
                }
            }
        }
    }
}
