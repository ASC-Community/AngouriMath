//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Core;
using AngouriMath.Numerics;
using PeterO.Numbers;
using static AngouriMath.Entity;

namespace AngouriMath.Functions.Algebra
{
    /// <summary>
    /// An antiderivative under <see cref="Domain.Real"/> made real wherever its integrand is, where it is off the real
    /// line there by a constant.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A rule that writes <c>ln(u)</c> for a <c>u</c> real and negative on part of the line, or that asks a piece over
    /// the complex numbers, leaves an answer whose derivative is the integrand and whose value is off the real line by a
    /// constant on an interval where the integrand is real: <c>ln(-1) = i pi</c>. Each rule that writes a logarithm
    /// writes <see cref="IntegralPatterns.AntiderivativeLog"/>'s modulus where it can tell that its variable is real,
    /// and below a substitution it cannot: <c>1/((x^2 + 1) sqrt(x^2 - 4 x + 3))</c> is answered one level down, after
    /// its quotient is respelled as a power, and <c>sqrt((x + 1)/x)</c> under <c>u = x^(-1/2)</c>, imaginary below
    /// -1. So the answer to the question asked is measured instead, where the variable is the caller's and real.
    /// </para>
    /// <para>
    /// Where it is off the real line at a sampled point where the integrand is real, each <c>ln(u)</c> whose argument
    /// is real at every such point, and negative at one, takes the modulus: the derivative of <c>ln|u|</c> is
    /// <c>u'/u</c> wherever <c>u</c> is real and not 0, as <c>ln(u)</c>'s is. That is repeated, since the modulus of
    /// an inner logarithm can make an outer one's argument real: <c>ln(ln(2 x - 3))</c>. Failing that, where the
    /// answer's derivative is the integrand at those points, its real part is taken: the derivative of <c>re(F)</c>
    /// along the real line is <c>re(F')</c>, which is the integrand where that is real. That is the answer of a rule
    /// that takes a factor off the real line out, <c>((x^2 - 1)^2)^(1/4) = K sqrt(x^2 - 1)</c> with <c>K = -i</c> on
    /// <c>(-1, 1)</c>, and integrates the rest over the complex numbers.
    /// </para>
    /// <para>
    /// Either is kept only where it is real at every sampled point where the integrand is, and its derivative is the
    /// integrand at those points; otherwise the answer is left as it was. An answer that holds a symbol other than the
    /// variable is measured with the symbols pinned, and only its real part is taken, the one change that holds for
    /// every real value of them. The points sampled include points between the real roots of the integrand's
    /// polynomials (<see cref="PointsBetweenTheRealRoots"/>), where an interval can be shorter than the gaps between
    /// the fixed ones.
    /// https://github.com/asc-community/AngouriMath/issues/2902
    /// </para>
    /// </remarks>
    internal static class RealWhereTheIntegrandIsReal
    {
        internal static Entity Of(Entity antiderivative, Entity integrand, Variable x)
        {
            if (MathS.Settings.Codomain.Value is not Domain.Real || antiderivative.Complexity > LargestAnswerMeasured)
                return antiderivative;
            if (antiderivative.Vars.Any(symbol => symbol != x) || integrand.Vars.Any(symbol => symbol != x))
                return WithSymbols(antiderivative, integrand, x);
            var points = new List<Entity>();
            var written = new List<string>();
            foreach (var at in PointsBetweenTheRealRoots.With(SamplePoints, integrand, x))
            {
                var point = Number.Real.Create(EDecimal.FromString(at));
                if (Classify(integrand.Substitute(x, point)) is not Kind.Real)
                    continue;
                points.Add(point);
                written.Add(at);
            }
            if (points.Count < 2 || !OffTheRealLineAtOne(antiderivative, x, points))
                return antiderivative;

            var withTheModulus = antiderivative;
            for (var round = 0; round < MostRounds; round++)
            {
                var next = withTheModulus.Replace(node =>
                    node is Logf(var @base, var argument) && @base == MathS.e && argument is not Absf
                    && argument.ContainsNode(x) && !argument.Vars.Any(symbol => symbol != x)
                    && RealAndNegativeAtOne(argument, x, points)
                        ? MathS.Ln(MathS.Abs(argument))
                        : node);
                if (next == withTheModulus)
                    break;
                withTheModulus = next;
                if (!OffTheRealLineAtOne(withTheModulus, x, points))
                    break;
            }
            if (withTheModulus != antiderivative && Holds(withTheModulus))
                return withTheModulus;

            // The derivative of re(F) is re(F'), the integrand where F' is it and real: measured on F, since the
            // evaluations that tell agreement do not read re.
            if (!PartialFractions.DerivativeHoldsAtSampledPoints(antiderivative, integrand, x, written.ToArray()))
                return antiderivative;
            return antiderivative is Providedf(var expression, var condition)
                ? new Providedf(MathS.Re(expression), condition)
                : MathS.Re(antiderivative);

            bool Holds(Entity candidate)
                => !OffTheRealLineAtOne(candidate, x, points)
                   && PartialFractions.DerivativeHoldsAtSampledPoints(candidate, integrand, x, written.ToArray());
        }

        /// <summary>
        /// <see cref="Of"/> for an answer with symbols other than the variable: its real part, where it is off the real
        /// line at a point where the integrand is real with the symbols pinned to real values of each sign in turn, and
        /// its derivative is the integrand. The real part is an antiderivative wherever the integrand is real for every
        /// real value of the symbols, which a logarithm's modulus is not: <c>((x^2 - a)^2)^(1/4)</c> asked over the
        /// complex numbers is off the real line on <c>(-sqrt(a), sqrt(a))</c> for a positive <c>a</c>, and nowhere for a
        /// negative one.
        /// </summary>
        private static Entity WithSymbols(Entity antiderivative, Entity integrand, Variable x)
        {
            var symbols = antiderivative.Vars.Concat(integrand.Vars).Where(symbol => symbol != x).Distinct().ToList();
            var offTheLine = false;
            foreach (var pattern in new[] { 0, 1, 2 })
            {
                var (pinnedAntiderivative, pinnedIntegrand) = (antiderivative, integrand);
                for (var k = 0; k < symbols.Count; k++)
                {
                    var magnitude = EDecimal.FromString(PinnedMagnitudes[k % PinnedMagnitudes.Length]).Add(EDecimal.FromInt32(k / PinnedMagnitudes.Length));
                    var negative = pattern switch { 1 => true, 2 => k % 2 == 1, _ => false };
                    Entity value = Number.Real.Create(negative ? magnitude.Negate() : magnitude);
                    pinnedAntiderivative = pinnedAntiderivative.Substitute(symbols[k], value);
                    pinnedIntegrand = pinnedIntegrand.Substitute(symbols[k], value);
                }
                var points = new List<Entity>();
                foreach (var at in PointsBetweenTheRealRoots.With(SamplePoints, pinnedIntegrand, x))
                {
                    var point = Number.Real.Create(EDecimal.FromString(at));
                    if (Classify(pinnedIntegrand.Substitute(x, point)) is Kind.Real)
                        points.Add(point);
                }
                if (points.Count >= 2 && OffTheRealLineAtOne(pinnedAntiderivative, x, points))
                {
                    offTheLine = true;
                    break;
                }
            }
            if (!offTheLine || !PartialFractions.DerivativeHoldsAtSampledPoints(antiderivative, integrand, x))
                return antiderivative;
            return antiderivative is Providedf(var expression, var condition)
                ? new Providedf(MathS.Re(expression), condition)
                : MathS.Re(antiderivative);
        }

        /// <summary>The sizes a symbol is pinned to, none a small whole number or a simple fraction.</summary>
        [ConstantField]
        private static readonly string[] PinnedMagnitudes = { "1.37", "0.29", "2.71" };

        /// <summary>
        /// Whether <paramref name="expr"/> is off the real line at one of <paramref name="points"/>, or has no value
        /// at one where it can tell.
        /// </summary>
        private static bool OffTheRealLineAtOne(Entity expr, Variable x, List<Entity> points)
            => points.Any(point => Classify(expr.Substitute(x, point)) is Kind.OffTheRealLine);

        /// <summary>
        /// Whether <paramref name="argument"/> is real at every one of <paramref name="points"/> where it has a value,
        /// and negative at one.
        /// </summary>
        private static bool RealAndNegativeAtOne(Entity argument, Variable x, List<Entity> points)
        {
            var negative = false;
            foreach (var point in points)
            {
                var value = argument.Substitute(x, point);
                switch (Classify(value))
                {
                    case Kind.OffTheRealLine:
                        return false;
                    case Kind.Real:
                        if (Sign(value) < 0)
                            negative = true;
                        break;
                }
            }
            return negative;
        }

        private enum Kind { Real, OffTheRealLine, Unknown }

        /// <summary>
        /// Whether the number <paramref name="value"/> is real, off the real line, or neither can be told: no value, as
        /// at a pole, or an evaluation too wide. In forty digits, and through <see cref="Entity.Evaled"/> for a node
        /// those do not read, the sum over the roots of a polynomial among them.
        /// </summary>
        private static Kind Classify(Entity value)
        {
            if (PreciseEvaluation.Of(value, Digits) is { } precise)
            {
                var size = EDecimal.Max(EDecimal.One, precise.Re.Magnitude);
                if (precise.Im.Magnitude.CompareTo(size.Multiply(Tolerance)) <= 0)
                    return Kind.Real;
                if (precise.Im.Mignitude.CompareTo(size.Multiply(Tolerance)) > 0)
                    return Kind.OffTheRealLine;
                return Kind.Unknown;
            }
            if (value.Evaled is not Number.Complex { IsFinite: true } complex || complex.RealPart.IsNaN || complex.ImaginaryPart.IsNaN)
                return Kind.Unknown;
            var magnitude = EDecimal.Max(EDecimal.One, complex.RealPart.EDecimal.Abs());
            return complex.ImaginaryPart.EDecimal.Abs().CompareTo(magnitude.Multiply(Tolerance)) <= 0 ? Kind.Real : Kind.OffTheRealLine;
        }

        /// <summary>The sign of a value <see cref="Classify"/> has found real.</summary>
        private static int Sign(Entity value)
            => PreciseEvaluation.Of(value, Digits) is { } precise
                ? precise.Re.Low.Sign > 0 ? 1 : precise.Re.High.Sign < 0 ? -1 : 0
                : value.Evaled is Number.Complex complex ? complex.RealPart.EDecimal.Sign : 0;

        private const int Digits = 40;

        /// <summary>
        /// The size of an imaginary part taken as rounding: the constants it is told from are multiples of <c>pi</c>
        /// and logarithms of numbers, and rounding in forty digits is far below it.
        /// </summary>
        [ConstantField]
        private static readonly EDecimal Tolerance = EDecimal.FromString("1e-25");

        /// <summary>How many times an inner logarithm's modulus is let make an outer one's argument real.</summary>
        private const int MostRounds = 3;

        /// <summary>The size of an answer past which it is left as it is, rather than evaluated at every point.</summary>
        private const int LargestAnswerMeasured = 4000;

        /// <summary>
        /// The points measured: both sides of 0 and of &#177;1, inside and outside the unit interval and further out,
        /// none of them a small whole number or a simple fraction, where poles and the ends of real domains are.
        /// </summary>
        [ConstantField]
        private static readonly string[] SamplePoints =
            { "-7.31", "-4.17", "-3.17", "-2.23", "-1.43", "-1.13", "-0.83", "-0.61", "-0.37", "-0.13",
              "0.11", "0.29", "0.43", "0.57", "0.71", "0.83", "0.97", "1.17", "1.43", "1.63", "1.93", "2.3", "3.17", "4.19", "5.9" };
    }
}
