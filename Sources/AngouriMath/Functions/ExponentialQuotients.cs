//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions
{
    /// <summary>
    /// A quotient of one power plus two constants, <c>(b^v + c1) / (b^v + c2)</c>, as
    /// <c>1 + (c1 - c2) / (b^v + c2)</c>. The two are the same value wherever the quotient has one,
    /// and the second does not divide an overflow by an overflow.
    /// </summary>
    /// <remarks>
    /// It is how <c>tanh</c> and <c>coth</c> are spelled: <see cref="MathS.Hyperbolic.Tanh"/> is
    /// <c>(e^(2x) - 1) / (e^(2x) + 1)</c>. Past the range of the decimals, or of a double, both sides
    /// of it are infinite, so <c>tanh(5568)</c> evaluated to NaN and <c>tanh(400)</c> compiled to NaN,
    /// where both are 1. At a real infinity the second form is the limit, as <c>tanh(-oo)</c> already
    /// was <c>-1</c> and <c>arctan(+oo)</c> is <c>pi / 2</c>: <c>tanh(+oo)</c> is 1.
    /// https://github.com/asc-community/AngouriMath/issues/2254
    /// </remarks>
    internal static class ExponentialQuotients
    {
        /// <summary>
        /// <c>1 + (c1 - c2) / divisor</c> where <paramref name="dividend"/> and
        /// <paramref name="divisor"/> are one power plus a constant each, and <see langword="null"/>
        /// otherwise.
        /// </summary>
        internal static Entity? Rescaled(Entity dividend, Entity divisor)
            => Split(dividend) is var (power, c1) && Split(divisor) is var (same, c2) && power == same
                ? 1 + (c1 - c2) / divisor
                : null;

        /// <summary>
        /// Every such quotient in <paramref name="expression"/> rewritten, for the compilers: a double
        /// cannot tell an overflow from an infinity, so the rewrite is made wherever the shape is, except
        /// at a node <paramref name="leftAsWritten"/> holds for, which the compiler takes as a whole.
        /// </summary>
        internal static Entity Rewritten(Entity expression, Func<Entity, bool>? leftAsWritten = null)
            => expression.Nodes.Any(node => node is Divf(Sumf or Minusf, Sumf or Minusf))
                ? expression.Replace(node => node is Divf(var dividend, var divisor) && leftAsWritten?.Invoke(node) is not true
                    && Rescaled(dividend, divisor) is { } rescaled ? rescaled : node)
                : expression;

        /// <summary>The power and the constant of <c>b^v + c</c>, <c>c + b^v</c> or <c>b^v - c</c>, with <c>b</c> and <c>c</c> constants.</summary>
        private static (Powf Power, Entity Constant)? Split(Entity sum) => sum switch
        {
            Sumf(Powf power, var constant) when IsConstant(power.Base) && IsConstant(constant) => (power, constant),
            Sumf(var constant, Powf power) when IsConstant(power.Base) && IsConstant(constant) => (power, constant),
            Minusf(Powf power, var constant) when IsConstant(power.Base) && IsConstant(constant) => (power, -constant),
            _ => null,
        };

        private static bool IsConstant(Entity expression) => !expression.Vars.Any();
    }

    /// <summary>
    /// <c>cosh</c>, <c>sinh</c>, <c>tanh</c> and <c>coth</c> of a number off the real line, evaluated where they are
    /// spelled as the parser writes them, <c>e^w + e^(-w)</c>, <c>e^w - e^(-w)</c>, <c>(e^w - 1)/(e^w + 1)</c> and
    /// <c>(e^w + 1)/(e^w - 1)</c>, through the trigonometric function of <c>i w</c>.
    /// </summary>
    /// <remarks>
    /// Each spelling, evaluated as written, combines two powers rounded to the working digits, and a part that is
    /// small beside them cancels there: <c>tanh(10^(-60) + i)</c> has the real part <c>3.4E-60</c>, which the
    /// quotient of <c>e^(2 z) - 1</c> by <c>e^(2 z) + 1</c> leaves below the residual tolerance of its terms, so it
    /// was <c>1.557...i</c>; <c>sech(10^(-60) + i)</c> lost its imaginary part the same way in <c>e^z + e^(-z)</c>.
    /// <c>cos(i w)</c>, <c>sin(i w)</c>, <c>tan(i w)</c> and <c>cot(i w)</c> take each part as a product or a quotient
    /// of the sine or the cosine of one part and a hyperbolic function of the other, which cancels nothing but the
    /// residual of a multiple of <c>pi/2</c>, and read that residual as the real line does. A real <c>w</c> is left
    /// to the spelling, whose real exponentials cancel nothing. https://github.com/asc-community/AngouriMath/issues/2701
    /// </remarks>
    internal static class HyperbolicSpellings
    {
        /// <summary><c>e^w + e^(-w)</c>, <c>2 cos(i w)</c>, or <see langword="null"/>.</summary>
        internal static Entity? Cosh(Entity augend, Entity addend)
            => Opposite(augend, addend) is { } w ? two * Cos(Complex.ImaginaryOne * w) : null;

        /// <summary><c>e^w - e^(-w)</c>, <c>-2 i sin(i w)</c>, or <see langword="null"/>.</summary>
        internal static Entity? Sinh(Entity minuend, Entity subtrahend)
            => Opposite(minuend, subtrahend) is { } w ? minusTwoI * Sin(Complex.ImaginaryOne * w) : null;

        /// <summary>
        /// <c>(e^w - 1)/(e^w + 1)</c>, <c>tanh(w/2) = -i tan(i w/2)</c>, and <c>(e^w + 1)/(e^w - 1)</c>,
        /// <c>coth(w/2) = i cot(i w/2)</c>, or <see langword="null"/>.
        /// </summary>
        internal static Entity? TanhOrCoth(Entity dividend, Entity divisor)
        {
            if (PowerBesideOne(dividend) is not var (power, above) || PowerBesideOne(divisor) is not var (same, below)
                || above == below || power != same || OffTheRealLine(power) is not { } w)
                return null;
            var half = Complex.ImaginaryOne * w * oneHalf;
            return above ? Complex.ImaginaryOne * Cotan(half) : Complex.MinusImaginaryOne * Tan(half);
        }

        [ConstantField] private static readonly Complex two = Integer.Create(2);
        [ConstantField] private static readonly Complex minusTwoI = Complex.Create(EDecimal.Zero, EDecimal.FromInt32(-2));
        [ConstantField] private static readonly Complex oneHalf = Rational.Create(EInteger.One, EInteger.FromInt32(2));

        /// <summary>The exponent <c>w</c> of <c>e^w</c> and <c>e^(-w)</c>, evaluated, where it is a finite number off the real line.</summary>
        private static Complex? Opposite(Entity one, Entity other)
        {
            if (OffTheRealLine(one) is not { } w || ExponentOfE(other)?.Evaled is not Complex v || !PartsAreFinite(v))
                return null;
            return w.RealPart.EDecimal.CompareTo(v.RealPart.EDecimal.Negate()) == 0
                && w.ImaginaryPart.EDecimal.CompareTo(v.ImaginaryPart.EDecimal.Negate()) == 0 ? w : null;
        }

        /// <summary>The power <c>e^w</c> of <c>e^w + 1</c>, <c>1 + e^w</c> or <c>e^w - 1</c>, and whether the 1 is added.</summary>
        private static (Entity Power, bool Added)? PowerBesideOne(Entity sum) => sum switch
        {
            Sumf(var power, Integer(1)) when ExponentOfE(power) is { } => (power, true),
            Sumf(Integer(1), var power) when ExponentOfE(power) is { } => (power, true),
            Minusf(var power, Integer(1)) when ExponentOfE(power) is { } => (power, false),
            _ => null,
        };

        private static Complex? OffTheRealLine(Entity power)
            => ExponentOfE(power)?.Evaled is Complex w and not Real && PartsAreFinite(w) ? w : null;

        private static Entity? ExponentOfE(Entity power)
            => power is Powf(var @base, var exponent) && @base == MathS.e ? exponent : null;
    }
}
