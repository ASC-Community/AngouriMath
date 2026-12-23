//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using PeterO.Numbers;
using static AngouriMath.Entity;

namespace AngouriMath.Functions
{
    partial class Patterns
    {
        /// <summary>a ^ (-1) => 1 / a</summary>
        [AddressableRules]
        internal static Entity InvertNegativePowers(Entity expr) =>
            expr is Powf(var @base, Integer { IsNegative: true } pow)
            ? 1 / MathS.Pow(@base, -1 * pow)
            : expr;
        /// <summary>1 + (-x) => 1 - x, and -(a - b) => b - a</summary>
        [AddressableRules]
        internal static Entity InvertNegativeMultipliers(Entity expr) => expr switch
        {
            Sumf(var any1, Mulf(Real { IsNegative: true } const1, var any2))
                => any1 - (-1 * const1) * any2,

            // -(a - b) => b - a. A unary minus parses as (-1) * x, so this is the shape a negated
            // difference arrives in, and turning it round removes the multiplication and the
            // negative constant together: five nodes become three, and the metric charges four for
            // a negative real on top of that.
            //
            // What matters is where it runs rather than what it does. Expand already produced this
            // form for a whole expression, and Expand is offered for the root only and does not
            // descend into an exponent, a function's argument or a matrix -- so `-(5 - sqrt(-11))`
            // simplified while `2 ^ (-(5 - sqrt(-11)))`, `sgn(-(5 - sqrt(-11)))` and the same entry
            // inside a matrix did not. A rule runs everywhere.
            // https://github.com/asc-community/AngouriMath/issues/882
            Mulf(Integer(-1), Minusf(var subtrahend, var minuend))
                => minuend - subtrahend,

            _ => expr
        };

        /// <summary>
        /// Whether <c>(c / a)^d</c> may be written <c>c^d * a^(-d)</c> whatever <c>a</c> is.
        /// </summary>
        /// <remarks>
        /// For a whole <c>d</c> it is a quotient multiplied by itself, and holds wherever
        /// <c>a</c> is not zero. For a rational <c>d</c> with an odd denominator it holds over a
        /// positive <c>c</c>, because a negative base takes the real root there and real roots
        /// multiply: <c>(1/(-8))^(1/3)</c> is <c>-1/2</c>, and so is <c>(-8)^(-1/3)</c>. For any
        /// other <c>d</c> a negative <c>a</c> moves the branch -- <c>(1/(-2))^(1/2)</c> is
        /// <c>0.707i</c> and <c>(-2)^(-1/2)</c> is <c>-0.707i</c> -- and a negative or complex
        /// <c>c</c> does the same to the odd root, so the rule refuses there rather than assume
        /// the sign of <c>a</c>.
        /// https://github.com/asc-community/AngouriMath/issues/1734
        /// </remarks>
        internal static bool AReciprocalPowerSplits(Number c, Number d) =>
            d is Integer || IsWholeOrAnOddRoot(d) && c is Real { IsPositive: true };

        /// <summary>
        /// A whole number, or a rational whose denominator is odd: an exponent under which a
        /// negative base takes its real root, so that powers of it combine as they do on the
        /// positive axis.
        /// </summary>
        /// <remarks>
        /// Only the denominators the power itself reads that way: an odd one below 10. A power of
        /// odd denominator 11 or more is principal, so <c>(1/x)^(1/11) * x</c> is not
        /// <c>x^(10/11)</c> at a negative x. https://github.com/asc-community/AngouriMath/issues/2735
        /// </remarks>
        internal static bool IsWholeOrAnOddRoot(Number n) =>
            ReadingOf(n) is not NegativeBaseReading.Principal;

        /// <summary>
        /// How a power with a given exponent reads a negative real base: every reading agrees for
        /// a whole exponent; an exact fraction of odd denominator below 10 takes the real root,
        /// as <c>(-8)^(1/3)</c> is -2; anything else is the principal <c>e^(n Log u)</c>, as
        /// <c>(-1)^(1/2)</c> is <c>i</c> and <c>(-1)^(1/11)</c> is <c>0.959 + 0.282i</c>. A symbolic
        /// exponent answers <see cref="NegativeBaseReading.Principal"/> here, but it can take a value
        /// of either reading: the rules that combine powers, and <see cref="ThePowerIsPrincipal"/>,
        /// ask about it separately. https://github.com/asc-community/AngouriMath/issues/2895
        /// </summary>
        internal enum NegativeBaseReading { Whole, RealRoot, Principal }

        /// <summary>See <see cref="NegativeBaseReading"/>.</summary>
        internal static NegativeBaseReading ReadingOf(Entity exponent) => AsANumber(exponent) switch
        {
            Integer => NegativeBaseReading.Whole,
            Rational { ERational.Denominator: var denominator } when denominator.Abs().Equals(EInteger.One) => NegativeBaseReading.Whole,
            var folded when Numerics.IntervalEvaluation.TheRealRootIsTaken(folded) is not null => NegativeBaseReading.RealRoot,
            _ => NegativeBaseReading.Principal
        };

        /// <summary>
        /// A constant exponent as the number it evaluates to, as the power reads it: an exponent
        /// read off a divisor is <c>1/5 * (-1)</c>, a product, and the power of it is the real
        /// root all the same. https://github.com/asc-community/AngouriMath/issues/2780
        /// </summary>
        private static Entity AsANumber(Entity exponent)
            => exponent is Number || exponent.Vars.Any() || exponent.Evaled is not Number folded || RestsOnARounding(exponent) ? exponent : folded;

        /// <summary>
        /// Whether <c>u^a * u^b = u^(a + b)</c> (or <c>u^a / u^b = u^(a - b)</c>) keeps its value
        /// for this base.
        /// </summary>
        /// <remarks>
        /// <para>
        /// For the principal power it is an identity. But a negative real base takes the real
        /// root under an exponent of odd denominator below 10 (<see cref="NegativeBaseReading"/>),
        /// and a real root beside a principal power is not one power: at u = -1,
        /// <c>u^(1/3) * u^(1/2)</c> is -i and <c>u^(5/6)</c> is <c>-0.866 + 0.5i</c>; and
        /// <c>u^(1/6) * u^(1/6)</c> is <c>0.5 + 0.866i</c> where <c>u^(1/3)</c> is -1. So the three
        /// exponents must read a negative base alike -- whole ones go with either -- or the base
        /// must be a positive real. https://github.com/asc-community/AngouriMath/issues/2735
        /// </para>
        /// <para>
        /// A symbolic exponent can take any value, so it reads a negative base both ways: at
        /// u = -1, a = 1/2, b = -1/6, <c>u^a * u^b</c> is <c>0.5 + 0.866i</c> and <c>u^(a + b)</c> is
        /// -1. It combines where no value can do that: over a base that is never a negative real
        /// (<see cref="NeverANegativeReal"/>), beside a whole number, or where the two exponents
        /// differ by a whole number (sum to one, for a product), since adding a whole number to a
        /// fraction keeps its denominator: <c>u^(a + 1) / u^a</c> is u.
        /// https://github.com/asc-community/AngouriMath/issues/2895
        /// </para>
        /// </remarks>
        internal static bool PowersOfOneBaseCombine(Entity @base, Entity first, Entity second, bool subtract)
        {
            first = AsANumber(first);
            second = AsANumber(second);
            if (first is not Number || second is not Number)
                return NeverANegativeReal(@base)
                       || first is Number a && ReadingOf(a) is NegativeBaseReading.Whole
                       || second is Number b && ReadingOf(b) is NegativeBaseReading.Whole
                       || DifferByAWholeNumber(first, second, subtract);
            var one = ReadingOf(first);
            var other = ReadingOf(second);
            var combined = ReadingOf(subtract ? (Number)first - (Number)second : (Number)first + (Number)second);
            return ReadAlike(one, other, combined) || @base.Evaled is Real { IsPositive: true };
        }

        /// <summary>
        /// Whether no value of the variables makes <paramref name="base"/> a negative real, the one
        /// kind of base whose power is not principal under every exponent (see
        /// <see cref="NegativeBaseReading"/>): a positive number, a number off the real line, a
        /// modulus, or a square root, which is principal and so has a real part of at least 0.
        /// https://github.com/asc-community/AngouriMath/issues/2895
        /// </summary>
        internal static bool NeverANegativeReal(Entity @base) => @base switch
        {
            Absf => true,
            Powf(_, Rational { ERational: var half }) when half.Equals(ERational.Create(1, 2)) => true,
            _ => @base.Evaled is Real { IsPositive: true } or Complex { ImaginaryPart: Rational { IsZero: false } }
        };

        /// <summary>
        /// Whether <c>first + second</c> (or <c>first - second</c>) is a whole number whatever the
        /// variables are: <c>(a + 1) - a</c> and <c>2a + (1 - 2a)</c> are. See
        /// <see cref="TheConstantItAlwaysIs"/>.
        /// </summary>
        private static bool DifferByAWholeNumber(Entity first, Entity second, bool subtract)
            => TheConstantItAlwaysIs(subtract ? first - second : first + second) is { } constant
               && constant.Denominator.Equals(EInteger.One);

        /// <summary>
        /// The number a sum is whatever its variables are, read term by term with the numeric
        /// factors of each term gathered, or <see langword="null"/> where some term does not cancel:
        /// <c>a + 1 - a</c> is 1, which the library's own normalisation leaves as it is, and
        /// <c>a + (a + 1)</c> is no number. A sum this cannot cancel is taken as not constant.
        /// </summary>
        internal static ERational? TheConstantItAlwaysIs(Entity sum)
        {
            var coefficients = new System.Collections.Generic.Dictionary<string, ERational>();
            foreach (var term in Sumf.LinearChildren(sum))
            {
                var coefficient = ERational.One;
                var rest = new System.Collections.Generic.List<string>();
                foreach (var factor in Mulf.LinearChildren(term))
                    if ((factor as Rational ?? (factor.Vars.Any() ? null : factor.Evaled as Rational)) is { } number)
                        coefficient = coefficient.Multiply(number.ERational);
                    else
                        rest.Add(factor.Stringize());
                rest.Sort(System.StringComparer.Ordinal);
                var key = string.Join(" * ", rest);
                coefficients[key] = coefficients.TryGetValue(key, out var already) ? already.Add(coefficient) : coefficient;
            }
            var constant = ERational.Zero;
            foreach (var pair in coefficients)
                if (pair.Key.Length == 0)
                    constant = pair.Value;
                else if (!pair.Value.IsZero)
                    return null;
            return constant;
        }

        private static bool ReadAlike(NegativeBaseReading one, NegativeBaseReading other, NegativeBaseReading third)
        {
            var anyRealRoot = one is NegativeBaseReading.RealRoot || other is NegativeBaseReading.RealRoot
                || third is NegativeBaseReading.RealRoot;
            var anyPrincipal = one is NegativeBaseReading.Principal || other is NegativeBaseReading.Principal
                || third is NegativeBaseReading.Principal;
            return !(anyRealRoot && anyPrincipal);
        }

        /// <summary>
        /// Whether <c>c ^ (k log(c, a)) = a ^ k</c> keeps its value: both sides are the principal
        /// <c>e^(k ln a)</c> where both powers are principal (<see cref="ThePowerIsPrincipal"/>).
        /// The left one is too over a base that is never a negative real, as e, pi and a positive
        /// number are. https://github.com/asc-community/AngouriMath/issues/2895
        /// </summary>
        internal static bool AMultipleOfALogarithmIsAPower(Entity c, Entity k, Entity a)
            => ThePowerIsPrincipal(a, k) && (NeverANegativeReal(c) || ThePowerIsPrincipal(c, k * MathS.Log(c, a)));

        /// <summary>
        /// Whether <c>a ^ (n / log(c, a)) = c ^ n</c> keeps its value, both sides being the
        /// principal <c>e^(n ln c)</c> where both powers are principal. The left one is not where
        /// a negative real a meets an exponent the power reads as a real root: at a = -8 and
        /// n = (ln(8) + i pi)/3, <c>a ^ (n / ln(a))</c> is -2 and <c>e^n</c> is <c>1 + 1.732i</c>.
        /// A real n over a real c puts that exponent off the real line at every negative a but c itself,
        /// where it is n, and c ^ n is principal; so does a real multiple of a or of 1/a, which is real
        /// wherever a is: <c>(-x)^(x / log(2, -x))</c> is <c>2^x</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2895
        /// </summary>
        internal static bool APowerOverALogarithmIsAPower(Entity a, Entity n, Entity c)
            => ThePowerIsPrincipal(c, n)
               && (ThePowerIsPrincipal(a, n / MathS.Log(c, a))
                   || (!n.Vars.Any() && n.Evaled is Real || ARealMultipleOfItOrItsReciprocal(n, a)) && c.Evaled is Real { IsZero: false });

        /// <summary>
        /// Whether <c>u^n</c>, as it is evaluated, is the principal power <c>e^(n Log u)</c>, which
        /// is what <c>e^(n ln u)</c> and <c>c^(n log(c, u))</c> are. It is unless a negative real
        /// <c>u</c> takes the real root: <c>e^(1/3 ln(-8))</c> is <c>1 + 1.732i</c> and
        /// <c>(-8)^(1/3)</c> is -2. https://github.com/asc-community/AngouriMath/issues/2735
        /// A symbolic exponent can be that 1/3, so it is principal only over a base that is never
        /// a negative real (<see cref="NeverANegativeReal"/>): <c>e^(k ln u)</c> is not <c>u^k</c>
        /// at u = -8, k = 1/3. https://github.com/asc-community/AngouriMath/issues/2895
        /// </summary>
        internal static bool ThePowerIsPrincipal(Entity @base, Entity exponent)
            => AsANumber(exponent) is Number number
                ? ReadingOf(number) is not NegativeBaseReading.RealRoot || @base.Evaled is Real { IsPositive: true }
                : NeverANegativeReal(@base) || OffTheRealLineWhereTheBaseIsNegative(@base, exponent);

        /// <summary>
        /// Whether <paramref name="exponent"/> is not a real number wherever <paramref name="base"/>
        /// is a negative real, so that the power is principal there too: an even power of w is a
        /// negative real only for a w off the real line, and a real multiple of w or of 1/w is then
        /// off it as well. <c>e^(x ln(x^2))</c> is <c>(x^2)^x</c> everywhere.
        /// https://github.com/asc-community/AngouriMath/issues/2895
        /// </summary>
        private static bool OffTheRealLineWhereTheBaseIsNegative(Entity @base, Entity exponent)
            => @base is Powf(var w, Integer { EInteger: var power }) && !power.IsZero && power.IsEven && w is not Number
               && ARealMultipleOfItOrItsReciprocal(exponent, w);

        /// <summary>
        /// Whether <paramref name="e"/> is <c>r w</c> or <c>r / w</c> for a real r other than 0, read
        /// with the real factors of both taken off: <c>x</c> is one of <c>-x</c>, and <c>2/x</c> of
        /// <c>a x</c> is not. Real wherever w is, and off the real line wherever w is.
        /// </summary>
        private static bool ARealMultipleOfItOrItsReciprocal(Entity e, Entity w)
        {
            return Core(e) is { } core && core.Vars.Any() && core == Core(w);

            static Entity? Core(Entity e) => e switch
            {
                Number => null,
                Mulf(Real { IsZero: false, IsFinite: true }, var rest) => Core(rest),
                Mulf(var rest, Real { IsZero: false, IsFinite: true }) => Core(rest),
                Divf(var rest, Real { IsZero: false, IsFinite: true }) => Core(rest),
                Divf(Real { IsZero: false, IsFinite: true }, var rest) => Core(rest),
                _ => e
            };
        }

        /// <summary>
        /// Whether <c>(u^n)^m = u^(n m)</c> for numeric exponents whatever <c>u</c> is, the
        /// integrator's question for a power of its variable. Beyond what
        /// <see cref="APowerOfAPowerMultiplies"/> says for a base it knows nothing of, it holds
        /// for <c>-1 &lt; n &lt;= 1</c>, where <c>n Arg u</c> stays inside <c>(-pi, pi]</c>, if the
        /// three exponents read a negative base alike: <c>(x^(1/2))^(1/2)</c> is <c>x^(1/4)</c>,
        /// <c>(x^(1/3))^(1/3)</c> is <c>x^(1/9)</c>, and <c>(x^(5/3))^(5/3)</c> is not
        /// <c>x^(25/9)</c> at <c>x = -1.5 + 0.75i</c>, nor <c>(x^(1/3))^(1/5)</c> <c>x^(1/15)</c> at
        /// <c>x = -1</c>. https://github.com/asc-community/AngouriMath/issues/2780
        /// A symbolic n with a whole m other than 1 and -1 can be principal where <c>n m</c> is a
        /// real root, as n = 1/6, m = 2. https://github.com/asc-community/AngouriMath/issues/2895
        /// </summary>
        internal static bool APowerOfAPowerOfAnyBaseMultiplies(Entity inner, Entity outer)
        {
            inner = AsANumber(inner);
            outer = AsANumber(outer);
            if (outer is Integer whole)
                return inner is not Number innerNumber
                       ? whole.EInteger.Abs().CompareTo(EInteger.One) <= 0
                       : ReadingOf(innerNumber) is not NegativeBaseReading.Principal
                       || ReadingOf(innerNumber * whole) is not NegativeBaseReading.RealRoot;
            return inner is Rational { ERational: var n } && outer is Rational { ERational: var m }
                   && n.CompareTo(ERational.FromInt32(-1)) > 0 && n.CompareTo(ERational.One) <= 0
                   && ReadAlike(ReadingOf(inner), ReadingOf(outer), ReadingOf(Rational.Create(n.Multiply(m))));
        }

        /// <summary>
        /// Whether <c>(a^n)^m = a^(n m)</c> keeps its value.
        /// </summary>
        /// <remarks>
        /// <para>
        /// For a whole m, <c>(a^n)^m</c> is <c>a^n</c> multiplied by itself, so it holds whatever a
        /// is -- unless <c>a^n</c> is principal and <c>a^(n m)</c> a real root: at a = -1,
        /// <c>(a^(1/6))^2</c> is <c>0.5 + 0.866i</c> and <c>a^(1/3)</c> is -1
        /// (<see cref="PowersOfOneBaseCombine"/>). https://github.com/asc-community/AngouriMath/issues/752
        /// A symbolic n can be that 1/6, so it multiplies only by 1 or -1, which keep its
        /// denominator, or over a base that is never a negative real (<see cref="NeverANegativeReal"/>):
        /// <c>(x^b)^2</c> is not <c>x^(2 b)</c> at x = -8, b = 1/6.
        /// https://github.com/asc-community/AngouriMath/issues/2895
        /// </para>
        /// <para>
        /// For any other m it needs a positive a, and that is not enough on its own: the principal
        /// m-th power of <c>a^n = e^(n ln a)</c> is <c>e^(m n ln a)</c> only while
        /// <c>Im(n ln a)</c> stays inside <c>(-pi, pi]</c>, the strip Log maps onto. At x = 4.2,
        /// <c>(e^(i x))^(5/3)</c> is <c>-0.946 + 0.324i</c> and <c>e^(5/3 i x)</c> is
        /// <c>0.754 + 0.657i</c>; and <c>sqrt(e^x)</c> at x = 4i is the negation of
        /// <c>e^(x/2)</c>. So the inner exponent must be real -- decidably, or by the reading the
        /// expression is taken under, as for <c>log_b(a^c)</c> (<see cref="MayTakeLogOfPower"/>)
        /// -- or numeric with <c>Im(n ln a)</c> decidably inside the strip.
        /// https://github.com/asc-community/AngouriMath/issues/2736
        /// </para>
        /// </remarks>
        internal static bool APowerOfAPowerMultiplies(Entity @base, Entity inner, Entity outer)
        {
            inner = AsANumber(inner);
            outer = AsANumber(outer);
            if (outer is Integer)
                return inner is not Number innerNumber
                       ? ((Integer)outer).EInteger.Abs().CompareTo(EInteger.One) <= 0 || NeverANegativeReal(@base)
                       : ReadingOf(innerNumber) is not NegativeBaseReading.Principal
                       || ReadingOf(innerNumber * (Integer)outer) is not NegativeBaseReading.RealRoot
                       || @base.Evaled is Real { IsPositive: true };
            if (MayTakeLogOfPower(@base, inner))
                return true;
            return inner is Number && IsPositiveReal(@base)
                   && (inner * MathS.Ln(@base)).Evaled is Complex { ImaginaryPart: var turn }
                   && turn.IsFinite && turn.EDecimal.Abs().CompareTo(EDecimal.FromDouble(3.14)) < 0;
        }

        [AddressableRules]
        internal static Entity PowerRules(Entity x) => x switch
        {
            // {} / {} = 1 provided not {} = 0
            // Two assumptions, not one: that a is not zero, and that a has a value at all.
            // https://github.com/asc-community/AngouriMath/issues/1174
            // Not a matrix, over which this is its inverse times itself: the identity where there is an inverse, which
            // evaluation decides, and nothing where there is none. https://github.com/asc-community/AngouriMath/issues/2948
            Divf(var any1, var any1a) when any1 == any1a && !ProductsOfMatrices.IsAMatrixToDivideBy(any1) =>
                new Providedf(1, !any1.EqualTo(0) & any1.DomainCondition),

            // {1}^({2} / log({3}, {1})) = {3}^{2}
            // Both powers are principal there, or the value moves: see APowerOverALogarithmIsAPower.
            // https://github.com/asc-community/AngouriMath/issues/2735
            // https://github.com/asc-community/AngouriMath/issues/2895
            Powf(var any1, Divf(var any2, Logf(var any3, var any1a))) when any1 == any1a && APowerOverALogarithmIsAPower(any1, any2, any3) => new Powf(any3, any2),

            // {} ^ n * {}
            Mulf(Powf(var any1, var any2), var any1a) when any1 == any1a => new Powf(any1, any2 + 1),
            Mulf(var any1, Powf(var any1a, var any2)) when any1 == any1a => new Powf(any1, any2 + 1),

            // {} ^ n * {} ^ m = {} ^ (n + m), where both sides read a negative base alike:
            // see PowersOfOneBaseCombine. https://github.com/asc-community/AngouriMath/issues/2735
            Mulf(Powf(var any1, var any2), Powf(var any1a, var any3)) when any1 == any1a && PowersOfOneBaseCombine(any1, any2, any3, subtract: false) => new Powf(any1, any2 + any3),

            // {} ^ n / {} ^ m = {} ^ (n - m)
            Divf(Powf(var any1, var any2), Powf(var any1a, var any3)) when any1 == any1a && PowersOfOneBaseCombine(any1, any2, any3, subtract: true) => new Powf(any1, any2 - any3),

            // ({} ^ {}) ^ {} = {} ^ ({} * {})
            //
            // True for a positive base whatever the exponents, and for any base when the
            // outer exponent is a whole number -- (a^b)^3 is a^b * a^b * a^b however a is
            // signed. Outside those two it is false, and it was applied unconditionally:
            //
            //     sqrt(x^2)      came back as x,    which at -0.63 is -0.63 where it is 0.63
            //     (x^2)^(3/2)    came back as x^3,  which at -2 is -8 where it is 8
            //
            // https://github.com/asc-community/AngouriMath/issues/752
            // Nor, for a symbolic b, is a whole exponent enough: see APowerOfAPowerMultiplies.
            // https://github.com/asc-community/AngouriMath/issues/2895
            // And a positive base is not enough off the real line: see APowerOfAPowerMultiplies.
            // https://github.com/asc-community/AngouriMath/issues/2736
            Powf(Powf(var any1, var any2), var any3)
                when APowerOfAPowerMultiplies(any1, any2, any3)
                => new Powf(any1, any2 * any3),

            // {1} ^ n * {2} ^ n = ({1} * {2}) ^ n
            //
            // The same condition the ({}^{})^{} rule above carries, and missing here for the
            // same reason -- both were written unconditionally and #752 only looked at one of
            // them. True for a whole n whatever the signs, since a^3 b^3 is (ab)(ab)(ab), and
            // for positive real bases whatever the exponent. Outside those two the two sides
            // can differ by a full turn of the argument:
            //
            //     sqrt(x) * sqrt(y)   came back as sqrt(x * y), and at x = y = -1 the first
            //                         is i * i = -1 while the second is sqrt(1) = 1
            //
            // https://github.com/asc-community/AngouriMath/issues/801
            // And declines the one shape the numeric-factor arm below undoes: that one takes a
            // numeric factor back out of `(c * a) ^ d` when d is numeric too, so
            // `1 ^ (-2) * x ^ (-2)` collected and expanded for ever. Where *both* bases are
            // numeric there is nothing to take out afterwards and this still fires, so
            // `2 ^ 2 * 3 ^ 2` collects and `3 ^ (-1/2) * 2 ^ (-1/2)` is still `sqrt(6) / 6`.
            // https://github.com/asc-community/AngouriMath/issues/1171
            Mulf(Powf(var any1, var any3), Powf(var any2, var any3a))
                when any3 == any3a
                     && (any3 is Integer
                         || (any1.Evaled is Real { IsPositive: true }
                             && any2.Evaled is Real { IsPositive: true }))
                     && !(any3 is Number && any1 is Number != any2 is Number)
                => new Powf(any1 * any2, any3),
            // Same condition, same reason -- sqrt(2) / sqrt(-3) is -0.8165i where
            // (2 / -3)^(1/2) is +0.8165i. https://github.com/asc-community/AngouriMath/issues/802
            //
            // This gathering was what let the limit machinery read a 1^oo out of a quotient,
            // so guarding it here used to cost `(x^2 + 1)^x / (x^2)^x` its limit. The limit
            // reader now recognises the quotient itself, where the identity is checkable
            // because there is a destination to be near and the bases can be required to be
            // positive on the way to it -- see ApplySecondRemarkable.
            Divf(Powf(var any1, var any3), Powf(var any2, var any3a))
                when any3 == any3a
                     && (any3 is Integer
                         || (any1.Evaled is Real { IsPositive: true }
                             && any2.Evaled is Real { IsPositive: true }))
                => new Powf(any1 / any2, any3),

            // {1} ^ n / {2} ^ (c * n) = ({1} / {2} ^ c) ^ n, and the same the other way up.
            //
            // The rule above pairs two powers by their exponents, and the ({}^{})^{} rule
            // further up rewrites (b^c)^n as b^(c*n) -- on the child, on the way up, so it
            // has already happened by the time the pair is looked at. Where it applies to
            // only one of the two, which is whenever only one base is itself a power, the
            // exponents stop matching and the pair is lost: (a^2)^x / (b^2)^x gathers,
            // because both sides moved together, while (a^2)^x / b^x does not.
            // These read that pair back. Restricted to a whole c so that nothing gains a
            // root it did not have -- b^c goes into the base, rather than the exponent
            // being divided. https://github.com/asc-community/AngouriMath/issues/740
            // And guarded as the rule above is, since gathering the exponent is the same move:
            // at {1} = 1, {2} = -1, n = 1/2 the quotient is 1 / (-1) ^ 1 = -1 and the gathered
            // power (1 / 1) ^ (1/2) is 1.
            Divf(Powf(var any1, var any3), Powf(var any2, Mulf(Integer { IsPositive: true } const1, var any3a)))
                when any3 == any3a
                     && (any3 is Integer
                         || (any1.Evaled is Real { IsPositive: true }
                             && any2.Evaled is Real { IsPositive: true }))
                => new Powf(any1 / new Powf(any2, const1), any3),
            Divf(Powf(var any1, Mulf(Integer { IsPositive: true } const1, var any3)), Powf(var any2, var any3a))
                when any3 == any3a
                     && (any3 is Integer
                         || (any1.Evaled is Real { IsPositive: true }
                             && any2.Evaled is Real { IsPositive: true }))
                => new Powf(new Powf(any1, const1) / any2, any3),

            // x / x^n
            Divf(var any1, Powf(var any1a, var any2)) when any1 == any1a => new Powf(any1, 1 - any2),

            // x^n / x
            Divf(Powf(var any1, var any2), var any1a) when any1 == any1a => new Powf(any1, any2 - 1),

            // c ^ log(c, a) = a for a number other than 0 and 1, which are refused: 1 ^ log(1, a)
            // is 1 rather than a.
            Powf(Number const1, Logf(Number const1a, var any1)) when const1 == const1a && const1 != Integer.Zero && const1 != Integer.One => any1,

            // The same through a constant -- e, whose ln(a) is stored as log(e, a), and pi --
            // which is decidably neither 0 nor 1, so nothing is left to discharge. Not restricted
            // to the positive reals: on the principal branch ln(-3) is ln(3) + i*pi and
            // e^(ln(3) + i*pi) is -3; and at a = 0 both sides are 0, since ln(0) is -oo here and
            // e^(-oo) is 0. https://github.com/asc-community/AngouriMath/issues/994
            Powf(Constant base1, Logf(Constant base1a, var any1))
                when base1 == base1a => any1,

            // And through a symbol, where b != 0 and b != 1 cannot be decided and travel with the
            // answer as its condition: the logarithm's own domain condition, which the rewrite
            // would otherwise drop.
            Powf(var base1, Logf(var base1a, var any1))
                when base1 == base1a && base1 is not Number and not Constant
                => any1.Provided(!base1.EqualTo(0) & !base1.EqualTo(1)),

            // c ^ (k log(c, a)) = a ^ k, the same three ways, with the multiplier on either side
            // of the logarithm. https://github.com/asc-community/AngouriMath/issues/994
            // Each is the principal power e^(k ln a), which a ^ k is unless a negative a takes
            // the real root, as it can under a symbolic k: see AMultipleOfALogarithmIsAPower.
            // https://github.com/asc-community/AngouriMath/issues/2735
            // https://github.com/asc-community/AngouriMath/issues/2895
            Powf(Number const1, Mulf(var k, Logf(Number const1a, var any1))) when const1 == const1a && const1 != Integer.Zero && const1 != Integer.One && AMultipleOfALogarithmIsAPower(const1, k, any1) => new Powf(any1, k),
            Powf(Number const1, Mulf(Logf(Number const1a, var any1), var k)) when const1 == const1a && const1 != Integer.Zero && const1 != Integer.One && AMultipleOfALogarithmIsAPower(const1, k, any1) => new Powf(any1, k),
            Powf(Constant base1, Mulf(var k, Logf(Constant base1a, var any1))) when base1 == base1a && AMultipleOfALogarithmIsAPower(base1, k, any1) => new Powf(any1, k),
            Powf(Constant base1, Mulf(Logf(Constant base1a, var any1), var k)) when base1 == base1a && AMultipleOfALogarithmIsAPower(base1, k, any1) => new Powf(any1, k),
            Powf(var base1, Mulf(var k, Logf(var base1a, var any1)))
                when base1 == base1a && base1 is not Number and not Constant && AMultipleOfALogarithmIsAPower(base1, k, any1)
                => new Powf(any1, k).Provided(!base1.EqualTo(0) & !base1.EqualTo(1)),
            Powf(var base1, Mulf(Logf(var base1a, var any1), var k))
                when base1 == base1a && base1 is not Number and not Constant && AMultipleOfALogarithmIsAPower(base1, k, any1)
                => new Powf(any1, k).Provided(!base1.EqualTo(0) & !base1.EqualTo(1)),
            // And with the logarithm a factor further down the product, as the sort leaves it:
            // e ^ (-ln(y) * y) is (-1 * ln(y)) * y. https://github.com/asc-community/AngouriMath/issues/2725
            Powf(var base1, Mulf exponent) when PowerOfALogarithmAmongFactors(base1, exponent) is { } power => power,

            Mulf(Powf(var any1, var any3), Mulf(var any1a, var any2)) when any1 == any1a => new Powf(any1, any3 + 1) * any2,
            Mulf(Powf(var any1, var any3), Mulf(var any2, var any1a)) when any1 == any1a => new Powf(any1, any3 + 1) * any2,
            Mulf(Mulf(var any1, var any2), Powf(var any1a, var any3)) when any1 == any1a => new Powf(any1, any3 + 1) * any2,
            Mulf(Mulf(var any2, var any1), Powf(var any1a, var any3)) when any1 == any1a => new Powf(any1, any3 + 1) * any2,

            // (a * x) ^ c = a^c * x^c
            //
            // Taking a factor out from under a root needs that factor to be positive, or the
            // root to be a whole power. With a negative one it moves the branch: sqrt(-x)
            // became sqrt(-1) * sqrt(x) = i * sqrt(x), and at x = -0.63 the first is 0.7937
            // while the second is -0.7937 -- the negation, not the value. A positive constant
            // is safe whatever the sign of x, which is why the rule is narrowed rather than
            // removed. https://github.com/asc-community/AngouriMath/issues/752
            // And declines when the other factor is numeric as well, because then there is nothing
            // to take the factor out *of*: the shared-exponent arm above collects those back
            // together, and the two looped. `(2 * 3) ^ 2` folds to 36 on its own.
            // https://github.com/asc-community/AngouriMath/issues/1171
            Powf(Mulf(Number const1, var any1), Number const2)
                when (const2 is Integer || const1 is Real { IsPositive: true })
                     && any1 is not Number =>
                new Powf(const1, const2) * new Powf(any1, const2),

            // {1} ^ (-1) = 1 / {1}
            Powf(var any1, Integer(-1)) => 1 / any1,

            // (a / {})^b * {} = a^b * {}^(1-b)
            //
            // Splitting the power of the quotient is (c / a)^d = c^d * a^(-d), which is not true
            // on the whole plane: see AReciprocalPowerSplits. sqrt(1/x) * sqrt(x) came back as 1,
            // and at x = -2 it is -1.
            Mulf(Powf(Divf(Number const1, var any1), Number const2), var any1a)
                when any1 == any1a && AReciprocalPowerSplits(const1, const2) =>
                new Powf(const1, const2) * new Powf(any1, 1 - const2),
            Mulf(Powf(Divf(Number const1, var any1), Number const2), Powf(var any1a, Number const3))
                when any1 == any1a && AReciprocalPowerSplits(const1, const2) && PowersOfOneBaseCombine(any1, const3, const2, subtract: true)
                => new Powf(const1, const2) * new Powf(any1, const3 - const2),

            // {1} / {2} / {2}
            Divf(Divf(var any1, var any2), var any2a) when any2 == any2a =>
                any1 / new Powf(any2, 2),
            Divf(Divf(var any1, Powf(var any2, var any3)), var any2a) when any2 == any2a =>
                any1 / new Powf(any2, any3 + 1),
            Divf(Divf(var any1, var any2), Powf(var any2a, var any3)) when any2 == any2a =>
                any1 / new Powf(any2, any3 + 1),
            Divf(Divf(var any1, Powf(var any2, var any4)), Powf(var any2a, var any3)) when any2 == any2a && PowersOfOneBaseCombine(any2, any3, any4, subtract: false) =>
                any1 / new Powf(any2, any3 + any4),

            // x * {} ^ {} = {} ^ {} * x
            Mulf(Variable var1, Powf(var any1, var any2)) => new Powf(any1, any2) * var1,

            // log_b(a^c) = c * log_b(a) holds where c * ln(a) stays inside the strip
            // Im in (-pi, pi] that ln maps onto, and not in general: ln(e^(3*pi*i)) is pi*i
            // while 3*pi*i is not, the two differing by exactly the 2*pi*i the principal branch
            // discards. A base that is a positive real makes ln(a) real, and a real exponent then
            // keeps the product real, so there is nothing to discard. Anything else is left as
            // written -- including a symbolic exponent under the default complex reading, where
            // the question is not decidable.
            // https://github.com/asc-community/AngouriMath/issues/902
            // Or the limit machinery is reading the expression towards a destination and has
            // established the base holds a positive sign on the way to it, which is the same
            // second way in that the logarithm gathering below takes.
            Logf(var any1, Powf(var any2, var any3))
                when MayTakeLogOfPower(any2, any3) => any3 * MathS.Log(any1, any2),
            // The same identity for a rational literal that is a power without saying so:
            // ln(16/9) is 2 ln(4/3), which is longer on its own and is what lets
            // ln(4/3) + ln(16/9) / 2 collect to 2 ln(4/3). A positive root only, so the
            // principal branch has nothing to discard; the metric decides whether the longer
            // form is kept. https://github.com/asc-community/AngouriMath/issues/1212
            Logf(var any1, Rational literal)
                when TreeAnalyzer.TryPerfectPower(literal, out var root, out var exponent)
                => Integer.Create(exponent) * MathS.Log(any1, root),
            // A negative multiple of the logarithm of a rational between 0 and 1 is turned round:
            // c log_b(p/q) = (-c) log_b(q/p), which holds on the principal branch because p/q is a
            // positive real. ln(1/b) = -ln(b) below matches a written quotient and never the
            // literal 1/2, so -ln(1/2) was left as written. Only under a negative coefficient,
            // where the sign it takes off pays for itself: turning a bare ln(1/2) into -ln(2)
            // inside the pass hid it from e^(x ln(1/2)) = (1/2)^x, which reads the logarithm as
            // the exponent's direct factor. https://github.com/asc-community/AngouriMath/issues/2617
            Mulf(Rational { IsNegative: true } coefficient, Logf(var any1, Rational literal)) when IsARationalBelowOne(literal)
                => (-coefficient).InnerSimplified * MathS.Log(any1, Reciprocal(literal)),
            Mulf(Logf(var any1, Rational literal), Rational { IsNegative: true } coefficient) when IsARationalBelowOne(literal)
                => (-coefficient).InnerSimplified * MathS.Log(any1, Reciprocal(literal)),
            // log_b(b) is 1 wherever it is defined at all, so the condition to carry is the
            // node's own and not one written out here. Asserting `any1 > 0` stated the real
            // reading inside the rule and was wrong in both directions at once: undefined at
            // x = -3, where log(-3, -3) evaluates to 1, and defined at x = 1, where
            // log(1, 1) is NaN. Reading the condition instead gets both, and follows the
            // reading rather than fixing it.
            // https://github.com/asc-community/AngouriMath/issues/721
            Logf(var any1, var any1a) logarithm when any1 == any1a
                => new Providedf(1, logarithm.DomainCondition),
            // ln(1/b) = -ln(b) is false on the negative reals, for the reason the pair of rules
            // below is guarded for: the principal argument does not negate with its logarithm.
            // At b = -0.63, ln(1/b) is 0.462 + pi*i and -ln(b) is 0.462 - pi*i. These three were
            // applied unconditionally while their neighbours ten lines down carried a guard, and
            // `Sources/Tests/Harnesses/RuleCheck` reports them once its corpus is wide enough to build the shape.
            //
            // The condition is the same one, and is asked through the same helper: ln(1/b) is
            // ln(1) - ln(b), so a reciprocal is the difference case with a numerator of 1. Both
            // ways of earning it carry over -- the operand is decidably a positive real, or the
            // limit machinery is reading towards a destination and has established the sign.
            // https://github.com/asc-community/AngouriMath/issues/721
            Logf(Divf(Integer(1), var any1), Divf(Integer(1), var any2))
                when MayGatherLogarithms(Integer.One, any1, isDifference: true)
                     && MayGatherLogarithms(Integer.One, any2, isDifference: true)
                => MathS.Log(any1, any2),
            Logf(var any1, Divf(Integer(1), var any2))
                when MayGatherLogarithms(Integer.One, any2, isDifference: true)
                => -MathS.Log(any1, any2),
            Logf(Divf(Integer(1), var any1), var any2)
                when MayGatherLogarithms(Integer.One, any1, isDifference: true)
                => -MathS.Log(any1, any2),
            

            // ln(a) + ln(b) = ln(a*b), and the difference likewise, are false off the positive
            // reals: at x = -3 the sum of ln(x) and ln(x+1) exceeds ln(x*(1+x)) by 2*pi*i, the
            // turn of the argument the principal branch discards. Both were applied
            // unconditionally, and that was the last disagreement `boundcheck` reported.
            //
            // Two ways to earn them. Either the operands are decidably positive here, or the
            // limit machinery is reading the expression towards a destination and has
            // established that they hold their sign on the way to it -- which is the only thing
            // that can discharge the condition for a symbol, and is what the identity is for.
            // Withdrawing it outright does not merely cost coverage: the limit machinery's own
            // expansion creates the pairs, so nothing puts them back and some limits stop
            // terminating. https://github.com/asc-community/AngouriMath/issues/721
            Sumf(Logf(var any3, var any1), Logf(var any3a, var any2)) when any3 == any3a
                && MayGatherLogarithms(any1, any2, isDifference: false) => any3.Log(any1 * any2),
            Minusf(Logf(var any3, var any1), Logf(var any3a, var any2)) when any3 == any3a
                && MayGatherLogarithms(any1, any2, isDifference: true) => any3.Log(any1 / any2),

            // sqrt(8) = 2 * sqrt(2), cbrt(54) = 3 * cbrt(2)
            Powf(Integer { IsPositive: true } radicand, Rational and not Integer and var power)
                when ReduceRadical(radicand, power) is { } reduced => reduced,

            // sqrt(5 + 2*sqrt(6)) = sqrt(2) + sqrt(3). The rule above takes a whole power out
            // from under one root; this one takes a root out from under another, which is the
            // nesting rather than the size.
            Powf(var radicand, Rational half)
                when half.ERational.Equals(ERational.Create(EInteger.One, EInteger.FromInt32(2)))
                    && DenestRadical(radicand) is { } denested => denested,

            _ => x
        };

        /// <summary>
        /// Gathers the factors of a product that are powers of one base, wherever they sit
        /// in it: <c>a^n * c * a^m</c> becomes <c>a^(n+m) * c</c>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="PowerRules"/> already has <c>{}^n * {}^m = {}^(n+m)</c>, but it pairs
        /// two sibling nodes, and a product is a tree rather than a list -- in
        /// <c>sin(x)^4 * (-6) * sin(x)^2</c> the constant sits between the two powers, so
        /// they are never siblings and the rule never fires. Full <see cref="Entity.Simplify"/>
        /// gets these because it reassociates and sorts the factors first; nothing that
        /// normalises without sorting does.
        /// </para>
        /// <para>
        /// <c>a^n * a^m = a^(n+m)</c> holds for the principal power: the two sides are
        /// <c>e^(n Log a) * e^(m Log a)</c> and <c>e^((n+m) Log a)</c>. But a negative base takes
        /// the real root under an exponent of odd denominator below 10, and a real root beside a
        /// principal power is not one power: <c>x^(1/3) * x^(1/2)</c> is not <c>x^(5/6)</c> at
        /// x = -1. So the two are gathered only where <see cref="PowersOfOneBaseCombine"/> says
        /// both sides read the base alike. https://github.com/asc-community/AngouriMath/issues/2780
        /// The one point it does not cover is <c>a = 0</c> with a negative exponent, where
        /// <c>0^2 * 0^(-1)</c> is undefined and <c>0^1</c> is 0 -- so this is applied to
        /// integrands, where an antiderivative may differ on a measure-zero set, and not in
        /// <see cref="PowerRules"/>. https://github.com/asc-community/AngouriMath/issues/781
        /// </para>
        /// </remarks>
        internal static Entity GatherPowersOfOneBase(Entity x)
        {
            if (x is not (Mulf or Divf))
                return x;

            // Exponent null marks a factor that is carried through untouched.
            var factors = new List<(Entity Base, Entity? Exponent)>();
            var merged = false;
            foreach (var factor in Mulf.LinearChildren(x))
            {
                var (@base, exponent) = Decompose(factor);
                // Numeric factors are left to evaluation, which folds 2 * 2 into 4. Gathering
                // them here would write it as 2^2 and call that progress.
                if (@base is Number)
                {
                    factors.Add((factor, null));
                    continue;
                }
                var found = false;
                for (var i = 0; i < factors.Count; i++)
                    if (factors[i].Exponent is { } already && factors[i].Base == @base
                        && PowersOfOneBaseCombine(@base, already, exponent, subtract: false))
                    {
                        // Only the exponent is folded, never the product around it.
                        // InnerSimplified on the whole expression rewrites x^(-2) back into
                        // 1/x^2, and SolveAsPolynomialTerm turns a 1/x^n it is handed into
                        // Pow(x, -n) again -- the two normalisations chase each other until
                        // the stack runs out.
                        factors[i] = (@base, (already + exponent).InnerSimplified);
                        merged = found = true;
                        break;
                    }
                if (!found)
                    factors.Add((@base, exponent));
            }

            // Rebuilding unconditionally would rewrite every quotient in the tree as a
            // negative power, since LinearChildren flattens a / b into a * b^(-1).
            if (!merged)
                return x;

            Entity? result = null;
            foreach (var (@base, exponent) in factors)
            {
                // An exponent read off a factor below the bar is a tree, `3/2 * (-1)`, and is
                // written as the number it is: every integration rule reads a fractional
                // power as a `Powf` of a `Rational`, and `(tan(x) tan(2x))^(3/2)` below the bar
                // came through here as a power of `3/2 * (-1)` that none of them read --
                // Timofeev's 606, eight seconds of declines for what the rules answer in one.
                // Unless rounding made the number: x^(1 - erf(20)) is not x^0.
                // https://github.com/asc-community/AngouriMath/issues/3102
                var written = exponent is null or Number ? exponent : exponent.Evaled is Number folded && !RestsOnARounding(exponent) ? folded : exponent;
                var factor = written switch
                {
                    null => @base,
                    Integer(1) => @base,
                    _ => new Powf(@base, written)
                };
                result = result is null ? factor : result * factor;
            }
            return result ?? x;
        }

        /// <summary>
        /// Whether <paramref name="entity"/> is a real strictly above zero, decided rather than
        /// assumed. <c>ln</c> of such a number is a real, so a real multiple of it stays on the
        /// real line and inside <c>ln</c>'s principal strip.
        /// </summary>
        /// <remarks>
        /// Finiteness is checked separately because <see cref="Real.IsPositive"/> is
        /// <c>!IsNegative &amp;&amp; !IsZero</c>, which <c>NaN</c> and <c>+oo</c> both satisfy.
        /// </remarks>
        private static bool IsPositiveReal(Entity entity)
            => entity.Evaled is Real { EDecimal.IsFinite: true } value && value.IsPositive;

        /// <summary>
        /// <c>c ^ (k * log(c, a))</c> written <c>a ^ k</c> where the logarithm is a factor of the
        /// product below its top, as in <c>(m * log(c, a)) * n</c>: the arms above read it only as
        /// one of the top two operands. <see langword="null"/> where it is one of those, where no
        /// factor or more than one is a logarithm to the base <c>c</c>, and where <c>c</c> is 0 or
        /// 1. A symbolic base carries <c>c</c> neither 0 nor 1 as the answer's condition, as the
        /// arms above do. https://github.com/asc-community/AngouriMath/issues/2725
        /// And only where that keeps the value, as for those arms
        /// (<see cref="AMultipleOfALogarithmIsAPower"/>). https://github.com/asc-community/AngouriMath/issues/2895
        /// </summary>
        internal static Entity? PowerOfALogarithmAmongFactors(Entity @base, Mulf exponent)
        {
            if (exponent.Multiplier is Logf || exponent.Multiplicand is Logf
                || @base is Number number && (number == Integer.Zero || number == Integer.One))
                return null;
            var factors = new System.Collections.Generic.List<Entity>();
            Gather(exponent, factors);
            var at = -1;
            for (var i = 0; i < factors.Count; i++)
                if (factors[i] is Logf(var logBase, _) && logBase == @base)
                {
                    if (at >= 0)
                        return null;
                    at = i;
                }
            if (at < 0)
                return null;
            var antilogarithm = ((Logf)factors[at]).Antilogarithm;
            factors.RemoveAt(at);
            var k = factors[0];
            for (var i = 1; i < factors.Count; i++)
                k *= factors[i];
            if (!AMultipleOfALogarithmIsAPower(@base, k, antilogarithm))
                return null;
            var power = new Powf(antilogarithm, k);
            return @base is Number or Constant ? power : power.Provided(!@base.EqualTo(0) & !@base.EqualTo(1));

            static void Gather(Entity node, System.Collections.Generic.List<Entity> into)
            {
                if (node is Mulf(var left, var right))
                {
                    Gather(left, into);
                    Gather(right, into);
                }
                else
                    into.Add(node);
            }
        }

        /// <summary>
        /// Whether <paramref name="literal"/> lies strictly between 0 and 1, so that its logarithm
        /// is minus that of its reciprocal. https://github.com/asc-community/AngouriMath/issues/2617
        /// </summary>
        internal static bool IsARationalBelowOne(Rational literal)
            => literal is not Integer && literal.ERational.Sign > 0
               && literal.ERational.Numerator.CompareTo(literal.ERational.Denominator) < 0;

        /// <summary>The reciprocal of a non-zero rational, as a rational.</summary>
        internal static Rational Reciprocal(Rational literal)
            => Rational.Create(literal.ERational.Denominator, literal.ERational.Numerator);

        /// <summary>
        /// Whether the exponent may be pulled out of a logarithm: because the base is a decidably
        /// positive number and the exponent may be taken as real, or because a limit is being read
        /// and the base holds a positive sign on the approach to its destination while the exponent
        /// is real along it.
        /// </summary>
        internal static bool MayTakeLogOfPower(Entity @base, Entity exponent)
            => (IsPositiveReal(@base) && MayBeTakenAsReal(exponent))
               || Algebra.LimitFunctional.MayTakeLogOfPowerHere(@base, exponent);

        /// <summary>
        /// Whether two antilogarithms may be gathered into one: because both are decidably
        /// positive numbers, or because a limit is being read and they hold their sign on the
        /// approach to its destination.
        /// </summary>
        internal static bool MayGatherLogarithms(Entity left, Entity right, bool isDifference)
            => (IsPositiveReal(left) && IsPositiveReal(right))
               || Algebra.LimitFunctional.MayGatherLogarithmsHere(left, right, isDifference);

        /// <summary>
        /// Whether this operand may be taken as real: because the expression is being read as a
        /// real-valued one, because the node's own declared codomain says so, or because its value
        /// is a real to begin with.
        /// </summary>
        /// <remarks>
        /// The first two are the disjunction <c>Patterns.EqualityInequality.cs</c> uses to ask the
        /// same question. A bare <see cref="Variable"/> is <c>Domain.Any</c>, so a symbol under the
        /// default complex reading answers <see langword="false"/> here -- which is the point.
        /// </remarks>
        private static bool MayBeTakenAsReal(Entity entity)
            => MathS.Settings.Codomain.Value is AngouriMath.Core.Domain.Real
               || IsKnownReal(entity)
               || entity.Evaled is Real { EDecimal.IsFinite: true };

        /// <summary>
        /// Reads a factor of a product as a base and an exponent.
        /// </summary>
        /// <remarks>
        /// The nested case is not cosmetic: <see cref="Mulf.LinearChildren"/> writes a
        /// divisor as <c>(...)^(-1)</c>, so <c>x^3 / x^2</c> arrives as
        /// <c>x^3 * (x^2)^(-1)</c>, whose second factor has base <c>x^2</c> rather than
        /// <c>x</c> and would be read as an unrelated base. Unwrapping it is
        /// <c>(a^b)^n = a^(b*n)</c>, which holds for a whole <c>n</c> whatever the sign of
        /// <c>a</c> -- the same guard the <c>({}^{})^{}</c> rule above carries, and for the
        /// same reason. https://github.com/asc-community/AngouriMath/issues/752
        /// </remarks>
        private static (Entity Base, Entity Exponent) Decompose(Entity factor)
        {
            if (factor is not Powf(var @base, var exponent))
                return (factor, 1);
            // And under the conditions APowerOfAPowerMultiplies states, which a positive base alone
            // does not meet: https://github.com/asc-community/AngouriMath/issues/2780
            while (@base is Powf(var inner, var innerExponent)
                   && APowerOfAPowerMultiplies(inner, innerExponent, exponent))
            {
                exponent = innerExponent * exponent;
                @base = inner;
            }
            return (@base, exponent);
        }

        /// <summary>
        /// Largest divisor tried when reducing a radical. Reducing sqrt(n) exactly would
        /// mean factoring n, which is not something a simplification pass can afford to
        /// do on every node. Trial division by small divisors catches every radical that
        /// turns up in practice; anything left stays under the root, which is still a
        /// correct answer, just not a fully reduced one.
        /// </summary>
        private const int MaxRadicalTrialDivisor = 1000;

        /// <summary>
        /// Rewrites <c>n ^ (p/q)</c> as <c>a ^ p * b ^ (p/q)</c> where <c>n = a^q * b</c>,
        /// i.e. pulls every q-th power out from under the root.
        /// </summary>
        /// <returns>
        /// <see langword="null"/> when nothing can be pulled out, so that the rule does
        /// not fire and rewriting terminates.
        /// </returns>
        internal static Entity? ReduceRadical(Integer radicand, Rational power)
        {
            var denominator = power.ERational.Denominator;
            if (denominator < 2 || denominator > 64)
                return null;
            var root = denominator.ToInt32Checked();

            var inside = radicand.EInteger;
            if (inside <= 1)
                return null;

            var outside = EInteger.One;
            for (int divisor = 2; divisor <= MaxRadicalTrialDivisor; divisor++)
            {
                var divisorPower = EInteger.FromInt32(divisor).Pow(root);
                if (divisorPower > inside)
                    break;
                while (inside.Remainder(divisorPower).IsZero)
                {
                    inside /= divisorPower;
                    outside *= EInteger.FromInt32(divisor);
                }
            }

            if (outside.Equals(EInteger.One))
                return null; // already reduced; firing here would loop forever

            // n^(p/q) = (a^q * b)^(p/q) = a^p * b^(p/q)
            return new Powf(Integer.Create(outside), Integer.Create(power.ERational.Numerator))
                 * new Powf(Integer.Create(inside), power);
        }

        /// <summary>
        /// The exact square root of a non-negative rational, or <see langword="null"/> where it
        /// has none. <c>4/9</c> gives <c>2/3</c>; <c>2</c> gives nothing.
        /// </summary>
        /// <remarks>
        /// A rational in lowest terms is a square exactly when its numerator and denominator both
        /// are, since a square's prime factorisation has even exponents throughout and the two
        /// share no prime. Asked of each separately, which is why there is no gcd here.
        /// </remarks>
        private static ERational? ExactSquareRoot(ERational value)
        {
            if (value.IsNegative || !value.IsFinite)
                return null;
            var numerator = value.Numerator.Sqrt();
            if (!numerator.Multiply(numerator).Equals(value.Numerator))
                return null;
            var denominator = value.Denominator.Sqrt();
            if (!denominator.Multiply(denominator).Equals(value.Denominator))
                return null;
            return ERational.Create(numerator, denominator);
        }

        /// <summary>
        /// <c>sqrt(a + b*sqrt(c))</c> written without the nesting, as <c>sqrt(x) +- sqrt(y)</c>,
        /// or <see langword="null"/> where it has no such form.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Squaring <c>sqrt(x) + sqrt(y)</c> gives <c>x + y + 2*sqrt(x*y)</c>, so matching it
        /// against <c>a + b*sqrt(c)</c> asks for <c>x + y = a</c> and <c>4*x*y = b^2*c</c> —
        /// which makes <c>x</c> and <c>y</c> the two roots of <c>t^2 - a*t + b^2*c/4</c>, namely
        /// <c>(a +- sqrt(a^2 - b^2*c))/2</c>. They are rational exactly when
        /// <c>d = a^2 - b^2*c</c> is the square of one, and that is the whole test: a decidable
        /// question in exact arithmetic rather than a search.
        /// </para>
        /// <para>
        /// <b>The sign of <c>b</c> chooses between the two forms.</b> Squaring gives
        /// <c>a + |b|*sqrt(c)</c> whichever way, since <c>2*sqrt(x*y)</c> is not negative — so a
        /// negative <c>b</c> is the difference <c>sqrt(x) - sqrt(y)</c>, which needs
        /// <c>x >= y</c> and gets it, <c>sqrt(d)</c> being non-negative.
        /// </para>
        /// <para>
        /// <b>Every condition reduces to two.</b> The identity needs <c>x</c> and <c>y</c>
        /// non-negative and the radicand itself non-negative; given <c>a >= 0</c> and
        /// <c>d >= 0</c>, all of them follow — <c>sqrt(d) &lt;= a</c> makes <c>y</c>
        /// non-negative, and <c>a - |b|*sqrt(c) >= 0</c> is <c>d >= 0</c> restated. So the rule
        /// asks for a non-negative <c>a</c> and a <c>d</c> that is a rational square, and needs
        /// nothing else.
        /// </para>
        /// <para>
        /// Returns null rather than the input where it does not apply, so the rule does not fire
        /// and the rewriting terminates — the same contract as
        /// <see cref="ReduceRadical(Integer, Rational)"/> above.
        /// </para>
        /// </remarks>
        internal static Entity? DenestRadical(Entity radicand)
        {
            // a + b*sqrt(c), read off the sum's terms: exactly one rational, exactly one
            // rational multiple of a root. Anything else is not this shape.
            ERational? rational = null;
            ERational? coefficient = null;
            ERational? under = null;
            foreach (var term in Sumf.LinearChildren(radicand))
            {
                if (term.Evaled is Rational whole)
                {
                    if (rational is not null)
                        return null;
                    rational = whole.ERational;
                    continue;
                }
                if (coefficient is not null || !TryReadRootTerm(term, out var scale, out var inside))
                    return null;
                coefficient = scale;
                under = inside;
            }

            if (rational is not { } a || coefficient is not { } b || under is not { } c)
                return null;
            if (a.IsNegative)
                return null;

            var discriminant = a.Multiply(a).Subtract(b.Multiply(b).Multiply(c));
            if (ExactSquareRoot(discriminant) is not { } root)
                return null;

            var two = ERational.FromInt32(2);
            var x = a.Add(root).Divide(two);
            var y = a.Subtract(root).Divide(two);

            // Nothing was nested to begin with if the inner root is a square, and this would
            // then compete with `ReduceRadical` over the same expression rather than answering
            // a question it left.
            if (ExactSquareRoot(c) is not null)
                return null;

            Entity first = MathS.Sqrt(Rational.Create(x)).InnerSimplified;
            Entity second = MathS.Sqrt(Rational.Create(y)).InnerSimplified;
            return b.IsNegative ? first - second : first + second;
        }

        /// <summary>
        /// A term of the form <c>k * sqrt(m)</c> with both rational, as its two parts.
        /// <c>sqrt(6)</c> is read with a <c>k</c> of one.
        /// </summary>
        /// <remarks>
        /// <b>Any half-integer exponent counts, not only one half.</b> The rules that run
        /// alongside this one gather <c>2 * sqrt(2)</c> into <c>2 ^ (3/2)</c>, so by the time a
        /// radicand reaches here its root has usually been folded into its coefficient — and a
        /// reader that insists on a written <c>sqrt</c> sees <c>3 + 2 ^ (3/2)</c> and declines a
        /// radicand it can perfectly well denest. <c>m ^ (p/2)</c> for odd <c>p</c> is
        /// <c>m ^ ((p - 1) / 2) * sqrt(m)</c>, which is the same two parts; an even <c>p</c> is
        /// not a root at all and is read as an ordinary rational factor by the case below.
        /// </remarks>
        private static bool TryReadRootTerm(Entity term, out ERational scale, out ERational inside)
        {
            scale = ERational.One;
            inside = ERational.Zero;
            var seenRoot = false;
            foreach (var factor in Mulf.LinearChildren(term))
                switch (factor)
                {
                    case Powf(var under, Rational exponent)
                        when exponent.ERational.Denominator.Equals(EInteger.FromInt32(2))
                            && under.Evaled is Rational { ERational.Sign: > 0 } radicand:
                        if (seenRoot)
                            return false;
                        seenRoot = true;
                        inside = radicand.ERational;
                        // p/2 with p odd, the denominator being two in lowest terms. The whole
                        // part comes out as a factor and the half stays under the root.
                        var half = exponent.ERational.Numerator
                            .Subtract(EInteger.One).Divide(EInteger.FromInt32(2));
                        scale = scale.Multiply(Pow(radicand.ERational, half));
                        break;
                    case var other when other.Evaled is Rational multiplier:
                        scale = scale.Multiply(multiplier.ERational);
                        break;
                    default:
                        return false;
                }
            return seenRoot;
        }

        /// <summary>A rational raised to a whole power, negative exponents included.</summary>
        private static ERational Pow(ERational value, EInteger exponent)
        {
            if (exponent.IsZero)
                return ERational.One;
            var magnitude = exponent.Abs().ToInt32Checked();
            var result = ERational.One;
            for (var i = 0; i < magnitude; i++)
                result = result.Multiply(value);
            return exponent.Sign < 0 ? ERational.One.Divide(result) : result;
        }
    }
}
