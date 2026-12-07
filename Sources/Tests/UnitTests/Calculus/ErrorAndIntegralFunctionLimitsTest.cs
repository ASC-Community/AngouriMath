//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// The error functions and the exponential and trigonometric integrals had no limit at all: <c>erf(x)</c> at +oo,
    /// which is 1, was left unevaluated, and so was <c>erf(x)</c> at 1. Their limits at the infinities are now their
    /// values there, and a finite limit of the argument is put in where the function is continuous: anywhere for the
    /// entire ones, only at a positive real point for Ci, Chi, Ei and li, which are singular at 0 and cut below it, and
    /// li singular at 1 too. The same on 2.6.0. Found by limitcheck at <c>DEPTH=3</c>, <c>SEED=53</c>; no issue was
    /// filed.
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ErrorAndIntegralFunctionLimitsTest
    {
        [Theory]
        [InlineData("erf(x)", "+oo", "1")]
        [InlineData("erf(x)", "-oo", "-1")]
        [InlineData("erfc(x)", "+oo", "0")]
        [InlineData("erfc(x)", "-oo", "2")]
        [InlineData("erfi(x)", "+oo", "+oo")]
        [InlineData("Si(x)", "+oo", "pi/2")]
        [InlineData("Si(x)", "-oo", "-pi/2")]
        [InlineData("Ci(x)", "+oo", "0")]
        [InlineData("Shi(x)", "-oo", "-oo")]
        [InlineData("Chi(x)", "+oo", "+oo")]
        [InlineData("Ei(x)", "+oo", "+oo")]
        [InlineData("Ei(x)", "-oo", "0")]
        [InlineData("li(x)", "+oo", "+oo")]
        [InlineData("erf(x)", "1", "erf(1)")]
        [InlineData("Ci(x)", "2", "Ci(2)")]
        [InlineData("erf(x)/x + 1", "0", "2/sqrt(pi) + 1")]
        public void HasItsLimit(string input, string destination, string expected)
            => Assert.Equal(MathS.FromString(expected).Simplify(), MathS.FromString(input).Limit("x", destination).Simplify());

        [Fact]
        public void IsOneSidedWhereItsArgumentDiverges()
        {
            Assert.Equal(MathS.FromString("1"), MathS.FromString("erf(1/x)").Limit("x", 0, ApproachFrom.Right));
            Assert.Equal(MathS.FromString("-pi/2").Simplify(), MathS.FromString("Si(1/x)").Limit("x", 0, ApproachFrom.Left).Simplify());
            Assert.Equal(MathS.NaN, MathS.FromString("erf(1/x)").Limit("x", 0));
        }

        // Nothing is claimed on Ci's cut.
        [Theory]
        [InlineData("Ci(x)", "-2")]
        [InlineData("Ci(x)", "-oo")]
        public void IsNotAnsweredOnACut(string input, string destination)
            => Assert.IsType<Entity.Limitf>(MathS.FromString(input).Limit("x", destination));

        /// <summary>
        /// From below the cut Ci and Chi are <c>eulergamma + ln(x)</c> with the principal logarithm, <c>ln|x| + pi i</c>,
        /// plus what tends to 0: the infinity <c>ln(x)</c> tends to, and <c>eulergamma + pi i</c> beside <c>ln(-x)</c>, as
        /// mpmath's <c>chi(-1e-20) - log(1e-20)</c> is. https://github.com/asc-community/AngouriMath/issues/2716
        /// </summary>
        [Fact]
        public void IsAnsweredAtTheSingularityFromBelowTheCut()
        {
            Assert.Equal(Entity.Number.Real.NegativeInfinity, MathS.FromString("Ci(x)").Limit("x", 0, ApproachFrom.Left).Evaled);
            var belowTheCut = MathS.FromString("Chi(x) - ln(-x)").Limit("x", 0, ApproachFrom.Left);
            Assert.True((belowTheCut - MathS.FromString("eulergamma + i pi")).EvalNumerical().Abs() < 1e-12, $"{belowTheCut}");
        }

        private static ApproachFrom Side(string side)
            => side switch { "left" => ApproachFrom.Left, "right" => ApproachFrom.Right, _ => ApproachFrom.BothSides };

        /// <summary>
        /// Ei, Ci and Chi are <c>eulergamma + ln|u|</c>, or <c>ln u</c> for Ci and Chi, plus what tends to 0 as <c>u</c>
        /// does, and li(u) is Ei(ln u): each is <c>-oo</c> at its singularity along the real line, and a sum holding one
        /// with a bounded coefficient has the limit of the same sum with the logarithm in its place. Each was left
        /// unevaluated, and the antiderivative of <c>ln(x) erf(x)</c> at 0, <c>ln(x)</c> against <c>Ei(-x^2)</c>,
        /// spent the whole budget of limits a definite integral's bound is taken within before being left so. Each value
        /// was checked against mpmath at 1e-10 from the side approached.
        /// https://github.com/asc-community/AngouriMath/issues/2661
        /// </summary>
        [Theory]
        [InlineData("Ei(x)", "0", "both", "-oo")]
        [InlineData("Ei(-x^2)", "0", "both", "-oo")]
        [InlineData("Ei(-1/x^2)", "+oo", "both", "-oo")]
        [InlineData("Ci(x)", "0", "right", "-oo")]
        [InlineData("Chi(x)", "0", "right", "-oo")]
        [InlineData("li(x)", "1", "both", "-oo")]
        [InlineData("Ei(x) - ln(x)", "0", "right", "eulergamma")]
        [InlineData("Ei(x) - ln(-x)", "0", "left", "eulergamma")]
        [InlineData("Ci(x) - ln(x)", "0", "right", "eulergamma")]
        [InlineData("Chi(x) - ln(x)", "0", "right", "eulergamma")]
        [InlineData("Ei(-x^2)/2 - ln(x)", "0", "right", "eulergamma/2")]
        [InlineData("li(x) - ln(ln(x))", "1", "right", "eulergamma")]
        [InlineData("li(x) - ln(-ln(x))", "1", "left", "eulergamma")]
        [InlineData("Ei(2x) - Ei(x)", "0", "right", "ln(2)")]
        [InlineData("Ei(x)/ln(x)", "0", "right", "1")]
        [InlineData("Ei(x) + 1/x", "0", "right", "+oo")]
        [InlineData("x Ei(x)", "0", "both", "0")]
        public void HasItsLimitAtItsLogarithmicSingularity(string input, string destination, string side, string expected)
        {
            var limit = MathS.FromString(input).Limit("x", MathS.FromString(destination), Side(side));
            Assert.Equal(MathS.FromString(expected).Simplify(), limit.Simplify());
        }
    }
}
