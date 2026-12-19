//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// Antiderivatives under <see cref="AngouriMath.Core.Domain.Real"/>: each is checked by a central difference
    /// against its integrand, at points on every interval where the integrand is real, and for a value on the real
    /// line there. https://github.com/asc-community/AngouriMath/issues/2902
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class RealCodomainIntegralTest
    {
        private static readonly Entity.Variable x = MathS.Var("x");

        // The step of the central difference, beside the hundred digits evaluation carries.
        private static readonly Entity step = Rational.Create(1, EInteger.FromInt32(10).Pow(20));

        private static Complex At(Entity expr, Entity point)
        {
            var value = expr.Substitute(x, point).Evaled;
            Assert.True(value is Complex, $"{expr.Stringize()} has no value at {point.Stringize()}: {value.Stringize()}");
            return (Complex)value;
        }

        private static void Holds(Entity integrand, Entity antiderivative, string[] points, bool real)
        {
            Assert.DoesNotContain(antiderivative.Nodes, node => node is Entity.Integralf);
            var withoutTheConstant = antiderivative.Substitute(MathS.Var("C"), 0);
            foreach (var written in points)
            {
                var point = written.ToEntity().InnerSimplified;
                var f = At(integrand, point);
                var difference = (Complex)((At(withoutTheConstant, (point + step).InnerSimplified) - At(withoutTheConstant, (point - step).InnerSimplified)) / (2 * step)).Evaled;
                Assert.True((difference - f).Abs().EDecimal.CompareTo(EDecimal.FromString("1e-30")) < 0,
                    $"F' = {difference.Stringize()} where f = {f.Stringize()}, at {written}, for {antiderivative.Stringize()}");
                if (real)
                    Assert.True(At(withoutTheConstant, point).ImaginaryPart.EDecimal.Abs().CompareTo(EDecimal.FromString("1e-60")) < 0,
                        $"{antiderivative.Stringize()} is off the real line at {written}");
            }
        }

        // ((x^2 - 1)^2)^(1/4) is K sqrt(x^2 - 1) with K = -i on (-1, 1), and the root's antiderivative written for
        // the reals, ln(abs(2x + 2 sqrt(x^2 - 1))) in it, was taken there: its derivative at -0.41 was 0.36389, where
        // the integrand is 0.91209. Asked over the complex numbers there, it is right on every interval, and its real
        // part is real as well.
        [Theory]
        [InlineData("((x^2 - 1)^2)^(1/4)", "-3,-41/100,3/5,5/2")]
        [InlineData("((x^2 - 4)^2)^(1/4)", "-3,-1,1/2,5/2")]
        [InlineData("((x^2 - x - 2)^2)^(1/4)", "-3/2,0,1,5/2")]
        public void Issue2902_AFactorOffTheRealLineIsNotTakenOut(string integrand, string points)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            Holds(integrand, integrand.ToEntity().Integrate(x), points.Split(','), real: true);
        }

        // Each was off the real line by a constant where its integrand is real: a sum over roots, ln(x - r) left of a
        // real root; the logarithm of a negative number, below the root's left end; sgn(u) ln(u) left of u's zero.
        [Theory]
        [InlineData("1/(2 x^3 + 2 x - 1)", "-2,0,3/10,1")]
        [InlineData("1/(x^3 - 3 x + 1)", "-5/2,-1,1,2")]
        [InlineData("1/((x - 1) (2 x^3 + 2 x - 1))", "-2,0,7/10,2")]
        [InlineData("sqrt(x^2 - 1)/x^2", "-3,-3/2,3/2,3")]
        [InlineData("sqrt(x^2 - 1)^3/x^2", "-3,-3/2,3/2,3")]
        [InlineData("sqrt(x^2 - 4 x + 3)/x^2", "-2,1/2,4")]
        [InlineData("sqrt(2 x^2 + 3 x - 2)/(x^2 + 1)", "-4,-5/2,1,3")]
        [InlineData("1/sqrt((x - 1)^2)", "-2,0,2,3")]
        [InlineData("1/sqrt((x^2 - 1)^2)", "-2,-1/2,1/2,2")]
        [InlineData("1/sqrt((2 x + 1)^2)", "-2,0,2")]
        public void Issue2902_RealWhereTheIntegrandIsReal(string integrand, string points)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var antiderivative = integrand.ToEntity().Integrate(x);
            Holds(integrand, antiderivative, points.Split(','), real: true);
            // And what it prints is what it is.
            Holds(integrand, antiderivative.Stringize().ToEntity(), points.Split(','), real: true);
        }

        // Each was off the real line by a constant on an interval where its integrand is real, and is real there now:
        // a factor off the real line taken out, K = -i on (-1, 1) for the first; a logarithm of a negative number
        // written below a substitution, or one level down, where the rules cannot tell that the variable is real; and
        // ln(ln(u)) for 0 < u < 1. The definite integrals over each interval are mpmath's quad, to forty digits.
        [Theory]
        [InlineData("((x^2 - 1)^2)^(1/4)", "-41/100", "3/5", "0.959955117562726604132520979305")]
        [InlineData("((x^2 - 1)^2)^(1/4)", "-3", "-2", "2.2876952409932731819575336798")]
        [InlineData("((x^2 - x - 2)^2)^(1/4)", "0", "1", "1.47173982745832188286772751724")]
        [InlineData("sqrt((x + 1)/x)", "-3", "-3/2", "1.09572745268055896184569042193")]
        [InlineData("1/((x^2 + 1) * sqrt(x^2 - 4 * x + 3))", "-2", "1/2", "0.785101112403434247099947947832")]
        [InlineData("1/((x^2 + 1) * sqrt(x^2 - 4 * x + 3))", "7/2", "5", "0.0454227241945494993166811496316")]
        [InlineData("1/((x^2 + 1) * sqrt(2 * x^2 + 3 * x - 2))", "-4", "-5/2", "0.0504727835652409429536180123989")]
        [InlineData("1/((x^2 + 1) * sqrt(2 * x^2 + 3 * x - 2))", "1", "3", "0.168392466475422067310524609251")]
        [InlineData("ln(ln(2 * x - 3)^2)", "8/5", "19/10", "-0.246243517819501433386145314648")]
        [InlineData("ln(ln((x - 1)^2)^2)", "1/10", "3/5", "-0.241874222748044843102323032187")]
        public void Issue2902_RealWhereTheIntegrandIsRealOnEveryInterval(string integrand, string from, string to, string expected)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var antiderivative = integrand.ToEntity().Integrate(x);
            foreach (var written in new[] { antiderivative, antiderivative.Stringize().ToEntity() })
            {
                Holds(integrand, written, new[] { from, to }, real: true);
                var withoutTheConstant = written.Substitute(MathS.Var("C"), 0);
                var definite = (Complex)(At(withoutTheConstant, to.ToEntity().InnerSimplified) - At(withoutTheConstant, from.ToEntity().InnerSimplified)).Evaled;
                Assert.True(((Complex)(definite - expected.ToEntity()).Evaled).Abs().EDecimal.CompareTo(EDecimal.FromString("1e-25")) < 0,
                    $"F({to}) - F({from}) = {definite.Stringize()}, where the integral is {expected}, for {written.Stringize()}");
            }
        }

        // The same on an interval no fixed sample point lies in: K = -i on (-1/20, 1/20) only, between -0.13 and 0.11, and
        // there the derivative was not the integrand -- 0.0062 at -7/220, where the integrand is 0.0386; the logarithm of a
        // negative number on (19/40, 21/40). The definite integrals are mpmath's quad, to fifty digits.
        [Theory]
        [InlineData("((x^2 - 1/400)^2)^(1/4)", "-1/25", "1/25", "0.00351823804500403058107128115730607")]
        [InlineData("((x^2 - 1/400)^2)^(1/4)/x^2", "1/100", "1/25", "3.42304218835507475542118123870697739")]
        [InlineData("(((x - 1/2)^2 - 1/1600)^2)^(1/4)", "12/25", "13/25", "0.000879559511251007645267820289326518")]
        [InlineData("1/((x^2 + 1) * sqrt(1/1600 - (x - 1/2)^2))", "12/25", "13/25", "1.48363653755024914661025256292523972")]
        public void Issue2902_RealOnAnIntervalBetweenTheSamplePoints(string integrand, string from, string to, string expected)
            => Issue2902_RealWhereTheIntegrandIsRealOnEveryInterval(integrand, from, to, expected);

        // An interval that ends where a logarithm of the answer changes sign, not where a polynomial of the integrand
        // does: the artanh piece ln((1 + u)/(1 - u)) is the logarithm of a negative number next to each end of the
        // real domain of the root, on (2, 2.17) and (4.83, 5) for the first, short of every sample point, and the answer
        // was off the real line there by 0.7215 i. The definite integrals are mpmath's quad, to fifty digits.
        [Theory]
        [InlineData("ln(sqrt(-2 * (x - 2) * (x - 5)) + 1)/x^2", "201/100", "21/10", "0.00920007645141870144635262885094100567549")]
        [InlineData("ln(sqrt(-2 * (x - 2) * (x - 5)) + 1)/x^2", "97/20", "499/100", "0.00289009013354007970321580612499036625215")]
        [InlineData("ln(sqrt(-3 * (x - 1) * (x - 4)) + 1)/x^2", "101/100", "11/10", "0.0408323608536822851328826988980949223476")]
        [InlineData("ln(sqrt(-3 * (x - 1) * (x - 4)) + 1)/x^2", "39/10", "399/100", "0.00295345697286733736910845884149455584180")]
        // Real on (3, 3.22) only, which holds one sample point, and the answer was off the real line there by 0.4877 i.
        [InlineData("ln(x/3 - sqrt((x + 2) * (x - 3)))/x^2", "301/100", "16/5", "-0.0254691737487713338840797491663127694071")]
        // Off the real line on two intervals: at -0.61, a fixed sample point, through one logarithm, and on
        // (-0.565, -0.5) through two artanh pieces. The modulus of the first made the answer real at every point
        // measured, and it was left off the real line by 2.1681 i on the second. The second answer was off by
        // -2.7778 i on (4.5, 5.3) the same way.
        [InlineData("ln(sqrt(2 * (x + 1/2) * (x - 2)) - x)/(x - 6)^2", "-14/25", "-51/100", "-0.0000727034649960716835469333794618324527630847")]
        [InlineData("ln(sqrt(2 * (x + 1/2) * (x - 2)) - x)/(x - 6)^2", "-61/100", "-14/25", "0.000250986010588618534915739056111638311163297")]
        [InlineData("ln(sqrt(2 * (x - 1/2) * (x - 9/2)) + x/2)/(x - 6)^2", "23/5", "26/5", "0.796622905565904754649809009064362278412378")]
        public void Issue2902_RealWhereTheAnswersLogarithmChangesSign(string integrand, string from, string to, string expected)
            => Issue2902_RealWhereTheIntegrandIsRealOnEveryInterval(integrand, from, to, expected);

        // With a symbol in it, K = -i on (-|a|, |a|) went unmeasured, and the answer's derivative there was not the
        // integrand: 0.1443 at x = 1/4 for a = 1/2, where it is 0.4330. Asked over the complex numbers it is right, and
        // its real part is real. The answer is
        // found with the symbol in it, and measured with it set. The definite integrals are mpmath's quad, to fifty digits.
        [Theory]
        [InlineData("((x^2 - a^2)^2)^(1/4)", "1/2", "-1/4", "1/4", "0.239152869372629549114742203980762976")]
        [InlineData("((x^2 - a)^2)^(1/4)", "1/4", "-1/4", "1/4", "0.239152869372629549114742203980762976")]
        [InlineData("((x^2 - a)^2)^(1/4)/x^2", "1/4", "1/10", "2/5", "3.42304218835507475542118123870697739")]
        public void Issue2902_RealWithASymbol(string integrand, string a, string from, string to, string expected)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var value = a.ToEntity().InnerSimplified;
            var antiderivative = integrand.ToEntity().Integrate(x).Substitute(MathS.Var("a"), value);
            var atA = integrand.ToEntity().Substitute(MathS.Var("a"), value);
            Holds(atA, antiderivative, new[] { from, to }, real: true);
            var withoutTheConstant = antiderivative.Substitute(MathS.Var("C"), 0);
            var definite = (Complex)(At(withoutTheConstant, to.ToEntity().InnerSimplified) - At(withoutTheConstant, from.ToEntity().InnerSimplified)).Evaled;
            Assert.True(((Complex)(definite - expected.ToEntity()).Evaled).Abs().EDecimal.CompareTo(EDecimal.FromString("1e-25")) < 0,
                $"F({to}) - F({from}) = {definite.Stringize()}, where the integral is {expected}, for {antiderivative.Stringize()}");
        }

        // The sum over the roots is written apart for the reals only: the default codomain keeps ln(x - r) over all.
        [Fact]
        public void Issue2902_TheDefaultCodomainKeepsTheSumWhole()
        {
            var antiderivative = "1/(2 x^3 + 2 x - 1)".Integrate(x);
            Assert.Single(antiderivative.Nodes, node => node is Entity.SumOverSetf);
            Assert.DoesNotContain(antiderivative.Nodes, node => node is Entity.Absf);
        }
    }
}
