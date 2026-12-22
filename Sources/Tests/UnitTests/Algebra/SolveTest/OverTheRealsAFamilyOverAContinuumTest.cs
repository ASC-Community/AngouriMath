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
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a family of roots is its real members, read from the family and not from the
    /// right-hand side: <c>sgn(x) = i</c> was answered <c>{ i r_1 }</c> for <c>r_1 &gt; 0</c>, none of
    /// whose members is real, while <c>sgn(i x) = i</c> is <c>x = r_1</c>, every member of which is.
    /// https://github.com/asc-community/AngouriMath/issues/2843
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAFamilyOverAContinuumTest
    {
        private static Set OverTheReals(string equation)
        {
            using (MathS.Settings.Codomain.Set(Domain.Real))
                return equation.ToEntity().Solve("x");
        }

        /// <summary>The members of a finite set of numbers, each real, in order.</summary>
        private static double[] RealValues(Set answer)
        {
            var finite = Assert.IsType<FiniteSet>(answer);
            return finite.Select(member =>
            {
                var value = Assert.IsAssignableFrom<Number.Complex>(member.Evaled);
                Assert.True(value.ImaginaryPart.IsZero, $"{member} is {value}, not real");
                return value.RealPart.EDecimal.ToDouble();
            }).OrderBy(value => value).ToArray();
        }

        [Theory]
        [InlineData("sgn(x) = i")]
        [InlineData("sgn(x) = -i")]
        [InlineData("sgn(x) = (1 + i) / sqrt(2)")]
        [InlineData("sgn(x) = (3 + 4i) / 5")]
        [InlineData("sgn(2x + 1) = i")]
        [InlineData("2 sgn(x) + 1 = 1 + 2i")]
        // x = sqrt(-r) and x = sqrt(i r), real nowhere for r > 0.
        [InlineData("sgn(x^2) = -1")]
        [InlineData("sgn(x^2) = i")]
        // (1 + i) x = i r is x = (1 + i) r / 2, real only at r = 0.
        [InlineData("sgn((1 + i) x) = i")]
        [InlineData("sgn((1 + i) x - i) = i")]
        // (sqrt(2) + i) x is positive for no real x: its argument is arctan(1 / sqrt(2)) or that minus pi.
        [InlineData("sgn((sqrt(2) + i) x) = 1")]
        // The cube root i^(1/3) r^(1/3) and its two rotations: each cube is i r, and none is real.
        [InlineData("sgn(x^3) = i")]
        // The inverse of a modulus whose radius is 0: -i, for every angle.
        [InlineData("abs(x + i) = 0")]
        // ln(2) + 2 pi i n - i is real at n = 1 / (2 pi) alone, which is not whole.
        [InlineData("e^(x + i) = 2")]
        [InlineData("e^((1 + i) x) = 2")]
        // sin(i x) = i sinh(x), which is not real for a real x unless 0.
        [InlineData("sin(i x) = 1/2")]
        public void Issue2843_HasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        /// <summary>
        /// A line in the parameter whose slope is not real is real at one value of it, and where the
        /// parameter's set has that value the family is the root there: <c>sgn(x + i) = i</c> is
        /// <c>x = i r - i</c>, real at <c>r = 1</c>, and <c>sgn(0 + i) = i</c>.
        /// </summary>
        [Theory]
        [InlineData("sgn(x + i) = i", 0)]
        [InlineData("sgn(x - i) = -i", 0)]
        [InlineData("sgn(x + i) = (1 + i) / sqrt(2)", 1)]
        [InlineData("sgn((1 + i) x - i) = 1", 1)]
        // sgn(1 + i)^2 = ((1 + i) / sqrt(2))^2 = i.
        [InlineData("sgn(x + i)^2 = i", 1)]
        public void Issue2843_TheOneRealMember(string equation, double root)
            => Assert.Equal(new[] { root }, RealValues(OverTheReals(equation)));

        /// <summary>
        /// The inverse of a modulus, <c>p + q e^(i r)</c>, is a circle, which meets the real line at
        /// <c>Re(p) &#177; sqrt(|q|^2 - Im(p)^2)</c>: <c>|x + i| = 2</c> at <c>&#177;sqrt(3)</c>.
        /// </summary>
        [Theory]
        [InlineData("abs(x + i) = 2", -1.7320508075688772, 1.7320508075688772)]
        [InlineData("abs(i x) = 2", -2.0, 2.0)]
        [InlineData("abs((1 + i) x) = 2", -1.4142135623730951, 1.4142135623730951)]
        [InlineData("abs(x + i) = 1", 0.0)]
        public void Issue2843_AModulusMeetsTheRealLine(string equation, params double[] roots)
        {
            var values = RealValues(OverTheReals(equation));
            Assert.Equal(roots.Length, values.Length);
            for (var i = 0; i < roots.Length; i++)
                Assert.Equal(roots[i], values[i], 12);
        }

        /// <summary>
        /// A family whose members are real at one whole number is that member: <c>cos(i x) = 2</c>
        /// is <c>cosh(x) = 2</c>, whose roots are <c>&#177;ln(2 + sqrt(3))</c>, and the family
        /// <c>(&#177;arccos(2) + 2 pi n) / i</c> is real at <c>n = 0</c>.
        /// </summary>
        [Fact]
        public void Issue2843_RealAtOneWholeNumber()
        {
            var values = RealValues(OverTheReals("cos(i x) = 2"));
            var root = System.Math.Log(2 + System.Math.Sqrt(3));
            Assert.Equal(2, values.Length);
            Assert.Equal(-root, values[0], 12);
            Assert.Equal(root, values[1], 12);
        }

        /// <summary>
        /// A number off the real line times a real function of the parameter is real where that
        /// function is 0: <c>sgn(x^3) = 1</c> was answered with <c>r^(1/3)</c> and its two products
        /// with <c>(-1 &#177; i sqrt(3)) / 2</c>, which are 0 at <c>r = 0</c> alone.
        /// </summary>
        [Theory]
        [InlineData("sgn(x^3) = 1", 2.0)]
        [InlineData("sgn(x^3) = -1", -2.0)]
        [InlineData("floor(x^3) = 1", 2.0)]
        public void Issue2843_OnlyTheRealCubeRoot(string equation, double atEight)
        {
            var finite = Assert.IsType<FiniteSet>(OverTheReals(equation));
            var member = Assert.Single(finite);
            while (member is Providedf(var expression, _))
                member = expression;
            var parameter = Assert.Single(member.Vars);
            // r^(1/3) at r = 8, and (-r)^(1/3) there; floor's (1 + t)^(1/3) at t = 7, which its set does not have.
            Assert.Equal(atEight, member.Substitute(parameter, 8 - (equation.StartsWith("floor") ? 1 : 0)).EvalNumerical().RealPart.EDecimal.ToDouble(), 12);
        }

        [Fact]
        public void Issue2843_OnlyTheRealCubeRootsOfAWholeFamily()
        {
            var answer = OverTheReals("sin(x^3) = 1/2");
            Assert.Equal("union({ (pi / 6 + 2 * pi * n) ^ (1/3), (5/6 * pi + 2 * pi * n) ^ (1/3) }, n in ZZ)", answer.Stringize());
        }

        /// <summary>
        /// A square root of a real line in the parameter is real on a half-line, and where the
        /// parameter's set meets it in part the family is provided the parameter is on it:
        /// <c>sgn(x^2 + 1) = 1</c> is <c>&#177;sqrt(r - 1)</c>, real for <c>r &gt;= 1</c>.
        /// </summary>
        [Theory]
        [InlineData("sgn(x^2 + 1) = 1", "{ sqrt(r_1 - 1) provided r_1 >= 1, -sqrt(r_1 - 1) provided r_1 >= 1 }")]
        [InlineData("sgn(x^2 - 1) = -1", "{ sqrt(-r_1 + 1) provided r_1 <= 1 and r_1 > 0, -sqrt(-r_1 + 1) provided r_1 <= 1 and r_1 > 0 }")]
        public void Issue2843_ProvidedOnTheHalfLine(string equation, string answer)
            => Assert.Equal(answer, OverTheReals(equation).Stringize());

        /// <summary>A family every member of which is real is answered as before.</summary>
        [Theory]
        [InlineData("sgn(i x) = i", "{ i * r_1 / i provided r_1 > 0 }")]
        [InlineData("sgn(x) = 1", "{ r_1 provided r_1 > 0 }")]
        [InlineData("sgn(x) = -1", "{ -r_1 provided r_1 > 0 }")]
        [InlineData("sgn(x^2) = 1", "{ sqrt(r_1) provided r_1 > 0, -sqrt(r_1) provided r_1 > 0 }")]
        [InlineData("sin(x) = 1/2", "union({ pi / 6 + 2 * pi * n, 5/6 * pi + 2 * pi * n }, n in ZZ)")]
        public void Issue2843_AFamilyOfRealMembersIsKept(string equation, string answer)
            => Assert.Equal(answer, OverTheReals(equation).Stringize());

        /// <summary>Over the complex numbers, the default, the family is still answered.</summary>
        [Theory]
        [InlineData("sgn(x) = i", "{ i * r_1 provided r_1 > 0 }")]
        [InlineData("sgn(x + i) = i", "{ i * r_1 - i provided r_1 > 0 }")]
        [InlineData("abs(x + i) = 2", "{ 2 * e ^ (i * r_1) - i provided r_1 in RR }")]
        public void Issue2843_OverTheComplexNumbersTheFamilyIsAnswered(string equation, string answer)
            => Assert.Equal(answer, equation.ToEntity().Solve("x").Stringize());

        /// <summary>
        /// A family through a whole number and a parameter over an interval is provided where its members are real:
        /// <c>floor(sin(x)) = 1</c> is <c>arcsin(1 + t_1) + 2 pi n</c>, and <c>arcsin(3/2)</c> is not real.
        /// https://github.com/asc-community/AngouriMath/issues/3095
        /// </summary>
        [Theory]
        [InlineData("floor(sin(x)) = 1", "t_1", "0", "1/2")]
        [InlineData("floor(cos(x)) = 1", "t_1", "0", "1/2")]
        [InlineData("round(sin(x)) = 1", "t_1", "-1/4", "1/4")]
        [InlineData("round(2 * cos(x)) = 2", "t_1", "-1/4", "1/4")]
        [InlineData("floor(3/2 + sin(x)) = 2", "t_1", "1/4", "3/4")]
        [InlineData("floor(sin(x)^2) = 1", "t_1", "0", "1/2")]
        [InlineData("round(1 / cos(x)) = 1", "t_1", "1/4", "-1/4")]
        [InlineData("sgn(sin(x)) = 1", "r_1", "1/2", "2")]
        [InlineData("sgn(cos(x)) = -1", "r_1", "1/2", "2")]
        public void Issue3095_AFamilyOverBothIsProvidedWhereItIsReal(string equation, string parameter, string real, string notReal)
        {
            var family = Assert.IsType<IndexedUnionf>(OverTheReals(equation));
            foreach (var member in Assert.IsType<FiniteSet>(family.Body))
            {
                var provided = Assert.IsType<Providedf>(member);
                Entity At(Entity part, string value) => part.Substitute(parameter, value.ToEntity()).Substitute("n", 1);
                Assert.Equal(Entity.Boolean.True, At(provided.Predicate, real).Evaled);
                Assert.IsAssignableFrom<Number.Real>(At(provided.Expression, real).Evaled);
                Assert.Equal(Entity.Boolean.False, At(provided.Predicate, notReal).Evaled);
                Assert.False(At(provided.Expression, notReal).Evaled is Number.Real);
            }
        }

        /// <summary>What holds wherever the parameter ranges is not said, so these families are as they were.</summary>
        [Theory]
        [InlineData("floor(cos(x)) = 0", "union({ arccos(t_1) + 2 * pi * n provided t_1 in RR and t_1 >= 0 and t_1 < 1, -arccos(t_1) + 2 * pi * n provided t_1 in RR and t_1 >= 0 and t_1 < 1 }, n in ZZ)")]
        [InlineData("floor(sin(x)) = -1", "union({ arcsin(-1 + t_1) + 2 * pi * n provided t_1 in RR and t_1 >= 0 and t_1 < 1, pi - arcsin(-1 + t_1) + 2 * pi * n provided t_1 in RR and t_1 >= 0 and t_1 < 1 }, n in ZZ)")]
        [InlineData("floor(tan(x)) = 2", "union({ arctan(2 + t_1) + pi * n provided t_1 in RR and t_1 >= 0 and t_1 < 1 }, n in ZZ)")]
        [InlineData("floor(sin(1 / x)) = 0", "union({ 1 / (arcsin(t_1) + 2 * pi * n) provided t_1 in RR and t_1 >= 0 and t_1 < 1, 1 / (pi - arcsin(t_1) + 2 * pi * n) provided t_1 in RR and t_1 >= 0 and t_1 < 1 }, n in ZZ)")]
        public void Issue3095_AFamilyRealEverywhereIsKept(string equation, string answer)
            => Assert.Equal(answer, OverTheReals(equation).Stringize());

        /// <summary>The bounds of a sine and a cosine leave these no root.</summary>
        [Theory]
        [InlineData("floor(sin(x)) = 2")]
        [InlineData("floor(2 * sin(x)) = 3")]
        [InlineData("round(cos(x / 2) + 1) = -2")]
        public void Issue3095_AFamilyRealNowhereIsEmpty(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));
    }
}
