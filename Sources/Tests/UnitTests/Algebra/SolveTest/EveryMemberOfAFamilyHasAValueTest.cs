//
// Copyright (c) 2019-2027 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;
using Domain = AngouriMath.Core.Domain;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>A root is a number, so a family of them leaves out each whole number at which its expression has no finite value.</summary>
    [Trait("Area", "Algebra")]
    public sealed class EveryMemberOfAFamilyHasAValueTest
    {
        /// <summary>The members of the indexed unions in <paramref name="set"/> at whole numbers from -3 to 8 in their ranges.</summary>
        private static IEnumerable<Entity> Members(Entity set) => set switch
        {
            Set.Unionf(var left, var right) => Members(left).Concat(Members(right)),
            Set.IndexedUnionf(var name, var over, var body) => Enumerable.Range(-3, 12).Where(at => ((Set)over).TryContains(at, out var contains) && contains)
                .SelectMany(at => Members(body.Substitute(name, at))),
            Set.FiniteSet listed => listed,
            _ => Enumerable.Empty<Entity>(),
        };

        private static Number? ValueOf(Entity member)
        {
            var at = member.Substitute("a", "3/4");
            if (at is Providedf(var value, var condition))
                return condition.Evaled == Entity.Boolean.False ? null : Assert.IsAssignableFrom<Number>(value.Evaled);
            return Assert.IsAssignableFrom<Number>(at.Evaled);
        }

        private static bool IsNear(Number member, string value)
            => member is Number.Complex number && Number.Abs(number - (Number.Complex)value.ToEntity().Evaled).EDecimal.ToDouble() < 1e-20;

        [Theory]
        [InlineData("cos(x / x^2) = 1", "1/(2 * pi)", false)]
        [InlineData("sin(x / x^2) = 0", "1/pi", false)]
        [InlineData("tan(x / x^2) = 0", "-1/pi", false)]
        [InlineData("cos(a * x / x^2) = 1", "3/8 / pi", false)]
        [InlineData("cos(a / x) = 1", "3/8 / pi", false)]
        [InlineData("tan((x - a) / (x - a)^2) = 0", "1/pi + 3/4", false)]
        [InlineData("sin(pi * x / (x - 1)) = 0", "2", false)]
        [InlineData("sin(pi * (x + 1) / (x - 1)) = 0", "3", false)]
        // 1/x + 1/7 = 1/k has no root where k = 7.
        [InlineData("sin(pi / (1/x + 1/7)) = 0", "7/6", false)]
        [InlineData("e^(x / x^2) = 1", "1/(2 * pi * i)", true)]
        [InlineData("e^(a / x^2) = 1", "sqrt(3/8 / (pi * i))", true)]
        [InlineData("e^(x^2 / (x^3 - x^2)) = 1", "1 + 1/(2 * pi * i)", true)]
        // e^(1/x) is a whole number k other than 0, and 1/x = ln(k) + 2 pi i n is not 0.
        [InlineData("e^(2 * pi * i * e^(1/x)) = 1", "1/ln(2)", true)]
        [InlineData("sin(e^x) = 0", "ln(pi)", true)]
        public void NoMemberIsInfiniteOrWithoutAValue(string equation, string root, bool overTheComplexNumbersOnly)
        {
            foreach (var codomain in overTheComplexNumbersOnly ? new[] { Domain.Complex } : new[] { Domain.Complex, Domain.Real })
            {
                using var _ = MathS.Settings.Codomain.Set(codomain);
                var members = Members(equation.ToEntity().Solve("x")!).Select(ValueOf).OfType<Number>().ToList();
                Assert.All(members, member => Assert.True(member is Number.Complex { IsFinite: true }, member.Stringize()));
                Assert.Contains(members, member => IsNear(member, root));
            }
        }

        // e^y = x has no solution at x = 0, one of the solutions 2 pi n of sin(x) = 0, and the row is one solution.
        [Fact]
        public void ARowOfASystemLeavesTheWholeNumberOutOfEachEntry()
        {
            var rows = MathS.Equations("sin(x) = 0", "e^y = x").Solve("x", "y")!;
            Assert.Equal(2, rows.RowCount);
            var at0 = Enumerable.Range(0, 2).Select(row => Enumerable.Range(0, 2)
                .Select(column => rows[row, column].Vars.Distinct().Aggregate(rows[row, column], static (entry, name) => entry.Substitute(name, 0)).Evaled).ToList()).ToList();
            Assert.Single(at0, static row => row.All(static entry => entry is Number.Complex { IsFinite: true }));
            Assert.Single(at0, static row => row.All(static entry => entry is not Number.Complex { IsFinite: true }));
        }
    }
}
