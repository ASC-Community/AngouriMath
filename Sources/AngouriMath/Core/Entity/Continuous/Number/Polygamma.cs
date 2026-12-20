//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Generic;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        partial record Number
        {
            /// <summary>
            /// The polygamma function <c>psi^(n)(z)</c>, the <c>(n + 1)</c>-th derivative of <c>ln Gamma(z)</c>, at the
            /// working precision, for a whole <c>n >= 0</c> and every complex <c>z</c> but its poles <c>0, -1, -2, ...</c>,
            /// where it is <c>NaN</c>. <c>psi^(0)</c> is the digamma function, <c>Gamma'(z)/Gamma(z)</c>.
            /// </summary>
            /// <remarks>
            /// <para>
            /// Left of <c>Re z = 1/2</c> it is reflected (DLMF 5.15.6),
            /// <c>psi^(n)(z) = (-1)^n psi^(n)(1 - z) - pi^(n + 1) Q_n(cot(pi z))</c>, where <c>Q_n</c> is the polynomial
            /// with <c>d^n/dz^n cot(pi z) = pi^n Q_n(cot(pi z))</c>: <c>Q_0(c) = c</c> and
            /// <c>Q_(k + 1)(c) = -(1 + c^2) Q_k'(c)</c>.
            /// </para>
            /// <para>
            /// Right of it, the recurrence <c>psi^(n)(z + 1) = psi^(n)(z) + (-1)^n n!/z^(n + 1)</c> (DLMF 5.15.5) moves
            /// the argument to <c>Re w >= R</c>, with <c>R</c> the working digits and <c>n</c>, where the asymptotic
            /// series (DLMF 5.11.2 and 5.15.8) is summed until a term is below the working precision:
            /// <c>ln w - 1/(2 w) - sum B_(2k)/(2k w^(2k))</c> for the digamma function, and
            /// <c>(-1)^(n + 1) ((n - 1)!/w^n + n!/(2 w^(n + 1)) + sum B_(2k) (2k + n - 1)!/((2k)! w^(2k + n)))</c> for
            /// <c>n >= 1</c>. Its smallest term is about <c>e^(-2 pi R)</c> of the sum, so it converges well before
            /// it diverges.
            /// </para>
            /// <para>
            /// The Bernoulli numbers are exact, from the tangent numbers by Brent and Harvey's recurrence,
            /// <c>B_(2k) = (-1)^(k - 1) 2k T_k/(4^k (4^k - 1))</c>, and cached.
            /// </para>
            /// https://github.com/asc-community/AngouriMath/issues/171
            /// </remarks>
            public static Complex Polygamma(EInteger order, Complex z)
            {
                // Off the real line only: on it a large argument is quick and its value, 1/x and its powers, is
                // within the exponents. https://github.com/asc-community/AngouriMath/issues/2668
                // And left of 1/2 only, where the reflection takes the cotangent of pi z: right of it the asymptotic series
                // is as quick off the line as on it, and the real part read as +oo lost the value, digamma(10^1001 +
                // 10^(-60) i), about 2304.9, being +oo. https://github.com/asc-community/AngouriMath/issues/3016
                // Nor where the imaginary part is past the reach: there the reflection's cot(pi z) is -i sgn(Im z) to every
                // digit there is, whatever the real part, and the value is reached without it. digamma(1/4 - 10^1001 i),
                // about 2304.9 - pi/2 i, was NaN. https://github.com/asc-community/AngouriMath/issues/3016
                if (!z.ImaginaryPart.EDecimal.IsZero && !(z.RealPart.EDecimal.IsFinite && z.RealPart.EDecimal.CompareTo(aHalfForTheReflection) >= 0)
                    && !CotangentIsItsLimit(z.ImaginaryPart.EDecimal))
                    z = WithinTheSpecialFunctionsReach(z);
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var (re, im) = (z.RealPart.EDecimal, z.ImaginaryPart.EDecimal);
                if (re.IsNaN() || im.IsNaN() || order.Sign < 0 || !order.CanFitInInt32())
                    return Real.NaN;
                var n = order.ToInt32Checked();
                if (re.IsInfinity() || im.IsInfinity())
                    // Toward +oo on the real line the digamma function grows as ln x and the others vanish.
                    return im.IsZero && re.IsPositiveInfinity() ? (n == 0 ? Real.PositiveInfinity : Integer.Zero) : Real.NaN;
                var work = Working(context, 10 + n.ToString().Length + context.Precision.ToString().Length);
                // Left of 1/2, the distance from the nearest whole number, for the reflection's cot(pi z); exactly for a
                // rational, whose decimal near a pole can be the pole: polygamma(1, -1 + 10^-99) had 17 digits, and
                // digamma(-3 + 10^-150) was NaN. https://github.com/asc-community/AngouriMath/issues/2874
                EDecimal? fraction = re.CompareTo(aHalfForTheReflection) < 0 && !CotangentIsItsLimit(im) ? AWholeNumberApart(z.RealPart, work).Fraction : null;
                if (im.IsZero && (fraction is { } f ? f.IsZero : re.Sign <= 0 && re.IsInteger()))
                    return Real.NaN;
                var value = Polygamma(n, re, im, work, fraction, OffsetFromAHalf(z.RealPart, work));
                // A part is a residual only against the terms that were added to make it, not against 1:
                // polygamma(1, 10^60) is 10^-60. https://github.com/asc-community/AngouriMath/issues/1944
                // And a part is not rounded onto a rational it is near: on Re z = 1/2 + k it is a rational and an exponentially
                // small part, and the real part of polygamma(1, 3/2 + 30 i), 14396/12967201 + 2.7e-81, was 14396/12967201.
                // https://github.com/asc-community/AngouriMath/issues/3024
                return Complex.CreateAtScalesNotOntoARational(value.Re.RoundToPrecision(context), value.Im.RoundToPrecision(context), value.ReScale, value.ImScale);
            }

            /// <summary>
            /// <c>psi^(n)(q)</c> exactly, for <c>n = 0</c> or an odd order <c>n</c> and a whole or half-whole
            /// <c>q</c> other than a pole, or <see langword="null"/>: a rational times <c>pi^(n + 1)</c>, plus a
            /// rational, or for the digamma function a rational less Euler's constant and, at a half-whole
            /// <c>q</c>, <c>2 ln 2</c>.
            /// </summary>
            /// <remarks>
            /// <c>psi(1) = -gamma</c> and <c>psi(1/2) = -gamma - 2 ln 2</c> (DLMF 5.4.12, 5.4.13), and
            /// <c>psi^(n)(1) = n! zeta(n + 1)</c> and <c>psi^(n)(1/2) = (2^(n + 1) - 1) n! zeta(n + 1)</c> for an odd
            /// <c>n</c> (DLMF 5.15.2, 5.15.3), where <c>zeta(2m) = (-1)^(m + 1) B_(2m) (2 pi)^(2m)/(2 (2m)!)</c> is a
            /// rational times <c>pi^(2m)</c>; the recurrence <c>psi^(n)(z + 1) = psi^(n)(z) + (-1)^n n!/z^(n + 1)</c>
            /// moves the argument to either. An even order from 2 wants <c>zeta</c> at an odd number, which has no
            /// closed form here. https://github.com/asc-community/AngouriMath/issues/171
            /// </remarks>
            internal static Entity? ExactPolygamma(EInteger order, ERational argument)
                => ExactPolygammaParts(order, argument) is var (n, coefficient, rest)
                    ? Exact(withGamma: n == 0, multipleFirst: n != 0, n, coefficient, rest)
                    : null;

            /// <summary>
            /// The harmonic number <c>H_n^(m) = (-1)^m/(m - 1)! (psi^(m - 1)(1) - psi^(m - 1)(n + 1))</c> exactly, where
            /// <see cref="ExactPolygamma"/> has both values: <c>m = 1</c> or an even <c>m</c>, at a half-whole <c>n</c>.
            /// Euler's constant, which both carry for <c>m = 1</c>, is left out rather than cancelled.
            /// </summary>
            internal static Entity? ExactHarmonicNumber(int m, ERational n)
            {
                if (m < 1 || ExactPolygammaParts(m - 1, ERational.One) is not var (order, coefficientAtOne, restAtOne)
                    || ExactPolygammaParts(m - 1, n.Add(ERational.One)) is not var (_, coefficient, rest))
                    return null;
                var scale = ERational.FromEInteger(m % 2 == 0 ? EInteger.One : EInteger.FromInt32(-1))
                    .Divide(ERational.FromEInteger(Factorial(m - 1)));
                return Exact(withGamma: false, multipleFirst: false, order,
                    coefficientAtOne.Subtract(coefficient).Multiply(scale), restAtOne.Subtract(rest).Multiply(scale));
            }

            /// <summary>
            /// <c>psi^(n)(q)</c> but for Euler's constant, as a rational times <c>pi^(n + 1)</c> for an odd
            /// <c>n</c> or times <c>ln 2</c> for <c>n = 0</c>, and a rational.
            /// </summary>
            private static (int Order, ERational Coefficient, ERational Remainder)? ExactPolygammaParts(EInteger order, ERational argument)
            {
                if (order.Sign < 0 || order.Sign > 0 && order.IsEven || order.CompareTo(100) > 0)
                    return null;
                var half = ERational.Create(EInteger.One, EInteger.FromInt32(2));
                var start = argument.Denominator.Equals(EInteger.One) ? ERational.One
                    : argument.Denominator.Equals(EInteger.FromInt32(2)) ? half : null;
                if (start is null || argument.Denominator.Equals(EInteger.One) && argument.Sign <= 0)
                    return null;
                var steps = argument.Subtract(start).ToEInteger();
                if (steps.Abs().CompareTo(1000) > 0)
                    return null;
                var n = order.ToInt32Checked();
                var factorial = Factorial(n);
                // The recurrence, up from the start or down to the argument; (-1)^n n!/z^(n + 1) a step.
                var rest = ERational.Zero;
                var power = n + 1;
                var step = ERational.FromEInteger(n % 2 == 0 ? factorial : factorial.Negate());
                if (steps.Sign > 0)
                    for (var j = EInteger.Zero; j.CompareTo(steps) < 0; j = j.Add(EInteger.One))
                        rest = rest.Add(step.Divide(Pow(start.Add(ERational.FromEInteger(j)), power)));
                else
                    for (var j = EInteger.One; j.CompareTo(steps.Negate()) <= 0; j = j.Add(EInteger.One))
                        rest = rest.Subtract(step.Divide(Pow(start.Subtract(ERational.FromEInteger(j)), power)));
                if (n == 0)
                    // psi(1) = -gamma, and psi(1/2) = -gamma - 2 ln 2.
                    return (n, start.Equals(half) ? ERational.FromInt32(-2) : ERational.Zero, rest);
                var m = (n + 1) / 2;
                // zeta(2m) / pi^(2m) = (-1)^(m + 1) B_(2m) 2^(2m) / (2 (2m)!)
                var zetaOverPiPower = Bernoulli(m).Multiply(ERational.FromEInteger(EInteger.One.ShiftLeft(2 * m)))
                    .Divide(ERational.FromEInteger(Factorial(2 * m).Multiply(2)));
                if (m % 2 == 0)
                    zetaOverPiPower = zetaOverPiPower.Negate();
                var piCoefficient = zetaOverPiPower.Multiply(ERational.FromEInteger(factorial));
                if (start.Equals(half))
                    piCoefficient = piCoefficient.Multiply(ERational.FromEInteger(EInteger.One.ShiftLeft(n + 1).Subtract(EInteger.One)));
                return (n, piCoefficient, rest);

                static ERational Pow(ERational x, int exponent)
                    => ERational.Create(x.Numerator.Pow(exponent), x.Denominator.Pow(exponent));
            }

            // c ln 2 for n = 0 and c pi^(n + 1) otherwise, and r, less Euler's constant where it is asked for, without
            // the terms that are zero and with a negative one subtracted. An odd order leads with the multiple of
            // pi^(n + 1), as it always has; the digamma function and a difference lead with the rational.
            private static Entity Exact(bool withGamma, bool multipleFirst, int n, ERational coefficient, ERational rest)
            {
                Entity? sum = null;
                var unit = n == 0 ? MathS.Ln(Integer.Create(2)) : MathS.Pow(MathS.pi, Integer.Create(n + 1));
                if (multipleFirst)
                {
                    Add(coefficient, unit);
                    Add(rest, null);
                }
                else
                {
                    Add(rest, null);
                    Add(coefficient, unit);
                }
                if (withGamma)
                    sum = sum is null ? -MathS.eulergamma : sum - MathS.eulergamma;
                return (sum ?? Integer.Zero).InnerSimplified;

                void Add(ERational c, Entity? of)
                {
                    if (c.IsZero)
                        return;
                    var term = of is null ? Rational.Create(c.Abs()) : Rational.Create(c.Abs()) * of;
                    sum = sum is null ? (c.Sign < 0 ? -term : term) : c.Sign < 0 ? sum - term : sum + term;
                }
            }

            /// <summary>
            /// <c>psi^(n)(re + i im)</c>, and for each part the sum of the sizes of the terms added to make it, which
            /// is what a cancellation in that part leaves its residual against.
            /// </summary>
            private static (EDecimal Re, EDecimal Im, EDecimal ReScale, EDecimal ImScale) Polygamma(int n, EDecimal re, EDecimal im, EContext work, EDecimal? exactFraction = null, EDecimal? exactOffset = null)
            {
                if (re.CompareTo(aHalfForTheReflection) < 0)
                {
                    // psi^(n)(z) = (-1)^n psi^(n)(1 - z) - pi^(n + 1) Q_n(cot(pi z))
                    var reflected = Polygamma(n, EDecimal.One.Subtract(re, work), im.Negate(), work, exactOffset: exactOffset?.Negate());
                    if (n % 2 == 1)
                        reflected = (reflected.Re.Negate(), reflected.Im.Negate(), reflected.ReScale, reflected.ImScale);
                    var pi = EDecimal.PI(work);
                    if (CotangentIsItsLimit(im))
                    {
                        // cot(pi z) = -i sgn(Im z) + O(e^(-2 pi |Im z|)), and Q_n has the factor 1 + c^2 for n >= 1, which is 0
                        // at c = -i sgn(Im z). What is left out is below the working digits of every part of the value, which
                        // is at least about |z|^(-n) where it is not ln |z|.
                        var limit = n == 0 ? (im.IsNegative ? pi : pi.Negate()) : EDecimal.Zero;
                        return (reflected.Re, reflected.Im.Subtract(limit, work), reflected.ReScale, reflected.ImScale.Add(limit.Abs(), work));
                    }
                    // cot(pi z) has period 1 in z, so re's nearest whole number is dropped exactly before pi multiplies it:
                    // pi 10^60 to the working digits leaves only 50 of them in cot(pi (-10^60 + i/2)). The nearest, and not
                    // the whole part, which near -1 left a fraction near -1, and pi times it near -pi kept only the digits
                    // of the distance above the working precision: polygamma(1, -1 + 10^-99) had 17 of them.
                    // https://github.com/asc-community/AngouriMath/issues/2874
                    var fraction = exactFraction ?? InternalAMExtensions.AWholeNumberApart(re).Fraction;
                    (EDecimal Re, EDecimal Im) fromCot;
                    if (n >= 1 && IsNearAPole(fraction, im))
                        fromCot = CotangentDerivativeNearAPole(n, fraction, im, pi, work);
                    else
                    {
                        var cot = Cot(pi.Multiply(fraction, work), pi.Multiply(im, work), work);
                        var q = CotangentDerivativeAt(n, cot, pi.Multiply(fraction, work), pi.Multiply(im, work), work);
                        var piPower = pi.Pow(n + 1, work);
                        fromCot = (piPower.Multiply(q.Re, work), piPower.Multiply(q.Im, work));
                    }
                    var (fromCotRe, fromCotIm) = fromCot;
                    return (reflected.Re.Subtract(fromCotRe, work), reflected.Im.Subtract(fromCotIm, work),
                        reflected.ReScale.Add(fromCotRe.Abs(), work), reflected.ImScale.Add(fromCotIm.Abs(), work));
                }
                var value = RightOfAHalf(n, re, im, work);
                // Near the line Re z = 1/2 the part that alternates, the real part for an odd n and the imaginary part for an
                // even one, is far below the terms that make it: on the line it is exponentially small, and every power of
                // 1/z the series has for it cancels. Where it has cancelled it is taken from the line instead.
                // https://github.com/asc-community/AngouriMath/issues/3024
                var offset = exactOffset ?? re.Subtract(aHalfForTheReflection);
                if (!im.IsZero && offset.Abs().CompareTo(nearTheLine) <= 0)
                {
                    var (part, partScale) = n % 2 == 1 ? (value.Re, value.ReScale) : (value.Im, value.ImScale);
                    if (part.Abs().CompareTo(partScale.Multiply(cancelledToTheLine, work)) < 0
                        && AlternatingPartNearTheLine(n, offset, im, work) is var (across, acrossScale))
                        value = n % 2 == 1 ? (across, value.Im, acrossScale, value.ImScale) : (value.Re, across, value.ReScale, acrossScale);
                }
                return value;
            }

            /// <summary>
            /// <c>psi^(n)(re + i im)</c> for <c>re &gt;= 1/2</c> by the recurrence and the asymptotic series, with each part's scale.
            /// </summary>
            private static (EDecimal Re, EDecimal Im, EDecimal ReScale, EDecimal ImScale) RightOfAHalf(int n, EDecimal re, EDecimal im, EContext work)
            {
                var radius = work.Precision.ToInt32Checked() + n;
                var shift = Math.Max(0, (int)Math.Ceiling(radius - re.ToDouble()));
                // sum_(k < shift) 1/(z + k)^(n + 1)
                var sum = (Re: EDecimal.Zero, Im: EDecimal.Zero);
                for (var k = 0; k < shift; k++)
                {
                    var term = Reciprocal(Power((re.Add(EDecimal.FromInt32(k), work), im), n + 1, work), work);
                    sum = (sum.Re.Add(term.Re, work), sum.Im.Add(term.Im, work));
                }
                var w = (Re: re.Add(EDecimal.FromInt32(shift), work), Im: im);
                var tail = AsymptoticPolygamma(n, w, work);
                // psi^(n)(z) = psi^(n)(z + shift) - (-1)^n n! sum
                var factorial = EDecimal.FromEInteger(Factorial(n));
                var scaled = (Re: sum.Re.Multiply(factorial, work), Im: sum.Im.Multiply(factorial, work));
                var (reScale, imScale) = (tail.Re.Abs().Add(scaled.Re.Abs(), work), tail.Im.Abs().Add(scaled.Im.Abs(), work));
                return n % 2 == 0
                    ? (tail.Re.Subtract(scaled.Re, work), tail.Im.Subtract(scaled.Im, work), reScale, imScale)
                    : (tail.Re.Add(scaled.Re, work), tail.Im.Add(scaled.Im, work), reScale, imScale);
            }

            [ConstantField] private static readonly EDecimal aHalfForTheReflection = EDecimal.FromString("0.5");

            /// <summary>
            /// Whether <c>|Im z|</c> is past <c>10^1000</c>, where <c>cot(pi z)</c> differs from <c>-i sgn(Im z)</c> by about
            /// <c>e^(-2 pi |Im z|)</c>, below any working precision and any part of the value; the reflection takes the limit
            /// there rather than <c>sinh</c> and <c>cosh</c> of <c>pi Im z</c>, whose work grows with the digits of
            /// <c>Im z</c>. The same bound as <see cref="WithinTheSpecialFunctionsReach"/>, which made such a part an
            /// infinity and the value <c>NaN</c>.
            /// </summary>
            private static bool CotangentIsItsLimit(EDecimal im)
                => im.IsFinite && im.CompareToTotalMagnitude(cotangentsLimit) > 0;
            [ConstantField] private static readonly EDecimal cotangentsLimit = EDecimal.FromString("1E+1000");

            /// <summary>
            /// Whether <c>w = <paramref name="fraction"/> + i <paramref name="im"/></c>, the argument less its nearest whole
            /// number, is within <c>1/32</c> of 0 in each part, where <see cref="CotangentDerivativeNearAPole"/> converges
            /// by three digits a term.
            /// </summary>
            private static bool IsNearAPole(EDecimal fraction, EDecimal im)
                => fraction.Abs().CompareTo(nearAPole) < 0 && im.Abs().CompareTo(nearAPole) < 0;
            [ConstantField] private static readonly EDecimal nearAPole = EDecimal.FromString("0.03125");

            /// <summary>
            /// <c>pi^(n + 1) Q_n(cot(pi w))</c>, which is <c>pi d^n/dw^n cot(pi w)</c>, for <c>n &gt;= 1</c> and a small
            /// <c>w</c>, as its Laurent series: the pole's term <c>(-1)^n n!/w^(n + 1)</c>, from the exact power of
            /// <c>w</c>, and the derivative of <c>pi cot(pi w) - 1/w = -sum_(k &gt;= 1) 2^(2k) |B_(2k)|/(2k)! pi^(2k)
            /// w^(2k - 1)</c> (DLMF 4.19.6).
            /// </summary>
            /// <remarks>
            /// <c>Q_n</c> at <c>cot(pi w)</c>, about <c>1/(pi w)</c>, is a sum of powers of it up to the <c>(n + 1)</c>-th,
            /// which cancel down to the pole's term and leave the rest below it: a part of the value that is small beside
            /// the pole's had only the working digits less <c>(n + 1)</c> times those <c>w</c> is below 1.
            /// <c>polygamma(1, 10^(-99) (1 + i))</c>, about <c>pi^2/6 - 5 10^197 i</c>, had the real part 8.22.
            /// https://github.com/asc-community/AngouriMath/issues/2874
            /// </remarks>
            private static (EDecimal Re, EDecimal Im) CotangentDerivativeNearAPole(int n, EDecimal fraction, EDecimal im, EDecimal pi, EContext work)
            {
                // w^(n + 1) exactly, so that a part of it its terms cancel down, as the real part of (1 + i)^2, is exact as
                // well, and from every digit of w where there are not too many: that part is the one the other parts of
                // w's digits decide. https://github.com/asc-community/AngouriMath/issues/2874
                var exact = Math.Max(work.Precision.ToInt32Checked(), 100_000 / (n + 1));
                var (exactRe, exactIm) = (fraction.RoundToPrecision(EContext.ForPrecision(exact)), im.RoundToPrecision(EContext.ForPrecision(exact)));
                var power = (Re: EDecimal.One, Im: EDecimal.Zero);
                for (var i = 0; i <= n; i++)
                    power = (power.Re.Multiply(exactRe).Subtract(power.Im.Multiply(exactIm)), power.Re.Multiply(exactIm).Add(power.Im.Multiply(exactRe)));
                var w = (Re: fraction.RoundToPrecision(work), Im: im.RoundToPrecision(work));
                var pole = Reciprocal(power, work);
                var factorial = EDecimal.FromEInteger(Factorial(n));
                if (n % 2 == 1)
                    factorial = factorial.Negate();
                var sum = (Re: EDecimal.Zero, Im: EDecimal.Zero);
                // -sum_k 2^(2k) |B_(2k)|/(2k) pi^(2k) w^(2k - 1 - n)/(2k - 1 - n)!, from the first k with 2k - 1 >= n.
                var epsilon = EDecimal.Create(EInteger.One, EInteger.FromInt32(-work.Precision.ToInt32Checked()));
                var wSquared = Multiply(w, w, work);
                var piSquared = pi.Multiply(pi, work);
                var first = (n + 2) / 2;
                var wPower = n % 2 == 1 ? (Re: EDecimal.One, Im: EDecimal.Zero) : w;
                var piPower = pi.Pow(2 * first, work);
                var falling = Factorial(2 * first - 1 - n);
                for (var k = first; ; k++)
                {
                    var bernoulli = Bernoulli(k);
                    var coefficient = EDecimal.FromEInteger(EInteger.One.ShiftLeft(2 * k).Multiply(bernoulli.Numerator.Abs()))
                        .Divide(EDecimal.FromEInteger(bernoulli.Denominator.Multiply(2 * k).Multiply(falling)), work)
                        .Multiply(piPower, work);
                    var term = (Re: wPower.Re.Multiply(coefficient, work), Im: wPower.Im.Multiply(coefficient, work));
                    sum = (sum.Re.Subtract(term.Re, work), sum.Im.Subtract(term.Im, work));
                    // The terms fall by about 1000 each, once past the ones the falling factorial raises. Against this
                    // sum and not the pole's term, which is the larger and has the other part.
                    if (k > n && Magnitude(term).CompareTo(Magnitude(sum).Multiply(epsilon, work)) < 0)
                        break;
                    wPower = Multiply(wPower, wSquared, work);
                    piPower = piPower.Multiply(piSquared, work);
                    falling = falling.Multiply(2 * k - n).Multiply(2 * k + 1 - n);
                }
                return (pole.Re.Multiply(factorial, work).Add(sum.Re, work), pole.Im.Multiply(factorial, work).Add(sum.Im, work));
            }

            /// <summary>
            /// <c>re - 1/2</c> exactly for a rational, to the working digits: its decimal has only those digits the context
            /// leaves below 1/2's, and near the line every one of them is in the part that alternates.
            /// https://github.com/asc-community/AngouriMath/issues/3024
            /// </summary>
            private static EDecimal? OffsetFromAHalf(Real re, EContext work)
                => re is Rational { ERational: var q } ? q.Subtract(ERational.Create(EInteger.One, EInteger.FromInt32(2))).ToEDecimal(work) : null;

            /// <summary>
            /// The part of <c>psi^(n)(1/2 + d + i y)</c> that alternates, the real part for an odd <c>n</c> and the imaginary
            /// part for an even one, and the sum of the sizes of its terms, by Taylor's series about the line:
            /// <c>sum_m d^m/m!</c> times that part of <c>psi^(n + m)(1/2 + i y)</c>. For an even <c>m</c> it is the part that
            /// alternates at the order <c>n + m</c>, in closed form (<see cref="AlternatingPartOnTheLine"/>); for an odd one it
            /// is the other part, which the series has to its digits. Null where the terms do not fall below the working
            /// precision, which they do by a factor of about <c>|d|/|1/2 + i y|</c> each.
            /// </summary>
            /// <remarks>
            /// The series and the recurrence cannot make the part themselves: on the line it is <c>pi^2/(2 cosh^2(pi y))</c>
            /// for <c>n = 1</c>, below every power of <c>1/y</c>, each of which cancels there, and off it by <c>d</c> it is
            /// about <c>d</c> times a power of <c>1/y</c>, which they leave below the terms they add by as many digits as
            /// <c>d</c> has below 1. <c>polygamma(1, 1/2 + 100 i)</c> and <c>polygamma(1, 1/2 + 10^(-60) + 100 i)</c>, about
            /// <c>2.6e-272</c> and <c>1.0e-64</c> in the real part, had the real part 0.
            /// https://github.com/asc-community/AngouriMath/issues/3024
            /// </remarks>
            private static (EDecimal Part, EDecimal Scale)? AlternatingPartNearTheLine(int n, EDecimal d, EDecimal y, EContext work)
            {
                var epsilon = EDecimal.Create(EInteger.One, EInteger.FromInt32(-work.Precision.ToInt32Checked()));
                var (sum, scale, power) = (EDecimal.Zero, EDecimal.Zero, EDecimal.One);
                var previous = EDecimal.Zero;
                for (var m = 0; m <= 4 * work.Precision.ToInt32Checked() + 16; m++)
                {
                    EDecimal atTheLine;
                    if (m % 2 == 0)
                        atTheLine = AlternatingPartOnTheLine(n + m, y, work);
                    else
                    {
                        var other = RightOfAHalf(n + m, aHalfForTheReflection, y, work);
                        atTheLine = n % 2 == 1 ? other.Re : other.Im;
                    }
                    var term = power.Multiply(atTheLine, work);
                    sum = sum.Add(term, work);
                    scale = scale.Add(term.Abs(), work);
                    if (d.IsZero)
                        return (sum, scale);
                    // The terms of even and of odd m are of different sizes; both have to be below the sum.
                    var bound = sum.Abs().Multiply(epsilon, work);
                    if (m >= 1 && term.Abs().CompareTo(bound) <= 0 && previous.Abs().CompareTo(bound) <= 0)
                        return (sum, scale);
                    previous = term;
                    power = power.Multiply(d, work).Divide(m + 1, work);
                }
                return null;
            }
            [ConstantField] private static readonly EDecimal nearTheLine = EDecimal.FromString("0.125");
            [ConstantField] private static readonly EDecimal cancelledToTheLine = EDecimal.FromString("1E-10");

            /// <summary>
            /// The part of <c>psi^(k)(1/2 + i y)</c> that alternates, the real part for an odd <c>k</c> and the imaginary part
            /// for an even one, from the reflection: there <c>1 - z</c> is the conjugate of <c>z</c>, so that it is
            /// <c>-pi^(k + 1) Q_k(cot(pi z))/2</c>, or that over <c>i</c>, with <c>cot(pi z) = -i tanh(pi y)</c>. For
            /// <c>k &gt;= 1</c> it is <c>Q_k(c) = -(1 + c^2) Q_(k - 1)'(c)</c>, taken with <c>1 + c^2 = 1/cosh^2(pi y)</c> made
            /// as itself: as <c>1 - tanh^2</c> it is 0 to the working digits wherever <c>|y|</c> is past a few.
            /// </summary>
            private static EDecimal AlternatingPartOnTheLine(int k, EDecimal y, EContext work)
            {
                var (sechSquared, tanh) = HyperbolicsOnTheLine(k, y, work);
                (EDecimal Re, EDecimal Im) q;
                if (k == 0)
                    q = (EDecimal.Zero, tanh.Negate());
                else
                {
                    var p = Evaluate(CotangentDerivativeOverOnePlusSquare(k), (EDecimal.Zero, tanh.Negate()), work);
                    q = (p.Re.Multiply(sechSquared, work), p.Im.Multiply(sechSquared, work));
                }
                var half = EDecimal.PI(work).Pow(k + 1, work).Divide(2, work);
                return half.Multiply(k % 2 == 1 ? q.Re : q.Im, work).Negate();
            }

            /// <summary>
            /// <c>1/cosh^2(pi y)</c> and <c>tanh(pi y)</c>, from <c>E = e^(-2 pi |y|)</c>: <c>4 E/(1 + E)^2</c> and
            /// <c>sgn(y) (1 - E)/(1 + E)</c>. <c>E</c> is made as a power of ten, <c>2 pi |y|</c> being taken with as many more
            /// digits as <c>y</c> has before its point. Where the part it makes for the order <paramref name="k"/> is below
            /// the least exponent of the context, <c>E</c> is the zero an underflow leaves there, as
            /// <see cref="InternalAMExtensions.PastTheExponents"/> leaves it, without the work of the digits of <c>y</c>.
            /// </summary>
            private static (EDecimal SechSquared, EDecimal Tanh) HyperbolicsOnTheLine(int k, EDecimal y, EContext work)
            {
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var size = y.Abs();
                EDecimal e;
                // The part is about 2 (2 pi)^k E: its decimal logarithm, with room for the polynomial's coefficients.
                var bound = -2 * Math.PI * size.ToDouble() / Math.Log(10) + 3 + (k + 1) * Math.Log10(2 * Math.PI);
                for (var j = 2; j <= k; j++)
                    bound += Math.Log10(j);
                if (context.HasExponentRange && bound < EDecimal.FromEInteger(context.EMin.Subtract(context.Precision).Subtract(2)).ToDouble())
                    e = EDecimal.Create(EInteger.Zero, context.EMin.Subtract(context.Precision).Add(EInteger.One));
                else
                {
                    var digits = size.Exponent.Add(size.UnsignedMantissa.GetDigitCountAsEInteger());
                    var wide = EContext.ForPrecision(work.Precision.Add(digits.Sign > 0 ? digits : EInteger.Zero).Add(10).ToInt32Checked()).WithUnlimitedExponents();
                    var x = EDecimal.PI(wide).Multiply(2).Multiply(size, wide);
                    var lnTen = EDecimal.FromInt32(10).NaturalLogarithm(wide);
                    var tens = x.Divide(lnTen, wide).ToEInteger();
                    e = x.Subtract(EDecimal.FromEInteger(tens).Multiply(lnTen, wide), wide).Negate().Exponential(work).ScaleByPowerOfTen(tens.Negate());
                }
                var onePlus = EDecimal.One.Add(e, work);
                var tanh = EDecimal.One.Subtract(e, work).Divide(onePlus, work);
                return (e.Multiply(4).Divide(onePlus.Multiply(onePlus, work), work), y.IsNegative ? tanh.Negate() : tanh);
            }

            /// <summary>The asymptotic series of <c>psi^(n)(w)</c>, for <c>Re w</c> at least the working digits.</summary>
            private static (EDecimal Re, EDecimal Im) AsymptoticPolygamma(int n, (EDecimal Re, EDecimal Im) w, EContext work)
            {
                var epsilon = EDecimal.Create(EInteger.One, EInteger.FromInt32(-work.Precision.ToInt32Checked()));
                var inverse = Reciprocal(w, work);
                var inverseSquared = Multiply(inverse, inverse, work);
                (EDecimal Re, EDecimal Im) sum;
                // The power of 1/w the first Bernoulli term carries: w^-(2 + n).
                (EDecimal Re, EDecimal Im) power;
                if (n == 0)
                {
                    // ln w - 1/(2 w)
                    var modulus = w.Re.Multiply(w.Re, work).Add(w.Im.Multiply(w.Im, work), work).Sqrt(work);
                    sum = (modulus.Log(work).Subtract(inverse.Re.Divide(2, work), work), w.Im.Arctan2(w.Re, work).Subtract(inverse.Im.Divide(2, work), work));
                    power = inverseSquared;
                }
                else
                {
                    // (n - 1)!/w^n + n!/(2 w^(n + 1))
                    var toTheN = Power(inverse, n, work);
                    var toTheNPlusOne = Multiply(toTheN, inverse, work);
                    var (previous, current) = (EDecimal.FromEInteger(Factorial(n - 1)), EDecimal.FromEInteger(Factorial(n)).Divide(2, work));
                    sum = (toTheN.Re.Multiply(previous, work).Add(toTheNPlusOne.Re.Multiply(current, work), work),
                           toTheN.Im.Multiply(previous, work).Add(toTheNPlusOne.Im.Multiply(current, work), work));
                    power = Multiply(toTheN, inverseSquared, work);
                }
                for (var k = 1; k <= 4 * work.Precision.ToInt32Checked() + 4 * n + 16; k++)
                {
                    // B_(2k)/(2k) for the digamma function, B_(2k) (2k + n - 1)!/(2k)! otherwise.
                    var bernoulli = Bernoulli(k);
                    var coefficient = n == 0
                        ? EDecimal.FromEInteger(bernoulli.Numerator).Divide(EDecimal.FromEInteger(bernoulli.Denominator.Multiply(2 * k)), work)
                        : EDecimal.FromEInteger(bernoulli.Numerator.Multiply(RisingProduct(2 * k + 1, n - 1))).Divide(EDecimal.FromEInteger(bernoulli.Denominator), work);
                    var term = (Re: power.Re.Multiply(coefficient, work), Im: power.Im.Multiply(coefficient, work));
                    sum = n == 0 ? (sum.Re.Subtract(term.Re, work), sum.Im.Subtract(term.Im, work)) : (sum.Re.Add(term.Re, work), sum.Im.Add(term.Im, work));
                    if (Magnitude(term).CompareTo(Magnitude(sum).Multiply(epsilon, work)) < 0)
                        break;
                    power = Multiply(power, inverseSquared, work);
                }
                // (-1)^(n + 1) in front of the series for n >= 1
                return n == 0 || n % 2 == 1 ? sum : (sum.Re.Negate(), sum.Im.Negate());
            }

            /// <summary><c>(from)(from + 1)...(from + count - 1)</c>, and one for a count of zero.</summary>
            private static EInteger RisingProduct(int from, int count)
            {
                var product = EInteger.One;
                for (var i = 0; i < count; i++)
                    product = product.Multiply(from + i);
                return product;
            }

            private static EInteger Factorial(int n)
            {
                var product = EInteger.One;
                for (var i = 2; i <= n; i++)
                    product = product.Multiply(i);
                return product;
            }

            /// <summary><c>B_(2k)</c>, exactly, from the tangent numbers.</summary>
            private static ERational Bernoulli(int k)
            {
                var tangent = Tangent(k);
                var fourToTheK = EInteger.One.ShiftLeft(2 * k);
                var value = ERational.Create(tangent.Multiply(2 * k), fourToTheK.Multiply(fourToTheK.Subtract(EInteger.One)));
                return k % 2 == 1 ? value : value.Negate();
            }

            /// <summary>
            /// The tangent number <c>T_k</c>, the <c>(2k - 1)</c>-th derivative of <c>tan</c> at 0: 1, 2, 16, 272, ...
            /// Brent and Harvey's in-place recurrence for <c>T_1 ... T_m</c>, recomputed at twice the length whenever a
            /// larger one is asked for.
            /// </summary>
            private static EInteger Tangent(int k)
            {
                lock (tangentNumbers)
                {
                    if (k > tangentNumbers.Count)
                    {
                        var m = Math.Max(k, 2 * tangentNumbers.Count);
                        var t = new EInteger[m + 1];
                        t[1] = EInteger.One;
                        for (var i = 2; i <= m; i++)
                            t[i] = t[i - 1].Multiply(i - 1);
                        for (var i = 2; i <= m; i++)
                            for (var j = i; j <= m; j++)
                                t[j] = t[j - 1].Multiply(j - i).Add(t[j].Multiply(j - i + 2));
                        tangentNumbers.Clear();
                        for (var i = 1; i <= m; i++)
                            tangentNumbers.Add(t[i]);
                    }
                    return tangentNumbers[k - 1];
                }
            }
            [ConcurrentField] private static readonly List<EInteger> tangentNumbers = new();

            /// <summary>The coefficients, lowest first, of <c>Q_n</c>, with <c>d^n/dz^n cot(pi z) = pi^n Q_n(cot(pi z))</c>.</summary>
            private static EInteger[] CotangentDerivative(int n)
            {
                var q = new[] { EInteger.Zero, EInteger.One };
                for (var step = 0; step < n; step++)
                {
                    // -(1 + c^2) q'(c)
                    var derivative = new EInteger[q.Length - 1];
                    for (var i = 1; i < q.Length; i++)
                        derivative[i - 1] = q[i].Multiply(i);
                    var next = new EInteger[derivative.Length + 2];
                    for (var i = 0; i < next.Length; i++)
                        next[i] = EInteger.Zero;
                    for (var i = 0; i < derivative.Length; i++)
                    {
                        next[i] = next[i].Subtract(derivative[i]);
                        next[i + 2] = next[i + 2].Subtract(derivative[i]);
                    }
                    q = next;
                }
                return q;
            }

            /// <summary>
            /// The coefficients, lowest first, of <c>P_n = -Q_(n - 1)'</c>, for <c>n &gt;= 1</c>: <c>Q_n(c) = (1 + c^2) P_n(c)</c>.
            /// </summary>
            private static EInteger[] CotangentDerivativeOverOnePlusSquare(int n)
            {
                var previous = CotangentDerivative(n - 1);
                var p = new EInteger[previous.Length - 1];
                for (var i = 1; i < previous.Length; i++)
                    p[i - 1] = previous[i].Multiply(i).Negate();
                return p;
            }

            /// <summary>
            /// <c>Q_n(c)</c> at <c>c = cot(x + i y)</c>. Where <c>1 + c^2</c>, a factor of it for <c>n &gt;= 1</c>, is far below 1,
            /// as wherever <c>|y|</c> is past a few, it is taken as <c>1/sin^2(x + i y)</c>, which it is, times <c>P_n(c)</c>:
            /// the coefficients of <c>Q_n</c> leave it as the difference of numbers near 1, and the part of the reflection it
            /// makes, about <c>e^(-2 pi |y|)</c>, to the working digits of 1. Next to <c>Re z = 1/2</c> that part is the
            /// value's: <c>polygamma(1, 1/2 - 10^(-60) + 100 i)</c> has the real part about <c>-1.0e-64</c>.
            /// https://github.com/asc-community/AngouriMath/issues/3024
            /// </summary>
            private static (EDecimal Re, EDecimal Im) CotangentDerivativeAt(int n, (EDecimal Re, EDecimal Im) cot, EDecimal x, EDecimal y, EContext work)
            {
                if (n >= 1)
                {
                    var onePlusSquare = (Re: EDecimal.One.Add(cot.Re.Multiply(cot.Re, work), work).Subtract(cot.Im.Multiply(cot.Im, work), work),
                                         Im: cot.Re.Multiply(cot.Im, work).Multiply(2));
                    if (Magnitude(onePlusSquare).CompareTo(farBelowOne) < 0)
                    {
                        // 1/sin^2(w) = conj(sin w)^2/|sin w|^4, with sin(x + i y) = sin x cosh y + i cos x sinh y.
                        var (sin, cos) = (x.Sin(work), x.Cos(work));
                        var (sinh, cosh) = SinhAndCosh(y, work);
                        var (a, b) = (sin.Multiply(cosh, work), cos.Multiply(sinh, work).Negate());
                        var modulusSquared = sin.Multiply(sin, work).Add(sinh.Multiply(sinh, work), work);
                        var denominator = modulusSquared.Multiply(modulusSquared, work);
                        var cscSquared = (a.Multiply(a, work).Subtract(b.Multiply(b, work), work).Divide(denominator, work),
                                          a.Multiply(b, work).Multiply(2).Divide(denominator, work));
                        return Multiply(cscSquared, Evaluate(CotangentDerivativeOverOnePlusSquare(n), cot, work), work);
                    }
                }
                return Evaluate(CotangentDerivative(n), cot, work);
            }
            [ConstantField] private static readonly EDecimal farBelowOne = EDecimal.FromString("1E-10");

            private static (EDecimal Re, EDecimal Im) Evaluate(EInteger[] coefficients, (EDecimal Re, EDecimal Im) x, EContext work)
            {
                var value = (Re: EDecimal.Zero, Im: EDecimal.Zero);
                for (var i = coefficients.Length - 1; i >= 0; i--)
                {
                    value = Multiply(value, x, work);
                    value = (value.Re.Add(EDecimal.FromEInteger(coefficients[i]), work), value.Im);
                }
                return value;
            }

            /// <summary>
            /// <c>cot(x + i y) = (sin x cos x - i sinh y cosh y)/(sin^2 x + sinh^2 y)</c>, which is
            /// <c>(sin 2x - i sinh 2y)/(cosh 2y - cos 2x)</c> without the subtraction: near a pole that one is 0 to the
            /// working digits, and <c>polygamma(0, -3 + 10^(-60) i)</c>, about <c>10^60 i</c>, was <c>NaN</c>.
            /// </summary>
            private static (EDecimal Re, EDecimal Im) Cot(EDecimal x, EDecimal y, EContext work)
            {
                var (sin, cos) = (x.Sin(work), x.Cos(work));
                if (y.IsZero)
                    return (cos.Divide(sin, work), EDecimal.Zero);
                var (sinh, cosh) = SinhAndCosh(y, work);
                var denominator = sin.Multiply(sin, work).Add(sinh.Multiply(sinh, work), work);
                return (sin.Multiply(cos, work).Divide(denominator, work), sinh.Multiply(cosh, work).Negate().Divide(denominator, work));
            }

            private static (EDecimal Re, EDecimal Im) Reciprocal((EDecimal Re, EDecimal Im) a, EContext work)
            {
                var squared = a.Re.Multiply(a.Re, work).Add(a.Im.Multiply(a.Im, work), work);
                return (a.Re.Divide(squared, work), a.Im.Negate().Divide(squared, work));
            }

            private static (EDecimal Re, EDecimal Im) Power((EDecimal Re, EDecimal Im) a, int exponent, EContext work)
            {
                var result = (Re: EDecimal.One, Im: EDecimal.Zero);
                for (var square = a; exponent > 0; exponent >>= 1)
                {
                    if ((exponent & 1) == 1)
                        result = Multiply(result, square, work);
                    if (exponent > 1)
                        square = Multiply(square, square, work);
                }
                return result;
            }
        }
    }
}
