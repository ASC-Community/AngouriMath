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

        // A root of a radical equation is one under a condition, and where that fails there is no break: sqrt(x) + a is not 0
        // for a > 0. The condition was asked for instead, and the integral had no value there.
        [Theory]
        [InlineData("1 / (sqrt(x) + a)", "0", "1", "2", 0.37813956756734247209)]
        [InlineData("1 / (sqrt(x) + a)", "0", "1", "-3/2", -1.2958368660043290742)]
        [InlineData("1 / ((a x + 1) sqrt(x^2 + 1))", "0", "1", "1", 0.62322524014023051339)]
        [InlineData("1 / ((a x + 1) sqrt(x^2 + 1))", "0", "1", "-1/2", 1.1960590175506765368)]
        [InlineData("1 / (sqrt(x + 1) + a)", "0", "1", "1/2", 0.58458536696077382222)]
        [InlineData("1 / (x^(1/4) + a)", "0", "1", "2", 0.35844987387207311004)]
        [InlineData("1 / ((1 + x^2) (arctan(x) + a))", "0", "1", "2", 0.33124364970907795722)]
        [InlineData("cotanh(x - a)", "0", "1", "2", -1.1269280110429724964)]
        [InlineData("cotanh(x - a)", "0", "1", "-5", 1.0000392567291414110)]
        // The equation for its breaks threw, asked whether 0.5 < 1/2. https://github.com/asc-community/AngouriMath/issues/3092
        [InlineData("sqrt(x^2 + a^2) / x", "1", "2", "3", 2.3143233411304825192)]
        [InlineData("1 / (x sqrt(x^2 + a^2))", "1", "2", "3", 0.20789441398165250646)]
        [InlineData("sqrt(a^2 - x^2) / x", "1", "2", "3", 1.8086114245132370652)]
        // The limits either side of 1/sqrt(-a) went on for minutes.
        [InlineData("sqrt(a x^2 + 1)", "0", "1", "2", 1.2712738985228155193)]
        [InlineData("sqrt(a x^2 + 1)", "0", "1", "-1/2", 0.90891375786306954308)]
        [InlineData("x^2 sqrt(a x^2 + 1)", "0", "1", "2", 0.49060981552297704516)]
        [InlineData("ln(a x^2 + 1)", "0", "a", "2", 2.1352886574066451605)]
        [InlineData("ln(x^2 + a)", "-a", "a", "2", 4.5711247477605397074)]
        // Left as written for the case a = 0, and for a break whose derivative has a symbol in it.
        [InlineData("ln(x^2 + a)", "0", "a", "2", 2.2855623738802698537)]
        [InlineData("sqrt(x^2 + a x + 1) / (x^2 + 1)", "1", "3", "1/2", 1.0300807124580917247)]
        public void ABreakThatIsNotThereAsksForNothing(string integrand, string from, string to, string value, double expected)
            => TheStepsAreTakenOffWithASymbol(integrand, from, to, value, expected);

        // Past a pole the condition of the answer does not hold: the integrals diverge.
        [Theory]
        [InlineData("1 / (sqrt(x) + a)", "0", "1", "-1/2")]
        [InlineData("1 / ((a x + 1) sqrt(x^2 + 1))", "0", "1", "-2")]
        [InlineData("cotanh(x - a)", "0", "1", "1/2")]
        [InlineData("cotanh(x - a)", "0", "1", "1/10")]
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

        // An arctangent of x over an imaginary root is unbounded at i, and a pole between the bounds at few pairs of values
        // was at none of those tried.
        [Theory]
        [InlineData("1 / (a x^4 + 1)", "0", "1", "-2", "1", null)]
        [InlineData("1 / (a x^4 + 1)", "0", "1", "2", "1", 0.79468443992281951385)]
        [InlineData("1 / (a x^4 + 1)", "0", "1", "-1/2", "1", 1.1436672540694156973)]
        [InlineData("1 / (a x^4 + 1)", "0", "b", "-11/10", "13/10", null)]
        [InlineData("1 / (x^4 + a)", "0", "1", "-1/2", "1", null)]
        [InlineData("1 / (a + b cos(x))", "-1", "1", "-11/10", "13/10", null)]
        [InlineData("1 / (a + b cos(x))", "-1", "1", "3", "1", 0.52132929480421562897)]
        public void Issue3133_APoleBesideASymbolIsSeen(string integrand, string from, string to, string a, string b, double? expected)
            => HasTheValue(expected, Integral(integrand, from, to), a, b);

        private static void HasTheValue(double? expected, Entity integral, string a, string b)
        {
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            var there = integral.Substitute("a", a).Substitute("b", b);
            if (expected is { } value)
                IsNear(value, there);
            else
                Assert.True(there.Evaled.IsNaN);
        }

        // The zero that says where the antiderivative has its poles is not real for a > 0, and has no sign there.
        // https://github.com/asc-community/AngouriMath/issues/3138
        [Theory]
        [InlineData("1 / (a + cos(x)^2)", "0", "1", "2", "1", 0.369221174330367720824)]
        [InlineData("1 / (a + cos(x)^2)", "0", "1", "-3", "1", -0.444143345631767690133)]
        [InlineData("1 / (a + cos(x)^2)", "0", "1", "-1/2", "1", null)]
        [InlineData("1 / (a + cos(x)^2)", "0", "pi/2", "2", "1", 0.641274915080932047772)]
        [InlineData("1 / (a + cos(x)^2)", "-1", "1", "1/2", "1", 1.69130424594816647592)]
        [InlineData("1 / (1 + a cos(x)^2)", "0", "1", "1/2", "1", 0.738442348660735441647)]
        [InlineData("1 / (a + cos(x)^4)", "0", "1", "1/2", "1", 1.01623948658775895775)]
        [InlineData("sin(x)^2 / (a + cos(x)^2)", "0", "1", "1/2", "1", 0.268478184461124856943)]
        [InlineData("1 / (a + cos(x) + cos(x)^2)", "0", "1", "13/10", "1", 0.354634791034137413875)]
        [InlineData("cos(x) / (1 + a sin(x)^4)", "0", "1", "13/10", "1", 0.759453171362748385516)]
        // Where the integrand holds a root too, its poles are not read.
        [InlineData("sqrt(b) / (a + cos(x)^2)", "0", "1", "2", "3", 0.639509833170442637825)]
        [InlineData("sqrt(b) / (a + cos(x)^2)", "0", "1", "-1/2", "3", null)]
        // Its zeros written out took six seconds.
        [InlineData("1 / (x^4 + x^2 + a)", "0", "1", "1/2", "1", 1.23534815292736231528)]
        [InlineData("1 / (x^4 + x^2 + a)", "0", "1", "-3", "1", -0.436680805659168974122)]
        [InlineData("1 / (x^4 + x^2 + a)", "0", "1", "-1", "1", null)]
        public void Issue3138_APoleIsReadOffTheIntegrandWhereItIsNotReal(string integrand, string from, string to, string a, string b, double? expected)
            => HasTheValue(expected, Integral(integrand, from, to), a, b);

        // https://github.com/asc-community/AngouriMath/issues/3139
        [Theory]
        [InlineData("1 / (a + sin(x)^2)", "0", "1", "2", 0.444143345631767690133)]
        [InlineData("1 / (a + sin(x)^2)", "0", "1", "-2", -0.589407539463718694934)]
        [InlineData("1 / (a + sin(x)^2)", "0", "1", "-1/2", null)]
        [InlineData("1 / (a + sin(x)^2)", "0", "pi/2", "2", 0.641274915080932047772)]
        [InlineData("1 / (1 + a sin(x)^2)", "0", "1", "2/5", 0.90735781808847406051)]
        [InlineData("1 / (1 + a sin(x)^2)", "0", "1", "-2", null)]
        public void Issue3139_AnAntiderivativeWithNoPoleThatCanBeWrittenIsAnswered(string integrand, string from, string to, string a, double? expected)
            => HasTheValue(expected, Integral(integrand, from, to), a, "1");

        // A pole that is between the bounds for a short range of the symbol, with none of the values tried in it.
        // https://github.com/asc-community/AngouriMath/issues/3140
        [Theory]
        [InlineData("1 / (a + cos(x))", "-1/2", "1/2", "-9/10", "1", null)]
        [InlineData("1 / (a + cos(x))", "-1/2", "1/2", "-4/5", "1", 6.73758653865489042679)]
        [InlineData("1 / (a + cos(x))", "-1/2", "1/2", "2", "1", 0.338021170748281006375)]
        [InlineData("sin(x) / (a + cos(x))", "0", "1/2", "-9/10", "1", null)]
        [InlineData("sin(x) / (a + cos(x))", "0", "1/2", "-4/5", "1", 0.946974682519283942876)]
        [InlineData("1 / (a + sin(x))", "1", "2", "-9/10", "1", null)]
        [InlineData("1 / (a + sin(x))", "1", "2", "-1/2", "1", 2.21114664575656089636)]
        [InlineData("cos(x) / (a + sin(x))", "1", "2", "-9/10", "1", null)]
        [InlineData("sin(x) / (a + b cos(x))", "1/2", "3/4", "-11/10", "13/10", null)]
        [InlineData("sin(x) / (a + b cos(x))", "1/2", "3/4", "3", "1", 0.0383509973582416805721)]
        [InlineData("1 / (a + cos(x)^2)", "1", "2", "-1/5", "1", null)]
        [InlineData("1 / (a + cos(x)^2)", "1", "2", "-1/2", "1", -2.51214083454173434913)]
        public void Issue3140_APoleForAShortRangeOfTheSymbolIsSeen(string integrand, string from, string to, string a, string b, double? expected)
            => HasTheValue(expected, Integral(integrand, from, to), a, b);

        // https://github.com/asc-community/AngouriMath/issues/3142
        [Theory]
        [InlineData("x / (a x^2 + b)", "0", "1", "2", "3", 0.127706405941497670801)]
        [InlineData("x / (a x^2 + b)", "0", "1", "-2", "-3", -0.127706405941497670801)]
        [InlineData("x / (a x^2 + b)", "0", "1", "-2", "3", 0.274653072167027422849)]
        [InlineData("x / (a x^2 + b)", "0", "1", "2", "-1", null)]
        [InlineData("x / (a x^2 + b)", "0", "1", "0", "2", 0.25)]
        [InlineData("x / (a x^2 + b)", "0", "2", "2", "3", 0.324820746032565213167)]
        [InlineData("x / (a x^2 + b)^2", "0", "1", "2", "3", 1d / 30)]
        [InlineData("x / (a x^2 + b)^2", "0", "1", "2", "-1", null)]
        [InlineData("x / (a^2 x^2 + b^2)", "0", "1", "2", "3", 0.0459655975156646691579)]
        // A denominator inside a bounded function is zero at no pole.
        [InlineData("arctan(1 / (x + a))", "0", "2", "1/2", "1", 1.27662054266005379054)]
        [InlineData("arctan(1 / (x + a))", "0", "2", "-1/2", "1", 0.806185268938024256086)]
        public void Issue3142_AGuardAtABoundIsTakenBesideIt(string integrand, string from, string to, string a, string b, double? expected)
            => HasTheValue(expected, Integral(integrand, from, to), a, b);

        // A zero that a common factor takes out is no pole. https://github.com/asc-community/AngouriMath/issues/3145
        [Theory]
        [InlineData("(x - a) / (x^2 - a^2)", "0", "1", "1/2", 1.09861228866810969)]
        [InlineData("(x - a) / (x^2 - a^2)", "0", "1", "2", 0.405465108108164382)]
        [InlineData("(x - a) / (x^2 - a^2)", "0", "1", "-1/2", null)]
        [InlineData("(x + a) / (x^2 - a^2)", "0", "1", "-1/2", 1.09861228866810969)]
        [InlineData("(x + a) / (x^2 - a^2)", "0", "1", "1/2", null)]
        [InlineData("(x^2 - a^2) / (x - a)", "0", "1", "1/3", 0.833333333333333333)]
        [InlineData("(x^2 - a^2) / (x - a)", "0", "1", "0", 0.5)]
        [InlineData("(1 - a x) / (1 - a^2 x^2)", "0", "1", "2", 0.549306144334054846)]
        [InlineData("(1 - a x) / (1 - a^2 x^2)", "0", "1", "-2", null)]
        [InlineData("(x^2 - a^2) / (x^4 - a^4)", "0", "1", "1/2", 2.21429743558818101)]
        [InlineData("(x - a)^2 / (x^2 - a^2)", "0", "1", "1/2", -0.0986122886681096914)]
        public void Issue3145_ACommonFactorIsNoPole(string integrand, string from, string to, string a, double? expected)
            => HasTheValue(expected, Integral(integrand, from, to), a, "1");

        // The case of an equation between the letters, with a pole between the bounds where it is met.
        // https://github.com/asc-community/AngouriMath/issues/3241
        [Theory]
        [InlineData("1 / (x^2 + n x + m)", "0", "1", "n = -1, m = 1/4", null)]
        [InlineData("1 / (x^2 + n x + m)", "0", "1", "n = 1, m = 1/4", 4d / 3)]
        [InlineData("1 / (x^2 + n x + m)", "0", "1", "n = -3, m = 9/4", 4d / 3)]
        [InlineData("1 / (x^2 + n x + m)^2", "0", "1", "n = -1, m = 1/4", null)]
        [InlineData("1 / (x^2 + n x + m)^2", "0", "1", "n = 1, m = 1/4", 2.56790123456790123)]
        [InlineData("1 / ((x + c) (x + k))", "0", "1", "c = -1/2, k = -1/2", null)]
        [InlineData("1 / ((x + c) (x + k))", "0", "1", "c = 2, k = 2", 1d / 6)]
        [InlineData("1 / (x^2 + n x)", "1/2", "m", "n = 0, m = -3", null)]
        [InlineData("1 / (x^2 + n x)", "1/2", "m", "n = 0, m = 3", 5d / 3)]
        [InlineData("x / (x^2 + n x + m)", "0", "1", "n = -1, m = 1/4", null)]
        [InlineData("x / (x^2 + n x + m)", "0", "1", "n = 1, m = 1/4", 0.431945622001443025)]
        // The pole is between the bounds at none of the values from the list.
        [InlineData("1 / (x^2 + n x + m)", "2", "21/10", "n = -41/10, m = 1681/400", null)]
        [InlineData("1 / (x^2 + n x + m)", "2", "21/10", "n = -2, m = 1", 1d / 11)]
        // Three letters, two of them in one equation, and the case of a = 0.
        [InlineData("1 / (a x^2 + b x + c)", "0", "1", "a = 4, b = -4, c = 1", null)]
        [InlineData("1 / (a x^2 + b x + c)", "0", "1", "a = 1, b = 1, c = 1/4", 4d / 3)]
        [InlineData("1 / (a x^2 + b x + c)", "0", "1", "a = 0, b = -2, c = 1", null)]
        [InlineData("1 / (a x^2 + b x + c)", "0", "1", "a = 0, b = 2, c = 1", 0.549306144334054846)]
        [InlineData("1 / (x^2 + n x + m)", "a", "b", "n = -1, m = 1/4, a = 0, b = 1", null)]
        [InlineData("1 / (x^2 + n x + m)", "a", "b", "n = -1, m = 1/4, a = 1, b = 2", 4d / 3)]
        // The root there is real for letters of two signs, sqrt(-c/b), and not real for the rest, where it is no pole.
        [InlineData("x / (a x^4 + b x^2 + c)", "0", "1", "a = 0, b = 1, c = 1", 0.346573590279972655)]
        [InlineData("x / (a x^4 + b x^2 + c)", "0", "1", "a = 0, b = 4, c = -1", null)]
        [InlineData("x / (a x^4 + b x^2 + c)", "0", "1", "a = 1, b = 2, c = 1", 0.25)]
        [InlineData("x / (a x^4 + b x^2 + c)", "0", "1", "a = 4, b = -4, c = 1", null)]
        [InlineData("x^3 / (a x^4 + b x^2 + c)", "0", "1", "a = 0, b = 2, c = 1", 0.112673463916486289)]
        [InlineData("1 / (a e^(2 x) + b e^x + c)", "0", "1", "a = 0, b = 1, c = 1", 0.379885493041722475)]
        [InlineData("1 / (a e^(2 x) + b e^x + c)", "0", "1", "a = 0, b = 1, c = -2", null)]
        public void Issue3241_APoleInTheCaseOfAnEquationIsSeen(string integrand, string from, string to, string at, double? expected)
            => HasTheValueAt(at, expected, Integral(integrand, from, to));

        // Up to an infinite bound the case beside that of the equation came to +oo/+oo, and had no value where the integral has one.
        // Unevaluated, it is found at the numbers. https://github.com/asc-community/AngouriMath/issues/3241
        [Theory]
        [InlineData("1 / (a x^2 + b x + c)", "0", "+oo", "a = 1, b = 3, c = 2", 0.693147180559945309)]
        [InlineData("1 / (a x^2 + b x + c)", "0", "+oo", "a = 1, b = 2, c = 1", 1d)]
        [InlineData("1 / ((a x + b) (c x + k))", "1", "+oo", "a = 1, b = 1, c = 1, k = 2", 0.405465108108164382)]
        [InlineData("1 / (e^(2 x) + a e^x + b)", "1", "+oo", "a = 3, b = 2", 0.0375393305521972895)]
        [InlineData("1 / ((x + a)^2 + b)", "-oo", "0", "a = -3, b = -2", 0.361950011449990574)]
        [InlineData("1 / ((x + a)^2 + b)", "-oo", "0", "a = -1, b = 0", 1d)]
        [InlineData("1 / (a x^2 + b x + c)", "1", "+oo", "a = 1, b = 1, c = 1", 0.604599788078072616)]
        public void Issue3241_ACaseWithoutAValueIsNotTheIntegral(string integrand, string from, string to, string at, double expected)
        {
            var integral = Integral(integrand, from, to);
            foreach (var letter in at.Split(','))
                integral = integral.Substitute(letter.Split('=')[0].Trim(), letter.Split('=')[1].Trim());
            IsNear(expected, integral.InnerSimplified);
        }

        // Each case is taken to its limit at an infinite bound where the bound written into it is +oo/+oo, which was the case's
        // value although the integral has one. https://github.com/asc-community/AngouriMath/issues/3244
        [Theory]
        [InlineData("1 / (a x^2 + b x + c)", "1", "+oo", "a = 1, b = 3, c = 2", 0.405465108108164382)]
        [InlineData("1 / (a x^2 + b x + c)", "1", "+oo", "a = 1, b = 2, c = 1", 0.5)]
        [InlineData("1 / (a x^2 + b x + c)", "1", "+oo", "a = 1, b = 1, c = 1", 0.604599788078072616)]
        [InlineData("1 / (a x^2 + b x + c)", "1", "+oo", "a = 1, b = -4, c = 3", null)]
        [InlineData("1 / (a x^2 + b x + c)", "1", "+oo", "a = 1, b = -4, c = 4", null)]
        [InlineData("1 / (a x^2 + b x + c)", "1", "+oo", "a = 0, b = 1, c = 1", null)]
        [InlineData("1 / (x^2 + a x + b)", "1", "+oo", "a = 3, b = 2", 0.405465108108164382)]
        [InlineData("1 / (x^2 + a x + b)", "-oo", "-1", "a = -3, b = 2", 0.405465108108164382)]
        [InlineData("1 / (x^2 + a x + b)", "-oo", "-1", "a = -2, b = 1", 0.5)]
        [InlineData("1 / (a x^2 + 3 x + 2)", "1", "+oo", "a = 1", 0.405465108108164382)]
        [InlineData("1 / (x^2 + a x + b)", "-oo", "+oo", "a = 3, b = 2", null)]
        [InlineData("1 / ((x + a) sqrt(x + b))", "0", "+oo", "a = 1, b = 2", 1.76274717403908605)]
        [InlineData("1 / ((x + a) sqrt(x + b))", "0", "+oo", "a = 5, b = 1", 1.10714871779409050)]
        [InlineData("1 / (a x^2 + b x + c)", "-oo", "0", "a = 3, b = -15, c = 12", 0.15403270679109895765)]
        [InlineData("1 / (x^2 + 4 x + a)", "-oo", "t", "a = 3, t = -11", 0.11157177565710487788)]
        [InlineData("1 / (x^2 + a x + b)", "t", "+oo", "a = 4, b = 4, t = 7", 0.11111111111111111111)]
        [InlineData("x / (x^4 + a x^2 + b)", "t", "+oo", "a = 8, b = 16, t = 2/3", 0.1125)]
        [InlineData("e^x / (e^(2x) + a e^x + b)", "-oo", "+oo", "a = 11/5, b = 24/25", 0.98082925301172623686)]
        // The antiderivative steps at 0, between the bounds.
        [InlineData("sgn(x) / (x^2 + a x + b)", "t", "+oo", "a = 6, b = 8, t = -3/2", -0.11157177565710488)]
        [InlineData("sgn(x) x / (x^2 + a)^(3/2)", "t", "+oo", "a = 1, t = -1", 1.2928932188134525)]
        // One value of a letter, at which a case has no limit in the letter, withdraws none of the others.
        [InlineData("1 / (x^2 (a^2 x^2 + 1))", "1", "+oo", "a = -2", 0.07270478199838777)]
        [InlineData("1 / (x^2 (a x^2 + b))", "1", "+oo", "a = 25/7, b = 19/5", 0.05883062273774941)]
        [InlineData("1 / ((a x + b) x^(3/2))", "1", "+oo", "a = 2, b = 6", 0.13180007064064247)]
        [InlineData("1 / ((a x + b) x^(3/2))", "1", "+oo", "a = 0, b = 1", 2.0)]
        [InlineData("a / (1 + a^2 x^2)", "1/2", "+oo", "a = -2", -0.7853981633974483)]
        [InlineData("1 / (x^2 + a)^2", "t", "+oo", "a = 0, t = 1", 0.3333333333333333)]
        [InlineData("1 / (x^2 + a)^2", "t", "+oo", "a = 1, t = 0", 0.7853981633974483)]
        public void Issue3244_ACaseHasItsLimitAtAnInfiniteBound(string integrand, string from, string to, string at, double? expected)
            => HasTheValueAt(at, expected, Integral(integrand, from, to));

        // At a^2 = b^2 the jump of the antiderivative at x = 0 is a pole, and for that alone it was not counted: with t = 0 the first was -0.1003.
        // https://github.com/asc-community/AngouriMath/issues/3244
        [Theory]
        [InlineData("sgn(x) / ((x + a)^2 - b^2)", "t", "7", "a = 3, b = 1, t = 0", 0.246238242548897059)]
        [InlineData("sgn(x) / ((x + a)^2 - b^2)", "t", "7", "a = 3, b = 1, t = -1", 0.0435056884948148780)]
        [InlineData("sgn(x) / ((x + a)^2 - b^2)", "t", "7", "a = 3, b = 1, t = 1", 0.155077464151919745)]
        [InlineData("sgn(x) / ((x + a)^2 - b^2)", "t", "+oo", "a = 3, b = 1, t = 0", 0.346573590279972655)]
        [InlineData("sgn(x) / ((x + a)^2 - b^2)", "-oo", "t", "a = -4, b = 1, t = 0", -0.255412811882995342)]
        [InlineData("sqrt((x - a)^2) / ((x - a)^2 + b)^2", "-oo", "t", "a = 1, b = 2, t = 3", 0.416666666666666667)]
        public void Issue3244_AJumpThatIsAPoleAtOneValueIsCounted(string integrand, string from, string to, string at, double expected)
            => HasTheValueAt(at, expected, Integral(integrand, from, to));

        // The case c < 0 has no limit that is found, and no case is right as it is written: the integral was unevaluated, and is not NaN.
        // https://github.com/asc-community/AngouriMath/issues/3244
        [Fact]
        public void Issue3244_ACaseWithoutALimitMakesNoNewAnswer()
            => Assert.False(Integral("1 / (x sqrt(a x^2 + b x + c))", "1", "+oo").Substitute("a", -1).Substitute("b", -7).Substitute("c", -7).Evaled.IsNaN);

        // ln(+oo) - ln(+oo) at every value of the letters, where the integral is finite, is no answer: it was NaN.
        // https://github.com/asc-community/AngouriMath/issues/3244
        [Fact]
        public void Issue3244_AnAnswerThatIsUndefinedThroughoutIsNone()
            => Assert.Contains(Integral("sgn(x - 1) / ((x + a)^2 * (x + b))", "t", "+oo").Nodes, node => node is Integralf);

        private static void HasTheValueAt(string at, double? expected, Entity integral)
        {
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            foreach (var letter in at.Split(','))
                integral = integral.Substitute(letter.Split('=')[0].Trim(), letter.Split('=')[1].Trim());
            if (expected is { } value)
                IsNear(value, integral);
            else
                Assert.False(Assert.IsAssignableFrom<Number.Complex>(integral.Evaled).IsFinite);
        }

        // The poles are at the roots of a cubic with a letter in each, whose equations are not solved.
        // https://github.com/asc-community/AngouriMath/issues/3243
        [Fact]
        public void Issue3243_APoleThatCannotBeKeptOutLeavesTheIntegral()
            => Assert.Contains(Integral("(3x^2 + a) / (x^3 + a x + b - 30)", "0", "1").Nodes, node => node is Integralf);

        // Cases that hold at none of the values from the list, beyond a border or between two.
        // https://github.com/asc-community/AngouriMath/issues/3243
        [Theory]
        [InlineData("1 / (x^2 - a + 30)", "0", "1", "a = 61/2", null)]
        [InlineData("1 / (x^2 - a + 30)", "0", "1", "a = 40", -0.103548829491406193)]
        [InlineData("1 / (x^2 - a + 30)", "0", "1", "a = 20", 0.0968534082340389291)]
        [InlineData("1 / (x^2 - a + b + 30)", "0", "1", "a = 61/2, b = 0", null)]
        [InlineData("1 / (x^2 - a + b + 30)", "0", "1", "a = 41, b = 1", -0.103548829491406193)]
        [InlineData("1 / (x^2 + n x + m - 100)", "0", "1", "n = -99, m = 597/4", null)]
        [InlineData("1 / (x^2 + n x + m + 100)", "0", "1", "n = 0, m = -401/4", null)]
        [InlineData("1 / (x^2 + n x + m + 100)", "0", "1", "n = 0, m = -102", -0.623225240140230513)]
        [InlineData("1 / (x^2 + (a - 30) (a - 32))", "0", "1", "a = 159/5", null)]
        [InlineData("1 / (x^2 + (a - 30) (a - 32))", "1", "2", "a = 30", 0.5)]
        // The equation for a pole between the bounds has a square root in it.
        [InlineData("1 / (x^2 + n x + m)", "2", "21/10", "n = -101/20, m = 123/20", null)]
        [InlineData("1 / (x^2 + n x + m)", "2", "21/10", "n = 7, m = 12", 0.00327332534496914911)]
        [InlineData("x / (x^4 + n x^2 + m)", "0", "b", "n = -9/4, m = 1/2, b = 6/5", null)]
        [InlineData("x / (x^4 + n x^2 + m)", "0", "b", "n = -5, m = 6, b = 1", 0.143841036225890438)]
        // Answered without cases, by two arctangents that are real at every value from the list.
        [InlineData("1 / ((x^2 - a + 30) (x^2 - b + 25))", "0", "1", "a = 61/2, b = 1", null)]
        [InlineData("1 / ((x^2 - a + 30) (x^2 - b + 25))", "0", "1", "a = 3, b = 101/4", null)]
        [InlineData("1 / ((x^2 - a + 30) (x^2 - b + 25))", "0", "1", "a = 40, b = 1", -0.00425443655760033631)]
        [InlineData("1 / ((x^2 - a + 30) (x^2 - b + 25))", "0", "1", "a = 29, b = 20", 0.149332372820980360)]
        [InlineData("1 / ((x^2 - a + 30) (x^2 + 25))", "0", "1", "a = 61/2", null)]
        [InlineData("1 / ((x^2 - a + 30) (x^2 + 25))", "0", "1", "a = 3", 0.00144471127300097664)]
        // The equation for the pole has a root within a root, which the solver does not come to an end with.
        [InlineData("x^3 / (x^4 + (b + 1) x^2 + c)", "0", "1", "b = 1, c = 1", 0.0965735902799726547)]
        [InlineData("x^3 / (x^4 + (b + 1) x^2 + c)", "0", "1", "b = -5/2, c = 1/4", null)]
        [InlineData("x^2 / (x^12 + b x^6 + c - 30)", "0", "1", "b = 1, c = 31", 0.242700971075193962)]
        // The pole at e^sqrt(-25 - b) is not real for b = -24, and is outside the bounds or between them for b = -26.
        [InlineData("ln(x) / (x (ln(x)^2 + b + 25) (ln(x)^2 + c - 100))", "1", "t", "b = -24, c = 101, t = 2", 0.162265539467079502)]
        [InlineData("ln(x) / (x (ln(x)^2 + b + 25) (ln(x)^2 + c - 100))", "1", "t", "b = -26, c = 99, t = 2", 0.462376865605142676)]
        [InlineData("ln(x) / (x (ln(x)^2 + b + 25) (ln(x)^2 + c - 100))", "1", "t", "b = -26, c = 99, t = 4", null)]
        // The pole there is real at every value from the list, and not where (b - 100)^2 < 4 (c - 100).
        [InlineData("1 / (x (ln(x)^4 + (b - 100) ln(x)^2 + c - 100))", "1/2", "3", "b = 403/4, c = 508/5", 0.934343082101478797)]
        [InlineData("1 / (x (ln(x)^4 + (b - 100) ln(x)^2 + c - 100))", "1/2", "3", "b = 98, c = 1009/10", null)]
        // The pole is at the cube root of a negative number, which is real.
        [InlineData("x^2 / (x^6 + b x^3 + c)", "-2", "t", "b = 2, c = 1, t = 0", null)]
        [InlineData("x^2 / (x^6 + b x^3 + c)", "-2", "t", "b = 9/8, c = 1/8, t = 0", null)]
        [InlineData("x^2 / (x^6 + b x^3 + c)", "-2", "t", "b = 1, c = 1, t = 0", 0.761884571839183)]
        // The equation for the pole is not solved, and the condition is written all the same.
        [InlineData("1 / (x - a^5)", "1", "2", "a = 11/10", null)]
        [InlineData("1 / (x - a^5)", "1", "2", "a = 3", -0.00414079266603140)]
        [InlineData("1 / (x - a^7 + 100)", "0", "1", "a = 483/250", null)]
        [InlineData("x / (x^2 - (a^2 + 1)^3 + 30)", "0", "1", "a = 291/200", null)]
        [InlineData("x / (x^2 - (a^2 + 1)^3 + 30)", "0", "1", "a = 1", 0.0222258812854169187)]
        [InlineData("cos(x) / (sin(x) - a^5 + 30)", "0", "1", "a = 1983/1000", null)]
        [InlineData("cos(x) / (sin(x) - a^5 + 30)", "0", "1", "a = 1", 0.0286032398716211781)]
        // Only the larger root is between the bounds, and the smaller one is not real.
        [InlineData("x / (x^4 + (b - 100) x^2 + c + 25)", "0", "1", "b = 501/5, c = -2503/100", null)]
        [InlineData("x / (x^4 + (b - 100) x^2 + c + 25)", "0", "1", "b = 105, c = 1", 0.0174037047713216899)]
        [InlineData("x / (x^4 + (b - 100) x^2 + c + 25)^2", "0", "1", "b = 501/5, c = -2503/100", null)]
        // The antiderivative is 0/0 at a = -b, which says nothing of the rest.
        [InlineData("1 / (a + b sin(x)^2)", "2", "21/10", "a = 1, b = 7/20", 0.0784084283198246245)]
        [InlineData("1 / (a + b sin(x)^2)", "2", "21/10", "a = -1811/500, b = 23/5", null)]
        // The smaller root is between the bounds for b < 0 < t alone, and that of x^3/... is seen half way between them at 0, where x^3 is 0.
        [InlineData("(x^2 + 1) / (x^4 + b x^2 + c^5 - 100)", "0", "t", "b = -6, c = 253/100, t = 3/2", null)]
        [InlineData("(x^2 + 1) / (x^4 + b x^2 + c^5 - 100)", "0", "t", "b = 1, c = 3, t = 1", 0.00928151819736466147)]
        [InlineData("x^3 / (x^4 + b x^2 + c - 50)", "s", "t", "b = -2, c = 1272/25, s = 0, t = -1", null)]
        // 2 sin(x) - sqrt(-4 c) is not real for c > 0, and the product of its values at -1 and 1 is.
        [InlineData("cos(x) sin(x)^2 / ((sin(x)^2 + a) (sin(x)^2 + b) (sin(x)^2 + c))", "-1", "1", "a = 2, b = 3, c = 4", 0.0110388774694603164)]
        // A pole that is shown to be nowhere takes no answer back.
        [InlineData("e^x (e^x)^2 / (((e^x)^2 + b) ((e^x)^2 + c - 30))", "0", "1", "b = 1, c = 32", 0.239704782106193459)]
        [InlineData("e^x (e^x)^2 / (((e^x)^2 + b) ((e^x)^2 + c - 30))", "0", "1", "b = -1/4, c = 32", 0.379650633906522186)]
        [InlineData("sqrt(x^2 + a x + 1) / (x^2 + 1)", "1", "3", "a = -1", 0.714385873208506716)]
        [InlineData("arctan(x + a) / (x + b)^3", "-1", "3", "a = 1, b = 3", 0.0690287082670038513)]
        [InlineData("cos(x) / ((a sin(x) + b - 30) (sin(x) + c))", "-1", "1", "a = 1/2, b = 31, c = 2", 1.02246628400393145)]
        // What is zero at the pole is real between the bounds for some values of the letters alone.
        [InlineData("a^x / (a^x + b)", "0", "1", "a = 2, b = 3", 0.321928094887362348)]
        [InlineData("a^x / (a^x + b)", "0", "1", "a = 2, b = -3/2", null)]
        [InlineData("(ln(x) + 1) / (x ln(x) + a)", "1", "2", "a = 1", 0.869741686191943864)]
        [InlineData("(ln(x) + 1) / (x ln(x) + a)", "1", "2", "a = -1", null)]
        // The sixth roots that are not real for any letters are at 0 for c = 0, where the real one is too.
        [InlineData("x^5 / (a x^6 + c)", "s", "t", "a = 1, c = 2, s = -1, t = 2", 0.515173742226385976)]
        [InlineData("x^5 / (a x^6 + c)", "s", "t", "a = 1, c = -2, s = -1, t = 2", null)]
        [InlineData("x^5 / (a x^6 + c)", "s", "t", "a = 1, c = 0, s = -1, t = 2", null)]
        [InlineData("x^2 / ((x^6 + b) (x^3 + c))", "-1", "2", "b = 16, c = 4", 0.0204584905909584636)]
        [InlineData("x^2 / ((x^6 + b) (x^3 + c))", "-1", "2", "b = -1/2, c = 4", null)]
        [InlineData("x^2 / ((x^6 + b) (x^3 + c))", "-1", "2", "b = 0, c = 4", null)]
        public void Issue3243_APoleAtFewValuesOfTheLettersIsSeen(string integrand, string from, string to, string at, double? expected)
            => HasTheValueAt(at, expected, Integral(integrand, from, to));

        // The logarithm of a quotient over sqrt(x^2 + a) steps by 2 pi i where the radicand is negative, at 0 or at a zero of the radicand.
        // https://github.com/asc-community/AngouriMath/issues/3246
        [Theory]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "1/2", "1", "a = -4", 0d, -0.1735812682243133)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "0", "5", "a = -4", 0.1947456969186121, -0.7024814731040726)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "5", "0", "a = -4", -0.1947456969186121, 0.7024814731040726)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "-9", "-3", "a = -4", 0.05399949235493752, 0d)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "-1", "2", "a = 1/2", 2.069274321233585, 0d)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "-1", "5", "a = -4", null, null)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "-1", "0", "a = -4", null, null)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "-1", "1", "a = -4", null, null)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "s", "t", "a = -4, s = 0, t = 5", 0.1947456969186121, -0.7024814731040726)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "s", "t", "a = -4, s = -1, t = 5", null, null)]
        [InlineData("1 / (sqrt(x^2 + a) (x^2 + 1))", "s", "t", "a = -4, s = 1, t = 1", 0d, 0d)]
        [InlineData("(x^2 + a)^(3/2)", "-1/2", "2", "a = -11", null, null)]
        [InlineData("(x^2 + a)^(3/2)", "1/2", "2", "a = -11", 0d, -42.42327199417616)]
        [InlineData("sqrt(a - x^2) / (x^2 + 1)", "0", "3", "a = -4", null, null)]
        [InlineData("sqrt(a - x^2) / (x^2 + 1)", "1", "3", "a = -4", 0d, 1.24204457163153)]
        [InlineData("1 / ((x + 1) sqrt(x^2 + a))", "-1/2", "2", "a = -1/2", null, null)]
        [InlineData("1 / ((x + 1) sqrt(x^2 + a))", "-1/2", "2", "a = -9/2", 0d, -0.960049524403057)]
        [InlineData("x * sqrt(a - x^2) / (x^2 + c)", "-1/2", "2", "a = 3, c = 1", null, null)]
        [InlineData("x * sqrt(a - x^2) / (x^2 + c)", "-3", "2", "a = 3, c = 1", 0d, -0.6046307131995629)]
        [InlineData("x * sqrt(a - x^2) / (x^2 + c)", "-1", "1/2", "a = 3, c = 1", -0.3640143355679113, 0d)]
        [InlineData("x * sqrt(a - x^2) / (x^2 + c)", "-1", "0", "a = 0, c = 1/4", null, null)]
        [InlineData("x * sqrt(a - x^2) / (x^2 + c)", "-1", "2", "a = 0, c = 1/4", 0d, 0.890665527063029)]
        [InlineData("1 / ((x + 1) sqrt(a - x))", "0", "2", "a = 1", null, null)]
        [InlineData("1 / ((x + 1) sqrt(a - x))", "2", "3", "a = 1", 0d, -0.2403009831724884)]
        [InlineData("sqrt(x + a) / sqrt(x + b)", "-1/2", "2", "a = -1, b = 1", 0.4150929106440606, 1.228369698608757)]
        // What the logarithm is multiplied by is not the same at the two zeros of the radicand, or is 0 where the logarithm steps.
        [InlineData("ln(-1 - sqrt(a x^2 + 1))", "s", "t", "a = -1, s = -2, t = 3", null, null)]
        [InlineData("ln(-1 - sqrt(a x^2 + 1))", "s", "t", "a = -1, s = 2, t = 3", 0.9095425048844385, -1.988898781074934)]
        [InlineData("(1 + x) / ((x^2 + 1) sqrt(x^2 + a))", "0", "1", "a = 1", 1d, 0d)]
        [InlineData("ln((x + sqrt(x^2 + a)) / (x - sqrt(x^2 + a)))", "s", "t", "a = -3, s = 7/4, t = -1/2", -0.003443626790616623, -2.038671235289079)]
        [InlineData("ln(1 - sqrt(x + a))", "-5", "-1", "a = 1", 2.023594781085251, -3.535743588970453)]
        [InlineData("x / (sqrt(x^2 + a) sqrt(x^2 + b))", "s", "t", "a = -1, b = 2, s = 0, t = 3", 1.266341046996766, -0.6154797086703873)]
        [InlineData("x / (sqrt(x^2 + a) sqrt(x^2 + b))", "s", "t", "a = 1, b = 2, s = -1, t = 3", 0.7223352863188731, 0d)]
        [InlineData("sqrt((x + a) / (x + b))", "0", "t", "a = 5/3, b = 1/2, t = -5/3", null, null)]
        [InlineData("sqrt((x + a) / (x + b))", "0", "t", "a = 5/3, b = 1/2, t = -1", -1.630513267940699, -1.410028711291852)]
        [InlineData("sqrt(x + a) / (x + b)^(3/2)", "1", "4", "a = -4, b = 4", null, null)]
        [InlineData("sqrt(x + a) / (x + b)^(3/2)", "1", "4", "a = -5, b = 4", 0d, 0.3019661072675954)]
        [InlineData("ln((sqrt(x + a) + 1) / (sqrt(x + a) - 1))", "s", "t", "a = 1, s = 1, t = 2", 1.506843110202112, 0d)]
        [InlineData("ln((sqrt(x + a) + 1) / (sqrt(x + a) - 1))", "s", "t", "a = 1, s = -2, t = 2", null, null)]
        [InlineData("1 / (x + sqrt(x + a))", "s", "t", "a = 1, s = 1, t = 2", 0.3299429708346094, 0d)]
        [InlineData("1 / ((x + a)^(1/4) + 1)", "s", "t", "a = 1, s = 0, t = 2", 0.9192985024510311, 0d)]
        [InlineData("ln(x / sqrt(x^2 + a))", "s", "t", "a = -1, s = 2, t = 3", 0.09172503508687645, 0d)]
        // Where the step is not placed, a value is given where the radicand is not negative between the bounds.
        [InlineData("1 / (sqrt(x^2 + a x + b) (x^2 + c))", "s", "t", "a = 1, b = 1, c = 4, s = 0, t = 3", 0.28809677392249416, 0d)]
        [InlineData("x * sqrt(x^2 + 2 x + a) / (x^2 + c)", "s", "t", "a = 3, c = 1, s = -1, t = 2", 1.5430163440843607, 0d)]
        [InlineData("1 / (x + sqrt(x^2 + a))", "s", "t", "a = 1, s = 1, t = 2", 0.31009214039287584, 0d)]
        [InlineData("1 / (x + sqrt(x^2 + a))", "s", "t", "a = -1, s = 2, t = 3", 0.2123047590067268, 0d)]
        [InlineData("1 / (x + sqrt(x^2 + a))", "s", "t", "a = -1, s = 0, t = 3", null, null)]
        [InlineData("arctan(x / sqrt(x^2 + a))", "1", "3", "a = 1", 1.43414392881, 0d)]
        [InlineData("arctan(sqrt(x^2 + a))", "0", "1", "a = 1", 0.850779230317, 0d)]
        [InlineData("(x^2 + a)^(3/2) / (x^2 + 1)", "1", "3", "a = 4", 9.4435294238, 0d)]
        // a x^2 + b x at an infinite bound has the sign of its leading term.
        [InlineData("1 / ((x^2 + 1) sqrt(x^2 + a + b))", "-oo", "t", "a = -1, b = 1/4, t = -1", 0.4452151099536981, 0d)]
        [InlineData("1 / ((x^2 + 1) sqrt(b x^2 + a))", "-oo", "+oo", "a = 4, b = 1", 1.2091995761561452, 0d)]
        public void Issue3246_ALogarithmOverARootDoesNotStepBetweenTheBounds(string integrand, string from, string to, string at, double? re, double? im)
            => HasTheComplexValueAt(integrand, from, to, at, re, im);

        // arctan(ln(x)) steps by pi at -1, and an arctangent or a logarithm over a root also where the letter is outside the root or only in a bound.
        // https://github.com/asc-community/AngouriMath/issues/3247
        [Theory]
        [InlineData("1 / (x (ln(x)^2 + a))", "s", "t", "a = 1, s = -3, t = -1/2", null, null)]
        [InlineData("1 / (x (ln(x)^2 + a))", "s", "t", "a = 2, s = 1/2, t = 3", 0.7892555866616592, 0d)]
        [InlineData("1 / (x (ln(x)^2 + 1))", "s", "t", "s = -3, t = -1/2", null, null)]
        [InlineData("1 / (x (ln(x)^2 + 1))", "s", "t", "s = 2, t = 3", 0.2262409743279427, 0d)]
        [InlineData("ln(x) / (x (ln(x)^2 + a))", "s", "t", "a = 1, s = -3, t = -1/2", null, null)]
        [InlineData("ln(x) / (x (ln(x)^2 + a))", "s", "t", "a = 1, s = 1/2, t = 3", 0.1996314347671317, 0d)]
        [InlineData("1 / (x (ln(x) + a))", "s", "t", "a = -1, s = -3, t = -1/2", 0.1270078383332424, 0.5256954270645865)]
        [InlineData("1 / (sqrt(x^2 - 4) (x^2 + 1))", "s", "t", "s = -1, t = 5", null, null)]
        [InlineData("1 / (sqrt(x^2 - 4) (x^2 + 1))", "s", "t", "s = 0, t = 5", 0.1947456969186121, -0.7024814731040726)]
        [InlineData("1 / ((a x + 1) sqrt(x + 1))", "s", "t", "a = -4, s = -3/2, t = 0", null, null)]
        [InlineData("1 / ((a x + 1) sqrt(x + 1))", "s", "t", "a = 1/2, s = 0, t = 3", 1.2870022175865687, 0d)]
        [InlineData("1 / ((x^2 + a) sqrt(x^2 - 1))", "s", "t", "a = 3, s = -2, t = 1/2", null, null)]
        [InlineData("1 / ((x^2 + a) sqrt(x^2 - 1))", "s", "t", "a = 3, s = 2, t = 3", 0.0500160732860148, 0d)]
        [InlineData("sqrt(b x^2 + a) / (x^2 + 4)", "s", "t", "a = 4, b = -1/4, s = 2, t = 3", 0.1546012302287911, 0d)]
        [InlineData("sqrt((a - x) / (a + x))", "s", "t", "a = -1, s = 3/2, t = 2", 0d, 0.9685510656245923)]
        [InlineData("arctan(a * sqrt(x^2 - 1))", "s", "t", "a = 3, s = -2, t = 3/2", null, null)]
        [InlineData("1 / (x (ln(x)^2 + 1))", "s", "+oo", "s = 3", 0.738443417734099, 0d)]
        [InlineData("1 / (x ln(x) (ln(ln(x))^2 + a))", "s", "t", "a = 2, s = 3, t = 5", 0.182571516327975, 0d)]
        // The lower bound is the zero of a radicand that is negative up to the other.
        [InlineData("1 / (2 + sqrt((x + a) / (x + b)))", "s", "t", "a = 1, b = 4, s = -1, t = -5/2", null, null)]
        [InlineData("1 / (2 + sqrt((x + a) / (x + b)))", "s", "t", "a = 1, b = 4, s = 1, t = 2", 0.374172496416943, 0d)]
        [InlineData("sqrt((x + a) / (x + b)) / x^2", "s", "t", "a = -2, b = -4, s = 2, t = 3", null, null)]
        public void Issue3247_NothingStepsAtItsCutBetweenTheBounds(string integrand, string from, string to, string at, double? re, double? im)
            => HasTheComplexValueAt(integrand, from, to, at, re, im);

        // An arctangent is unbounded where its argument is i, at the pole of the integrand, also where only a bound is a letter.
        // https://github.com/asc-community/AngouriMath/issues/3251
        [Theory]
        [InlineData("sqrt(x - 1) / x", "s", "t", "s = -3/2, t = 1", null, null)]
        [InlineData("sqrt(x - 1) / x", "s", "t", "s = 2, t = 3", 0.488590215292068, 0d)]
        [InlineData("1 / (x sqrt(x - 1))", "s", "t", "s = -1, t = 5", null, null)]
        [InlineData("1 / (x sqrt(x - 1))", "s", "t", "s = 2, t = 5", 0.643501108793284, 0d)]
        [InlineData("1 / (x sqrt(-1 - x^2))", "s", "t", "s = -1/2, t = 3/2", null, null)]
        [InlineData("1 / (x sqrt(x^4 - 1))", "-1", "t", "t = 1", null, null)]
        [InlineData("sqrt(x + 1/4) / (x^2 - 4)", "s", "t", "s = -3, t = 1/2", null, null)]
        public void Issue3251_APoleOfAnArctangentBetweenBoundsThatAreLetters(string integrand, string from, string to, string at, double? re, double? im)
            => HasTheComplexValueAt(integrand, from, to, at, re, im);

        // A power is continuous at 0 where its exponent is positive, and has its value at a bound that is 0.
        // https://github.com/asc-community/AngouriMath/issues/3255
        [Theory]
        [InlineData("x^n", "s", "t", "n = 2, s = 0, t = 1", 1d / 3, 0d)]
        [InlineData("x^n", "s", "t", "n = 2, s = 1, t = 0", -1d / 3, 0d)]
        [InlineData("x^n", "s", "t", "n = 1/2, s = 0, t = 4", 16d / 3, 0d)]
        [InlineData("x^n", "1", "t", "n = -1/2, t = 0", -2d, 0d)]
        [InlineData("(x + c)^n", "s", "t", "c = -1, n = 2, s = 1, t = 3", 8d / 3, 0d)]
        [InlineData("(c x + 1)^n", "s", "t", "c = -1, n = 2, s = 0, t = 1", 1d / 3, 0d)]
        [InlineData("x^n", "1", "t", "n = -2, t = 0", null, null)]
        [InlineData("x^n", "s", "t", "n = -2, s = -1, t = 1", null, null)]
        public void Issue3255_APowerHasItsValueWhereABoundIsZero(string integrand, string from, string to, string at, double? re, double? im)
            => HasTheComplexValueAt(integrand, from, to, at, re, im);

        // Left unevaluated, it has its value once the letter is a number. https://github.com/asc-community/AngouriMath/issues/3247
        [Fact]
        public void Issue3247_AStepBetweenNumbersLeavesTheIntegral()
        {
            var integral = Integral("1 / (x (ln(x)^2 + a))", "-3", "-1/2");
            Assert.IsType<Integralf>(integral);
            var value = Assert.IsAssignableFrom<Number.Complex>(integral.Substitute("a", 1).Evaled);
            Assert.Equal(0.180943077233970, (double)value.RealPart.EDecimal, 9);
            Assert.Equal(0.023403974675115, (double)value.ImaginaryPart.EDecimal, 9);
        }

        private static void HasTheComplexValueAt(string integrand, string from, string to, string at, double? re, double? im)
        {
            var integral = Integral(integrand, from, to);
            Assert.DoesNotContain(integral.Nodes, node => node is Integralf);
            foreach (var letter in at.Split(','))
                integral = integral.Substitute(letter.Split('=')[0].Trim(), letter.Split('=')[1].Trim());
            var value = Assert.IsAssignableFrom<Number.Complex>(integral.Evaled);
            Assert.Equal(re is not null, value.IsFinite);
            if (re is { } realPart && im is { } imaginaryPart)
            {
                Assert.Equal(realPart, (double)value.RealPart.EDecimal, 9);
                Assert.Equal(imaginaryPart, (double)value.ImaginaryPart.EDecimal, 9);
            }
        }

        // The condition of one case held a root that is not real in the other, and simplified it had no value there.
        // https://github.com/asc-community/AngouriMath/issues/3246
        [Theory]
        [InlineData("5", 3.2758350531516314)]
        [InlineData("6", 3.637896046711339)]
        public void Issue3246_TheConditionOfACaseIsNotAskedInAnother(string value, double expected)
            => IsNear(expected, Integral("sqrt(a - x^2) / (x^2 + 1)", "-1/2", "2").Simplify().Substitute("a", value));

        // The radicand is no polynomial, and where it is negative is not known. https://github.com/asc-community/AngouriMath/issues/3246
        [Fact]
        public void Issue3246_AStepThatIsNotDecidedLeavesTheIntegral()
            => Assert.IsType<Integralf>(Integral("sin(x) / ((cos(x) + 3) sqrt(cos(x) + 2 a))", "-1", "2"));
    }
}
