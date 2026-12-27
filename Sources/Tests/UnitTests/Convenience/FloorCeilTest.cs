//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Convenience
{
    /// <summary>
    /// <c>floor</c> and <c>ceil</c> — <a href="https://github.com/asc-community/AngouriMath/issues/809">#809</a>.
    /// </summary>
    /// <remarks>
    /// The expected values are SymPy 1.14's, measured rather than reasoned about, as
    /// AGENTS.md asks when a convention has to be chosen. The ones that matter are the
    /// negative arguments — rounding toward the infinities rather than toward zero — and the
    /// complex case, which both SymPy and Mathematica take componentwise.
    /// </remarks>
    [Trait("Area", "Convenience")]
    public sealed class FloorCeilTest
    {
        [Theory]
        [InlineData("floor(3/2)", 1)]
        [InlineData("floor(-3/2)", -2)]
        [InlineData("floor(-1/2)", -1)]
        [InlineData("floor(5/2)", 2)]
        [InlineData("floor(-5/2)", -3)]
        [InlineData("floor(2)", 2)]
        [InlineData("floor(-2)", -2)]
        [InlineData("ceil(3/2)", 2)]
        [InlineData("ceil(-3/2)", -1)]
        [InlineData("ceil(-1/2)", 0)]
        [InlineData("ceil(5/2)", 3)]
        [InlineData("ceil(-5/2)", -2)]
        [InlineData("ceil(2)", 2)]
        [InlineData("ceil(-2)", -2)]
        public void TheValueIsWhatSymPyGives(string input, int expected)
            => Assert.Equal(Entity.Number.Integer.Create(expected), input.ToEntity().Simplify());

        // Componentwise, so that floor of a real keeps its meaning when the imaginary part
        // happens to be zero.
        [Theory]
        [InlineData("floor(3/2 + 5/2 * i)", "1 + 2i")]
        [InlineData("ceil(3/2 + 5/2 * i)", "2 + 3i")]
        [InlineData("floor(-3/2 - 5/2 * i)", "-2 - 3i")]
        [InlineData("ceil(-3/2 - 5/2 * i)", "-1 - 2i")]
        public void AComplexArgumentIsTakenComponentwise(string input, string expected)
            => Assert.Equal(expected.ToEntity().EvalNumerical(), input.ToEntity().EvalNumerical());

        // Both produce an integer, and both leave one alone.
        [Theory]
        [InlineData("floor(floor(x))", "floor(x)")]
        [InlineData("ceil(ceil(x))", "ceil(x)")]
        [InlineData("floor(ceil(x))", "ceil(x)")]
        [InlineData("ceil(floor(x))", "floor(x)")]
        public void ApplyingItTwiceChangesNothing(string input, string expected)
            => Assert.Equal(expected.ToEntity(), input.ToEntity().Simplify());

        [Theory]
        [InlineData("floor(x)")]
        [InlineData("ceil(x)")]
        [InlineData("floor(x + y)")]
        [InlineData("ceil(sin(x))")]
        public void ASymbolicArgumentIsLeftAlone(string input)
            => Assert.Equal(input.ToEntity(), input.ToEntity().Simplify());

        // Flat between the integers and discontinuous at each of them, so the derivative is
        // zero where it exists and the condition says where that is. SymPy declines to
        // answer at all here; this library can say more, because it has Providedf.
        [Theory]
        [InlineData("floor(x)")]
        [InlineData("ceil(x)")]
        public void TheDerivativeIsZeroAwayFromTheIntegers(string input)
        {
            var derivative = input.ToEntity().Differentiate("x");
            var provided = Assert.IsType<Entity.Providedf>(derivative);
            Assert.Equal(Entity.Number.Integer.Create(0), provided.Expression);
        }

        /// <summary>
        /// The floor, the ceil and the round of a complex number are taken on each part, so
        /// floor(x + i) is floor(x) + i, and jumps at every integer x: there is no derivative
        /// there, though x + i is never an integer. Where a part does not move, it never
        /// crosses a jump.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2785">#2785</a>
        /// </summary>
        [Theory]
        [InlineData("floor(x + i)", "1", "NaN")]
        [InlineData("floor(x + i)", "-2", "NaN")]
        [InlineData("floor(x + i)", "1/2", "0")]
        [InlineData("ceil(i * x)", "1", "NaN")]
        [InlineData("ceil(i * x)", "1/3", "0")]
        [InlineData("round(x + i)", "1/2", "NaN")]
        [InlineData("round(x + i)", "1", "0")]
        [InlineData("floor((1/2 + 3/2 * i) * x)", "2/3", "NaN")]
        [InlineData("floor((1/2 + 3/2 * i) * x)", "2", "NaN")]
        [InlineData("floor((1/2 + 3/2 * i) * x)", "1/2", "0")]
        [InlineData("floor(x / (1 + i))", "2", "NaN")]
        [InlineData("floor(x / (1 + i))", "1", "0")]
        [InlineData("floor(x^2 + 1/2 * i)", "sqrt(2)", "NaN")]
        [InlineData("floor(x + i) + floor(-(x + i))", "1", "NaN")]
        [InlineData("x * floor(i * x + 1/2)", "1", "NaN")]
        [InlineData("x * floor(i * x + 1/2)", "1/2", "0")]
        public void ADerivativeOffTheRealLineHasNoneWhereEitherPartJumps(string input, string at, string expected)
            => Assert.Equal(expected.ToEntity().Evaled,
                input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled);

        /// <summary>
        /// A part constant on an interval crosses no jump there, even where it sits on one:
        /// arccos(x) is real on (-1, 1), x^x on x &gt; 0, and sqrt(x) + 1 is 1 plus an
        /// imaginary number where x &lt; 0, so each part that moves is the only one asked.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2785">#2785</a>
        /// </summary>
        [Theory]
        [InlineData("floor(arccos(x) + 2 * e)", "2/5", "0")]
        [InlineData("floor(arccos(x) + 2 * e)", "-7/10", "0")]
        [InlineData("floor(arccos(x) + 2 * e)", "-1", "NaN")]
        [InlineData("floor(x * arccos(x))", "2", "0")]
        [InlineData("floor(x ^ x)", "2/5", "0")]
        [InlineData("floor(x ^ x)", "13/10", "0")]
        [InlineData("floor(x ^ x)", "2", "NaN")]
        [InlineData("floor(sqrt(x) + 1)", "-2", "0")]
        [InlineData("floor(sqrt(x) + 1)", "-4", "NaN")]
        [InlineData("floor(cos(3/2) * sqrt(x))", "-3", "0")]
        [InlineData("floor(sqrt(x + i) ^ 2)", "2/5", "0")]
        [InlineData("floor(sqrt(x + i) ^ 2)", "2", "NaN")]
        [InlineData("arcsin(floor(ln(x)))", "2/5", "0")]
        [InlineData("arcsin(floor(ln(x)))", "-1", "NaN")]
        public void APartConstantOnAnIntervalDoesNotJumpThere(string input, string at, string expected)
            => Assert.Equal(expected.ToEntity().Evaled,
                input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled);

        /// <summary>
        /// Floors of one argument shifted by a whole number jump together, so
        /// floor(u + 1) - floor(u) is 1 and has a derivative where each floor jumps; and a
        /// floor whose part sits on a whole number it does not go below on either side does not
        /// jump there: x arccos(x) is -pi at -1, with an imaginary part 0 on the right and
        /// positive on the left. The expected values are mpmath's one-sided difference quotients,
        /// which agree; NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2785">#2785</a>
        /// </summary>
        [Theory]
        [InlineData("(floor(i * x + 1) - floor(i * x)) + (x + 2)", "1", 1.0, 0.0)]
        [InlineData("(floor(i * x + 1) - floor(i * x)) + (x + 2)", "-2", 1.0, 0.0)]
        [InlineData("(floor((x + i) + 1) - floor(x + i)) - ln(x)", "2", -0.5, 0.0)]
        [InlineData("(floor((x + i) + 1) - floor(x + i)) - ln(x)", "-3", 1.0 / 3, 0.0)]
        [InlineData("floor(sqrt(x) + 1) - floor(sqrt(x)) - (-x - 1)", "-1", 1.0, 0.0)]
        [InlineData("floor(sqrt(x) + 1) - floor(sqrt(x)) - (-x - 1)", "-4", 1.0, 0.0)]
        [InlineData("exp(x ^ 2 - 1) * exp(floor((x + i) + 1) - floor(x + i))", "1", 5.43656365691809, 0.0)]
        [InlineData("(sin(2 * cos(x)) / sin(cos(x))) / (floor(i * x + 1) - floor(i * x))", "1", 0.865696557915117, 0.0)]
        [InlineData("ceil(x + i + 2) - ceil(x + i) + x", "1", 1.0, 0.0)]
        [InlineData("floor(x * arccos(x)) / arctan(x ^ 5) * cosh(x ^ 3)", "-1", 7.05972942680103, 0.0)]
        [InlineData("floor(arccos(x) + 2 * e)", "1", 0.0, 0.0)]
        [InlineData("ceil(arccos(x))", "-1", 0.0, 0.0)]
        [InlineData("ceil(arccos(x))", "1", double.NaN, 0.0)]
        [InlineData("floor(i * x + 1) + floor(i * x)", "1", double.NaN, 0.0)]
        [InlineData("floor(x + 1/2) - floor(x)", "1", double.NaN, 0.0)]
        [InlineData("round(x + 1) - round(x)", "1/2", double.NaN, 0.0)]
        public void Issue2785_ADerivativeIsDeclinedOnlyWhereTheExpressionJumps(string input, string at, double re, double im)
        {
            var value = input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).EvalNumerical();
            if (double.IsNaN(re))
            {
                Assert.True(value.IsNaN, $"expected no derivative, got {value}");
                return;
            }
            Assert.False(value.IsNaN, "expected a derivative, got NaN");
            var number = (System.Numerics.Complex)value;
            Assert.True(System.Math.Abs(number.Real - re) < 1e-5 * (1 + System.Math.Abs(re)), $"{number}");
            Assert.True(System.Math.Abs(number.Imaginary - im) < 1e-5 * (1 + System.Math.Abs(im)), $"{number}");
        }

        /// <summary>
        /// An argument that is real where its steps hold it on one side of a bound, without being
        /// read as real: <c>sqrt(x floor(x))</c> is real where <c>x floor(x) &gt; 0</c>, and the
        /// cube root of a real is real everywhere. Its imaginary part is 0 there, a whole number it
        /// never leaves, and the derivative was NaN at every such point. The expected values are
        /// mpmath's; the jumps, at 1 and 2, keep no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2799">#2799</a>
        /// </summary>
        [Theory]
        [InlineData("ceil(sqrt(x * floor(x))) * x + x", "8/5", 3.0)]
        [InlineData("ceil(sqrt(x * floor(x))) * x + x", "-27/10", 4.0)]
        [InlineData("floor((x * floor(x) + x)^(1/3)) + x^2", "3/2", 3.0)]
        [InlineData("exp(floor(arccos(1 - x * floor(x)))) * x", "-11/20", 2.71828182845905)]
        [InlineData("ceil(arccos(1 - (x + 1) * floor(x / 2))) + cos(x)", "-13/10", 0.963558185417193)]
        [InlineData("sin(ceil((x^2 * floor(x))^(1/3))) + x", "-27/10", 1.0)]
        [InlineData("sin(ceil((x^2 * floor(x))^(1/3))) + x", "-11/20", 1.0)]
        [InlineData("ceil(sqrt(x * floor(x)))", "1", double.NaN)]
        [InlineData("ceil(sqrt(x * floor(x)))", "2", double.NaN)]
        public void Issue2799_AnArgumentRealBetweenItsStepsHasADerivativeThere(string input, string at, double expected)
        {
            var value = input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).EvalNumerical();
            if (double.IsNaN(expected))
            {
                Assert.True(value.IsNaN, $"expected no derivative, got {value}");
                return;
            }
            Assert.False(value.IsNaN, "expected a derivative, got NaN");
            var number = (System.Numerics.Complex)value;
            Assert.True(System.Math.Abs(number.Real - expected) < 1e-9 * (1 + System.Math.Abs(expected)), $"{number}");
            Assert.True(System.Math.Abs(number.Imaginary) < 1e-9, $"{number}");
        }

        /// <summary>
        /// The derivative is taken with the symbol in it, and has its value at a value of the symbol: for a real
        /// <c>a</c> the imaginary part of <c>a x</c> is 0 and does not move, so it does not jump, and the derivative
        /// was NaN at every real <c>a</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3136">#3136</a>
        /// </summary>
        [Theory]
        [InlineData("floor(a * x)", "13/10", "1/3", 0.0)]
        [InlineData("floor(a * x)", "2", "1/2", double.NaN)]
        [InlineData("floor(a * x)", "0", "1/2", 0.0)]
        [InlineData("floor(a * x)", "i", "1/2", 0.0)]
        [InlineData("floor(a * x)", "i", "1", double.NaN)]
        [InlineData("floor(a * x)", "2 + 3i", "1/3", double.NaN)]
        [InlineData("a * x - floor(a * x)", "13/10", "1/3", 1.3)]
        [InlineData("ceil(a * x + b)", "13/10", "1/3", 0.0)]
        [InlineData("round(a * x)", "3", "1/2", double.NaN)]
        [InlineData("round(a * x)", "3", "1/3", 0.0)]
        [InlineData("floor(x / a)", "13/10", "1/3", 0.0)]
        [InlineData("floor(x / a)", "1/2", "1", double.NaN)]
        [InlineData("floor(x / a)", "i", "1/3", 0.0)]
        [InlineData("floor(a * x ^ 2)", "-3i/4", "1/3", 0.0)]
        [InlineData("floor(sin(a * x))", "13/10", "1/3", 0.0)]
        [InlineData("floor(a * cos(x) + b * sin(x))", "13/10", "1/3", 0.0)]
        [InlineData("ceil(x ^ a)", "13/10", "1/3", 0.0)]
        [InlineData("ceil(x ^ a)", "2", "2", double.NaN)]
        public void Issue3136_AStepOfASymbolHasADerivativeAtAValueOfIt(string input, string a, string at, double expected)
        {
            var value = input.ToEntity().Differentiate("x").Substitute("a", a.ToEntity()).Substitute("b", "2/7".ToEntity())
                .Substitute("x", at.ToEntity()).EvalNumerical();
            if (double.IsNaN(expected))
            {
                Assert.True(value.IsNaN, $"expected no derivative, got {value}");
                return;
            }
            Assert.False(value.IsNaN, "expected a derivative, got NaN");
            Assert.True(System.Numerics.Complex.Abs((System.Numerics.Complex)value - expected) < 1e-12, $"{value}");
        }

        /// <summary>
        /// A step whose argument jumps without landing on one of the step's own jumps:
        /// <c>floor(x) + x/2</c> is 1/2 just below 1 and 3/2 at 1, so <c>floor(floor(x) + x/2)</c>
        /// goes from 0 to 1 there, and the derivative was 0 because 3/2 is not whole. The same for
        /// a sign, for a logarithm crossing its cut, and for arccot, whose range (-pi/2, pi/2] makes
        /// it jump at 0. A step constant on a piece is continuous there: sgn(x floor(x)) is 0 on
        /// (0, 1). Where the argument jumps and the step does not, it is constant around the point:
        /// floor(floor(x) / 3) is 0 on both sides of 1. The expected values are mpmath's.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2812">#2812</a>
        /// </summary>
        [Theory]
        [InlineData("floor(floor(x) + x / 2)", "1", double.NaN, 0.0)]
        [InlineData("round(x * floor(x))", "2", double.NaN, 0.0)]
        [InlineData("ceil(exp(x) + floor(x))", "3", double.NaN, 0.0)]
        [InlineData("sgn(floor(x) + x / 2 - 1)", "1", double.NaN, 0.0)]
        [InlineData("floor(x / 3 + sgn(x))", "0", double.NaN, 0.0)]
        [InlineData("floor(ln(-2 + i * x))", "0", double.NaN, 0.0)]
        [InlineData("x ^ 2 + floor(floor(x) + x / 2)", "3/2", 3.0, 0.0)]
        [InlineData("ceil(exp(x) + floor(x)) * x", "1/2", 2.0, 0.0)]
        [InlineData("sgn(floor(x) + x / 2 - 1)", "3/2", 0.0, 0.0)]
        [InlineData("floor(ln(-2 + i * x))", "1/2", 0.0, 0.0)]
        [InlineData("floor(arccotan(x))", "0", double.NaN, 0.0)]
        [InlineData("floor(arccotan(x))", "1/2", 0.0, 0.0)]
        [InlineData("sgn(sgn(x * floor(x)) - x) + x", "8/13", 1.0, 0.0)]
        [InlineData("floor(floor(x) / 3)", "1", 0.0, 0.0)]
        [InlineData("sgn(floor(x))", "3", 0.0, 0.0)]
        [InlineData("sgn(abs(round(x * floor(x))))", "23", 0.0, 0.0)]
        public void Issue2812_AStepHasNoDerivativeWhereItsArgumentJumps(string input, string at, double re, double im)
        {
            // No derivative is NaN, or left unevaluated where a one-sided limit is not found.
            if (double.IsNaN(re))
                Assert.False(input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled is Entity.Number { IsNaN: false });
            else
                Issue2785_ADerivativeIsDeclinedOnlyWhereTheExpressionJumps(input, at, re, im);
        }

        // An argument not known to be continuous anywhere is asked only its one-sided limits, which are -1 and 1 here:
        // iverson(x > 0) jumps at 0. https://github.com/asc-community/AngouriMath/issues/3162
        [Fact]
        public void Issue2812_AnArgumentNotKnownToBeContinuousIsAskedItsOneSidedLimits()
        {
            var derivative = "floor(x / 2 + iverson(x > 0))".ToEntity().Differentiate("x");
            Assert.Equal(MathS.NaN, derivative.Substitute("x", 0).Evaled);
            Assert.Equal(Entity.Number.Integer.Zero, derivative.Substitute("x", 1).Evaled);
        }

        // e ^ ln(t) is t and sqrt(t) ^ 2 is t on either side of the logarithm's cut, so neither
        // argument jumps and no one-sided limit is asked: at i/2, i x is -1/2 and moving x along
        // the real line moves the imaginary part of i x across 0, where floor jumps.
        [Theory]
        [InlineData("floor(exp(ln(i * x)))", "i/2")]
        [InlineData("floor(sqrt(x + i) ^ 2)", "1 - i")]
        public void Issue2812_AnArgumentThatOnlyPassesThroughACutDoesNotJump(string input, string jump)
        {
            var derivative = input.ToEntity().Differentiate("x");
            Assert.DoesNotContain(derivative.Nodes, node => node is Entity.Limitf);
            Assert.True(derivative.Substitute("x", jump.ToEntity()).Evaled is Entity.Number { IsNaN: true });
        }

        /// <summary>
        /// A function with a branch cut whose argument crosses the cut jumps there, and the
        /// derivative at that point was one side's: <c>exp(arctan(ln(x)))</c> at -1, where
        /// <c>ln(x) = i pi</c> crosses arctan's cut, was <c>0.5131 + 0.1756 i</c>, and
        /// <c>arcsin(ln(x)^2)</c> at -1, where <c>ln(x)^2</c> crosses the reals below -1, was
        /// <c>-0.6399</c>. So was arccot at 0, where its range (-pi/2, pi/2] makes it jump. Where the
        /// argument moves along the cut, or touches it from the side the function takes its value
        /// from, or the expression heals the jump, the derivative is kept: <c>ln(i x^2 - 2)</c>
        /// touches the negative reals from above at 0, the side <c>ln(-2) = ln(2) + i pi</c> is
        /// taken from, and <c>cos(sqrt(i x - 2))</c> is even in the root. Where it touches from
        /// the other side, the derivative is the other branch's: <c>ln(-i x^2 - 2)^2</c> is
        /// <c>(ln(-i x^2 - 2) - 2 pi i)^2</c> beside 0, and jumps at 0; <c>exp(ln(-i x^2 - 2))</c>
        /// does not. The expected values are mpmath's one-sided difference quotients, which agree;
        /// NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("exp(arctan(ln(x)))", "-1", double.NaN, 0.0)]
        [InlineData("arcsin(ln(x) ^ 2)", "-1", double.NaN, 0.0)]
        [InlineData("arccotan(x)", "0", double.NaN, 0.0)]
        [InlineData("sqrt(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("ln(-i * x ^ 2 - 2)", "0", double.NaN, 0.0)]
        [InlineData("arctan(x + 2 * i)", "0", double.NaN, 0.0)]
        [InlineData("x * sqrt(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("ln(-i * x ^ 2 - 2) ^ 2", "0", double.NaN, 0.0)]
        [InlineData("ln(i * x ^ 2 - 2)", "0", 0.0, 0.0)]
        [InlineData("arccotan(x ^ 2)", "0", 0.0, 0.0)]
        [InlineData("arctan(x ^ 2 + 2 * i)", "0", 0.0, 0.0)]
        [InlineData("arcsin(x ^ 2 + 2)", "1", 0.0, -0.707106781186548)]
        [InlineData("arctan(i * x)", "2", 0.0, -1.0 / 3)]
        [InlineData("arctan(ln(x))", "-3", 0.0240137744552882, 0.0216324371571158)]
        [InlineData("cos(sqrt(i * x - 2))", "0", 0.0, -0.684149436004295)]
        [InlineData("exp(ln(-i * x ^ 2 - 2))", "0", 0.0, 0.0)]
        public void Issue2819_AFunctionHasNoDerivativeWhereItsArgumentCrossesItsCut(string input, string at, double re, double im)
        {
            var value = MathS.Derivative(input.ToEntity(), "x").Substitute("x", at.ToEntity()).Evaled;
            if (double.IsNaN(re))
            {
                Assert.True(value is Entity.Number { IsNaN: true }, $"expected no derivative, got {value}");
                return;
            }
            var number = (System.Numerics.Complex)Assert.IsAssignableFrom<Entity.Number.Complex>(value);
            Assert.True(System.Math.Abs(number.Real - re) < 1e-9 * (1 + System.Math.Abs(re)), $"{number}");
            Assert.True(System.Math.Abs(number.Imaginary - im) < 1e-9 * (1 + System.Math.Abs(im)), $"{number}");
        }

        // The symbolic derivative is a function, and is as it was: right wherever the expression
        // is one branch around the point, and asked at a point only through the node above.
        [Fact]
        public void Issue2819_TheSymbolicDerivativeIsUnchanged()
            => Assert.DoesNotContain("arctan(ln(x))".ToEntity().Differentiate("x").Nodes,
                node => node is Entity.Piecewise or Entity.Derivativef);

        /// <summary>
        /// arccot, with range (-pi/2, pi/2], jumps by pi where a real argument crosses 0, on the
        /// real line, and the symbolic derivative put in at the point answered there: -1 for
        /// <c>arccot(x)</c> at 0, and pi/2 for <c>x arccot(x)</c>, whose sides have slopes -pi/2 and
        /// pi/2. Where the argument stays at or above 0, as <c>x^2</c> and <c>x^4</c> do, arccot stays
        /// at pi/2 and the derivative is kept; below, as <c>-x^2</c> does, it is -pi/2 on both sides
        /// and pi/2 at the point. An expression the same on both branches, <c>sin(2 arccot(x))</c>,
        /// which is <c>2 x / (1 + x^2)</c>, keeps it too, as does one that agrees with its other
        /// branch at the point in value and derivative, <c>x^2 arccot(x)</c> and
        /// <c>arccot(x^3)^2</c>, though not <c>arccot(x)^2</c>, whose sides have slopes pi and -pi;
        /// and a point off the real line. The expected values are mpmath's one-sided difference
        /// quotients, which agree; NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("arccotan(x)", "0", double.NaN, 0.0)]
        [InlineData("x * arccotan(x)", "0", double.NaN, 0.0)]
        [InlineData("arccotan(x ^ 3)", "0", double.NaN, 0.0)]
        [InlineData("arccotan(-x ^ 2)", "0", double.NaN, 0.0)]
        [InlineData("arccotan(sin(x))", "0", double.NaN, 0.0)]
        [InlineData("arccotan(x ^ 2 - 1)", "1", double.NaN, 0.0)]
        [InlineData("exp(i * arccotan(x))", "0", double.NaN, 0.0)]
        [InlineData("arccotan(x ^ 2)", "0", 0.0, 0.0)]
        [InlineData("arccotan(x ^ 4)", "0", 0.0, 0.0)]
        [InlineData("arccotan(x)", "1", -0.5, 0.0)]
        [InlineData("sin(2 * arccotan(x))", "0", 2.0, 0.0)]
        [InlineData("exp(2 * i * arccotan(x))", "0", 0.0, 2.0)]
        [InlineData("arccotan(x ^ 2 + 1)", "i", 0.0, -2.0)]
        [InlineData("x ^ 2 * arccotan(x)", "0", 0.0, 0.0)]
        [InlineData("arccotan(x ^ 3) ^ 2", "0", 0.0, 0.0)]
        [InlineData("arccotan(x) ^ 2", "0", double.NaN, 0.0)]
        [InlineData("arccotan(x) - arccotan(x ^ 3)", "0", -1.0, 0.0)]
        public void Issue2819_TheSymbolicDerivativeOfArccotAtAPointWhereItJumps(string input, string at, double re, double im)
            => AssertTheDerivative(input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled, re, im);

        /// <summary>
        /// A derivative taken first and the point put in after no longer knows it was one, and
        /// answered one side's derivative where a complex argument crosses a cut:
        /// <c>sqrt(i x - 2)</c> at 0 was <c>0.3536</c>, <c>ln(i x - 2)</c> was <c>-0.5 i</c>,
        /// <c>li(i x - 2)</c> was <c>0.3035 + 0.0670 i</c>. The symbolic derivative now says where it
        /// holds: off the cut, along it, touching it from the side the function takes its value
        /// from, or where the expression agrees with itself on the far side in value and
        /// derivative, as <c>cos(sqrt(i x - 2))</c> does everywhere and the two roots of arcosh do
        /// together. The expected values are mpmath's one-sided difference quotients, which agree;
        /// NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("sqrt(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("ln(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("ln(-i * x ^ 2 - 2)", "0", double.NaN, 0.0)]
        [InlineData("arctan(x + 2 * i)", "0", double.NaN, 0.0)]
        [InlineData("arccotan(x + i / 2)", "0", double.NaN, 0.0)]
        [InlineData("arccotan(i * x)", "0", double.NaN, 0.0)]
        [InlineData("x * sqrt(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("(i * x - 2) ^ (1/3)", "0", double.NaN, 0.0)]
        [InlineData("arcsin(i * x + 2)", "0", double.NaN, 0.0)]
        [InlineData("arcsec(i * x + 1/2)", "0", double.NaN, 0.0)]
        [InlineData("Ci(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("Ei(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("li(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("li(i * x + 1/2)", "0", double.NaN, 0.0)]
        [InlineData("lambertw(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("lambertw(1, i * x - 1/10)", "0", double.NaN, 0.0)]
        [InlineData("ln(i * x ^ 2 - 2)", "0", 0.0, 0.0)]
        [InlineData("arcsin(-i * x ^ 2 + 2)", "0", 0.0, 0.0)]
        [InlineData("lambertw(i * x ^ 2 - 2)", "0", 0.0, 0.0)]
        [InlineData("ln(i * x - 2)", "1", 0.2, -0.4)]
        [InlineData("arctan(ln(x))", "-3", 0.0240137744552882, 0.0216324371571158)]
        [InlineData("cos(sqrt(i * x - 2))", "0", 0.0, -0.684149436004295)]
        [InlineData("exp(ln(-i * x ^ 2 - 2))", "0", 0.0, 0.0)]
        [InlineData("sqrt(i * x - 2) ^ 2", "0", 0.0, 1.0)]
        [InlineData("exp(ln(x ^ 2 + i * x - 2 + sqrt(x ^ 2 + i * x - 1) * sqrt(x ^ 2 + i * x - 3)))", "0", 0.0, 2.15470053837925)]
        [InlineData("ln(x ^ 2 - 4 + sqrt(x ^ 2 - 3) * sqrt(x ^ 2 - 5))", "1/2", -0.27668578554643, 0.0)]
        public void Issue2819_TheSymbolicDerivativeWhereAComplexArgumentCrossesItsCut(string input, string at, double re, double im)
            => AssertTheDerivative(input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled, re, im);

        /// <summary>
        /// An argument that is not a polynomial, or is built of the variable and real numbers alone, was not
        /// read, and the derivative put in at a point where it crosses a cut was one side's:
        /// <c>exp(arctan(ln(x)))</c> at -1, where <c>ln(x) = i pi</c> crosses arctan's cut, was
        /// <c>0.5131 + 0.1756 i</c>; <c>arcsin(ln(x)^2)</c> at -1 was <c>-0.6399</c>; <c>ln(e^(i pi x))</c>
        /// at 1 was <c>i pi</c>. An argument that leaves the reals only above them, or only along an
        /// interval, keeps its derivative unconditioned, as arsinh's and <c>ln(ln(x))</c> do. The expected
        /// values are mpmath's one-sided difference quotients, which agree; NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("exp(arctan(ln(x)))", "-1", double.NaN, 0.0)]
        [InlineData("arcsin(ln(x) ^ 2)", "-1", double.NaN, 0.0)]
        [InlineData("ln(ln(x) ^ 2)", "-1", double.NaN, 0.0)]
        [InlineData("ln(e ^ (i * pi * x))", "1", double.NaN, 0.0)]
        [InlineData("sqrt(e ^ (i * pi * x))", "1", double.NaN, 0.0)]
        [InlineData("x * ln(e ^ (i * pi * x))", "1", double.NaN, 0.0)]
        [InlineData("ln(i * x - 2 + sqrt(i * x - 1) * sqrt(i * x - 3))", "0", double.NaN, 0.0)]
        [InlineData("exp(arctan(ln(x)))", "-3", 0.0728943126012424, 0.119118404489259)]
        [InlineData("ln(ln(x))", "1/2", -2.88539008177793, 0.0)]
        [InlineData("arsinh(x)", "1", 0.707106781186548, 0.0)]
        [InlineData("arctan(sqrt(x))", "-4", 0.0, 0.0833333333333333)]
        [InlineData("ln(sqrt(x) - 1)", "-1", -0.25, 0.25)]
        [InlineData("ln(x) ^ 2", "-1", 0.0, -6.28318530717959)]
        [InlineData("ln(e ^ (i * pi * x))", "1/2", 0.0, 3.14159265358979)]
        [InlineData("cos(sqrt(e ^ (i * pi * x)))", "1", 0.0, 1.84600171822066)]
        [InlineData("exp(ln(e ^ (i * pi * x)))", "1", 0.0, -3.14159265358979)]
        [InlineData("(x - 1) ^ 2 * ln(e ^ (i * pi * x))", "1", 0.0, 0.0)]
        public void Issue2819_TheSymbolicDerivativeWhereAnyArgumentCrossesItsCut(string input, string at, double re, double im)
            => AssertTheDerivative(input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled, re, im);

        // Where the argument leaves the reals only above them or along an interval, or through a root alone,
        // the derivative is as it was, with no condition on where the argument is.
        [Theory]
        [InlineData("ln(ln(x))")]
        [InlineData("sqrt(ln(x))")]
        [InlineData("arsinh(x)")]
        [InlineData("arcosh(x)")]
        [InlineData("arcsin(arsinh(x))")]
        [InlineData("arctan(sqrt(x))")]
        [InlineData("ln(sqrt(x) - 1)")]
        [InlineData("sqrt(i * x * sin(x))")]
        [InlineData("ln((1 + sqrt(x)^5 / sqrt(1 + x^5)) / (1 - sqrt(x)^5 / sqrt(1 + x^5)))")]
        public void Issue2819_AnArgumentThatCannotCrossItsCutIsNotConditioned(string input)
            => Assert.DoesNotContain(input.ToEntity().Differentiate("x").Nodes, node => node is Entity.Imf or Entity.Ref);

        /// <summary>
        /// An argument nested deeper than a function of a polynomial or of a real expression was not read, nor one
        /// of the variable and real numbers that meets the reals through a root, and the derivative put in where it
        /// crosses a cut was one side's: <c>arctan(ln(ln(x)))</c> at <c>1/e</c>, where <c>ln(ln(x)) = i pi</c> crosses
        /// arctan's cut, was <c>0.3065</c>; <c>ln(x^(3/2) - 1)</c> at 0, where <c>x^(3/2) - 1</c> arrives at -1 from
        /// below, was 0. The expected values are mpmath's one-sided difference quotients, which agree; NaN is no
        /// derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("arctan(ln(ln(x)))", "1/e", double.NaN, 0.0)]
        [InlineData("ln(e ^ (i * pi * sqrt(x)))", "1", double.NaN, 0.0)]
        [InlineData("arcsin(cos(ln(x)))", "-1", double.NaN, 0.0)]
        [InlineData("arcosh(ln(x) ^ 2)", "-1", double.NaN, 0.0)]
        [InlineData("ln(sqrt(e ^ (i * pi * x)) - 2)", "0", double.NaN, 0.0)]
        [InlineData("ln(x ^ (3/2) - 1)", "0", double.NaN, 0.0)]
        [InlineData("(-x ^ (3/2) - 1) ^ (1/3)", "0", double.NaN, 0.0)]
        [InlineData("Ei(x ^ (5/2) - 1)", "0", double.NaN, 0.0)]
        [InlineData("arcosh(x ^ (3/2))", "0", double.NaN, 0.0)]
        [InlineData("ln(-x ^ (3/2) - 1)", "0", 0.0, 0.0)]
        [InlineData("ln(x ^ (3/2) - 1)", "-1", -0.75, -0.75)]
        [InlineData("arctan(ln(ln(x)))", "1/2", 0.308849741159838, -0.0814216563470675)]
        [InlineData("sqrt(x ^ (3/2) - 1) ^ 2", "0", 0.0, 0.0)]
        [InlineData("ln(e ^ (i * pi * sqrt(x)))", "1/4", 0.0, 3.14159265358979)]
        public void Issue2819_TheSymbolicDerivativeWhereANestedOrRootArgumentCrossesItsCut(string input, string at, double re, double im)
            => AssertTheDerivative(input.ToEntity().Differentiate("x").Substitute("x", at.ToEntity()).Evaled, re, im);

        /// <summary>
        /// A nested argument whose whole condition was longer than the limit on one was not read, and the derivative
        /// put in where it crosses a cut was one side's: <c>x arcosh(ln(x)^2)</c> at -1 was <c>2.9800 + 2.5017 i</c>,
        /// where the right-hand difference quotient is of order 1e20. The condition is now cut down to what fits. The
        /// expected values are mpmath's one-sided difference quotients at 50 digits, which agree; NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("x arcosh(ln(x)^2)", "-1", double.NaN, 0.0)]
        [InlineData("arcosh(2 e^(i pi x))^2", "1", double.NaN, 0.0)]
        [InlineData("exp(lambertw(2 e^(i pi sqrt(x))))", "1", double.NaN, 0.0)]
        [InlineData("arcosh(ln(x^2 - 2)^2)", "1", double.NaN, 0.0)]
        [InlineData("arcosh(ln(x^2 - 2)^2)", "-1", double.NaN, 0.0)]
        [InlineData("x arcosh(ln(x)^2)", "-2", 3.165159939179497837, 2.0970772036195162109)]
        [InlineData("arcosh(2 e^(i pi x))^2", "1/3", -5.6156626719077746054, 8.9074237436248659181)]
        [InlineData("exp(lambertw(2 e^(i pi sqrt(x))))", "1/4", -3.1233457619188612223, 1.3792565467552486099)]
        [InlineData("arcosh(ln(x^2 - 2)^2)", "2", 0.0, -3.1613728791706230564)]
        [InlineData("arcosh(2 ln(x)^2 - 2) + x^2", "1/2", 20.640020100811165923, 0.0)]
        public void Issue2819_TheSymbolicDerivativeWhereANestedArgumentWithALongConditionCrossesItsCut(string input, string at, double re, double im)
        {
            var derivative = input.ToEntity().Differentiate("x");
            AssertTheDerivative(derivative.Substitute("x", at.ToEntity()).Evaled, re, im);
            AssertTheDerivative(derivative.Simplify().Substitute("x", at.ToEntity()).Evaled, re, im);
        }

        /// <summary>
        /// The derivative exists on the cut where the expression heals, or the argument moves along the cut or touches
        /// it from the side the function takes its value from, and was NaN where the condition that says so was longer
        /// than the limit on one, or the argument was read to the first derivative only. The expected values are
        /// mpmath's one-sided difference quotients at 100 digits, which agree; NaN is where the function jumps, or has a
        /// value at the point apart from both sides'.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("cos(arcosh(2 (e^(i x) + e^(-i x)) + 2))", "pi", 0.0, 0.0)]
        [InlineData("exp(arcosh(2 e^(i pi sqrt(x)) - 2))", "1", 0.0, -6.3862155943686827561)]
        [InlineData("x arcosh(i x sin(x) - 2)", "0", 1.3169578969248167086, 3.1415926535897932385)]
        [InlineData("x arcosh((1/2) (e^(i x) + e^(-i x)) - 2)", "pi", 1.7627471740390860505, 3.1415926535897932385)]
        [InlineData("ln(3 ln(e^(i x^2)) - 2) + x", "0", 1.0, 0.0)]
        [InlineData("arccotan(i ln(ln(x)))^2", "2", 0.64061028228026489298, -2.6178388717317750394)]
        [InlineData("arcosh(2 e^(i pi sqrt(x)) - 2)", "1", double.NaN, 0.0)]
        [InlineData("arcosh(-i x sin(x) - 2) + x", "0", double.NaN, 0.0)]
        [InlineData("ln(-3 ln(e^(i x^2)) - 2) + x", "0", double.NaN, 0.0)]
        [InlineData("cosh(arcsec((1/2) e^(i pi sqrt(x))))", "4", 0.0, 0.87783866543653289589)]
        [InlineData("arcosh(ln(x)^2)", "-1", double.NaN, 0.0)]
        [InlineData("arccos(4 e^(i pi x) - 1)^2 + arccos(4 e^(i pi x) - 1) (abs(x + 2) - (x + 2))", "-4", double.NaN, 0.0)]
        [InlineData("arccos(2 + i sin(pi x))^2 + arccos(2 + i sin(pi x)) (abs(x + 2) - (x + 2))", "-3", double.NaN, 0.0)]
        [InlineData("cosh(arcosh(-2 e^(i pi sqrt(x)) - 2))", "1", 0.0, 3.1415926535897932385)]
        [InlineData("cos(arccotan(-2 e^(i x sin(x)) + 2))", "0", 0.0, 0.0)]
        [InlineData("cosh(arcsec(-e^(i pi x) + 1/2))", "2", double.NaN, 0.0)]
        [InlineData("cosh(arcsec(-e^(i pi x) + 1/2))", "1", 0.0, 1.7680000510507022318)]
        public void Issue2819_TheSymbolicDerivativeWhereANestedArgumentMeetsItsCutAndNothingJumps(string input, string at, double re, double im)
        {
            var derivative = input.ToEntity().Differentiate("x");
            AssertTheDerivative(derivative.Substitute("x", at.ToEntity()).Evaled, re, im);
            AssertTheDerivative(derivative.Simplify().Substitute("x", at.ToEntity()).Evaled, re, im);
        }

        /// <summary>
        /// Where the argument touches its cut from the far side, the function takes its other branch on both sides, and
        /// multiplied by a factor that is 0 there it has a derivative, the other branch's, which no condition on the
        /// rules' says: it is a case of its own. The expected values are mpmath's one-sided difference quotients at 100
        /// digits; NaN is where they differ, or the factor is not 0 and the value at the point is apart from both sides'.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("x sqrt(-i x sin(x) - 2)", "0", 0.0, -1.4142135623730950488)]
        [InlineData("x sqrt(-i x sin(x) - 2)", "1", 0.75114116897307160925, -1.5366992592544612769)]
        [InlineData("x ln(-i x^2 - 2)", "0", 0.69314718055994530942, -3.1415926535897932385)]
        [InlineData("(x^2 - 1) arcosh(-i (x - 1)^2 - 2)", "1", 2.6339157938496334173, -6.2831853071795864769)]
        [InlineData("(x^2 - 1) arcosh(-i (x - 1)^2 - 2)", "-1", -4.3971460558418715653, 4.049333073516038281)]
        [InlineData("x / sqrt(-i x^2 - 2) + 3 x", "0", 3.0, 0.7071067811865475244)]
        [InlineData("cos(x artanh(-i x sin(x) + 2)) + x artanh(-i x sin(x) + 2)", "0", 0.5493061443340548457, -1.5707963267948966192)]
        [InlineData("x ln(-i x^3 - 2)", "0", double.NaN, 0.0)]
        [InlineData("(x - 1) ln(-i x^2 - 2)", "0", double.NaN, 0.0)]
        public void Issue2819_TheSymbolicDerivativeWhereAFactorIsZeroAndTheArgumentTouchesItsCutFromTheFarSide(string input, string at, double re, double im)
        {
            var derivative = input.ToEntity().Differentiate("x");
            AssertTheDerivative(derivative.Substitute("x", at.ToEntity()).Evaled, re, im);
            AssertTheDerivative(derivative.Simplify().Substitute("x", at.ToEntity()).Evaled, re, im);
        }

        // The case at the point is a function and not its value there, so that differentiating it again does not give 0:
        // x ln(-i x^2 - 2) + x^2 is x^2 plus an odd function near 0, and its second derivative there is 2. NaN, not
        // answered, is allowed.
        [Fact]
        public void Issue2819_TheCaseWhereAFactorIsZeroIsNotAConstant()
        {
            var second = "x ln(-i x^2 - 2) + x^2".ToEntity().Differentiate("x").Differentiate("x").Substitute("x", 0).Evaled;
            if (second is not Entity.Number { IsNaN: true })
                AssertTheDerivative(second, 2.0, 0.0);
        }

        // A root's base, real, passes 0 where the root arrives at the reals from off them; where that is from
        // above, ln takes its value from that side, and where the power is whole the root is gone.
        [Theory]
        [InlineData("ln(sqrt(x) - 2)")]
        [InlineData("arsinh(x ^ (5/2))")]
        [InlineData("ln((x ^ (5/2)) ^ 2 - 2)")]
        public void Issue2819_ARootThatArrivesFromTheSideTheFunctionTakesIsNotConditioned(string input)
            => Assert.DoesNotContain(input.ToEntity().Differentiate("x").Nodes, node => node is Entity.Imf or Entity.Ref);

        /// <summary>
        /// Whether an expression is the same with arccot moved across its jump was read at four points, which can all be
        /// past a corner it has elsewhere: past -2, <c>sin(2 w) + w (abs(x + 2) - (x + 2))</c> is <c>sin(2 w)</c>, and at
        /// -3 it jumps from -pi to pi with <c>w = arccotan(x + 3)</c>, where the derivative was -pi. So was whether an
        /// argument is on its cut's line: <c>ln(-2 e^(i (abs(x + 2) - (x + 2)) (x + 3)^2))</c> at -3 is apart from both its
        /// sides, where it was 0. The expected values are mpmath's one-sided difference quotients; NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3100">#3100</a>
        /// </summary>
        [Theory]
        [InlineData("sin(2 arccotan(x + 3)) + arccotan(x + 3) (abs(x + 2) - (x + 2))", "-3", double.NaN, 0.0)]
        [InlineData("arccotan(x + 3) (sgn(x + 2) - 1)", "-3", double.NaN, 0.0)]
        [InlineData("sin(2 arccotan(x + 3)) + arccotan(x + 3) floor((x + 2) / 100)", "-3", double.NaN, 0.0)]
        [InlineData("arccotan(x + 3) (sgn(x + 2) + 1)", "-3", 0.0, 0.0)]
        [InlineData("sin(arccotan(x + 3) (sgn(x + 2) + 3))", "-3", 2.0, 0.0)]
        [InlineData("sin(2 arccotan(x + 3))", "-3", 2.0, 0.0)]
        [InlineData("arccotan(x)", "0", double.NaN, 0.0)]
        [InlineData("x arccotan(x)", "0", double.NaN, 0.0)]
        [InlineData("ln(-2 e^(i (abs(x + 2) - (x + 2)) (x + 3)^2))", "-3", double.NaN, 0.0)]
        [InlineData("ln(-2 e^(-i (abs(x + 2) - (x + 2)) (x + 3)^2))", "-3", 0.0, 0.0)]
        [InlineData("ln(-2 e^((x + 3)^2 ln(x + 2)))", "-3", double.NaN, 0.0)]
        [InlineData("ln(-2 e^(-i (sgn(x + 2) - 1) (x + 3)^2))", "-3", double.NaN, 0.0)]
        [InlineData("ln(e^(i abs(x)) + e^(-i abs(x)) - 3)", "1", 0.876808384508091, 0.0)]
        public void Issue3100_TheSymbolicDerivativeBesideACornerElsewhere(string input, string at, double re, double im)
        {
            var derivative = input.ToEntity().Differentiate("x");
            AssertTheDerivative(derivative.Substitute("x", at.ToEntity()).Evaled, re, im);
            AssertTheDerivative(derivative.Simplify().Substitute("x", at.ToEntity()).Evaled, re, im);
        }

        /// <summary>
        /// Two jumps that had no condition: an argument with a root of a negative number in it and no logarithm, which
        /// <c>sqrt(x + 2) (x + 3) - 2</c> crosses the negative reals with at -3, and arccot of a real argument beside another
        /// one, <c>arccotan(x + 3) + arccotan(x^3 + 27)</c>, from -pi to pi there. Where the jumps of two arccots cancel, as in
        /// <c>arccotan(x) - arccotan(2 x)</c>, the derivative is kept. The expected values are mpmath's one-sided difference
        /// quotients; NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3103">#3103</a>
        /// </summary>
        [Theory]
        [InlineData("ln(-2 e^(sqrt(x + 2) (x + 3)^2))", "-3", double.NaN, 0.0)]
        [InlineData("ln(-2 e^(-sqrt(x + 2) (x + 3)^2))", "-3", 0.0, 0.0)]
        [InlineData("ln(sqrt(x + 2) (x + 3) - 2)", "-3", double.NaN, 0.0)]
        [InlineData("ln(sqrt(x + 2) (x + 3) + 2)", "-3", 0.0, 0.5)]
        [InlineData("cos(sqrt(sqrt(x + 2) (x + 3) - 4))", "-3", 0.0, -0.9067151019617547)]
        [InlineData("arccotan(x + 3) + arccotan(x^3 + 27)", "-3", double.NaN, 0.0)]
        [InlineData("arccotan(x) + arccotan(x + 1)", "0", double.NaN, 0.0)]
        [InlineData("arccotan(x) + arccotan(x + 1)", "1", -0.7, 0.0)]
        [InlineData("arccotan(x) + arccotan(-x)", "0", double.NaN, 0.0)]
        [InlineData("arccotan(x) - arccotan(2 x)", "0", 1.0, 0.0)]
        [InlineData("arccotan(3 x + 3) - arccotan(x + 1) + arccotan(x)", "-1", -2.5, 0.0)]
        [InlineData("arccotan(x ^ 3) - arccotan(x)", "0", 1.0, 0.0)]
        [InlineData("arccotan(sin(x)) - arccotan(x)", "0", 0.0, 0.0)]
        [InlineData("arccotan(x) ^ 2 - arccotan(2 x) ^ 2", "0", double.NaN, 0.0)]
        [InlineData("sin(2 arccotan(x)) + arccotan(x - 1)", "0", 1.5, 0.0)]
        public void Issue3103_TheSymbolicDerivativeWhereARootOrTwoArccotangentsJump(string input, string at, double re, double im)
        {
            var derivative = input.ToEntity().Differentiate("x");
            AssertTheDerivative(derivative.Substitute("x", at.ToEntity()).Evaled, re, im);
            AssertTheDerivative(derivative.Simplify().Substitute("x", at.ToEntity()).Evaled, re, im);
        }

        // Real, on one side of the reals, or of one phase between its zeros: none of these arguments crosses a cut.
        [Theory]
        [InlineData("sqrt(x^2 - 1)")]
        [InlineData("x ^ (1/3)")]
        [InlineData("arcosh(x)")]
        [InlineData("arsinh(sqrt(x))")]
        [InlineData("arsinh(x sqrt(x + 1))")]
        [InlineData("sqrt(1 - sqrt(x))")]
        [InlineData("ln(x sqrt(x - 1))")]
        [InlineData("sqrt(x sqrt(x + 1))")]
        [InlineData("arctan(x sqrt(x - 1))")]
        [InlineData("arctan(sqrt(x) (1 - x^2) ^ (-1/4) / sqrt(-sqrt(-9)))")]
        [InlineData("arcsin(x / sqrt(x^2 + 1))")]
        [InlineData("ln(2 sqrt(x^2 + x + 1) + 2 x + 1)")]
        [InlineData("arccotan(x) - arccotan(2 x)")]
        public void Issue3103_ARootOrAPairThatCannotJumpIsNotConditioned(string input)
            => Assert.DoesNotContain(input.ToEntity().Differentiate("x").Nodes, node => node is Entity.Imf or Entity.Ref or Entity.Equalsf { Left: Entity.Variable });

        private static void AssertTheDerivative(Entity value, double re, double im)
        {
            if (double.IsNaN(re))
            {
                Assert.True(value is Entity.Number { IsNaN: true }, $"expected no derivative, got {value}");
                return;
            }
            var number = (System.Numerics.Complex)Assert.IsAssignableFrom<Entity.Number.Complex>(value);
            Assert.True(System.Math.Abs(number.Real - re) < 1e-9 * (1 + System.Math.Abs(re)), $"{number}");
            Assert.True(System.Math.Abs(number.Imaginary - im) < 1e-9 * (1 + System.Math.Abs(im)), $"{number}");
        }

        /// <summary>
        /// li and LambertW have cuts as the other functions do: li(t) = Ei(ln t) takes ln's from
        /// above, <c>li(-2) = 0.0355 + 3.7352 i</c> and <c>0.0355 - 3.7352 i</c> just below, and is
        /// real on (0, 1), taking neither side; the principal branch of LambertW has its cut on
        /// (-oo, -1/e), <c>W(-1) = -0.3181 + 1.3372 i</c> and <c>-0.3181 - 1.3372 i</c> just below, and
        /// below its cut each branch is the next one down. Where the argument crosses, the derivative
        /// was the side's whose value the function takes: <c>li(i x - 2)</c> at 0 was
        /// <c>0.3035 + 0.0670 i</c>. The expected values are mpmath's one-sided difference
        /// quotients, which agree; NaN is no derivative.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("li(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("lambertw(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("lambertw(-1, i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("lambertw(1, i * x - 1/10)", "0", double.NaN, 0.0)]
        [InlineData("lambertw(-i * x ^ 2 - 2)", "0", double.NaN, 0.0)]
        [InlineData("lambertw(i * x ^ 2 - 2)", "0", 0.0, 0.0)]
        [InlineData("li(x - 2)", "0", 0.0669703705754215, -0.303533838279437)]
        [InlineData("lambertw(x - 2)", "0", -0.359600955376457, -0.200358771469352)]
        [InlineData("floor(li(x))", "3", 0.0, 0.0)]
        [InlineData("floor(lambertw(-1, x))", "-1/10", 0.0, 0.0)]
        public void Issue2819_LiAndLambertWHaveCuts(string input, string at, double re, double im)
            => AssertTheDerivative(MathS.Derivative(input.ToEntity(), "x").Substitute("x", at.ToEntity()).Evaled, re, im);

        // li on (0, 1) takes neither side's value, as Ei on the negative reals does, and where its
        // argument crosses there the derivative is left unevaluated: it was -1.4427 i.
        [Fact]
        public void Issue2819_LiAcrossZeroToOneIsNotAnswered()
            => Assert.False(MathS.Derivative("li(i * x + 1/2)".ToEntity(), "x").Substitute("x", 0).Evaled is Entity.Number);

        /// <summary>
        /// A name besides the variable in an argument on a cut decides whether it crosses:
        /// <c>ln(a x + i)</c> at 1 is <c>ln(-1)</c> for <c>a = -1 - i</c>, where it crosses, and the
        /// rules' <c>a / (a + i)</c> was the left side's derivative there. Left unevaluated, the
        /// derivative is decided once <c>a</c> is put in. Where the name does not decide it, as outside
        /// the argument, it is read as before: <c>a + ln(i x - 2)</c> jumps by <c>2 pi i</c> at 0 whatever
        /// <c>a</c> is, and was <c>-i/2</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("ln(a * x + i)", "1", "-1 - i", double.NaN, 0.0)]
        [InlineData("ln(a * x + i)", "1", "2", 0.8, -0.4)]
        [InlineData("sqrt(a * x ^ 2 - 2)", "0", "-i", double.NaN, 0.0)]
        [InlineData("sqrt(a * x ^ 2 - 2)", "0", "i", 0.0, 0.0)]
        public void Issue2819_ANameThatDecidesTheCrossingLeavesItUnevaluated(string input, string at, string a, double re, double im)
        {
            var atThePoint = MathS.Derivative(input.ToEntity(), "x").Substitute("x", at.ToEntity()).Evaled;
            Assert.Contains(atThePoint.Nodes, node => node is Entity.Derivativef);
            AssertTheDerivative(atThePoint.Substitute("a", a.ToEntity()).Evaled, re, im);
        }

        [Fact]
        public void Issue2819_ANameOutsideTheArgumentDecidesNothing()
            => AssertTheDerivative(MathS.Derivative("a + ln(i * x - 2)".ToEntity(), "x").Substitute("x", 0).Evaled, double.NaN, 0.0);

        /// <summary>
        /// Where the argument is on the cut only for values of the name that keep it moving along
        /// the cut, the rules' derivative holds whatever the name is, and is kept: <c>a x</c> at -1
        /// is a real multiple of its value there, and <c>a x - 2</c> at 1 is on the negative reals only
        /// for a real <c>a</c>. Under a <c>provided</c>, what it says is known.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("ln(a * x)", "-1", "2", -1.0, 0.0)]
        [InlineData("arccotan(a * x)", "-1", "1/2", -0.4, 0.0)]
        [InlineData("ln(a * x - 2)", "1", "1", -1.0, 0.0)]
        [InlineData("ln(a * x ^ 2 - 2) provided a > 0", "0", "3", 0.0, 0.0)]
        public void Issue2819_ANameThatKeepsItAlongTheCutKeepsTheDerivative(string input, string at, string a, double re, double im)
        {
            var atThePoint = MathS.Derivative(input.ToEntity(), "x").Substitute("x", at.ToEntity()).Evaled;
            Assert.DoesNotContain(atThePoint.Nodes, node => node is Entity.Derivativef);
            AssertTheDerivative(atThePoint.Substitute("a", a.ToEntity()).Evaled, re, im);
        }

        /// <summary>
        /// The same for an argument that is a function of something the name keeps on a line
        /// through 0, where the function is on the cut only where that is on the line:
        /// <c>arcosh(a x)</c> is <c>ln(u + sqrt(u + 1) sqrt(u - 1))</c> with <c>u = a x</c>, whose
        /// logarithm is on its cut only where <c>u = (v^2 + 1) / (2 v)</c> for a real <c>v</c>, and
        /// <c>a x</c> at -1 is real only for a real <c>a</c>, which keeps it real. And for functions
        /// that take their branches together and an expression the same on every branch:
        /// <c>exp(arcosh(a x - 2))</c> at 0, whose roots are on their cuts whatever <c>a</c> is and
        /// cross them for <c>a</c> not real. The rules' derivative is kept, and was unevaluated before
        /// this; at <c>a = 2</c> each argument moves along its cut. The expected values are mpmath's
        /// one-sided difference quotients, which agree.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("arsinh(a * x)", "-1", "2", 0.894427190999916, 0.0)]
        [InlineData("arsinh(a * x)", "-1", "1 + i", 0.920442065259926, 0.217286896751640)]
        [InlineData("arcosh(a * x)", "-1", "2", -1.15470053837925, 0.0)]
        [InlineData("arcosh(a * x)", "-1", "i", -0.707106781186548, 0.0)]
        [InlineData("artanh(a * x)", "-1", "2", -0.666666666666667, 0.0)]
        [InlineData("exp(artanh(a * x))", "-1", "2", 0.0, -0.384900179459751)]
        [InlineData("exp(arcosh(a * x))", "-1", "2", 4.30940107675850, 0.0)]
        [InlineData("exp(arcosh(a * x - 2))", "0", "i", 0.0, 2.15470053837925)]
        [InlineData("exp(arcosh(a * x - 2))", "0", "2", 4.30940107675850, 0.0)]
        [InlineData("exp(arcosh(a * x ^ 2 - 2))", "0", "1 + i", 0.0, 0.0)]
        [InlineData("exp(arcosh(a * x - 2 - a))", "1", "1 + i", 2.15470053837925, 2.15470053837925)]
        public void Issue2819_ANameThatKeepsAFunctionOfItAlongTheCutKeepsTheDerivative(string input, string at, string a, double re, double im)
        {
            var atThePoint = MathS.Derivative(input.ToEntity(), "x").Substitute("x", at.ToEntity()).Evaled;
            Assert.DoesNotContain(atThePoint.Nodes, node => node is Entity.Derivativef);
            AssertTheDerivative(atThePoint.Substitute("a", a.ToEntity()).Evaled, re, im);
        }

        /// <summary>
        /// A point off the real line is read along the real line through it: <c>x^2 - 4</c> is real
        /// for real <c>x</c>, but at <c>i</c> it is -5 and moves across the negative reals, and
        /// <c>sqrt(x^2 - 4)</c> was <c>0.4472</c> there. More than one function on its cut is read on
        /// each side: <c>arcosh(i x - 2)</c> is <c>ln(u + sqrt(u + 1) sqrt(u - 1))</c>, all three on
        /// their cuts at 0, the roots changing sign together, and the logarithm jumping by
        /// <c>2 pi i</c>, which the exponential heals.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        [Theory]
        [InlineData("sqrt(x ^ 2 - 4)", "i", double.NaN, 0.0)]
        [InlineData("sqrt(x ^ 2 + 4)", "i", 0.0, 0.577350269189626)]
        [InlineData("arcosh(i * x - 2)", "0", double.NaN, 0.0)]
        [InlineData("exp(arcosh(i * x - 2))", "0", 0.0, 2.15470053837925)]
        public void Issue2819_APointOffTheRealLineAndSeveralCuts(string input, string at, double re, double im)
            => AssertTheDerivative(MathS.Derivative(input.ToEntity(), "x").Substitute("x", at.ToEntity()).Evaled, re, im);

        // Printed as before where the argument is real.
        [Theory]
        [InlineData("floor(x)", "0 provided not x in ZZ")]
        [InlineData("round(x)", "0 provided not x - 1/2 in ZZ")]
        [InlineData("floor(x + i)", "0 provided not x in ZZ")]
        public void TheConditionIsOnTheMovingParts(string input, string expected)
            => Assert.Equal(expected.ToEntity().Simplify(), input.ToEntity().Differentiate("x").Simplify());

        [Theory]
        [InlineData("floor(x)", @"\left\lfloor{x}\right\rfloor")]
        [InlineData("ceil(x)", @"\left\lceil{x}\right\rceil")]
        public void TheLatexIsTheUsualBrackets(string input, string expected)
            => Assert.Equal(expected, input.ToEntity().Latexize());

        // Stringize prints the short spelling, and SymPy's `ceiling` is accepted on the way
        // in so that an expression copied from there parses.
        [Theory]
        [InlineData("floor(x)", "floor(x)")]
        [InlineData("ceil(x)", "ceil(x)")]
        [InlineData("ceiling(x)", "ceil(x)")]
        public void ItPrintsTheShortSpellingAndParsesBoth(string input, string expected)
            => Assert.Equal(expected, input.ToEntity().Stringize());

        [Theory]
        [InlineData("floor(x)")]
        [InlineData("ceil(x)")]
        [InlineData("floor(x) + ceil(y)")]
        public void ThePrintedFormParsesBackToTheSameExpression(string input)
            => Assert.Equal(input.ToEntity(), input.ToEntity().Stringize().ToEntity());

        [Theory]
        [InlineData("floor(x)", "7/2", 3)]
        [InlineData("ceil(x)", "7/2", 4)]
        [InlineData("floor(x)", "-7/2", -4)]
        [InlineData("ceil(x)", "-7/2", -3)]
        public void SubstitutingReachesTheValue(string input, string at, int expected)
            => Assert.Equal(Entity.Number.Integer.Create(expected),
                input.ToEntity().Substitute("x", at.ToEntity()).Simplify());

        /// <summary>
        /// <c>floor(x) = 3</c> holds on the whole of <c>[3, 4)</c>, so the inverse is a
        /// parameter over that interval rather than a point. What it must not do is invent a
        /// single root.
        /// </summary>
        [Fact]
        public void SolvingGivesTheWholeIntervalAndNotAPoint()
        {
            var solutions = "floor(x) - 3 = 0".ToEntity().Solve("x");
            Assert.NotNull(solutions);
            var conditions = solutions!.Nodes.OfType<Entity.Providedf>().ToList();
            Assert.NotEmpty(conditions);

            // Every point of [3, 4) is a solution, and 4 is not.
            foreach (var point in new[] { "3", "3.5", "39/10" })
                Assert.Equal(Entity.Number.Integer.Create(3),
                    $"floor({point})".ToEntity().Simplify());
            Assert.Equal(Entity.Number.Integer.Create(4), "floor(4)".ToEntity().Simplify());
        }

        /// <summary>
        /// Over the complex numbers <c>floor</c>, <c>ceil</c> and <c>round</c> are taken componentwise and
        /// take the values <c>m + n i</c>, so <c>floor(x) = 2 + i</c> has the roots <c>2 + i + t + i s</c>
        /// for <c>t</c> and <c>s</c> in <c>[0, 1)</c>, and not none.
        /// https://github.com/asc-community/AngouriMath/issues/3085
        /// </summary>
        [Theory]
        [InlineData("floor(x)", "2 + i", 1, "0", "9/10")]
        [InlineData("floor(x)", "-3i", 1, "0", "9/10")]
        [InlineData("ceil(x)", "2 + i", 1, "0", "9/10")]
        [InlineData("round(x)", "2 + i", 1, "-2/5", "2/5")]
        [InlineData("floor(2x + 1)", "3 - 2i", 1, "0", "9/10")]
        [InlineData("round(x^2)", "1 + i", 2, "-2/5", "2/5")]
        [InlineData("floor(x)", "sqrt(-4)", 1, "0", "9/10")]
        public void Issue3085_AWholeNumberOffTheRealLineHasASquareOfRoots(string function, string value, int families, string low, string high)
        {
            var solutions = Assert.IsType<Entity.Set.FiniteSet>($"{function} = {value}".ToEntity().Solve("x"));
            Assert.Equal(families, solutions.Count);
            foreach (var solution in solutions)
            {
                Assert.Equal(2, solution.Vars.Count);
                foreach (var t in new[] { low, "1/7", high })
                    foreach (var s in new[] { low, "1/7", high })
                    {
                        var root = solution.Substitute("t_1", t).Substitute("s_1", s).Evaled;
                        Assert.Equal(value.ToEntity().Evaled, function.ToEntity().Substitute("x", root).Evaled);
                    }
                // Outside the square the family has no member. A side is in that of a rounding where the part is even:
                // round(3/2 + i) is 2 + i. https://github.com/asc-community/AngouriMath/issues/3188
                foreach (var (t, s) in new[] { ("1", "0"), ("0", "1"), ("-1/2", "0"), ("0", "-1/2"), ("i/3", "0") })
                {
                    var member = solution.Substitute("t_1", t).Substitute("s_1", s).Evaled;
                    if ((function, value, t) is ("round(x)", "2 + i", "-1/2"))
                    {
                        Assert.Equal("3/2 + i".ToEntity().Evaled, member);
                        Assert.Equal(value.ToEntity().Evaled, function.ToEntity().Substitute("x", member).Evaled);
                    }
                    else
                        Assert.True(member.IsNaN);
                }
            }
        }

        /// <summary>A value that is not whole in both parts is still taken nowhere, and over the reals one off the real line is not.</summary>
        [Theory]
        [InlineData("floor(x) = 1/2 + i", false)]
        [InlineData("ceil(x) = 2 + i/2", false)]
        [InlineData("round(x) = 1/2", false)]
        [InlineData("floor(x) = 2 + i", true)]
        [InlineData("floor(arcsin(x)) = 5 + i", true)]
        public void Issue3085_AValueThatIsNotTakenHasNoRoot(string equation, bool overTheReals)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            Assert.Empty(Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x")));
        }

        /// <summary>
        /// An infinity is its own floor and its own ceil, and NaN propagates —
        /// <a href="https://github.com/asc-community/AngouriMath/issues/830">#830</a>.
        /// </summary>
        /// <remarks>
        /// These used to throw <see cref="System.OverflowException"/> ("Value is infinity or
        /// NaN") out of evaluation, from the <c>EInteger</c> conversion. An internal exception
        /// from the numeric library is not one a caller has any reason to expect, and the
        /// neighbours do not do it: <c>abs(+oo)</c> is <c>+oo</c> and <c>abs(0/0)</c> is NaN.
        /// </remarks>
        [Theory]
        [InlineData("floor(+oo)", "+oo")]
        [InlineData("ceil(+oo)", "+oo")]
        [InlineData("floor(-oo)", "-oo")]
        [InlineData("ceil(-oo)", "-oo")]
        public void AnInfiniteArgumentIsItsOwnFloorAndCeil(string input, string expected)
        {
            Assert.Equal(expected.ToEntity().Evaled, input.ToEntity().Evaled);
            Assert.Equal(expected.ToEntity().Evaled, input.ToEntity().Simplify().Evaled);
        }

        [Theory]
        [InlineData("floor(0/0)")]
        [InlineData("ceil(0/0)")]
        public void AnUndefinedArgumentStaysUndefined(string input)
            => Assert.True(input.ToEntity().Evaled.IsNaN);

        /// <summary>
        /// A limit over <c>floor</c> or <c>ceil</c> terminates —
        /// <a href="https://github.com/asc-community/AngouriMath/issues/829">#829</a>.
        /// </summary>
        /// <remarks>
        /// Every one of these used to overflow the stack, because the nodes inherited a default
        /// <c>ComputeLimitDivideEtImpera</c> that returns an unevaluated limit of the very node
        /// being asked about, and evaluating that computes it again. That kills the process
        /// rather than raising anything, so this test cannot assert an exception — it asserts
        /// that an answer arrives at all, which a regression would turn into a dead test run
        /// rather than a silent pass. It is the same fault
        /// <a href="https://github.com/asc-community/AngouriMath/issues/704">#704</a> fixed on
        /// <c>signum</c>.
        /// </remarks>
        [Theory]
        [InlineData("floor(x)", "0")]
        [InlineData("floor(x)", "2")]
        [InlineData("floor(x)", "1/2")]
        [InlineData("floor(x)", "+oo")]
        [InlineData("floor(x)", "-oo")]
        [InlineData("ceil(x)", "0")]
        [InlineData("ceil(x)", "3/2")]
        [InlineData("ceil(x)", "+oo")]
        [InlineData("floor(cos(x))", "0")]
        public void TakingALimitTerminates(string input, string destination)
        {
            var task = System.Threading.Tasks.Task.Run(
                () => input.ToEntity().Limit("x", destination.ToEntity()));
            Assert.True(task.Wait(LimitTermination.Guard),
                $"limit({input}, x, {destination}) did not finish");
            Assert.NotNull(task.Result);
        }

        /// <summary>
        /// Between two consecutive integers the function is constant, so the limit is that
        /// constant — including at the infinities, where the floor of an infinity is itself.
        /// </summary>
        [Theory]
        [InlineData("floor(x)", "1/2", "0")]
        [InlineData("floor(x)", "3/2", "1")]
        [InlineData("floor(x)", "-1/2", "-1")]
        [InlineData("ceil(x)", "3/2", "2")]
        [InlineData("ceil(x)", "-1/2", "0")]
        [InlineData("floor(x + 1/2)", "0", "0")]
        [InlineData("ceil(x + 1/2)", "0", "1")]
        [InlineData("floor(1/2 + x^2)", "0", "0")]
        [InlineData("floor(x)", "+oo", "+oo")]
        [InlineData("floor(x)", "-oo", "-oo")]
        [InlineData("ceil(x)", "-oo", "-oo")]
        public void TheLimitAwayFromAJumpIsTheValue(string input, string destination, string expected)
            => Assert.Equal(expected.ToEntity().Evaled,
                input.ToEntity().Limit("x", destination.ToEntity()).Evaled);

        /// <summary>
        /// On a jump the two sides disagree, so there is no two-sided limit, and the answer is
        /// NaN -- the same thing <c>signum</c> returns at zero. It was an unevaluated limit
        /// before the sides were read (https://github.com/asc-community/AngouriMath/issues/2266).
        /// What it must not do is pick one of the two values.
        /// </summary>
        [Theory]
        [InlineData("floor(x)", "0")]
        [InlineData("floor(x)", "2")]
        [InlineData("floor(x)", "-3")]
        [InlineData("ceil(x)", "0")]
        [InlineData("ceil(x)", "2")]
        public void TheLimitOnAJumpDoesNotExist(string input, string destination)
            => Assert.Equal(MathS.NaN,
                input.ToEntity().Limit("x", destination.ToEntity()).Evaled);

        /// <summary>
        /// A rational with more digits than the precision, a third away from an integer on either
        /// side, rounded exactly: through <c>EDecimal</c> it was rounded onto the integer first, and
        /// <c>floor(10^120 - 1/3)</c> came out <c>10^120</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1807">#1807</a>
        /// </summary>
        [Theory]
        [InlineData("floor((3 * 10^120 - 1)/3)", "10^120 - 1")]
        [InlineData("floor((3 * 10^120 + 1)/3)", "10^120")]
        [InlineData("ceil((3 * 10^120 - 1)/3)", "10^120")]
        [InlineData("ceil((3 * 10^120 + 1)/3)", "10^120 + 1")]
        [InlineData("floor(-(3 * 10^400 - 1)/3)", "-10^400")]
        [InlineData("floor(-(3 * 10^400 + 1)/3)", "-10^400 - 1")]
        [InlineData("ceil(-(3 * 10^400 - 1)/3)", "-10^400 + 1")]
        [InlineData("ceil(-(3 * 10^400 + 1)/3)", "-10^400")]
        public void ARationalOfManyDigitsIsRoundedExactly(string input, string expected)
        {
            Assert.Equal(expected.ToEntity().InnerSimplified, input.ToEntity().InnerSimplified);
            Assert.Equal(expected.ToEntity().InnerSimplified, input.ToEntity().Evaled);
        }
    }
}
