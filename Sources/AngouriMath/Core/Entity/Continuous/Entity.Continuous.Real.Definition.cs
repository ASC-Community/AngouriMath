//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {

        partial record Number
        {
            /// <summary>
            /// Represents a real number, such complex
            /// that its imaginary part equals 0
            /// </summary>
#pragma warning disable SealedOrAbstract // The only few exceptions: Complex, Real, Rational
            public partial record Real : Complex, System.IComparable<Real>
#pragma warning restore SealedOrAbstract // AMAnalyzer
            {
                /// <summary>
                /// Constructor does not downcast automatically. Use <see cref="Create(EDecimal)"/> for automatic downcasting.
                /// </summary>
                private protected Real(EDecimal @decimal) : base(null, null)
                {
                    storedDecimal = @decimal;
                    NoteAFlush(@decimal);
                }

                /// <summary>
                /// Whether a value made on this thread was flushed to zero by the decimals' exponent range, or saturated
                /// onto an infinity where <see cref="InternalAMExtensions.PastTheExponents"/> decided so: the flags
                /// <see cref="PastTheRange"/>, and <see cref="FlushedPositive"/> and <see cref="FlushedNegative"/> for the
                /// sign a flushed zero kept, and <see cref="SizeRecorded"/> where the size of the value is known, in
                /// <see cref="SizePastTheRange"/>. Read by <see cref="Entity.Evaled"/>, which marks the zero or the
                /// infinity, so that a function around it does not read it as the value: <c>arccotan(-exp(-3*10^5))</c>
                /// was <c>pi/2</c> where it is <c>-pi/2</c>.
                /// https://github.com/asc-community/AngouriMath/issues/2851
                /// To be removed with the decimals' range for v3:
                /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                /// </summary>
                internal static int ValuesPastTheRange { get => RangeRecord.Flags; set => RangeRecord.Flags = value; }

                /// <summary>
                /// The fields behind <see cref="ValuesPastTheRange"/> and <see cref="SizePastTheRange"/>, in a class with no
                /// static initialiser. The constructor of <see cref="Real"/> reads them, and as fields of <see cref="Real"/>
                /// they made it start the static initialiser of <see cref="Real"/>, and through it that of
                /// <see cref="Complex"/>, where the first number made was one of <see cref="Integer"/>'s constants. Under
                /// Mono, which WebAssembly runs on, <c>MathS.i</c> was then made of an <see cref="Integer.One"/> that was
                /// still null, and was 0.
                /// https://github.com/asc-community/AngouriMath/issues/3152
                /// </summary>
                private static class RangeRecord
                {
                    [System.ThreadStatic] internal static int Flags;
                    [System.ThreadStatic] internal static double Size;
                }

                internal const int PastTheRange = 1, FlushedPositive = 2, FlushedNegative = 4, SizeRecorded = 8;

                /// <summary>
                /// The decimal logarithm of the size of a value past the range, where one was recorded by
                /// <see cref="NoteASize"/>; NaN where two were, and which is the node's is not known.
                /// https://github.com/asc-community/AngouriMath/issues/2851
                /// </summary>
                internal static double SizePastTheRange { get => RangeRecord.Size; set => RangeRecord.Size = value; }

                /// <summary>A value past the range whose size is known, ten to the <paramref name="log10Size"/>.</summary>
                internal static void NoteASize(double log10Size)
                {
                    SizePastTheRange = (ValuesPastTheRange & SizeRecorded) != 0 ? double.NaN : log10Size;
                    ValuesPastTheRange |= PastTheRange | SizeRecorded;
                }

                /// <summary>
                /// Whether <paramref name="value"/> is a zero that an operation rounded below the least exponent of the
                /// precision context: PeterO writes such a zero at the least exponent its subnormals reach, which no
                /// exact zero and no cancellation has, and keeps its sign.
                /// https://github.com/asc-community/AngouriMath/issues/2851
                /// </summary>
                internal static bool IsAFlushedZero(EDecimal value)
                {
                    if (!value.IsZero)
                        return false;
                    var context = MathS.Settings.DecimalPrecisionContext.Value;
                    return context.HasExponentRange && !context.Precision.IsZero
                        && value.Exponent.CompareTo(context.EMin.Subtract(context.Precision).Add(EInteger.One)) <= 0;
                }

                private static void NoteAFlush(EDecimal value)
                {
                    if (value.IsZero && IsAFlushedZero(value))
                        ValuesPastTheRange |= PastTheRange | (value.IsNegative ? FlushedNegative : FlushedPositive);
                }

                /// <summary>A rational holds no decimal of its own; it writes one out when asked.</summary>
                private protected Real() : base(null, null) { }

                /// <summary>
                /// The PeterO number representation in <see cref="PeterO.Numbers.EDecimal"/>
                /// </summary>
                public virtual EDecimal EDecimal => storedDecimal!;
                private readonly EDecimal? storedDecimal;

                /// <summary>
                /// Deconstructs as record
                /// </summary>
                public void Deconstruct(out EDecimal @decimal) => @decimal = EDecimal;

                /// <inheritdoc/>
                public override Real RealPart => this;
                internal override Priority Priority => EDecimal.IsNegative ? Priority.Sum : Priority.Leaf;

                /// <inheritdoc/>
                public override bool IsExact => !EDecimal.IsFinite;

                /// <summary>Strictly less than 0</summary>
                /// <remarks>
                /// A rational's sign is its own, and not its decimal's: the decimal is written out in the
                /// precision context, whose exponent range writes every rational under 1e-199 in size as
                /// zero, so 0^(10^(-250)) was NaN.
                /// <a href="https://github.com/asc-community/AngouriMath/issues/2277">#2277</a>
                /// </remarks>
                public bool IsNegative => this is Rational rational ? rational.ERational.Sign < 0 : EDecimal.IsNegative;

                /// <summary>Strictly greater than 0</summary>
                /// <remarks>A rational's sign is its own, as for <see cref="IsNegative"/>.</remarks>
                public bool IsPositive => this is Rational rational ? rational.ERational.Sign > 0 : !EDecimal.IsNegative && !EDecimal.IsZero;

                /// <summary>
                /// Creates an instance of Real
                /// (one can do it by implicit conversation)
                /// </summary>
                /// <remarks>
                /// A value is the small rational it is near within half the working digits, as it is the integer it
                /// is near. Within a fixed 1e-16, <c>ln(e^a + sqrt(2) e^(a/2) + 1)</c> was exactly <c>a</c> at two
                /// thousand digits, where it is <c>a + 1.2e-67</c>, and a derivative built on the difference of two
                /// such logarithms lost its imaginary part.
                /// https://github.com/asc-community/AngouriMath/issues/1944
                /// </remarks>
                public static Real Create(EDecimal value) => Create(value, fromMachineNumber: false, EDecimal.One);

                /// <summary>
                /// A <see cref="Real"/> holding exactly <paramref name="value"/>, never rounded onto an
                /// <see cref="Integer"/> or a <see cref="Rational"/>, whatever
                /// <see cref="MathS.Settings.DowncastingEnabled"/> says: what <see cref="Create(EDecimal)"/> answers
                /// with the downcasting off, without opening a scope to turn it off.
                /// </summary>
                /// <example>
                /// <code>
                /// using System;
                /// using AngouriMath;
                /// using PeterO.Numbers;
                ///
                /// var half = EDecimal.FromString("0.5");
                /// Console.WriteLine(Entity.Number.Real.Create(half).GetType().Name);
                /// Console.WriteLine(Entity.Number.Real.CreateWithoutDowncasting(half).GetType().Name);
                /// </code>
                /// Prints
                /// <code>
                /// Rational
                /// Real
                /// </code>
                /// </example>
                public static Real CreateWithoutDowncasting(EDecimal value) => new Real(value);

                /// <summary>
                /// A value an arithmetic operation produced, which is a residual of cancellation, and zero, only below
                /// half the working digits of <paramref name="cancelledScale"/>, the size of the terms that cancelled;
                /// zero for a value no cancellation produced -- a product, a quotient or a power of nonzero values --
                /// which is never rounded onto zero. With the floor at half the working digits outright, every value
                /// below 1e-50 was zero at a hundred digits, e^(-155) among them, and a modulus near 1e-136 was zero, so
                /// that a quotient by it was NaN. https://github.com/asc-community/AngouriMath/issues/1944
                /// </summary>
                internal static Real CreateAtScale(EDecimal value, EDecimal cancelledScale)
                    => Create(value, fromMachineNumber: false, cancelledScale);

                /// <summary>
                /// <see cref="CreateAtScale(EDecimal, EDecimal)"/>, a residual of cancellation zero as it reads one, but never
                /// rounded onto a nonzero <see cref="Integer"/> or <see cref="Rational"/>: for the value of a function that is
                /// known not to be one at its argument, so that a part of it within the tolerance of one is that part and no
                /// rounding. <c>(10^(-50) sqrt(3))!</c>, about <c>1 - 10^(-50)</c>, was 1. To go with the downcasting in v3:
                /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                /// https://github.com/asc-community/AngouriMath/issues/3016
                /// </summary>
                internal static Real CreateAtScaleNotOntoARational(EDecimal value, EDecimal cancelledScale)
                    => Create(value, fromMachineNumber: false, cancelledScale, ontoARational: false);

                /// <summary>
                /// A number from a <see cref="float"/>, a <see cref="double"/> or a <see cref="decimal"/>, which carries
                /// that type's digits and not the working precision's: it is the small rational it is near within
                /// <see cref="MathS.Settings.PrecisionErrorZeroRange"/>, ten to the minus sixteen, so that <c>1m/3</c>
                /// is <c>1/3</c>. https://github.com/asc-community/AngouriMath/issues/1944
                /// </summary>
                internal static Real FromMachineNumber(EDecimal value) => Create(value, fromMachineNumber: true, EDecimal.One);

                // The tolerance is made only past the cheap check below, which almost every value stops at: made at
                // the call, it was 580 more bytes on each evaluation of a cubic at a hundred digits.
                private static Real Create(EDecimal value, bool fromMachineNumber, EDecimal cancelledScale)
                    => Create(value, fromMachineNumber, cancelledScale, ontoARational: true);

                private static Real Create(EDecimal value, bool fromMachineNumber, EDecimal cancelledScale, bool ontoARational)
                {
                    NoteAFlush(value);
                    if (!MathS.Settings.DowncastingEnabled)
                        return new Real(value);

                    if (!value.IsFinite)
                        return new Real(value);
                    // A whole number to the working digits is that whole number, which is no rounding.
                    if (!ontoARational)
                        return value.IsZero || !cancelledScale.IsZero && value.Abs().LessThan(MathS.Settings.DowncastingTolerance.Multiply(cancelledScale.Abs()))
                            ? Integer.Zero
                            : value.IsInteger() && WorkingDigitsReachTheTolerance(value, MathS.Settings.DowncastingTolerance) ? Integer.Create(value.ToEInteger())
                            : new Real(value);
                    // Decided cheaply before the hundred-digit splitting and the search below:
                    // a value that is not near any small rational -- which is what an
                    // evaluation produces at almost every node -- is a Real and nothing else.
                    // https://github.com/asc-community/AngouriMath/issues/1338
                    if (!Rational.MayBeASmallRational(value, MathS.Settings.FloatToRationalIterCount, MathS.Settings.DowncastingToleranceAsDouble))
                        return new Real(value);
                    var tolerance = MathS.Settings.DowncastingTolerance;
                    // A value whose working digits do not reach the tolerance below its point is no integer and no small
                    // rational, however its decimal happens to end: at a hundred digits, 2^340 sqrt(2) is 103 digits
                    // long, its last three rounded to 0, and it was taken for an integer, which Simplify then put in
                    // place of the exact product. https://github.com/asc-community/AngouriMath/issues/2615
                    // A machine number's digits are all exact, however many there are, and it is not asked this.
                    if (!fromMachineNumber && !WorkingDigitsReachTheTolerance(value, tolerance))
                        return new Real(value);
                    var (intPart, intRest) = value.SplitDecimal();
                    // If the difference between value & round(value) is zero (see Number.IsZero), we consider value as an integer.
                    // Onto zero only as a residual of the cancellation that produced it, below the tolerance times the
                    // scale of what cancelled; a negative one reaches zero by rounding up.
                    bool IsAResidual() => value.IsZero || !cancelledScale.IsZero && value.Abs().LessThan(tolerance.Multiply(cancelledScale.Abs()));
                    if (intRest.LessThan(tolerance) && (!intPart.IsZero || IsAResidual()))
                        return Integer.Create(intPart);
                    if (intRest.GreaterThan(1 - tolerance) && (!intPart.Increment().IsZero || IsAResidual()))
                        return Integer.Create(intPart.Increment());

                    var attempt = Rational.FindRationalWithin(value, fromMachineNumber ? MathS.Settings.PrecisionErrorZeroRange : tolerance);
                    if (attempt is null ||
                        attempt.ERational.Numerator.Abs() > MathS.Settings.MaxAbsNumeratorOrDenominatorValue ||
                        attempt.ERational.Denominator.Abs() > MathS.Settings.MaxAbsNumeratorOrDenominatorValue)
                        return new Real(value);
                    else
                        return attempt;
                }

                /// <summary>
                /// Whether the working precision places <paramref name="value"/>'s digits down to
                /// <paramref name="tolerance"/>: its magnitude is below the tolerance times ten to the precision. Always
                /// where the precision is unlimited.
                /// </summary>
                private static bool WorkingDigitsReachTheTolerance(EDecimal value, EDecimal tolerance)
                {
                    var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
                    if (precision.IsZero)
                        return true;
                    // In doubles first, which allocate nothing: every number the parser reads comes through here, and
                    // building ten to the precision for each was 7% more bytes on parsing "1 + 2 / x + 2 / (y + x)".
                    // A magnitude a digit or more either side of the bound is decided; only one near it is compared exactly.
                    if (precision.CanFitInInt32())
                    {
                        var magnitude = System.Math.Abs(value.ToDouble());
                        var toleranceAsDouble = MathS.Settings.DowncastingToleranceAsDouble;
                        if (magnitude == 0)
                            return true;
                        if (magnitude < double.PositiveInfinity && toleranceAsDouble > 0)
                        {
                            var digitsPast = System.Math.Log10(magnitude) - (System.Math.Log10(toleranceAsDouble) + precision.ToInt32Unchecked());
                            if (digitsPast < -1)
                                return true;
                            if (digitsPast > 1)
                                return false;
                        }
                    }
                    return value.Abs().LessThan(tolerance.Multiply(EDecimal.Create(EInteger.One, precision)));
                }

                /// <inheritdoc/>
                /// <remarks>
                /// Made at a scale of zero, as <see cref="Complex.Abs"/> is: a number that is not 0 has a
                /// modulus that is not 0, and a modulus is no residual of a cancellation. Made as a residual,
                /// <c>abs(2.08E-52)</c> was 0, and a division of a non-real number by it, which goes through
                /// the divisor's modulus, was <c>NaN</c>.
                /// </remarks>
                public override Real Abs() => CreateAtScale(EDecimal.Abs(), EDecimal.Zero);

                internal static bool TryParse(string s,
                    [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Real? dst)
                {
                    // PeterO.Numbers has no TryParse; FromString throws FormatException for a string
                    // that is not a number, and nothing else is caught.
                    try
                    {
                        // A literal is the number written, not what is left of a cancellation, so
                        // the tolerance derived from the precision does not take it for a residual of
                        // 0: 1.0E-51 was 0. A zero range set explicitly is honoured as it is set.
                        var value = EDecimal.FromString(s);
                        // A whole number written out in digits is that integer, however many digits it has: they are
                        // all exact, as a machine number's are. Asked whether the working digits reach the tolerance,
                        // as a computed value is, 10^60 written out was a decimal, -1/10^60 was not the rational it is,
                        // and over the reals x^3 + x^2 - x/10^60 - 1/10^60 = 0 was answered { -1 }. Only without an
                        // exponent above the point, so the integer has no more digits than the literal.
                        // https://github.com/asc-community/AngouriMath/issues/2793
                        if (MathS.Settings.DowncastingEnabled && value.IsFinite && value.Exponent.Sign <= 0 && value.IsInteger())
                        {
                            dst = Integer.Create(value.ToEInteger());
                            return true;
                        }
                        dst = MathS.Settings.PrecisionErrorZeroRange.IsOverriden ? Create(value) : CreateAtScale(value, EDecimal.Zero);
                        return true;
                    }
                    catch (System.FormatException)
                    {
                        dst = null;
                        return false;
                    }
                }

                /// <summary>Negative Infinity (-oo)</summary>
                [ConstantField] public static readonly Real NegativeInfinity = new Real(EDecimal.NegativeInfinity);

                /// <summary>Positive Infinity (+oo)</summary>
                [ConstantField] public static readonly Real PositiveInfinity = new Real(EDecimal.PositiveInfinity);

                /// <summary>Not A Number (NaN)</summary>
                [ConstantField] public static readonly Real NaN = new Real(EDecimal.NaN);

                /// <summary>
                /// Converts the given number to a double (not recommended in general unless you need a built-in type)
                /// </summary>
                public double AsDouble() => EDecimal.ToDouble();

                // Comparison here is on the value and answers a bool, unlike the operators on
                // Entity, which build an inequality node to be solved or evaluated later.
                //
                // The four operators refuse NaN: every one of them is false when either side is
                // NaN, as with double. CompareTo below deliberately does not, because sorting
                // needs a total order and an operator does not. See
                // https://github.com/asc-community/AngouriMath/issues/947 -- these used to order
                // NaN above every number, so `NaN > 1` was true and a guard reading
                // `if (value > threshold)` treated an undefined value as exceeding the threshold,
                // which is the least safe of the two available defaults.

                /// <summary>
                /// Whether the first is strictly greater, and <see langword="false"/> where
                /// either is <see cref="NaN"/>.
                /// </summary>
                /// <remarks>
                /// A comparison against <see cref="NaN"/> is false in both directions, as with
                /// <see langword="double"/>: <c>NaN &gt; x</c> and <c>x &gt; NaN</c> are both
                /// false, and so are the other three operators. "Not a number" is not a position
                /// in the order, so asking where it sits has no true answer to give.
                /// <see cref="CompareTo(Real)"/> answers a different question and still orders it.
                /// </remarks>
                public static bool operator >(Real a, Real b)
                    => !a.IsNaN && !b.IsNaN && a.EDecimal.GreaterThan(b.EDecimal);

                /// <summary>
                /// Whether the first is greater or they are equal, and <see langword="false"/>
                /// where either is <see cref="NaN"/> -- including <c>NaN &gt;= NaN</c>.
                /// </summary>
                public static bool operator >=(Real a, Real b)
                    => !a.IsNaN && !b.IsNaN && a.EDecimal.GreaterThanOrEquals(b.EDecimal);

                /// <summary>
                /// Whether the first is strictly less, and <see langword="false"/> where either
                /// is <see cref="NaN"/>. See <see cref="op_GreaterThan(Real, Real)"/>.
                /// </summary>
                public static bool operator <(Real a, Real b)
                    => !a.IsNaN && !b.IsNaN && a.EDecimal.LessThan(b.EDecimal);

                /// <summary>
                /// Whether the first is less or they are equal, and <see langword="false"/> where
                /// either is <see cref="NaN"/> -- including <c>NaN &lt;= NaN</c>.
                /// </summary>
                public static bool operator <=(Real a, Real b)
                    => !a.IsNaN && !b.IsNaN && a.EDecimal.LessThanOrEquals(b.EDecimal);

                /// <summary>
                /// Negative, zero or positive as this is less than, equal to or greater than
                /// <paramref name="other"/>, which is what sorting wants.
                /// </summary>
                /// <remarks>
                /// <b>This orders <see cref="NaN"/> and the operators do not</b>, which is
                /// deliberate rather than an inconsistency left behind. Sorting requires a total
                /// order -- <see cref="System.Array.Sort(System.Array)"/> may loop or throw
                /// without one -- so <see cref="NaN"/> has to sort somewhere, and it sorts above
                /// every number. "Where does this sort" and "is this greater" are different
                /// questions, and only the second has no answer for a value that is not a number.
                /// See https://github.com/asc-community/AngouriMath/issues/947.
                /// </remarks>
                /// <exception cref="System.ArgumentNullException">
                /// Thrown where <paramref name="other"/> is <see langword="null"/>. Unlike
                /// <see cref="System.IComparable{T}"/>'s usual contract, null does not sort first
                /// here; it is refused.
                /// </exception>
                public int CompareTo(Real? other) => other is null ? throw new System.ArgumentNullException() : EDecimal.CompareTo(other.EDecimal);

                /// <summary>Their sum, computed.</summary>
                public static Real operator +(Real a, Real b) => OpSum(a, b);

                /// <summary>Their difference, computed.</summary>
                public static Real operator -(Real a, Real b) => OpSub(a, b);

                /// <summary>Their product, computed.</summary>
                public static Real operator *(Real a, Real b) => OpMul(a, b);

                /// <summary>
                /// Their quotient, computed. Division by zero gives <see cref="NaN"/> rather
                /// than throwing, so a quotient always has an answer of some kind.
                /// </summary>
                public static Real operator /(Real a, Real b) => OpDiv(a, b).Downcast<Real>();

                /// <summary>The operand itself; unary plus changes nothing.</summary>
                public static Real operator +(Real a) => a;

                /// <summary>Its negation, computed.</summary>
                public static Real operator -(Real a) => OpMul(Integer.MinusOne, a);
                /// <summary>
                /// The floored remainder, which takes the sign of the divisor: -7 % 3 is 2 and
                /// 7 % (-3) is -2. See https://github.com/asc-community/AngouriMath/issues/708.
                /// </summary>
                /// <remarks>
                /// This one used to truncate and so took the sign of the dividend, disagreeing
                /// with the same operator on <see cref="Integer"/> and on
                /// <see cref="Rational"/> -- which one applied depended on the static type at
                /// the call site rather than on the values.
                /// <para/>
                /// Two ratios are divided as ratios, whatever their static type. Their decimals
                /// are rounded, and a remainder jumps at every multiple of the divisor: 6 % (1/27)
                /// is 0, and with 1/27 rounded up in its last digit the quotient fell just short
                /// of 162, so it came back as 1/27. And a quotient wider than the working
                /// precision has no decimal remainder at all, so 10^200 % 7 was NaN.
                /// </remarks>
                public static Real operator %(Real a, Real b)
                {
                    if (a is Rational ratioA && b is Rational { ERational.IsZero: false } ratioB)
                        return ratioA % ratioB;
                    var context = MathS.Settings.DecimalPrecisionContext.Value;
                    var (dividend, divisor) = (a.EDecimal, b.EDecimal);
                    if (Log10OfTheSizeOf(dividend) is not { } ofTheDividend || Log10OfTheSizeOf(divisor) is not { } ofTheDivisor)
                        return FlooredRemainder(dividend.Remainder(divisor, context), divisor, context);
                    var sameSign = dividend.IsNegative == divisor.IsNegative;
                    // Of a dividend far below the divisor, the dividend, or the divisor less it.
                    if (ofTheDividend < ofTheDivisor - 1)
                        return sameSign ? CreateAtScale(dividend.RoundToPrecision(context), EDecimal.Zero)
                            : CreateAtScale(dividend.Add(divisor, context), EDecimal.Zero);
                    // A quotient of more digits than were worked with leaves no digit of the remainder.
                    var precision = context.Precision.IsZero ? double.PositiveInfinity : context.Precision.ToInt64Checked();
                    if (ofTheDividend - ofTheDivisor > precision)
                        return NaN;

                    // From the mantissas, brought to one exponent, exactly: EDecimal.Remainder has none for 1 and 10^(-60) pi,
                    // whose quotient has 60 digits, and allocates twice as much.
                    var exponent = dividend.Exponent.CompareTo(divisor.Exponent) < 0 ? dividend.Exponent : divisor.Exponent;
                    var (of, by) = (MantissaAt(dividend, exponent), MantissaAt(divisor, exponent));
                    var past = of.Remainder(by);
                    var isBelowTheDivisor = past.Equals(of);
                    if (past.IsZero)
                        return Integer.Zero;
                    // Above the multiple of the divisor below the dividend, and below the one above it.
                    var toTheNext = by.Subtract(past);
                    var (above, below) = sameSign ? (past, toTheNext) : (toTheNext, past);

                    // Next to a multiple of the divisor, on either side of it, the dividend is that multiple: the decimal of
                    // sqrt(8) is one unit in its last digit below twice that of sqrt(2), and the remainder was sqrt(2).
                    // Next to it is within the last digits of the dividend, or, above it and where a multiple was taken away, a
                    // residual of the size of the divisor's. Not below it: pi (2 - 10^(-60)) mod pi is pi less 10^(-60) pi, which
                    // the digits do give. A dividend below the divisor is its own remainder, and so pi (1 - 10^(-60)) is
                    // not next to pi; and one just below 0 leaves the divisor less it.
                    // https://github.com/asc-community/AngouriMath/issues/3196
                    // https://github.com/asc-community/AngouriMath/issues/3215
                    if (MathS.Settings.DowncastingEnabled)
                    {
                        var scale = ofTheDivisor < 0 ? divisor : EDecimal.One;
                        if (IsNextToAMultiple(above, asAResidual: !isBelowTheDivisor || !sameSign)
                            || (!isBelowTheDivisor || sameSign) && IsNextToAMultiple(below, asAResidual: false))
                            return Integer.Zero;

                        bool IsNextToAMultiple(EInteger distance, bool asAResidual)
                        {
                            var size = (double)exponent.ToInt32Unchecked() + distance.GetUnsignedBitLengthAsInt64() * log10OfTwo;
                            // Not where the last digits of the dividend are of the size of the divisor.
                            return ofTheDividend - ofTheDivisor < precision - 10
                                    && IsBelow(size, distance, ofTheDividend + 3 - precision, dividend, ofTheLastDigits: true)
                                || asAResidual
                                    && IsBelow(size, distance, System.Math.Min(ofTheDivisor, 0) + System.Math.Log10(MathS.Settings.DowncastingToleranceAsDouble), scale, ofTheLastDigits: false);
                        }

                        // Decided from the sizes, which are within a third of a digit, unless they are within one of each other.
                        bool IsBelow(double size, EInteger distance, double bound, EDecimal scale, bool ofTheLastDigits)
                            => size < bound - 1
                               || size < bound + 1
                                  && EDecimal.Create(distance, exponent).LessThan(scale.Abs().Multiply(ofTheLastDigits
                                      ? EDecimal.Create(EInteger.One, EInteger.FromInt32(3).Subtract(context.Precision)) : MathS.Settings.DowncastingTolerance));
                    }
                    var remainder = EDecimal.Create(above, exponent).RoundToPrecision(context);
                    return CreateAtScale(divisor.IsNegative ? remainder.Negate() : remainder, EDecimal.Zero);
                }

                /// <summary>The size of <paramref name="value"/> in units of ten to <paramref name="exponent"/>, which is not above its own.</summary>
                private static EInteger MantissaAt(EDecimal value, EInteger exponent)
                {
                    var places = value.Exponent.Subtract(exponent);
                    return places.IsZero ? value.UnsignedMantissa : value.UnsignedMantissa.Multiply(EInteger.FromInt32(10).Pow(places));
                }

                private static Real FlooredRemainder(EDecimal truncated, EDecimal divisor, EContext context)
                    => Create(truncated.IsZero || truncated.IsNegative == divisor.IsNegative ? truncated : truncated.Add(divisor, context));

                // With MathS.Settings.DowncastingEnabled, which is the default, a value that is
                // exactly whole arrives as an Integer and one that is exactly a ratio as a
                // Rational. The declared type is Real either way, so the difference is in the
                // runtime type and in how the number prints, not in the signature.

                /// <summary>The number as a <see cref="Real"/>.</summary>
                public static implicit operator Real(sbyte value) => (long)value;

                /// <summary>The number as a <see cref="Real"/>.</summary>
                public static implicit operator Real(byte value) => (ulong)value;

                /// <summary>The number as a <see cref="Real"/>.</summary>
                public static implicit operator Real(short value) => (long)value;

                /// <summary>The number as a <see cref="Real"/>.</summary>
                public static implicit operator Real(ushort value) => (ulong)value;

                /// <summary>The number as a <see cref="Real"/>.</summary>
                public static implicit operator Real(int value) => (long)value;

                /// <summary>The number as a <see cref="Real"/>.</summary>
                public static implicit operator Real(uint value) => (ulong)value;

                /// <summary>
                /// The number as a <see cref="Real"/> — an <see cref="Integer"/> at runtime
                /// while downcasting is enabled.
                /// </summary>
                public static implicit operator Real(long value) => MathS.Settings.DowncastingEnabled ? Integer.Create(value) : new Real(value);

                /// <summary>
                /// The number as a <see cref="Real"/> — an <see cref="Integer"/> at runtime
                /// while downcasting is enabled.
                /// </summary>
                public static implicit operator Real(ulong value) => MathS.Settings.DowncastingEnabled ? Integer.Create(value) : new Real(value);

                /// <summary>
                /// The integer as a <see cref="Real"/> — an <see cref="Integer"/> at runtime
                /// while downcasting is enabled.
                /// </summary>
                public static implicit operator Real(EInteger value) => MathS.Settings.DowncastingEnabled ? Integer.Create(value) : new Real(value);

                /// <summary>
                /// The ratio as a <see cref="Real"/>. While downcasting is enabled it stays a
                /// <see cref="Rational"/> and so stays exact; with it off the ratio is evaluated
                /// to the working precision and a third becomes a finite decimal.
                /// </summary>
                public static implicit operator Real(ERational value) => MathS.Settings.DowncastingEnabled ? Rational.Create(value) : Create(value.ToEDecimal(MathS.Settings.DecimalPrecisionContext));

                /// <summary>The decimal as a <see cref="Real"/>.</summary>
                public static implicit operator Real(EDecimal value) => Create(value);

                /// <summary>
                /// The value as a <see cref="Real"/>, read as the binary <see langword="float"/>
                /// it is — so <c>0.1f</c> becomes the value that literal holds, not one tenth.
                /// </summary>
                public static implicit operator Real(float value) => FromMachineNumber(EDecimal.FromSingle(value), value);

                /// <summary>
                /// The value as a <see cref="Real"/>, read as the binary
                /// <see langword="double"/> it is rather than as the decimal it was written as.
                /// </summary>
                public static implicit operator Real(double value) => FromMachineNumber(EDecimal.FromDouble(value), value);

                /// <summary>
                /// The value as a <see cref="Real"/>. A <see langword="decimal"/> is decimal
                /// already, so this one keeps the digits that were written.
                /// </summary>
                public static implicit operator Real(decimal value) => FromMachineNumber(EDecimal.FromDecimal(value));
            }
        }
    }
}
