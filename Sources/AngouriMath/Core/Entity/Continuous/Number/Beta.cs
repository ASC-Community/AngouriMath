//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        partial record Number
        {
            // Past this a product of whole factors, or a factorial, is not built exactly: the value is left to
            // evaluation, which takes the gamma function to the working precision.
            private const int LargestExactBetaArgument = 10000;

            /// <summary>
            /// <c>B(a, b)</c> exactly, at rational arguments where it is rational or a rational times <c>pi</c>:
            /// where either is a whole number, and where both are half-whole; <c>NaN</c> at a pole and <c>0</c> where only
            /// <c>a + b</c> is one; <see langword="null"/> elsewhere.
            /// </summary>
            /// <remarks>
            /// Where an argument is <c>0, -1, -2, ...</c> and <c>a + b</c> is as well, the other is a whole number
            /// <c>n &gt;= 1</c>, and the value is that of the rational function <c>(n - 1)!/(b (b + 1) ... (b + n - 1))</c>,
            /// whose factors do not vanish there: the limit along a whole <c>n</c>, as mpmath's <c>beta</c> takes it.
            /// Where both are, more gamma functions in the numerator have poles than in the denominator, and there is
            /// none. https://github.com/asc-community/AngouriMath/issues/2182
            /// </remarks>
            internal static Entity? ExactBeta(Rational a, Rational b)
            {
                var poleA = a is Integer { EInteger.Sign: <= 0 };
                var poleB = b is Integer { EInteger.Sign: <= 0 };
                var sum = a.ERational.Add(b.ERational);
                var poleSum = sum.IsInteger() && sum.Sign <= 0;
                if (poleA && poleB)
                    return Real.NaN;
                if (poleA || poleB)
                    return poleSum ? OfAWholeArgument(((Integer)(poleA ? b : a)).EInteger, poleA ? a : b) : Real.NaN;
                if (poleSum)
                    return Integer.Zero;
                if (a is Integer { EInteger: var n })
                    return OfAWholeArgument(n, b);
                if (b is Integer { EInteger: var m })
                    return OfAWholeArgument(m, a);
                if (!a.ERational.Denominator.Equals(EInteger.FromInt32(2)) || !b.ERational.Denominator.Equals(EInteger.FromInt32(2))
                    || a.ERational.Abs().CompareTo(ERational.FromInt32(LargestExactBetaArgument)) > 0
                    || b.ERational.Abs().CompareTo(ERational.FromInt32(LargestExactBetaArgument)) > 0)
                    return null;
                // Gamma(a) Gamma(b) is a rational times pi, and Gamma(a + b) = (a + b - 1)! with a + b >= 1 whole.
                var whole = sum.ToEInteger();
                return Rational.Create(GammaOverRootPi(a.ERational.Numerator).Multiply(GammaOverRootPi(b.ERational.Numerator))
                    .Divide(ERational.FromEInteger((whole - 1).Factorial()))) * MathS.pi;
            }

            /// <summary>
            /// <c>B(n, b) = (n - 1)!/(b (b + 1) ... (b + n - 1))</c>, for a whole <c>n &gt;= 1</c> and a <c>b</c> where
            /// no factor vanishes, or <see langword="null"/> for an <c>n</c> too large to take.
            /// </summary>
            private static Entity? OfAWholeArgument(EInteger n, Rational b)
            {
                if (n.CompareTo(EInteger.FromInt32(LargestExactBetaArgument)) > 0)
                    return null;
                var count = n.ToInt32Checked();
                var product = ERational.One;
                for (var k = 0; k < count; k++)
                    product = product.Multiply(b.ERational.Add(ERational.FromInt32(k)));
                return Rational.Create(ERational.FromEInteger((n - 1).Factorial()).Divide(product));
            }

            /// <summary>
            /// <c>Gamma(h/2)/sqrt(pi)</c> for an odd <c>h</c>, as <see cref="Factorialf"/> takes <c>(h/2 - 1)!</c>:
            /// <c>(2k)!/(4^k k!)</c> at <c>h/2 = k + 1/2</c>, and <c>(-4)^k k!/(2k)!</c> at <c>h/2 = 1/2 - k</c>.
            /// </summary>
            private static ERational GammaOverRootPi(EInteger h)
            {
                if (h.Sign > 0)
                {
                    var k = (h - 1) / 2;
                    return ERational.Create((2 * k).Factorial(), EInteger.FromInt32(4).Pow(k) * k.Factorial());
                }
                var j = (1 - h) / 2;
                return ERational.Create(EInteger.FromInt32(-4).Pow(j) * j.Factorial(), (2 * j).Factorial());
            }

            /// <summary>
            /// <c>B(a, b)</c> at the working precision, real or complex, as <see cref="ExactBeta"/> takes its poles;
            /// <see langword="null"/> at an infinite argument. <paramref name="sumNearAPole"/>, where it is given, is <c>a + b</c>
            /// with as many digits as the value wants near a pole of <c>Gamma(a + b)</c>, which the sum of the decimals
            /// <paramref name="a"/> and <paramref name="b"/> does not have.
            /// </summary>
            /// <remarks>
            /// <c>Gamma(a) Gamma(b)/Gamma(a + b)</c>, each gamma at the working precision, so that the value is within a
            /// few units in its last digit: there is no subtraction to lose digits to. A real argument goes to the real
            /// gamma function, which takes a large whole one by Spouge's approximation rather than as an exact factorial
            /// to be rounded. https://github.com/asc-community/AngouriMath/issues/2182
            /// </remarks>
            internal static Complex? Beta(Complex a, Complex b, Complex? sumNearAPole = null)
            {
                var parts = new[] { a.RealPart.EDecimal, a.ImaginaryPart.EDecimal, b.RealPart.EDecimal, b.ImaginaryPart.EDecimal };
                foreach (var part in parts)
                    if (part.IsNaN())
                        return Real.NaN;
                foreach (var part in parts)
                    if (!part.IsFinite)
                        return null;
                var sum = sumNearAPole ?? a + b;
                // Without the downcasting, unless it is what makes the sum whole: it took 1/2 + 3 10^-60 (1 + i) for
                // 1/2 + 3 10^-60 i, and then found a + b too far from that sum to settle the value.
                // https://github.com/asc-community/AngouriMath/issues/2874
                if (sumNearAPole is null && WholeOrNull(sum) is null)
                    using (MathS.Settings.DowncastingEnabled.Set(false))
                        sum = a + b;
                var (wholeA, wholeB, wholeSum) = (WholeOrNull(a), WholeOrNull(b), WholeOrNull(sum));
                var (poleA, poleB) = (wholeA is { EInteger.Sign: <= 0 }, wholeB is { EInteger.Sign: <= 0 });
                if (poleA && poleB)
                    return Real.NaN;
                // With a pole in one argument and in a + b, the other argument is whole too.
                if (poleA || poleB)
                    return wholeSum is { EInteger.Sign: <= 0 } ? ExactBeta(wholeA!, wholeB!)?.Evaled as Complex : Real.NaN;
                if (wholeSum is { EInteger.Sign: <= 0 })
                    return Integer.Zero;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var working = BetaWorkingContext(context);
                Complex value;
                bool unsettled;
                EDecimal reScale, imScale;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(working))
                {
                    var (gammaA, gammaB) = (GammaAt(a, working), GammaAt(b, working));
                    var (numerator, denominator) = (gammaA * gammaB, GammaAt(sum, working));
                    // A quotient more than a million digits past 1 is not divided out to the working places, which takes
                    // longer than it is worth: it is past the range, and below it the value is 0.
                    // beta(-650000 - 4.3e23 i, -86000000 + 230.9 i) is about 3e1387460269, and did not finish.
                    // https://github.com/asc-community/AngouriMath/issues/2874
                    var gap = SizeOf(numerator) is { } top && SizeOf(denominator) is { } bottom ? top.Subtract(bottom) : EInteger.Zero;
                    if (gap.CompareTo(aMillion) > 0)
                        return null;
                    if (gap.CompareTo(aMillion.Negate()) < 0)
                        return Integer.Zero;
                    value = numerator / denominator;
                    (reScale, imScale) = ScalesOfTheParts(gammaA, gammaB, denominator, working);
                    // Each gamma function is asked at its argument less 1, exactly, but a + b is written out to the working
                    // digits. Far from 0 that loses the smaller term: beta(-10^100 - i pi, 1/2) asked
                    // gamma at a + b = a, and was sqrt(pi) where it is about 1.8e-50 i. Rounding an argument z by delta
                    // moves the value by about delta |psi(z)|, at most delta (ln(|z| + 2) + 1) off the poles; where that is
                    // past the caller's digits the value is not known and is not given, unless it is below the exponents.
                    // https://github.com/asc-community/AngouriMath/issues/2874
                    var limit = -(context.Precision.ToInt32Checked() - 10);
                    unsettled = !value.RealPart.EDecimal.RoundToPrecision(context).IsZero || !value.ImaginaryPart.EDecimal.RoundToPrecision(context).IsZero
                        ? Log10OfTheError(Exact(a.RealPart).Subtract(ERational.One), Exact(a.ImaginaryPart), PlusAWholeNumberExactly(a, EInteger.FromInt32(-1))) > limit
                          || Log10OfTheError(Exact(b.RealPart).Subtract(ERational.One), Exact(b.ImaginaryPart), PlusAWholeNumberExactly(b, EInteger.FromInt32(-1))) > limit
                          || sumNearAPole is null && Log10OfTheError(Exact(a.RealPart).Add(Exact(b.RealPart)).Subtract(ERational.One),
                                 Exact(a.ImaginaryPart).Add(Exact(b.ImaginaryPart)), PlusAWholeNumberExactly(sum, EInteger.FromInt32(-1))) > limit
                        : false;
                }
                if (unsettled)
                    return null;
                // The value of a product and a quotient, which is never a residual of cancellation, however small:
                // B(100.5, 100.25) is 1.3e-61, and was 0. https://github.com/asc-community/AngouriMath/issues/1944
                // A part is one only against the products that cancelled to make it, and not against the other part:
                // beta(1 + 10^(-60) i, 1/2), about 2 - 1.2 10^(-60) i, was 2. Nor is the value rounded onto a rational,
                // which it is only at rational arguments the exact beta has answered, or at whole ones too long to take,
                // where it is no small rational: beta(1 + 10^(-60), 1/2), about 2 - 1.4 10^(-60), was 2. To go with the
                // downcasting in v3: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                // https://github.com/asc-community/AngouriMath/issues/3016
                var (re, im) = (value.RealPart.EDecimal.RoundToPrecision(context), value.ImaginaryPart.EDecimal.RoundToPrecision(context));
                return Complex.CreateAtScalesNotOntoARational(re, im, reScale, imScale);

                // For each part of Gamma(a) Gamma(b)/Gamma(a + b), the sum of the sizes of the products that were added
                // to make it, each gamma function's part taken as good as its own size: what a cancellation in that part
                // leaves its residual against. B(x + i y, x - i y) is real, and its imaginary part a residual.
                static (EDecimal Re, EDecimal Im) ScalesOfTheParts(Complex gammaA, Complex gammaB, Complex gammaSum, EContext working)
                {
                    var (p, q) = (gammaA.RealPart.EDecimal.Abs(), gammaA.ImaginaryPart.EDecimal.Abs());
                    var (r, t) = (gammaB.RealPart.EDecimal.Abs(), gammaB.ImaginaryPart.EDecimal.Abs());
                    var (u, v) = (gammaSum.RealPart.EDecimal.Abs(), gammaSum.ImaginaryPart.EDecimal.Abs());
                    var (productRe, productIm) = (p.Multiply(r, working).Add(q.Multiply(t, working), working), p.Multiply(t, working).Add(q.Multiply(r, working), working));
                    var squared = u.Multiply(u, working).Add(v.Multiply(v, working), working);
                    return (productRe.Multiply(u, working).Add(productIm.Multiply(v, working), working).Divide(squared, working),
                            productIm.Multiply(u, working).Add(productRe.Multiply(v, working), working).Divide(squared, working));
                }

                // The decimal exponent past the leading digit of the larger part, or null for zero or a part not finite.
                static EInteger? SizeOf(Complex z)
                {
                    EInteger? size = null;
                    foreach (var part in new[] { z.RealPart.EDecimal, z.ImaginaryPart.EDecimal })
                        if (part.IsFinite && !part.IsZero && part.Exponent.Add(part.UnsignedMantissa.GetDigitCountAsEInteger()) is var of
                            && (size is null || of.CompareTo(size) > 0))
                            size = of;
                        else if (!part.IsFinite)
                            return null;
                    return size;
                }

                static ERational Exact(Real part) => part is Rational { ERational: var q } ? q : ERational.FromEDecimal(part.EDecimal);

                // log10 of delta (ln(|z| + 2) + 1), delta the distance of the argument z as given from its exact value.
                static double Log10OfTheError(ERational re, ERational im, Complex given)
                {
                    // As the gamma function reads it: its decimal, to the working digits in force.
                    var delta = re.Subtract(ERational.FromEDecimal(given.RealPart.EDecimal)).Abs()
                        .Add(im.Subtract(ERational.FromEDecimal(given.ImaginaryPart.EDecimal)).Abs());
                    if (delta.IsZero)
                        return double.NegativeInfinity;
                    var size = re.Abs().Add(im.Abs());
                    var log10OfSize = size.IsZero ? 0 : Math.Max(0, Log10(size));
                    return Log10(delta) + Math.Log10(log10OfSize * Math.Log(10) + 3);
                }

                // Within one of log10 |q|, from its decimal exponent.
                static double Log10(ERational q)
                {
                    var d = q.ToEDecimal(EContext.ForPrecision(20)).Abs();
                    return (double)d.Exponent.Add(d.UnsignedMantissa.GetDigitCountAsEInteger()).ToInt64Checked() - 1;
                }

                // A rational is whole as a rational, and not as its decimal, which near a pole can be the pole:
                // beta(-1 + 10^-150, 1/2) was NaN. https://github.com/asc-community/AngouriMath/issues/2874
                static Integer? WholeOrNull(Complex z)
                    => !z.ImaginaryPart.EDecimal.IsZero ? null
                    : z.RealPart is Rational and not Integer ? null
                    : z.RealPart.EDecimal.IsInteger() ? Integer.Create(z.RealPart.EDecimal.ToEInteger()) : null;
            }

            /// <summary>
            /// <paramref name="context"/> with sixteen more digits and no bound on the exponent, made once per precision
            /// since the library caches its constants per context: the gamma functions of the ratio are far past the
            /// exponents the caller's context allows where their ratio is not, <c>B(10^5, 10^5)</c> being about
            /// <c>10^(-60208)</c> with the gamma functions near <c>10^456568</c> and <c>10^973345</c>, and the ratio of two infinities was <c>NaN</c>.
            /// </summary>
            private static EContext BetaWorkingContext(EContext context)
                => betaWorkingContexts.GetOrAdd(context.Precision.ToInt32Checked() + 16,
                    static digits => EContext.ForPrecision(digits).WithRounding(ERounding.HalfEven).WithUnlimitedExponents());
            [ConcurrentField] private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, EContext> betaWorkingContexts = new();
            [ConstantField] private static readonly EInteger aMillion = EInteger.FromInt32(1_000_000);

            // A rational that is not whole goes to the factorial whole, which takes its distance from a pole exactly:
            // its decimal near one could be the pole, and beta(10^-150, 1/2) was NaN.
            // https://github.com/asc-community/AngouriMath/issues/2874
            // A decimal one is less 1 exactly, as Gamma takes it: beta(10^-150 pi, 1/2) asked the gamma function at -1.
            private static Complex GammaAt(Complex z, EContext context)
                => z is Rational and not Integer ? Gamma(z)
                    : z.ImaginaryPart.EDecimal.IsZero
                    ? Real.Create(z.RealPart.EDecimal.Subtract(EDecimal.One).Factorial(context))
                    : Gamma(z);
        }
    }
}
