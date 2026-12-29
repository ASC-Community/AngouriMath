//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using AngouriMath.Core.Exceptions;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        public abstract partial record Number
        {
            internal static EInteger CtxAdd(EInteger a, EInteger b) => a.Add(b);
            internal static EInteger CtxSubtract(EInteger a, EInteger b) => a.Subtract(b);
            internal static EInteger CtxMultiply(EInteger a, EInteger b) => a.Multiply(b);
            internal static ERational? CtxDivide(EInteger a, EInteger b) =>
                b.IsZero ? null : ERational.Create(a, b);
            internal static EInteger CtxMod(EInteger a, EInteger b) => a.Remainder(b);
            internal static EInteger CtxPow(EInteger a, EInteger b) => a.Pow(b);
            internal static ERational CtxAdd(ERational a, ERational b) => a.Add(b);
            internal static ERational CtxSubtract(ERational a, ERational b) => a.Subtract(b);
            internal static ERational CtxMultiply(ERational a, ERational b) => a.Multiply(b);
            internal static ERational? CtxDivide(ERational a, ERational b) =>
                b.IsZero ? null : a.Divide(b);
            internal static ERational CtxMod(ERational a, ERational b) => a.Remainder(b);
            internal static EDecimal CtxAdd(EDecimal a, EDecimal b)
                => a.Add(b, MathS.Settings.DecimalPrecisionContext);
            internal static EDecimal CtxSubtract(EDecimal a, EDecimal b)
                => a.Subtract(b, MathS.Settings.DecimalPrecisionContext);
            internal static EDecimal CtxMultiply(EDecimal a, EDecimal b)
                => a.Multiply(b, MathS.Settings.DecimalPrecisionContext);
            // To the working precision's number of decimal places, which is the precision's digits for a quotient
            // near one and cheaper than dividing to digits; a quotient that has visibly lost digits that way is
            // divided again to them: to places, 3.5e-68 kept thirty-three digits at a hundred, and a quotient below
            // 1e-100 was zero. https://github.com/asc-community/AngouriMath/issues/1944
            internal static EDecimal CtxDivide(EDecimal a, EDecimal b)
            {
                if (b.IsZero)
                    return EDecimal.NaN;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                // A quotient surely below 0.1 to as many more places as it has zeros after the point, and one more for
                // the estimate, which is the size of each side from its exponent and its mantissa's bits, a third of a
                // digit either way, then rounded to the digits: dividing to places, and to digits only where too few came
                // of it, a quotient near 1e-13 kept 88 digits, and so did sec(1/2 - 30 i), the reciprocal of a cosine
                // near 5e12. https://github.com/asc-community/AngouriMath/issues/2701
                if (!context.Precision.IsZero && Log10OfTheSizeOf(a) is { } ofA && Log10OfTheSizeOf(b) is { } ofB
                    && ofA - ofB < -1.5 && ofA - ofB > -1000)
                    return a.DivideToExponent(b, -context.Precision.Add(EInteger.FromInt32(1 + (int)System.Math.Ceiling(ofB - ofA))))
                        .RoundToPrecision(context);
                var quotient = a.DivideToExponent(b, -context.Precision);
                // Fewer bits than a mantissa of all but one of the digits has, log2(10) = 3.32 a digit; an unlimited
                // context keeps the division to places.
                if (!context.Precision.IsZero && quotient.IsFinite && !a.IsZero
                    && quotient.UnsignedMantissa.GetUnsignedBitLengthAsInt64() < (long)((context.Precision.ToInt64Checked() - 1) * log2OfTen))
                    return a.Divide(b, context);
                return quotient;
            }
            private const double log2OfTen = 3.3219280948873623;
            internal static double? Log10OfTheSizeOf(EDecimal value)
                => value.IsFinite && !value.IsZero && value.Exponent.CanFitInInt32()
                    ? value.Exponent.ToInt32Unchecked() + value.UnsignedMantissa.GetUnsignedBitLengthAsInt64() * 0.30102999566398120
                    : null;
            internal static EDecimal CtxMod(EDecimal a, EDecimal b)
                => a.Remainder(b, MathS.Settings.DecimalPrecisionContext);
            internal static EDecimal CtxPow(EDecimal a, EDecimal b)
                => a.Pow(b, MathS.Settings.DecimalPrecisionContext);
            internal static T Min<T>(T a, T b) where T : Real => a < b ? a : b;

            /// <summary>
            /// The scale of what cancels in <c>a + b</c>: a term where their signs differ, and zero where they cannot
            /// cancel, so that a sum of like signs is never a residual.
            /// https://github.com/asc-community/AngouriMath/issues/1944
            /// </summary>
            internal static EDecimal CancelledScale(EDecimal a, EDecimal b)
                // Either term: where they nearly cancel they are alike, and where they do not the sum is near the
                // larger and no residual of either. Comparing them rescaled a mantissa, 500 bytes at a hundred digits.
                => a.Sign * b.Sign < 0 ? a : EDecimal.Zero;

            /// <summary>The scale of what cancels in <c>a - b</c>, as <see cref="CancelledScale"/>.</summary>
            internal static EDecimal CancelledScaleOfADifference(EDecimal a, EDecimal b)
                => a.Sign * b.Sign > 0 ? a : EDecimal.Zero;
            internal static T Max<T>(T a, T b) where T : Real => a > b ? a : b;

            /// <summary>
            /// This function serves not only convenience but also protects from unexpected cases, for example,
            /// if a new type added
            /// </summary>
            protected static T SuperSwitch<T>(
                Number num1, Number num2,
                Func<Integer, Integer, T> ifInt,
                Func<Rational, Rational, T> ifRat,
                Func<Real, Real, T> ifReal,
                Func<Complex, Complex, T> ifCom
            ) => (num1, num2) switch
            {
                (Integer n1, Integer n2) => ifInt(n1, n2),
                (Rational r1, Rational r2) => ifRat(r1, r2),
                (Real r1, Real r2) => ifReal(r1, r2),
                (Complex c1, Complex c2) => ifCom(c1, c2),
                _ => throw new AngouriBugException($"({num1.GetType()}, {num2.GetType()}) is not supported.")
            };

            /// <summary>
            /// This function serves not only convenience but also protects from unexpected cases, for example,
            /// if a new type added
            /// </summary>
            protected static T SuperSwitch<T>(
                T num1, T num2,
                Func<Integer, Integer, Integer> ifInt,
                Func<Rational, Rational, Rational> ifRat,
                Func<Real, Real, Real> ifReal,
                Func<Complex, Complex, Complex> ifCom
            ) where T : Number
                => (T)(Number)((num1, num2) switch
                {
                    (Integer n1, Integer n2) => ifInt(n1, n2),
                    (Rational r1, Rational r2) => ifRat(r1, r2),
                    (Real r1, Real r2) => ifReal(r1, r2),
                    (Complex c1, Complex c2) => ifCom(c1, c2),
                    _ => throw new AngouriBugException($"({num1.GetType()}, {num2.GetType()}) is not supported.")
                });

            internal static T OpSum<T>(T a, T b) where T : Number =>
                SuperSwitch<T>(a, b,
                    (a, b) => Integer.Create(CtxAdd(a.EInteger, b.EInteger)),
                    (a, b) => Rational.Create(CtxAdd(a.ERational, b.ERational)),
                    (a, b) => Real.CreateAtScale(CtxAdd(a.EDecimal, b.EDecimal), CancelledScale(a.EDecimal, b.EDecimal)),
                    (a, b) => ExactParts(a, b) is { } p
                        ? Complex.FromExactParts(p.Ar.Add(p.Br), p.Ai.Add(p.Bi))
                        : Complex.CreateAtScales(CtxAdd(a.RealPart.EDecimal, b.RealPart.EDecimal),
                                             CtxAdd(a.ImaginaryPart.EDecimal, b.ImaginaryPart.EDecimal),
                                             CancelledScale(a.RealPart.EDecimal, b.RealPart.EDecimal),
                                             CancelledScale(a.ImaginaryPart.EDecimal, b.ImaginaryPart.EDecimal))
                    );

            internal static T OpSub<T>(T a, T b) where T : Number =>
                SuperSwitch<T>(a, b,
                    (a, b) => Integer.Create(CtxSubtract(a.EInteger, b.EInteger)),
                    (a, b) => Rational.Create(CtxSubtract(a.ERational, b.ERational)),
                    (a, b) => Real.CreateAtScale(CtxSubtract(a.EDecimal, b.EDecimal), CancelledScaleOfADifference(a.EDecimal, b.EDecimal)),
                    (a, b) => ExactParts(a, b) is { } p
                        ? Complex.FromExactParts(p.Ar.Subtract(p.Br), p.Ai.Subtract(p.Bi))
                        : Complex.CreateAtScales(CtxSubtract(a.RealPart.EDecimal, b.RealPart.EDecimal),
                                             CtxSubtract(a.ImaginaryPart.EDecimal, b.ImaginaryPart.EDecimal),
                                             CancelledScaleOfADifference(a.RealPart.EDecimal, b.RealPart.EDecimal),
                                             CancelledScaleOfADifference(a.ImaginaryPart.EDecimal, b.ImaginaryPart.EDecimal))
                    );

            internal static T OpMul<T>(T a, T b) where T : Number =>
                SuperSwitch<T>(a, b,
                    (a, b) => Integer.Create(CtxMultiply(a.EInteger, b.EInteger)),
                    (a, b) => Rational.Create(CtxMultiply(a.ERational, b.ERational)),
                    (a, b) => Real.CreateAtScale(CtxMultiply(a.EDecimal, b.EDecimal), EDecimal.Zero),
                    (a, b) =>
                    {
                    if (ExactParts(a, b) is { } p)
                        return Complex.FromExactParts(p.Ar.Multiply(p.Br).Subtract(p.Ai.Multiply(p.Bi)), p.Ar.Multiply(p.Bi).Add(p.Ai.Multiply(p.Br)));
                    // A whole zero against a whole infinity is 0 * oo, which is NaN for a real
                    // and is NaN here: the reading below, that a zero *part* times an infinite
                    // part is zero, is for one part against another and read 0 * (i * oo) as
                    // 0, whereupon (2 + i * x) * abs(2 + i * x)^(-1) at +oo answered 0.
                    // https://github.com/asc-community/AngouriMath/issues/1186
                    if (IsZero(a) && !b.IsFinite || IsZero(b) && !a.IsFinite)
                        return Real.NaN;
                    // Define both (oo * i) and (i * oo) to be (oo i) which is (0 + oo i) instead of (NaN + oo i)
                    static EDecimal ModifiedMultiply(EDecimal a, EDecimal b) =>
                            a.IsInfinity() && b.IsZero || b.IsInfinity() && a.IsZero ? EDecimal.Zero : CtxMultiply(a, b);
                        var (ac, bd) = (ModifiedMultiply(a.RealPart.EDecimal, b.RealPart.EDecimal), ModifiedMultiply(a.ImaginaryPart.EDecimal, b.ImaginaryPart.EDecimal));
                        var (ad, bc) = (ModifiedMultiply(a.RealPart.EDecimal, b.ImaginaryPart.EDecimal), ModifiedMultiply(a.ImaginaryPart.EDecimal, b.RealPart.EDecimal));
                        var (real, imaginary) = (CtxSubtract(ac, bd), CtxAdd(ad, bc));
                        if (!(real.IsFinite && imaginary.IsFinite) && a.IsFinite && b.IsFinite)
                            return ProductPastTheRange(a, b);
                        return Complex.CreateAtScales(real, imaginary, CancelledScaleOfADifference(ac, bd), CancelledScale(ad, bc));
                    }
                    );

            /// <summary>
            /// The four parts of <paramref name="a"/> and <paramref name="b"/> where every one is a rational, and null
            /// otherwise. Two numbers whose parts are exact have an exact sum, difference, product and quotient, and
            /// they are made from the parts as a real one is: through the decimals, a part past ten to the half of the
            /// working digits was no longer rounded back onto the rational it is, so that <c>(10^50 + 1/3 + i) - 10^50</c>
            /// was <c>0.333...3 + i</c>, <c>(10^60 + i) (10^60 - i)</c> was <c>10^120</c> where it is <c>10^120 + 1</c>, and
            /// <c>10^84 i</c> was a decimal, whose exponential has no value past the digits of its argument.
            /// https://github.com/asc-community/AngouriMath/issues/2685
            /// </summary>
            private static (ERational Ar, ERational Ai, ERational Br, ERational Bi)? ExactParts(Complex a, Complex b)
                => a.RealPart is Rational { ERational: var ar } && a.ImaginaryPart is Rational { ERational: var ai }
                    && b.RealPart is Rational { ERational: var br } && b.ImaginaryPart is Rational { ERational: var bi }
                    ? (ar, ai, br, bi) : null;

            /// <summary>
            /// Whether both parts are finite, read from the parts: <see cref="Entity.IsFinite"/> is a cache made on
            /// an entity's first read of it, and asked of every power built, and of every exact value an evaluation
            /// takes, it was half a megabyte on each solve of the kernel benchmark's SolveHard. A rational part is
            /// finite and is not written out to a decimal to say so.
            /// </summary>
            internal static bool PartsAreFinite(Complex number) => PartIsFinite(number.RealPart) && PartIsFinite(number.ImaginaryPart);

            private static bool PartIsFinite(Real part) => part is Rational || part.EDecimal.IsFinite;

            /// <summary>
            /// The product of two finite numbers a part of which leaves the context's exponent range. Within it,
            /// <c>(1e600 + 1e600 i)^2</c> had <c>1e1200 - 1e1200</c> for its real part, which is <c>oo - oo</c> there,
            /// and the product was NaN; the parts are formed past the range and rounded into it, so that it is
            /// <c>2e1200 i</c> rounded, <c>oo i</c>, as a real product past the range is <c>+oo</c>.
            /// </summary>
            private static Complex ProductPastTheRange(Complex a, Complex b)
            {
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var unbounded = InternalAMExtensions.WithUnboundedExponents(context);
                var (ar, ai, br, bi) = (a.RealPart.EDecimal, a.ImaginaryPart.EDecimal, b.RealPart.EDecimal, b.ImaginaryPart.EDecimal);
                var (ac, bd) = (ar.Multiply(br, unbounded), ai.Multiply(bi, unbounded));
                var (ad, bc) = (ar.Multiply(bi, unbounded), ai.Multiply(br, unbounded));
                return Complex.CreateAtScales(ac.Subtract(bd, unbounded).RoundToPrecision(context), ad.Add(bc, unbounded).RoundToPrecision(context),
                    CancelledScaleOfADifference(ac, bd), CancelledScale(ad, bc));
            }

            internal static Complex OpDiv<T>(T a, T b) where T : Number =>
                SuperSwitch<Complex>(a, b,
                    (a, b) => CtxDivide(a.ERational, b.ERational) is { } n ? Rational.Create(n) : Real.NaN,
                    (a, b) => CtxDivide(a.ERational, b.ERational) is { } n ? Rational.Create(n) : Real.NaN,
                    (a, b) => Real.CreateAtScale(CtxDivide(a.EDecimal, b.EDecimal), EDecimal.Zero),
                    (a, b) =>
                    {
                        if (ExactParts(a, b) is { } p)
                        {
                            var squaredModulus = p.Br.Multiply(p.Br).Add(p.Bi.Multiply(p.Bi));
                            if (squaredModulus.IsZero)
                                return Real.NaN;
                            return Complex.FromExactParts(p.Ar.Multiply(p.Br).Add(p.Ai.Multiply(p.Bi)).Divide(squaredModulus),
                                p.Ai.Multiply(p.Br).Subtract(p.Ar.Multiply(p.Bi)).Divide(squaredModulus));
                        }
                        /*
                        * (a + ib) / (c + id) = (a + ib) * (1 / (c + id))
                        * 1 / (c + id) = (c2 + d2) / (c + id) / (c2 + d2) = (c - id) / (c2 + d2)
                        * => ans = (a + ib) * (c - id) / (c2 + d2)
                        */
                        var conj = b.Conjugate;
                        // The modulus under the downcasting setting in force, which Abs() now keeps.
                        // With it off, the modulus as it is: 75 + 316.22776601683796i, whose modulus
                        // is 325 + 2.6e-17, was divided as if by one of 325. A relative 8e-20 is
                        // nothing to one quotient, and it put a factorial 24 orders of magnitude out,
                        // whose series of such quotients cancels its terms almost entirely. With it on,
                        // the rounding is the setting's own, and it keeps the quotients of a divisor
                        // like 1 + i sqrt(3) exact.
                        // https://github.com/asc-community/AngouriMath/issues/1614
                        // https://github.com/asc-community/AngouriMath/issues/1615
                        var bAbs = b.Abs().EDecimal;
                        // The squared modulus of a divisor of 3 * 10^125 is 10^251 and its
                        // reciprocal is under the context's exponent floor, so the quotient
                        // came out zero where it was 6 * 10^-7 -- a right antiderivative's
                        // derivative read as wrong at one point. Far from one, Smith's method,
                        // which never forms the square; near one, the route as it was, whose
                        // digits are pinned to the last place by the tests.
                        // https://github.com/asc-community/AngouriMath/issues/1372
                        if (bAbs.IsFinite && !bAbs.IsZero && bAbs.Exponent.Add(bAbs.Precision()).Abs().CompareTo(EInteger.FromInt32(40)) > 0)
                            return DivideBySmith(a, b);
                        var abs2 = CtxMultiply(bAbs, bAbs);
                        var Re = CtxDivide(conj.RealPart.EDecimal, abs2);
                        var Im = CtxDivide(conj.ImaginaryPart.EDecimal, abs2);
                        var c = Complex.CreateAtScales(Re, Im, EDecimal.Zero, EDecimal.Zero);
                        return a * c;
                    }
                    );

            /// <summary>
            /// <c>(a + ib)/(c + id)</c> by Smith's method: the smaller of <c>c</c> and <c>d</c>
            /// over the larger, and a denominator of the larger's size, so that nothing squared
            /// is formed and a divisor of any size within the context's range divides.
            /// </summary>
            private static Complex DivideBySmith(Complex a, Complex b)
            {
                var (ar, ai) = (a.RealPart.EDecimal, a.ImaginaryPart.EDecimal);
                var (c, d) = (b.RealPart.EDecimal, b.ImaginaryPart.EDecimal);
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                // A part is a residual only of the sum in its numerator, at that sum's scale over the
                // denominator's; the denominator is a sum of like signs, and a quotient cancels nothing.
                EDecimal Over(EDecimal scale, EDecimal denominator) => scale.IsZero ? scale : scale.Abs().Divide(denominator.Abs(), context);
                if (d.IsZero)
                    return Complex.CreateAtScales(CtxDivide(ar, c), CtxDivide(ai, c), EDecimal.Zero, EDecimal.Zero);
                if (c.IsZero)
                    return Complex.CreateAtScales(CtxDivide(ai, d), CtxDivide(ar.Negate(), d), EDecimal.Zero, EDecimal.Zero);
                if (c.Abs().CompareTo(d.Abs()) >= 0)
                {
                    var ratio = CtxDivide(d, c);
                    var denominator = CtxAdd(c, CtxMultiply(d, ratio));
                    var (aiRatio, arRatio) = (CtxMultiply(ai, ratio), CtxMultiply(ar, ratio));
                    return Complex.CreateAtScales(
                        CtxDivide(CtxAdd(ar, aiRatio), denominator),
                        CtxDivide(CtxSubtract(ai, arRatio), denominator),
                        Over(CancelledScale(ar, aiRatio), denominator),
                        Over(CancelledScaleOfADifference(ai, arRatio), denominator));
                }
                else
                {
                    var ratio = CtxDivide(c, d);
                    var denominator = CtxAdd(CtxMultiply(c, ratio), d);
                    var (arRatio, aiRatio) = (CtxMultiply(ar, ratio), CtxMultiply(ai, ratio));
                    return Complex.CreateAtScales(
                        CtxDivide(CtxAdd(arRatio, ai), denominator),
                        CtxDivide(CtxSubtract(aiRatio, ar), denominator),
                        Over(CancelledScale(arRatio, ai), denominator),
                        Over(CancelledScaleOfADifference(aiRatio, ar), denominator));
                }
            }

            /// <summary>
            /// Checks whether a number is zero
            /// </summary>
            /// <param name="num"></param>
            /// <returns></returns>
            public static bool IsZero(Real num)
            {
                if (!num.IsFinite)
                    return false;
                return IsZero(num.EDecimal);
            }

            /// <summary>
            /// Checks whether a number is zero
            /// </summary>
            /// <param name="num"></param>
            /// <returns></returns>
            public static bool IsZero(EDecimal num)
            {
                return num.Abs().LessThan(MathS.Settings.PrecisionErrorZeroRange);
            }

            /// <summary>
            /// Checks whether a number is zero
            /// </summary>
            /// <param name="num"></param>
            /// <returns></returns>
            public static bool IsZero(Complex num) => IsZero(num.RealPart) && IsZero(num.ImaginaryPart);

            /// <summary>
            /// Whether <paramref name="residual"/>, what is left when a rational guessed under a widened
            /// zero range is put back, says the guess is right: exactly zero where it is an exact ratio,
            /// and otherwise under <see cref="MathS.Settings.DowncastingTolerance"/>, the tolerance
            /// evaluation itself rounds to zero with, which is 1e-50 at a hundred digits.
            /// <see cref="IsZero(Complex)"/> asks <see cref="MathS.Settings.PrecisionErrorZeroRange"/>,
            /// 1e-16, which took <c>sqrt(9 + 4/10^24)</c> for 3. The guessing goes with downcasting in v3.
            /// <a href="https://github.com/asc-community/AngouriMath/issues/2482">#2482</a>,
            /// <a href="https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225">#1019</a>
            /// </summary>
            internal static bool IsZeroAtTheWorkingPrecision(Complex residual)
                => residual is Rational ratio ? ratio.ERational.IsZero
                   : IsUnderTheDowncastingTolerance(residual.RealPart) && IsUnderTheDowncastingTolerance(residual.ImaginaryPart);

            private static bool IsUnderTheDowncastingTolerance(Real part)
                => part.IsFinite && part.EDecimal.Abs().LessThan(MathS.Settings.DowncastingTolerance);

            internal static bool AreEqual<T>(T a, T b) where T : Number =>
                SuperSwitch<bool>(a, b,
                    (a, b) => a.EInteger.Equals(b.EInteger),
                    (a, b) => a.ERational.Equals(b.ERational),
                    (a, b) => a.IsFinite && b.IsFinite
                                && CtxSubtract(a.EDecimal, b.EDecimal).Abs().LessThan(MathS.Settings.PrecisionErrorCommon)
                                || !a.IsFinite && !b.IsFinite && a.EDecimal.Equals(b.EDecimal),
                    (a, b) => AreEqual<Real>(a.RealPart, b.RealPart) && AreEqual<Real>(a.ImaginaryPart, b.ImaginaryPart)
                    );

            // These compute rather than build: unlike the operators on Entity, which assemble a
            // Sumf or a Mulf to be evaluated later, these are arithmetic on numbers and hand back
            // the number that results.

            /// <summary>Their sum, computed.</summary>
            public static Number operator +(Number a, Number b) => OpSum(a, b);

            /// <summary>Their difference, computed.</summary>
            public static Number operator -(Number a, Number b) => OpSub(a, b);

            /// <summary>Their product, computed.</summary>
            public static Number operator *(Number a, Number b) => OpMul(a, b);

            /// <summary>Their quotient, computed.</summary>
            public static Number operator /(Number a, Number b) => OpDiv(a, b);

            /// <summary>The operand itself; unary plus changes nothing.</summary>
            public static Number operator +(Number a) => a;

            /// <summary>Its negation, computed.</summary>
            public static Number operator -(Number a) => OpMul(-1, a);

            /// <summary>
            /// Gets all n-th roots of a number,
            /// that is, all numbers whose n-th power equals 1
            /// </summary>
            public static IEnumerable<Entity> GetAllRootsOf1(EInteger rootPower)
            {
                for (int i = 0; i < rootPower; i++)
                {
                    var angle = Rational.Create(i * 2, rootPower) * MathS.pi;
                    yield return (MathS.Cos(angle) + MathS.i * MathS.Sin(angle)).InnerSimplified;
                }
            }

            /// <summary>
            /// Finds all complex roots of a number
            /// e. g. sqrt(1) = { -1, 1 }
            /// root(1, 4) = { -i, i, -1, 1 }
            /// </summary>
            public static HashSet<Complex> GetAllRoots(Complex value, EInteger rootPower)
            {
                // Avoid infinite recursion from Abs to GetAllRoots again
                using var _ = MathS.Settings.FloatToRationalIterCount.Set(0);
                var res = new HashSet<Complex>();
                EDecimal phi = (Ln(value / value.Abs()) / MathS.i).RealPart.EDecimal;
                if (phi.IsNaN()) // (value / value.Abs()) is NaN when value is zero
                    phi = EDecimal.Zero;

                // The modulus as it is, not as Abs rounds it onto a rational it is not, and the exact one where it is that
                // rational: the modulus of 2 + 10^(-30) i was 2. https://github.com/asc-community/AngouriMath/issues/3041
                var abs = value.Abs();
                var modulus = value.ModulusAtTheWorkingDigits();
                EDecimal newMod = Pow(abs.EDecimal.CompareTo(modulus) == 0 ? abs : Real.CreateWithoutDowncasting(modulus),
                    CtxDivide(EDecimal.One, rootPower)).RealPart.EDecimal;

                var i = Complex.ImaginaryOne;
                for (int n = 0; n < rootPower; n++)
                {
                    EDecimal newPow = CtxAdd(CtxDivide(phi, rootPower),
                        CtxDivide(CtxMultiply(CtxMultiply(2, MathS.DecimalConst.pi), n), rootPower));
                    var root = newMod * Exp(i * newPow);
                    res.Add(root);
                }
                return res;
            }

            /// <summary>
            /// Whether <see cref="FindGoodRoot"/> can return anything at all for this base and
            /// root power, asked before it runs so that its cost is only paid where its answer
            /// can be used.
            /// </summary>
            /// <remarks>
            /// <para>
            /// It answers with a <see cref="Real"/>, and a negative real has no real root of even
            /// order — for real <c>x</c> and even <c>q</c>, <c>x ^ q</c> is never negative — so
            /// every even root of it lies off the real line and the search is a certain miss.
            /// </para>
            /// <para>
            /// It is not a cheap miss. The search computes all <c>q</c> roots to the full decimal
            /// precision and attempts a rational conversion of each part of each, which is 7.5 ms
            /// of the 12.6 ms that evaluating <c>sqrt(-pi)</c> used to cost. What makes that reach
            /// a caller is that <c>Simplify</c> asks for the value of the same expression dozens of
            /// times over — each rewrite hands it a freshly built node, whose cached value is not
            /// the previous node's — so <c>Simplify("sqrt(-pi)")</c> spent 556 ms returning its
            /// argument unchanged, and spends 232 ms now.
            /// <a href="https://github.com/asc-community/AngouriMath/issues/975">#975</a>
            /// </para>
            /// <para>
            /// A non-real base is left to the search rather than excluded here. A complex number
            /// has no real root either, but a real one whose imaginary part is a rounding artefact
            /// arrives as <see cref="Complex"/>, and this is a performance guard rather than the
            /// place to decide what such a number is.
            /// </para>
            /// </remarks>
            private static bool CanHaveARealRoot(Complex @base, EInteger rootPower) =>
                @base is not Real { IsNegative: true } || !rootPower.IsEven;

            internal static Real? FindGoodRoot(Complex @base, Integer power)
            {
                // A base whose imaginary part is an exact rational other than 0 is no real number, and no real root has
                // it for a power; the search below takes a root for real once its imaginary part is under the
                // downcasting's tolerance, and sqrt(10^50 + i) was 10^25. https://github.com/asc-community/AngouriMath/issues/2675
                if (@base.ImaginaryPart is Rational { ERational.IsZero: false })
                    return null;
                // Nor is one whose imaginary part is a decimal other than 0, which a number's parts keep only where it is
                // no residual of what made it: the search reads a phase of 10^(-60) as 0, and sqrt(1 + 10^(-60) i) was
                // 1 where it is 1 + 5 * 10^(-61) i. https://github.com/asc-community/AngouriMath/issues/2677, and the
                // search goes with the downcasting in v3: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                if (@base.ImaginaryPart.EDecimal is { IsZero: false, IsFinite: true })
                    return null;
                // Searched at the size of one, by an exact power of ten: the candidates are rounded with
                // the zero range at 1e-6, so a root below it was the integer 0, and 0 ^ q was within 1e-6
                // of the base, so sqrt(1/10^20) was 0. Scaled, it is sqrt(1) / 10^10.
                // https://github.com/asc-community/AngouriMath/issues/2065
                var size = EDecimal.Max(@base.RealPart.EDecimal.Abs(), @base.ImaginaryPart.EDecimal.Abs());
                if (!size.IsZero && size.IsFinite)
                {
                    var shift = size.Exponent.Add(size.Precision()).Subtract(1).Divide(power.EInteger);
                    if (!shift.IsZero)
                    {
                        Real factor = Integer.Create(EInteger.FromInt32(10).Pow(shift.Abs()));
                        Complex power10 = Integer.Create(EInteger.FromInt32(10).Pow(shift.Abs().Multiply(power.EInteger)));
                        var scaled = shift.Sign < 0 ? @base * power10 : @base / power10;
                        // Only a rational root is scaled back. Any other is the base's own: near 1 it is the integer it
                        // is within half the working digits of, which scaled back is the tolerance times the scale, and
                        // sqrt((10^50 + 1/3)^2) was 10^50. https://github.com/asc-community/AngouriMath/issues/2683
                        var root = FindGoodRootNearOne(scaled, power, rationalOnly: true);
                        if (root is not null)
                            return shift.Sign < 0 ? root / factor : root * factor;
                        return @base is Real { EDecimal: var realBase } && realBase.IsFinite
                            ? RealRoot(realBase, power.EInteger)
                            : FindGoodRootNearOne(@base, power, rationalOnly: false);
                    }
                }
                return FindGoodRootNearOne(@base, power, rationalOnly: false);
            }

            /// <summary>
            /// The real <paramref name="rootPower"/>-th root of a real base, positive for a positive base and negative
            /// for a negative one, which <see cref="CanHaveARealRoot"/> lets through only for an odd root.
            /// </summary>
            private static Real RealRoot(EDecimal @base, EInteger rootPower)
            {
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var modulus = PowerOfReals(@base.Abs(), EDecimal.One.Divide(EDecimal.FromEInteger(rootPower), InternalAMExtensions.WithGuardDigits(context, 8)), context);
                // No cancellation made it, so it is never a residual: sqrt(1/10^186) is 10^(-93), not 0.
                return Real.CreateAtScale(@base.IsNegative ? modulus.Negate() : modulus, EDecimal.Zero);
            }

            private static Real? FindGoodRootNearOne(Complex @base, Integer power, bool rationalOnly)
            {
                Real? positive = null, real = null;
                foreach (var root in GetAllRoots(@base, power.EInteger))
                {
                    // Rounded to six digits only to look for a rational root, which is that root only if its
                    // power is the base at the working precision: within 1e-6, sqrt(10^12 + 1/2) was 10^6.
                    // A real root is the candidate as computed, never the rounded one.
                    // https://github.com/asc-community/AngouriMath/issues/2065
                    Complex rounded;
                    using (MathS.Settings.FloatToRationalIterCount.Set(15))
                    using (MathS.Settings.PrecisionErrorZeroRange.Set(1e-6m))
                        rounded = Complex.Create(root.RealPart, root.ImaginaryPart);
                    // A power of the rational that is the base at the working precision, and exactly where the
                    // base is exact: by IsZero, at 1e-16, sqrt(9 + 4/10^24) was 3.
                    // https://github.com/asc-community/AngouriMath/issues/2482
                    if (rounded is Rational rational && IsZeroAtTheWorkingPrecision(Pow(rational, power) - @base))
                        return rational;
                    if (rationalOnly)
                        continue;
                    // The root as GetAllRoots made it, at the working precision.
                    switch (root)
                    {
                        case Real r when r > 0:
                            positive ??= r;
                            break;
                        case Real r:
                            real ??= r;
                            break;
                    }
                }
                return positive ?? real;
            }

            private static EDecimal Hypot(EDecimal a, EDecimal b, EContext context)
            {
                // Using
                //   sqrt(a^2 + b^2) = |a| * sqrt(1 + (b/a)^2)
                // we can factor out the larger component to dodge overflow even when a * a would overflow.

                a = a.Abs();
                b = b.Abs();

                var (small, large) = a.LessThan(b) ? (a, b) : (b, a);

                if (small.IsZero)
                    return large;
                else if (large.IsPositiveInfinity() && !small.IsNaN())
                    // The NaN test is necessary so we don't return +inf when small=NaN and large=+inf.
                    // NaN in any other place returns NaN without any special handling.
                    return EDecimal.PositiveInfinity;
                else
                {
                    var ratio = small.Divide(large, context);
                    return ratio.MultiplyAndAdd(ratio, EDecimal.One, context).SqrtByIntegerRoot(context).Multiply(large, context);
                }
            }

            /// <summary>Calculates the exact value of square root of num</summary>
            public static Complex Sqrt(Complex num)
            {
                var context = MathS.Settings.DecimalPrecisionContext;

                // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,7dc9c2ee4f99814a
                if (num is Real { EDecimal: var real })
                    if (real.IsNegative)
                        return Complex.CreateAtScales(EDecimal.Zero, real.Negate().SqrtByIntegerRoot(context), EDecimal.Zero, EDecimal.Zero);
                    else return Real.CreateAtScale(real.SqrtByIntegerRoot(context), EDecimal.Zero);
                else
                {

                    // One way to compute Sqrt(z) is just to call Pow(z, 0.5), which coverts to polar coordinates
                    // (sqrt + atan), halves the phase, and reconverts to cartesian coordinates (cos + sin).
                    // Not only is this more expensive than necessary, it also fails to preserve certain expected
                    // symmetries, such as that the square root of a pure negative is a pure imaginary, and that the
                    // square root of a pure imaginary has exactly equal real and imaginary parts. This all goes
                    // back to the fact that Math.PI is not stored with infinite precision, so taking half of Math.PI
                    // does not land us on an argument with cosine exactly equal to zero.

                    // To find a fast and symmetry-respecting formula for complex square root,
                    // note x + i y = \sqrt{a + i b} implies x^2 + 2 i x y - y^2 = a + i b,
                    // so x^2 - y^2 = a and 2 x y = b. Cross-substitute and use the quadratic formula to obtain
                    //   x = \sqrt{\frac{\sqrt{a^2 + b^2} + a}{2}}  y = \pm \sqrt{\frac{\sqrt{a^2 + b^2} - a}{2}}
                    // There is just one complication: depending on the sign on a, either x or y suffers from
                    // cancelation when |b| << |a|. We can get aroud this by noting that our formulas imply
                    // x^2 y^2 = b^2 / 4, so |x| |y| = |b| / 2. So after computing the one that doesn't suffer
                    // from cancelation, we can compute the other with just a division. This is basically just
                    // the right way to evaluate the quadratic formula without cancelation.

                    // All this reduces our total cost to two sqrts and a few flops, and it respects the desired
                    // symmetries. Much better than atan + cos + sin!

                    // The signs are a matter of choice of branch cut, which is traditionally taken so x > 0 and sign(y) = sign(b).

                    // [Skipped overflow handling from original .NET Core source - we don't need it]

                    // This is the core of the algorithm. Everything else is special case handling.

                    var (re, im) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);

                    EDecimal x, y;
                    if (!re.IsNegative)
                    {
                        x = Hypot(re, im, context).Add(re, context).Divide(2, context).SqrtByIntegerRoot(context);
                        y = im.Divide(x.Multiply(2, context), context);
                    }
                    else
                    {
                        y = Hypot(re, im, context).Subtract(re, context).Divide(2, context).SqrtByIntegerRoot(context);
                        // Strictly negative: a negative zero is on the axis, where the root is
                        // +i times the root of the modulus, as for any negative real.
                        if (im.Sign < 0) y = -y;
                        x = im.Divide(y.Multiply(2, context), context);
                    }
                    // Each part is a root of a sum of like signs or a quotient by one, and cancels nothing.
                    return Complex.CreateAtScales(x, y, EDecimal.Zero, EDecimal.Zero);
                }
            }

            /// <summary>exp(x) = e^x</summary>
            public static Complex Exp(Complex x) => Exp(x, MathS.Settings.DowncastingEnabled);

            /// <summary>
            /// <c>e^x</c>, with a sine or a cosine of <c>x</c>'s imaginary part that is a residual of it read as 0 where
            /// <paramref name="readsResiduals"/>, whatever the downcasting in force.
            /// </summary>
            private static Complex Exp(Complex x, bool readsResiduals)
            {
                // Off the real line a part past the reach is the infinity it was: the cosine and the sine of an
                // imaginary part past 10^50 are below the residual its size allows, and e^(2 10^5000 i) kept its real
                // part alone, so that tanh(10^5000 i) had a real part of -0.89.
                // https://github.com/asc-community/AngouriMath/issues/2668
                if (!x.ImaginaryPart.EDecimal.IsZero)
                    x = WithinTheSpecialFunctionsReach(x);
                var context = MathS.Settings.DecimalPrecisionContext;
                var expReal = x.RealPart.EDecimal.Exponential(context);
                var imaginary = x.ImaginaryPart.EDecimal;
                if (imaginary.IsZero)
                    return Real.CreateAtScale(expReal, EDecimal.Zero);
                // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,7dc9c2ee4f99814a
                var (sinOfImaginary, cosOfImaginary) = SinAndCosOfAReal(x.ImaginaryPart, imaginary, context);
                // The residual of a cosine or a sine is its argument's, as on the real line, times the modulus:
                // e^(i pi) leaves 1e-100 i of pi, and e^(1e-60 i) is 1 + 1e-60 i, whose sine was 0 at the
                // modulus alone.
                var imaginaryScale = PeriodicResidualScale(x.ImaginaryPart, imaginary, context);
                var scale = expReal.Multiply(imaginaryScale, context);
                return Complex.CreateAtScales(TimesAHyperbolic(cosOfImaginary, imaginaryScale, readsResiduals, expReal, context),
                                              TimesAHyperbolic(sinOfImaginary, imaginaryScale, readsResiduals, expReal, context), scale, scale);
            }

            /// <summary>e.g. Pow(2, 5) = 32</summary>
            /// <param name="base">The base of the exponential, base^power</param>
            /// <param name="power">The power of the exponential, base^power</param>
            public static Complex Pow(Complex @base, Complex power)
            {
                // The half is computed once and squared, not computed twice: as it was, a
                // cube was three multiplications and a tenth power was nine, each with the
                // rational search on its result, and the recursion was linear in the exponent
                // where it should be logarithmic.
                //
                // A loop over the exponent's bits, from the top, rather than a recursion on its
                // half: the recursion was one frame a bit, and a power of -1, i or -i is never
                // too large to build, so (-1)^(2^20000) took 20000 frames and overflowed the
                // stack of a thread-pool thread, which ends the process. The multiplications are
                // the recursion's, in its order: the half truncates toward zero, so a negative
                // exponent is the bits of its magnitude, each one multiplying by 1 / num.
                static Complex BinaryIntPow(Complex num, EInteger val)
                {
                    if (val.IsZero)
                        return 1;
                    var magnitude = val.Abs();
                    var factor = val.Sign < 0 ? 1 / num : num;
                    var result = factor;
                    for (var bit = magnitude.GetUnsignedBitLengthAsInt64() - 2; bit >= 0; bit--)
                    {
                        result *= result;
                        if (magnitude.GetSignedBit(bit))
                            result *= factor;
                    }
                    return result;
                }
                // A complex whose imaginary part is exactly zero is the real number it is, and
                // takes the real paths below: with the downcasting off, Complex.Create keeps
                // `-1.54 - 0i` a Complex, and through the polar form the sign of that zero
                // put the number a hair below the negative axis -- `(-1.54)^(-1/2)` came back
                // `+0.80 i` there and `-0.80 i` with the downcasting on. The phase reads a
                // zero as a zero now, and a real base gets the exact half-power arithmetic
                // rather than a cosine of pi/2 at a hundred digits.
                // https://github.com/asc-community/AngouriMath/issues/1378
                if (@base is not Real && @base.ImaginaryPart.EDecimal.IsZero)
                    @base = Real.CreateAtScale(@base.RealPart.EDecimal, EDecimal.Zero);
                if (power is not Real && power.ImaginaryPart.EDecimal.IsZero)
                    power = Real.CreateAtScale(power.RealPart.EDecimal, EDecimal.Zero);
                // e to a real power is the exponential of the power: raising the constant's
                // hundred digits loses to the power what it multiplies their error by --
                // e^700 came back to ninety-seven digits -- and the exponential is a series
                // where the power was a logarithm and a series.
                if (@base is Real { EDecimal: var maybeE } && power is Real { EDecimal: var realExponent }
                    && maybeE.Equals(InternalAMExtensions.ConstantCache.Lookup(MathS.Settings.DecimalPrecisionContext).E))
                    return Real.CreateAtScale(realExponent.Exponential(MathS.Settings.DecimalPrecisionContext), EDecimal.Zero);
                // And to a complex power, for the same reason: the polar form multiplies the power's imaginary part
                // by ln e's hundred digits, so cosh(10^5000 i) came back -0.86 where it is cos(10^5000), -0.73.
                // https://github.com/asc-community/AngouriMath/issues/2668
                if (@base is Real { EDecimal: var maybeEOfComplex } && power is not Real
                    && maybeEOfComplex.Equals(InternalAMExtensions.ConstantCache.Lookup(MathS.Settings.DecimalPrecisionContext).E))
                    return Exp(power);
                // TODO: make it more detailed (e. g. +oo ^ +oo = +oo)
                // A whole power, whether written as an integer or, for a base off the
                // positive axis, as a decimal with nothing after the point -- which is how `2`
                // arrives with the downcasting off: the polar form below took a pure
                // imaginary squared a hair off the negative axis, where the exact
                // multiplication lands on it. A positive real keeps its exponential of the
                // logarithm, whose hundred digits every power of it shares, so that the terms
                // of a sum with 3.66^120 in each still cancel to what they cancel to.
                // https://github.com/asc-community/AngouriMath/issues/1378
                var pow = power switch
                {
                    Integer whole => whole.EInteger,
                    Real { EDecimal: { IsFinite: true } decimalPower } when @base is not Real { EDecimal.IsNegative: false }
                        && decimalPower.IsInteger() && decimalPower.Abs().CompareTo(EDecimal.FromInt32(1 << 20)) <= 0 => decimalPower.ToEInteger(),
                    _ => null,
                };
                // An infinite real base to a whole power: (+oo)^n is +oo, (-oo)^n is +oo or -oo by
                // the parity of n, and either to a negative power is 0 -- the extended reals'
                // arithmetic, which the product of infinities already follows. It fell through
                // to the polar form and came back NaN, so the image of (-oo; +oo) under a cube
                // had no ends. https://github.com/asc-community/AngouriMath/issues/1409
                if (@base is Real { EDecimal: var infinite } && infinite.IsInfinity() && pow is { } wholeOfInfinity && !wholeOfInfinity.IsZero)
                {
                    if (wholeOfInfinity.Sign < 0)
                        return Integer.Zero;
                    return infinite.IsNegative && !wholeOfInfinity.IsEven ? Real.NegativeInfinity : Real.PositiveInfinity;
                }
                // An exact power past MaxExactPowerBits is not built: 46655^(10^20) would have 4.7e20
                // digits, and the multiplications for it never returned or stopped when cancelled, so
                // a simplification of the expression did not either. Evaluating a power node leaves it
                // written before this is reached (https://github.com/asc-community/AngouriMath/issues/1448);
                // a caller of Pow itself gets the decimal, as the same power with a half added does:
                // +oo past the context's range, 0 below it.
                if (@base.IsFinite && pow is { } && IsTooLargeToBuild(@base, pow))
                {
                    var largeContext = MathS.Settings.DecimalPrecisionContext;
                    if (@base is Real { EDecimal: var realOfLarge })
                    {
                        var magnitude = PowerOfReals(realOfLarge.Abs(), EDecimal.FromEInteger(pow), largeContext);
                        return Real.CreateAtScale(realOfLarge.IsNegative && !pow.IsEven ? magnitude.Negate() : magnitude, EDecimal.Zero);
                    }
                    return ByThePolarForm(@base.RealPart.EDecimal, @base.ImaginaryPart.EDecimal,
                        EDecimal.FromEInteger(pow), EDecimal.Zero, largeContext);
                }
                if (@base.IsFinite && pow is { })
                {
                    // A real base that is not exact -- a decimal, which is what a numerical
                    // evaluation multiplies -- is raised in one call on the decimal, with one
                    // rational search on the result instead of one per multiplication; an
                    // exact base keeps the exact arithmetic. Zero and the huge exponents keep
                    // the path that already answers them.
                    if (@base is Real { IsExact: false, EDecimal: var decimalBase } && !decimalBase.IsZero
                        && pow.Abs().CompareTo(EInteger.FromInt32(1 << 20)) <= 0)
                    {
                        var wholeContext = MathS.Settings.DecimalPrecisionContext;
                        var raised = decimalBase.Pow(pow.Abs().ToInt32Checked(), wholeContext);
                        return Real.CreateAtScale(pow.Sign < 0 ? EDecimal.One.Divide(raised, wholeContext) : raised, EDecimal.Zero);
                    }
                    var built = BinaryIntPow(@base, pow);
                    if (@base is Real || PartsAreFinite(built))
                        return built;
                    // A finite complex base whose power leaves the exponent range on the way: each squaring past
                    // it was oo - oo in a part, and (3 + 4i)^2000 and (1 + i)^(10^6) were NaN. The squarings are
                    // made past the range and the parts rounded into it at the end.
                    var rangeContext = MathS.Settings.DecimalPrecisionContext.Value;
                    Complex pastTheRange;
                    using (MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(rangeContext)))
                        pastTheRange = BinaryIntPow(@base, pow);
                    return Complex.Create(pastTheRange.RealPart.EDecimal.RoundToPrecision(rangeContext),
                        pastTheRange.ImaginaryPart.EDecimal.RoundToPrecision(rangeContext));
                }

                // A half power of a nonnegative decimal is its square root, not its exponential
                // of half its logarithm -- Newton's iteration against two series, seventy times
                // the time at a hundred digits -- and not a search for an exact root either,
                // which an inexact decimal has no use for.
                if (@base is Real { IsExact: false, EDecimal: { IsNegative: false } rootBase } && power is Rational { ERational: var halfPower }
                    && halfPower.Denominator.Equals(EInteger.FromInt32(2)) && halfPower.Numerator.Abs().CompareTo(EInteger.FromInt32(1 << 20)) <= 0)
                {
                    var halfContext = MathS.Settings.DecimalPrecisionContext;
                    var root = rootBase.SqrtByIntegerRoot(halfContext);
                    var n = halfPower.Numerator.Abs().ToInt32Checked();
                    var raised = n == 1 ? root : root.Pow(n, halfContext);
                    return Real.CreateAtScale(halfPower.Numerator.Sign < 0 ? EDecimal.One.Divide(raised, halfContext) : raised, EDecimal.Zero);
                }
                // A negative real to a real power that is a whole number of halves -- a half
                // power above all -- is the modulus to that power times a power of i, exactly:
                // through the polar form below, sqrt(-0.473) came back with a real part of
                // 6e-102 from cos(pi/2), and the square of that root then lay a hair below the
                // negative axis, where ln reads -i pi for the +i pi the number has. The power
                // is a decimal as often as a rational, since a numerical evaluation with the
                // downcasting off writes 1/2 as 0.5.
                // https://github.com/asc-community/AngouriMath/issues/1378
                if (@base is Real { EDecimal: { IsNegative: true, IsFinite: true } negativeBase } && power is Real { EDecimal: { IsFinite: true } halves }
                    && halves.Multiply(2) is { } twice && twice.IsInteger() && twice.Abs().CompareTo(EDecimal.FromInt32(1 << 21)) <= 0)
                {
                    var quarterTurns = twice.ToEInteger().Remainder(4);
                    if (quarterTurns.Sign < 0)
                        quarterTurns = quarterTurns.Add(4);
                    // The modulus to the power: an exact base whose numerator and denominator
                    // are squares has an exact root, and any other takes the decimal square
                    // root and the whole power of it -- not the search over all the roots of
                    // unity that an exact base's power otherwise runs, which cost `sqrt(-3)`
                    // four times a solve of `x^2 + x + 1` a sixth of its allocation.
                    var halfContext = MathS.Settings.DecimalPrecisionContext;
                    var numeratorOfPower = twice.ToEInteger();
                    Complex modulus;
                    if (@base is Rational { ERational: var exactBase } && exactBase.Numerator.Abs().Sqrt() is { } rootAbove && exactBase.Denominator.Sqrt() is { } rootBelow
                        && rootAbove.Multiply(rootAbove).Equals(exactBase.Numerator.Abs()) && rootBelow.Multiply(rootBelow).Equals(exactBase.Denominator))
                        modulus = Pow(Rational.Create(rootAbove, rootBelow), Integer.Create(numeratorOfPower));
                    else if (numeratorOfPower.IsEven)
                        modulus = Pow(Real.CreateAtScale(negativeBase.Negate(), EDecimal.Zero), Integer.Create(numeratorOfPower.Divide(2)));
                    else
                    {
                        var root = negativeBase.Negate().SqrtByIntegerRoot(halfContext);
                        var n = numeratorOfPower.Abs().ToInt32Checked();
                        var raised = n == 1 ? root : root.Pow(n, halfContext);
                        modulus = Real.CreateAtScale(numeratorOfPower.Sign < 0 ? EDecimal.One.Divide(raised, halfContext) : raised, EDecimal.Zero);
                    }
                    return quarterTurns.ToInt32Checked() switch
                    {
                        0 => modulus,
                        // A turn of the modulus, which is not a residual of anything.
                        1 => Complex.CreateAtScales(EDecimal.Zero, modulus.RealPart.EDecimal, EDecimal.Zero, EDecimal.Zero),
                        2 => Real.CreateAtScale(modulus.RealPart.EDecimal.Negate(), EDecimal.Zero),
                        _ => Complex.CreateAtScales(EDecimal.Zero, modulus.RealPart.EDecimal.Negate(), EDecimal.Zero, EDecimal.Zero),
                    };
                }
                if (@base.IsFinite && power is Rational r && r.ERational.Denominator.Abs() < 10 // there should be a minimal threshold to avoid long searches
                    && CanHaveARealRoot(@base, r.ERational.Denominator.Abs())
                    && FindGoodRoot(@base, r.ERational.Denominator) is { } goodRoot)
                    return Pow(goodRoot, r.ERational.Numerator);

                // An odd number of halves of a base off the real line is its square root to that whole power, the root
                // taken from the sums Sqrt takes it from, which cancel nothing. Through the polar form the root of
                // -1 - 10^(-52) i was cos(-pi/2 + 5 * 10^(-53)) - i, a cosine near its zero known to half the digits and
                // dropped as a residual, where it is 5 * 10^(-53) - i; and arsech(10^52 i), a logarithm of a sum with
                // that root in it, lost its real part 10^(-52). https://github.com/asc-community/AngouriMath/issues/2814
                if (@base is not Real && @base.IsFinite && power is Real { EDecimal: { IsFinite: true } halfPowers }
                    && halfPowers.Multiply(2) is { } doubledPower && doubledPower.IsInteger() && !doubledPower.ToEInteger().IsEven
                    && doubledPower.Abs().CompareTo(EDecimal.FromInt32(1 << 20)) <= 0)
                    return Pow(Sqrt(@base), Integer.Create(doubledPower.ToEInteger()));

                var context = MathS.Settings.DecimalPrecisionContext;
                if (@base is Real { EDecimal: { IsNegative: false } realBase } && power is Real { EDecimal: var realPower })
                    // A power of a number that is not 0 is not 0, however small: (1/2)^(60 pi), about 1.8E-57, was 0.
                    // https://github.com/asc-community/AngouriMath/issues/3196
                    return Complex.CreateAtScales(PowerOfReals(realBase, realPower, context), EDecimal.Zero, EDecimal.Zero, EDecimal.Zero);
                // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,7dc9c2ee4f99814a
                // NOTE: System.Numerics.Complex.Pow(0, System.Numerics.Complex(-2, 1)) gives 0 + 0i despite being mathematically undefined
                // NOTE: System.Numerics.Complex.Pow(0, 0) gives 1 + 0i despite being mathematically undefined
                var baseReal = @base.RealPart.EDecimal;
                var baseImaginary = @base.ImaginaryPart.EDecimal;
                var powerReal = power.RealPart.EDecimal;
                var powerImaginary = power.ImaginaryPart.EDecimal;

                if (powerReal.IsZero && powerImaginary.IsZero)
                    return Integer.One;
                if (baseReal.IsZero && baseImaginary.IsZero)
                    return Integer.Zero;

                return ByThePolarForm(baseReal, baseImaginary, powerReal, powerImaginary, context);
            }

            /// <summary>
            /// <c>base^power</c> by the polar form, for a base that is not 0: <c>e^(p ln|b| - q theta)</c> times the cosine
            /// and the sine of <c>p theta + q ln|b|</c>, for a power <c>p + q i</c> and a base <c>b</c> of argument
            /// <c>theta</c>.
            /// </summary>
            /// <remarks>
            /// The logarithm of the modulus is taken from the parts, not from the modulus as <see cref="Complex.Abs"/>
            /// rounds it onto a rational: <c>(2 + 10^(-30) i)^(1/3)</c> was the cube root of a modulus of 2, short of
            /// <c>10^(-61)</c> in each part. And the angle is taken with as many digits more as its sine or its cosine is
            /// below it, up to half the working digits, past which a part is a residual of it: the angle of
            /// <c>(-2 + 10^(-45) i)^(-2 + 10^(-45) i)</c> is <c>-4 pi</c> and <c>10^(-45)</c> more, and at the working
            /// digits its sine kept fifty-five of them. https://github.com/asc-community/AngouriMath/issues/3041
            /// </remarks>
            private static Complex ByThePolarForm(EDecimal baseReal, EDecimal baseImaginary,
                EDecimal powerReal, EDecimal powerImaginary, EContext context)
            {
                if (!baseReal.IsFinite || !baseImaginary.IsFinite || !powerReal.IsFinite || !powerImaginary.IsFinite
                    || context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return ByThePolarFormOfAModulus(baseReal, baseImaginary, ModulusOf(baseReal, baseImaginary, context), powerReal, powerImaginary, context);
                var precision = context.Precision.ToInt32Unchecked();
                var work = InternalAMExtensions.WithGuardDigits(context, 8);
                EDecimal t, cos, sin, fromTheBase, fromTheModulus;
                var widened = false;
                while (true)
                {
                    var theta = baseImaginary.Arctan2(baseReal, work);
                    var lnRho = LnOfModulus(baseReal, baseImaginary, work);
                    fromTheModulus = powerImaginary.Multiply(lnRho, work);
                    fromTheBase = powerReal.Multiply(theta, work);
                    var newRho = fromTheBase.Add(fromTheModulus, work);
                    t = powerReal.Multiply(lnRho, work).Subtract(powerImaginary.Multiply(theta, work), work).Exponential(work);
                    cos = newRho.Cos(work);
                    sin = newRho.Sin(work);
                    if (widened)
                        break;
                    // The digits the angle's error is above the smaller of the sine and the cosine: the angle is known to
                    // its terms' size times the working digits. The guard digits cover a few.
                    var size = EDecimal.Max(fromTheBase.Abs(), fromTheModulus.Abs());
                    var smaller = EDecimal.Min(sin.Abs(), cos.Abs());
                    var lost = size.IsZero || !size.IsFinite || !smaller.IsFinite ? 0
                        : smaller.IsZero ? precision / 2 + 10
                        : System.Math.Min(DecimalDigitsAbove(size, smaller), precision / 2 + 10);
                    if (lost <= 6)
                        break;
                    work = InternalAMExtensions.Wider(context, precision + lost + 8);
                    widened = true;
                }
                // The residual of a cosine or a sine is its argument's, as on the real line, and the argument is a
                // sum that may itself cancel, so it is that of the larger term; times the modulus. At the modulus
                // alone, e^(1e-60 i) was 1.
                var magnitude = t.RoundToPrecision(context);
                var scale = magnitude.Abs().Multiply(PeriodicResidualScale(fromTheBase.Abs().Add(fromTheModulus.Abs(), context), exact: false, context), context);
                return Complex.CreateAtScales(t.Multiply(cos, context), t.Multiply(sin, context), scale, scale);
            }

            /// <summary>About how many decimal digits <paramref name="larger"/> is above <paramref name="smaller"/>, both nonzero and finite.</summary>
            private static int DecimalDigitsAbove(EDecimal larger, EDecimal smaller)
            {
                static long Log10(EDecimal x) => x.Exponent.ToInt64Unchecked() + x.UnsignedMantissa.GetDigitCountAsEInteger().ToInt64Unchecked();
                var above = Log10(larger) - Log10(smaller);
                return above > int.MaxValue / 2 ? int.MaxValue / 2 : (int)System.Math.Max(above, 0);
            }

            /// <summary>The polar form from a modulus as it is given, for a base or a power with a part that is not finite.</summary>
            private static Complex ByThePolarFormOfAModulus(EDecimal baseReal, EDecimal baseImaginary, EDecimal rho,
                EDecimal powerReal, EDecimal powerImaginary, EContext context)
            {
                var theta = baseImaginary.Arctan2(baseReal, context);
                var fromTheModulus = powerImaginary.Multiply(rho.NaturalLogarithm(context), context);
                var newRho = powerReal.MultiplyAndAdd(theta, fromTheModulus, context);
                var fromTheBase = powerReal.Multiply(theta, context);
                var t = PowerOfReals(rho, powerReal, context).Multiply(powerImaginary.Multiply(-theta, context).Exponential(context), context);
                var scale = t.Abs().Multiply(PeriodicResidualScale(fromTheBase.Abs().Add(fromTheModulus.Abs(), context), exact: false, context), context);
                return Complex.CreateAtScales(t.Multiply(newRho.Cos(context), context), t.Multiply(newRho.Sin(context), context), scale, scale);
            }

            /// <summary><c>sqrt(re^2 + im^2)</c> to the digits of <paramref name="context"/>, the squares and their sum exact.</summary>
            private static EDecimal ModulusOf(EDecimal re, EDecimal im, EContext context)
                => (re * re + im * im).SqrtByIntegerRoot(context);

            /// <summary>
            /// <c>ln sqrt(re^2 + im^2)</c> to the digits of <paramref name="context"/>, relative to itself, from the parts
            /// as they are: not from the modulus rounded onto a rational, which <see cref="Complex.Abs"/> does within the
            /// downcasting's tolerance of one, nor from the modulus rounded to the working digits, which near 1 leaves the
            /// logarithm short of as many digits as it is below 1. Where the larger square is within a factor of 4 of 1,
            /// as <c>ln(1 + d) / 2</c> with <c>d = (re^2 - 1) + im^2</c>, the first term exact, taken with as many digits
            /// more as <c>d</c> is below 1. https://github.com/asc-community/AngouriMath/issues/3041
            /// </summary>
            internal static EDecimal LnOfModulus(EDecimal re, EDecimal im, EContext context)
            {
                if (!re.IsFinite || !im.IsFinite || context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return ModulusOf(re, im, context).NaturalLogarithm(context);
                var precision = context.Precision.ToInt32Unchecked();
                var (a, b) = (re * re, im * im);
                if (a.CompareTo(b) < 0)
                    (a, b) = (b, a);
                var work = InternalAMExtensions.WithGuardDigits(context, 8);
                if (a.CompareTo(quarter) < 0 || a.CompareTo(four) > 0)
                {
                    // The squares leave the exponents where the parts are half way there: ln(-10^50010) was +oo + pi i. The
                    // point is moved first, by a whole number of places of the parts. https://github.com/asc-community/AngouriMath/issues/3261
                    var places = (a.Exponent + a.UnsignedMantissa.GetDigitCountAsEInteger()) / 2;
                    if (a.IsZero || !context.HasExponentRange || (places.Abs() + 1) * 2 < EInteger.Min(context.EMax, -context.EMin))
                        return a.Add(b, work).NaturalLogarithm(work).Divide(2, context);
                    var moved = a.ScaleByPowerOfTen(-places * 2).Add(b.ScaleByPowerOfTen(-places * 2), work).NaturalLogarithm(work).Divide(2, work);
                    return EDecimal.FromInt32(10).NaturalLogarithm(work).Multiply(EDecimal.FromEInteger(places), work).Add(moved, context);
                }
                // Rounded once, from the exact terms, to twenty digits more than asked for.
                var d = a.Subtract(EDecimal.One).Add(b, InternalAMExtensions.Wider(context, precision + 20));
                if (d.IsZero)
                    return EDecimal.Zero;
                var below = -(d.Exponent.ToInt64Unchecked() + d.UnsignedMantissa.GetDigitCountAsEInteger().ToInt64Unchecked());
                // Past the working digits below 1, ln(1 + d) is d - d^2/2 to them.
                if (below > precision + 10)
                    return d.Subtract(d.Multiply(d).Divide(2, work), work).Divide(2, context);
                var wide = InternalAMExtensions.Wider(context, precision + (int)System.Math.Max(below, 0) + 10);
                return EDecimal.One.Add(d, wide).NaturalLogarithm(wide).Divide(2, context);
            }
            [ConstantField] private static readonly EDecimal quarter = EDecimal.FromString("0.25");
            [ConstantField] private static readonly EDecimal four = EDecimal.FromInt32(4);

            /// <summary>
            /// The most bits an exact power is built to: <c>3^(10^7)</c>, at 15.8 million, takes three seconds,
            /// and each doubling of the exponent doubles the size and more than doubles the time.
            /// </summary>
            private const long MaxExactPowerBits = 1 << 24;

            /// <summary>
            /// About how many bits an exact <paramref name="base"/> to the whole <paramref name="power"/> has: for
            /// each part of the base, the bits of its numerator and of its denominator past the first, the larger
            /// part's, and one more where both parts are not 0, times the power. Each of -1, i and -i has none,
            /// and a power of one is as small as it is. A base that is not exact is 0, being a decimal.
            /// </summary>
            internal static bool IsTooLargeToBuild(Complex @base, EInteger power)
            {
                // In longs: the bound is asked of every exact power, and as EIntegers it was a quarter of a
                // megabyte on each solve of the kernel benchmark's SolveHard.
                if (@base.RealPart is not Rational { ERational: var re } || @base.ImaginaryPart is not Rational { ERational: var im })
                    return false;
                static long Bits(ERational part)
                    => part.IsZero ? 0 : part.Numerator.GetUnsignedBitLengthAsInt64() - 1 + part.Denominator.GetUnsignedBitLengthAsInt64() - 1;
                var bits = Math.Max(Bits(re), Bits(im)) + (!re.IsZero && !im.IsZero ? 1 : 0);
                if (bits == 0)
                    return false;
                var powerBits = power.GetUnsignedBitLengthAsInt64();
                if (powerBits > 40)
                    return true;
                var magnitude = power.Sign < 0 ? -power.ToInt64Unchecked() : power.ToInt64Unchecked();
                return magnitude > MaxExactPowerBits / bits;
            }

            /// <summary>e.g. Log(2, 32) = 5</summary>
            /// <param name="base">Log's base, log(base, x) is a number y such that base^y = x</param>
            /// <param name="x">The number of which we want to get its base power</param>
            public static Complex Log(Complex @base, Complex x)
            {
                // 0 is not a base: no power of it is anything but 0, and log_0(x) has no value, which is what
                // Logf's condition says. ln(x)/ln(0) is ln(x)/(-oo), and was 0. An exact zero only: a base that
                // is small and not 0 has its logarithm. https://github.com/asc-community/AngouriMath/issues/2255
                if (@base.RealPart.EDecimal.IsZero && @base.ImaginaryPart.EDecimal.IsZero)
                    return Real.NaN;
                if (LostToExponentRange(x) || LostToExponentRange(@base))
                    return Ln(x) / Ln(@base);
                // A base of 1 is excluded from the real shortcut so that it falls through to the
                // ratio below. log_1(x) is ln(x)/ln(1) = ln(x)/0, and every division by zero in
                // this library is NaN -- but LogN answers 0 for log_1(1) and +oo for log_1(2),
                // so the shortcut and the definition disagreed.
                // https://github.com/asc-community/AngouriMath/issues/890
                if (x is Real real && real.EDecimal.CompareTo(EDecimal.Zero) > 0
                    && @base is Real realBase && realBase.EDecimal.CompareTo(EDecimal.Zero) > 0
                    && realBase.EDecimal.CompareTo(EDecimal.One) != 0)
                {
                    // Near x = 1 the logarithm is a residual of x, as Ln reads it, and divided by ln(b) it is a smaller one.
                    // https://github.com/asc-community/AngouriMath/issues/3196
                    var context = MathS.Settings.DecimalPrecisionContext;
                    var logarithm = LogOfReals(real.EDecimal, realBase.EDecimal, context);
                    if (!IsAResidualOfItsArgument(logarithm, EDecimal.One, readsResiduals: true))
                        return logarithm;
                    var lnOfBase = realBase.EDecimal.NaturalLogarithm(context).Abs();
                    return Complex.CreateAtScales(logarithm, EDecimal.Zero, lnOfBase.CompareTo(EDecimal.One) > 0 ? EDecimal.One.Divide(lnOfBase, context) : EDecimal.One, EDecimal.Zero);
                }
                // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,cf15f2e5cc49cef1
                return Ln(x) / Ln(@base);
            }

            /// <summary>
            /// <c>base^power</c> for a nonnegative real base and a real power, as
            /// <c>exp(power ln base)</c> with the logarithm and the product carrying eight
            /// guard digits. Zero, an infinity and NaN are PeterO's answers.
            /// </summary>
            private static EDecimal PowerOfReals(EDecimal @base, EDecimal power, EContext context)
            {
                if (@base.IsZero || !@base.IsFinite || !power.IsFinite)
                    return @base.Pow(power, context);
                var working = InternalAMExtensions.WithGuardDigits(context, 8);
                return power.Multiply(@base.NaturalLogarithm(working), working).Exponential(working).RoundToPrecision(context);
            }

            /// <summary>
            /// <c>log_base(x)</c> for positive reals as <c>ln x / ln base</c>, with the base
            /// <c>e</c> -- the value the constant evaluates to in this context -- recognised, so
            /// that <c>ln(x)</c>, which arrives here as a logarithm to the base <c>e</c>, is one
            /// logarithm and not two and a division.
            /// </summary>
            private static EDecimal LogOfReals(EDecimal x, EDecimal @base, EContext context)
            {
                var log = x.NaturalLogarithm(context);
                if (@base.Equals(InternalAMExtensions.ConstantCache.Lookup(context).E))
                    return log;
                return log.Divide(@base.NaturalLogarithm(context), context);
            }

            /// <summary>
            /// Whether a number is exactly known as a ratio, yet its
            /// <see cref="Real.EDecimal"/> -- which is rounded into
            /// <see cref="MathS.Settings.DecimalPrecisionContext"/> the moment the number is
            /// built -- has lost it to the context's exponent range. <c>2 ^ (-1000)</c>
            /// flushes to zero and <c>2 ^ 10000</c> saturates to +oo, so a logarithm taken
            /// off the decimal answers -oo or +oo where the true answers, -693.14... and
            /// 6931.47..., are ordinary numbers.
            /// </summary>
            private static bool LostToExponentRange(Complex x)
                => x is Rational { ERational.Sign: not 0 } ratio
                    && (!ratio.EDecimal.IsFinite || ratio.EDecimal.IsZero);

            /// <summary>ln(p / q) = ln(p) - ln(q), with each half inside the exponent range.</summary>
            private static Complex LnOfRatio(ERational ratio, EContext context)
                => LnOfEInteger(ratio.Numerator, context)
                    .Subtract(LnOfEInteger(ratio.Denominator, context), context);

            /// <summary>
            /// ln(n) for a whole number, kept inside the context's exponent range by
            /// writing n = head * 10^shift and answering ln(head) + shift * ln(10).
            /// Without the split, <c>ln(2 ^ 10000)</c> -- a 3011-digit integer, past the
            /// context's ceiling of 10^1000 -- answers +oo instead of 6931.47...
            /// </summary>
            private static EDecimal LnOfEInteger(EInteger n, EContext context)
            {
                // Guard digits, so that dropping the tail stays well under the rounding error.
                var keep = (context.Precision.IsZero ? EInteger.FromInt32(100) : context.Precision).Add(10);
                var digits = n.GetDigitCountAsEInteger();
                if (digits.CompareTo(keep) <= 0)
                    return EDecimal.FromEInteger(n).NaturalLogarithm(context);
                var shift = digits.Subtract(keep);
                // Create(n, -shift) is n with its decimal point moved, not a division:
                // the digits are untouched, only the exponent comes back into range.
                return EDecimal.Create(n, shift.Negate()).NaturalLogarithm(context)
                    .Add(EDecimal.FromInt32(10).NaturalLogarithm(context)
                        .Multiply(EDecimal.FromEInteger(shift), context), context);
            }

            /// <summary>ln(x) = log(e, x)</summary>
            public static Complex Ln(Complex x)
            {
                var context = MathS.Settings.DecimalPrecisionContext;
                if (LostToExponentRange(x) && x is Rational { ERational: { Sign: > 0 } ratio })
                    return LnOfRatio(ratio, context);
                // A function's residual is its argument's: sin(pi) leaves about 1e-100 pi, where sin(1e-60)
                // cancels nothing and is 1e-60. https://github.com/asc-community/AngouriMath/issues/2074
                if (x is Real { EDecimal: { IsNegative: false } real })
                    return Real.CreateAtScale(real.NaturalLogarithm(context), real);
                // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,cf15f2e5cc49cef1
                // The real part is ln |x|, a residual of |x| as it is on the real line; the argument cancels
                // nothing, and arg(1 + 1e-60 i) is 1e-60. The logarithm of the modulus from the parts, not from the modulus
                // as Abs rounds it onto a rational: ln(2 + 10^(-30) i) had a real part of ln 2, short of 1.25 * 10^(-61).
                // https://github.com/asc-community/AngouriMath/issues/3041
                var (re, im) = (x.RealPart.EDecimal, x.ImaginaryPart.EDecimal);
                return Complex.CreateAtScales(LnOfModulus(re, im, context), im.Arctan2(re, context),
                    x.ModulusAtTheWorkingDigits(), EDecimal.Zero);
            }

            /// <summary>
            /// sinh and cosh of <paramref name="y"/>, each to the digits of <paramref name="context"/>: sinh(y) is
            /// the difference of e^y and e^(-y), which near 0 loses as many digits as y is below 1, so it is taken
            /// with those digits more. sinh(1e-60) taken without them kept forty.
            /// </summary>
            private static (EDecimal Sinh, EDecimal Cosh) SinhAndCosh(EDecimal y, EContext context)
            {
                if (y.IsZero)
                    return (EDecimal.Zero, EDecimal.One);
                var work = context;
                if (y.IsFinite && y.Abs().CompareTo(EDecimal.One) < 0)
                {
                    var below = -(y.Exponent + y.UnsignedMantissa.GetDigitCountAsEInteger());
                    // Past the working digits sinh(y) is y and cosh(y) is 1, the next terms y^3/6 and y^2/2 being
                    // below them.
                    if (below.CompareTo(context.Precision) >= 0)
                        return (y.RoundToPrecision(context), EDecimal.One);
                    work = context.WithBigPrecision(context.Precision + below + 2);
                }
                var p = y.Exponential(work);
                var q = EDecimal.One.Divide(p, work);
                return (p.Subtract(q, work).Divide(2, work).RoundToPrecision(context), p.Add(q, work).Divide(2, work).RoundToPrecision(context));
            }

            /// <summary>
            /// The argument a periodic function reduces: <paramref name="written"/>, the number's decimal, but for a
            /// rational past <c>10^8</c> its decimal to as many more digits as it has before its point, which the
            /// reduction by <c>2 pi</c> takes away. In the context's digits alone <c>2^1000</c> is known to 1e202,
            /// and <c>sin(2^1000)</c> came back 0.29 where it is -0.16.
            /// https://github.com/asc-community/AngouriMath/issues/2668
            /// </summary>
            private static (EDecimal Value, bool Exact) PeriodicArgument(Real real, EDecimal written, EContext context)
            {
                if (real is not Rational { ERational: var exact } || !written.IsFinite || written.CompareToTotalMagnitude(tenToTheEight) < 0)
                    return (written, false);
                var magnitude = written.Exponent.Add(written.Precision()).ToInt32Checked();
                return (exact.ToEDecimal(EContext.ForPrecision(context.Precision.ToInt32Checked() + magnitude + 16).WithUnlimitedExponents()), true);
            }

            /// <summary>The sine and the cosine of a real, an exact rational one reduced exactly.</summary>
            private static (EDecimal Sin, EDecimal Cos) SinAndCosOfAReal(Real real, EDecimal written, EContext context)
            {
                if (!written.IsFinite)
                    return (EDecimal.NaN, EDecimal.NaN);
                var (value, exact) = PeriodicArgument(real, written, context);
                return exact ? InternalAMExtensions.SinAndCosOfAnExactArgument(value, context) : InternalAMExtensions.SinAndCos(value, context);
            }

            /// <summary>
            /// The size a residual of the sine or the cosine of <paramref name="t"/> is measured against: <c>|t|</c> up to
            /// 1, as on the real line, where <c>cos(pi/2)</c> leaves a residual of pi's digits; past it, <c>sqrt|t|</c> for a
            /// decimal, whose reduction by <c>2 pi</c> keeps the working digits less those <c>t</c> has before its point,
            /// so that a residual is below half of what is left; and 1 for an exact rational, which is reduced exactly.
            /// Measured against <c>|t|</c>, a sine or a cosine, which is at most 1, was a residual wherever <c>t</c> was past
            /// <c>10^50</c>: <c>e^(10^60 i)</c> kept its real part alone, and <c>tanh(10^60 i)</c> had a real part of -2.2.
            /// https://github.com/asc-community/AngouriMath/issues/2675
            /// </summary>
            internal static EDecimal PeriodicResidualScale(EDecimal t, bool exact, EContext context)
            {
                var size = t.Abs();
                if (!size.IsFinite || size.CompareTo(EDecimal.One) <= 0)
                    return size;
                return exact ? EDecimal.One : size.SqrtByIntegerRoot(context);
            }

            /// <inheritdoc cref="PeriodicResidualScale(EDecimal, bool, EContext)"/>
            private static EDecimal PeriodicResidualScale(Real real, EDecimal written, EContext context)
                => PeriodicResidualScale(written, real is Rational, context);
            [ConstantField] private static readonly EDecimal tenToTheEight = EDecimal.FromString("1E+8");

            /// <summary>
            /// <paramref name="z"/> with a part past <c>10^1000</c> read as the infinity of its sign, for a special
            /// function whose algorithm does work growing with the digits its argument has before the point. That is
            /// where the context's exponents ended until https://github.com/asc-community/AngouriMath/issues/2668,
            /// so such a part was an infinity already and the function answers as it did; read as a number,
            /// <c>erf(10^5000)</c> and <c>gamma(exp(10000))</c> ran past twenty seconds.
            /// </summary>
            internal static Complex WithinTheSpecialFunctionsReach(Complex z)
            {
                var (re, im) = (z.RealPart.EDecimal, z.ImaginaryPart.EDecimal);
                var (pastRe, pastIm) = (PastTheReach(re), PastTheReach(im));
                if (!pastRe && !pastIm)
                    return z;
                // A part taken as the infinity it is near is a value past the decimals' range.
                // https://github.com/asc-community/AngouriMath/issues/2851
                Real.ValuesPastTheRange |= Real.PastTheRange;
                return Complex.CreateAtScales(pastRe ? (re.IsNegative ? EDecimal.NegativeInfinity : EDecimal.PositiveInfinity) : re,
                                              pastIm ? (im.IsNegative ? EDecimal.NegativeInfinity : EDecimal.PositiveInfinity) : im,
                                              EDecimal.Zero, EDecimal.Zero);
                static bool PastTheReach(EDecimal part) => part.IsFinite && part.CompareToTotalMagnitude(specialFunctionsReach) > 0;
            }
            [ConstantField] private static readonly EDecimal specialFunctionsReach = EDecimal.FromString("1E+1000");

            /// <summary>
            /// A part of <c>sin(x + i y)</c> or <c>cos(x + i y)</c>, <paramref name="factor"/> -- the sine or the cosine of
            /// <c>x</c> -- times <c>cosh y</c> or <c>sinh y</c>, where those are past the context's exponents and infinite.
            /// The product of a zero factor and the infinity was NaN, and with it the whole number: <c>cos(10^6 i)</c> was
            /// NaN where it is <c>cosh(10^6)</c>, <c>+oo</c>. A factor that is 0, or a residual of <c>x</c> against
            /// <paramref name="factorScale"/> as on the real line, makes the part 0, so that <c>cos(pi/2 + 10^6 i)</c> is
            /// <c>-oo i</c>; any other makes it the infinity of the factor's sign, turned round where
            /// <paramref name="negative"/> says the rest of the part is negative, unless <c>|factor| e^|y| / 2</c> is still
            /// within the exponents, where it is that number. https://github.com/asc-community/AngouriMath/issues/2698
            /// </summary>
            private static EDecimal TimesAHyperbolicPastTheExponents(EDecimal factor, EDecimal factorScale, bool negative, EDecimal y, EContext context)
            {
                if (factor.IsNaN() || y.IsNaN())
                    return EDecimal.NaN;
                if (IsAResidualOfItsArgument(factor, factorScale, MathS.Settings.DowncastingEnabled))
                    return EDecimal.Zero;
                var infinity = factor.IsNegative != negative ? EDecimal.NegativeInfinity : EDecimal.PositiveInfinity;
                if (!y.IsFinite)
                    return infinity;
                // |factor| cosh y is e^(|y| + ln |factor| - ln 2) to a relative e^(-2 |y|). Its exponent is first bounded
                // below from the factor's decimal exponent, which decides every factor that is not near a residual.
                var size = y.Abs();
                var adjusted = factor.Exponent.Add(factor.UnsignedMantissa.GetDigitCountAsEInteger()).Subtract(EInteger.One);
                var below = size.Add(EDecimal.FromEInteger(adjusted).Multiply(lnTenAboveForTheFactor, context), context).Subtract(EDecimal.One, context);
                if (InternalAMExtensions.PastTheExponents(below, context) is { IsZero: false })
                    return infinity;
                var digits = size.Exponent.Add(size.UnsignedMantissa.GetDigitCountAsEInteger());
                var work = EContext.ForPrecision(context.Precision.Add(digits.Sign > 0 ? digits : EInteger.Zero).Add(10).ToInt32Checked()).WithUnlimitedExponents();
                var exponent = size.Add(factor.Abs().NaturalLogarithm(work), work).Subtract(EDecimal.FromInt32(2).NaturalLogarithm(work), work);
                var magnitude = InternalAMExtensions.PastTheExponents(exponent, context) ?? exponent.Exponential(context);
                return infinity.IsNegative ? magnitude.Negate() : magnitude;
            }
            [ConstantField] private static readonly EDecimal lnTenAboveForTheFactor = EDecimal.FromString("2.3026");

            /// <summary>
            /// Whether <paramref name="factor"/>, the sine or the cosine of an argument, is 0 for the exact argument: 0, or,
            /// where <paramref name="readsResiduals"/>, below the downcasting tolerance times <paramref name="factorScale"/>, a
            /// residual of the argument as on the real line, where <c>cos(pi/2)</c> is 0.
            /// </summary>
            private static bool IsAResidualOfItsArgument(EDecimal factor, EDecimal factorScale, bool readsResiduals)
            {
                if (factor.IsZero)
                    return true;
                if (!readsResiduals)
                    return false;
                // Decided from the decimal exponents first, which allocate nothing, wherever the factor is more than a
                // digit either side of the bound: made exactly every time, the bound and the comparison were 3% more bytes
                // on cos(1 + 2 i).
                var tolerance = MathS.Settings.DowncastingToleranceAsDouble;
                if (tolerance > 0 && Log10OfTheSize(factor) is { } size && Log10OfTheSize(factorScale) is { } scale)
                {
                    var bound = scale + System.Math.Log10(tolerance);
                    if (size > bound + 1)
                        return false;
                    if (size < bound - 1)
                        return true;
                }
                return factor.Abs().LessThan(MathS.Settings.DowncastingTolerance.Multiply(factorScale.Abs()));

                // log10 |value| to within a third of a digit, or null for 0, an infinity, NaN or an exponent past an int.
                static double? Log10OfTheSize(EDecimal value)
                    => value.IsFinite && !value.IsZero && value.Exponent.CanFitInInt32()
                        ? value.Exponent.ToInt32Unchecked() + value.UnsignedMantissa.GetUnsignedBitLengthAsInt64() * log10OfTwo
                        : null;
            }
            private const double log10OfTwo = 0.30102999566398120;

            /// <summary>
            /// <paramref name="factor"/> times <paramref name="hyperbolic"/>, a part of <c>sin(x + i y)</c>, <c>cos(x + i y)</c> or
            /// <c>e^(y + i x)</c>, which is 0 where the factor is a residual of <c>x</c> against <paramref name="factorScale"/>. Read
            /// against its own scale, the product was a residual only below the downcasting tolerance itself, where a real
            /// part is read as 0, so from <c>|y|</c> near 116 a real part that is exactly 0 was <c>cos(pi/2)</c>'s residual
            /// times <c>cosh y</c>: <c>cos(pi/2 + 1000 i)</c> had a real part of <c>-8.8E+332</c>. An imaginary part was read
            /// as 0 at any size. https://github.com/asc-community/AngouriMath/issues/2700
            /// </summary>
            private static EDecimal TimesAHyperbolic(EDecimal factor, EDecimal factorScale, bool readsResiduals, EDecimal hyperbolic, EContext context)
                => IsAResidualOfItsArgument(factor, factorScale, readsResiduals) ? EDecimal.Zero : factor.Multiply(hyperbolic, context);

            /// <summary>Calculates the exact value of sine of num</summary>
            public static Complex Sin(Complex num)
            {
                var context = MathS.Settings.DecimalPrecisionContext;
                if (num is Real { EDecimal: var real } asReal)
                    return Real.CreateAtScale(SinAndCosOfAReal(asReal, real, context).Sin, real);
                // Off the real line a part past the reach is the infinity it was, as for Exp.
                num = WithinTheSpecialFunctionsReach(num);
                // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,cf15f2e5cc49cef1
                var (re, im) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);
                var (sinh, cosh) = SinhAndCosh(im, context);
                // Only sin(re) and cos(re) cancel, each a residual of re as it is on the real line, and each part
                // is one of them times sinh(im) or cosh(im): sin(pi + 1e-60 i) is -1e-60 i, and was 0.
                var (sinOfRe, cosOfRe) = SinAndCosOfAReal(num.RealPart, re, context);
                var reScale = PeriodicResidualScale(num.RealPart, re, context);
                // Past the exponents cosh(im) is +oo, and sinh(im) the infinity of its sign.
                if (cosh.IsInfinity())
                    return Complex.Create(TimesAHyperbolicPastTheExponents(sinOfRe, reScale, negative: false, im, context),
                                          TimesAHyperbolicPastTheExponents(cosOfRe, reScale, negative: im.IsNegative, im, context));
                var readsResiduals = MathS.Settings.DowncastingEnabled.Value;
                return Complex.CreateAtScales(
                    TimesAHyperbolic(sinOfRe, reScale, readsResiduals, cosh, context),
                    TimesAHyperbolic(cosOfRe, reScale, readsResiduals, sinh, context),
                    reScale.Multiply(cosh, context), reScale.Multiply(sinh.Abs(), context));
            }

            /// <summary>Calculates the exact value of secant of num</summary>
            /// <remarks>
            /// Where <c>cos</c> is past the exponents, its reciprocal is below them and 0, as <c>e^(-10^6)</c> is: a
            /// quotient by an infinity off the real line is NaN, and <c>sec(1 + 10^6 i)</c> was.
            /// https://github.com/asc-community/AngouriMath/issues/2698
            /// </remarks>
            public static Complex Secant(Complex num)
                => Reciprocal(Cos(num));

            /// <summary>Calculates the exact value of cosecant of num</summary>
            /// <remarks>As for <see cref="Secant(Complex)"/>: <c>csc(10^6 i)</c> is 0, and was NaN.</remarks>
            public static Complex Cosecant(Complex num)
                => Reciprocal(Sin(num));

            /// <summary><c>1 / value</c>, which is 0 where a part of <paramref name="value"/> is infinite and none is NaN.</summary>
            private static Complex Reciprocal(Complex value)
            {
                var (re, im) = (value.RealPart.EDecimal, value.ImaginaryPart.EDecimal);
                return (re.IsInfinity() || im.IsInfinity()) && !re.IsNaN() && !im.IsNaN() ? Integer.Zero : 1 / value;
            }

            /// <summary>
            /// sec(x) = value
            /// 1 / cos(x) = value
            /// 1 / value = cos(x)
            /// x = arccos(1 / value)
            /// </summary>
            /// <remarks>
            /// <c>1 / value</c> is taken without the downcasting, which near 1 rounded the part of it that the arccosine
            /// reads: <c>1 / (1 + 10^(-70) sqrt(3) i)</c> is <c>1 - 3 10^(-140) - 1.7 10^(-70) i</c>, its real part was 1
            /// even at 260 digits, and <c>arcsec(1 + 10^(-70) sqrt(3) i)</c> was <c>arccos</c> of the conjugate, wrong past
            /// its 85th digit. https://github.com/asc-community/AngouriMath/issues/3045
            /// </remarks>
            public static Complex Arcsecant(Complex num)
                => Arccos(ReciprocalUnrounded(num));

            /// <summary>
            /// csc(x) = value
            /// 1 / sin(x) = value
            /// 1 / value = sin(x)
            /// x = arcsin(1 / value)
            /// </summary>
            /// <remarks>As <see cref="Arcsecant"/> takes <c>1 / value</c>.</remarks>
            public static Complex Arccosecant(Complex num)
                => Arcsin(ReciprocalUnrounded(num));

            // Exact where num is, and a Real where it is real: the arcsine and arccosine of a Complex that is not a Real
            // take the logarithmic form, which is NaN at their branch points 1 and -1.
            private static Complex ReciprocalUnrounded(Complex num)
            {
                if (num.IsExact)
                    return 1 / num;
                Complex reciprocal;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                    reciprocal = 1 / num;
                return Complex.CreateUnrounded(reciprocal.RealPart.EDecimal, reciprocal.ImaginaryPart.EDecimal);
            }

            /// <summary>
            /// Defines the Signum function on complex numbers
            /// Which is z / |z|
            /// </summary>
            /// <param name="num">Number to find Signum of</param>
            /// <returns>
            /// A complex signum value for a non-zero argument,
            /// 0 otherwise
            /// </returns>
            public static Complex Signum(Complex num)
            {
                if (num.IsZero)
                    return Integer.Zero;
                // Each part over the modulus as it is where Abs rounds it onto a rational it is not, which a division by
                // it would do again: sgn(3/4 + 10^(-30) i) had an imaginary part of 4/3 10^(-30), over a modulus of 3/4.
                // https://github.com/asc-community/AngouriMath/issues/3041
                var abs = num.Abs();
                var modulus = num.ModulusAtTheWorkingDigits();
                if (abs.EDecimal.CompareTo(modulus) == 0)
                    return num / abs;
                var context = MathS.Settings.DecimalPrecisionContext;
                return Complex.CreateAtScales(num.RealPart.EDecimal.Divide(modulus, context), num.ImaginaryPart.EDecimal.Divide(modulus, context),
                    EDecimal.Zero, EDecimal.Zero);
            }

            /// <summary>
            /// Complex absolute value
            /// </summary>
            public static Real Abs(Complex num)
                => num.Abs();

            /// <summary>Calculates the exact value of cosine of num</summary>
            public static Complex Cos(Complex num)
            {
                var context = MathS.Settings.DecimalPrecisionContext;
                if (num is Real { EDecimal: var real } asReal)
                    return Real.CreateAtScale(SinAndCosOfAReal(asReal, real, context).Cos, real);
                // Off the real line a part past the reach is the infinity it was, as for Exp.
                num = WithinTheSpecialFunctionsReach(num);
                // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,cf15f2e5cc49cef1
                var (re, im) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);
                var (sinh, cosh) = SinhAndCosh(im, context);
                // As for Sin: cos(pi/2 + 1e-60 i) is -1e-60 i, and was 0.
                var (sinOfRe, cosOfRe) = SinAndCosOfAReal(num.RealPart, re, context);
                var reScale = PeriodicResidualScale(num.RealPart, re, context);
                if (cosh.IsInfinity())
                    return Complex.Create(TimesAHyperbolicPastTheExponents(cosOfRe, reScale, negative: false, im, context),
                                          TimesAHyperbolicPastTheExponents(sinOfRe, reScale, negative: !im.IsNegative, im, context));
                var readsResiduals = MathS.Settings.DowncastingEnabled.Value;
                return Complex.CreateAtScales(
                    TimesAHyperbolic(cosOfRe, reScale, readsResiduals, cosh, context),
                    -TimesAHyperbolic(sinOfRe, reScale, readsResiduals, sinh, context),
                    reScale.Multiply(cosh, context), reScale.Multiply(sinh.Abs(), context));
            }

            /// <summary>Calculates the exact value of tangent of num</summary>
            public static Complex Tan(Complex num)
            {
                var context = MathS.Settings.DecimalPrecisionContext;
                if (num is Real { EDecimal: var real } asReal)
                {
                    var (sinOfReal, cosOfReal) = SinAndCosOfAReal(asReal, real, context);
                    // A cosine that is a residual of the argument is 0, as cos reads it: tan of pi/2 to the working digits,
                    // which tanh(pi/2 i) is, was 1.1E+101. https://github.com/asc-community/AngouriMath/issues/2701
                    return Real.CreateAtScale(IsAResidualOfItsArgument(cosOfReal, PeriodicResidualScale(asReal, real, context), MathS.Settings.DowncastingEnabled)
                        ? EDecimal.NaN : sinOfReal.Divide(cosOfReal, context), real);
                }
                // Off the real line a part past the reach is the infinity it was, as for Exp.
                num = WithinTheSpecialFunctionsReach(num);
                // tan z = (sin x cos x + i sinh y cosh y) / (cos^2 x + sinh^2 y), and past |y| = 4, divided through by cosh^2 y,
                // (sin x cos x sech^2 y + i tanh y) / (cos^2 x sech^2 y + tanh^2 y), which past the exponents is i sgn y.
                // Nothing in it cancels but sin x or cos x, which is 0 where it is a residual of x, as for sin and cos, and
                // tan(1e-60 (1 + i)) is 1e-60 (1 + i). Its denominator was cos 2x + cosh 2y, of which cos 2x is -1 at a pole,
                // so near one it was the residual of that sum: tan(pi/2 + 10^(-60) i), which is 10^60 i, was -oo + oo i,
                // and tanh(10^(-60) + pi/2 i) with it. https://github.com/asc-community/AngouriMath/issues/2701
                var (x, y) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);
                // Within |y| <= 4 with ten digits more, rounded once, as the parts were to the last digit before: each
                // of the products and the quotient rounds. Past it the exponentials take the context's exponents, past
                // which cosh y is infinite, and the parts are as near 1 and 0 as the last digit tells.
                var small = y.Abs().LessThanOrEquals(4);
                var work = small ? Working(context, 10) : context.Value;
                var (sinOfX, cosOfX) = SinAndCosOfAReal(num.RealPart, x, work);
                var xScale = PeriodicResidualScale(num.RealPart, x, context);
                var readsResiduals = MathS.Settings.DowncastingEnabled.Value;
                if (IsAResidualOfItsArgument(sinOfX, xScale, readsResiduals))
                    sinOfX = EDecimal.Zero;
                if (IsAResidualOfItsArgument(cosOfX, xScale, readsResiduals))
                    cosOfX = EDecimal.Zero;
                var sinCos = sinOfX.Multiply(cosOfX, work);
                var cosSquared = cosOfX.Multiply(cosOfX, work);
                var (sinh, cosh) = SinhAndCosh(y, work);
                if (small)
                {
                    var D = cosSquared.Add(sinh.Multiply(sinh, work), work);
                    return Complex.CreateAtScales(sinCos.Divide(D, work).RoundToPrecision(context),
                        sinh.Multiply(cosh, work).Divide(D, work).RoundToPrecision(context), EDecimal.Zero, EDecimal.Zero);
                }
                else
                {
                    var tanh = y.Tanh(context);
                    var sech = cosh.IsFinite ? EDecimal.One.Divide(cosh, context) : EDecimal.Zero;
                    var sechSquared = sech.Multiply(sech, context);
                    var D = cosSquared.Multiply(sechSquared, context).Add(tanh.Multiply(tanh, context), context);
                    return Complex.CreateAtScales(sinCos.Multiply(sechSquared, context).Divide(D, context), tanh.Divide(D, context), EDecimal.Zero, EDecimal.Zero);
                }
            }

            /// <summary>Calculates the exact value of cotangent of num</summary>
            /// <remarks>
            /// <c>cos x/sin x</c> on the real line, a residual of <c>cos x</c>, which is known to <c>|x|</c> times the working
            /// digits as on the real line everywhere; and off it
            /// <c>(sin x cos x sech^2 y - i tanh y)/(sin^2 x sech^2 y + tanh^2 y)</c>, which neither cancels nor overflows. It
            /// was <c>1/tan z</c> made 0 wherever both parts were below <c>1e-16</c>, so <c>cot(pi/2 + 10^(-20))</c>, about
            /// <c>-10^(-20)</c>, was 0. https://github.com/asc-community/AngouriMath/issues/1944
            /// </remarks>
            public static Complex Cotan(Complex num)
            {
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var (x, y) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);
                if (!x.IsFinite || !y.IsFinite)
                    return Integer.One / Tan(num);
                (EDecimal Sin, EDecimal Cos)? ofAReal = null;
                if (num is Real asReal)
                    ofAReal = SinAndCosOfAReal(asReal, x, context);
                else
                {
                    // Off the real line a part past the reach is the infinity it was, as for Exp.
                    num = WithinTheSpecialFunctionsReach(num);
                    (x, y) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);
                    if (!x.IsFinite || !y.IsFinite)
                        return Integer.One / Tan(num);
                }
                var (sin, cos) = ofAReal ?? SinAndCosOfAReal(num.RealPart, x, context);
                // sin x is a residual of x as on the real line, and 0 at a pole: cot of pi to the working digits is NaN.
                if (y.IsZero)
                    return Real.CreateAtScale(sin, x).IsZero ? Integer.One / Tan(num)
                        : Real.CreateAtScale(cos.Divide(sin, context), x.Abs().Divide(sin.Abs(), context));
                // Off the real line a sine or a cosine that is a residual of x is 0, as for sin and cos: the real part of
                // cot(pi + 10^(-30) i), which is -10^30 i, was pi's residual over tanh^2(10^(-30)), 1.8E-41, above the
                // tolerance of a number near 0 and below that of its scale. https://github.com/asc-community/AngouriMath/issues/2701
                var xScale = PeriodicResidualScale(num.RealPart, x, context);
                var readsResiduals = MathS.Settings.DowncastingEnabled.Value;
                if (IsAResidualOfItsArgument(sin, xScale, readsResiduals))
                    sin = EDecimal.Zero;
                if (IsAResidualOfItsArgument(cos, xScale, readsResiduals))
                    cos = EDecimal.Zero;
                var (sinh, cosh) = SinhAndCosh(y, context);
                // Past the context's exponents cosh y is infinite, tanh y its sign and sech y 0: cot(1 - 3000 i) is i.
                var (tanh, sech) = cosh.IsFinite
                    ? (sinh.Divide(cosh, context), EDecimal.One.Divide(cosh, context))
                    : (EDecimal.FromInt32(y.Sign), EDecimal.Zero);
                var sechSquared = sech.Multiply(sech, context);
                var denominator = sin.Multiply(sin, context).Multiply(sechSquared, context).Add(tanh.Multiply(tanh, context), context);
                if (denominator.IsZero)
                    return Integer.One / Tan(num);
                var re = sin.Multiply(cos, context).Multiply(sechSquared, context).Divide(denominator, context);
                var im = tanh.Negate().Divide(denominator, context);
                // sin x cos x is a residual of x through whichever of the two is small.
                var reScale = xScale.Multiply(sin.Abs().Add(cos.Abs(), context), context).Multiply(sechSquared, context).Divide(denominator, context);
                return Complex.CreateAtScales(re, im, reScale, EDecimal.Zero);
            }

            // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,cf15f2e5cc49cef1

            // This method for the inverse complex sine (and cosine) is described in Hull, Fairgrieve,
            // and Tang, "Implementing the Complex Arcsine and Arccosine Functions Using Exception Handling",
            // ACM Transactions on Mathematical Software (1997)
            // (https://www.researchgate.net/profile/Ping_Tang3/publication/220493330_Implementing_the_Complex_Arcsine_and_Arccosine_Functions_Using_Exception_Handling/links/55b244b208ae9289a085245d.pdf)

            // First, the basics: start with sin(w) = (e^{iw} - e^{-iw}) / (2i) = z. Here z is the input
            // and w is the output. To solve for w, define t = e^{i w} and multiply through by t to
            // get the quadratic equation t^2 - 2 i z t - 1 = 0. The solution is t = i z + sqrt(1 - z^2), so
            //   w = arcsin(z) = - i log( i z + sqrt(1 - z^2) )
            // Decompose z = x + i y, multiply out i z + sqrt(1 - z^2), use log(s) = |s| + i arg(s), and do a
            // bunch of algebra to get the components of w = arcsin(z) = u + i v
            //   u = arcsin(beta)  v = sign(y) log(alpha + sqrt(alpha^2 - 1))
            // where
            //   alpha = (rho + sigma) / 2      beta = (rho - sigma) / 2
            //   rho = sqrt((x + 1)^2 + y^2)    sigma = sqrt((x - 1)^2 + y^2)
            // These formulas appear in DLMF section 4.23. (http://dlmf.nist.gov/4.23), along with the analogous
            //   arccos(w) = arccos(beta) - i sign(y) log(alpha + sqrt(alpha^2 - 1))
            // So alpha and beta together give us arcsin(w) and arccos(w).

            // Neither part is taken from beta itself, which is a difference of two moduli of the argument's size, nor
            // v from alpha^2 - 1: past 10^(working digits) every digit of rho - sigma cancelled and arcsin(10^200) was 0,
            // and arcsin(beta) near beta = 1 keeps half the digits beta has. With alpha - |x| and alpha - 1 written as
            // sums of like signs, as Hull, Fairgrieve and Tang do,
            //   arcsin(beta) = arctan(|x| / sqrt(alpha^2 - x^2)) sgn x,  arccos(beta) = arctan2(sqrt(alpha^2 - x^2), x),
            //   v = sgn(y) ln(1 + (alpha - 1) + sqrt((alpha - 1)(alpha + 1))),
            // and nothing cancels but the logarithm near 1, for which the caller takes the digits.
            // https://github.com/asc-community/AngouriMath/issues/2675
            static (EDecimal Re, EDecimal V) ArcSinCosInner(Complex num, EContext context, bool cosine)
            {
                var (x, y) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);
                var (ax, ay) = (x.Abs(), y.Abs());
                var axp1 = ax.Increment();
                var rho = Hypot(axp1, ay, context);
                var sigma = Hypot(ax.Decrement(), ay, context);
                var alpha = rho.Add(sigma, context).Divide(2, context);
                var ySquared = ay.Multiply(ay, context);
                // rho - (|x| + 1) is y^2 / (rho + |x| + 1), and sigma - | |x| - 1 | is y^2 / (sigma + | |x| - 1 |).
                var rhoPast = ySquared.Divide(rho.Add(axp1, context), context);
                EDecimal alphaPastX, alphaPastOne;
                if (ax.CompareTo(EDecimal.One) <= 0)
                {
                    var oneLessX = EDecimal.One.Subtract(ax, context);
                    alphaPastX = rhoPast.Add(sigma, context).Add(oneLessX, context).Divide(2, context);
                    alphaPastOne = rhoPast.Add(ySquared.Divide(sigma.Add(oneLessX, context), context), context).Divide(2, context);
                }
                else
                {
                    var xLessOne = ax.Decrement();
                    alphaPastX = rhoPast.Add(ySquared.Divide(sigma.Add(xLessOne, context), context), context).Divide(2, context);
                    alphaPastOne = rhoPast.Add(sigma, context).Add(xLessOne, context).Divide(2, context);
                }
                var root = alphaPastX.Multiply(alpha.Add(ax, context), context).SqrtByIntegerRoot(context);
                var halfPi = InternalAMExtensions.ConstantCache.Lookup(context).HalfPi;
                EDecimal re;
                if (!cosine)
                {
                    var angle = root.IsZero ? halfPi : ax.Divide(root, context).Arctan(context);
                    re = x.IsNegative ? angle.Negate() : angle;
                }
                else
                {
                    var angle = ax.IsZero ? halfPi : root.Divide(ax, context).Arctan(context);
                    re = x.IsNegative ? InternalAMExtensions.ConstantCache.Lookup(context).Pi.Subtract(angle, context) : angle;
                }
                var v = alphaPastOne.Add(alphaPastOne.Multiply(alpha.Increment(), context).SqrtByIntegerRoot(context), context)
                    .Increment().NaturalLogarithm(context);
                return (re, BelowTheCut(x, y) ? v.Negate() : v);
            }

            /// <summary>
            /// <c>e^(v + d) - e^v</c>, taken as <c>e^v (e^d - 1)</c> with the digits <c>e^d</c> has in common with 1 and ten
            /// more, and rounded once: subtracting the two powers rounded lost every digit of <c>d</c> below the working
            /// ones, so <c>sinh(10^(-60))</c> was 0. Each part is a residual against <c>|e^(v + d)| + |e^v|</c> less the
            /// digits taken in addition, so <c>sinh(pi i)</c>, whose <c>e^(2 pi i) - 1</c> is only rounding, is still 0.
            /// https://github.com/asc-community/AngouriMath/issues/2074
            /// </summary>
            internal static Complex ExpDifference(Complex v, Complex d)
            {
                if (d.IsZero)
                    return Integer.Zero;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var (x, y) = (d.RealPart.EDecimal, d.ImaginaryPart.EDecimal);
                // Past the exponents e^d is the whole of e^d - 1, or nothing beside the 1, to every working digit;
                // and taken in the working context, which has no exponent range, it was worked out through a power
                // of e as large as d: sinh(exp(10000)) took 38 seconds to be +oo.
                // https://github.com/asc-community/AngouriMath/issues/2668
                if (InternalAMExtensions.PastTheExponents(x, context) is { } past)
                    return past.IsZero ? -Exp(v) : Exp(v + d);
                // A d too small for the digits taken below is summed as its series instead: e^d - 1 worked out as e^d and
                // less 1 keeps d only with as many digits below 1 as d has, which are capped at a thousand, so
                // sinh(10^(-50000)) and tanh(10^(-50000)) were 0, and coth and csch there NaN.
                // https://github.com/asc-community/AngouriMath/issues/2873
                var series = PastTheDigitsTaken(x, y, context);
                var extra = series ? 10 : 10 + DigitsBelowOne(x, y);
                var work = Working(context, extra);
                // A factor of either power that is a residual of its argument is 0, as Exp reads it: with the downcasting
                // off, e^(2000 + pi i)'s sine was pi's residual times e^2000, and sinh(1000 + pi/2 i), which is i cosh(1000),
                // had a real part of -8.8E+332. https://github.com/asc-community/AngouriMath/issues/2700
                var readsResiduals = MathS.Settings.DowncastingEnabled.Value;
                Complex power, lower, product;
                // With the downcasting off: e^(-10^(-60)) is within it of 1 and was the integer 1 there.
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(work))
                {
                    // An exact d as it is: written out as decimals, 2 * 10^100 i was past the working digits, whose
                    // exponential has no value, and sinh(10^100 i) was NaN where it is i sin(10^100).
                    // https://github.com/asc-community/AngouriMath/issues/2685
                    lower = Exp(v, readsResiduals);
                    if (series)
                    {
                        // power is e^d - 1 here, not e^d.
                        power = ExpMinusOneOfTiny(x, y, work);
                        product = lower * power;
                    }
                    else
                    {
                        power = Exp(d.IsExact ? d : Complex.Create(x, y), readsResiduals);
                        product = lower * Complex.CreateAtScales(power.RealPart.EDecimal.Subtract(EDecimal.One, work), power.ImaginaryPart.EDecimal, EDecimal.Zero, EDecimal.Zero);
                    }
                }
                // Each sum rounded: taken exactly, 1 added to e^(10^7) was an integer of four million digits, and
                // tanh(10^7) did not return. https://github.com/asc-community/AngouriMath/issues/2563
                // Each part against what it is a sum of: only Re(e^d) - 1 cancels, at the size of |Re(e^d)| + 1, and each
                // part of the product takes it through one part of e^v and Im(e^d) through the other. Against one scale
                // for both, Im(e^(-200 + 2 i) - 1), 1.3E-87, was read against the 1 and dropped, and tanh(-100 + i), whose
                // quotient takes it once from each side, had half its imaginary part.
                // https://github.com/asc-community/AngouriMath/issues/2701
                var (lowerRe, lowerIm) = (lower.RealPart.EDecimal.Abs(), lower.ImaginaryPart.EDecimal.Abs());
                // The series cancels nothing, so each of its parts is the size it is a sum of.
                var cancelled = series ? power.RealPart.EDecimal.Abs() : power.RealPart.EDecimal.Abs().Add(EDecimal.One, work);
                var powerIm = power.ImaginaryPart.EDecimal.Abs();
                EDecimal Scale(EDecimal withTheOne, EDecimal withTheSine)
                    => withTheOne.Multiply(cancelled, work).Add(withTheSine.Multiply(powerIm, work), work).ScaleByPowerOfTen(-extra);
                return Complex.CreateAtScales(product.RealPart.EDecimal.RoundToPrecision(context), product.ImaginaryPart.EDecimal.RoundToPrecision(context),
                    Scale(lowerRe, lowerIm), Scale(lowerIm, lowerRe));
            }

            /// <summary>
            /// Whether both parts of <c>d = x + i y</c> are below <c>10^(-k)</c>, with <c>k</c> the working digits and ten
            /// more, or a thousand where that is less: past those digits <see cref="DigitsBelowOne"/> stops taking more.
            /// </summary>
            private static bool PastTheDigitsTaken(EDecimal x, EDecimal y, EContext context)
            {
                var digits = Math.Min(context.Precision.ToInt32Checked() + 10, 1000);
                var bound = EDecimal.Create(EInteger.One, EInteger.FromInt32(-digits));
                return x.IsFinite && y.IsFinite && x.Abs().CompareTo(bound) < 0 && y.Abs().CompareTo(bound) < 0;
            }

            /// <summary>
            /// <c>e^d - 1</c> for a nonzero <c>d = x + i y</c> that <see cref="PastTheDigitsTaken"/> admits, as the series
            /// <c>d + d^2/2 + d^3/6 + ...</c>, summed a part at a time until a term is below each part's last digit. Each
            /// term is the one before times <c>d/n</c>, under <c>10^(-110)</c> at the default hundred digits, so that is
            /// the second or the third.
            /// </summary>
            private static Complex ExpMinusOneOfTiny(EDecimal x, EDecimal y, EContext work)
            {
                var (re, im, termRe, termIm) = (x, y, x, y);
                var digits = work.Precision.ToInt32Checked() + 1;
                for (var n = 2; n < 10000; n++)
                {
                    (termRe, termIm) = (termRe.Multiply(x, work).Subtract(termIm.Multiply(y, work), work).Divide(n, work),
                                        termRe.Multiply(y, work).Add(termIm.Multiply(x, work), work).Divide(n, work));
                    re = re.Add(termRe, work);
                    im = im.Add(termIm, work);
                    if (BelowTheLastDigit(termRe, re) && BelowTheLastDigit(termIm, im))
                        break;
                }
                return Complex.Create(re, im);
                bool BelowTheLastDigit(EDecimal term, EDecimal sum)
                    => term.IsZero || term.Abs().CompareTo(sum.Abs().ScaleByPowerOfTen(-digits)) < 0;
            }

            /// <summary>
            /// The digits below 1 of the smaller nonzero part of <c>x + i y</c>, which the inverse trigonometric
            /// functions' formulas cancel: <c>arctan(1 + 10^(-60) i)</c> is a difference of two logarithms near
            /// <c>ln 2/2</c> that agree to 60 digits. At most 1000, past which a part is left to its scale.
            /// </summary>
            private static int DigitsBelowOne(EDecimal x, EDecimal y)
            {
                var below = 0;
                foreach (var part in new[] { x, y })
                    if (part.IsFinite && !part.IsZero && part.Abs().CompareTo(EDecimal.One) < 0)
                        below = Math.Max(below, -(part.Exponent + part.UnsignedMantissa.GetDigitCountAsEInteger()).ToInt32Checked());
                return Math.Min(below, 1000);
            }

            /// <summary>
            /// Whether <c>arcsin</c> and <c>arccos</c> at <c>x + i y</c> take the value from below the real line: off it,
            /// where <c>y</c> is negative, and on it, on the cut past 1. On the cut below -1 the value is the one from
            /// above. That is counter-clockwise continuity, as SymPy, mpmath and Mathematica take it, and what
            /// <c>-i ln(i z + sqrt(1 - z^2))</c> gives with the principal logarithm and root: <c>arcsin(-5/2)</c> is
            /// <c>-pi/2 + 1.5668i</c> and <c>arcsin(5/2)</c> is <c>pi/2 - 1.5668i</c>, and <c>arcsin</c> is odd on its cut.
            /// Both halves used to be read from below, so <c>arcsin(-5/2)</c> was <c>-pi/2 - 1.5668i</c>, and the
            /// derivative <c>1 / sqrt(1 - x^2)</c>, the series and the integrator's antiderivatives, which all read the
            /// arcsine this way, disagreed with its value on <c>(-oo, -1)</c>.
            /// https://github.com/asc-community/AngouriMath/issues/2781
            /// </summary>
            private static bool BelowTheCut(EDecimal x, EDecimal y)
                => y.IsZero ? !x.IsNegative : y.IsNegative;

            /// <summary>
            /// <c>arcsin</c> or <c>arccos</c> of a non-real number from <see cref="ArcSinCosInner"/>, taken with the digits
            /// its <c>rho - sigma</c> and <c>alpha^2 - 1</c> cancel, twice those of the smaller part, and ten more, and
            /// each part a residual only against <c>alpha</c> less those digits: <c>arcsin(10^(-60) (1 + i))</c> was 0,
            /// and the imaginary part of <c>arcsin(1/2 + 10^(-60) i)</c> was dropped.
            /// https://github.com/asc-community/AngouriMath/issues/1944
            /// </summary>
            private static Complex ArcSinOrCos(Complex num, EContext context, bool cosine)
            {
                var (x, y) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);
                if (x.IsNaN() || y.IsNaN())
                    return Real.NaN;
                // An infinite part leaves v infinite, and the real part the limit along the direction it goes off in,
                // the diagonal where both parts are, as Arctan2 reads two infinities: arcsin(-oo) is -pi/2 - oo i, and
                // arcsin(+oo i) is +oo i. https://github.com/asc-community/AngouriMath/issues/2675
                if (!x.IsFinite || !y.IsFinite)
                {
                    var consts = InternalAMExtensions.ConstantCache.Lookup(context);
                    var turn = !y.IsFinite ? (!x.IsFinite ? consts.QuarterPi : EDecimal.Zero) : consts.HalfPi;
                    var real = cosine ? (x.IsNegative ? consts.Pi.Subtract(consts.HalfPi.Subtract(turn, context), context) : consts.HalfPi.Subtract(turn, context))
                        : (x.IsNegative ? turn.Negate() : turn);
                    var infinity = BelowTheCut(x, y) != cosine ? EDecimal.NegativeInfinity : EDecimal.PositiveInfinity;
                    return Complex.Create(real, infinity);
                }
                var work = Working(context, 10 + 2 * DigitsBelowOne(x, y));
                var (re, v) = ArcSinCosInner(num, work, cosine);
                var im = cosine ? v.Negate() : v;
                // Neither part cancels, so neither is a residual: arcsin(10^100) has the imaginary part -230.95, which
                // against alpha, 10^100, was. https://github.com/asc-community/AngouriMath/issues/2675
                return Complex.CreateAtScales(re.RoundToPrecision(context), im.RoundToPrecision(context), EDecimal.Zero, EDecimal.Zero);
            }

            /// <summary>Calculates the exact value of arcsine of num</summary>
            public static Complex Arcsin(Complex num)
            {
                var context = MathS.Settings.DecimalPrecisionContext;
                if (num is Real { EDecimal: var real } && !(real.GreaterThan(EDecimal.One) || real.LessThan(-EDecimal.One)))
                    return Real.CreateAtScale(real.Arcsin(context), real);
                return ArcSinOrCos(num, context, cosine: false);
            }

            /// <summary>Calculates the exact value of arccosine of num</summary>
            public static Complex Arccos(Complex num)
            {
                var context = MathS.Settings.DecimalPrecisionContext;
                if (num is Real { EDecimal: var real } && !(real.GreaterThan(EDecimal.One) || real.LessThan(-EDecimal.One)))
                    return Real.CreateAtScale(real.Acos(context), real);
                return ArcSinOrCos(num, context, cosine: true);
            }

            /// <summary>Calculates the exact value of arctangent of num</summary>
            public static Complex Arctan(Complex num)
            {
                var context = MathS.Settings.DecimalPrecisionContext;
                if (num is Real { EDecimal: var real })
                    return Real.CreateAtScale(real.Arctan(context), real);
                // From https://source.dot.net/#System.Runtime.Numerics/System/Numerics/Complex.cs,cf15f2e5cc49cef1
                var one = Integer.One;
                var two = Integer.Create(2);
                var i = Complex.ImaginaryOne;
                var (x, y) = (num.RealPart.EDecimal, num.ImaginaryPart.EDecimal);
                if (x.IsZero && y.Abs().CompareTo(EDecimal.One) == 0)
                    return i / two * (Ln(one - i * num) - Ln(one + i * num));
                // i/2 (ln(1 - i z) - ln(1 + i z)), the two logarithms taken with the digits they agree to and ten more,
                // and the real part a residual only against the arguments it is the difference of less those digits:
                // arctan(1 + 10^(-60) i) has the imaginary part 5e-61, and arctan(10^(-60) (1 + i)) kept 40 of its digits
                // and no imaginary part. https://github.com/asc-community/AngouriMath/issues/1944
                EContext ctx = context;
                var work = Working(ctx, 10 + DigitsBelowOne(x, y));
                Complex minus, plus;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(work))
                    (minus, plus) = (Ln(one - i * num), Ln(one + i * num));
                var (a, b) = ((Re: minus.RealPart.EDecimal, Im: minus.ImaginaryPart.EDecimal), (Re: plus.RealPart.EDecimal, Im: plus.ImaginaryPart.EDecimal));
                // i/2 (a - b) = (b.Im - a.Im)/2 + i (a.Re - b.Re)/2
                var re = b.Im.Subtract(a.Im, work).Divide(2, work);
                var beyond = ctx.Precision.ToInt32Checked() - work.Precision.ToInt32Checked();
                var reScale = a.Im.Abs().Add(b.Im.Abs(), work).Divide(2, work).ScaleByPowerOfTen(beyond);
                // The imaginary part is (ln |1 - i z| - ln |1 + i z|)/2, which far out is a difference of two logarithms of
                // about ln |z| that leaves 1/|z|: arctan(3 * 10^64 i) has the imaginary part 3.3e-65, which against
                // ln(3 * 10^64) was a residual and was dropped. Taken as ln(1 + t)/4 with the exact
                // t = 4y / (x^2 + (1 - y)^2), it cancels nothing, and is 0 only where y is.
                // https://github.com/asc-community/AngouriMath/issues/2814
                if (x.IsFinite && y.IsFinite)
                    return Complex.CreateAtScales(re.RoundToPrecision(ctx), ArctanImaginaryPart(x, y, work).RoundToPrecision(ctx), reScale, EDecimal.Zero);
                var im = a.Re.Subtract(b.Re, work).Divide(2, work);
                var imScale = a.Re.Abs().Add(b.Re.Abs(), work).Divide(2, work).ScaleByPowerOfTen(beyond);
                return Complex.CreateAtScales(re.RoundToPrecision(ctx), im.RoundToPrecision(ctx), reScale, imScale);
            }

            /// <summary>
            /// <c>Im arctan(x + i y) = ln((x^2 + (1 + y)^2) / (x^2 + (1 - y)^2)) / 4</c>, from the two sums of squares, which
            /// are exact, and near 1 from <c>ln(1 + t)</c> with <c>t = 4y / (x^2 + (1 - y)^2)</c>, at the digits <c>t</c>
            /// is below 1 more, so that a quotient within <c>10^(-k)</c> of 1 keeps its <c>k</c> digits.
            /// </summary>
            private static EDecimal ArctanImaginaryPart(EDecimal x, EDecimal y, EContext work)
            {
                if (y.IsZero)
                    return EDecimal.Zero;
                var squareOfX = x.Multiply(x);
                var oneLess = EDecimal.One.Subtract(y);
                var below = squareOfX.Add(oneLess.Multiply(oneLess));
                var t = y.Multiply(4).Divide(below, work);
                if (t.Abs().CompareTo(aHalf) >= 0)
                {
                    var onePlus = EDecimal.One.Add(y);
                    return squareOfX.Add(onePlus.Multiply(onePlus)).Divide(below, work).NaturalLogarithm(work).Divide(4, work);
                }
                var digitsBelowOne = -(t.Exponent.ToInt64Unchecked() + t.UnsignedMantissa.GetDigitCountAsEInteger().ToInt64Unchecked());
                // Past the working digits ln(1 + t) is t, the next term t^2/2 being below them.
                if (digitsBelowOne >= work.Precision.ToInt32Checked())
                    return t.Divide(4, work);
                return EDecimal.One.Add(t).NaturalLogarithm(Working(work, (int)digitsBelowOne + 2)).Divide(4, work);
            }
            [ConstantField] private static readonly EDecimal aHalf = EDecimal.FromString("0.5");

            /// <summary>Calculates the exact value of arccotangent of num</summary>
            public static Complex Arccotan(Complex num) => num == 0 ? MathS.DecimalConst.pi / 2 : Arctan(1 / num);

            // From https://github.com/eobermuhlner/big-math/blob/ba75e9a80f040224cfeef3c2ac06390179712443/ch.obermuhlner.math.big/src/main/java/ch/obermuhlner/math/big/BigComplexMath.java
            /// 
            /// <summary>
            /// Calculates the factorial of the specified <see cref="Complex"/>.
            /// 
            /// <para>This implementation uses
            /// <a href="https://en.wikipedia.org/wiki/Spouge%27s_approximation">Spouge's approximation</a>
            /// to calculate the factorial for non-integer values.</para>
            /// 
            /// <para>This involves calculating a series of constants that depend on the desired precision.
            /// Since this constant calculation is quite expensive (especially for higher precisions),
            /// the constants for a specific precision will be cached
            /// and subsequent calls to this method with the same precision will be much faster.</para>
            /// 
            /// <para>It is therefore recommended to do one call to this method with the standard precision of your application during the startup phase
            /// and to avoid calling it with many different precisions.</para>
            /// 
            /// <para>See: <a href="https://en.wikipedia.org/wiki/Factorial#Extension_of_factorial_to_non-integer_values_of_argument">Wikipedia: Factorial - Extension of factorial to non-integer values of argument</a></para>
            /// </summary>
            /// <param name="x">The <see cref="Complex"/></param>
            /// <returns>The factorial <see cref="Complex"/></returns>
            /// <seealso cref="InternalAMExtensions.Factorial(EDecimal, EContext)"/>
            /// <seealso cref="Gamma(Complex)"/>
            /// 
            public static Complex Factorial(Complex x)
            {
                if (!IsAnExactFactorialArgument(x))
                    x = WithinTheSpecialFunctionsReach(x);
                var mathContext = MathS.Settings.DecimalPrecisionContext.Value;
                switch (x)
                {
                    case Integer { EInteger: var value } when IsAnExactFactorialArgument(x):
                        return value.Factorial();
                    // Its distance from the pole taken exactly, which its decimal loses: (-1 + 10^-101)! was NaN.
                    // https://github.com/asc-community/AngouriMath/issues/2874
                    case Rational { ERational: var value } and not Integer when value.IsNegative:
                        return Real.CreateAtScaleNotOntoARational(InternalAMExtensions.FactorialOfANegativeFraction(value, mathContext), EDecimal.Zero);
                    // The gamma function has no zero, so its value is never a residual of a cancellation: (-61.5)!,
                    // about -4.8e-83, was 0. https://github.com/asc-community/AngouriMath/issues/1944
                    case Real { EDecimal: var value } real:
                        return OfAReal(real, value.Factorial(mathContext));
                }

                if (!mathContext.Precision.CanFitInInt32())
                    throw new CannotEvalException($"The precision of the {nameof(mathContext)} is outside the int32 range");
                // With no imaginary part it is a real number, and its poles are the real line's.
                if (x.ImaginaryPart.EDecimal.IsZero)
                    return OfAReal(x.RealPart, x.RealPart.EDecimal.Factorial(mathContext));

                var precision = mathContext.Precision.ToInt32Checked();
                if (NearTheRealLine(x, precision, mathContext) is { } nearTheRealLine)
                    return nearTheRealLine;
                var working = InternalAMExtensions.FactorialWorkingContext(precision);
                Complex result;
                // Twice the digits, and no bound on the exponent, which the caller's context put on
                // every intermediate: up the imaginary axis the value falls as e^(-pi |y|/2), and
                // near that context's floor (280i)! lost its imaginary part and (316i)! came out 1e-190,
                // where it is 8e-215. Left of zero the reflection formula, as on the real line.
                // https://github.com/asc-community/AngouriMath/issues/1614
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(working))
                    result = x.RealPart.EDecimal.IsNegative
                        ? Real.Create(InternalAMExtensions.ConstantCache.Lookup(working).Pi) * x
                            / (SinOfPiTimes(x, InternalAMExtensions.ConstantCache.Lookup(working).Pi) * SpougeFactorial(-x, precision))
                        : SpougeFactorial(x, precision);

                // Made outside the scope, under the caller's downcasting, and at scale 0, since the gamma function has
                // no zero: a part below the caller's exponents rounds to zero, which was kept as a decimal zero with
                // its sign, and (-151.5 + i)!, about 1e-265 in each part, printed as "0 - -0i".
                // https://github.com/asc-community/AngouriMath/issues/1944
                // Not onto a rational, which the factorial is only at a whole number: (10^(-50) (1 + i))!, about
                // 1 - 5.8 10^(-51) (1 + i), had the real part 1. https://github.com/asc-community/AngouriMath/issues/3016
                return Complex.CreateAtScalesNotOntoARational(result.RealPart.EDecimal.RoundToPrecision(mathContext),
                                        result.ImaginaryPart.EDecimal.RoundToPrecision(mathContext), EDecimal.Zero, EDecimal.Zero);

                // The factorial is a rational at a whole number only, and nowhere else is its value rounded onto one: there
                // its value is that part and no rounding, and (10^(-50) sqrt(3))!, about 1 - 10^(-50), was 1. A decimal
                // argument is whole where it is written so. To go with the downcasting in v3:
                // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                // https://github.com/asc-community/AngouriMath/issues/3016
                static Real OfAReal(Real argument, EDecimal value)
                    => argument is Integer || argument is not Rational && argument.EDecimal.IsFinite && argument.EDecimal.IsInteger()
                        ? Real.CreateAtScale(value, EDecimal.Zero)
                        : Real.CreateAtScaleNotOntoARational(value, EDecimal.Zero);
            }

            /// <summary>
            /// <c>x!</c> for an <c>x = a + i b</c> with <c>b</c> below <c>10^(20 - precision)</c>, from the real line:
            /// <c>Gamma(1 + a) exp(i b psi(1 + a) - b^2 psi'(1 + a)/2 + ...)</c>, which is <c>a!</c> and
            /// <c>a! b psi(1 + a)</c> where <c>b^2 (psi(1 + a)^2 + |psi'(1 + a)|)</c> is below the working digits;
            /// otherwise, as near a pole, <see langword="null"/>.
            /// </summary>
            /// <remarks>
            /// Spouge's sum leaves an error near <c>10^(-2 precision)</c> of the value, which was all of an imaginary
            /// part's digits past it: <c>(10^(-150) (-pi - i))!</c>, about <c>1 + 5.8 10^(-151) i</c>, had forty of them.
            /// https://github.com/asc-community/AngouriMath/issues/3016
            /// </remarks>
            private static Complex? NearTheRealLine(Complex x, int precision, EContext context)
            {
                var (a, b) = (x.RealPart.EDecimal, x.ImaginaryPart.EDecimal);
                if (!a.IsFinite || !b.IsFinite || b.IsZero
                    || b.Abs().CompareTo(EDecimal.Create(EInteger.One, EInteger.FromInt32(20 - precision))) >= 0)
                    return null;
                var work = EContext.ForPrecision(precision + 20).WithRounding(ERounding.HalfEven).WithUnlimitedExponents();
                var factorial = a.Factorial(work);
                if (!factorial.IsFinite || factorial.IsZero)
                    return null;
                var shifted = a.Add(EDecimal.One, work);
                var psi = Polygamma(0, shifted, EDecimal.Zero, work).Re;
                var psiPrime = Polygamma(1, shifted, EDecimal.Zero, work).Re;
                if (!psi.IsFinite || !psiPrime.IsFinite)
                    return null;
                var rest = b.Multiply(b, work).Multiply(psi.Multiply(psi, work).Add(psiPrime.Abs(), work), work);
                if (rest.CompareTo(EDecimal.Create(EInteger.One, EInteger.FromInt32(-precision - 10))) >= 0)
                    return null;
                return Complex.CreateAtScalesNotOntoARational(factorial.RoundToPrecision(context),
                    factorial.Multiply(b, work).Multiply(psi, work).RoundToPrecision(context), EDecimal.Zero, EDecimal.Zero);
            }

            /// <summary>
            /// A whole <paramref name="x"/> from 0 to the int32 range, whose factorial is built exactly. Past it the exact
            /// factorial throws, and <c>gamma(10^10)</c> threw <c>InvalidNumberException</c>, where it is past the decimals'
            /// range and <c>+oo</c>: such an <paramref name="x"/> is taken as the decimal it is, as any other real.
            /// https://github.com/asc-community/AngouriMath/issues/2878
            /// </summary>
            private static bool IsAnExactFactorialArgument(Complex x)
                => x is Integer { EInteger: var n } && n.Sign >= 0 && n.CanFitInInt32();

            /// <summary>
            /// <c>sin(pi x)</c> as <c>(-1)^m sin(pi (x - m))</c>, with <c>m</c> the whole number nearest <c>Re x</c> taken out
            /// exactly, in the context in force. As <c>sin(pi x)</c> its real part was the sine of <c>pi m</c>'s rounding, about
            /// <c>10^-200</c> in the working digits, where near a pole on <c>Re x = m</c> it is 0 and the imaginary part
            /// <c>sinh(pi Im x)</c>: <c>gamma(10^-150 i)</c> had a real part of <c>-1.1e100</c>, where it is <c>-0.577</c>.
            /// https://github.com/asc-community/AngouriMath/issues/2874
            /// </summary>
            private static Complex SinOfPiTimes(Complex x, EDecimal pi)
            {
                var (fraction, odd) = AWholeNumberApart(x.RealPart, MathS.Settings.DecimalPrecisionContext);
                var sin = Sin(Real.Create(pi) * Complex.Create(fraction, x.ImaginaryPart.EDecimal));
                return odd ? -sin : sin;
            }

            /// <summary>
            /// <paramref name="x"/> less its nearest whole number, written out to <paramref name="context"/>'s digits, and
            /// whether that number is odd; exactly first for a rational, whose decimal near a whole number can be it.
            /// https://github.com/asc-community/AngouriMath/issues/2874
            /// </summary>
            internal static (EDecimal Fraction, bool Odd) AWholeNumberApart(Real x, EContext context)
                => x is Rational { ERational: var q }
                    ? InternalAMExtensions.AWholeNumberApart(q, context)
                    : InternalAMExtensions.AWholeNumberApart(x.EDecimal);

            /// <summary>
            /// <c>x!</c> by Spouge's approximation, for <c>Re x &gt;= 0</c>, in the working context
            /// in force, before any rounding back.
            /// https://en.wikipedia.org/wiki/Spouge%27s_approximation
            /// </summary>
            private static Complex SpougeFactorial(Complex x, int precision)
            {
                var a = precision * 13 / 10;
                var constants = InternalAMExtensions.GetSpougeFactorialConstants(a);
                var factor = Complex.Create(constants[0], 0);
                for (int k = 1; k < a; k++)
                    factor += constants[k] / (x + k);
                return Pow(x + a, x + 0.5m) * Exp(-x - a) * factor;
            }

            /// <summary>
            /// Calculates the gamma function of the specified <see cref="Complex"/>.
            /// 
            /// <para>This implementation uses {@link #factorial(ComplexNumber, MathContext)} internally,
            /// therefore the performance implications described there apply also for this method.</para>
            /// 
            /// <para>See: <a href="https://en.wikipedia.org/wiki/Gamma_function">Wikipedia: Gamma function</a></para>
            /// </summary>
            /// <param name="x">The <see cref="Complex"/></param>
            /// <returns>The gamma <see cref="Complex"/></returns>
            /// <seealso cref="InternalAMExtensions.Gamma(EDecimal, EContext)"/>
            /// <seealso cref="Factorial(Complex)"/>
            public static Complex Gamma(Complex x) => Factorial(PlusAWholeNumberExactly(x, EInteger.FromInt32(-1)));

            /// <summary>
            /// <c>z + k</c> with its real part exact, every digit of <paramref name="z"/>'s kept. Written out to the
            /// working digits, a sum near a pole of the gamma function is the pole, or as near it as the rounding: so the
            /// factorial's <c>sin(pi x)</c> was a sine of the rounding, and <c>gamma(10^-150 (pi + i))</c>, which is
            /// <c>(-1 + 10^-150 (pi + i))!</c>, was <c>-0.577 - 10^150 i</c> where it is <c>2.9e149 - 9.2e148 i</c>. The
            /// distance from the pole is what <see cref="AWholeNumberApart"/> then takes, exactly.
            /// https://github.com/asc-community/AngouriMath/issues/2874
            /// </summary>
            internal static Complex PlusAWholeNumberExactly(Complex z, EInteger k)
            {
                if (z is Rational || !z.RealPart.EDecimal.IsFinite || !z.ImaginaryPart.EDecimal.IsFinite)
                    return z + Integer.Create(k);
                return Complex.CreateUnrounded(z.RealPart.EDecimal.Add(EDecimal.FromEInteger(k)), z.ImaginaryPart.EDecimal);
            }

            /// <inheritdoc/>
            public override string ToString() => Stringize();
        }
    }
}