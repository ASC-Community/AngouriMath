//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// Evaluation rounds a value within 1e-50 of a small rational onto it, and <c>Simplify</c> took that rational for the
    /// value of a constant that is only near it: <c>1 - e^(-200)</c> was 1, <c>sin(1/10^99)</c> 0, and <c>tan(e^1000)</c>,
    /// whose argument the working digits cannot place within its period, <c>NaN</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2775
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class NearIntegerConstantsStayWrittenTest
    {
        /// <summary>
        /// The answer is not a number, and in a thousand digits it is on the side of <paramref name="near"/> the constant
        /// is: the values are 1e-50 to 1e-348 from it.
        /// </summary>
        [Theory]
        [InlineData("1 - e^(-200)", "1", -1)]
        [InlineData("1 + e^(-150)", "1", 1)]
        [InlineData("sinh(60)/cosh(60)", "1", -1)]
        [InlineData("sinh(400)/cosh(400)", "1", -1)]
        [InlineData("(e^200 - 1)/e^200", "1", -1)]
        [InlineData("sqrt(10^120 + 1) / 10^60", "1", 1)]
        [InlineData("sqrt(10^120 - 1) / 10^60", "1", -1)]
        [InlineData("1/3 + e^(-200)", "1/3", 1)]
        [InlineData("(1 + e^(-200)) - 1", "0", 1)]
        [InlineData("cos(1/10^60)", "1", -1)]
        [InlineData("ln(1 + e^(-200))", "0", 1)]
        [InlineData("sin(1/10^99)", "0", 1)]
        [InlineData("tan(1/10^150)", "0", 1)]
        [InlineData("arctan(1/10^150)", "0", 1)]
        [InlineData("arcsin(1/10^150)", "0", 1)]
        [InlineData("arctan(e^(-276))", "0", 1)]
        [InlineData("sin(pi + 1/10^150)", "0", -1)]
        [InlineData("sin(e^(-1000))", "0", 1)]
        [InlineData("sin(pi/6 + 1/10^90)", "1/2", 1)]
        [InlineData("tan(pi/4 + 1/10^90)", "1", 1)]
        [InlineData("(-e^(-1000)) mod 1", "1", -1)]
        [InlineData("(7/2 - e^(-200)) mod 1", "1/2", -1)]
        [InlineData("(1 + e^(-200)) mod 1", "0", 1)]
        [InlineData("(5 - e^(-200)) mod 2", "1", -1)]
        public void TheConstantIsNotTheRationalNearIt(string expression, string near, int side)
        {
            var simplified = expression.ToEntity().Simplify();
            Assert.False(simplified is Number, $"{expression} simplified to the number {simplified}");
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecision(1000));
            var difference = (simplified - near.ToEntity()).EvalNumerical();
            Assert.True(difference is Number.Real real && real.EDecimal.Sign == side, $"{expression} - {near} is {difference}");
        }

        /// <summary>
        /// A value nearer the rational than an enclosure to two thousand digits tells is not taken as the rational either:
        /// the values are 1e-800 to 2e-2606 from it, and a root of a rational is told from the rational by its denominator's digits. https://github.com/asc-community/AngouriMath/issues/3044
        /// </summary>
        [Theory]
        [InlineData("cosh(1/10^1000)", "1", 1)]
        [InlineData("sqrt(1 + 10^(-2001))", "1", 1)]
        [InlineData("cos(sqrt(2)/10^1000)", "1", -1)]
        [InlineData("e^(1/10^2500)", "1", 1)]
        [InlineData("tanh(3000)", "1", -1)]
        [InlineData("sqrt(1 + 10^(-800))", "1", 1)]
        [InlineData("sqrt(4 + 10^(-800))", "2", 1)]
        [InlineData("(1 - 10^(-800))^(1/3)", "1", -1)]
        public void AConstantNearerTheRationalThanAnEnclosureTellsIsNotTheRational(string expression, string near, int side)
        {
            var simplified = expression.ToEntity().Simplify();
            Assert.False(simplified is Number, $"{expression} simplified to the number {simplified}");
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecision(7000));
            var difference = (simplified - near.ToEntity()).EvalNumerical();
            Assert.True(difference is Number.Real real && real.EDecimal.Sign == side, $"{expression} - {near} is {difference}");
        }

        /// <summary>
        /// A value whose parts cancel more than once is not taken as the rational an enclosure the cancellations widened
        /// holds: the values are 1.7e-601 to 3.3e-1201 from it. https://github.com/asc-community/AngouriMath/issues/3051
        /// </summary>
        [Theory]
        [InlineData("sinh(1/10^300) * 10^300", "1", 1)]
        [InlineData("sinh(1/10^600) * 10^600", "1", 1)]
        [InlineData("sin(sqrt(2)/10^600) * 10^600 / sqrt(2)", "1", -1)]
        [InlineData("(1 - cos(1/10^300)) * 2 * 10^600", "1", -1)]
        public void AValueCancelledTwiceIsNotTheRational(string expression, string near, int side)
        {
            var simplified = expression.ToEntity().Simplify();
            Assert.False(simplified is Number, $"{expression} simplified to the number {simplified}");
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecision(4000));
            var difference = (simplified - near.ToEntity()).EvalNumerical();
            Assert.True(difference is Number.Real real && real.EDecimal.Sign == side, $"{expression} - {near} is {difference}");
        }

        /// <summary>
        /// A function flat at a point, of an argument that evaluates to that point and is not it, is not taken as its value
        /// there: <c>sinh(1/10^300) 10^300 - 1</c> evaluates to 0 and is 1.7e-601, and the values are 3.2e-805 to
        /// 1.4e-2002 from the rational. https://github.com/asc-community/AngouriMath/issues/3051
        /// </summary>
        [Theory]
        [InlineData("cos(sinh(1/10^300) * 10^300 - 1)", "1", -1, 2500)]
        [InlineData("cos(sinh(1/10^500) * 10^500 - 1)", "1", -1, 4500)]
        [InlineData("cosh(sinh(1/10^300) * 10^300 - 1)", "1", 1, 2500)]
        [InlineData("e^(sinh(1/10^300) * 10^300 - 1) - (sinh(1/10^300) * 10^300 - 1)", "1", 1, 2500)]
        [InlineData("sin(pi/2 + sinh(1/10^300) * 10^300 - 1)", "1", -1, 2500)]
        [InlineData("cos(sinh(1/10^100) * 10^100 - 1) - 1 + (sinh(1/10^100) * 10^100 - 1)^2 / 2", "0", 1, 2500)]
        public void AFlatFunctionOfAnArgumentRoundedOntoItsPointIsNotItsValue(string expression, string near, int side, int digits)
        {
            var simplified = expression.ToEntity().Simplify();
            Assert.False(simplified is Number, $"{expression} simplified to the number {simplified}");
            // Digits enough for the difference not to be rounded onto 0 in turn.
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecision(digits));
            var difference = (simplified - near.ToEntity()).EvalNumerical();
            Assert.True(difference is Number.Real real && real.EDecimal.Sign == side, $"{expression} - {near} is {difference}");
        }

        /// <summary>Identities whose parts are as far apart in size still simplify to their rational.</summary>
        [Theory]
        [InlineData("cosh(1/10^300)^2 - sinh(1/10^300)^2", "1")]
        [InlineData("sin(sqrt(2)/10^600)^2 + cos(sqrt(2)/10^600)^2", "1")]
        [InlineData("(1 + pi/10^300) * (1 - pi/10^300) + pi^2/10^600", "1")]
        public void AnIdentityOfPartsFarApartInSizeIsStillItsRational(string expression, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified, expression.ToEntity().Simplify());

        /// <summary>
        /// A trigonometric function of an argument the working digits cannot place within its period has a value all the
        /// same, and is left written rather than <c>NaN</c>.
        /// </summary>
        [Theory]
        [InlineData("tan(e^1000)")]
        [InlineData("cot(e^1000)")]
        [InlineData("sec(e^1000)")]
        [InlineData("csc(e^1000)")]
        [InlineData("1/cos(e^1000) + x")]
        public void ALargeArgumentIsNotNaN(string expression)
            => Assert.False(expression.ToEntity().Simplify().IsNaN, $"{expression} simplified to NaN");

        /// <summary>
        /// The identity holds where the sine is not 0, which an enclosure in more digits shows, rather than its provision
        /// being taken for false.
        /// </summary>
        [Fact]
        public void AnIdentityAtALargeArgumentHolds()
            => Assert.Equal(Number.Integer.One, "csc(e^1000)^2 - cot(e^1000)^2".ToEntity().Simplify());

        /// <summary>Constants that are the rational, written irrationally, still simplify to it.</summary>
        [Theory]
        [InlineData("sqrt(10^120) / 10^60", "1")]
        [InlineData("cosh(1)^2 - sinh(1)^2", "1")]
        [InlineData("cosh(200)^2 - sinh(200)^2", "1")]
        [InlineData("e^(ln(3))", "3")]
        [InlineData("sqrt(2)^2", "2")]
        [InlineData("(sqrt(3) + 1) * (sqrt(3) - 1)", "2")]
        [InlineData("sqrt(8) - 2 * sqrt(2)", "0")]
        [InlineData("sin(pi)", "0")]
        [InlineData("sin(pi/6)", "1/2")]
        [InlineData("arcsin(1/2)", "pi/6")]
        [InlineData("arctan(sqrt(3))", "pi/3")]
        [InlineData("tan(pi/12)", "2 - sqrt(3)")]
        public void ARationalWrittenIrrationallyIsStillIt(string expression, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified, expression.ToEntity().Simplify());

        /// <summary>
        /// Members that evaluate to one rational only by rounding are kept apart, and apart from the rational: the four
        /// roots <c>+-sqrt(1 +- 10^-60)</c> of <c>(x^2 - 1)^2 = 10^-120</c> were two members, and 1 one of them.
        /// </summary>
        [Theory]
        [InlineData("(x^2 - 1)^2 - 10^(-120)", 4)]
        [InlineData("x^2 - 1 - 2 * 10^(-70)", 2)]
        public void MembersRoundedOntoOneRationalStayApart(string expression, int count)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>((expression + " = 0").ToEntity().Solve("x"));
            Assert.Equal(count, roots.Count);
            using (var _ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecision(1000)))
                foreach (var root in roots)
                {
                    var residual = Assert.IsAssignableFrom<Number.Complex>(expression.ToEntity().Substitute("x", root).EvalNumerical());
                    Assert.True(residual.Abs().EDecimal.CompareTo(EDecimal.FromString("1E-300")) < 0, $"{root}: {residual}");
                }
            Assert.False(roots.TryContains(1, out var contains) && contains);
            Assert.Equal(3, "{ sqrt(1 + 10^(-60)), sqrt(1 - 10^(-60)), 1 }".ToEntity().Simplify() is Entity.Set.FiniteSet set ? set.Count : 0);
        }

        /// <summary>A floor, a ceiling and a rounding at the integer or the half the argument is near are decided by its value.</summary>
        [Theory]
        [InlineData("floor(1 - e^(-200))", 0)]
        [InlineData("floor(cos(1/10^60))", 0)]
        [InlineData("ceil(1 + e^(-200))", 2)]
        [InlineData("ceil(sqrt(10^120 + 1) / 10^60)", 2)]
        [InlineData("round(1/2 + e^(-200))", 1)]
        [InlineData("round(1/2 - e^(-200))", 0)]
        [InlineData("floor(sqrt(2))", 1)]
        [InlineData("ceil(pi)", 4)]
        public void AnIntegerPartAtItsBoundaryIsDecidedByTheValue(string expression, int expected)
            => Assert.Equal(Number.Integer.Create(expected), expression.ToEntity().Simplify());

        /// <summary>An equality or an order of such a constant and the rational is decided by their values.</summary>
        [Theory]
        [InlineData("1 - e^(-200) = 1", false)]
        [InlineData("1 - e^(-200) < 1", true)]
        [InlineData("1 + e^(-200) <= 1", false)]
        [InlineData("cos(1/10^30) < 1", true)]
        [InlineData("cos(1/10^30) >= 1", false)]
        [InlineData("cosh(3)^2 - sinh(3)^2 = 1", true)]
        public void AComparisonIsDecidedByTheValues(string expression, bool expected)
            => Assert.Equal((Entity)expected, expression.ToEntity().Simplify());
    }
}
