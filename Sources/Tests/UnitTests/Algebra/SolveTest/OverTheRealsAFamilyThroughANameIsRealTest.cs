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

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a family of roots through another name, or through a whole parameter alone, is its
    /// real members: <c>sin(x) = y</c> was <c>arcsin(y) + 2 pi n</c> at every real <c>y</c>,
    /// <c>sin(x y) = 3</c> and <c>cos(sqrt(x) - y) = -3</c> had families none of whose members is real,
    /// <c>cos(x^2 + y^2) = y^2</c> kept the square roots of negative numbers, and <c>sin(x^3 - x) = pi/4</c>
    /// Cardano's roots that are not real at any <c>n</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3010
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAFamilyThroughANameIsRealTest
    {
        private static readonly int[] Indices = { -3, -2, -1, 0, 1, 2, 3 };

        /// <summary>
        /// The members at <see cref="Indices"/> of <paramref name="roots"/> at <c>y</c>, each whose condition
        /// holds there, checked to be real and a root of <paramref name="equation"/>.
        /// </summary>
        private static List<Number.Real> RealMembers(Entity roots, string equation, string y)
        {
            var written = equation.ToEntity() is Equalsf(var left, var right) ? left - right : equation.ToEntity();
            var at = y.ToEntity();
            var values = new List<Number.Real>();
            foreach (var member in roots.Members(Indices))
            {
                var (body, condition) = member is Providedf(var expression, var predicate) ? (expression, predicate) : (member, (Entity)Boolean.True);
                var holds = condition.Substitute("y", at).Simplify().Evaled;
                Assert.True(holds is Boolean, $"{member} has the condition {holds} at y = {y}");
                if (holds == Boolean.False)
                    continue;
                var value = body.Substitute("y", at).EvalNumerical();
                Assert.True(value is Number.Real, $"{member} is {value} at y = {y}, not real");
                var residual = written.Substitute("y", at).Substitute("x", value).EvalNumerical();
                Assert.True(residual is Number.Complex { IsFinite: true } r && r.Abs().EDecimal.ToDouble() < 1e-9, $"{value} leaves {residual} at y = {y}");
                values.Add((Number.Real)value);
            }
            return values;
        }

        [Theory]
        [InlineData("sin(x) = y", "1/2", "pi / 6", "5 pi / 6")]
        [InlineData("sin(x) = y", "-1", "-pi / 2")]
        [InlineData("sin(x) = y", "2")]
        [InlineData("sin(x) = y", "-37/10")]
        [InlineData("sin(x y) = 3", "37/100")]
        [InlineData("sin(x y) = 3", "-2")]
        [InlineData("cos(x / y - 1) = y^2", "1/2", "(arccos(1/4) + 1) / 2", "(1 - arccos(1/4)) / 2")]
        [InlineData("cos(x / y - 1) = y^2", "-13/10")]
        [InlineData("cos(sqrt(x) - y) = -3", "37/100")]
        [InlineData("cos(sqrt(x) + y) = -3", "-2")]
        [InlineData("cos(x^2 + y^2) = y^2", "37/100", "1.13866810727959492768693262696", "-1.13866810727959492768693262696")]
        [InlineData("cos(x^2 + y^2) = y^2", "21/10")]
        [InlineData("(y x + 1)^2 - 3 (y x + 1) = -3", "37/100")]
        [InlineData("sin(x^3 - x) = pi / 4", "0", "1.30155520251867462823776522493861")]
        [InlineData("cos(x^4 - 5 x^2) = 1", "0", "0", "sqrt(5)", "-sqrt(5)")]
        // ln(w) / i + 2 pi n is real where |w| = 1, here where |y^2 - 1| <= sqrt(2), and Cardano's roots of
        // x^3 - x = v where v is real; L / (1 - L) where L is.
        [InlineData("sin(x) + cos(x) = y^2 - 1", "21/10")]
        [InlineData("sin(x) + cos(x) = y^2 - 1", "1/2", "arcsin(-3 / (4 sqrt(2))) - pi / 4", "3 pi / 4 - arcsin(-3 / (4 sqrt(2)))")]
        [InlineData("2 sin(x) + cos(x) = y", "3")]
        [InlineData("2 sin(x) + cos(x) = y", "1", "0")]
        [InlineData("cos(x^3 - x) = -3", "0")]
        [InlineData("sin(x^3 - x) = 1 / y", "1/2")]
        [InlineData("sin(x^3 - x) = 1 / y", "2", "1.19867241959248822099794277538459")]
        [InlineData("cosh(x / (x + 1)) = y + 1", "-13/10")]
        [InlineData("cosh(x / (x + 1)) = y + 1", "1", "ln(2 + sqrt(3)) / (1 - ln(2 + sqrt(3)))", "-ln(2 + sqrt(3)) / (1 + ln(2 + sqrt(3)))")]
        // Through a subtree real at every real x, the replacement's root is real at a real root: x y, x^2 and
        // x / (x + 1) are ln(w) / i + 2 pi n, real only where |w| = 1. And 1 / L - 1 is real where L is.
        [InlineData("sin(x y) + cos(x y) = 2 y", "21/10")]
        [InlineData("sin(x y) + cos(x y) = 2 y", "1/2", "0", "pi")]
        [InlineData("sin(x^2) + cos(x^2) = y^2", "2")]
        [InlineData("sin(x^2) + cos(x^2) = y^2", "1", "0", "sqrt(pi / 2)", "-sqrt(pi / 2)")]
        [InlineData("sin(x / (x + 1)) + cos(x / (x + 1)) = 3 y", "1")]
        [InlineData("sin(x^3 - x) + cos(x^3 - x) = 1 / y", "37/100")]
        [InlineData("e^(1 / (x + 1)) = 1 / y", "-13/10")]
        [InlineData("e^(1 / (x + 1)) = 1 / y", "1/2", "1 / ln(2) - 1")]
        [InlineData("e^(1 / (x + 1)) = 3 y - 1", "-1")]
        [InlineData("cosh(1 / (x + 1)) = y", "1/2")]
        [InlineData("cosh(1 / (x + 1)) = y", "2", "1 / ln(2 + sqrt(3)) - 1", "-1 / ln(2 + sqrt(3)) - 1")]
        // y^x is (e^x)^ln(y), and v^(1 / ln(y)) is a preimage of v only where it is positive and its power is v:
        // ln((-2)^(1 / ln(y))) is not real at y = 37/100, and is ln(4), no root, at y = e^(1/2).
        // https://github.com/asc-community/AngouriMath/issues/3008
        [InlineData("y^x + y^(2 x) = 2", "37/100", "0")]
        [InlineData("y^x + y^(2 x) = 2", "e^(1/2)", "0")]
        [InlineData("y^x + y^(2 x) = 2", "-2", "0", "1")]
        // arccos(sqrt(v)) is real where sqrt(v) is real and in [-1, 1]: cos(x^3 - x)^2 = y^2 + 2 has no real root,
        // and Cardano's roots through it were answered at every y. Through ln(w) / i, real where |w| = 1, the
        // real cube root of a negative shift is a real root.
        [InlineData("cos(x^3 - x)^2 = y^2 + 2", "37/100")]
        [InlineData("cos(x^3 - x)^2 = y^2 - 1", "37")]
        [InlineData("cos(x^3 - x)^2 = y^2 - 1", "6/5", "1.287200560549224166311309851322044354016603")]
        [InlineData("cos(x^3 - x) = sqrt(y^2 + 2)", "-13/10")]
        [InlineData("sin(x^3 - x) + cos(x^3 - x) = y^2 - 1", "37/100", "1.88794676271285415570202470223848817998769")]
        // The roots of x + sqrt(x) = ln(w) / i + 2 pi n, read through a number off the real line, are provided where their
        // imaginary part is 0: they solve it where they are not real as well.
        [InlineData("sin(x + sqrt(x)) + cos(x + sqrt(x)) = y + 1", "21/10")]
        [InlineData("sin(x + sqrt(x)) + cos(x + sqrt(x)) = y + 1", "0", "0", "(pi + 1 - sqrt(2 pi + 1)) / 2")]
        [InlineData("sin(x + sqrt(x)) + cos(x + sqrt(x)) = -3", "0")]
        [InlineData("sin(x + sqrt(x)) + cos(x + sqrt(x)) = 1/2", "0", "0.9965525696326208968434226521679943977959", "3.887483928082682803755532498258438432575")]
        // -ln(sqrt(-i)) / i is pi / 4, a real number, |sqrt(-i)| being 1 exactly.
        [InlineData("sin(x^4 - 5x^2) + cos(x^4 - 5x^2) = 0", "0", "sqrt((5 + sqrt(25 - pi)) / 2)", "-sqrt((5 + sqrt(25 - pi)) / 2)")]
        [InlineData("sin(x^3 - x) + cos(x^3 - x) = 1/2", "0", "-1.167552718997989711305955130085636743365807", "1.520508865890035115123342965864172120600382")]
        // sin(i y) is i sinh(y), real only at y = 0.
        [InlineData("arcsin(x^3 - 3x + 1) = i y", "1/2")]
        [InlineData("arcsin(x^3 - 3x + 1) = i y", "0", "2 cos(2 pi / 9)", "2 cos(4 pi / 9)", "2 cos(8 pi / 9)")]
        public void Issue3010_AFamilyOverTheRealsIsItsRealMembers(string equation, string y, params string[] roots)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            foreach (var solved in new Entity[] { MathS.SolveEquation(equation.ToEntity(), "x"), equation.ToEntity().Solve("x") })
            {
                var members = RealMembers(solved, equation, y);
                foreach (var root in roots)
                {
                    var expected = (Number.Real)root.ToEntity().EvalNumerical();
                    Assert.True(members.Any(member => ((Number.Real)(member - expected).EvalNumerical()).Abs().EDecimal.ToDouble() < 1e-9),
                        $"{root} is missing from {solved.Stringize()} at y = {y}");
                }
            }
        }

        /// <summary>
        /// A member whose every value is real is answered as it was: <c>sin(x) = 1/2</c> and the square roots of
        /// <c>sin(x^2) = 1/2</c>, which are real from <c>n = 0</c> on.
        /// </summary>
        [Theory]
        [InlineData("sin(x) = 1/2", "union({ pi / 6 + 2 * pi * n, 5/6 * pi + 2 * pi * n }, n in ZZ)")]
        [InlineData("sin(x^2) = 1/2", "union({ sqrt(pi / 6 + 2 * pi * n), -sqrt(pi / 6 + 2 * pi * n), sqrt(5/6 * pi + 2 * pi * n), -sqrt(5/6 * pi + 2 * pi * n) }, n in ZZ /\\ [0; +oo))")]
        [InlineData("tan(x) = y", "union({ arctan(y) + pi * n }, n in ZZ)")]
        public void Issue3010_AFamilyRealThroughoutIsKept(string equation, string expected)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal(expected.ToEntity(), MathS.SolveEquation(equation.ToEntity(), "x"));
        }
    }
}
