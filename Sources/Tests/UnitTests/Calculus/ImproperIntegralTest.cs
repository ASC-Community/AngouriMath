//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A definite integral's value at a bound is the antiderivative's value there, and where that
    /// is undefined, its limit from inside the range, which is what an improper integral is.
    /// <c>-(x + 1) e^(-x)</c> at <c>+oo</c> is <c>-oo * 0</c>, so the integral of <c>x e^(-x)</c>
    /// over <c>[0, +oo)</c> was <c>NaN</c>; <c>x ln(x) - x</c> at 0 is <c>0 * -oo</c>, so the
    /// integral of <c>ln(x)</c> over <c>[0, 1]</c> was too.
    /// https://github.com/asc-community/AngouriMath/issues/1507
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class ImproperIntegralTest
    {
        private static Entity Definite(string integrand, string from, string to)
            => MathS.Integral(integrand.ToEntity(), "x", from.ToEntity(), to.ToEntity()).Simplify();

        [Theory]
        [InlineData("x * e^(-x)", "0", "+oo", "1")]
        [InlineData("x^2 * e^(-x)", "0", "+oo", "2")]
        [InlineData("x^3 * e^(-x^2)", "0", "+oo", "1/2")]
        [InlineData("ln(x) / x^2", "1", "+oo", "1")]
        [InlineData("e^(-x) * sin(x)", "0", "+oo", "1/2")]
        [InlineData("x * e^x", "-oo", "0", "-1")]
        public void AnInfiniteBoundIsALimit(string integrand, string from, string to, string value)
            => Assert.Equal(value.ToEntity(), Definite(integrand, from, to));

        /// <summary>
        /// A finite bound is approached from the side the other bound is on, so the range may
        /// run either way.
        /// </summary>
        [Theory]
        [InlineData("ln(x)", "0", "1", "-1")]
        [InlineData("x * ln(x)", "0", "1", "-1/4")]
        [InlineData("ln(x)", "1", "0", "1")]
        [InlineData("x * e^(-x)", "+oo", "0", "-1")]
        // A bound written as a constant is placed by its value: the half-angle antiderivative's
        // tan(x/2) is undefined at pi.
        [InlineData("1/(2 + cos(x))", "0", "pi", "pi / sqrt(3)")]
        public void ABoundWhereTheAntiderivativeIsUndefinedIsALimit(string integrand, string from, string to, string value)
            => Assert.Equal(value.ToEntity().Simplify(), Definite(integrand, from, to));

        /// <summary>A divergent integral is <c>+oo</c> where the limit is.</summary>
        [Fact]
        public void ADivergentIntegralIsItsLimit() => Assert.Equal("+oo".ToEntity(), Definite("1/x^2", "0", "1"));

        /// <summary>
        /// And <c>NaN</c> where there is no limit: <c>-cos(x)</c> does not settle as <c>x</c> grows.
        /// </summary>
        [Fact]
        public void AnAntiderivativeWithoutALimitLeavesNaN() => Assert.Equal(MathS.NaN, Definite("sin(x)", "0", "+oo"));

        /// <summary>
        /// And as written where the limit is not decided: undefined would say the integral does not exist, and
        /// <c>ln(x) erf(x)</c> over <c>[0, 1]</c>, whose antiderivative is an infinity less an infinity at 0 that no rule
        /// settled, was <c>NaN</c> where it is -0.2613. The limit there is asked within a budget, and the simplification,
        /// which asks it again for each spelling of the integrand it tries, ran past two minutes without one.
        /// https://github.com/asc-community/AngouriMath/issues/2081
        /// </summary>
        /// <remarks>
        /// The rows were <c>ln(x) erf(x)</c> and <c>ln(x) Si(x)</c> until both were answered
        /// (<see cref="ALogarithmTimesAnAnalyticFunctionIsAnswered"/>, https://github.com/asc-community/AngouriMath/issues/2690),
        /// so the rows are now integrands whose antiderivative's limit at 0 is still not decided. That of
        /// <c>ln(x) arccos(x)</c> holds the logarithm of a quotient that is negative on the whole of <c>(0, 1)</c>, so is
        /// not real there, and was left as written before the change as well. <c>ln(x) Si(2x)</c> was a row too until
        /// Gruntz's algorithm had a series for the sine integral
        /// (<see cref="Issue2694_ALogarithmTimesAnExponentialOrSineIntegralIsAnswered"/>).
        /// </remarks>
        [Theory]
        [InlineData("ln(x) * arccos(x)")]
        public void ABoundWhoseLimitIsNotDecidedLeavesTheIntegralAsWritten(string integrand)
        {
            Entity? result = null;
            var task = System.Threading.Tasks.Task.Run(() => result = Definite(integrand, "0", "1"));
            // The budget bounds the work, in limits; this wall is a backstop against a hang that the budget no longer
            // bounds, not a measure of time. The erf integral took fourteen seconds alone, ten of them one limit spending
            // the whole budget, and a wall of sixty fired in the full suite on a loaded machine.
            Assert.True(task.Wait(System.TimeSpan.FromMinutes(5)), $"the integral of {integrand} from 0 to 1 was still being simplified");
            Assert.IsType<Entity.Integralf>(result);
            Assert.DoesNotContain(result!.Nodes, node => node == MathS.NaN);
        }

        /// <summary>
        /// The antiderivative of <c>erf(x) ln(x)</c> holds <c>ln(x)</c> against <c>Ei(-x^2) / (2 sqrt(pi))</c>, an infinity
        /// less an infinity at 0 that is <c>-(1 + eulergamma/2) / sqrt(pi)</c> once Ei is read as the logarithm it differs
        /// from by what tends to 0. The integral over <c>[0, 1]</c> was left as written, after ten seconds spent on that
        /// limit; it is <c>-0.2613483600213989642</c>, which mpmath's quadrature gives to thirty digits.
        /// https://github.com/asc-community/AngouriMath/issues/2661
        /// </summary>
        [Fact]
        public void ABoundAtTheExponentialIntegralsSingularityIsItsLimit()
        {
            var value = "erf(x) * ln(x)".ToEntity().Integrate("x", 0, 1);
            Assert.False(value.Nodes.Any(node => node is Entity.Integralf or Entity.Limitf), value.Stringize());
            var closedForm = "(1 - Ei(-1)/2 - 1/e + eulergamma/2)/sqrt(pi) - erf(1)".ToEntity();
            Assert.True((value - closedForm).EvalNumerical().Abs() < 1e-25, $"was {value}");
            Assert.True((value - "-0.2613483600213989642354593897".ToEntity()).EvalNumerical().Abs() < 1e-25, $"was {value}");
        }

        /// <summary>
        /// The antiderivative of the logarithm times a function analytic at 0 holds the logarithm against that function at
        /// 0, an infinity less an infinity there: <c>cos(x) ln(x) - Ci(x)</c> for the sine integral, <c>ln(x) x erf(x)</c>
        /// beside <c>e^(-x^2) ln(x)</c> and <c>Ei(-x^2)</c> for the error function. Gruntz's algorithm declined any expression
        /// holding a cosine or an error function, and each integral was left as written. Each value is mpmath's
        /// quadrature to thirty digits, and agrees with the closed form to fifty.
        /// https://github.com/asc-community/AngouriMath/issues/2690
        /// </summary>
        [Theory]
        [InlineData("ln(x) * Si(x)", "1 + eulergamma - Si(1) - Ci(1) - cos(1)", "-0.246573634234758006398424035072904601")]
        [InlineData("ln(x) * erf(x)", "(1 - Ei(-1)/2 - 1/e + eulergamma/2)/sqrt(pi) - erf(1)", "-0.261348360021398964235459389701221541")]
        [InlineData("ln(x) * erfi(x)", "(Ei(1)/2 - 1 + e - eulergamma/2)/sqrt(pi) - erfi(1)", "-0.309215716588680854824099892575843036")]
        [InlineData("ln(x) * erfc(x)", "(Ei(-1)/2 - 1 + 1/e - eulergamma/2)/sqrt(pi) - erfc(1)", "-0.738651639978601035764540610298778459")]
        [InlineData("ln(x) * sin(x)", "Ci(1) - eulergamma", "-0.239811742000564725943865886193251661")]
        public void ALogarithmTimesAnAnalyticFunctionIsAnswered(string integrand, string closedForm, string value)
        {
            var result = Definite(integrand, "0", "1");
            Assert.False(result.Nodes.Any(node => node is Entity.Integralf or Entity.Limitf), result.Stringize());
            Assert.True((result - closedForm.ToEntity()).EvalNumerical().Abs() < 1e-25, $"was {result}");
            Assert.True((result - value.ToEntity()).EvalNumerical().Abs() < 1e-25, $"was {result}");
        }

        /// <summary>
        /// The antiderivative of <c>ln(x) Ei(x)</c> at 0 is an infinity less an infinity once <c>Ei(x)</c> is read as
        /// <c>eulergamma + ln(x)</c>, and that of <c>ln(x) Shi(x)</c> once <c>Chi(x)</c> is, beside <c>ln(x) x Shi(x)</c>.
        /// Under the budget a definite integral's bound is taken within, l'Hopital's rule searched the first for longer
        /// than twenty seconds, and Gruntz's algorithm, which settles it at once, was reached last; it had no series for
        /// the hyperbolic sine integral or the sine integral at all. Each integral was left as written or did not
        /// return. Each value is mpmath's quadrature to thirty-six digits, and agrees with the closed form to fifty.
        /// https://github.com/asc-community/AngouriMath/issues/2694
        /// </summary>
        [Theory]
        [InlineData("ln(x) * Shi(x)", "cosh(1) + Chi(1) - Shi(1) - 1 - eulergamma", "-0.253518964481809355805770244785462397")]
        [InlineData("ln(x) * Ei(x)", "e - 1 - eulergamma", "1.14106616355751237475377538127026007")]
        [InlineData("ln(x) * Shi(2 * x)", "(cosh(2) + Chi(2) - 2 * Shi(2) - 1 - ln(2) - eulergamma) / 2", "-0.529317549220441735751071525861212406")]
        [InlineData("ln(x) * Shi(x / 2)", "2 * cosh(1/2) + 2 * Chi(1/2) - Shi(1/2) - 2 + 2 * ln(2) - 2 * eulergamma", "-0.125435478003067959586041617084334371")]
        [InlineData("ln(x) * Chi(2 * x)", "sinh(2) / 2 + Shi(2) / 2 - Chi(2)", "0.611546997954082682664660585264909175")]
        [InlineData("ln(x) * Chi(x / 2)", "2 * sinh(1/2) + 2 * Shi(1/2) - Chi(1/2)", "2.10896095558332273082530706812701215")]
        [InlineData("ln(x) * Si(2 * x)", "(1 - cos(2) - Ci(2) - 2 * Si(2) + ln(2) + eulergamma) / 2", "-0.473648550185817067915346504277046293")]
        [InlineData("ln(x) * Si(x / 2)", "2 - 2 * cos(1/2) - 2 * Ci(1/2) - Si(1/2) - 2 * ln(2) + 2 * eulergamma", "-0.124567415527411216344009393390834076")]
        public void Issue2694_ALogarithmTimesAnExponentialOrSineIntegralIsAnswered(string integrand, string closedForm, string value)
        {
            var result = Definite(integrand, "0", "1");
            Assert.False(result.Nodes.Any(node => node is Entity.Integralf or Entity.Limitf), result.Stringize());
            Assert.True((result - closedForm.ToEntity()).EvalNumerical().Abs() < 1e-25, $"was {result}");
            Assert.True((result - value.ToEntity()).EvalNumerical().Abs() < 1e-25, $"was {result}");
        }

        /// <summary>A bound the substitution answers is answered as it was.</summary>
        [Theory]
        [InlineData("e^(-x)", "0", "+oo", "1")]
        [InlineData("1/(x^2 + 1)", "-oo", "+oo", "pi")]
        [InlineData("x * e^(-x^2)", "0", "+oo", "1/2")]
        [InlineData("1/sqrt(x)", "0", "1", "2")]
        [InlineData("1/x", "1", "+oo", "+oo")]
        public void ABoundWithAValueKeepsIt(string integrand, string from, string to, string value)
            => Assert.Equal(value.ToEntity(), Definite(integrand, from, to));

        private static Entity DefiniteOverT(string integrand, string from, string to)
            => MathS.Integral(integrand.ToEntity(), "t", from.ToEntity(), to.ToEntity()).Simplify();

        private static bool HoldsAnInfinity(Entity expr)
            => expr.Nodes.Any(node => node is Entity.Number.Complex number
                && (!number.RealPart.EDecimal.IsFinite || !number.ImaginaryPart.EDecimal.IsFinite));

        private static void AgreeAtRealY(Entity got, Entity want, string what)
        {
            foreach (var at in new[] { -2.3, -0.7, 0, 0.4, 1.9 })
            {
                var g = got.Substitute("y", at).EvalNumerical();
                var w = want.Substitute("y", at).EvalNumerical();
                Assert.True(System.Math.Abs((double)(g - w).RealPart) + System.Math.Abs((double)(g - w).ImaginaryPart)
                            < 1e-12 * System.Math.Max(1, System.Math.Abs((double)w.RealPart)),
                    $"{what} is {g} at y = {at}, where it should be {w}");
            }
        }

        /// <summary>
        /// An infinite bound substituted into an antiderivative with a parameter left the infinity inside it,
        /// <c>erf(+oo - y)</c>, which the arithmetic does not settle; the limit there does, reading <c>y</c> as the
        /// finite value an integral with a parameter is a function of. Checked against the closed forms, which were
        /// checked against quadrature to forty digits at the same five points.
        /// https://github.com/asc-community/AngouriMath/issues/2451
        /// </summary>
        [Theory]
        [InlineData("e^(-(t-y)^2)", "-oo", "+oo", "sqrt(pi)")]
        [InlineData("e^(-(t-y)^2)", "0", "+oo", "sqrt(pi) * (1 + erf(y)) / 2")]
        [InlineData("e^(-(t-y)^2)", "-oo", "0", "sqrt(pi) * (1 - erf(y)) / 2")]
        [InlineData("e^(-(t-y)^2)", "1", "+oo", "sqrt(pi) * (1 - erf(1 - y)) / 2")]
        [InlineData("1/(1+(t-y)^2)", "-oo", "+oo", "pi")]
        [InlineData("1/(1+(t-y)^2)", "0", "+oo", "pi / 2 + arctan(y)")]
        [InlineData("t * e^(-(t-y)^2)", "-oo", "+oo", "sqrt(pi) * y")]
        [InlineData("t^2 * e^(-(t-y)^2)", "-oo", "+oo", "sqrt(pi) * (1/2 + y^2)")]
        [InlineData("e^(-(t-y)^2/2)", "-oo", "+oo", "sqrt(2 pi)")]
        [InlineData("e^(-t^2 - 2 y t)", "-oo", "+oo", "sqrt(pi) * e^(y^2)")]
        public void Issue2451_AnInfiniteBoundWithAParameterIsALimit(string integrand, string from, string to, string value)
        {
            var result = DefiniteOverT(integrand, from, to);
            Assert.DoesNotContain(result.Nodes, node => node is Entity.Integralf);
            Assert.False(HoldsAnInfinity(result), $"{result} still holds an infinity");
            AgreeAtRealY(result, value.ToEntity(), $"the integral of {integrand} from {from} to {to}");
        }

        /// <summary>
        /// And differentiated in the parameter, under the integral sign: the integral of <c>f(t - y)</c> from 0 to
        /// <c>+oo</c> has derivative <c>f(-y)</c> in <c>y</c>, since <c>f</c> vanishes at the infinite end.
        /// https://github.com/asc-community/AngouriMath/issues/2451
        /// </summary>
        [Theory]
        [InlineData("e^(-(t-y)^2)", "e^(-y^2)")]
        [InlineData("1/(1+(t-y)^2)", "1/(1+y^2)")]
        public void Issue2451_TheIntegralDifferentiatesBackInItsParameter(string integrand, string derivative)
            => AgreeAtRealY(DefiniteOverT(integrand, "0", "+oo").Differentiate("y"), derivative.ToEntity(),
                $"d/dy of the integral of {integrand} from 0 to +oo");

        /// <summary>
        /// Where the limit depends on more than the parameter being finite it is not decided, and the value is left as
        /// the substitution gave it: <c>e^(-y t)</c> vanishes at <c>+oo</c> only for a positive <c>y</c>. Nor is it
        /// taken where a break of the antiderivative moves with the parameter and cannot be listed: <c>1/(t - y)^2</c>
        /// over <c>[0, +oo)</c> diverges for a positive <c>y</c>, and <c>1/(t^2 + y^2)</c>'s logarithm for
        /// <c>y^2 &lt; 0</c> would answer the principal value, 0, where the integral does not exist.
        /// https://github.com/asc-community/AngouriMath/issues/2451
        /// </summary>
        [Theory]
        [InlineData("e^(-y*t)", "0", "+oo")]
        [InlineData("1/(t-y)^2", "0", "+oo")]
        [InlineData("1/(t^2+y^2)", "-oo", "+oo")]
        public void Issue2451_ALimitThatDependsOnTheParameterIsNotTaken(string integrand, string from, string to)
            => Assert.True(HoldsAnInfinity(DefiniteOverT(integrand, from, to)));
    }
}
