//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals an equation holds at a real number only where every value in it is real, so <c>sqrt(x) = i</c>
    /// has no root (https://github.com/asc-community/AngouriMath/issues/2886). A root with a name in it was checked only
    /// by putting it back into the equation over the complex numbers, and kept where the equation's values are not
    /// real: <c>x + sqrt(x) = -y^2 + i y</c> was answered <c>-y^2</c> for every <c>y &gt; 0</c>, through
    /// <c>sqrt(-y^2) = i y</c>. Each answer here, at the value of <c>y</c>, is what the equation with that number
    /// written for <c>y</c> is answered, where that is solved.
    /// https://github.com/asc-community/AngouriMath/issues/3010
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsARootThroughAValueNotRealTest
    {
        /// <summary>The members of <paramref name="roots"/> whose condition holds at <c>y</c>, as numbers.</summary>
        private static List<Number.Complex> MembersAt(Entity roots, Entity y)
        {
            Assert.True(roots is FiniteSet, $"{roots} is not a list of roots");
            var values = new List<Number.Complex>();
            foreach (var member in (FiniteSet)roots)
            {
                var (body, condition) = member is Providedf(var expression, var predicate) ? (expression, predicate) : (member, (Entity)Boolean.True);
                var holds = condition.Substitute("y", y).Simplify().Evaled;
                Assert.True(holds is Boolean, $"{member} has the condition {holds} at y = {y}");
                if (holds == Boolean.False)
                    continue;
                values.Add((Number.Complex)body.Substitute("y", y).EvalNumerical());
            }
            return values;
        }

        [Theory]
        [InlineData("x + sqrt(x) = -y^2 + i * y", "1")]
        [InlineData("x + sqrt(x) = -y^2 + i * y", "2")]
        [InlineData("x + sqrt(x) = -y^2 + i * y", "0", "0")]
        [InlineData("sqrt(x)^2 = y", "-1")]
        [InlineData("sqrt(x)^2 = y", "1", "1")]
        [InlineData("sqrt(x) * sqrt(x - 1) = y", "-1")]
        [InlineData("sqrt(x) * sqrt(x - 1) = y", "1", "(1 + sqrt(5)) / 2")]
        [InlineData("sqrt(x) = y * i", "1")]
        [InlineData("sqrt(x) = y * i", "0", "0")]
        [InlineData("sqrt(x) = y - 1 + i * y", "1")]
        // A sine of r + i m is real where m = 0 or cos(r) = 0.
        [InlineData("arcsin(x) = -y^2 + i * y", "1/2")]
        [InlineData("arcsin(x) = -y^2 + i * y", "0", "0")]
        public void Issue3010_ARootThroughAValueNotRealIsNotReal(string equation, string y, params string[] roots)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var at = y.ToEntity();
            foreach (var solved in new Entity[] { MathS.SolveEquation(equation.ToEntity(), "x"), equation.ToEntity().Solve("x") })
            {
                var members = MembersAt(solved, at);
                Assert.True(members.Count == roots.Length, $"{solved.Stringize()} at y = {y} is {{ {string.Join(", ", members)} }}");
                foreach (var root in roots)
                {
                    var expected = (Number.Complex)root.ToEntity().EvalNumerical();
                    Assert.True(members.Any(member => ((Number.Real)(member - expected).Abs().EvalNumerical()).EDecimal.ToDouble() < 1e-9),
                        $"{root} is missing from {solved.Stringize()} at y = {y}");
                }
            }
            // And the same as the equation with the number written for y, where that is solved.
            var concrete = equation.ToEntity().Substitute("y", at).Solve("x");
            Assert.True(concrete is not FiniteSet listed || listed.Count == roots.Length, $"{concrete} with y = {y}");
        }

        /// <summary>
        /// A root provided a name equal to a number is read at that number: <c>sin(x^2 - 2x) = y + i y</c> has
        /// <c>1 -+ sqrt(1 + arcsin(y + i y) + 2 pi n)</c> provided <c>y = 0</c>, not real at <c>y = 0</c> and <c>n &lt; 0</c>.
        /// </summary>
        [Theory]
        [InlineData(-1, 0)]
        [InlineData(-2, 0)]
        [InlineData(0, 4)]
        [InlineData(1, 4)]
        public void Issue3010_ARootIsReadAtTheNumberItsNameIsProvided(int n, int count)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            var solved = "sin(x^2 - 2*x) = y + i * y".ToEntity().Solve("x");
            Assert.True(solved is IndexedUnionf, solved.Stringize());
            var (parameter, body) = solved is IndexedUnionf(var name, _, var set) ? (name, set) : default;
            var members = MembersAt(body.Substitute(parameter, n), 0);
            Assert.True(members.Count == count, $"{solved.Stringize()} at y = 0, n = {n} is {{ {string.Join(", ", members)} }}");
            Assert.All(members, member => Assert.True(member is Number.Real, $"{member} is not real"));
        }

        /// <summary>
        /// A condition that holds at every real value of the names where it has one is not added: the radicand of
        /// <c>sqrt(x - y) = 2</c> at its root is <c>4 + y - y</c>, and the square root's own <c>y ^ 2</c>.
        /// </summary>
        [Theory]
        [InlineData("sqrt(x - y) = 2", "{ 4 + y }")]
        [InlineData("sqrt(x) = y", "{ y ^ 2 provided y >= 0 }")]
        [InlineData("arcsin(x) = y", "{ sin(y) provided -1/2 * pi <= y and y <= 1/2 * pi }")]
        public void Issue3010_AConditionThatAlwaysHoldsIsNotAdded(string equation, string expected)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal(expected, equation.ToEntity().Solve("x").Stringize());
        }
    }
}
