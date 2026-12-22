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
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// 0 times a part that may be infinite evaluates to 0 where the part has a symbol in it, as (+oo + a) * 0 does, and as
    /// a limit it is the form 0 * oo. Each answer here is compared by value at several values of the symbol.
    /// https://github.com/asc-community/AngouriMath/issues/3061,
    /// https://github.com/asc-community/AngouriMath/issues/3062,
    /// https://github.com/asc-community/AngouriMath/issues/3063
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ZeroTimesAnUndecidedPartLimitTest
    {
        private static readonly string[] Values = { "-5/2", "-7/10", "3/5", "19/10" };

        private static ApproachFrom SideOf(string side)
            => side switch { "+" => ApproachFrom.Right, "-" => ApproachFrom.Left, _ => ApproachFrom.BothSides };

        /// <param name="limit">The limit asked.</param>
        /// <param name="point">The destination.</param>
        /// <param name="side">The side, "" for both.</param>
        /// <param name="expected">The limit's value with a number put in for the symbol, one for each of <see cref="Values"/>.</param>
        private static void IsAtEachValue(string limit, string point, string side, params string[] expected)
        {
            var answer = limit.ToEntity().Limit("x", point.ToEntity(), SideOf(side));
            Assert.DoesNotContain(answer.Nodes, static node => node is Entity.Limitf);
            foreach (var (value, right) in Values.Zip(expected, static (value, right) => (value, right)))
            {
                var got = answer.Substitute("a", value).Evaled;
                var wanted = right.ToEntity().Substitute("a", value).Evaled;
                if (wanted is Complex { IsFinite: true } finite)
                    Assert.True(got is Complex { IsFinite: true } at && ((Complex)(at - finite).Evaled).Abs() < 1e-20,
                        $"{limit} at {point}{side}: {answer} is {got} at a = {value}, against {wanted}");
                else
                    Assert.Equal(wanted, got);
            }
        }

        private static void Is(string limit, string point, string side, string expected)
            => IsAtEachValue(limit, point, side, expected, expected, expected, expected);

        [Theory]
        [InlineData("(x + a) * (1/x)", "+oo", "", "1")]
        [InlineData("(a*x) * (1/x)", "+oo", "", "a")]
        [InlineData("(e^x + a) * e^(-x)", "+oo", "", "1")]
        [InlineData("(ln(x) + a) * (1/ln(x))", "0", "+", "1")]
        [InlineData("a*x*ln(1 + 1/x)", "+oo", "", "a")]
        [InlineData("(a/x^2) * (1 - cos(x))", "0", "+", "a/2")]
        [InlineData("(1 + 1/x)^(x + a)", "+oo", "", "e")]
        [InlineData("cos(x)^(a/x^2)", "0", "+", "e^(-a/2)")]
        public void Issue3061_ZeroTimesAnInfinityWithASymbol(string limit, string point, string side, string expected)
            => Is(limit, point, side, expected);

        /// <summary>The answer depends on the symbol, and is compared at each value of it.</summary>
        [Theory]
        [InlineData("x^a/x", "+oo", "", "0", "0", "0", "+oo")]
        [InlineData("e^(a*x) * e^(-x)", "+oo", "", "0", "0", "0", "+oo")]
        [InlineData("x^a/x", "0", "+", "+oo", "+oo", "+oo", "0")]
        [InlineData("x^a/x^2", "0", "+", "+oo", "+oo", "+oo", "+oo")]
        [InlineData("(1 + 1/x)^(a*x^2)", "+oo", "", "0", "0", "+oo", "+oo")]
        [InlineData("(1 + 1/x)^(x^a)", "+oo", "", "1", "1", "1", "+oo")]
        [InlineData("a*sinh(x)/x^2", "0", "+", "-oo", "-oo", "+oo", "+oo")]
        [InlineData("a*sinh(x)/ln(1 + x^2)", "0", "+", "-oo", "-oo", "+oo", "+oo")]
        [InlineData("(a*tan(x) + x)/x^3", "0", "+", "-oo", "+oo", "+oo", "+oo")]
        [InlineData("(1 + a*sin(x))^(1/x^2)", "0", "+", "0", "0", "+oo", "+oo")]
        public void Issue3061_TheAnswerDependsOnTheSymbol(string limit, string point, string side, string first, string second, string third, string fourth)
            => IsAtEachValue(limit, point, side, first, second, third, fourth);

        [Theory]
        [InlineData("(a*tan(x) + x)/x", "a + 1")]
        [InlineData("(a*tan(x) + 2*x)/x", "a + 2")]
        [InlineData("(a*sin(x) + x*e^x)/x", "a + 1")]
        [InlineData("(a*sin(x) + x*cos(x))/x", "a + 1")]
        [InlineData("(a*ln(1 + x) + x*cos(x))/x", "a + 1")]
        [InlineData("(a*sin(x)*cos(x) + x)/x", "a + 1")]
        [InlineData("(a*sin(x) + x*e^x)/sin(x)", "a + 1")]
        [InlineData("(a*sin(x) + x)/x", "a + 1")]
        [InlineData("a*tan(x)/x + 1", "a + 1")]
        public void Issue3062_ATermWithASymbolicCoefficientIsKept(string limit, string expected)
        {
            Is(limit, "0", "", expected);
            Is(limit, "0", "+", expected);
            Is(limit, "0", "-", expected);
        }

        [Fact]
        public void Issue3062_ASymbolicFactorIsTakenOut()
            => Is("a*(digamma(1 + x) - digamma(1))/x", "0", "-", "a*pi^2/6");

        [Theory]
        [InlineData("(1 + a*sin(x))^(1/x)", "e^a")]
        [InlineData("(1 + a*tan(x))^(1/x)", "e^a")]
        [InlineData("(1 + a*ln(1 + x))^(1/x)", "e^a")]
        [InlineData("(1 + a*(e^x - 1))^(1/x)", "e^a")]
        [InlineData("(1 + a*sin(x))^(2/x)", "e^(2*a)")]
        [InlineData("e^((1/x) * ln(1 + a*sin(x)))", "e^a")]
        [InlineData("(1 + a*x)^(1/x)", "e^a")]
        public void Issue3063_OnePlusAMultipleOfASineToTheReciprocal(string limit, string expected)
        {
            Is(limit, "0", "+", expected);
            Is(limit, "0", "-", expected);
            // From both sides it may be left undecided, and is not 1 nor NaN.
            var fromBothSides = limit.ToEntity().Limit("x", 0);
            if (!fromBothSides.Nodes.Any(static node => node is Entity.Limitf))
                Is(limit, "0", "", expected);
        }

        /// <summary>
        /// Where the part is a limit not taken or a function not evaluated at an infinity, the limit may be left undecided, and
        /// is not 0, nor 1 for the power, as each of these was.
        /// </summary>
        [Theory]
        [InlineData("lambertw(e^x) * (1/x)", "1")]
        [InlineData("lambertw(x) * (1/ln(x))", "1")]
        [InlineData("(x*lambertw(x)) * (1/x)", "+oo")]
        [InlineData("(x*zeta(x)) * (1/x)", "1")]
        [InlineData("(1 + 1/x)^(x*zeta(x))", "e")]
        [InlineData("binomial(2*x, x) * (1/x)", "+oo")]
        [InlineData("binomial(2*x, x) * 4^(-x) * sqrt(x)", "1/sqrt(pi)")]
        [InlineData("catalannumber(x) * 3^(-x)", "+oo")]
        public void Issue3061_AnUndecidedPartTimesZeroIsNotZero(string limit, string expected)
        {
            var answer = limit.ToEntity().Limit("x", "+oo");
            if (!answer.Nodes.Any(static node => node is Entity.Limitf))
                Is(limit, "+oo", "", expected);
        }

        [Theory]
        [InlineData("lambertw(x)", "+oo")]
        [InlineData("lambertw(x) / ln(x)", "1")]
        [InlineData("lambertw(x) / ln(x + 1)", "1")]
        [InlineData("lambertw(e^x) * (1/x)", "1")]
        [InlineData("a*lambertw(x) * (1/x^3)", "0")]
        [InlineData("lambertw(x) * 2^(-x)", "0")]
        public void Issue3061_TheProductLogarithmIsComparedByItsRate(string limit, string expected)
            => Is(limit, "+oo", "", expected);

        /// <summary>0 times a part that stays finite, or that grows more slowly than the other vanishes, is still 0.</summary>
        [Theory]
        [InlineData("(a + 1/x) * (1/x)")]
        [InlineData("sin(a*x) * (1/x)")]
        [InlineData("a*e^(-x)*x")]
        [InlineData("(x + a)^2 * e^(-x)")]
        [InlineData("ln(x + a) * (1/x)")]
        [InlineData("x^a * e^(-x)")]
        [InlineData("ln(x)^a / x")]
        [InlineData("x^a * 2^(-x)")]
        [InlineData("a^2*x^a * e^(-x)")]
        [InlineData("zeta(x) * (1/x)")]
        [InlineData("a*x^3 * (1/x!)")]
        [InlineData("e^(a*ln(ln(x))) * e^(-x)")]
        public void Issue3061_AProductThatVanishesIsStillZero(string limit)
            => Is(limit, "+oo", "", "0");
    }
}
