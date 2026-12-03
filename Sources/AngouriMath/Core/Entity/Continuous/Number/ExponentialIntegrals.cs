//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Concurrent;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        partial record Number
        {
            /// <summary>
            /// The exponential integral, <c>Ei(z) = gamma + (ln z - ln(1/z))/2 + sum_(k >= 1) z^k/(k k!)</c>,
            /// at the working precision, for every complex <c>z</c>; <c>Ei(0)</c> is <c>-oo</c>.
            /// </summary>
            /// <remarks>
            /// <para>
            /// <c>(ln z - ln(1/z))/2</c> is <c>ln z</c> off the negative real axis and <c>ln |z|</c>
            /// on it, so <c>Ei</c> is real on the whole real line but 0, as SymPy's, mpmath's and
            /// Mathematica's is: on the positive axis it is the principal value of
            /// <c>int_-oo^x e^t/t dt</c>, on the negative axis <c>-E1(-x)</c>, and just above or below
            /// the negative axis it is <c>i pi</c> more or less.
            /// </para>
            /// <para>
            /// With <c>P</c> digits of working precision, up to <c>|z| = (P + 5) ln 10</c> it is summed
            /// as written. The terms peak near <c>k = |z|</c> at about <c>e^|z|/|z|</c>, while
            /// <c>Ei(z)</c> is about <c>e^Re(z)/|z|</c>, so the sum cancels <c>(|z| - Re z)/ln 10</c>
            /// digits, which are carried as guard digits: none on the positive real axis, and twice
            /// <c>|x|/ln 10</c> on the negative one.
            /// </para>
            /// <para>
            /// Beyond that it is <c>e^z/z sum_k k!/z^k</c> (Abramowitz and Stegun 5.1.51), cut at its
            /// smallest term, which is about <c>e^(-|z|)</c> of the sum and so below the precision
            /// there, and off the real axis the logarithm's branch adds <c>i pi sgn(Im z)</c>.
            /// </para>
            /// <para>
            /// The result is rounded to <see cref="MathS.Settings.DecimalPrecisionContext"/>, whose
            /// exponent range bounds what can be represented: <c>Ei(-500)</c>, about <c>1e-220</c>,
            /// can come out as zero there.
            /// </para>
            /// https://github.com/asc-community/AngouriMath/issues/1501
            /// </remarks>
            public static Complex Ei(Complex z)
            {
                z = WithinTheSpecialFunctionsReach(z);
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var (re, im) = (z.RealPart.EDecimal, z.ImaginaryPart.EDecimal);
                if (re.IsNaN() || im.IsNaN())
                    return Real.NaN;
                if (re.IsInfinity() || im.IsInfinity())
                    return im.IsZero && re.IsInfinity() ? (re.IsNegative ? Integer.Zero : Real.PositiveInfinity) : Real.NaN;
                if (re.IsZero && im.IsZero)
                    return Real.NegativeInfinity;
                // Off the real line at an imaginary part from 10^(precision - 16), the cosine and the sine of which have
                // no digits to give, Ei is i pi sgn(Im z) beside e^z/z; where that is below the working digits it is the
                // value, Ei(10^130 i) among them, and otherwise there is none.
                // https://github.com/asc-community/AngouriMath/issues/2668
                if (!im.IsZero && im.CompareToTotalMagnitude(tenToTheEight) >= 0
                    && im.Exponent.Add(im.Precision()).CompareTo(context.Precision.Subtract(16)) > 0)
                {
                    var digitsOfTheRest = re.ToDouble() / Math.Log(10) - ((double)im.Exponent.Add(im.Precision()).ToInt64Checked() - 1);
                    if (digitsOfTheRest < -(context.Precision.ToInt32Checked() + 2))
                        return Complex.Create(EDecimal.Zero, im.IsNegative ? EDecimal.PI(context).Negate() : EDecimal.PI(context));
                }
                // An exact imaginary part is reduced exactly: Ei(10^100 i) was NaN for want of the digits of cos(10^100).
                // https://github.com/asc-community/AngouriMath/issues/2675
                var (exactIm, imIsExact) = PeriodicArgument(z.ImaginaryPart, im, context);
                var ei = Ei(re, exactIm, context, extraDigits: 0, imIsExact);
                // A part is a residual only against what was added to make it, not against 1: Ei(-130) is about
                // -2.7 * 10^(-59). https://github.com/asc-community/AngouriMath/issues/1944
                return Complex.CreateAtScales(ei.Re.RoundToPrecision(context), ei.Im.RoundToPrecision(context), ei.ReScale, ei.ImScale);
            }

            /// <summary>
            /// The logarithmic integral, <c>li(z) = Ei(ln z)</c>, with the principal logarithm, at the
            /// working precision, for every complex <c>z</c>: <c>li(0) = 0</c> and <c>li(1) = -oo</c>.
            /// </summary>
            /// <remarks>
            /// On <c>x > 0</c> it is the principal value of <c>int_0^x dt/ln t</c>, real, and on
            /// <c>0 &lt; x &lt; 1</c>, where <c>ln x</c> is negative, <c>Ei</c> of a negative number.
            /// The logarithm is taken with ten more digits, so that <c>Ei</c> is asked the argument to
            /// the precision it answers in.
            /// https://github.com/asc-community/AngouriMath/issues/1501
            /// </remarks>
            public static Complex Li(Complex z)
            {
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var (re, im) = (z.RealPart.EDecimal, z.ImaginaryPart.EDecimal);
                if (re.IsNaN() || im.IsNaN())
                    return Real.NaN;
                if (re.IsInfinity() || im.IsInfinity())
                    return im.IsZero && re.IsPositiveInfinity() ? Real.PositiveInfinity : Real.NaN;
                if (re.IsZero && im.IsZero)
                    return Integer.Zero;
                if (im.IsZero && re.CompareTo(EDecimal.One) == 0)
                    return Real.NegativeInfinity;
                var work = Working(context, 10);
                var modulus = re.Multiply(re, work).Add(im.Multiply(im, work), work).Sqrt(work);
                var (lnRe, lnIm) = (modulus.Log(work), im.Arctan2(re, work));
                var li = Ei(lnRe, lnIm, context, extraDigits: 10);
                return Complex.CreateAtScales(li.Re.RoundToPrecision(context), li.Im.RoundToPrecision(context), li.ReScale, li.ImScale);
            }

            /// <summary>
            /// <c>Ei(re + i im)</c> in a context of <paramref name="context"/>'s precision and
            /// <paramref name="extraDigits"/> more, before any rounding back, and for each part the scale it is a
            /// residual against at <paramref name="context"/>'s precision.
            /// </summary>
            /// <remarks><paramref name="exactIm"/> says that <paramref name="im"/> is exactly the number asked about.</remarks>
            private static (EDecimal Re, EDecimal Im, EDecimal ReScale, EDecimal ImScale) Ei(EDecimal re, EDecimal im, EContext context, int extraDigits, bool exactIm = false)
            {
                var (valueRe, valueIm, reScale, imScale, turns) = EiApartFromItsConstant(re, im, context, extraDigits, exactIm);
                if (turns == 0)
                    return (valueRe, valueIm, reScale, imScale);
                var work = Working(context, extraDigits + 10);
                var (pi, piScale) = HalfTurns(2 * turns, context, work);
                return (valueRe, valueIm.Add(pi, work), reScale, imScale.Add(piScale, work));
            }

            /// <summary>
            /// <paramref name="halfTurns"/> times <c>pi/2</c> at <paramref name="work"/>'s digits, and the scale it is a
            /// residual against at <paramref name="context"/>'s: a constant cancels nothing, so it is a residual only
            /// against its digits past the context's.
            /// </summary>
            /// <remarks>
            /// Against pi itself, Ci(10^60 + i), whose pi from Ei(z) and Ei(-z) and pi/2 from each branch term cancel
            /// to about -6.5 * 10^(-61) i, had no imaginary part. https://github.com/asc-community/AngouriMath/issues/2677;
            /// the residuals go with the downcasting in v3,
            /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
            /// </remarks>
            private static (EDecimal Value, EDecimal Scale) HalfTurns(int halfTurns, EContext context, EContext work)
            {
                var value = EDecimal.PI(work).Multiply(halfTurns, work).Divide(2, work);
                return (value, value.Abs().ScaleByPowerOfTen(context.Precision.ToInt32Checked() - work.Precision.ToInt32Checked()));
            }

            /// <summary>
            /// <see cref="Ei(EDecimal, EDecimal, EContext, int, bool)"/> less the constant <c>i pi sgn(Im z)</c> its
            /// asymptotic series adds, and how many times <c>i pi</c> that is: 0 where it is summed as its series, which
            /// has no such constant apart.
            /// </summary>
            /// <remarks>
            /// Kept apart so that the four trigonometric integrals add their constants up before adding them to
            /// anything: Ci(10^80 + i) is i pi from Ei(z), -i pi from Ei(-z), and i pi/2 and -i pi/2 from the branch
            /// terms, beside an imaginary part of about -1.2 * 10^(-80), which their sum at the working digits and ten
            /// more read as the residual of their cancellation. https://github.com/asc-community/AngouriMath/issues/2683
            /// </remarks>
            private static (EDecimal Re, EDecimal Im, EDecimal ReScale, EDecimal ImScale, int Turns) EiApartFromItsConstant(EDecimal re, EDecimal im, EContext context, int extraDigits, bool exactIm)
            {
                var precision = context.Precision.ToInt32Checked() + extraDigits;
                var modulus = Math.Sqrt(Math.Pow(re.ToDouble(), 2) + Math.Pow(im.ToDouble(), 2));
                if (modulus > (precision + 5) * Math.Log(10))
                {
                    var (asymptoticRe, asymptoticIm, asymptoticReScale, asymptoticImScale) = EiByTheAsymptoticSeries(re, im, Working(context, extraDigits + 10), exactIm);
                    return (asymptoticRe, asymptoticIm, asymptoticReScale, asymptoticImScale, im.IsZero ? 0 : im.IsNegative ? -1 : 1);
                }
                // The digits the terms cancel off the positive axis, and ten over.
                var cancelled = (int)Math.Ceiling((modulus - re.ToDouble()) / Math.Log(10));
                var work = Working(context, extraDigits + cancelled + 10);
                var (value, scale) = EiByTheSeries(re, im, work);
                // The sum is taken with the digits it cancels and more, so what it leaves is a residual only against
                // its terms less those digits: Ei(-130), about -2.7 * 10^(-59), out of terms near 10^54.
                var beyond = context.Precision.ToInt32Checked() - work.Precision.ToInt32Checked();
                return (value.Re, value.Im, scale.Re.ScaleByPowerOfTen(beyond), scale.Im.ScaleByPowerOfTen(beyond), 0);
            }

            /// <summary>
            /// <c>gamma + (ln z - ln(1/z))/2 + sum_(k >= 1) z^k/(k k!)</c>, summed until a term is below
            /// the working precision of the sum once the terms have begun to fall, and for each part the sum of the
            /// sizes of what was added to make it.
            /// </summary>
            private static ((EDecimal Re, EDecimal Im) Value, (EDecimal Re, EDecimal Im) Scale) EiByTheSeries(EDecimal re, EDecimal im, EContext work)
            {
                var scale = (Re: EDecimal.Zero, Im: EDecimal.Zero);
                var epsilon = EDecimal.Create(EInteger.One, EInteger.FromInt32(-work.Precision.ToInt32Checked()));
                var peak = EDecimal.FromDouble(Math.Sqrt(Math.Pow(re.ToDouble(), 2) + Math.Pow(im.ToDouble(), 2)));
                // z^k/k!, and the sum of those over k.
                var power = (Re: EDecimal.One, Im: EDecimal.Zero);
                var sum = (Re: EDecimal.Zero, Im: EDecimal.Zero);
                for (var k = 1; ; k++)
                {
                    power = Multiply(power, (re, im), work);
                    var divisor = EDecimal.FromInt32(k);
                    power = (power.Re.Divide(divisor, work), power.Im.Divide(divisor, work));
                    var term = (Re: power.Re.Divide(divisor, work), Im: power.Im.Divide(divisor, work));
                    sum = (sum.Re.Add(term.Re, work), sum.Im.Add(term.Im, work));
                    scale = (scale.Re.Add(term.Re.Abs(), work), scale.Im.Add(term.Im.Abs(), work));
                    if (divisor.CompareTo(peak) > 0
                        && Magnitude(term).CompareTo(Magnitude(sum).Add(EDecimal.One, work).Multiply(epsilon, work)) < 0)
                        break;
                }
                // (ln z - ln(1/z))/2: ln |z| on the negative axis, where both logarithms add i pi.
                var modulus = re.Multiply(re, work).Add(im.Multiply(im, work), work).Sqrt(work);
                var logarithm = (Re: modulus.Log(work), Im: im.IsZero && re.IsNegative ? EDecimal.Zero : im.Arctan2(re, work));
                var gamma = EulerGamma(work);
                return ((sum.Re.Add(logarithm.Re, work).Add(gamma, work), sum.Im.Add(logarithm.Im, work)),
                    (scale.Re.Add(logarithm.Re.Abs(), work).Add(gamma, work), scale.Im.Add(logarithm.Im.Abs(), work)));
            }

            /// <summary>
            /// <c>e^z/z sum_k k!/z^k</c>, cut at its smallest term, and for each part the sizes of the products added
            /// to make it: Ei less its constant <c>i pi sgn(Im z)</c>.
            /// </summary>
            private static (EDecimal Re, EDecimal Im, EDecimal ReScale, EDecimal ImScale) EiByTheAsymptoticSeries(EDecimal re, EDecimal im, EContext work, bool exactIm)
            {
                var epsilon = EDecimal.Create(EInteger.One, EInteger.FromInt32(-work.Precision.ToInt32Checked()));
                // 1/z = (re - i im)/|z|^2
                var squaredModulus = re.Multiply(re, work).Add(im.Multiply(im, work), work);
                var reciprocal = (Re: re.Divide(squaredModulus, work), Im: im.Negate().Divide(squaredModulus, work));
                var term = (Re: EDecimal.One, Im: EDecimal.Zero);
                var sum = term;
                var previous = Magnitude(term);
                for (var k = 1; ; k++)
                {
                    var next = Multiply(term, reciprocal, work);
                    next = (next.Re.Multiply(k, work), next.Im.Multiply(k, work));
                    var size = Magnitude(next);
                    // Past the smallest term the series diverges; below the precision it is done.
                    if (size.CompareTo(previous) >= 0 || size.CompareTo(epsilon) < 0)
                        break;
                    sum = (sum.Re.Add(next.Re, work), sum.Im.Add(next.Im, work));
                    (term, previous) = (next, size);
                }
                // e^z/z = e^re (cos im + i sin im) (re - i im)/|z|^2
                var growth = re.Exponential(work);
                var (sin, cos) = exactIm ? InternalAMExtensions.SinAndCosOfAnExactArgument(im, work) : InternalAMExtensions.SinAndCos(im, work);
                var exponential = (growth.Multiply(cos, work), growth.Multiply(sin, work));
                var factor = Multiply(exponential, reciprocal, work);
                var (valueRe, valueIm) = Multiply(factor, sum, work);
                // Each part of e^z/z is a sum of two products, and cos im and sin im are residuals against
                // PeriodicResidualScale, as on the real line; the value's parts add those parts times the sum's.
                // Against |im| itself, Ci(10^50), about -7.9e-51, was 0.
                // https://github.com/asc-community/AngouriMath/issues/2675
                var (absRe, absIm) = (re.Abs(), im.Abs());
                var trigonometric = PeriodicResidualScale(im, exactIm, work).Multiply(absRe.Add(absIm, work), work);
                var factorReScale = growth.Multiply(cos.Abs().Multiply(absRe, work).Add(sin.Abs().Multiply(absIm, work), work).Add(trigonometric, work), work).Divide(squaredModulus, work);
                var factorImScale = growth.Multiply(sin.Abs().Multiply(absRe, work).Add(cos.Abs().Multiply(absIm, work), work).Add(trigonometric, work), work).Divide(squaredModulus, work);
                var reScale = factorReScale.Multiply(sum.Re.Abs(), work).Add(factorImScale.Multiply(sum.Im.Abs(), work), work);
                var imScale = factorReScale.Multiply(sum.Im.Abs(), work).Add(factorImScale.Multiply(sum.Re.Abs(), work), work);
                return (valueRe, valueIm, reScale, imScale);
            }

            /// <summary>
            /// Euler's constant, <c>gamma = lim (1 + 1/2 + ... + 1/n - ln n)</c>, to the precision of
            /// <paramref name="work"/>, by Brent and McMillan's algorithm B1: with
            /// <c>B_k = (n^k/k!)^2</c> and <c>A_k = B_k (H_k - ln n)</c>, <c>gamma</c> is
            /// <c>sum A_k/sum B_k</c> to within <c>pi e^(-4n)</c>, so <c>n</c> is a quarter of the
            /// digits' <c>ln 10</c>. The terms stay positive past <c>k = n</c>, where they are largest,
            /// and ten guard digits cover what the first ones cancel.
            /// </summary>
            internal static EDecimal EulerGamma(EContext work)
            {
                var digits = work.Precision.ToInt32Checked();
                return eulerGamma.GetOrAdd(digits, static digits =>
                {
                    var inner = EContext.ForPrecision(digits + 10 + (int)Math.Ceiling(Math.Log10(digits + 10)))
                        .WithRounding(ERounding.HalfEven).WithUnlimitedExponents();
                    var n = (int)Math.Ceiling(digits * Math.Log(10) / 4) + 1;
                    var nSquared = EDecimal.FromInt32(n).Multiply(EDecimal.FromInt32(n));
                    var a = EDecimal.FromInt32(n).Log(inner).Negate();
                    var b = EDecimal.One;
                    var (u, v) = (a, b);
                    var epsilon = EDecimal.Create(EInteger.One, EInteger.FromInt32(-inner.Precision.ToInt32Checked()));
                    for (var k = 1; ; k++)
                    {
                        var kk = EDecimal.FromInt32(k);
                        b = b.Multiply(nSquared, inner).Divide(kk.Multiply(kk), inner);
                        a = a.Multiply(nSquared, inner).Divide(kk, inner).Add(b, inner).Divide(kk, inner);
                        u = u.Add(a, inner);
                        v = v.Add(b, inner);
                        if (k > n && b.CompareTo(v.Multiply(epsilon, inner)) < 0 && a.Abs().CompareTo(u.Abs().Multiply(epsilon, inner)) < 0)
                            break;
                    }
                    return u.Divide(v, inner).RoundToPrecision(EContext.ForPrecision(digits).WithRounding(ERounding.HalfEven).WithUnlimitedExponents());
                });
            }
            [ConcurrentField] private static readonly ConcurrentDictionary<int, EDecimal> eulerGamma = new();
        }
    }
}
