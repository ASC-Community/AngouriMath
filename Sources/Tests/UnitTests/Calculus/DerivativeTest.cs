//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using HonkSharp.Fluency;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Calculus
{
    [Trait("Area", "Calculus")]
    public sealed class DerivativeTest
    {
        private static readonly Variable x = "x";
        private static readonly Variable y = "y";
        private static readonly Variable f = "f";

        [Fact]
        public void Test1()
        {
            var func = MathS.Sqr(x) + 2 * x + 1;
            var derived = func.Differentiate(x);
            Assert.Equal(2 + 2 * x, derived.Simplify());
        }
        [Fact]
        public void TestSin()
        {
            var func = MathS.Sin(x);
            Assert.Equal(MathS.Cos(x), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestCosCustom()
        {
            var func = MathS.Cos(MathS.Pow(x, 3));
            var expected = -3 * MathS.Sqr(x) * MathS.Sin(MathS.Pow(x, 3));
            var actual = func.Differentiate(x).Simplify();
            Assert.Equal(expected, actual);
        }
        [Fact]
        public void TestPow()
        {
            var func = MathS.Pow(MathS.e, x);
            Assert.Equal(func, func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestPoly()
        {
            var func = MathS.Pow(x, 4);
            Assert.Equal(4 * MathS.Pow(x, 3), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestCusfunc()
        {
            var func = MathS.Sin(x).Pow(2);
            Assert.Equal(MathS.Sin(2 * x), func.Differentiate(x).Simplify(3));
        }
        [Fact]
        public void TestTan()
        {
            var func = MathS.Tan(2 * x);
            Assert.Equal(2 / MathS.Pow(MathS.Cos(2 * x), 2), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestCoTan()
        {
            var func = MathS.Cotan(2 * x);
            Assert.Equal(-2 / MathS.Pow(MathS.Sin(2 * x), 2), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestArc1()
        {
            var func = MathS.Arcsin(x);
            Assert.Equal(1 / MathS.Sqrt(1 - MathS.Sqr(x)), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestArc2()
        {
            var func = MathS.Arcsin(2 * x);
            Assert.Equal(2 / MathS.Sqrt(1 - MathS.Sqr(2 * x)), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestArc3()
        {
            var func = MathS.Arccos(2 * x);
            Assert.Equal((-2) / MathS.Sqrt(1 - MathS.Sqr(2 * x)), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestArc4()
        {
            var func = MathS.Arctan(2 * x);
            Assert.Equal(2 / (1 + 4 * MathS.Sqr(x)), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestArc5()
        {
            // arccot jumps where its argument crosses 0, so the derivative is claimed off 0:
            // https://github.com/asc-community/AngouriMath/issues/2819
            var func = MathS.Arccotan(2 * x);
            var derivative = func.Differentiate(x).Simplify();
            Assert.Equal(Number.Rational.Create(-2, 5), derivative.Substitute(x, 1).Evaled);
            Assert.True(derivative.Substitute(x, 0).Evaled.IsNaN);
        }
        [Fact]
        public void TestNaN()
        {
            var func = MathS.Numbers.Create(double.NaN);
            Assert.Equal(MathS.Numbers.Create(double.NaN), func.Differentiate(x).Simplify());
        }
        [Fact]
        public void TestNaN2()
        {
            var func = MathS.Pow(21, MathS.Numbers.Create(double.NaN));
            Assert.Equal(MathS.Numbers.Create(double.NaN), func.Differentiate(x).Simplify());
        }

        [Fact]
        public void TestDerOverDer2()
        {
            var func = MathS.Derivative("x + 2", "y");
            var derFunc = func.Differentiate(x);
            Assert.Equal(0, derFunc);
        }

        // sgn is flat either side of zero and has no derivative at zero, so its
        // derivative is 0 wherever it exists, stated with the condition that says where
        // that is.
        [Fact]
        public void TestSgnDer()
        {
            Entity func = "sgn(x + 2)";
            var derived = func.Differentiate("x");
            Assert.Equal("0 provided not x + 2 = 0".ToEntity(), derived);
        }

        [Fact]
        public void TestAbsDer()
        {
            Entity func = "abs(x + 2)";
            var derived = func.Differentiate("x");
            Assert.Equal(MathS.Signum("2 + x").Provided("not 2 + x = 0"), derived.Simplify());
        }

        [Fact]
        public void TestSecant()
        {
            Entity func = "sec(2x)";
            var derived = func.Differentiate("x");
            Assert.Equal(2 * MathS.Sec("2x") * MathS.Tan("2x"), derived.Simplify());
        }

        [Fact]
        public void TestCosecant()
        {
            Entity func = "csc(2x)";
            var derived = func.Differentiate("x");
            Assert.Equal(-2 * MathS.Cosec("2x") * MathS.Cotan("2x"), derived.Simplify());
        }

        [Fact]
        public void TestArcsecant()
        {
            Entity func = "arcsec(2x)";
            var derived = func.Differentiate("x");
            Assert.Equal("(1/2) / (sqrt(1 + (-1/4) / x2)x2)".Simplify(), derived.Simplify());
        }

        [Fact]
        public void TestArccosecant()
        {
            Entity func = "arccosec(2x)";
            var derived = func.Differentiate("x");
            Assert.Equal("-1/2 / (sqrt(1 + (-1/4) / x2)x2)".Simplify(), derived.Simplify());
        }

        

        [Fact] public void TestNamedAppliedFunctions1()
            => f.Apply(x.Pow(2))  // f (x ^ 2)
                .Differentiate(x)
                .ShouldBe(
                    MathS.Derivative(f.Apply(x.Pow(2)), x.Pow(2)) * (2 * x) // derivative (f (x ^ 2), x ^ 2) * (2 * x)
                    );

        [Fact] public void TestNamedAppliedFunctions2()
            => f.Apply(x.Pow(2))
                .Differentiate(x)
                .LambdaOver(f)
                .Apply("sin")
                .InnerSimplified
                .ShouldBe(MathS.Cos(x.Pow(2)) * (2 * x));

        [Fact] public void TestNamedAppliedFunctions3()
            =>f.Apply(x.Pow(2), x.Pow(3))
                .Alias(out var ff)
                .Differentiate(x)
                .ShouldBe(
                    MathS.Derivative(ff, x.Pow(2)) * (2 * x)
                    + MathS.Derivative(ff, x.Pow(3)) * (3 * x.Pow(2))
                );

        /// <summary>
        /// https://github.com/asc-community/AngouriMath/issues/958 -- differentiating a factorial
        /// answered <c>NaN</c>, which claims the derivative does not exist. It does: <c>x!</c> is
        /// smooth away from the poles, and it declined until the library had the digamma function
        /// to write it with: <c>(x!)' = x! psi(x + 1)</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/171">#171</a>
        /// </summary>
        [Fact] public void AFactorialDifferentiatesThroughTheDigammaFunction()
        {
            var derivative = MathS.Derivative(MathS.Factorial(x), x).InnerSimplified;
            Assert.NotEqual(MathS.NaN, derivative);
            Assert.Equal((MathS.Factorial(x) * MathS.Digamma(x + 1)).InnerSimplified, derivative);
        }

        /// <summary>
        /// The reason it mattered: <c>NaN</c> propagates, so one factorial destroyed the whole
        /// derivative.
        /// </summary>
        [Fact] public void APartOfADerivativeSurvivesBesideAFactorial()
        {
            var derivative = (MathS.Factorial(x) + x.Pow(2)).Differentiate(x).InnerSimplified;
            Assert.NotEqual(MathS.NaN, derivative);
            Assert.Contains(derivative.Nodes, node => node == 2 * x);
        }

        /// <summary>
        /// **Regression guard for a hang.** Declining instead of answering <c>NaN</c> removed the
        /// thing that used to stop l'Hopital: differentiating an unevaluated derivative only
        /// raises its <c>Iterations</c>, so every pass looked new to the repetition guard and the
        /// rule ran to 200,000 differentiations. It now refuses when a derivative it cannot take
        /// appears, and this limit -- which is meant to be refused -- terminates.
        /// </summary>
        [Fact(Timeout = 30000)] public void ALimitOverAFactorialTerminatesRatherThanDifferentiatingForever()
        {
            var limit = "ln(x!) * x - x^2 * ln(x)".ToEntity()
                .Limit(x, Entity.Number.Real.PositiveInfinity);
            Assert.True(limit.Evaled is Entity.Limitf,
                $"the expansion should be refused here, and it came back {limit.Evaled}");
        }

        /// <summary>
        /// <see cref="Entity.Differentiate(Variable)"/> takes a <see cref="Variable"/>, and
        /// <c>MathS.pi</c> and <c>MathS.e</c> are ones, so they could be handed to it and it
        /// differentiated as though they varied: <c>sin(pi)</c> came back as <c>-1</c>, which is
        /// <c>cos(pi)</c> — the chain rule run over a symbol that cannot change. Nothing varies
        /// with respect to something that cannot vary, so the answer is <c>0</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/993">#993</a>
        /// </summary>
        [Theory]
        [InlineData("pi ^ 2", "pi")]        // was 2 * pi
        [InlineData("sin(pi)", "pi")]       // was -1
        [InlineData("x * pi", "pi")]        // was x
        [InlineData("sin(x * pi)", "pi")]   // was cos(x * pi) * x
        [InlineData("x ^ pi", "pi")]
        [InlineData("x", "pi")]
        [InlineData("e ^ 2", "e")]          // was 2 * e
        // a node whose derivative the library cannot take is still 0 over a name that cannot
        // vary -- declining there would be declining something settled
        [InlineData("x!", "pi")]
        public void DifferentiatingOverAConstantIsZero(string exprRaw, string constant)
            => Assert.Equal(0, exprRaw.ToEntity().Differentiate((Variable)constant));

        /// <summary>
        /// The power overload too, where the guard has to come before the loop.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/993">#993</a>
        /// </summary>
        [Theory]
        [InlineData("pi ^ 3", 1)]
        [InlineData("pi ^ 3", 2)]
        [InlineData("x * pi", 3)]
        public void DifferentiatingOverAConstantNTimesIsZero(string exprRaw, int power)
            => Assert.Equal(0, exprRaw.ToEntity().Differentiate((Variable)"pi", power));

        /// <summary>
        /// Zero times returns the input, and a negative power integrates — neither is a
        /// derivative, and neither changes. An antiderivative with respect to something that
        /// cannot vary has no value to give at all, which is a different question from this one.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/993">#993</a>
        /// </summary>
        [Fact] public void ZeroTimesAndNegativePowersAreUntouched()
        {
            Assert.Equal("pi ^ 2".ToEntity(), "pi ^ 2".ToEntity().Differentiate((Variable)"pi", 0));
            Assert.Equal("pi ^ 2".ToEntity().Integrate((Variable)"pi"),
                "pi ^ 2".ToEntity().Differentiate((Variable)"pi", -1));
        }

        /// <summary>
        /// And an ordinary variable is untouched, including where a constant is present as a
        /// coefficient — the guard is about what is differentiated *over*, not about what
        /// appears in the expression.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/993">#993</a>
        /// </summary>
        [Theory]
        [InlineData("x * y", "y", "x")]
        [InlineData("sin(x) * x", "x", "cos(x) * x + sin(x)")]
        [InlineData("x ^ 2 * pi", "x", "2 * x * pi")]
        [InlineData("e ^ x", "x", "e ^ x")]
        [InlineData("pi * sin(x)", "x", "pi * cos(x)")]
        public void DifferentiatingOverAnOrdinaryVariableIsUnchanged(
            string exprRaw, string over, string expected)
            => Assert.Equal(0,
                (exprRaw.ToEntity().Differentiate((Variable)over) - expected.ToEntity())
                    .Simplify().EvalNumerical());
        /// The two overloads reached different code. <c>Differentiate(Variable)</c> goes through
        /// the transformation, which ends at <c>DifferentiateOnce</c> and simplifies;
        /// <c>Differentiate(Variable, int)</c> called <c>InnerDifferentiate</c> straight in its
        /// loop, so every <c>0 *</c> and <c>* 1</c> the chain rule produces stayed in and the
        /// next iteration differentiated those too. <c>x ^ 3</c> twice came back as
        /// <c>(0 * x ^ 2 + 2 * x ^ 1 * 1 * 3) * 1 + 0 * 3 * x ^ 2</c> where differentiating twice
        /// by hand gives <c>2 * x * 3</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1002">#1002</a>
        /// </summary>
        [Theory]
        [InlineData("x ^ 4", 0)]
        [InlineData("x ^ 4", 1)]
        [InlineData("x ^ 4", 2)]
        [InlineData("x ^ 4", 3)]
        [InlineData("sin(x) * x", 2)]
        [InlineData("sin(x) / x", 2)]
        [InlineData("x ^ 5 + sin(x)", 3)]
        public void DifferentiatingNTimesIsDifferentiatingOnceNTimes(string exprRaw, int power)
        {
            var expr = exprRaw.ToEntity();
            var once = expr;
            for (var k = 0; k < power; k++)
                once = once.Differentiate(x);
            Assert.Equal(once, expr.Differentiate(x, power));
        }

        /// <summary>
        /// The negative-power path integrates instead, and is not what changed.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1002">#1002</a>
        /// </summary>
        [Fact] public void ANegativePowerStillIntegrates()
            => Assert.Equal("x ^ 2".ToEntity().Integrate(x), "x ^ 2".ToEntity().Differentiate(x, -1));

        /// <summary>
        /// **Regression guard for a stack overflow.** <see cref="Derivativef"/>'s simplification
        /// asks for the derivative and keeps the node when what comes back is still a
        /// <c>Derivativef</c> -- that test is what terminates it. Routing it through the public
        /// <c>Differentiate(Variable, int)</c>, which simplifies each pass, made it simplify the
        /// very node it was deciding about, arrive back at itself, and recurse until the stack
        /// ran out: <c>derivative(x!, x, 2)</c> overflowed after 3214 frames. The raw
        /// <c>InnerDifferentiate(Variable, int)</c> is what that caller needs, and the public
        /// overload is free to simplify.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1002">#1002</a>
        /// </summary>
        [Theory(Timeout = 30000)]
        // a derivative that cannot be taken at all, so the node survives every pass: a polygamma
        // function's order is whole, so an order that varies has no derivative in it
        [InlineData("derivative(polygamma(x, 2), x, 2)")]
        [InlineData("derivative(polygamma(x, 2), x, 3)")]
        [InlineData("derivative(sin(polygamma(x, 2)) + x, x, 2)")]
        // and the factorial's, which it can take, to every power
        [InlineData("derivative(x!, x, 3)")]
        public void ADerivativeThatCannotBeTakenTerminatesAtEveryPower(string exprRaw)
        {
            var expr = exprRaw.ToEntity();
            Assert.NotNull(expr.InnerSimplified);
            Assert.NotNull(expr.Evaled);
        }

        /// <summary>
        /// And it is still refused rather than answered.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1002">#1002</a>
        /// </summary>
        [Fact] public void ADerivativeThatCannotBeTakenIsStillUnevaluated()
            => Assert.True("derivative(polygamma(x, 2), x, 2)".ToEntity().InnerSimplified is Derivativef,
                $"expected it to stay a Derivativef, got {"derivative(polygamma(x, 2), x, 2)".ToEntity().InnerSimplified}");

        /// <summary>
        /// A node that does not mention the variable is a constant in it, and its derivative is 0,
        /// with no condition. Its rule's chain-rule factor can have no value where the node has one:
        /// <c>sqrt(a)</c> gave <c>1/2 a^(-1/2) * 0</c>, so <c>sqrt(a) x</c> differentiated to
        /// <c>sqrt(a) provided not a = 0</c>, NaN at <c>a = 0</c>, where the derivative is 0.
        /// Pinned after differentiating, as a check of an antiderivative pins.
        /// </summary>
        [Theory]
        [InlineData("(a - a)^(1/2)", "a", "13/10", "0")]
        [InlineData("sqrt(b^2 - b^2) * x", "b", "11/10", "0")]
        [InlineData("sqrt(a) * x", "a", "0", "0")]
        [InlineData("sqrt(a) * sin(x)", "a", "0", "0")]
        [InlineData("sqrt(a) / x", "a", "0", "0")]
        [InlineData("a^(1/3) * x^2", "a", "0", "0")]
        [InlineData("x^sqrt(a)", "a", "0", "0")]
        [InlineData("erf(sqrt(a)) * x", "a", "0", "0")]
        [InlineData("arcsin(a / a)", "a", "13/10", "0")]
        [InlineData("arcsin(a) * x", "a", "1", "arcsin(1)")]
        [InlineData("arccos(a) * x", "a", "1", "0")]
        [InlineData("arcsec(a) * x", "a", "1", "0")]
        [InlineData("sqrt(a - 1) * x + ln(x)", "a", "1", "10/7")]
        [InlineData("derivative(sqrt(a) * x, x)", "a", "0", "0")]
        public void AConstantWhoseChainRuleIsSingularDifferentiatesToZero(string exprRaw, string symbol, string at, string expected)
        {
            var derivative = exprRaw.ToEntity().Differentiate(x).Substitute(symbol, at.ToEntity()).Substitute(x, "7/10".ToEntity()).Evaled;
            Assert.False(derivative.IsNaN, $"{exprRaw} differentiated to NaN at {symbol} = {at}");
            Assert.Equal(expected.ToEntity().Evaled, derivative);
        }

        /// <summary>
        /// The derivative of a constant is 0 with no condition, whatever its value: the condition
        /// on <c>ln(c - c)</c>'s was <c>1/(c - c)</c>'s, the rule's factor, and the derivative is a
        /// claim only where the expression has a value, as it is for <c>c!</c>.
        /// </summary>
        [Theory]
        [InlineData("sqrt(a) * x", "sqrt(a)")]
        [InlineData("x + sqrt(a)", "1")]
        [InlineData("arcsin(a) * x", "arcsin(a)")]
        [InlineData("tan(a) * x", "tan(a)")]
        [InlineData("ln(a) * x", "ln(a)")]
        [InlineData("(a - a)^(1/2)", "0")]
        [InlineData("ln(c - c)", "0")]
        [InlineData("1 / (a - a)", "0")]
        public void AConstantDifferentiatesToZeroWithNoCondition(string exprRaw, string expected)
            => Assert.Equal(expected.ToEntity(), exprRaw.ToEntity().Differentiate(x));

        /// <summary>
        /// Not where a zero would lose what the node says besides its value. A set or a matrix is
        /// differentiated elementwise, a <c>provided</c> or a piecewise keeps its own condition,
        /// and a written NaN stays NaN; the constants inside them are still zero, with no condition.
        /// </summary>
        [Theory]
        [InlineData("{ 1, 2 } + sin(x)", "{ cos(x) }")]
        [InlineData("[1, 2] * x", "[1, 2]")]
        [InlineData("[sqrt(a), x]", "[0, 1]")]
        [InlineData("sqrt(a) provided a > 0", "0 provided a > 0")]
        [InlineData("x * (sqrt(a) provided a > 0)", "sqrt(a) provided a > 0")]
        [InlineData("piecewise(sqrt(a) provided b > 0, x)", "piecewise(0 provided b > 0, 1)")]
        public void AConstantThatSaysMoreThanAValueKeepsIt(string exprRaw, string expected)
            => Assert.Equal(expected.ToEntity().Simplify(), exprRaw.ToEntity().Differentiate(x).Simplify());

        /// <summary>
        /// An argument that varies only by its spelling is a constant, and where its value is a
        /// point at which the outer derivative has none, the chain rule's <c>f'(u) * 0</c> kept the
        /// factor's condition, false everywhere: <c>sqrt(x - x) + x^2</c> differentiated to NaN.
        /// Pinned by value at <c>x = 7/10</c>, checked against mpmath.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2734">#2734</a>
        /// </summary>
        [Theory]
        [InlineData("sqrt(x - x) + x^2", "7/5")]
        [InlineData("sqrt(x * 0) + x", "1")]
        [InlineData("abs(x - x) + x", "1")]
        [InlineData("arccos(x / x) + x", "1")]
        [InlineData("arcsin(x / x) * x", "pi / 2")]
        [InlineData("sqrt(1 - sin(x)^2 - cos(x)^2) + x^2", "7/5")]
        [InlineData("sqrt(x) * sqrt(x - x) + x", "1")]
        [InlineData("(x - x)^(1/3) + x", "1")]
        [InlineData("sgn(x - x) + x", "1")]
        [InlineData("floor(x - x) + x", "1")]
        [InlineData("sqrt(floor(x)) + x", "1")]
        [InlineData("arcsec(x / x) + x", "1")]
        // and an argument that varies keeps the factor: its derivative is zero at a point at most
        [InlineData("arccos(x^2 - x^2 + x)", "-1 / sqrt(51/100)")]
        [InlineData("sqrt(sin(x)^2 + cos(x)^2 + x)", "1 / (2 sqrt(17/10))")]
        [InlineData("sqrt((x - 7/10)^2)", "NaN")]
        public void Issue2734_AnArgumentConstantByItsSpellingDifferentiatesThroughTheChainRule(string exprRaw, string expected)
        {
            var derivative = exprRaw.ToEntity().Differentiate(x).Substitute(x, "7/10".ToEntity()).Evaled;
            var want = expected.ToEntity().Evaled;
            if (want.IsNaN)
                Assert.True(derivative.IsNaN, $"{exprRaw} differentiated to {derivative} at 7/10, where it has no derivative");
            else
                Assert.True((derivative - want).Evaled is Number.Complex difference
                    && ((Number.Real)difference.Abs()).EDecimal.ToDouble() < 1e-30,
                    $"{exprRaw} differentiated to {derivative} at 7/10, where it is {want}");
        }

        /// <summary>
        /// An argument constant on some pieces of the steps in it, and not on others:
        /// <c>x floor(x)</c> is 0 on (0, 1), so <c>sqrt(x floor(x))</c> is 0 there and its
        /// derivative 0, where the chain rule wrote <c>floor(x) * 0^(-1/2) / 2</c>, NaN. The
        /// derivative is unchanged on the pieces where the argument varies, and there is still
        /// none at 0, where <c>sqrt(-x)</c> meets 0 from the left. Checked against mpmath.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2734">#2734</a>
        /// </summary>
        [Theory]
        [InlineData("sqrt(x * floor(x)) + x", "7/10", "1")]
        [InlineData("sqrt(x * floor(x)) + x", "8/5", "1 + 1 / (2 sqrt(8/5))")]
        [InlineData("sqrt(x * floor(x)) + x", "-1/2", "1 - 1 / (2 sqrt(1/2))")]
        [InlineData("sqrt(x * floor(x)) + x", "0", "NaN")]
        [InlineData("abs(x * floor(x)) + x", "7/10", "1")]
        [InlineData("abs(x * floor(x)) + x", "-1/2", "0")]
        [InlineData("sgn(x * floor(x)) + x", "7/10", "1")]
        [InlineData("floor(x * floor(x)) + x", "7/10", "1")]
        [InlineData("(x * floor(x))^(1/3) + x", "7/10", "1")]
        [InlineData("arccos(1 - x * floor(x)) + x", "7/10", "1")]
        [InlineData("sqrt(x^2 * floor(x))", "7/10", "0")]
        [InlineData("sqrt(floor(x) * sin(x)) + x", "7/10", "1")]
        [InlineData("sqrt(x * round(x)) + x", "3/10", "1")]
        [InlineData("sqrt(x * floor(x) + x) + x", "-1/2", "1")]
        [InlineData("arccos(1 - floor(x^2 * floor(x))) + x", "8/5", "1")]
        [InlineData("sqrt(abs(floor(x) * sin(x))) + x", "7/10", "1")]
        // where f(u) has no value on the piece, neither has its derivative
        [InlineData("(x * floor(x))^(-1/2) + x", "7/10", "NaN")]
        // and the same of an argument constant everywhere: a condition on u' is not a value of it
        [InlineData("sqrt(2 (x / x - 1)) + x", "7/10", "1")]
        [InlineData("(x - x)^(-1/2) + x", "7/10", "NaN")]
        public void Issue2734_AnArgumentConstantOnAPieceDifferentiatesThere(string exprRaw, string at, string expected)
        {
            var derivative = exprRaw.ToEntity().Differentiate(x).Substitute(x, at.ToEntity()).Evaled;
            var want = expected.ToEntity().Evaled;
            if (want.IsNaN)
                Assert.True(derivative.IsNaN, $"{exprRaw} differentiated to {derivative} at {at}, where it has no derivative");
            else
                Assert.True((derivative - want).Evaled is Number.Complex difference
                    && ((Number.Real)difference.Abs()).EDecimal.ToDouble() < 1e-30,
                    $"{exprRaw} differentiated to {derivative} at {at}, where it is {want}");
        }

        /// <summary>
        /// The derivative of the inverse sine family agrees with the difference quotient of the
        /// library's own values on each part of each cut and off the real line. The library took
        /// <c>arcsin</c> and <c>arccos</c> from below on <c>(-oo, -1)</c>, <c>arcsin(-5/2) = -pi/2 - 1.5668i</c>,
        /// where <c>1 / sqrt(1 - x^2)</c> is the derivative from above, so the two had opposite signs
        /// there, and <c>arcsec</c>'s and <c>arccsc</c>'s on <c>(-1, 0)</c>. The value there is now the one
        /// from above, as SymPy and mpmath take it, <c>-pi/2 + 1.5668i</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2781">#2781</a>
        /// </summary>
        [Theory]
        [InlineData("arcsin(x)", "-5/2")]
        [InlineData("arcsin(x)", "-3/2")]
        [InlineData("arcsin(x)", "-1/2")]
        [InlineData("arcsin(x)", "5/2")]
        [InlineData("arcsin(x)", "-5/2 + i/1000")]
        [InlineData("arcsin(x)", "-5/2 - i/1000")]
        [InlineData("arcsin(x)", "1/3 + 2i")]
        [InlineData("arccos(x)", "-5/2")]
        [InlineData("arccos(x)", "1/2")]
        [InlineData("arccos(x)", "5/2")]
        [InlineData("arccos(x)", "-2 - i")]
        [InlineData("arcsec(x)", "-1/2")]
        [InlineData("arcsec(x)", "1/2")]
        [InlineData("arcsec(x)", "-5/2")]
        [InlineData("arccosec(x)", "-1/2")]
        [InlineData("arccosec(x)", "1/2")]
        [InlineData("arccosec(x)", "-5/2")]
        [InlineData("arcsin(x^2 - 3)", "1/2")]
        [InlineData("arcsin(1 - x^2)", "-23/10")]
        [InlineData("arccos(2 x + 1/3)", "-13/10")]
        [InlineData("arcsec(x^3 - x)", "4/5")]
        [InlineData("arccosec(-x/2 + 1/5)", "7/5")]
        public void Issue2781_TheInverseSineFamilyDifferentiatesAsItEvaluatesOnItsCut(string exprRaw, string at)
        {
            var expr = exprRaw.ToEntity();
            var point = at.ToEntity();
            var step = "10^(-40)".ToEntity();
            var quotient = ((expr.Substitute(x, point + step) - expr.Substitute(x, point - step)) / (2 * step)).EvalNumerical();
            var derivative = expr.Differentiate(x).Substitute(x, point).EvalNumerical();
            Assert.True(((Number.Real)(derivative - quotient).Abs()).EDecimal.ToDouble() < 1e-20,
                $"d/dx {exprRaw} at {at} is {derivative}, where the difference quotient of the library's own values is {quotient}");
        }

        /// <summary>
        /// The values on <c>(-oo, -1)</c>, against mpmath: <c>asin(-2.5)</c> is <c>-pi/2 + 1.5668i</c>, the
        /// negative of <c>asin(2.5)</c>, and <c>acos(-2.5)</c> is <c>pi - 1.5668i</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2781">#2781</a>
        /// </summary>
        [Theory]
        [InlineData("arcsin(-5/2)", "-arcsin(5/2)")]
        [InlineData("arccos(-5/2)", "pi - arccos(5/2)")]
        [InlineData("arcsin(-5/2)", "-pi/2 + 1.566799236972411078664056862580483493862082351092658863932945998012214813469392269627996849962220114i")]
        [InlineData("arccos(-5/2)", "pi - 1.566799236972411078664056862580483493862082351092658863932945998012214813469392269627996849962220114i")]
        [InlineData("arcsec(-2/5)", "arccos(-5/2)")]
        [InlineData("arccosec(-2/5)", "arcsin(-5/2)")]
        public void Issue2781_TheCutBelowMinusOneIsTakenFromAbove(string exprRaw, string expected)
            => Assert.True(((Number.Real)(exprRaw.ToEntity().EvalNumerical() - expected.ToEntity().EvalNumerical()).Abs()).EDecimal.ToDouble() < 1e-90,
                $"{exprRaw} is {exprRaw.ToEntity().EvalNumerical()}, where it is {expected}");

        [Fact] public void AWrittenNaNStaysNaN()
        {
            Assert.True((MathS.Sqr(x) + MathS.NaN).Differentiate(x).Evaled.IsNaN);
            Assert.True((MathS.Sqr(x) + MathS.Var("a") * MathS.NaN).Differentiate(x).Evaled.IsNaN);
        }

        /// <summary>
        /// A binder's name is the variable where it is differentiated over, and the factor that
        /// does not mention it is a constant: <c>arccos(0)</c> is <c>pi / 2</c>, the written constant.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/984">#984</a>
        /// </summary>
        [Theory]
        [InlineData("derivative(arccos(0) * pi, pi)", "pi / 2")]
        [InlineData("derivative(sqrt(a) * pi, pi)", "sqrt(a)")]
        public void ABinderStillDifferentiatesOverItsName(string exprRaw, string expected)
            => Assert.Equal(expected.ToEntity(), exprRaw.ToEntity().Simplify());
    }
}
