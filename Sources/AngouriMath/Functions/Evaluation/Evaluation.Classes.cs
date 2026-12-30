//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using System;
using static AngouriMath.Entity.Set;

namespace AngouriMath
{
    partial record Entity
    {
        public partial record Variable
        {
            private protected override Entity IntrinsicCondition => true;
            /// <inheritdoc/>
            /// <remarks>
            /// A variable is itself, whatever it is called. What a name is worth is asked of the
            /// node and not of a table keyed by name, which is what used to make a bound `e`
            /// carry Euler's number.
            /// <a href="https://github.com/asc-community/AngouriMath/issues/984">#984</a>
            /// </remarks>
            protected override Entity InnerSimplify(bool isExact) => this;
        }

        public partial record Constant
        {
            /// <inheritdoc/>
            /// <remarks>Exactly, a constant is itself; approximately, it is its value.</remarks>
            protected override Entity InnerSimplify(bool isExact) => isExact ? this : Value;
        }

        /// <summary>
        /// Whether <paramref name="value"/>, the exact number <paramref name="node"/> evaluates
        /// to, is a zero that rounding alone made: <paramref name="node"/> is a product, a quotient
        /// or a power of numbers none of which is zero, or a sum of numbers of one sign, and is
        /// not zero itself.
        /// </summary>
        /// <remarks>
        /// Evaluation rounds a value within <see cref="MathS.Settings.DowncastingTolerance"/> of an
        /// integer onto it, ten to the minus fifty at the default hundred digits, which is what
        /// makes the residual of a cancellation the zero it is. A product cancels nothing, and was
        /// rounded the same way: <c>1/pi^136</c>, about <c>2.4e-68</c>, evaluated to <c>0</c>, and
        /// that zero, being an exact number, was taken as its value. The common denominator
        /// raises constants to such powers, and <c>Simplify</c> returned <c>0</c> for
        /// <c>x^n ((1 - d^2)/x - x)^3 (1 + x^2 - d x)/(x - d)/pi^2</c>. A sum whose terms have
        /// one sign cancels nothing either; any other sum's zero may be a cancellation's, and is
        /// taken as it was.
        /// https://github.com/asc-community/AngouriMath/issues/1769
        /// </remarks>
        private static bool IsAZeroOnlyRoundingMade(Entity node, Entity value)
            => value is Integer { IsZero: true }
               && (node is Mulf or Divf or Powf && CannotBeZero(node) || node is Sumf or Minusf && SignOfANonzero(node) is not null
                   // x mod 1 of an x its parts prove strictly between -1 and 1 and not 0 is not 0: e^(-1000) mod 1, about
                   // 5e-435, was rounded onto it. https://github.com/asc-community/AngouriMath/issues/2753
                   || node is Modf(var dividend, Integer(1)) && SignWithMagnitudeBelow(dividend, Integer.One) is not null);

        /// <summary>
        /// Whether <paramref name="value"/>, the exact number or boolean <paramref name="node"/> evaluates to, is one the
        /// decimals' exponent range made rather than the value of <paramref name="node"/>: a zero that only rounding made,
        /// or a value resting on a part flushed to 0 or saturated to an infinity. Every exact shortcut asks it, of one, two
        /// and three arguments alike. A function's shortcut asked none of it, so <c>abs(e^(-400000))</c> was simplified to 0,
        /// <c>abs(e^400000)</c> to <c>+oo</c> and <c>arccsc(e^400000)</c> to 0.
        /// https://github.com/asc-community/AngouriMath/issues/2753
        /// </summary>
        private static bool IsAValueOnlyRoundingMade(Entity node, Entity value)
            => IsAZeroOnlyRoundingMade(node, value) || HasAPartRoundedPastTheRange(node)
               || IsARationalOnlyRoundingMade(node, value) || IsANaNOnlyLostDigitsMade(node, value)
               || IsAComparisonOfARounding(node, value) || IsAnIntegerPartAtItsBoundary(node, value)
               || IsAProductOfARoundedZero(node, value) || IsATrigonometricValueOnlyRoundingMade(node, value)
               || IsANaNOfADivisionByARoundedZero(node, value) || value is Number && HasAPowerOfARoundedOne(node);

        /// <summary>
        /// Whether <paramref name="node"/> has a power in it, with a name in its exponent, of a constant that only rounding makes 1:
        /// <c>erf(20)^t</c> was simplified to 1, and is near 0 for <c>t = 10^200</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3229
        /// For v3, which removes the rounding, to take out: https://github.com/asc-community/AngouriMath/issues/1498
        /// </summary>
        private static bool HasAPowerOfARoundedOne(Entity node)
        {
            // Read as HasAPartRoundedPastTheRange is, to allocate nothing: it runs on every exact shortcut.
            switch (node)
            {
                case Number or Variable:
                    return false;
                case Powf(var @base, var exponent):
                    return @base is not (Number or Variable) && HasAName(exponent) && !HasAName(@base) && @base.Evaled is Integer(1) one
                           && @base.IsConstant && IsARationalOnlyRoundingMade(@base, one)
                           || HasAPowerOfARoundedOne(@base) || HasAPowerOfARoundedOne(exponent);
                case Sumf(var left, var right):
                    return HasAPowerOfARoundedOne(left) || HasAPowerOfARoundedOne(right);
                case Minusf(var left, var right):
                    return HasAPowerOfARoundedOne(left) || HasAPowerOfARoundedOne(right);
                case Mulf(var left, var right):
                    return HasAPowerOfARoundedOne(left) || HasAPowerOfARoundedOne(right);
                case Divf(var left, var right):
                    return HasAPowerOfARoundedOne(left) || HasAPowerOfARoundedOne(right);
                default:
                    var children = node.DirectChildren;
                    for (var i = 0; i < children.Count; i++)
                        if (HasAPowerOfARoundedOne(children[i]))
                            return true;
                    return false;
            }
        }

        /// <summary>
        /// Whether <paramref name="node"/> is a conjugate, an argument, a signum, a maximum, a minimum, an integer part or a
        /// remainder read off an argument whose own value only rounding made: <c>conj(x (1 - erf(20)) + 2)</c> was 2,
        /// <c>arg(1 - erf(20))</c> <c>NaN</c>, <c>sgn(i (1 - erf(20)))</c> 0, <c>max(1 - erf(20), 0)</c> 0 and
        /// <c>2 floor(erf(20))</c> 2. The node's own arms decide it by an enclosure instead, or leave it written.
        /// https://github.com/asc-community/AngouriMath/issues/3102
        /// For v3, which removes the rounding, to take out:
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        private static bool IsReadOffARoundedArgument(Entity node)
            => node switch
            {
                Conjugatef(var argument) => IsReadRounded(argument),
                Argf(var argument) => IsReadRounded(argument),
                Signumf(var argument) => IsReadRounded(argument),
                Floorf(var argument) => IsReadRounded(argument),
                Ceilf(var argument) => IsReadRounded(argument),
                Roundf(var argument) => IsReadRounded(argument),
                Modf(var left, var right) => IsReadRounded(left) || IsReadRounded(right),
                Maxf(var left, var right) => IsReadRounded(left) || IsReadRounded(right),
                Minf(var left, var right) => IsReadRounded(left) || IsReadRounded(right),
                _ => false
            };

        /// <summary>
        /// Whether <paramref name="argument"/> evaluates to a number only rounding made, or to a decimal the function of it
        /// rounds onto one: <c>sqrt(erf(20))</c> evaluates to 1 with a hundred decimals, and its conjugate to 1.
        /// </summary>
        private static bool IsReadRounded(Entity argument)
            => argument is not (Number or Variable)
               && (RestsOnARounding(argument)
                   || argument.Evaled is Complex { IsFinite: true, IsExact: false } value
                      && Complex.Create(value.RealPart, value.ImaginaryPart) is { RealPart: Rational, ImaginaryPart: Rational } rounded
                      && IsARationalOnlyRoundingMade(argument, rounded));

        /// <summary>
        /// Whether <paramref name="constant"/> has no variables, is enclosed on the real line, and evaluates to a number only
        /// rounding made. https://github.com/asc-community/AngouriMath/issues/3102
        /// </summary>
        private static bool IsARealWhoseValueIsRounded(Entity constant)
            => constant.IsConstant && IsReadRounded(constant)
               && Numerics.PreciseEvaluation.Of(constant, DigitsToEnclose(constant)) is { IsReal: true };

        /// <summary>
        /// <see cref="OrderByEnclosures"/> of two constants, where the value of one is a number only rounding made.
        /// https://github.com/asc-community/AngouriMath/issues/3102
        /// </summary>
        private static int? OrderOfRounded(Entity left, Entity right)
            => left.IsConstant && right.IsConstant && (IsReadRounded(left) || IsReadRounded(right)) ? OrderByEnclosures(left, right) : null;

        /// <summary>
        /// Whether <paramref name="value"/>, the rational or the <c>NaN</c> a trigonometric function or its inverse
        /// evaluates to at an exact argument, is one only rounding made: where the values that are rational, and the poles,
        /// are is known, and no other value is near one. A function of a rational multiple of <c>pi</c> is rational only
        /// where Niven's theorem says it is, at a multiple of <c>pi/6</c>, <c>pi/3</c> or <c>pi/4</c> for the sine, the
        /// cosine and the tangent, and their reciprocals, and has a pole only at a multiple of <c>pi/2</c>; at any other
        /// nonzero algebraic argument, of which a rational is one, it is transcendental, by the Lindemann-Weierstrass
        /// theorem, as an inverse function is at any algebraic argument but the one its value is 0 at. A value nearer a
        /// rational than an enclosure to two thousand digits tells was taken as that rational, and an argument nearer a
        /// pole than the working digits as the pole: <c>cos(pi/10^1000)</c> was 1, <c>arccos(1 - 10^(-2001))</c> 0 and
        /// <c>cot(pi + pi/10^100)</c> <c>NaN</c>. https://github.com/asc-community/AngouriMath/issues/3039
        /// </summary>
        private static bool IsATrigonometricValueOnlyRoundingMade(Entity node, Entity value)
        {
            // Read through the parts, of which the node is one: cot(x), as written, is cos(x) / sin(x), whose NaN is the 0
            // of the sine, and sec(x) is 1 / cos(x).
            return (value.IsNaN || value is Rational && node is not Number && !IsRationalArithmetic(node))
                   && node.Nodes.Any(static part => part is Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf
                       or Arcsinf or Arccosf or Arctanf or Arccotanf or Arcsecantf or Arccosecantf
                       && part.Evaled is var evaluated
                       && (evaluated is Rational && IsARationalOnlyRoundingMadeAt(part) || evaluated.IsNaN && IsNotAPole(part)));

            static bool IsARationalOnlyRoundingMadeAt(Entity node) => node switch
            {
                Sinf(var argument) => IsNotRationalAt(argument, 6),
                Cosecantf(var argument) => IsNotRationalAt(argument, 6),
                Cosf(var argument) => IsNotRationalAt(argument, 3),
                Secantf(var argument) => IsNotRationalAt(argument, 3),
                Tanf(var argument) => IsNotRationalAt(argument, 4),
                Cotanf(var argument) => IsNotRationalAt(argument, 4),
                Arcsinf(var argument) => IsAnInverseNotRationalAt(argument, Integer.Zero),
                Arctanf(var argument) => IsAnInverseNotRationalAt(argument, Integer.Zero),
                Arccosf(var argument) => IsAnInverseNotRationalAt(argument, Integer.One),
                Arcsecantf(var argument) => IsAnInverseNotRationalAt(argument, Integer.One),
                Arccotanf(var argument) => IsAnInverseNotRationalAt(argument, null),
                Arccosecantf(var argument) => IsAnInverseNotRationalAt(argument, null),
                _ => false
            };

            // The tangent and the secant have their poles at an odd number of quarter turns, the cotangent and the
            // cosecant at a whole number of half turns, 0 among them.
            static bool IsNotAPole(Entity part)
            {
                var argument = part.DirectChildren[0];
                if (part is not (Tanf or Cotanf or Secantf or Cosecantf))
                    return false;
                var atAWholeNumberOfHalfTurns = part is Cotanf or Cosecantf;
                if (IsRationalArithmetic(argument))
                    return !atAWholeNumberOfHalfTurns || argument.Evaled is not Integer { IsZero: true };
                if (HalfTurnsDenominator(argument) is { } denominator)
                    return denominator.CompareTo(atAWholeNumberOfHalfTurns ? 1 : 2) != 0;
                return false;
            }

            static PeterO.Numbers.EInteger? HalfTurnsDenominator(Entity argument)
                => MathS.UnsafeAndInternal.DivideByEntityStrict(argument, MathS.pi) is { } halfTurns && IsRationalArithmetic(halfTurns)
                   && halfTurns.Evaled is Rational { ERational.Denominator: var denominator } ? denominator : null;

            // Rational only at 0, and at a whole number of half turns over a divisor of `divisor` or 2. Both 6 and 4 have 2
            // among their divisors, and 3 does not need it: the cosine of a half turn is -1.
            static bool IsNotRationalAt(Entity argument, int divisor)
            {
                if (IsRationalArithmetic(argument))
                    return argument.Evaled is not Integer { IsZero: true };
                if (HalfTurnsDenominator(argument) is { } denominator)
                    return !(denominator.CompareTo(2) <= 0 || denominator.CompareTo(divisor) == 0);
                return false;
            }

            // An inverse function at a rational argument is rational only at the argument its value is 0 at, and some have
            // none.
            static bool IsAnInverseNotRationalAt(Entity argument, Integer? zeroAt)
                => IsRationalArithmetic(argument) && (zeroAt is null || argument.Evaled != zeroAt);
        }

        /// <summary>
        /// Whether <paramref name="value"/> is the 0 of a product or quotient with a variable in it that evaluates to 0
        /// because a factor of it with none does, and that factor's 0 is one only rounding made: <c>1 - erf(25)</c> is
        /// <c>8.3 10^(-274)</c> and is kept, but <c>(1 - erf(25)) x</c>, which an enclosure cannot read, was 0, and with it
        /// a term of a polynomial, so that the polynomial solved was another.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        private static bool IsAProductOfARoundedZero(Entity node, Entity value)
            => value is Integer { IsZero: true } && node switch
            {
                Mulf(var left, var right) => IsARoundedZeroFactor(left) || IsARoundedZeroFactor(right),
                Divf(var dividend, _) => IsARoundedZeroFactor(dividend),
                _ => false
            };

        private static bool IsARoundedZeroFactor(Entity factor)
            => factor is not Number && factor.Vars.Count == 0
                ? factor.Evaled is Integer { IsZero: true } zero && IsAValueOnlyRoundingMade(factor, zero)
                : factor is Mulf or Divf && factor.Evaled is Integer { IsZero: true } && IsAProductOfARoundedZero(factor, Integer.Zero);

        /// <summary>
        /// Whether a product or a quotient in <paramref name="expr"/>, with a name in it, evaluates to 0 for a factor whose 0
        /// is one only rounding made: evaluated, <paramref name="expr"/> is another expression, without that product.
        /// https://github.com/asc-community/AngouriMath/issues/3087
        /// Or a power of a name with such an exponent, <c>x^(1 - erf(20))</c>, which is evaluated as <c>x^0</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3102
        /// </summary>
        internal static bool HasAProductOfARoundedZero(Entity expr)
            => expr.Nodes.Any(static node => node is Mulf or Divf && node.Vars.Count > 0
                    && node.Evaled is Integer { IsZero: true } zero && IsAProductOfARoundedZero(node, zero)
                || node is Powf(var @base, var exponent) && @base.Vars.Count > 0 && IsZeroOnlyByRounding(exponent));

        /// <summary>
        /// Whether <paramref name="value"/>, the number a floor, a ceiling, a rounding or a remainder of a constant
        /// evaluates to, was read from a decimal at the boundary where its answer changes: the argument, or the quotient of
        /// a remainder, is within <see cref="MathS.Settings.DowncastingTolerance"/> of an integer, or of a half for a
        /// rounding, which the decimal cannot tell it from. <c>floor(1 - e^(-200))</c> was 1 and <c>(-e^(-1000)) mod 1</c>
        /// was 1. The node's own arms decide it by an enclosure instead, or leave it written.
        /// https://github.com/asc-community/AngouriMath/issues/2775
        /// </summary>
        private static bool IsAnIntegerPartAtItsBoundary(Entity node, Entity value)
            => value is Number && node switch
            {
                Floorf(var argument) => IsReadAtABoundary(argument, argument.Evaled, half: false),
                Ceilf(var argument) => IsReadAtABoundary(argument, argument.Evaled, half: false),
                Roundf(var argument) => IsReadAtABoundary(argument, argument.Evaled, half: true),
                Modf(var dividend, var divisor) => divisor.Evaled is Real { IsZero: false } by && dividend.Evaled is Real of
                    && IsReadAtABoundary(dividend, of / by, half: false),
                _ => false
            };

        private static bool IsReadAtABoundary(Entity argument, Entity value, bool half)
        {
            // A part off the real line is read the same way: floor(i erf(20)) was i.
            // https://github.com/asc-community/AngouriMath/issues/3102
            if (value is Complex { IsFinite: true } and not Real)
                return RestsOnARounding(argument);
            if (value is not Real { IsFinite: true } real || IsRationalArithmetic(argument) || !IsOfExactNumbers(argument))
                return false;
            // An argument whose own value only rounding made is read wrongly wherever it is: (7/2 - e^(-200)) mod 1 was 1/2.
            if (RestsOnARounding(argument))
                return true;
            var shifted = half ? real.EDecimal.Subtract(PeterO.Numbers.EDecimal.FromString("0.5")) : real.EDecimal;
            var distance = shifted.Subtract(shifted.RoundHalfEven()).Abs();
            return distance.CompareTo(MathS.Settings.DowncastingTolerance.Multiply(PeterO.Numbers.EDecimal.Max(PeterO.Numbers.EDecimal.One, shifted.Abs()))) <= 0;
        }

        /// <summary>
        /// <paramref name="expr"/> less <paramref name="times"/> times <paramref name="unit"/>, taken off its rational terms,
        /// so that <c>(7/2 - e^(-200)) mod 1</c> is <c>1/2 - 1 / e ^ 200</c>: a sum whose value is near a rational is not
        /// gathered by its shortcut, which is how it stays written.
        /// </summary>
        internal static Entity LessAMultiple(Entity expr, Rational unit, Integer times)
        {
            var (rest, offset) = RationalTermsApart(expr);
            var rational = offset - unit * times;
            return rest is null ? rational : rational.IsZero ? rest : rational + rest;
        }

        /// <summary>
        /// The integer <c>k</c> with <paramref name="expr"/>, a real constant, strictly between <c>k</c> and <c>k + 1</c>,
        /// as an enclosure in the digits <see cref="IsARationalOnlyRoundingMade"/> takes shows it; null where the
        /// enclosure does not. What a floor, a ceiling, a rounding and a remainder read at their boundary, where the
        /// decimal does not tell. https://github.com/asc-community/AngouriMath/issues/2775
        /// </summary>
        internal static Integer? IntegerPartByEnclosure(Entity expr)
        {
            if (!IsOfExactNumbers(expr) || Numerics.PreciseEvaluation.Of(expr, DigitsToEnclose(expr)) is not { IsReal: true } enclosure)
                return null;
            var (low, high) = (enclosure.Re.Low, enclosure.Re.High);
            var whole = low.ToEInteger();
            if (low.Sign < 0 && !PeterO.Numbers.EDecimal.FromEInteger(whole).Equals(low))
                whole -= PeterO.Numbers.EInteger.One;
            var (lower, upper) = (PeterO.Numbers.EDecimal.FromEInteger(whole), PeterO.Numbers.EDecimal.FromEInteger(whole + PeterO.Numbers.EInteger.One));
            return low.CompareTo(lower) > 0 && high.CompareTo(upper) < 0 ? Integer.Create(whole) : null;
        }

        /// <summary>
        /// Whether <paramref name="value"/>, the boolean an equality or an order of two sides evaluates to, compares a side
        /// whose value only rounding made: <c>1 - e^(-200) = 1</c> was <c>True</c> and <c>cos(1/10^30) &lt; 1</c>
        /// <c>False</c>, the left sides evaluating to 1. https://github.com/asc-community/AngouriMath/issues/2775
        /// Or is that of a connective of such a comparison: <c>not 1 - erf(20) = 0</c> was <c>False</c>, beside
        /// <c>1 - erf(20) = 0</c>, which was <c>False</c> too.
        /// https://github.com/asc-community/AngouriMath/issues/3102
        /// </summary>
        private static bool IsAComparisonOfARounding(Entity node, Entity value)
            => value is Boolean
               && node switch
               {
                   Equalsf(var left, var right) => (left, right),
                   Lessf(var left, var right) => (left, right),
                   LessOrEqualf(var left, var right) => (left, right),
                   Greaterf(var left, var right) => (left, right),
                   GreaterOrEqualf(var left, var right) => (left, right),
                   Notf(var argument) => (argument, argument),
                   Andf(var left, var right) => (left, right),
                   Orf(var left, var right) => (left, right),
                   Xorf(var left, var right) => (left, right),
                   Impliesf(var left, var right) => (left, right),
                   Inf(var member, var set) when IsAMemberByRounding(member, set) => (member, member),
                   _ => ((Entity?, Entity?)?)null
               } is ({ } l, { } r)
               && (RestsOnARounding(l) || RestsOnARounding(r));

        /// <summary>
        /// Whether the membership of <paramref name="member"/> in <paramref name="set"/> is read off a 0 only rounding made of an
        /// expression with a name in it: <c>a (1 - erf(20)) in ZZ</c> was <c>True</c>, as <c>0 in ZZ</c>. Every number is in
        /// <c>CC</c>. https://github.com/asc-community/AngouriMath/issues/3129
        /// </summary>
        internal static bool IsAMemberByRounding(Entity member, Entity set)
            => set is not Set.SpecialSet.Complexes && member is not (Number or Variable) && member.Vars.Count > 0 && RestsOnARounding(member);

        /// <summary>
        /// The sign of <paramref name="left"/> less <paramref name="right"/>, two real constants, where their enclosures in
        /// the digits <see cref="IsARationalOnlyRoundingMade"/> takes are apart; null where they are not.
        /// https://github.com/asc-community/AngouriMath/issues/2775
        /// </summary>
        internal static int? OrderByEnclosures(Entity left, Entity right)
        {
            var evaluation = Numerics.PreciseEvaluation.In(System.Math.Max(DigitsToEnclose(left), DigitsToEnclose(right)));
            if (evaluation.ValueOf(left) is not { IsReal: true } l || evaluation.ValueOf(right) is not { IsReal: true } r)
                return null;
            return l.Re.High.CompareTo(r.Re.Low) < 0 ? -1 : r.Re.High.CompareTo(l.Re.Low) < 0 ? 1 : null;
        }

        /// <summary>
        /// Whether <paramref name="value"/>, the rational or complex rational <paramref name="node"/> evaluates to, is one
        /// the rounding onto a nearby small rational made, shown by an enclosure of <paramref name="node"/> that excludes it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Evaluation rounds a value within <see cref="MathS.Settings.DowncastingTolerance"/> of a small rational onto it,
        /// ten to the minus fifty at the default hundred digits, so that a cancellation's residual, as in
        /// <c>cosh(1)^2 - sinh(1)^2</c>, comes out as the integer it is. A value that only lies that near one came out as it
        /// too, and was taken as exact: <c>1 - e^(-200)</c>, <c>sinh(60)/cosh(60)</c> and <c>sqrt(10^120 + 1)/10^60</c> were
        /// simplified to 1. https://github.com/asc-community/AngouriMath/issues/2775
        /// </para>
        /// <para>
        /// The rounding cannot tell the two apart, and the enclosure is what does: in twice the working digits, and twice
        /// as many more as the largest decimal exponent of a part, as <c>e^(-400)</c> in <c>tanh(200)</c> puts the value
        /// <c>e^(-400)</c> from 1 where its parts are near <c>e^200</c>. An enclosure that holds the value decides nothing,
        /// and the value is taken as it was. Rational terms of a sum are moved to the other side first, so that
        /// <c>1 + e^(-1000)</c> is told from 1 by the enclosure of <c>e^(-1000)</c>, which is as narrow as its digits make it.
        /// Asked only of a node of exact numbers that is not rational arithmetic, whose value is exact as computed.
        /// </para>
        /// </remarks>
        internal static bool IsARationalOnlyRoundingMade(Entity node, Entity value)
            => value is Complex { RealPart: Rational, ImaginaryPart: Rational } exact
               && node is not Number
               && !IsRationalArithmetic(node)
               && IsOfExactNumbers(node)
               && EnclosureExcludes(node, exact);

        /// <summary>
        /// Whether <paramref name="expr"/> is written of rational and complex rational numbers by sums, differences,
        /// products, quotients and integer powers, whose value the evaluation computes exactly. A power to an exponent
        /// of that kind is 1 where the exponent is 0, whatever the base, and where the base is 1: <c>e ^ (0 * i)</c>, which
        /// the solver writes for <c>cos(0)</c>, and <c>sqrt(1)</c>. Each was held to an enclosure that could not exclude 1,
        /// on every pass: 1.7 MB of the 7.9 MB <c>SolveHard</c> allocated.
        /// </summary>
        private static bool IsRationalArithmetic(Entity expr) => expr switch
        {
            Complex { RealPart: Rational, ImaginaryPart: Rational } => true,
            Sumf(var left, var right) => IsRationalArithmetic(left) && IsRationalArithmetic(right),
            Minusf(var left, var right) => IsRationalArithmetic(left) && IsRationalArithmetic(right),
            Mulf(var left, var right) => IsRationalArithmetic(left) && IsRationalArithmetic(right),
            Divf(var left, var right) => IsRationalArithmetic(left) && IsRationalArithmetic(right),
            Powf(var @base, Integer) => IsRationalArithmetic(@base),
            Powf(var @base, var exponent) => IsRationalArithmetic(exponent)
                && (exponent.Evaled is Integer { IsZero: true } || IsRationalArithmetic(@base) && @base.Evaled == Integer.One),
            _ => false
        };

        /// <summary>
        /// Verdicts of <see cref="EnclosureExcludes"/> by node, value and working digits. A simplification asks it of one
        /// constant many times over, each a new instance of the same tree: integrating <c>sin(x) / (x^3 + 1)^2</c> asked it
        /// 483 times of 73 trees, some of 28000 nodes, and took 4.8 s where it took 3.5 s without the enclosures.
        /// Cleared, rather than evicted, when full.
        /// </summary>
        [ThreadStatic] private static Dictionary<(Entity Node, Complex Exact, int Digits), bool>? enclosureVerdicts;

        /// <summary>The most verdicts <see cref="enclosureVerdicts"/> holds.</summary>
        private const int MaxEnclosureVerdicts = 1024;

        /// <summary>
        /// Whether an enclosure of <paramref name="node"/>, which has no variables, excludes the rational or complex
        /// rational <paramref name="exact"/>. See <see cref="IsARationalOnlyRoundingMade"/>.
        /// </summary>
        private static bool EnclosureExcludes(Entity node, Complex exact)
        {
            var key = (node, exact, WorkingDigits());
            var verdicts = enclosureVerdicts ??= new();
            if (verdicts.TryGetValue(key, out var known))
                return known;
            var verdict = EnclosureExcludesUncached(node, exact);
            if (verdicts.Count >= MaxEnclosureVerdicts)
                verdicts.Clear();
            verdicts[key] = verdict;
            return verdict;
        }

        // Where error functions are read as tails, that reading alone: an enclosure of the node as written would be worked
        // out to as many digits as the tails beside them are small, and erf to eight hundred digits takes a second. Nor one of
        // a node that cancels to the value as it is written, which no digits exclude and which was worked out to the most:
        // a^2 - 2 a a + a^2 for a = erf(20) - erf(21), of a remainder in a long division, took 10 s.
        private static bool EnclosureExcludesUncached(Entity node, Complex exact)
            => node.Nodes.Any(static part => part is Erff or Erfcf) && ErrorFunctionTails(node) is { } tails
                ? !Functions.IdenticalZero.CancelsOverItsAtoms(node - exact) && TailsExclude(tails, exact)
                : EnclosureExcludesUncached(RationalTermsApart(node), exact);

        private static bool EnclosureExcludesUncached((Entity? NotRational, Complex Offset) parts, Complex exact)
        {
            var (rest, offset) = parts;
            if (rest is null || (exact - offset) is not Complex { RealPart: Rational re, ImaginaryPart: Rational im })
                return false;
            return ExcludedByAnEnclosure(rest, (enclosure, _) => Excludes(enclosure.Re, re) || Excludes(enclosure.Im, im) || IsPastTheEnclosure(rest)) is not false;
        }

        /// <summary>
        /// Whether an enclosure of <paramref name="expr"/>, a constant, is shown by <paramref name="excludes"/> to leave out a
        /// value: true where one does; false where one in the digits <see cref="DigitsToEnclose"/> gives holds it and is as
        /// narrow as <see cref="DigitsToResolve"/> asks, or where there is no enclosure; null where every one up to
        /// <see cref="MaxEnclosureDigits"/> holds it and is wider, which decides nothing. One that came out wider, digits
        /// having been lost to a cancellation, is worked out again in as many more digits as it lost, and so is one that a
        /// part evaluated to a rational asks to be narrower, as <see cref="PartsEvaluatedToARational"/> reads.
        /// </summary>
        /// <remarks>
        /// The digits of <see cref="DigitsToEnclose"/> are those a cancellation of the parts' sizes takes, and a value can
        /// lose them more than once over: <c>sinh(1/10^300) 10^300</c> is <c>1 + 1.7 10^(-601)</c>, its parts' sizes are
        /// <c>10^(±300)</c>, and the eight hundred digits of its enclosure lose three hundred in <c>e^t - e^(-t)</c>. What is
        /// left, about <c>10^(-500)</c> wide, holds 1, and was taken as showing it: the constant was simplified to 1, as were
        /// <c>sinh(1/10^600) 10^600</c> and <c>sin(sqrt(2)/10^600) 10^600/sqrt(2)</c>. The width is what tells such an
        /// enclosure from one that holds the value because the value is in it.
        /// https://github.com/asc-community/AngouriMath/issues/3051
        /// </remarks>
        private static bool? ExcludedByAnEnclosure(Entity expr, System.Func<Numerics.PreciseComplexInterval, int, bool> excludes)
        {
            var digits = DigitsToEnclose(expr);
            var resolve = DigitsToResolve(expr);
            while (true)
            {
                var evaluation = Numerics.PreciseEvaluation.In(digits);
                if (evaluation.ValueOf(expr) is not { } enclosure)
                    return false;
                if (excludes(enclosure, digits))
                    return true;
                var lost = resolve - DigitsResolved(enclosure);
                // Not more than nothing, NaN included: an enclosure whose size and width are both past the exponents a
                // double holds is read as it always was.
                if (!(lost > 0))
                {
                    var (apart, unresolved) = (0.0, 0.0);
                    if (!PartsEvaluatedToARational(expr, evaluation, digits, resolve, ref apart, ref unresolved))
                        return null;
                    // A function flat to the fourth order at the rational a part was rounded onto takes the part's
                    // distance from it to the fourth power.
                    resolve = System.Math.Max(resolve, 4 * apart + System.Math.Max(WorkingDigits(), 25));
                    lost = System.Math.Max(resolve - DigitsResolved(enclosure), unresolved);
                    if (!(lost > 0))
                        return false;
                }
                if (digits >= MaxEnclosureDigits)
                    return null;
                // Rounded up to a hundred, as in DigitsToEnclose.
                digits = (int)System.Math.Min(System.Math.Ceiling((digits + lost) / 100) * 100, MaxEnclosureDigits);
            }
        }

        /// <summary>
        /// Reads the parts of <paramref name="expr"/> other than itself that evaluate to a rational, by their enclosures in
        /// <paramref name="evaluation"/>, in <paramref name="digits"/> digits: <paramref name="apart"/> becomes the most
        /// digits, relative to the larger of 1 and the rational, at which one is shown apart from its rational, a value only
        /// rounding made, and <paramref name="unresolved"/> the most digits one that holds its rational falls short of
        /// <paramref name="resolve"/> by. False where one is apart from its rational by more than the rounding onto a
        /// rational reaches, <see cref="MathS.Settings.DowncastingTolerance"/>: its value was lost to a cancellation past
        /// the working digits, and how far the whole is from what was computed from it is not read from any part.
        /// </summary>
        /// <remarks>
        /// The digits <see cref="DigitsToResolve"/> asks for are gauged by the sizes of the parts' values, and a value is no
        /// nearer a rational than they make it only where it moves as fast as its parts do. A function flat at a point
        /// squares the distance of its argument from it, and the argument's distance was not read at all where the argument
        /// evaluated to a rational: <c>sinh(1/10^300) 10^300 - 1</c> evaluates to 0 and is <c>1.7 10^(-601)</c>, and
        /// <c>cos</c> of it, <c>1 - 1.4 10^(-1202)</c>, was enclosed to seven hundred digits, held 1 and was simplified to
        /// 1; so were <c>cosh</c> of it, <c>e</c> to it less it, and the sine of a quarter turn more. The argument's own
        /// enclosure in those digits held 0 as well, having lost three hundred of them, and a part's enclosure is evidence
        /// only where it is as narrow as the whole's has to be. The whole's is now asked to be narrow to four times the
        /// digits of a part's distance, which a function flat to the fourth order takes: <c>t - sin(t)</c> is flat to the
        /// third, and <c>cos(t) - 1 + t^2/2</c> to the fourth, which <c>Simplify</c> writes with <c>t^2/2</c> multiplied
        /// out, so that no part of it is <c>t^2/2</c>. One flat to a higher order mostly has a part of its own evaluated to
        /// a rational the further distance is read from, as <c>cos(t) cosh(t)</c> has <c>cos(t)</c>. And a part far from the
        /// rational it evaluated to is read as no evidence at all: <c>10^300/2 (e^t - e^(-t))</c> at <c>t = 10^(-300)</c> is
        /// 1 and evaluates to 0, the difference having been rounded onto 0, and <c>cos(1) cos(a) + sin(1) sin(a)</c> of
        /// it, which is how <c>Simplify</c> writes <c>cos(a - 1)</c>, is as near 1 as <c>cos</c> of the residual.
        /// https://github.com/asc-community/AngouriMath/issues/3051
        /// </remarks>
        private static bool PartsEvaluatedToARational(Entity expr, Numerics.PreciseEvaluation evaluation, int digits, double resolve,
            ref double apart, ref double unresolved)
        {
            foreach (var part in expr.DirectChildren)
            {
                if (part is Number)
                    continue;
                // The evaluation that enclosed the whole has enclosed its parts on the way, and remembers them.
                if (part.Evaled is Complex { RealPart: Rational re, ImaginaryPart: Rational im } && evaluation.ValueOf(part) is { } enclosure)
                {
                    var digitsApart = System.Math.Min(DigitsApart(enclosure.Re, re, digits), DigitsApart(enclosure.Im, im, digits));
                    if (digitsApart < -OrderOfTen(MathS.Settings.DowncastingTolerance))
                        return false;
                    if (digitsApart < double.PositiveInfinity)
                        apart = System.Math.Max(apart, digitsApart);
                    else
                        unresolved = System.Math.Max(unresolved, resolve - DigitsResolved(enclosure));
                }
                if (!PartsEvaluatedToARational(part, evaluation, digits, resolve, ref apart, ref unresolved))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// The digits, relative to the larger of 1 and <paramref name="value"/>, at which <paramref name="interval"/>, worked
        /// out in <paramref name="digits"/> digits, is apart from <paramref name="value"/>; infinity where it holds it. The
        /// rational is taken in more digits than the interval, and a gap finer than that is read as more digits still.
        /// </summary>
        private static double DigitsApart(Numerics.PreciseInterval interval, Rational value, int digits)
        {
            if (!Excludes(interval, value))
                return double.PositiveInfinity;
            var rational = PeterO.Numbers.EDecimal.FromEInteger(value.ERational.Numerator)
                .Divide(PeterO.Numbers.EDecimal.FromEInteger(value.ERational.Denominator), PeterO.Numbers.EContext.ForPrecision(digits + 50));
            var below = PeterO.Numbers.EContext.ForPrecisionAndRounding(8, PeterO.Numbers.ERounding.Down);
            var gap = interval.Low.CompareTo(rational) > 0 ? interval.Low.Subtract(rational, below) : rational.Subtract(interval.High, below);
            if (gap.Sign <= 0)
                return digits + 50;
            return System.Math.Max(0, OrderOfTen(rational.Abs())) - OrderOfTen(gap);
        }

        /// <summary>
        /// The digits, relative to the larger of 1 and its magnitude, to which an enclosure of <paramref name="expr"/> has to
        /// be narrow to be evidence about a rational it holds: those <see cref="DigitsToEnclose"/> asks for less the working
        /// digits, which are a margin for what an enclosure loses without a cancellation.
        /// </summary>
        private static double DigitsToResolve(Entity expr)
            => System.Math.Max(WorkingDigits(), 25) + 2 * Spread(expr);

        /// <summary>
        /// The decimal digits to which <paramref name="enclosure"/> is narrow, relative to the larger of 1 and its
        /// magnitude: its width's decimal exponent taken from the magnitude's.
        /// </summary>
        private static double DigitsResolved(Numerics.PreciseComplexInterval enclosure)
        {
            var scale = System.Math.Max(0, System.Math.Max(OrderOfTen(enclosure.Re.Magnitude), OrderOfTen(enclosure.Im.Magnitude)));
            return scale - System.Math.Max(OrderOfTen(Width(enclosure.Re)), OrderOfTen(Width(enclosure.Im)));
        }

        /// <summary>The width of <paramref name="interval"/>, to a few digits.</summary>
        private static PeterO.Numbers.EDecimal Width(Numerics.PreciseInterval interval)
            => interval.High.Subtract(interval.Low, PeterO.Numbers.EContext.ForPrecisionAndRounding(8, PeterO.Numbers.ERounding.Up));

        /// <summary>The decimal exponent of <paramref name="value"/>, about; minus infinity for 0.</summary>
        private static double OrderOfTen(PeterO.Numbers.EDecimal value)
        {
            if (value.IsZero)
                return double.NegativeInfinity;
            if (!value.IsFinite)
                return double.PositiveInfinity;
            var digits = value.Mantissa.Abs().GetUnsignedBitLengthAsInt64() * 0.30103;
            return value.Exponent.CanFitInInt64() ? value.Exponent.ToInt64Unchecked() + digits
                : value.Exponent.Sign < 0 ? double.NegativeInfinity : double.PositiveInfinity;
        }

        /// <summary>
        /// <see cref="EnclosureExcludes"/> for a node with error functions in it, read by <see cref="ErrorFunctionTails"/>
        /// into <paramref name="parts"/>. Where all that is left beside the rational terms is tails of one sign, the
        /// value is not the rational terms, and no enclosure is needed: one of <c>erfc(60)</c>, near <c>10^(-1565)</c>,
        /// is worked out to two thousand digits, which takes a second.
        /// </summary>
        private static bool TailsExclude((Entity? Others, Complex Offset, List<(Rational Coefficient, Entity Tail)> Tails) parts, Complex exact)
        {
            var (others, offset, tails) = parts;
            if (others is null && exact == offset && (tails.All(static tail => tail.Coefficient.IsPositive) || tails.All(static tail => tail.Coefficient.IsNegative)))
                return true;
            var rest = others;
            foreach (var (coefficient, tail) in tails)
                rest = rest is null ? coefficient * tail : rest + coefficient * tail;
            return EnclosureExcludesUncached((rest, offset), exact);
        }

        /// <summary>
        /// <paramref name="node"/>, a number, read through sums, differences and rational multiples as its rational terms,
        /// added up; the error functions of real constants in it, each written as the limit it tends to and the
        /// complementary function of the distance from it, <c>erf(a) = 1 - erfc(a)</c>, <c>erf(-a) = -1 + erfc(a)</c> and
        /// <c>erfc(-a) = 2 - erfc(a)</c> for <c>a &gt;= 2</c>, the limits taken with the rational terms and each tail
        /// <c>erfc(a)</c> with its coefficient, added up by argument; and the sum of the other terms, null where there are
        /// none. Null where there is no tail.
        /// </summary>
        /// <remarks>
        /// <c>erf(28)</c>, <c>1 - 6.6 10^(-343)</c>, is within the rounding of 1, and an enclosure of it to the hundreds of
        /// digits its size asks for holds 1; one of <c>erfc(28)</c> holds its value to as many digits relatively, and leaves
        /// 0 out. So <c>erf(28)</c> was 1 and <c>2 + (1 - erf(28))</c> was 2, and <c>x^2 - 2 sqrt(2) x + 2 + (1 - erf(28)) = 0</c>,
        /// whose roots are not real, was answered <c>{ sqrt(2) }</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </remarks>
        private static (Entity? Others, Complex Offset, List<(Rational Coefficient, Entity Tail)> Tails)? ErrorFunctionTails(Entity node)
        {
            Entity? others = null;
            Complex offset = Integer.Zero;
            var tails = new List<(Rational Coefficient, Entity Tail)>();
            var readThrough = false;
            void Add(Entity term, Rational scale)
            {
                switch (term)
                {
                    case Sumf(var left, var right):
                        Add(left, scale);
                        Add(right, scale);
                        break;
                    case Minusf(var left, var right):
                        Add(left, scale);
                        Add(right, Times(scale, Integer.MinusOne));
                        break;
                    // The factor as written, before it is simplified: 4 * 1 * (3 - erf(28)).
                    case Mulf(var left, var right) when IsRationalArithmetic(left) && left.InnerSimplified is Rational factor:
                        Add(right, Times(scale, factor));
                        break;
                    case Mulf(var left, var right) when IsRationalArithmetic(right) && right.InnerSimplified is Rational factor:
                        Add(left, Times(scale, factor));
                        break;
                    case Divf(var dividend, var divisor) when IsRationalArithmetic(divisor) && divisor.InnerSimplified is Rational { IsZero: false } by:
                        Add(dividend, Rational.Create(scale.ERational / by.ERational));
                        break;
                    case Complex { RealPart: Rational, ImaginaryPart: Rational } number:
                        offset += scale * number;
                        break;
                    case Erff(var argument) when SignOfARealConstant(argument) is { } sign:
                        offset += scale * sign;
                        Tail(sign > 0 ? argument : -argument, Times(scale, Integer.Create(-sign)));
                        break;
                    case Erfcf(var argument) when SignOfARealConstant(argument) is { } sign:
                        if (sign > 0)
                            Tail(argument, scale);
                        else
                        {
                            offset += scale * 2;
                            Tail(-argument, Times(scale, Integer.MinusOne));
                        }
                        break;
                    default:
                        var read = ThroughTheTails(term);
                        readThrough |= !ReferenceEquals(read, term);
                        var scaled = scale == Integer.One ? read : scale * read;
                        others = others is null ? scaled : others + scaled;
                        break;
                }
            }
            void Tail(Entity argument, Rational coefficient)
            {
                argument = argument.InnerSimplified;
                for (var i = 0; i < tails.Count; i++)
                    if (tails[i].Tail is Erfcf(var known) && known == argument)
                    {
                        tails[i] = (Times(tails[i].Coefficient, Integer.One, coefficient), tails[i].Tail);
                        return;
                    }
                tails.Add((coefficient, MathS.Erfc(argument)));
            }
            Add(node, Integer.One);
            tails.RemoveAll(static tail => tail.Coefficient.IsZero);
            return tails.Count == 0 && !readThrough ? null : (others, offset, tails);

            static Rational Times(Rational scale, Rational factor, Rational? plus = null)
                => Rational.Create(plus is null ? scale.ERational * factor.ERational : scale.ERational * factor.ERational + plus.ERational);

            // Only an argument at least 2 from 0, where erf is within 0.005 of its limit: erf(10^-60), near 1.1 10^-60, is no
            // tail of 1, and read as one it would be enclosed past sixty more digits than as written.
            static int? SignOfARealConstant(Entity argument)
                => !argument.Vars.Any() && argument.Evaled is Real { IsFinite: true } real && real.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.FromInt32(2)) >= 0
                    ? (real.IsNegative ? -1 : 1) : null;
        }

        /// <summary>
        /// <paramref name="constant"/> with the limits its error functions tend to added up and their tails written:
        /// <c>1 - erf(20)</c>, which evaluates to 0, as <c>erfc(20)</c>, which evaluates to <c>5.4 10^(-176)</c>. Itself where
        /// there is no tail in it. https://github.com/asc-community/AngouriMath/issues/3097
        /// </summary>
        internal static Entity WithErrorFunctionTailsWritten(Entity constant)
        {
            if (!constant.Nodes.Any(static part => part is Erff or Erfcf) || ErrorFunctionTails(constant) is not var (others, offset, tails))
                return constant;
            Entity written = offset;
            if (others is not null)
                written += others;
            foreach (var (coefficient, tail) in tails)
                written += coefficient * tail;
            return written.InnerSimplified;
        }

        /// <summary>
        /// <paramref name="term"/>, a term of a sum <see cref="ErrorFunctionTails"/> reads, with each factor, quotient or
        /// base of a power in it that is tails alone, its limits cancelling, written as those tails: <c>(1 - erf(25))^2</c>
        /// as <c>erfc(25)^2</c>. As written, its enclosure holds 0 at the digits the tails ask for, and
        /// <c>(3 + (1 - erf(25))^2) / 4</c>, which is <c>3/4 + 1.7 10^(-547)</c>, was simplified to <c>3/4</c>, so that
        /// <c>4 x^4 - 4 sqrt(2) x + 3 + (1 - erf(25))^2 = 0</c>, which has no real root, was answered <c>{ sqrt(2)/2 }</c>.
        /// <paramref name="term"/> itself where nothing in it is.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        private static Entity ThroughTheTails(Entity term)
        {
            if (!term.Nodes.Any(static part => part is Erff or Erfcf))
                return term;
            switch (term)
            {
                case Mulf(var left, var right) when (Factor(left), Factor(right)) is var (l, r) && !(ReferenceEquals(l, left) && ReferenceEquals(r, right)):
                    return l * r;
                case Divf(var left, var right) when (Factor(left), Factor(right)) is var (l, r) && !(ReferenceEquals(l, left) && ReferenceEquals(r, right)):
                    return l / r;
                case Powf(var @base, var exponent) when !exponent.Nodes.Any(static part => part is Erff or Erfcf) && Factor(@base) is var b && !ReferenceEquals(b, @base):
                    return MathS.Pow(b, exponent);
                default:
                    return term;
            }

            static Entity Factor(Entity factor)
            {
                if (factor is Sumf or Minusf or Mulf or Divf && ErrorFunctionTails(factor) is { Others: null } parts && parts.Offset == Integer.Zero)
                {
                    Entity? sum = null;
                    foreach (var (coefficient, tail) in parts.Tails)
                    {
                        var scaled = coefficient == Integer.One ? tail : coefficient * tail;
                        sum = sum is null ? scaled : sum + scaled;
                    }
                    return sum ?? Integer.Zero;
                }
                return ThroughTheTails(factor);
            }
        }

        private static bool Excludes(Numerics.PreciseInterval interval, Rational value)
            => CompareToTheRational(interval.Low, value.ERational) > 0 || CompareToTheRational(interval.High, value.ERational) < 0;

        /// <summary>
        /// <paramref name="x"/> against <paramref name="r"/>, by their signs and then their decimal sizes where those
        /// decide it, and exactly only where they do not: a bound of an enclosure past the exponents a value can have,
        /// as of <c>sec(7 10^10 + 10^50 i)</c>, is written with an exponent of about <c>-10^50</c>, and made a rational it
        /// asked for that power of ten.
        /// </summary>
        private static int CompareToTheRational(PeterO.Numbers.EDecimal x, PeterO.Numbers.ERational r)
        {
            if (x.IsFinite && r.IsFinite && x.Sign != r.Sign)
                return x.Sign.CompareTo(r.Sign);
            if (x.IsFinite && r.IsFinite && !x.IsZero)
            {
                // 10^(size - 1) <= |x| < 10^size, and 10^(digits - 1) < |r| < 10^(digits + 1).
                var size = x.Exponent.Add(x.Mantissa.Abs().GetDigitCountAsEInteger());
                var digits = r.Numerator.Abs().GetDigitCountAsEInteger().Subtract(r.Denominator.GetDigitCountAsEInteger());
                if (size.CompareTo(digits.Subtract(1)) <= 0)
                    return -x.Sign;
                if (size.Subtract(1).CompareTo(digits.Add(1)) >= 0)
                    return x.Sign;
            }
            return PeterO.Numbers.ERational.FromEDecimal(x).CompareTo(r);
        }

        /// <summary>
        /// <paramref name="node"/> as the sum of its terms that are not rational, null where there are none, and of the
        /// rational ones, added up. A node that is not a sum or a difference is its own first part.
        /// </summary>
        private static (Entity? NotRational, Complex Offset) RationalTermsApart(Entity node)
        {
            if (node is not (Sumf or Minusf))
                return (node, Integer.Zero);
            Entity? rest = null;
            Complex offset = Integer.Zero;
            void Add(Entity term, bool negated)
            {
                switch (term)
                {
                    case Sumf(var left, var right):
                        Add(left, negated);
                        Add(right, negated);
                        break;
                    case Minusf(var left, var right):
                        Add(left, negated);
                        Add(right, !negated);
                        break;
                    case Complex { RealPart: Rational, ImaginaryPart: Rational } number:
                        offset = negated ? offset - number : offset + number;
                        break;
                    default:
                        rest = rest is null ? (negated ? -term : term) : negated ? rest - term : rest + term;
                        break;
                }
            }
            Add(node, false);
            return (rest, offset);
        }

        /// <summary>The most digits an enclosure of <see cref="IsARationalOnlyRoundingMade"/> is worked out to.</summary>
        private const int MaxEnclosureDigits = 2000;

        /// <summary>
        /// Twice the working digits, and twice the largest decimal exponent, either way, of a value in
        /// <paramref name="expr"/>, up to <see cref="MaxEnclosureDigits"/>: a value its parts' sizes cancel to is told
        /// from a rational near it by as many digits as the cancellation takes.
        /// </summary>
        private static int DigitsToEnclose(Entity expr)
        {
            var working = WorkingDigits();
            // Rounded up to a hundred, so that the contexts, and the constants cached by context, are shared.
            var digits = System.Math.Min(System.Math.Max(2.0 * working, 50) + 2 * Spread(expr), MaxEnclosureDigits);
            return (int)System.Math.Min(System.Math.Ceiling(digits / 100) * 100, MaxEnclosureDigits);
        }

        /// <summary>
        /// Whether the digits <see cref="DigitsToEnclose"/> would give <paramref name="expr"/> are more than
        /// <see cref="MaxEnclosureDigits"/>, so that its enclosure is narrower than a cancellation of its parts' sizes can
        /// leave it from a rational, and holding the rational is no evidence that the value is it. Such a value is not taken
        /// as the rational: <c>cosh(1/10^1000)</c>, <c>1 + 5 10^(-2001)</c>, was simplified to 1, and so were
        /// <c>sqrt(1 + 10^(-2001))</c> and <c>cos(sqrt(2)/10^1000)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3044
        /// </summary>
        private static bool IsPastTheEnclosure(Entity expr)
            => System.Math.Max(2.0 * WorkingDigits(), 50) + 2 * Spread(expr) > MaxEnclosureDigits;

        /// <summary>The largest decimal exponent, either way, of a value in <paramref name="expr"/>, as <see cref="DigitsToEnclose"/> reads it.</summary>
        private static double Spread(Entity expr)
        {
            var spread = 0.0;
            foreach (var part in expr.Nodes)
            {
                if (part.Evaled is Complex value)
                    spread = System.Math.Max(spread, System.Math.Max(
                        System.Math.Max(DecimalExponent(value.RealPart.EDecimal), DecimalExponent(value.ImaginaryPart.EDecimal)),
                        System.Math.Max(DenominatorDigits(value.RealPart), DenominatorDigits(value.ImaginaryPart))));
                if (TailOrder(part) is { } order)
                    spread = System.Math.Max(spread, order);
            }
            return spread;
        }

        /// <summary>
        /// The digits of the denominator of <paramref name="value"/>, where it is a rational; 0 otherwise. A rational is as
        /// far from a simpler rational as its denominator is large, and a value of it is told from that rational by as many
        /// digits, whatever its size: <c>sqrt(1 + 10^(-800))</c> is <c>5 10^(-801)</c> from 1, and was enclosed to two
        /// hundred digits, the parts' sizes being near 1, and simplified to 1.
        /// https://github.com/asc-community/AngouriMath/issues/3044
        /// </summary>
        private static double DenominatorDigits(Real value)
            => value is Rational { ERational.Denominator: var denominator } && !denominator.IsZero && !denominator.Equals(PeterO.Numbers.EInteger.One)
                ? denominator.GetUnsignedBitLengthAsInt64() * 0.30103
                : 0;

        /// <summary>
        /// The decimal order of the distance of <paramref name="part"/>, an error function of a real constant at least 2 from
        /// 0, from the limit it tends to, <c>erfc(|a|)</c>, near <c>e^(-a^2) / (|a| sqrt(pi))</c>; null for anything else.
        /// Evaluated, <c>erf(25)</c> is 1, and a value it is part of can be <c>10^(-274)</c> from a rational with no part of it
        /// evaluating to anything so small: the root of Ferrari's resolvent for <c>4 x^4 - 4 sqrt(2) x + 3 + (1 - erf(25))
        /// (sqrt(2) - 1) = 0</c>, <c>1 + 3.8 10^(-275)</c>, was enclosed to two hundred digits and simplified to 1, and the
        /// roots written with it were no roots.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        private static double? TailOrder(Entity part)
        {
            var argument = part switch
            {
                Erff(var inner) => inner,
                Erfcf(var inner) => inner,
                _ => null
            };
            if (argument is null || argument.Vars.Count > 0 || argument.Evaled is not Real { IsFinite: true } real)
                return null;
            var a = System.Math.Abs(real.EDecimal.ToDouble());
            if (a < 2)
                return null;
            return a * a * 0.4342944819032518 + System.Math.Log10(a * 1.7724538509055159);
        }

        /// <summary>The digits of the decimal context in force, or 100 where it does not bound them.</summary>
        private static int WorkingDigits()
        {
            var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
            return !precision.IsZero && precision.CanFitInInt32() ? precision.ToInt32Unchecked() : 100;
        }

        /// <summary>The magnitude of the decimal exponent of <paramref name="value"/>, about; 0 for 0 and an infinity.</summary>
        private static double DecimalExponent(PeterO.Numbers.EDecimal value)
        {
            if (!value.IsFinite || value.IsZero)
                return 0;
            if (!value.Exponent.CanFitInInt64())
                return MaxEnclosureDigits;
            return System.Math.Abs(value.Exponent.ToInt64Unchecked() + value.Mantissa.Abs().GetUnsignedBitLengthAsInt64() * 0.30103);
        }

        /// <summary>
        /// Whether <paramref name="value"/>, the <c>NaN</c> <paramref name="node"/> evaluates to, is one only the working
        /// digits made: a part of it is a trigonometric function of a finite argument whose sine is <c>NaN</c>, for want of
        /// the digits that place the argument within its period. <c>e^1000</c> is about <c>2e434</c>, and in a hundred
        /// digits its tangent, secant and cosecant were <c>NaN</c>, and were simplified to it, where each is a number.
        /// https://github.com/asc-community/AngouriMath/issues/2775
        /// </summary>
        private static bool IsANaNOnlyLostDigitsMade(Entity node, Entity value)
        {
            if (!value.IsNaN)
                return false;
            foreach (var part in node.Nodes)
                if (part is Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf
                    && part.DirectChildren[0].Evaled is Complex number && Number.PartsAreFinite(number) && Number.Sin(number).IsNaN)
                    return true;
            return false;
        }

        /// <summary>
        /// Whether <paramref name="value"/>, the <c>NaN</c> <paramref name="node"/> evaluates to, is that of a part divided by
        /// an expression, or of a power of one, whose 0 only rounding made: <c>1/(1 - erf(20))</c>, <c>1.9 10^175</c>, was
        /// <c>NaN</c>, and so was every entry of the inverse of <c>[[1, erf(20)], [1, 1]]</c>. A part that has no value
        /// otherwise is <c>NaN</c> itself, and the node with it. https://github.com/asc-community/AngouriMath/issues/3129
        /// For v3, which removes the rounding, to take out:
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        private static bool IsANaNOfADivisionByARoundedZero(Entity node, Entity value)
        {
            if (!value.IsNaN)
                return false;
            foreach (var part in node.Nodes)
                if (part is Divf(_, var divisor) && IsZeroOnlyByRounding(divisor) || part is Powf(var @base, _) && IsZeroOnlyByRounding(@base)
                    || part is Providedf(_, var predicate) && predicate.Evaled is Boolean && RestsOnARounding(predicate))
                    return true;
            return false;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> evaluates to a 0 only rounding made, as <c>1 - erf(20)</c> does and so
        /// <c>x (1 - erf(20))</c>, or to it under a condition, as <c>ln(x) (1 - erf(20))</c> does. Such an expression stays
        /// written, and nothing is to be divided by the 0 or decided from it.
        /// https://github.com/asc-community/AngouriMath/issues/3102
        /// </summary>
        internal static bool IsZeroOnlyByRounding(Entity expr)
        {
            if (expr is Number)
                return false;
            var value = expr.Evaled;
            while (value is Providedf(var inner, _))
                value = inner;
            return value is Complex { IsZero: true } && IsAValueOnlyRoundingMade(expr, value);
        }

        /// <summary>
        /// Whether <paramref name="value"/> is shown not to be the value of <paramref name="expr"/>, which has no
        /// variables: their enclosures, in the digits <see cref="IsARationalOnlyRoundingMade"/> takes, are apart. A table
        /// of exact values is read by an evaluation that agrees with an entry to the working digits, and an angle nearer
        /// than that to one was read as it: <c>sin(1/10^99)</c> was 0. https://github.com/asc-community/AngouriMath/issues/2775
        /// </summary>
        internal static bool IsShownNotToBe(Entity expr, Entity value)
        {
            var evaluation = Numerics.PreciseEvaluation.In(DigitsToEnclose(expr));
            return evaluation.ValueOf(expr) is { } left && evaluation.ValueOf(value) is { } right
                   && (Apart(left.Re, right.Re) || Apart(left.Im, right.Im));
        }

        /// <summary>
        /// Whether <paramref name="value"/>, an exact value a table holds for <paramref name="expr"/>, is not shown apart
        /// from it in digits that would show it: not by <see cref="IsShownNotToBe"/>, in digits not cut short by
        /// <see cref="MaxEnclosureDigits"/>. <c>cos(sqrt(2)/10^1000)</c> is <c>10^(-2000)</c> from 1, and was read as it.
        /// https://github.com/asc-community/AngouriMath/issues/3044
        /// An enclosure that holds <paramref name="value"/> shows it only where it is narrow, as
        /// <see cref="ExcludedByAnEnclosure"/> asks. https://github.com/asc-community/AngouriMath/issues/3051
        /// </summary>
        internal static bool IsNotShownApart(Entity expr, Entity value)
            => !IsPastTheEnclosure(expr)
               && ExcludedByAnEnclosure(expr, (enclosure, digits) => Numerics.PreciseEvaluation.Of(value, digits) is { } exact
                                                                   && (Apart(enclosure.Re, exact.Re) || Apart(enclosure.Im, exact.Im))) is false;

        private static bool Apart(Numerics.PreciseInterval left, Numerics.PreciseInterval right)
            => left.High.CompareTo(right.Low) < 0 || right.High.CompareTo(left.Low) < 0;

        /// <summary>
        /// Whether the value of <paramref name="expr"/> is one only the decimals' exponent range made, so that a rule reading
        /// it as exact reads another number: <c>sin(e^(-400000))</c> looked its argument up in the table of sines as 0.
        /// https://github.com/asc-community/AngouriMath/issues/2753
        /// </summary>
        internal static bool RestsOnARounding(Entity expr)
            => expr is not Number && expr.Evaled is (Number or Boolean) and var value && IsAValueOnlyRoundingMade(expr, value);

        /// <summary>
        /// The sign of <paramref name="expr"/> where its parts prove it a nonzero real of magnitude below
        /// <paramref name="bound"/>, a rational in (0, 1]; <see langword="null"/> where they do not. Read from the
        /// structure and never from the decimals, which flush <c>e^(-400000)</c> to 0: a power of a base above 1 to a
        /// negative exponent, a power of a base inside the bound to an exponent of at least 1, a rational at most 1 in
        /// magnitude over a part above <c>1 / bound</c>, and products of those. It is what <c>floor</c>, <c>ceil</c>,
        /// <c>round</c> and <c>mod 1</c> of such a value need, and the decimal that was read for it was 0.
        /// https://github.com/asc-community/AngouriMath/issues/2753
        /// </summary>
        internal static int? SignWithMagnitudeBelow(Entity expr, Rational bound)
        {
            switch (expr)
            {
                case Rational r:
                    return !r.ERational.IsZero && r.ERational.Abs().CompareTo(bound.ERational) < 0 ? r.ERational.Sign : null;
                case Variable { IsConstant: true } constant:
                    return constant.Evaled is Real { IsFinite: true } value && !value.IsZero
                        && PeterO.Numbers.ERational.FromEDecimal(value.EDecimal.Abs()).CompareTo(bound.ERational) < 0 ? value.EDecimal.Sign : null;
                case Powf(var @base, var exponent):
                    if (Exceeds(@base, Integer.One) && SignOfANonzero(exponent) == -1
                        && (bound.ERational.CompareTo(PeterO.Numbers.ERational.One) == 0
                            || exponent is Rational atMostMinusOne && atMostMinusOne.ERational.CompareTo(PeterO.Numbers.ERational.FromInt32(-1)) <= 0
                               && Exceeds(@base, (Rational)(Integer.One / bound))))
                        return 1;
                    if (SignWithMagnitudeBelow(@base, bound) == 1 && exponent is Rational atLeastOne
                        && atLeastOne.ERational.CompareTo(PeterO.Numbers.ERational.One) >= 0)
                        return 1;
                    return null;
                case Divf(var numerator, var denominator):
                    if (SignOfANonzero(numerator) is { } sign && MagnitudeAtMost(numerator) is { } most
                        && Exceeds(denominator, Rational.Create(most.Divide(bound.ERational))))
                        return sign;
                    return Exceeds(denominator, Integer.One) ? SignWithMagnitudeBelow(numerator, bound) : null;
                case Mulf(Integer { EInteger: var minusOne }, var factor) when minusOne.Equals(PeterO.Numbers.EInteger.FromInt32(-1)):
                    return -SignWithMagnitudeBelow(factor, bound);
                case Mulf(var left, var right):
                    return SignWithMagnitudeBelow(left, bound) * SignWithMagnitudeBelow(right, Integer.One);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Whether <c>base ^ exponent</c>, for a base above 1 and an exponent of at least 1, is above <paramref name="bound"/>:
        /// a rational below the base and above 1, to the whole part of the exponent, is, where the exponent's whole part
        /// is at least the base-2 logarithm of the bound, bounded above by its bits, over that of the rational, bounded
        /// below. <c>e^400000</c> is above 3 though <c>e</c> is not.
        /// </summary>
        private static bool PowerExceeds(Entity @base, PeterO.Numbers.ERational exponent, PeterO.Numbers.ERational bound)
        {
            if (!Exceeds(@base, Integer.One) || MagnitudeAtMost(@base) is null || @base.Evaled is not Real { IsFinite: true } value)
                return false;
            // Halfway from 1 to the base, which its hundred digits cannot have rounded past.
            var below = 1 + (value.EDecimal.ToDouble() - 1) / 2;
            if (!(below > 1) || double.IsInfinity(below))
                return false;
            var boundBits = bound.Numerator.GetUnsignedBitLengthAsInt64() - bound.Denominator.GetUnsignedBitLengthAsInt64() + 1;
            var whole = exponent.Numerator.Divide(exponent.Denominator);
            var needed = Math.Ceiling(Math.Max(boundBits, 1) / Math.Log(below, 2)) + 1;
            return needed < 1e15 && whole.CompareTo(PeterO.Numbers.EInteger.FromInt64((long)needed)) >= 0;
        }

        /// <summary>
        /// A whole number at least the magnitude of <paramref name="expr"/>, a real of exact numbers and constants whose
        /// value is finite and its own: the rational's own magnitude, or one more than the floor of the decimal's, which a
        /// hundred digits cannot have rounded past. <see langword="null"/> otherwise.
        /// </summary>
        private static PeterO.Numbers.ERational? MagnitudeAtMost(Entity expr)
            => expr switch
            {
                Rational r => r.ERational.Abs(),
                _ when expr.Evaled is Real { IsFinite: true } value && IsOfExactNumbers(expr) && !RestsOnARounding(expr)
                    => PeterO.Numbers.ERational.FromEInteger(value.EDecimal.Abs().Floor().ToEInteger().Add(PeterO.Numbers.EInteger.One)),
                _ => null
            };

        /// <summary>
        /// Whether the parts of <paramref name="expr"/> prove it a real above <paramref name="bound"/>, a rational of at
        /// least 1: a rational or a constant above it, a power of a base above it to an exponent of at least 1, a product
        /// of a part above it and one above 1, or a sum of a part above it and a positive one.
        /// https://github.com/asc-community/AngouriMath/issues/2753
        /// </summary>
        private static bool Exceeds(Entity expr, Rational bound) => expr switch
        {
            Rational r => r.ERational.CompareTo(bound.ERational) > 0,
            Variable { IsConstant: true } constant => constant.Evaled is Real { IsFinite: true } value
                && PeterO.Numbers.ERational.FromEDecimal(value.EDecimal).CompareTo(bound.ERational) > 0,
            Powf(var @base, Rational exponent) => exponent.ERational.CompareTo(PeterO.Numbers.ERational.One) >= 0
                && (Exceeds(@base, bound) || PowerExceeds(@base, exponent.ERational, bound.ERational)),
            Powf(var @base, var exponent) => bound.ERational.CompareTo(PeterO.Numbers.ERational.One) == 0
                && Exceeds(@base, Integer.One) && SignOfANonzero(exponent) == 1,
            Mulf(var left, var right) => Exceeds(left, bound) && Exceeds(right, Integer.One) || Exceeds(right, bound) && Exceeds(left, Integer.One),
            Sumf(var left, var right) => Exceeds(left, bound) && SignOfANonzero(right) == 1 || Exceeds(right, bound) && SignOfANonzero(left) == 1,
            _ => false
        };

        /// <summary>
        /// Whether <paramref name="part"/> is finite as written and an infinity, or <c>NaN</c>, as evaluated. A sum, a
        /// product or a power of exact finite numbers, the power's base not zero, is exact and finite, and is an infinity
        /// only where the context's exponent range rounds it onto one: an exact power too large to build is the decimal,
        /// and a complex product's parts are decimals, so <c>2^(10^10)</c> and <c>(3 + 4i)^2000</c> are infinite as
        /// evaluated. An infinity counts as exact, and every expression holding one was simplified to it. An operand that
        /// is a decimal already is not asked about: its power past the range is the decimal's <c>+oo</c>, as it was.
        /// <para>
        /// An operand written exactly whose value is a decimal, <c>sqrt(2)</c> or <c>pi</c>, is finite all the same:
        /// <c>2^4000 sqrt(2)</c> is about <c>1.9e1204</c>, past the range, and its <c>+oo</c> was taken as the
        /// value of the product, so <c>Simplify</c> answered <c>+oo</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2615
        /// </para>
        /// <para>
        /// So is a quotient, and a <c>NaN</c> such an infinity made: <c>e^400000</c> evaluates to <c>+oo</c>, so
        /// <c>e^400000 / e^399999</c> evaluated to <c>+oo / +oo</c>, which is <c>NaN</c>, and was simplified to it, where
        /// it is <c>e</c>. https://github.com/asc-community/AngouriMath/issues/2753
        /// </para>
        /// </summary>
        private static bool IsFiniteRoundedOntoAnInfinity(Entity part)
            => part is Sumf or Minusf or Mulf or Divf or Powf or Factorialf or Sinf or Cosf or Erff
               && part.Evaled is Complex evaluated && !Number.PartsAreFinite(evaluated)
               && IsFiniteAsWritten(part);

        /// <summary>
        /// Whether <paramref name="expr"/> is a finite number whatever its decimals evaluate to: its value is finite, or it
        /// is written of exact numbers and constants by sums, differences and products of finite parts, quotients by parts
        /// that cannot be 0, powers of parts that cannot be 0 to finite exponents, and the functions that are finite at
        /// every finite argument but their poles: the factorial, and so the gamma function, away from the negative
        /// integers, and sine, cosine and erf everywhere. <c>e^400000</c> is about
        /// <c>1e173717</c>, past the decimals' exponent range, and evaluates to <c>+oo</c>; it is no more infinite than
        /// <c>e^400000 + 1</c> or <c>1 / e^(-400000)</c>. A part with a decimal in it is not asked about: its value past the
        /// range is the decimal's <c>+oo</c>, as it was. <c>gamma(300000.5) / gamma(299999.5)</c> evaluated to
        /// <c>+oo / +oo</c> and was simplified to <c>NaN</c>, where it is <c>299999.5</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2753
        /// </summary>
        private static bool IsFiniteAsWritten(Entity expr)
            => expr.Evaled is Complex value && IsFiniteExactly(value)
               || expr is Sumf or Minusf or Mulf or Divf or Powf or Factorialf or Sinf or Cosf or Erff
                  && IsOfExactNumbers(expr) && IsFiniteByStructure(expr);

        /// <summary><see cref="IsFiniteAsWritten"/> of an expression of exact numbers, read through its structure.</summary>
        private static bool IsFiniteByStructure(Entity expr) => expr switch
        {
            _ when expr.Evaled is Complex value && IsFiniteExactly(value) => true,
            Sumf(var left, var right) => IsFiniteByStructure(left) && IsFiniteByStructure(right),
            Minusf(var left, var right) => IsFiniteByStructure(left) && IsFiniteByStructure(right),
            Mulf(var left, var right) => IsFiniteByStructure(left) && IsFiniteByStructure(right),
            Divf(var dividend, var divisor) => IsFiniteByStructure(dividend) && CannotBeZero(divisor),
            Powf(var @base, var exponent) => CannotBeZero(@base) && IsFiniteByStructure(@base) && IsFiniteByStructure(exponent),
            Factorialf(var argument) => argument.Evaled is Complex value && IsFiniteExactly(value)
                                        && !(value is Integer { EInteger.Sign: < 0 }),
            Sinf(var argument) => IsFiniteByStructure(argument),
            Cosf(var argument) => IsFiniteByStructure(argument),
            Erff(var argument) => IsFiniteByStructure(argument),
            _ => false
        };

        /// <summary>
        /// Whether <paramref name="expr"/> is a number or a constant that is not zero, or a product,
        /// a quotient or a power of those with a finite divisor or exponent.
        /// </summary>
        private static bool CannotBeZero(Entity expr) => expr switch
        {
            // A rational is zero only where it is 0: IsZero reads a number to within ten to the minus sixteen, and
            // 1/10^180 was taken for 0, so (1/10^180) sqrt(17863/6912), whose decimals flush to 0, was simplified to 0.
            // https://github.com/asc-community/AngouriMath/issues/2650
            Rational exactly => !exactly.ERational.IsZero,
            Complex number => !number.IsZero && IsFiniteExactly(number),
            Variable { IsConstant: true } constant => constant.Evaled is Complex { IsZero: false } value && IsFiniteExactly(value),
            Mulf(var left, var right) => CannotBeZero(left) && CannotBeZero(right),
            // A divisor or an exponent past the decimals' exponent range is finite all the same: 1 / e^400000 evaluates
            // to 0, and was simplified to it. https://github.com/asc-community/AngouriMath/issues/2753
            Divf(var dividend, var divisor) => CannotBeZero(dividend) && IsFiniteAsWritten(divisor),
            Powf(var @base, var exponent) => CannotBeZero(@base) && IsFiniteAsWritten(exponent),
            // The gamma function has no zeros, and is finite away from its poles.
            Factorialf => IsFiniteAsWritten(expr),
            _ => SignOfANonzero(expr) is not null
        };

        /// <summary>
        /// Whether <paramref name="number"/> is finite, a rational however large among them: <c>IsFinite</c> reads a
        /// rational through the decimals, and <c>2^3400</c> is past their range there, so <c>sqrt(2) / 2^3400</c>, which
        /// evaluates to 0, was not known to be a quotient that cannot be 0, and <c>Simplify</c> answered 0.
        /// https://github.com/asc-community/AngouriMath/issues/2615
        /// </summary>
        private static bool IsFiniteExactly(Complex number) => number is Rational || number.IsFinite;

        /// <summary>
        /// The sign of <paramref name="expr"/> where it is a real number or a constant that is not
        /// zero, or a product, a quotient, a power or a sum of those whose sign the parts decide;
        /// <see langword="null"/> where they do not.
        /// </summary>
        private static int? SignOfANonzero(Entity expr)
            // A sum, product, quotient or power of rational numbers whose sign the parts do not decide has the sign of its
            // value, which rational arithmetic keeps exact however small it is. The parts did not decide
            // 5/10^200 - 4/10^200, so sqrt(5/10^200 - 4/10^200), whose decimals flush to 0, was not known to be a
            // power that cannot be 0, and was taken for the 0 it evaluated to. The quartic formula takes such a square
            // root of its coefficients for a quartic whose roots are near 10^-30, and wrote the roots of another quartic.
            // https://github.com/asc-community/AngouriMath/issues/2650
            => SignByTheParts(expr) ?? (expr is Sumf or Minusf or Mulf or Divf or Powf && expr.Evaled is Rational { ERational: { IsZero: false } exactly }
                // x (1 - erf(20)) + 2 evaluates to 2, and is negative for x below -2 / (1 - erf(20)).
                // https://github.com/asc-community/AngouriMath/issues/3097
                && !(expr.Vars.Count > 0 && HasAPartRoundedPastTheRange(expr))
                // Nor is i (1 - erf(20)) + 2 real, whose value is 2 as well.
                // https://github.com/asc-community/AngouriMath/issues/3102
                && !(expr.Vars.Count == 0 && IsRoundedAndNotShownReal(expr)) ? exactly.Sign : null);

        /// <summary>
        /// Verdicts of <see cref="IsRoundedAndNotShownReal"/> by node and working digits, kept as
        /// <see cref="enclosureVerdicts"/> are. The sign of a sum asks it of every part of the sum, and of theirs: the
        /// inverse of <c>[[x (1 - tanh(60)), 1], [1, x]]</c>, simplified, took past 20 s with most of it in these enclosures.
        /// https://github.com/asc-community/AngouriMath/issues/3102
        /// </summary>
        [ThreadStatic] private static Dictionary<(Entity Node, int Digits), bool>? notShownRealVerdicts;

        /// <summary>
        /// Whether the value of <paramref name="constant"/> is one only rounding made and an enclosure does not show it real.
        /// </summary>
        private static bool IsRoundedAndNotShownReal(Entity constant)
        {
            var key = (constant, WorkingDigits());
            var verdicts = notShownRealVerdicts ??= new();
            if (verdicts.TryGetValue(key, out var known))
                return known;
            var verdict = RestsOnARounding(constant) && Numerics.PreciseEvaluation.Of(constant, DigitsToEnclose(constant)) is not { IsReal: true };
            if (verdicts.Count >= MaxEnclosureVerdicts)
                verdicts.Clear();
            verdicts[key] = verdict;
            return verdict;
        }

        /// <summary><see cref="SignOfANonzero"/> as the parts decide it.</summary>
        private static int? SignByTheParts(Entity expr) => expr switch
        {
            Rational exactly => exactly.ERational.IsZero ? null : exactly.ERational.Sign,
            Real number => !number.IsZero && number.IsFinite ? (number.IsPositive ? 1 : -1) : null,
            Variable { IsConstant: true } constant => constant.Evaled is Real { IsZero: false } value ? (value.IsPositive ? 1 : -1) : null,
            Mulf(var left, var right) => SignOfANonzero(left) * SignOfANonzero(right),
            Divf(var dividend, var divisor) => SignOfANonzero(dividend) * SignOfANonzero(divisor),
            Powf(var @base, Integer power) => SignOfANonzero(@base) is { } sign ? (power.EInteger.IsEven ? 1 : sign) : null,
            Powf(var @base, var exponent) => SignOfANonzero(@base) == 1 && exponent.Evaled is Real { IsFinite: true } ? 1 : null,
            Sumf(var left, var right) => SignOfANonzero(left) is { } sign && SignOfANonzero(right) == sign ? sign : null,
            Minusf(var left, var right) => SignOfANonzero(left) is { } sign && SignOfANonzero(right) == -sign ? sign : null,
            _ => null
        };

        /// <summary>
        /// Whether <paramref name="node"/> has a product, a quotient or a power of exact numbers that evaluates to the exact 0
        /// though none of its parts can be 0: its value is past the decimals' exponent range, ten to the minus a hundred by default, and
        /// flushed. Such a part is not 0, and an exact value of the whole that rests on it is not the whole's value:
        /// <c>-Q/2 + sqrt(Q^2/4 + P^3/27)</c>, the square root about <c>1.6e-180</c>, evaluated to the rational <c>-Q/2</c>, and
        /// the quartic formula wrote the roots of another quartic. Walked only where the whole evaluates to an exact
        /// number. https://github.com/asc-community/AngouriMath/issues/2650
        /// <para>
        /// Or a part that is finite and evaluates to an infinity, <see cref="IsFiniteRoundedOntoAnInfinity"/>: an exact value
        /// resting on one is no more the whole's value. https://github.com/asc-community/AngouriMath/issues/2753
        /// </para>
        /// <para>
        /// Or a product with a name in it whose 0 is a factor's that only rounding made, <see cref="IsAProductOfARoundedZero"/>:
        /// <c>x (1 - erf(20)) - 2</c> was <c>-2</c>, and <c>x (1 - erf(20)) = 2</c> <c>{ }</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3087
        /// </para>
        /// <para>
        /// Or a function read off an argument whose value only rounding made, <see cref="IsReadOffARoundedArgument"/>:
        /// <c>2 conj(1 - erf(20))</c> was 0. https://github.com/asc-community/AngouriMath/issues/3102
        /// </para>
        /// </summary>
        private static bool HasAPartRoundedPastTheRange(Entity node, bool mayHaveNames = true)
        {
            // Recursive and with the arithmetic nodes read directly, so that the walk allocates nothing: it runs on every
            // exact shortcut, and a stack and the children's enumerators were 1.5 KB on each differentiation.
            switch (node)
            {
                case Number or Variable:
                    return false;
                case Mulf or Divf or Powf when node.Evaled is Integer { IsZero: true } && CannotBeZero(node) && IsOfExactNumbers(node):
                    return true;
                case Mulf or Divf when node.Evaled is Integer { IsZero: true } && IsAProductOfARoundedZero(node, Integer.Zero) && node.Vars.Count > 0:
                    return true;
                case Sumf or Minusf or Mulf or Divf or Powf or Factorialf or Sinf or Cosf or Erff when IsFiniteRoundedOntoAnInfinity(node):
                    return true;
                // A sum with a name in it that cancels is the rest of it, and a term with none may be rounded:
                // x 0 + 1 - erf(20) was 0, which no enclosure of it tells, the name having no value. Asked of no sum inside one
                // with no name in it, where each would be walked again for the one around it.
                // https://github.com/asc-community/AngouriMath/issues/3102
                case Sumf(var left, var right):
                    mayHaveNames = mayHaveNames && HasAName(node);
                    return HasAPartRoundedPastTheRange(left, mayHaveNames) || HasAPartRoundedPastTheRange(right, mayHaveNames)
                           || mayHaveNames && (IsAConstantRestingOnARounding(left) || IsAConstantRestingOnARounding(right));
                case Minusf(var left, var right):
                    mayHaveNames = mayHaveNames && HasAName(node);
                    return HasAPartRoundedPastTheRange(left, mayHaveNames) || HasAPartRoundedPastTheRange(right, mayHaveNames)
                           || mayHaveNames && (IsAConstantRestingOnARounding(left) || IsAConstantRestingOnARounding(right));
                case Mulf(var left, var right):
                    return HasAPartRoundedPastTheRange(left, mayHaveNames) || HasAPartRoundedPastTheRange(right, mayHaveNames);
                case Divf(var left, var right):
                    return HasAPartRoundedPastTheRange(left, mayHaveNames) || HasAPartRoundedPastTheRange(right, mayHaveNames);
                case Powf(var left, var right):
                    return HasAPartRoundedPastTheRange(left, mayHaveNames) || HasAPartRoundedPastTheRange(right, mayHaveNames);
                default:
                    if (IsReadOffARoundedArgument(node))
                        return true;
                    var children = node.DirectChildren;
                    for (var i = 0; i < children.Count; i++)
                        if (HasAPartRoundedPastTheRange(children[i], mayHaveNames))
                            return true;
                    return false;
            }
        }

        /// <summary>Whether <paramref name="expr"/> has a variable in it that is not a constant, read as the walk above is, to allocate nothing.</summary>
        private static bool HasAName(Entity expr)
        {
            switch (expr)
            {
                case Variable variable:
                    return !variable.IsConstant;
                case Number:
                    return false;
                case Sumf(var left, var right):
                    return HasAName(left) || HasAName(right);
                case Minusf(var left, var right):
                    return HasAName(left) || HasAName(right);
                case Mulf(var left, var right):
                    return HasAName(left) || HasAName(right);
                case Divf(var left, var right):
                    return HasAName(left) || HasAName(right);
                case Powf(var left, var right):
                    return HasAName(left) || HasAName(right);
                default:
                    var children = expr.DirectChildren;
                    for (var i = 0; i < children.Count; i++)
                        if (HasAName(children[i]))
                            return true;
                    return false;
            }
        }

        private static bool IsAConstantRestingOnARounding(Entity part) => part is not (Number or Variable) && !HasAName(part) && RestsOnARounding(part);

        /// <summary>
        /// Whether every number in <paramref name="part"/> is exact. A part with a decimal in it, such as a root that
        /// Newton's method found, is a decimal approximation already, and one far below the exponent range was folded to 0
        /// before as well: keeping it whole left <c>10^-220</c> times a Newton root standing in a residual, and the solver
        /// gave no roots at all for an equation that has two.
        /// </summary>
        private static bool IsOfExactNumbers(Entity part)
        {
            foreach (var node in part.Nodes)
                if (node is Number { IsExact: false })
                    return false;
            return true;
        }

        /// <summary>
        /// For two-argument nodes
        /// Used in InnerSimplify and InnerEval
        /// Allows to avoid looking over all the combinations with piecewise, tensor, finiteset
        /// </summary>
        /// <param name="left">
        /// Left argument
        /// </param>
        /// <param name="right">
        /// Right argument
        /// </param>
        /// <param name="operation">
        /// That is the main switch for the types. It must return null if no suitable couple of types is found,
        /// so that the method could move on to the matrix choice
        /// </param>
        /// <param name="defaultCtor">
        /// If no suitable case in switch found, it should return the default node, for example, for sum it would be
        /// <code>(a, b) => a + b</code>
        /// </param>
        /// <param name="isExact">
        /// Check if the number is exact and, if so, return it.
        /// </param>
        /// <param name="propagateSet">
        /// Set operations should not be applied on all pairs of elements when it cannot be simplified.
        /// </param>
        /// <param name="settlesNaN">
        /// Whether <paramref name="operation"/> is asked about a <c>NaN</c> operand instead of the
        /// result being <c>NaN</c> outright. A logical connective can settle one -- <c>false and u</c>
        /// is <c>false</c> whatever <c>u</c> is -- and arithmetic cannot, so this is off by default:
        /// <c>NaN * 0</c> must not become <c>0</c> just because a rule for a zero factor exists.
        /// https://github.com/asc-community/AngouriMath/issues/880
        /// </param>
        private Entity ExpandOnTwoArguments(
            Entity left,
            Entity right,
            Func<Entity, Entity, Entity?> operation,
            Func<Entity, Entity, Entity, Entity> defaultCtor,
            bool isExact,
            bool propagateSet = true,
            bool settlesNaN = false)
        {
            if (isExact && this.Evaled is (Number { IsExact: true } or Boolean) and var n && !IsAValueOnlyRoundingMade(this, n))
                return n;
            left = left.InnerSimplified(isExact);
            right = right.InnerSimplified(isExact);
            if (left.IsNaN || right.IsNaN)
            {
                // A connective gets first refusal on an undefined operand, and hands back null where
                // it cannot settle the case, which is what falls through to NaN here. Its own table
                // is already the three-valued one: `and` reads (_, false) as false and (true, _) as
                // its right operand, so a NaN that genuinely decides nothing stays NaN by arriving
                // back out of the switch.
                if (settlesNaN && operation(left, right) is { } settled)
                    return settled;
                return MathS.NaN;
            }

            // A condition or a choice of cases around a matrix is a matrix, and asked about whole it
            // reached the arms for a number: [[1, 2], [3, 4]] provided c, times 0, was the number 0
            // provided c, and 0 over it or it to the power 0 had a condition made of a matrix. It is
            // taken apart below instead, and the operation asked about the matrix inside.
            // https://github.com/asc-community/AngouriMath/issues/2926
            if (!(left is Providedf or Piecewise && HoldsAMatrix(left) || right is Providedf or Piecewise && HoldsAMatrix(right))
                && operation(left, right) is { } preRes)
                return preRes;

            Entity ops(Entity a, Entity b)
            {
                if (operation(a, b) is { } res)
                    return res;
                if (isExact && defaultCtor(this, a, b) is var built && built.Evaled is Number { IsExact: true } n && !IsAValueOnlyRoundingMade(built, n))
                    return n;
                return defaultCtor(this, a, b);
            }

            return (left, right) switch
            {
                // A condition both operands carry is stated once: (a provided b > 0) + (c provided b > 0)
                // is a + c provided b > 0. https://github.com/asc-community/AngouriMath/issues/212
                (Providedf a, Providedf b) => ops(a.Expression, b.Expression).Provided(Providedf.Both(a.Predicate, b.Predicate)),
                (Providedf a, var b) => AlsoProvided(ExpandOnTwoArguments(a.Expression, b, operation, defaultCtor, isExact), a.Predicate),
                (var a, Providedf b) => AlsoProvided(ExpandOnTwoArguments(a, b.Expression, operation, defaultCtor, isExact), b.Predicate),
                (Piecewise a, Piecewise b) => CombinedCaseByCase(a, b, operation, defaultCtor, isExact),
                // A sum already holding a piecewise is not copied into each case of another: it
                // stays beside it, as CombinedCaseByCase leaves two piecewises that do not combine.
                (Piecewise a, var b) when this is Sumf or Minusf && !CombinesEveryPiecewiseSum && b.Nodes.Any(node => node is Piecewise) => defaultCtor(this, left, right),
                (var a, Piecewise b) when this is Sumf or Minusf && !CombinesEveryPiecewiseSum && a.Nodes.Any(node => node is Piecewise) => defaultCtor(this, left, right),
                (Piecewise a, var b) => a.ApplyToValues(a => ops(a, b)),
                (var a, Piecewise b) => b.ApplyToValues(b => ops(a, b)),
                (Matrix a, Matrix b) => a.InnerMatrix.Shape == b.InnerMatrix.Shape ? a.Elementwise(b, ops) : defaultCtor(this, left, right),
                // A matrix that is not written out is not an entry: spread over a written matrix's entries, it was
                // read as a number, so [1, 0]T * transpose(A) * [0, 1] was [[transpose(A), 0]] * [0, 1] and so 0,
                // where it is the entry A[2, 1]. Left as written, as Simplify leaves it.
                // https://github.com/asc-community/AngouriMath/issues/2557
                (Matrix, var b) when Functions.ProductsOfMatrices.IsAMatrixNotWrittenOut(b) => defaultCtor(this, left, right),
                (var a, Matrix) when Functions.ProductsOfMatrices.IsAMatrixNotWrittenOut(a) => defaultCtor(this, left, right),
                (Matrix a, var b) => a.Elementwise(a => ops(a, b)),
                (var a, Matrix b) => b.Elementwise(b => ops(a, b)),
                _ => propagateSet ? (left, right) switch
                {
                    (FiniteSet a, FiniteSet b) => new FiniteSet((a, b).EachForEach().Select(s => ops(s.left, s.right))),
                    (FiniteSet a, var b) => a.Apply(a => ops(a, b)),
                    (var a, FiniteSet b) => b.Apply(b => ops(a, b)),
                    _ => defaultCtor(this, left, right)
                } : defaultCtor(this, left, right)
            };
        }

        /// <summary>
        /// <paramref name="result"/> provided <paramref name="predicate"/>, one condition where the result already has
        /// one: <c>[[1, 2], [3, 4]] * det([[1, 0], [0, x]] ^ (-1)) * 0</c>, a matrix over x under the condition that x is
        /// not 0, times 0, was the zero matrix under that condition twice, one inside the other.
        /// https://github.com/asc-community/AngouriMath/issues/2935
        /// </summary>
        private static Entity AlsoProvided(Entity result, Entity predicate)
            => result is Providedf provided
               ? provided.Expression.Provided(Providedf.Both(provided.Predicate, predicate))
               : result.Provided(predicate);

        /// <summary>
        /// Whether <paramref name="operand"/>, a condition or a choice of cases, has a written matrix
        /// as a value: <c>[[1, 2], [3, 4]] provided c</c>, or a piecewise with such a case.
        /// </summary>
        private static bool HoldsAMatrix(Entity operand)
        {
            switch (operand)
            {
                case Providedf provided:
                    return provided.Expression is Matrix || HoldsAMatrix(provided.Expression);
                case Piecewise piecewise:
                    foreach (var @case in piecewise.Cases)
                        if (@case.Expression is Matrix || HoldsAMatrix(@case.Expression))
                            return true;
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Set while the integrator normalises an integrand: a sum of piecewises in one is combined
        /// case by case whatever the count, as before
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1874">#1874</a>. An
        /// integrand holding the cases of an answer -- what parts leaves, `u' v` with `v` an
        /// antiderivative -- is searched as one piecewise, where kept a sum it was taken apart
        /// term by term and every term searched: `(a + b atanh(c x^2))^2/x^5` went from 19
        /// seconds to 134. Answers stay sums.
        /// </summary>
        [ThreadStatic] internal static bool CombinesEveryPiecewiseSum;

        /// <summary>
        /// A piecewise combined with a piecewise, case by case: every case of one against every
        /// case of the other, under the conjunction of their predicates.
        /// </summary>
        /// <remarks>
        /// A pair whose conjunction is <c>False</c> is not a case: it is dropped here, before
        /// its expression is even combined, rather than carried as <c>... provided False</c>
        /// until the piecewise is next simplified. Two piecewises that split on the same three
        /// signs of one quantity then combine to five cases and not nine -- the three that
        /// agree, and the two opposite strict signs, which are NaN rather than False off the
        /// real line and so stay -- and a sum of such piecewises stays at five instead of
        /// having 3^n cases after n additions.
        /// https://github.com/asc-community/AngouriMath/issues/1414
        /// </remarks>
        private Entity CombinedCaseByCase(Piecewise a, Piecewise b,
            Func<Entity, Entity, Entity?> operation, Func<Entity, Entity, Entity, Entity> defaultCtor, bool isExact)
        {
            // Every pair of cases, in order, and its conjunction; the expressions are combined only
            // for the pairs that are kept.
            var pairs = new List<(Providedf First, Providedf Second, Entity Predicate, Entity? Undecided)>();
            foreach (var (c1, c2) in (a.Cases, b.Cases).EachForEach())
            {
                var predicate = (c1.Predicate & c2.Predicate).InnerSimplified;
                if (predicate == Boolean.False)
                    continue;
                switch (Contradiction(predicate))
                {
                    case (true, _):
                        continue;
                    case (false, var quantity):
                        pairs.Add((c1, c2, predicate, quantity));
                        break;
                }
            }
            // A pair that asks a quantity to be both positive and negative is false for a real
            // one and undecided off the real line, where it would stop the cases after it from
            // being reached. It goes only where every later pair tests that quantity too: those
            // are each false or undecided off the real line, never true, so nothing it stopped
            // is reached without it. A sum of piecewises split on the sign of `d/f` -- the
            // integrator's answer for `x sqrt(1 + d x) sqrt(1 + f x)` -- otherwise doubled its
            // cases with every term: 32,769 for six terms of `t^k/(d - f t^2)^4`.
            // https://github.com/asc-community/AngouriMath/issues/718
            var keep = new bool[pairs.Count];
            for (var i = pairs.Count - 1; i >= 0; i--)
                keep[i] = pairs[i].Undecided is not { } quantity
                    || !Enumerable.Range(i + 1, pairs.Count - i - 1).All(later => !keep[later] || TestsTheSignOf(pairs[later].Predicate, quantity));
            var cases = new List<Providedf>();
            for (var i = 0; i < pairs.Count; i++)
                if (keep[i])
                    cases.Add((ExpandOnTwoArguments(pairs[i].First.Expression, pairs[i].Second.Expression, operation, defaultCtor, isExact), pairs[i].Predicate).ToProvided());
            var combined = MathS.Piecewise(cases);
            // A sum or a difference is combined only where the cases line up: where they do not,
            // every case of one against every case of the other is the product of the two counts,
            // and the two piecewises as written say the same in the sum of them. Counted once the
            // cases no value reaches are gone, since a sum over `k < a` for each k is one case per
            // k after that and the product before it. The antiderivative of
            // `1/(b x^2 + m) - 1/(sqrt(a + b x^2) (b x^2 + m))` was nine cases in 3,685
            // characters, where its two terms are 287 and 685.
            // https://github.com/asc-community/AngouriMath/issues/1874
            if (this is Sumf or Minusf && !CombinesEveryPiecewiseSum && combined.InnerSimplified(isExact) is var simplified
                && (simplified is Piecewise piecewise ? piecewise.Cases.Count() : 1) > a.Cases.Count() + b.Cases.Count())
                return defaultCtor(this, a, b);
            return combined;
        }

        /// <summary>
        /// Whether <paramref name="predicate"/>, a conjunction, asks one quantity <c>q</c> to be
        /// zero and not zero, or zero and of a sign -- false for every value, complex or not -- in
        /// <c>Always</c>; and otherwise the quantity it asks to be both positive and negative,
        /// which is false for a real one and undecided off the real line, or null. A quantity is
        /// read up to a constant factor, which only the direction of a sign depends on:
        /// <c>f = 0</c> and <c>not 2 f = 0</c> contradict each other.
        /// </summary>
        private static (bool Always, Entity? Undecided) Contradiction(Entity predicate)
        {
            var tests = new List<(Entity Quantity, int Relation)>();
            var choices = new List<Entity>();
            foreach (var conjunct in Conjuncts(predicate))
                if (SignTest(conjunct) is { } test)
                    tests.Add(test);
                else if (conjunct is Orf)
                    choices.Add(conjunct);
            Entity? undecided = null;
            for (var i = 0; i < tests.Count; i++)
                for (var j = i + 1; j < tests.Count; j++)
                    switch (Against(tests[i], tests[j]))
                    {
                        case (true, _):
                            return (true, null);
                        case (false, { } quantity):
                            undecided = quantity;
                            break;
                    }
            // A disjunction beside them contradicts them where each of its arms does: the arm a
            // quadratic off the real line owes, `not D in RR or D > 0`, against `D = 0` is false
            // for every value, and against `D < 0` false for a real one and NaN off the real
            // line. Read as neither, the sum of the antiderivatives over three powers of one
            // quadratic kept every pairing of their arms, 45 for
            // `2 d^3 t^2/((t^2 - c - i d)^3 (t^2 - c + i d))` where 9 hold every case.
            // https://github.com/asc-community/AngouriMath/issues/1788
            foreach (var choice in choices)
            {
                var (always, quantity, read) = (true, (Entity?)null, true);
                foreach (var arm in Disjuncts(choice))
                {
                    if (SignTest(arm) is not { } armTest)
                    {
                        read = false;
                        break;
                    }
                    var (armAlways, armQuantity) = (false, (Entity?)null);
                    foreach (var test in tests)
                        switch (Against(armTest, test))
                        {
                            case (true, _):
                                armAlways = true;
                                break;
                            case (false, { } q):
                                armQuantity ??= q;
                                break;
                        }
                    if (armAlways)
                        continue;
                    if (armQuantity is null || quantity is not null && quantity != armQuantity)
                    {
                        read = false;
                        break;
                    }
                    (always, quantity) = (false, armQuantity);
                }
                if (!read)
                    continue;
                if (always)
                    return (true, null);
                undecided = quantity;
            }
            return (false, undecided);
        }

        /// <summary>
        /// Two tests of one quantity <c>q</c>: in <c>Always</c> where no value satisfies both,
        /// and otherwise the quantity where a real one satisfies neither together and one off the
        /// real line makes a sign NaN; null where they do not test one quantity or agree.
        /// </summary>
        private static (bool Always, Entity? Undecided) Against((Entity Quantity, int Relation) first, (Entity Quantity, int Relation) second)
        {
            if (first.Quantity != second.Quantity)
                return (false, null);
            var (r1, r2) = (first.Relation, second.Relation);
            // 0 is "= 0", 2 is "not = 0", 1 and -1 the signs, 3 "not in RR": zero is real.
            if (r1 == 0 && r2 != 0 || r2 == 0 && r1 != 0)
                return (true, null);
            if (r1 * r2 == -1 || r1 == 3 && r2 is 1 or -1 || r2 == 3 && r1 is 1 or -1)
                return (false, first.Quantity);
            return (false, null);
        }

        private static IEnumerable<Entity> Disjuncts(Entity condition)
        {
            if (condition is Orf(var left, var right))
            {
                foreach (var disjunct in Disjuncts(left))
                    yield return disjunct;
                foreach (var disjunct in Disjuncts(right))
                    yield return disjunct;
            }
            else
                yield return condition;
        }

        /// <summary>Whether <paramref name="predicate"/> has a conjunct testing <paramref name="quantity"/> against zero.</summary>
        private static bool TestsTheSignOf(Entity predicate, Entity quantity)
            => Conjuncts(predicate).Any(conjunct => SignTest(conjunct) is var (q, relation) && q == quantity && relation is 0 or 1 or -1);

        /// <summary>
        /// A comparison of a quantity with zero as the quantity, with any constant factor taken
        /// out, and the relation: 0 for <c>= 0</c>, 2 for <c>not = 0</c>, and the sign for
        /// <c>&gt; 0</c> and <c>&lt; 0</c>, turned by a negative factor. Null for anything else.
        /// </summary>
        private static (Entity Quantity, int Relation)? SignTest(Entity conjunct)
        {
            (Entity, int)? read = conjunct switch
            {
                Equalsf(var q, var zero) when zero == Integer.Zero => (q, 0),
                Equalsf(var zero, var q) when zero == Integer.Zero => (q, 0),
                Notf(Equalsf(var q, var zero)) when zero == Integer.Zero => (q, 2),
                Notf(Equalsf(var zero, var q)) when zero == Integer.Zero => (q, 2),
                Greaterf(var q, var zero) when zero == Integer.Zero => (q, 1),
                Lessf(var zero, var q) when zero == Integer.Zero => (q, 1),
                Lessf(var q, var zero) when zero == Integer.Zero => (q, -1),
                Greaterf(var zero, var q) when zero == Integer.Zero => (q, -1),
                Notf(Inf(var q, SpecialSet.Reals)) => (q, 3),
                _ => null,
            };
            if (read is not var (quantity, relation))
                return null;
            // The constant factor out: `4 f (-d)` is `f (-d)`, and `2 f` is `f`. A real one, which
            // leaves `not in RR` as it is.
            if (quantity is Mulf(Real factor, var rest) && !factor.IsZero)
                (quantity, relation) = (rest, relation is 1 or -1 && factor.IsNegative ? -relation : relation);
            return (quantity, relation);
        }

        /// <summary>
        /// The value of the sum <paramref name="argument"/>, its whole summands added to the rest exactly, where at the
        /// working digits that sum loses digits of its distance from a pole of the gamma function; otherwise
        /// <see langword="null"/>. <c>gamma(-3 + 10^-150 (pi + i))</c>, which is
        /// <c>(-3 + 10^-150 (pi + i) - 1)!</c>, was asked at <c>-4 + 10^-150 i</c> and answered
        /// <c>-0.209 + 1.7e149 i</c>, where it is <c>-4.8e148 + 1.5e148 i</c>. A workaround for evaluating to fixed
        /// digits, to go when v3 evaluates exactly: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// https://github.com/asc-community/AngouriMath/issues/2874
        /// </summary>
        private protected static Number.Complex? ASumWithItsWholeSummandsExact(Entity argument)
        {
            if (argument is not (Sumf or Minusf))
                return null;
            var whole = PeterO.Numbers.EInteger.Zero;
            Number.Complex? rest = null;
            foreach (var (summand, negated) in Summands(argument, false))
            {
                if (summand.Evaled is not Number.Complex value)
                    return null;
                if (value is Number.Integer { EInteger: var n })
                    whole = negated ? whole - n : whole + n;
                else
                    rest = rest is null ? (negated ? -value : value) : negated ? rest - value : rest + value;
            }
            if (rest is null or Number.Rational || whole.IsZero)
                return null;
            var sum = Number.PlusAWholeNumberExactly(rest, whole);
            // Left of 1/2, where the poles are, and only where the rounding is more than the last ten working digits of
            // the distance from the nearest whole number: elsewhere the sum is as good written out, and is left as it was.
            var re = sum.RealPart.EDecimal;
            if (!re.IsFinite || re.CompareTo(PeterO.Numbers.EDecimal.Create(5, -1)) >= 0)
                return null;
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            var lost = re.Subtract(re.RoundToPrecision(context)).Abs();
            var distance = InternalAMExtensions.AWholeNumberApart(re).Fraction.Abs();
            return !lost.IsZero && lost.ScaleByPowerOfTen(context.Precision.ToInt32Checked() - 10).CompareTo(distance) > 0 ? sum : null;

            static System.Collections.Generic.IEnumerable<(Entity Summand, bool Negated)> Summands(Entity sum, bool negated)
            {
                switch (sum)
                {
                    case Sumf s:
                        foreach (var term in Summands(s.Augend, negated)) yield return term;
                        foreach (var term in Summands(s.Addend, negated)) yield return term;
                        break;
                    case Minusf m:
                        foreach (var term in Summands(m.Minuend, negated)) yield return term;
                        foreach (var term in Summands(m.Subtrahend, !negated)) yield return term;
                        break;
                    default:
                        yield return (sum, negated);
                        break;
                }
            }
        }

        /// <summary>
        /// The value of this function at its arguments as they are, where the evaluation rounded one of them onto a
        /// rational that an enclosure shows it is not, or where one is not real and its parts are as far apart as the
        /// downcasting's tolerance; otherwise <see langword="null"/>. The node is then evaluated
        /// again with as many more digits as keep the argument's distance from that rational clear of the downcasting,
        /// and its value is written out to the working digits and not rounded onto a rational. The enclosure decides only
        /// whether to, and the digits only how many: the value is the function's at the argument either way.
        /// </summary>
        /// <remarks>
        /// Evaluation rounds a value within <see cref="MathS.Settings.DowncastingTolerance"/> of a small rational onto
        /// it, and a function was asked at that rational: <c>1 + 10^(-60) sqrt(3)</c> evaluates to 1, so
        /// <c>(1 + 10^(-60) sqrt(3))!</c> was 1, <c>ln(1 + 10^(-60) sqrt(3))</c> was 0 where it is about
        /// <c>1.7 10^(-60)</c>, and <c>arccos(1 + 10^(-60) sqrt(3))</c> was 0 where it is about <c>1.9 10^(-30) i</c>;
        /// <c>Simplify</c> took the 1 and the 0 as exact. Only for the functions below and powers to an exponent that is
        /// not a whole number: arithmetic rounds as the downcasting says, and so do the step functions. A workaround
        /// for evaluating to fixed digits, to go when v3 evaluates exactly:
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// https://github.com/asc-community/AngouriMath/issues/3016
        /// </remarks>
        private Number.Complex? ValueAtItsArgumentsUnrounded()
        {
            if (evaluatingUnrounded || !MathS.Settings.DowncastingEnabled || !TakesItsArgumentsUnrounded(this))
                return null;
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                return null;
            var working = context.Precision.ToInt32Unchecked();
            var children = DirectChildren;
            // The digits each rounded argument loses: as many as its distance from the rational it was rounded onto is
            // below that rational, or 1, measured at the working digits. Where that distance is near or past them, as many
            // as the largest decimal exponent in the arguments, 300 for 1 + 10^(-300) pi; where that is no larger, as for a
            // distance a cancellation left, the enclosure's digits, which told the argument from the rational.
            long? lost = null;
            // The digits the parts of an argument that is not real are apart, where the value's parts are as far apart
            // and the smaller one is lost at the working digits; see PartsApart.
            var partsApart = 0L;
            for (var i = 0; i < children.Count; i++)
            {
                if (children[i].Evaled is Complex and not Real and var argument && PartsApart(argument, working) is { } digitsApart)
                    partsApart = System.Math.Max(partsApart, digitsApart);
                // An argument whose sizes would need more digits than an enclosure is given is not enclosed: erf(100)
                // is 1 less a tail of 10^(-4345) or so, and enclosing it to 2000 digits, to find a distance no evaluation
                // here could keep, took a limit sampling ln(erf(x)) from 23 ms to two seconds.
                if (children[i] is Number || children[i].Evaled is not Complex rounded
                    || rounded.RealPart is not Rational && rounded.ImaginaryPart is not Rational
                    || IsRationalArithmetic(children[i]) || !IsOfExactNumbers(children[i])
                    || working + 20 + 2 * Spread(children[i]) > MaxEnclosureDigits
                    || !APartIsARounding(children[i], rounded))
                    continue;
                Entity unrounded;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                    unrounded = children[i].Evaled;
                if (unrounded is not Complex value)
                    return null;
                // Only a part rounded onto a rational has lost digits, as many as its distance from that rational is below
                // it, or below 1: each part keeps its digits apart, and beta(1 + 10^(-60) i exp(10^(-60)), 1/2) had its
                // imaginary part rounded onto 10^(-60), sixty digits below it and a hundred and twenty below the real part.
                // A part that is the rational at the working digits tells nothing, as the real part 1 there does not, and
                // when no part tells, the distance is past those digits.
                long? measured = null;
                foreach (var (was, now) in new[] { (rounded.RealPart, value.RealPart), (rounded.ImaginaryPart, value.ImaginaryPart) })
                    if (was is Rational && now.EDecimal.Subtract(was.EDecimal, context).Abs() is { IsFinite: true, IsZero: false } apart)
                    {
                        var part = System.Math.Max(0, Log10Of(was.EDecimal) - Log10(apart));
                        measured = measured is { } other ? System.Math.Max(other, part) : part;
                    }
                var these = measured ?? long.MaxValue;
                // Within ten digits of the working digits the distance measured is mostly their rounding.
                if (these >= working - 10)
                    these = long.MaxValue;
                lost = lost is { } before ? System.Math.Max(before, these) : these;
            }
            if (lost is null && partsApart == 0)
                return null;
            // Evaluated as ever, downcasting and all, only to more digits: the downcasting's tolerance is half the digits,
            // so twice the digits lost and the working ones again keep the argument's distance from the rational half the
            // working digits clear of it. A residual imaginary part is rounded away as at the working digits, and an odd
            // root of a negative is the real one, as it is there: with the downcasting off, (-1 + 10^(-80) pi)^(1/3) was
            // the principal 1/2 + 0.866 i, and a real root of a polynomial in such roots came back complex.
            // As many again for parts apart: the smaller part is then as far clear of the larger's tolerance.
            var extra = lost is not { } digitsLost ? 0
                : digitsLost != long.MaxValue ? 20 + 2 * digitsLost
                : children.Max(Spread) is var spread && spread >= working - 10 ? 20 + 2 * (long)System.Math.Min(spread, 10 * MaxEnclosureDigits)
                : 2L * children.Max(DigitsToEnclose);
            extra = System.Math.Max(extra, partsApart == 0 ? 0 : 20 + 2 * partsApart);
            var needed = working + extra;
            // No more digits than an enclosure is given: a distance further below is left to the evaluation as it was.
            // erf(100) is 1 - 10^(-4345) or so, and ln(erf(100)) took eighteen seconds at 4000 digits to be 0 again; a
            // limit samples such points.
            if (needed > MaxEnclosureDigits)
                return null;
            // Rounded up to twenty, and the context made once for each: the constants are cached by context, and a context
            // made for each value had e^(2 e^(-1000) - 1000) compute pi, e and their logarithms to 1000 digits each time.
            var digits = (int)((needed + 19) / 20 * 20);
            var contexts = unroundedContexts ??= new();
            if (!contexts.TryGetValue((context, digits), out var wide))
            {
                if (contexts.Count >= 256)
                    contexts.Clear();
                contexts[(context, digits)] = wide = context.WithPrecision(digits);
            }
            // Remembered by what the value depends on: the function, and its arguments to all but the last ten of those
            // digits, which move it by less than the working digits show. Simplify asks it of the same argument written in
            // several ways, and each was another evaluation at these digits: beta((-pi/2 + 10^(-60) sqrt(3)) / pi, 1/2)
            // took more than twenty seconds.
            var keyContext = PeterO.Numbers.EContext.ForPrecision(digits - 10);
            var key = new System.Text.StringBuilder(GetType().Name).Append('|').Append(Codomain).Append('|').Append(digits);
            using (MathS.Settings.DecimalPrecisionContext.Set(wide))
                foreach (var child in children)
                {
                    if (child.Evaled is not Complex argument)
                        return null;
                    key.Append('|').Append(argument.RealPart.EDecimal.RoundToPrecision(keyContext)).Append(',').Append(argument.ImaginaryPart.EDecimal.RoundToPrecision(keyContext));
                }
            var known = valuesAtUnroundedArguments ??= new();
            var cacheKey = (key.ToString(), (object?)Convenience.SettingsState.Current);
            if (known.TryGetValue(cacheKey, out var remembered))
                return remembered;
            // Not asked again below: at these digits the downcasting's tolerance is already clear of the distance, and each
            // function inside asking would enclose its arguments to these digits again; (1 + 10^(-60) sqrt(3))! took 6 s.
            Entity wider;
            evaluatingUnrounded = true;
            try
            {
                using (MathS.Settings.DecimalPrecisionContext.Set(wide))
                    wider = Evaled;
            }
            finally
            {
                evaluatingUnrounded = false;
            }
            var result = wider is Complex { RealPart.EDecimal: var widerRe, ImaginaryPart.EDecimal: var widerIm } && widerRe.IsFinite && widerIm.IsFinite
                ? Complex.CreateUnrounded(widerRe.RoundToPrecision(context), widerIm.RoundToPrecision(context))
                : null;
            if (known.Count >= MaxEnclosureVerdicts)
                known.Clear();
            known[cacheKey] = result;
            return result;

            static long Log10Of(PeterO.Numbers.EDecimal x) => x.IsZero || !x.IsFinite ? 0 : Log10(x.Abs());

            // How many digits the smaller part of argument is below the larger, or a purely imaginary argument below 1;
            // null where that is fewer than the downcasting's tolerance, half the working digits, less a margin for the
            // scales a function's value is made at, or where the value at those digits would need more than an
            // enclosure is given. Only for a smaller part below 1 and a larger one that is not large: a part far past 1,
            // as in sin(exp(300) + i), is a decimal whose digits do not reach its fraction, and it has no value at the
            // working digits. A function's value at p + 10^(-k) i, for p where it is real, has parts as far apart,
            // and at the working digits the smaller one is taken for a residual against the larger, or kept only to
            // the digits left of the larger: zeta(-2 + 10^(-80) sqrt(3) i, 2), about -1 - 5.3 10^(-82) i, was -1. At
            // 0 + 10^(-k) i the real part of the value is twice as far below, as lambertw(10^(-60) sqrt(3) i) is
            // 3 10^(-120) + 1.7 10^(-60) i, and was 1.7 10^(-60) i.
            // https://github.com/asc-community/AngouriMath/issues/3045
            static long? PartsApart(Complex argument, int working)
            {
                var (re, im) = (argument.RealPart.EDecimal, argument.ImaginaryPart.EDecimal);
                if (im.IsZero || !re.IsFinite || !im.IsFinite)
                    return null;
                var imaginary = Log10(im.Abs());
                var real = re.IsZero ? 0L : Log10(re.Abs());
                var (smaller, larger) = re.IsZero ? (imaginary, 0L) : (System.Math.Min(real, imaginary), System.Math.Max(real, imaginary));
                var digits = larger - smaller;
                return smaller < 0 && larger < working / 4 && digits >= System.Math.Max(working / 2 - 25, 5)
                    && working + 20 + 2 * digits <= MaxEnclosureDigits ? digits : null;
            }

            static bool TakesItsArgumentsUnrounded(Entity node) => node is Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf
                or Arcsinf or Arccosf or Arctanf or Arccotanf or Arcsecantf or Arccosecantf or Logf
                or Factorialf or Betaf or Polygammaf or Zetaf or LambertWf or IncompleteGammaf
                or Binomialf or FallingFactorialf or RisingFactorialf or CatalanNumberf or HarmonicNumberf
                or Erff or Erfcf or Erfif or Eif or Lif or Sif or Cif or Shif or Chif
                || node is Powf(_, var exponent) && exponent is not Integer;
        }

        /// <summary>
        /// Whether a part of <paramref name="value"/>, the number <paramref name="node"/> evaluates to, is a rational that the
        /// rounding onto one made: as <see cref="IsARationalOnlyRoundingMade"/> asks of both parts, and of a part alone where
        /// the other is not rational. <c>(pi + 10^(-60) (1 + i)) / pi - 1</c> has its real part, <c>10^(-60) / pi</c>, taken
        /// for the residual of the cancellation, and its imaginary part kept.
        /// </summary>
        private static bool APartIsARounding(Entity node, Complex value)
        {
            if (value.RealPart is Rational && value.ImaginaryPart is Rational)
                return IsARationalOnlyRoundingMade(node, value);
            if (value.RealPart is not Rational && value.ImaginaryPart is not Rational || IsRationalArithmetic(node) || !IsOfExactNumbers(node))
                return false;
            var key = (node, value, WorkingDigits());
            var verdicts = enclosureVerdicts ??= new();
            if (verdicts.TryGetValue(key, out var known))
                return known;
            var verdict = ExcludedByAnEnclosure(node, (enclosure, _) => (value.RealPart is Rational re ? Excludes(enclosure.Re, re) : Excludes(enclosure.Im, (Rational)value.ImaginaryPart))
                                                                        || IsPastTheEnclosure(node)) is not false;
            if (verdicts.Count >= MaxEnclosureVerdicts)
                verdicts.Clear();
            verdicts[key] = verdict;
            return verdict;
        }

        /// <summary>
        /// Values of <see cref="ValueAtItsArgumentsUnrounded"/> by function, arguments and the settings in force: a
        /// simplification evaluates one such node in each of its candidates, and at 240 digits
        /// <c>(1 + 10^(-60) sqrt(3))!</c> takes a fifth of a second. Cleared, rather than evicted, when full.
        /// </summary>
        [ThreadStatic] private static Dictionary<(string FunctionAndArguments, object? Settings), Complex?>? valuesAtUnroundedArguments;

        /// <summary>Set while <see cref="ValueAtItsArgumentsUnrounded"/> evaluates its node to more digits, so that the
        /// functions inside do not ask again.</summary>
        [ThreadStatic] private static bool evaluatingUnrounded;

        /// <summary>The contexts <see cref="ValueAtItsArgumentsUnrounded"/> evaluates in, by the working context and the digits.</summary>
        [ThreadStatic] private static Dictionary<(PeterO.Numbers.EContext Working, int Digits), PeterO.Numbers.EContext>? unroundedContexts;

        /// <summary>
        /// The value of <paramref name="argument"/> with as many digits of its distance from a pole of the gamma function
        /// as the function's value near that pole wants, where at the working digits it is too near the pole for them;
        /// otherwise <see langword="null"/>. <paramref name="poleOrder"/> is the order of the function's poles: 1 for
        /// the gamma function, the factorial and beta, and <c>n + 1</c> for <c>polygamma(n, .)</c>; <paramref name="firstPole"/>
        /// is the rightmost, <c>0</c>, or <c>-1</c> for the factorial.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A value carries the rounding of what made it, and near a pole of order <c>N</c> an absolute error <c>e</c> in the
        /// distance <c>w</c> moves the value by about <c>e/w^(N + 1)</c>, a part of it that is small beside the pole's
        /// term as much as the rest: <c>gamma(exp(10^(-150) i) - 1)</c>, about <c>-1.077 - 10^150 i</c>, was asked at
        /// <c>-1 + 10^(-150) i</c>, the <c>-5 10^(-301)</c> of its real part lost, and answered <c>-0.577 - 10^150 i</c>;
        /// <c>polygamma(1, -1 + sin(10^(-101) (1 + i)))</c> was short of the <c>1/3</c> that the sine's cube puts in its
        /// real part.
        /// </para>
        /// <para>
        /// So the argument is evaluated again, first with twice as many digits more as <c>w</c> is below 1, then with
        /// half as many again each time, until two evaluations give the pole's term <c>1/w^N</c> the same in each part
        /// to the working digits of that part, or of 1, the size of the rest of the value. A whole number plus a decimal starts from <see cref="ASumWithItsWholeSummandsExact"/>. Past forty times
        /// the working digits it is left as it was. A workaround for evaluating to fixed digits, to go when v3 evaluates
        /// exactly: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// https://github.com/asc-community/AngouriMath/issues/2874
        /// </para>
        /// </remarks>
        private protected static Number.Complex? AnArgumentNearAPole(Entity argument, int poleOrder, int firstPole = 0)
        {
            var sum = ASumWithItsWholeSummandsExact(argument);
            return WithMoreDigits(sum) ?? sum;

            Number.Complex? WithMoreDigits(Number.Complex? start)
            {
                // An order past 50 has its pole's term too long to take exactly.
                if (poleOrder > 50 || argument is Number || (start ?? argument.Evaled) is not Number.Complex value)
                    return null;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return null;
                var precision = context.Precision.ToInt32Unchecked();
                if (NearAPole(value, context, firstPole) is not var (size, scale))
                    return null;
                // A rational is exact, unless the working digits rounded the argument onto it.
                if (value is Number.Rational && argument.InnerSimplified is Number)
                    return null;
                // The rounding of a value of size max(1, |m|) moves the function's by as much over w^(N + 1); where that
                // is short of the working digits by fewer than ten, the value is taken as it is.
                if (size != long.MinValue && (poleOrder + 1L) * -size + scale < 10)
                    return null;
                var (distance, digits) = (Distance(value, context), (long)precision);
                // Enough digits for a part that the distance's larger part, squared, leaves, as the real part of
                // exp(10^-150 i) - 1; then a half again of the digits added, until two agree.
                digits = precision + 20 + scale + (size == long.MinValue ? precision : -2L * size);
                for (var again = 0; again < 6; again++, digits += Math.Max(40, (digits - precision) / 2))
                {
                    if (digits > 40L * precision)
                        return null;
                    Number.Complex wider;
                    using (MathS.Settings.DowncastingEnabled.Set(false))
                    using (MathS.Settings.DecimalPrecisionContext.Set(context.WithPrecision((int)digits)))
                        if (argument.Evaled is Number.Complex widerValue)
                            wider = widerValue;
                        else
                            return null;
                    if (NearAPole(wider, context, firstPole) is not var (widerSize, _))
                        return null;
                    var widerDistance = Distance(wider, context);
                    // On the pole at both: the function answers the pole.
                    var agree = widerSize == long.MinValue || size == long.MinValue
                        ? widerSize == size
                        : PolesTermsAgree(distance, widerDistance);
                    if (agree)
                        return wider is Number.Rational ? wider : Number.Complex.CreateUnrounded(wider.RealPart.EDecimal, wider.ImaginaryPart.EDecimal);
                    (distance, size) = (widerDistance, widerSize);
                }
                return null;

                // The pole's term, 1/w^N, from each distance, the same in each part to the working digits of that part or
                // of 1, the size of the rest of the value. The power is exact, so that a part its terms cancel down, as the
                // real part of (1 + i)^2, is what those digits make it.
                bool PolesTermsAgree((PeterO.Numbers.EDecimal Re, PeterO.Numbers.EDecimal Im) w, (PeterO.Numbers.EDecimal Re, PeterO.Numbers.EDecimal Im) wider)
                {
                    var compare = PeterO.Numbers.EContext.ForPrecision(precision + 10);
                    var (a, b) = (PolesTerm(w), PolesTerm(wider));
                    return Close(a.Re, b.Re) && Close(a.Im, b.Im);

                    (PeterO.Numbers.EDecimal Re, PeterO.Numbers.EDecimal Im) PolesTerm((PeterO.Numbers.EDecimal Re, PeterO.Numbers.EDecimal Im) x)
                    {
                        var power = (Re: PeterO.Numbers.EDecimal.One, Im: PeterO.Numbers.EDecimal.Zero);
                        for (var i = 0; i < poleOrder; i++)
                            power = (power.Re.Multiply(x.Re).Subtract(power.Im.Multiply(x.Im)), power.Re.Multiply(x.Im).Add(power.Im.Multiply(x.Re)));
                        var squared = power.Re.Multiply(power.Re).Add(power.Im.Multiply(power.Im));
                        return (power.Re.Divide(squared, compare), power.Im.Negate().Divide(squared, compare));
                    }
                    bool Close(PeterO.Numbers.EDecimal x, PeterO.Numbers.EDecimal y)
                    {
                        var difference = x.Subtract(y).Abs();
                        var against = y.Abs().CompareTo(PeterO.Numbers.EDecimal.One) > 0 ? y.Abs() : PeterO.Numbers.EDecimal.One;
                        return difference.IsZero || Log10(difference) < Log10(against) + 1 - precision;
                    }
                }
            }
        }

        /// <summary>
        /// <paramref name="z"/> less the whole number nearest its real part, exactly, which for a rational is first
        /// taken exactly and then written out to <paramref name="context"/>'s digits.
        /// </summary>
        private static (PeterO.Numbers.EDecimal Re, PeterO.Numbers.EDecimal Im) Distance(Number.Complex z, PeterO.Numbers.EContext context)
            => (Number.AWholeNumberApart(z.RealPart, context).Fraction, z.ImaginaryPart is Number.Rational { ERational: var q } ? q.ToEDecimal(context) : z.ImaginaryPart.EDecimal);

        /// <summary>
        /// For <paramref name="z"/> left of <c><paramref name="firstPole"/> + 1/2</c> and within a hundredth of a whole number <c>m</c>, the power of ten
        /// of the larger part of its distance from <c>m</c>, rounded down, or <see cref="long.MinValue"/> where the
        /// distance is 0, and that of <c>max(1, |m|)</c>; otherwise <see langword="null"/>.
        /// </summary>
        private static (long Size, long Scale)? NearAPole(Number.Complex z, PeterO.Numbers.EContext context, int firstPole)
        {
            var re = z.RealPart.EDecimal;
            if (!re.IsFinite || !z.ImaginaryPart.EDecimal.IsFinite || re.CompareTo(PeterO.Numbers.EDecimal.Create(10 * firstPole + 5, -1)) >= 0)
                return null;
            var (fraction, im) = Distance(z, context);
            var larger = fraction.Abs().CompareTo(im.Abs()) >= 0 ? fraction.Abs() : im.Abs();
            if (larger.CompareTo(PeterO.Numbers.EDecimal.Create(1, -2)) >= 0)
                return null;
            var scale = re.Abs().CompareTo(PeterO.Numbers.EDecimal.One) > 0 ? Log10(re.Abs()) + 1 : 0;
            return (larger.IsZero ? long.MinValue : Log10(larger), scale);
        }

        /// <summary>The power of ten of a nonzero <paramref name="x"/>, rounded down.</summary>
        private static long Log10(PeterO.Numbers.EDecimal x)
            => x.Exponent.ToInt64Unchecked() + x.UnsignedMantissa.GetDigitCountAsEInteger().ToInt64Unchecked() - 1;

        private Entity ExpandOnOneArgument(Entity expr, Func<Entity, Entity?> operation, Func<Entity, Entity, Entity> defaultCtor, bool isExact,
            bool propagateSet = true)
        {
            if (isExact && this.Evaled is (Number { IsExact: true } or Boolean) and var n && !IsAValueOnlyRoundingMade(this, n))
                return n;

            expr = expr.InnerSimplified(isExact);
            if (operation(expr) is { } notNull)
                return notNull;

            Entity ops(Entity a)
            {
                if (operation(a) is { } res)
                    return res;
                if (isExact && defaultCtor(this, a) is var built && built.Evaled is Number { IsExact: true } n && !IsAValueOnlyRoundingMade(built, n))
                    return n;
                return defaultCtor(this, a);
            }

            return expr switch
            {
                Providedf p => ExpandOnOneArgument(p.Expression, operation, defaultCtor, isExact).Provided(p.Predicate),
                Piecewise p => p.ApplyToValues(ops),
                Matrix t => t.Elementwise(ops),
                _ => propagateSet ? expr switch
                {
                    FiniteSet s => s.Apply(ops),
                    _ => defaultCtor(this, expr)
                } : defaultCtor(this, expr)
            };
        }

        private Entity ExpandOnTwoAndTArguments<T>(Entity left, Entity right, T third, Func<Entity, Entity, T, Entity?> operation, Func<Entity, Entity, Entity, T, Entity> defaultCtor, bool isExact,
            bool propagateSet = true)
        {
            // The integral of e^x over [0, 10^12] is e^(10^12) - 1, whose decimal is +oo: an infinity, a zero and no value are of the
            // decimals, and the operation is asked for its own. https://github.com/asc-community/AngouriMath/issues/3229
            if (isExact && this.Evaled is (Number { IsExact: true } or Boolean) and var n && !IsAValueOnlyRoundingMade(this, n)
                && (this is not Integralf || n is Number.Complex { IsFinite: true, IsNaN: false, IsZero: false }))
                return n;

            left = left.InnerSimplified(isExact);
            right = right.InnerSimplified(isExact);
            if (operation(left, right, third) is { } preRes)
                return preRes;

            Entity ops(Entity a, Entity b)
            {
                if (operation(a, b, third) is { } res)
                    return res;
                if (isExact && defaultCtor(this, a, b, third) is var built && built.Evaled is Number { IsExact: true } n && !IsAValueOnlyRoundingMade(built, n))
                    return n;
                return defaultCtor(this, a, b, third);
            }

            return (left, right, third) switch
            {
                (Providedf a, Providedf b, _) => ops(a.Expression, b.Expression).Provided(Providedf.Both(a.Predicate, b.Predicate)),
                (Providedf a, var b, _) => ExpandOnTwoAndTArguments(a.Expression, b, third, operation, defaultCtor, isExact).Provided(a.Predicate),
                (var a, Providedf b, _) => ExpandOnTwoAndTArguments(a, b.Expression, third, operation, defaultCtor, isExact).Provided(b.Predicate),
                (Piecewise a, Piecewise b, _) =>
                    MathS.Piecewise(

                        (a.Cases, b.Cases).EachForEach((c1, c2) =>
                        (
                        ExpandOnTwoAndTArguments(c1.Expression, c2.Expression, third, operation, defaultCtor, isExact)
                        , (c1.Predicate & c2.Predicate).InnerSimplified).ToProvided()
                        )

                        ),
                (Piecewise a, var b, _) => a.ApplyToValues(a => ops(a, b)),
                (var a, Piecewise b, _) => b.ApplyToValues(b => ops(a, b)),
                (Matrix a, Matrix b, _) => a.InnerMatrix.Shape == b.InnerMatrix.Shape ? a.Elementwise(b, ops) : defaultCtor(this, left, right, third),
                (Matrix a, var b, _) => a.Elementwise(a => ops(a, b)),
                (var a, Matrix b, _) => b.Elementwise(b => ops(a, b)),
                _ => propagateSet ? (left, right, third) switch
                {
                    (FiniteSet a, FiniteSet b, _) => new FiniteSet((a, b).EachForEach().Select(s => ops(s.left, s.right))),
                    (FiniteSet a, var b, _) => a.Apply(a => ops(a, b)),
                    (var a, FiniteSet b, _) => b.Apply(b => ops(a, b)),
                    _ => defaultCtor(this, left, right, third)
                }
                : defaultCtor(this, left, right, third)
            };
        }
    }
}