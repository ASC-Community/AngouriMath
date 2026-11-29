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
    /// An infinity beside a symbolic constant is that infinity, and a quotient of square roots
    /// whose radicands are both negative on the way in is the root of the quotient. Both were left
    /// unevaluated. https://github.com/asc-community/AngouriMath/issues/2656
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class OneSidedLimitsAtAPoleAndAtNegativeRadicandsTest
    {
        [Theory]
        [InlineData("tan(x) - a", "pi/2", ApproachFrom.Left, "+oo")]
        [InlineData("tan(x) - a", "pi/2", ApproachFrom.Right, "-oo")]
        [InlineData("a - tan(x)", "pi/2", ApproachFrom.Left, "-oo")]
        [InlineData("tan(x) + ln(a)", "pi/2", ApproachFrom.Left, "+oo")]
        [InlineData("cotan(x) - a", "0", ApproachFrom.Right, "+oo")]
        [InlineData("sec(x) - a", "pi/2", ApproachFrom.Left, "+oo")]
        [InlineData("sqrt(cos(x)) / sqrt(pi/2 - x)", "pi/2", ApproachFrom.Right, "1")]
        [InlineData("sqrt(cos(x)) / sqrt(pi/2 - x)", "pi/2", ApproachFrom.Left, "1")]
        [InlineData("sqrt(sin(x)) / sqrt(x)", "0", ApproachFrom.Left, "1")]
        [InlineData("sqrt(x) / sqrt(x^3)", "0", ApproachFrom.Left, "+oo")]
        // A part the descent hands back as 1 / 0 is no constant: read as one beside -oo, this was -oo.
        [InlineData("(cotan(x) - 1/x) / (2 * x)", "0", ApproachFrom.Right, "-1/6")]
        [InlineData("(ln(sin(x)) - ln(x)) / x^2", "0", ApproachFrom.Right, "-1/6")]
        public void IsAnswered(string expression, string destination, ApproachFrom side, string expected)
        {
            var limit = expression.ToEntity().Limit("x", destination.ToEntity(), side);
            Assert.DoesNotContain(limit.Nodes, node => node is Entity.Limitf);
            Assert.Equal(expected.ToEntity().Evaled, limit.Evaled);
        }

        /// <summary>
        /// The values agree: tan(x) - a just left of pi/2 is large and positive for each a tried, and
        /// sqrt(cos(x)) / sqrt(pi/2 - x) just right of it is near 1.
        /// </summary>
        [Fact]
        public void TheValuesAgree()
        {
            foreach (var a in new[] { "-5/2", "3/5", "19/10" })
            {
                var near = "tan(pi/2 - 1/1000000) - a".ToEntity().Substitute("a", a.ToEntity()).Evaled;
                Assert.True(((Entity.Number.Real)near).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromInt32(100000)) > 0);
            }
            var root = (Entity.Number.Complex)"sqrt(cos(pi/2 + 1/1000000)) / sqrt(-1/1000000)".ToEntity().Evaled;
            Assert.True(((Entity.Number.Complex)(root - 1).Evaled).Abs() < 1e-6);
        }
    }
}
