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
        // the integrand is 0.91209. Asked over the complex numbers there, it is right on every interval, and real
        // only up to a constant.
        [Theory]
        [InlineData("((x^2 - 1)^2)^(1/4)", "-3,-41/100,3/5,5/2")]
        [InlineData("((x^2 - 4)^2)^(1/4)", "-3,-1,1/2,5/2")]
        [InlineData("((x^2 - x - 2)^2)^(1/4)", "-3/2,0,1,5/2")]
        public void Issue2902_AFactorOffTheRealLineIsNotTakenOut(string integrand, string points)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            Holds(integrand, integrand.ToEntity().Integrate(x), points.Split(','), real: false);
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
