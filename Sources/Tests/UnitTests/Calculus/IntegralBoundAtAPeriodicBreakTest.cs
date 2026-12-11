//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A bound of a definite integral that is a zero of a periodic break -- of <c>sgn(sin(a x + b))</c>, or of the
    /// <c>tan(a x / 2)</c> a half-angle substitution writes -- is a bound, not a break inside the range. Whether it was
    /// counted as one depended on how its decimal value rounded, and where it was the integral took one jump too many:
    /// <c>x sgn(sin(2x))</c> over <c>[pi, 2 pi]</c> was <c>-9/4 pi^2</c>, where it is <c>-pi^2/4</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2858
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class IntegralBoundAtAPeriodicBreakTest
    {
        [Theory]
        [InlineData("x sgn(sin(2x))", "pi", "2 pi", "-pi^2/4")]
        [InlineData("x sgn(sin(4x))", "pi", "2 pi", "-pi^2/8")]
        [InlineData("sgn(cos(3x))", "0", "3 pi", "0")]
        [InlineData("1/(2 + cos(3x))", "pi", "3 pi", "2 pi / sqrt(3)")]
        // A zero the solver lists, of the half-angle form the antiderivative of sgn(cos(3x + pi/2)) is written in.
        [InlineData("sgn(cos(3x + pi/2))", "-3 pi", "-2 pi", "pi/3")]
        [InlineData("sgn(cos(3x + pi/2))", "-5 pi/2", "-3 pi", "-pi/6")]
        [InlineData("sgn(cos(3x))", "5 pi/2", "3 pi/2", "pi/3")]
        // The bounds the other way round, and ones that were already right.
        [InlineData("x sgn(sin(2x))", "2 pi", "pi", "pi^2/4")]
        [InlineData("x sgn(sin(2x))", "0", "pi", "-pi^2/4")]
        [InlineData("x sgn(sin(x))", "0", "4 pi", "-2 pi^2")]
        public void Issue2858_ABoundAtAPeriodicBreakIsNotABreakInside(string integrand, string from, string to, string expected)
        {
            var integral = MathS.Integral(integrand.ToEntity(), "x", from.ToEntity(), to.ToEntity()).Simplify();
            Assert.DoesNotContain(integral.Nodes, node => node is Entity.Integralf);
            var (value, truth) = (integral.EvalNumerical(), expected.ToEntity().EvalNumerical());
            var error = System.Math.Abs((double)value.RealPart - (double)truth.RealPart) + System.Math.Abs((double)value.ImaginaryPart);
            Assert.True(error < 1e-12, $"the integral of {integrand} from {from} to {to} was {integral}, not {expected}");
        }
    }
}
