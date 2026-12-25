//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// Power rules that hold for the principal power, applied where the two sides read the base
    /// differently. A negative real base takes the real root under an exact exponent of odd
    /// denominator below 10 -- <c>(-8)^(1/3)</c> is -2 -- so <c>e^(1/3 ln(x))</c>, which is
    /// principal, is not <c>x^(1/3)</c> at x = -8, and <c>x^(1/3) * x^(1/2)</c> is not
    /// <c>x^(5/6)</c> at x = -1. And <c>(b^u)^a = b^(a u)</c> needs more than a positive b: it
    /// needs <c>Im(u ln b)</c> inside <c>(-pi, pi]</c>, which a complex u, or a real x times i,
    /// leaves. https://github.com/asc-community/AngouriMath/issues/2735
    /// https://github.com/asc-community/AngouriMath/issues/2736
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class PowerRulesKeepTheValueOffThePrincipalReadingTest
    {
        private static Entity.Number.Complex At(Entity expression, string point)
        {
            var value = expression.Substitute("x", point.ToEntity()).Evaled;
            return Assert.IsAssignableFrom<Entity.Number.Complex>(value);
        }

        private static void AssertSameValue(string expression, Entity rewritten, string point)
        {
            var before = At(expression.ToEntity(), point);
            var after = At(rewritten, point);
            var re = before.RealPart.EDecimal.ToDouble() - after.RealPart.EDecimal.ToDouble();
            var im = before.ImaginaryPart.EDecimal.ToDouble() - after.ImaginaryPart.EDecimal.ToDouble();
            Assert.True(System.Math.Abs(re) + System.Math.Abs(im) < 1e-9,
                $"{expression} became {rewritten}: {before} against {after} at x = {point}");
        }

        // The rows of #2735 and #2736, each at the point the issue measured it at.
        [Theory]
        [InlineData("exp((1/3) * ln(x))", "-8")]
        [InlineData("exp((2/3) * ln(1 - x))", "17/10")]
        [InlineData("exp((-1/3) * ln(1 / x))", "-23/10")]
        [InlineData("exp(ln(x) / 3)", "-8")]
        [InlineData("2 ^ (1/3 * log(2, x))", "-8")]
        [InlineData("x^(1/2) / x^(1/3)", "-1")]
        [InlineData("x^(1/3) * x^(1/2)", "-1")]
        [InlineData("x^(1/6) * x^(1/6)", "-1")]
        [InlineData("(x^(1/6))^2", "-1")]
        [InlineData("ln(x)^(1/2) * ln(x)^(5/3)", "35/100")]
        [InlineData("(1/x)^(1/3) * x^(1/5)", "-1")]
        [InlineData("(1/x)^(1/11) * x", "-1")]
        [InlineData("exp(i * x)^(5/3)", "42/10")]
        [InlineData("sqrt(exp(x))", "4i")]
        [InlineData("(2^x)^(1/2)", "10i")]
        [InlineData("sqrt(exp(x)^4)", "4/10 - 9/10 * i")]
        [InlineData("(exp(x)^6)^(1/3)", "3/10 + 7/10 * i")]
        public void SimplifyKeepsTheValue(string expression, string point)
            => AssertSameValue(expression, expression.ToEntity().Simplify(), point);

        [Theory]
        [InlineData("exp(i * x)^(5/3) - x", "42/10")]
        [InlineData("sqrt(exp(x)^4) - x", "4/10 - 9/10 * i")]
        [InlineData("x^(1/3) * x^(1/2) - x", "-1")]
        [InlineData("exp((1/3) * ln(x)) - x", "-8")]
        public void ExpandKeepsTheValue(string expression, string point)
            => AssertSameValue(expression, expression.ToEntity().Expand(), point);

        // A long division in a fractional power adds and subtracts exponents too.
        [Theory]
        [InlineData("sqrt(x) / x^(1/3)", "-2")]
        [InlineData("(x^(3/5) + 2 * x^(3/10) + 1) / (x^(3/10) + 1)", "-2")]
        // Two powers in one term, https://github.com/asc-community/AngouriMath/issues/3155
        [InlineData("x^(1/6) * x^(1/3) / sqrt(x)", "-2")]
        [InlineData("x^(1/3) * sqrt(x) / x^(5/6)", "-2")]
        [InlineData("(x^(1/3) * sqrt(x) + 1) / x^(5/6)", "-2")]
        [InlineData("sqrt(x) / x^(1/3) / x^(1/6)", "-2")]
        public void ALongDivisionKeepsTheValue(string expression, string point)
            => AssertSameValue(expression, expression.ToEntity().Simplify(), point);

        // Where the two sides do read the base alike, the rewrite is still made.
        [Theory]
        [InlineData("exp((1/2) * ln(x))", "sqrt(x)")]
        [InlineData("exp(2 * ln(x))", "x ^ 2")]
        [InlineData("x^(1/3) * x^(2/3)", "x")]
        [InlineData("x^(1/2) * x^(1/2)", "x")]
        [InlineData("x^(1/3) * x", "x ^ (4/3)")]
        [InlineData("(x^(1/2))^2", "x")]
        [InlineData("(2^(1/2))^(1/3)", "2 ^ (1/6)")]
        [InlineData("exp((1/3) * ln(2))", "2 ^ (1/3)")]
        public void WhereItHoldsTheRewriteIsMade(string expression, string expected)
            => Assert.Equal(expected.ToEntity().Simplify(), expression.ToEntity().Simplify());

        private static void AssertSameValueAt(string expression, Entity rewritten, string x, string a, string b)
        {
            Entity.Number.Complex At(Entity e) => Assert.IsAssignableFrom<Entity.Number.Complex>(
                e.Substitute("x", x.ToEntity()).Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity()).Evaled);
            var before = At(expression.ToEntity());
            var after = At(rewritten);
            var re = before.RealPart.EDecimal.ToDouble() - after.RealPart.EDecimal.ToDouble();
            var im = before.ImaginaryPart.EDecimal.ToDouble() - after.ImaginaryPart.EDecimal.ToDouble();
            Assert.True(System.Math.Abs(re) + System.Math.Abs(im) < 1e-9,
                $"{expression} became {rewritten}: {before} against {after} at x = {x}, a = {a}, b = {b}");
        }

        // A symbolic exponent can take any value, a fraction of odd denominator below 10 among them, so it
        // reads a negative base either way: at x = -1, a = 1/2, b = -1/6, x^a * x^b is 1/2 + 0.866i and
        // x^(a + b) = (-1)^(1/3) is -1. https://github.com/asc-community/AngouriMath/issues/2895
        [Theory]
        [InlineData("x^a * x^b", "-1", "1/2", "-1/6")]
        [InlineData("x^a / x^b", "-1", "1/2", "1/6")]
        [InlineData("x^a * x^(1/2)", "-1", "-1/6", "0")]
        [InlineData("x^a * x^a", "-1", "1/6", "0")]
        [InlineData("(x^a)^3", "-1", "1/15", "0")]
        [InlineData("((-8)^a)^2", "0", "1/6", "0")]
        [InlineData("(x^3)^(2 * x) * (x^3)^(-x)", "-1/6", "0", "0")]
        public void Issue2895_SimplifyKeepsTheValueOfSymbolicExponents(string expression, string x, string a, string b)
            => AssertSameValueAt(expression, expression.ToEntity().Simplify(), x, a, b);

        [Theory]
        [InlineData("(x^b)^2 + 1", "-8", "0", "1/6")]
        [InlineData("((-8)^x)^2 + 1", "1/6", "0", "0")]
        [InlineData("x^a * x^b - x", "-1", "1/2", "-1/6")]
        public void Issue2895_ExpandKeepsTheValueOfSymbolicExponents(string expression, string x, string a, string b)
            => AssertSameValueAt(expression, expression.ToEntity().Expand(), x, a, b);

        // Where no value of the exponents can read the base two ways, the powers still combine: over a base
        // that is never a negative real, beside a whole exponent, and where the exponents differ by a whole
        // number, which keeps the denominator.
        [Theory]
        [InlineData("e^a * e^b", "e ^ (a + b)")]
        [InlineData("2^a * 2^b", "2 ^ (a + b)")]
        [InlineData("2^a / 2^b", "2 ^ (a - b)")]
        [InlineData("abs(x)^a * abs(x)^b", "abs(x) ^ (a + b)")]
        [InlineData("x^a * x^2", "x ^ (a + 2)")]
        [InlineData("x^(a + 1) / x^a", "x")]
        [InlineData("x^(2 * a + 1) * x^(1 - 2 * a)", "x ^ 2")]
        public void Issue2895_WhereNoValueReadsTheBaseTwoWaysThePowersCombine(string expression, string expected)
            => Assert.Equal(expected.ToEntity().Simplify(), expression.ToEntity().Simplify());

        // e^(a ln(x)) is the principal power, and x^a under a symbolic a can be the real root: at x = -8,
        // a = 1/3, the first is 1 + 1.732i and the second -2. So is c^(a log(c, x)) for a positive c, and a
        // power of a base that can be a negative real is not the principal one either.
        // https://github.com/asc-community/AngouriMath/issues/2895
        [Theory]
        [InlineData("e^(a * ln(x))", "-8", "1/3", "0")]
        [InlineData("e^(ln(x) * a)", "-8", "1/3", "0")]
        [InlineData("e^(ln(x) / a)", "-8", "3", "0")]
        [InlineData("e^(a * ln(x + 1))", "-9", "1/3", "0")]
        [InlineData("e^((a * ln(x)) * b)", "-8", "1/3", "1")]
        [InlineData("2^(a * log(2, x))", "-8", "1/3", "0")]
        [InlineData("pi^(a * log(pi, x))", "-8", "1/3", "0")]
        [InlineData("e^(a * ln(x)) * e^(b * ln(x))", "-8", "1/3", "1/3")]
        [InlineData("e^(a * ln(x)) - x^a", "-8", "1/3", "0")]
        [InlineData("e^(x * ln(x))", "-1/3", "0", "0")]
        public void Issue2895_AnExponentialOfAMultipleOfALogarithmKeepsItsValue(string expression, string x, string a, string b)
        {
            AssertSameValueAt(expression, expression.ToEntity().Simplify(), x, a, b);
            AssertSameValueAt(expression, expression.ToEntity().Expand().Simplify(), x, a, b);
        }

        // Where neither power can be the real root, the exponential is still the power.
        [Theory]
        [InlineData("e^(a * ln(2))", "2 ^ a")]
        [InlineData("e^(a * ln(abs(x)))", "abs(x) ^ a")]
        [InlineData("e^(a * ln(sqrt(x)))", "sqrt(x) ^ a")]
        [InlineData("2^(a * log(2, 3))", "3 ^ a")]
        [InlineData("e^(2 * ln(x))", "x ^ 2")]
        [InlineData("x^(2 / ln(x))", "e ^ 2")]
        public void Issue2895_WhereNeitherPowerIsARealRootTheExponentialIsThePower(string expression, string expected)
            => Assert.Equal(expected.ToEntity().Simplify(), expression.ToEntity().Simplify());

        // With a base that can be a negative real on both sides, c^(k log(c, x)) is x^k for no k but a
        // whole one: at c = -8 and k log(c, x) = 1/3, the left is -2 and x^k is principal.
        [Theory]
        [InlineData("(-2)^(3 * log(-2, x))")]
        [InlineData("a^(2 * log(a, x))")]
        [InlineData("a^(k * log(a, x))")]
        public void Issue2895_ABaseThatCanBeANegativeRealIsNotFolded(string expression)
            => Assert.Equal(expression.ToEntity().Simplify(), expression.ToEntity().InnerSimplified);

        // And x^(2/3) / x^(1/3) is a real root over a real root, as the answer is.
        [Fact]
        public void TwoRealRootsCombine()
        {
            var simplified = "(x^(2/3) - 1) / (x^(1/3) - 1)".ToEntity().Simplify();
            AssertSameValue("(x^(2/3) - 1) / (x^(1/3) - 1)", simplified, "-8");
            Assert.DoesNotContain(simplified.Nodes, node => node is Entity.Divf);
        }
    }
}
