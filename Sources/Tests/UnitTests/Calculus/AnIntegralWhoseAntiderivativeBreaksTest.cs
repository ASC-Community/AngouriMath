//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    /// <summary>
    /// A definite integral through an antiderivative that steps, or has a pole, between the bounds or at one. The integral is
    /// taken with the symbol in it and the number is put into the answer: put in first, it would ask another question.
    /// </summary>
    [Trait("Area", "Calculus")]
    public sealed class AnIntegralWhoseAntiderivativeBreaksTest
    {
        private static Entity Integral(string integrand, string from, string to)
            => new Integralf(integrand, "x", (from, to)).InnerSimplified;

        private static void IsNear(double expected, Entity actual)
        {
            var value = Assert.IsAssignableFrom<Number.Complex>(actual.Evaled);
            Assert.True(value.IsFinite, value.Stringize());
            Assert.Equal(expected, (double)value.RealPart.EDecimal, 9);
            Assert.Equal(0, (double)value.ImaginaryPart.EDecimal, 9);
        }

        // https://github.com/asc-community/AngouriMath/issues/3111
        [Theory]
        [InlineData("sqrt((x - 1)^2) + 1", "0", "2", 3)]
        [InlineData("sqrt((x - 1)^2) + 1", "2", "0", -3)]
        [InlineData("sqrt((x^2 - 1)^2) + 1", "-1", "2", 17d / 3)]
        [InlineData("(sqrt((x - 1)^2) + 1)^2", "0", "3", 11)]
        [InlineData("1 / (sqrt(x^2) + 2)^2", "-2", "1", 5d / 12)]
        [InlineData("e^(-sqrt((x - 1)^2))", "-oo", "+oo", 2)]
        [InlineData("sin(sqrt(x^2 - 2 x + 1))", "1", "3", 1.41614683654714238700)]
        public void TheCasesOfAnAntiderivativeAreJoined(string integrand, string from, string to, double expected)
            => IsNear(expected, Integral(integrand, from, to));

        // The integrals of functions of one sign, or with parts that diverge against each other, across a pole of theirs.
        // https://github.com/asc-community/AngouriMath/issues/3124
        [Theory]
        [InlineData("polygamma(1, x)", "-1/2", "1/2")]
        [InlineData("digamma(x)", "-1/2", "1/2")]
        [InlineData("digamma(x)", "-1/2", "3")]
        [InlineData("polygamma(2, x)", "-3/2", "1")]
        public void APoleOfAPolygammaFunctionIsNotCrossed(string integrand, string from, string to)
            => Assert.IsType<Integralf>(Integral(integrand, from, to));

        [Theory]
        // https://github.com/asc-community/AngouriMath/issues/3111
        [InlineData("sqrt((x - 2)^2) + x", "0", "a", "3", 7)]
        [InlineData("sqrt((x - a)^2) + x", "0", "1", "1/2", 0.75)]
        [InlineData("e^(-sqrt((x - a)^2))", "-oo", "+oo", "-2", 2)]
        [InlineData("sqrt((x^2 - 1)^2) + 1", "-2", "a", "2", 8)]
        // https://github.com/asc-community/AngouriMath/issues/3124
        [InlineData("digamma(x)", "1", "a", "1/2", 0.57236494292470008707)]
        [InlineData("digamma(a x)", "1/2", "1", "-1/2", 0.64812637813308118765)]
        // https://github.com/asc-community/AngouriMath/issues/3118
        [InlineData("sqrt(1 + cos(a x)) + x", "0", "1", "5", 1.29282388074074779681)]
        [InlineData("sqrt(1 + cos(a x)) + x", "0", "4", "1", 11.0849727429967081324)]
        [InlineData("sqrt(1 - sin(a x)) + 1", "0", "1", "2", 1.44665383407015387354)]
        // https://github.com/asc-community/AngouriMath/issues/3122
        [InlineData("sqrt(1 + cos(x / 10)) + x", "0", "a", "40", 830.849727429967081324)]
        // https://github.com/asc-community/AngouriMath/issues/3123
        [InlineData("arccotan(x - 1) x^(1/3)", "0", "a", "2", 0.38286854007463521356)]
        [InlineData("sgn(x - 1) / (e^(3 x) + e^x + 3)", "0", "a", "2", -0.0994460076192151193)]
        // https://github.com/asc-community/AngouriMath/issues/3112
        [InlineData("sqrt(sin(x)^2)", "0", "a", "1", 0.45969769413186028260)]
        [InlineData("sqrt(sin(x)^2)", "0", "a", "-1", -0.45969769413186028260)]
        [InlineData("sqrt(sin(x)^2)", "0", "a", "8", 5.14550003380861352587)]
        [InlineData("sgn(cos(x - a))", "0", "a + pi/2", "1", 1 + Math.PI / 2)]
        [InlineData("sgn(cos(2 x - a))", "0", "a/2 + pi/4", "1", 0.5 + Math.PI / 4)]
        // https://github.com/asc-community/AngouriMath/issues/3114
        [InlineData("x arccotan(x - a)", "0", "a", "3", -4.02627802047508561)]
        [InlineData("x arccotan(x / a)", "-a", "0", "2", 2)]
        // https://github.com/asc-community/AngouriMath/issues/3115
        [InlineData("sqrt((x^2 - a^2)^2)", "0", "a", "3", 18)]
        [InlineData("sqrt((x^2 - a^2)^2)", "-a", "a", "3", 36)]
        [InlineData("sqrt((x^2 - a^2)^2)", "a", "1", "3", -28d / 3)]
        [InlineData("sqrt((e^x - e^a)^2)", "0", "a", "1", 1)]
        // https://github.com/asc-community/AngouriMath/issues/3116
        [InlineData("sgn(sin(x)) x", "pi", "a", "4", Math.PI * Math.PI / 2 - 8)]
        [InlineData("sgn(sin(x)) e^x", "0", "a", "1", Math.E - 1)]
        // https://github.com/asc-community/AngouriMath/issues/3117
        [InlineData("1 / (2 + cos(x - a))", "a - pi", "a + pi", "1", 3.62759872846843563)]
        [InlineData("sgn(sin(x - a))", "0", "a + pi", "1", Math.PI - 1)]
        public void TheStepsAreTakenOffWithASymbol(string integrand, string from, string to, string value, double expected)
        {
            var answer = Integral(integrand, from, to);
            Assert.DoesNotContain(answer.Nodes, node => node is Integralf);
            IsNear(expected, answer.Substitute("a", value));
        }

        // Past a pole the condition of the answer does not hold: the integrals diverge.
        [Theory]
        [InlineData("polygamma(1, x)", "-1/2", "a", "1")]
        [InlineData("digamma(x)", "1", "a", "-1/2")]
        [InlineData("1 / cos(x / 10)^2 + x", "0", "a", "20")]
        [InlineData("tan(x / 20) + x", "1", "a", "40")]
        [InlineData("1 / (x - 1)^2 + 1 / (e^(3 x) + e^x + 3)", "0", "a", "2")]
        public void ThereIsNoValuePastAPole(string integrand, string from, string to, string value)
        {
            var answer = Integral(integrand, from, to);
            Assert.DoesNotContain(answer.Nodes, node => node is Integralf);
            Assert.True(answer.Substitute("a", value).Evaled.IsNaN);
        }

        // It was 0 at a = 1/2, across the pole.
        [Fact]
        public void APoleWithAParameterIsNotCrossedUnseen()
            => Assert.IsType<Integralf>(Integral("cotanh(x - a)", "0", "1"));
    }
}
