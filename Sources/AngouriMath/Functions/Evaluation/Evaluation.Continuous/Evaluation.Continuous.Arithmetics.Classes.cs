//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Exceptions;
using static AngouriMath.Entity.Set;

namespace AngouriMath
{
    partial record Entity
    {
        /// <summary>
        /// The operand a sum or a difference simplifies first, or <see langword="null"/> for any
        /// other node.
        /// </summary>
        private static Entity? LeftOperandOfASum(Entity node)
            => node switch { Sumf sum => sum.Augend, Minusf difference => difference.Minuend, _ => null };

        /// <summary>How far apart the nodes simplified ahead along a long left spine are.</summary>
        private const int SpineCheckpointSpacing = 32;

        /// <summary>
        /// Simplifies a long chain of sums from the bottom up before <paramref name="sum"/> is
        /// simplified, so that no recursion through it goes deeper than
        /// <see cref="SpineCheckpointSpacing"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A sum simplifies its left operand first, and that operand's left operand, and so on, so
        /// a chain of n sums nested to the left is simplified by a recursion n deep. A sum built
        /// one term at a time is that shape. <c>CollectLikeTerms</c> builds one, and so does
        /// anything that adds terms up in a loop. The integrals of
        /// <c>(q + p x)/(c + b x + a x^2)^3</c> simplified one about 900 deep, which overflowed a
        /// 1 MB stack in a Debug build and 384 KB in Release.
        /// https://github.com/asc-community/AngouriMath/issues/2166
        /// </para>
        /// <para>
        /// Every node's simplification is cached, so simplifying every
        /// <see cref="SpineCheckpointSpacing"/>th node of the spine first, deepest first, leaves
        /// each of those recursions stopping at the one below it, and then the sum's own. The
        /// same nodes are simplified as before, each once, in another order. Under twice the
        /// spacing nothing is done, so an ordinary sum pays for a walk of a few nodes and nothing
        /// else.
        /// </para>
        /// </remarks>
        private static void SimplifyALongLeftSpineFirst(Entity sum, bool isExact)
        {
            var depth = 0;
            for (var node = LeftOperandOfASum(sum); node is not null && depth < 2 * SpineCheckpointSpacing; node = LeftOperandOfASum(node))
                depth++;
            if (depth < 2 * SpineCheckpointSpacing)
                return;
            var checkpoints = new List<Entity>();
            depth = 0;
            for (var node = LeftOperandOfASum(sum); node is Sumf or Minusf; node = LeftOperandOfASum(node)!)
                if (++depth % SpineCheckpointSpacing == 0)
                    checkpoints.Add(node);
            for (var i = checkpoints.Count - 1; i >= 0; i--)
                _ = checkpoints[i].InnerSimplified(isExact);
        }

        /// <summary>
        /// <paramref name="interval"/> scaled by <paramref name="factor"/>, or
        /// <see langword="null"/> where the factor's sign is not known.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Scaling is monotone in the factor's sign and in nothing else, so this is the whole of
        /// it: a positive factor carries both ends where they were, and a negative one
        /// <b>reflects the interval</b> — the ends swap, and their openness swaps with them,
        /// exactly as subtracting an interval does. <c>(0; 1] * -2</c> is <c>[-2; 0)</c>: the
        /// included 1 becomes the included lower end -2, and the excluded 0 becomes the excluded
        /// upper end 0.
        /// </para>
        /// <para>
        /// <b>An unknown sign is answered by not answering.</b> <c>(0; 1) * k</c> for a symbolic
        /// <c>k</c> is one interval when <c>k</c> is positive and the reflected one when it is
        /// negative, and picking either would be choosing which. It is left alone, which is what
        /// an unevaluated node means.
        /// </para>
        /// <para>
        /// Zero never reaches here: <c>Mulf</c> answers a multiplication by zero before this is
        /// consulted, and gives the number <c>0</c> rather than the set <c>{ 0 }</c>. That is
        /// older than this and is left as it is — the arm it comes from is over every
        /// <see cref="Entity"/> and not only intervals.
        /// </para>
        /// </remarks>
        private static Entity? ScaledInterval(Interval interval, Entity factor, bool isExact)
            => factor.Evaled is Real { IsFinite: true } real && !real.IsZero
                ? real.IsPositive
                    ? interval.New(
                        (interval.Left * factor).InnerSimplified(isExact), interval.LeftClosed,
                        (interval.Right * factor).InnerSimplified(isExact), interval.RightClosed)
                    : interval.New(
                        (interval.Right * factor).InnerSimplified(isExact), interval.RightClosed,
                        (interval.Left * factor).InnerSimplified(isExact), interval.LeftClosed)
                : null;

        /// <summary>
        /// The value of <paramref name="expr"/> where it has one, with the condition it holds
        /// under, or <see langword="null"/> where there is no value to read.
        /// </summary>
        /// <remarks>
        /// The condition is what separates an argument that is nonzero *throughout its domain*
        /// from one that can itself vanish. <c>x / x</c> evaluates to <c>1 provided not x = 0</c>,
        /// so it is nonzero wherever it is defined at all and a rule may rely on that, carrying
        /// the condition forward; a bare <c>x</c> has no value and no such promise. Reading only
        /// the argument's <see cref="DomainCondition"/> conflates the two, which is how
        /// <c>sgn(abs(x))</c> came to be <c>1</c>
        /// (https://github.com/asc-community/AngouriMath/issues/892).
        /// </remarks>
        private static (Number.Complex Value, Entity Condition)? ValueWithCondition(Entity expr)
            => expr.Evaled switch
            {
                Number.Complex value => (value, Boolean.True),
                Providedf(Number.Complex value, var condition) => (value, condition),
                _ => null,
            };

        public partial record Number
        {
            private protected override Entity IntrinsicCondition => Boolean.True;
            
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) => this;
        }

        // Each function and operator processing
        public partial record Sumf
        {
            private protected override Entity IntrinsicCondition => Boolean.True;
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
            {
                if (!isExact && Functions.HyperbolicSpellings.Cosh(Augend, Addend) is { } cosh)
                    return cosh;
                SimplifyALongLeftSpineFirst(this, isExact);
                return ExpandOnTwoArguments(Augend, Addend,
                    (augend, addend) => (augend, addend) switch
                    { 
                        (Complex a, Complex b) when !isExact => a + b,
                        (var n1, Integer(0)) => n1,
                        (Integer(0), var n2) => n2,
                        // A sum of sizes, one of them infinite, is the larger: aleph(0) + 1 is
                        // aleph(0), the Hilbert hotel. https://github.com/asc-community/AngouriMath/issues/1409
                        _ when Core.Sets.Cardinality.Absorbed(augend, addend) is { } larger => larger,
                        (Interval inter, var n2) when n2 is not Set => inter.New((inter.Left + n2).InnerSimplified(isExact), (inter.Right + n2).InnerSimplified(isExact)),
                        (var n2, Interval inter) when n2 is not Set => inter.New((n2 + inter.Left).InnerSimplified(isExact), (n2 + inter.Right).InnerSimplified(isExact)),
                        _ => null
                    },
                    (@this, a, b) => ((Sumf)@this).New(a, b), isExact);
            }
        }
        public partial record Minusf
        {
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
            {
                if (!isExact && DifferenceOfExponentials(Minuend, Subtrahend) is { } difference)
                    return difference;
                SimplifyALongLeftSpineFirst(this, isExact);
                return ExpandOnTwoArguments(Minuend, Subtrahend,
                    (augend, addend) => (augend, addend) switch
                    {
                        (Complex a, Complex b) when !isExact => a - b,
                        (var n1, Integer(0)) => n1,
                        (Integer(0), var n2) => -n2,
                        // Sizes are not subtracted: aleph(0) - aleph(0) has no value.
                        // https://github.com/asc-community/AngouriMath/issues/1409
                        _ when Core.Sets.Cardinality.HasNoValue(augend, addend) => MathS.NaN,
                        (Interval inter, var n2) when n2 is not Set => inter.New((inter.Left - n2).InnerSimplified(isExact), (inter.Right - n2).InnerSimplified(isExact)),
                        // Subtracting an interval turns it round, so the ends swap and their
                        // openness swaps with them. `5 - (0; 1]` is `[4; 5)`: the excluded 1
                        // becomes the excluded lower end 4, and the included 0 becomes the
                        // included upper end 5. Written as `New(n2 - Left, n2 - Right)` it came
                        // back as `(5; 4]` -- an interval whose left end is above its right, which
                        // is empty, so `4.5 in (5 - (0; 1))` answered False.
                        (var n2, Interval inter) when n2 is not Set => inter.New(
                            (n2 - inter.Right).InnerSimplified(isExact), inter.RightClosed,
                            (n2 - inter.Left).InnerSimplified(isExact), inter.LeftClosed),
                        _ => null
                    },
                    (@this, a, b) => ((Minusf)@this).New(a, b), isExact);
            }
        }
        partial record Minusf
        {
            /// <summary>
            /// <c>e^u - e^v</c>, or <c>e^u - 1</c>, evaluated as <c>e^v (e^(u - v) - 1)</c>, with <c>u - v</c> taken before
            /// either power is rounded and <c>e^d - 1</c> with the digits it would cancel: subtracting the two powers
            /// rounded lost every digit of <c>u - v</c> below half the working ones, so <c>sinh(10^(-60))</c>, which is
            /// <c>(e^(10^(-60)) - e^(-10^(-60)))/2</c>, was 0, and <c>sinh(10^(-20))</c> kept 80 of its digits.
            /// <see langword="null"/> where the two are not powers of <c>e</c> with numeric exponents.
            /// https://github.com/asc-community/AngouriMath/issues/2074
            /// </summary>
            private static Entity? DifferenceOfExponentials(Entity minuend, Entity subtrahend)
            {
                if (Functions.HyperbolicSpellings.Sinh(minuend, subtrahend) is { } sinh)
                    return sinh;
                if (ExponentOfE(minuend) is not { } u || ExponentOfE(subtrahend) is not { } v)
                    return null;
                if ((u - v).Evaled is not Complex d || v.Evaled is not Complex exponent || !d.IsFinite || !exponent.IsFinite)
                    return null;
                return Number.ExpDifference(exponent, d);

                static Entity? ExponentOfE(Entity power) => power switch
                {
                    Powf(var @base, var exponent) when @base == MathS.e => exponent,
                    Divf(Integer(1), var divisor) when ExponentOfE(divisor) is { } exponent => -exponent,
                    Integer(1) => Integer.Zero,
                    _ when power == MathS.e => Integer.One,
                    _ => null
                };
            }
        }

        public partial record Mulf
        {
            private protected override Entity IntrinsicCondition => Boolean.True;
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnTwoArguments(Multiplier, Multiplicand,
                    (a, b) => (a, b) switch
                    {
                        (Matrix m1, Matrix m2) when m1.ColumnCount == m2.RowCount => (m1 * m2).InnerSimplified(isExact),
                        (Matrix m1, Matrix m2) => a * b,
                        (Integer(-1), Mulf(Integer(-1), var any1)) => any1,
                        // The zero matrix where the matrix has a value, as 0 times a number is 0 where the number has
                        // one: 0 / [[a, b], [c, d]] is 0 times the inverse, whose entries are over a d - b c, and is the
                        // zero matrix only where a d - b c is not 0. https://github.com/asc-community/AngouriMath/issues/2935
                        (Matrix m, Integer(0)) => m.With(static (_, _, _) => 0).Provided(m.DomainCondition),
                        (Integer(0), Matrix m) => m.With(static (_, _, _) => 0).Provided(m.DomainCondition),
                        (Complex n1, Complex n2) when !isExact => n1 * n2,
                        // Not a property pattern on the left of the tuple: that works out the other factor's condition
                        // for every product before the right is tested, which was 15% of SimplifyHard's allocation.
                        (var other, Integer(0)) => ZeroTimes(other),
                        (Integer(0), var other) => ZeroTimes(other),
                        (var n1, Integer(1)) => n1,
                        (Integer(1), var n2) => n2,
                        // A product of sizes, one of them infinite and neither zero, is the
                        // larger. https://github.com/asc-community/AngouriMath/issues/1409
                        _ when Core.Sets.Cardinality.Absorbed(a, b) is { } larger => larger,
                        // Not of a set, whose product with itself takes every pair of members, where its square takes
                        // the square of each. https://github.com/asc-community/AngouriMath/issues/3184
                        (var n1, var n2) when n1 == n2 && !ArithmeticOfSets.IsASetOfValues(n1) => new Powf(n1, 2).InnerSimplified(isExact),
                        // After the zero arms above, which answer a multiplication by zero for
                        // every Entity and not only for an interval.
                        (Interval one, Interval another) => IntervalArithmetic.Product(one, another, isExact),
                        (Interval inter, var n2) when n2 is not Set => ScaledInterval(inter, n2, isExact),
                        (var n2, Interval inter) when n2 is not Set => ScaledInterval(inter, n2, isExact),
                        _ => null
                    },
                    (@this, a, b) => ((Mulf)@this).New(a, b), isExact);

            /// <summary>
            /// <paramref name="other"/> times 0, where <paramref name="other"/> has a value: the number 0, or for a matrix
            /// not written out the zero matrix of its shape where the shape is known, and otherwise null, the product left
            /// written. Such a matrix times 0 is not the number 0, which <c>cross([1, 2, 3], a) * 0 + 5</c> was taken for,
            /// and so 5, where it is <c>[5, 5, 5]</c>. A transpose of a name is a matrix to everything else that reads it,
            /// which neither adds it to a written matrix nor commutes it in a product, and its zero is of a size no one
            /// has said. https://github.com/asc-community/AngouriMath/issues/2931
            /// </summary>
            private static Entity? ZeroTimes(Entity other)
                => !Functions.ProductsOfMatrices.IsAMatrixNotWrittenOut(other)
                    ? Integer.Zero.Provided(other.DomainCondition)
                    : Functions.ProductsOfMatrices.KnownShape(other) is var (rows, columns)
                    ? (rows == 1 && columns == 1 ? Integer.Zero : (Entity)MathS.ZeroMatrix(rows, columns)).Provided(other.DomainCondition)
                    : null;
        }
        public partial record Divf
        {
            /// <summary>
            /// <c>p! / q!</c> for rationals <c>p</c> and <c>q</c> a whole number below 20 apart, the product of the terms
            /// that do not cancel: <c>(q + 1) (q + 2) ... p</c>, or its reciprocal. A factorial too large to write out stays
            /// written, and the quotient of two of them is still this: <c>gamma(300000.5) / gamma(299999.5)</c> is
            /// <c>299999.5</c>, where both evaluate to <c>+oo</c>. Null where neither is a pole and they are not that close.
            /// https://github.com/asc-community/AngouriMath/issues/2753
            /// </summary>
            private static Entity? QuotientOfNearFactorials(Rational top, Rational bottom)
            {
                if ((top - bottom) is not Integer { EInteger: var apart } || apart.IsZero || apart.Abs().CompareTo(20) >= 0)
                    return null;
                // At a pole, a negative whole number, the quotient is left to the conditions.
                if (top is Integer { EInteger.Sign: < 0 } || bottom is Integer { EInteger.Sign: < 0 })
                    return null;
                var (low, count) = apart.Sign > 0 ? (bottom, apart.ToInt32Checked()) : (top, -apart.ToInt32Checked());
                Rational product = Integer.One;
                for (var k = 1; k <= count; k++)
                    product = (Rational)(product * (low + k));
                return apart.Sign > 0 ? product : (Rational)(Integer.One / product);
            }

            // Division is undefined when the divisor equals zero, and by a matrix where the matrix has no inverse
            private protected override Entity IntrinsicCondition
                => Powf.WhereTheInverseOfAMatrixExists(Divisor) ?? !Divisor.EqualTo(0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                !isExact && Functions.HyperbolicSpellings.TanhOrCoth(Dividend, Divisor) is { } quotient ? quotient :
                ExpandOnTwoArguments(Dividend, Divisor,
                (a, b) => (a, b) switch
                {
                    // Dividing by a matrix multiplies by its inverse, as the wiki's Matrices page
                    // says division does. Left to the elementwise branch every operation shares,
                    // [[1, 2], [3, 4]] / [[1, 2], [3, 4]] was [[1, 1], [1, 1]]. A number over a
                    // matrix too: x / y is x * y^(-1), which Simplify rewrites freely, and y^(-1)
                    // of a matrix is its inverse, so 1 / M read elementwise disagreed with M^(-1).
                    // A divisor with no inverse, singular or not square, leaves the quotient
                    // written. A matrix over a number is still spread over the entries.
                    // https://github.com/asc-community/AngouriMath/issues/2141
                    (_, Matrix divisor) => Powf.MayHaveAnInverse(divisor) ? (a * divisor.Pow(-1)).InnerSimplified(isExact) : a / b,
                    // 0 over a matrix not written out is 0 times its inverse, a zero matrix of a size not known, or has
                    // no value where it is a vector; it is not the number 0. https://github.com/asc-community/AngouriMath/issues/2931
                    (Integer(0), var n0) when Functions.ProductsOfMatrices.IsAMatrixOtherThanAnEntry(n0) => null,
                    // A divisor only rounding makes 0 is not one: 0/(1 - erf(20)) is 0.
                    // https://github.com/asc-community/AngouriMath/issues/3129
                    (Integer(0), var n0) =>
                        n0.Evaled is Complex c && !IsZeroOnlyByRounding(n0)
                        ? c.IsZero ? MathS.NaN : 0
                        : new Providedf(0, new Notf(new Equalsf(n0, 0))),
                    (_, Integer(0)) => Real.NaN,
                    // tanh's spelling past the decimals' range, both sides infinite: the same
                    // quotient without them. https://github.com/asc-community/AngouriMath/issues/2254
                    (Complex { IsFinite: false }, Complex { IsFinite: false }) when !isExact
                        && Functions.ExponentialQuotients.Rescaled(Dividend, Divisor) is { } rescaled
                        => rescaled.InnerSimplified(isExact),
                    (Complex n1, Complex n2) when !isExact => n1 / n2,
                    (var n1, Integer(1)) => n1,
                    (Factorialf(Rational top), Factorialf(Rational bottom)) when QuotientOfNearFactorials(top, bottom) is { } quotient => quotient,
                    // Sizes are not divided: aleph(0) / 2 has no value.
                    // https://github.com/asc-community/AngouriMath/issues/1409
                    _ when Core.Sets.Cardinality.HasNoValue(a, b) => MathS.NaN,
                    // A quotient by minus one is the negation, and a negation of a negation is
                    // the thing itself: the solver of `b - x = 0` answered `-b / (-1)` and the
                    // README printed it so.
                    (var n1, Integer(-1)) => (-n1).InnerSimplified(isExact),
                    // A radical in the denominator is the reciprocal power asked for outright,
                    // and answering it there is what makes 1/sqrt(2) and sqrt(1/2) the same
                    // thing on the page as well as in value.
                    // https://github.com/asc-community/AngouriMath/issues/205
                    (var n1, Powf(Rational radicand, Rational exponent)) when
                        RootExtraction.PullOutOfDenominator(radicand, exponent) is { } rationalized
                        => (n1 * rationalized).InnerSimplified(isExact),
                    // An interval over a constant is that constant's reciprocal scaling it. Only
                    // this direction: a constant over an interval that straddles zero is two
                    // unbounded pieces rather than one interval, so it is not an Interval at all
                    // and is left alone rather than answered wrongly.
                    (Interval inter, var n2) when n2 is not Set
                        => ScaledInterval(inter, (1 / n2).InnerSimplified(isExact), isExact),
                    // And the other direction where the divisor does not contain zero, which is
                    // when its reciprocal is an interval. https://github.com/asc-community/AngouriMath/issues/322
                    (Interval dividend, Interval divisor) => IntervalArithmetic.Quotient(dividend, divisor, isExact),
                    (var n1, Interval divisor) when n1 is not Set && IntervalArithmetic.Reciprocal(divisor, isExact) is Interval reciprocal
                        => ScaledInterval(reciprocal, n1, isExact),
                    _ => null
                },
                (@this, a, b) => ((Divf)@this).New(a, b), isExact);
        }
        public partial record Modf
        {
            // Like division, undefined when the divisor is zero
            private protected override Entity IntrinsicCondition => !Divisor.EqualTo(0);

            // The largest n for which n! mod m is multiplied out factor by factor, when n < |m|:
            // in machine words under 2^31, where 10^7 factors take 0.06 s, and in EInteger above
            // it, where they take 1 s and 2.3 GB of short-lived garbage. Past it the factorial is
            // built whole, as before.
            private const int MaxFactorialMultipliedModulo = 10_000_000;

            /// <summary>
            /// <c>b ^ e mod m</c> and <c>n! mod m</c>, for whole numbers <c>b</c>, <c>e &gt;= 0</c>,
            /// <c>n &gt;= 0</c> and <c>m</c> not 0, reduced modulo <c>m</c> as they are built, so the
            /// power or factorial is never written out: <c>2 ^ (10 ^ 8) mod 1000</c> took 29 s and
            /// 13.9 GB, and <c>10 ^ (10 ^ 9) mod 7</c> did not finish in a minute. The remainder is
            /// the floored one, as the operator's: <c>|m| | n!</c> once <c>n &gt;= |m|</c>, so that is
            /// 0. Null otherwise, and for <c>0 ^ 0</c>, which has no value.
            /// https://github.com/asc-community/AngouriMath/pull/2327#issuecomment-6575158568
            /// </summary>
            private static Entity? OfALargeWhole(Entity dividend, Entity divisor)
            {
                // Nor of a base, an exponent or a modulus that only rounding makes whole: erf(20)^2 mod 1 was 0.
                // https://github.com/asc-community/AngouriMath/issues/3102
                if (dividend is not (Powf or Factorialf) || divisor.Evaled is not Integer { EInteger: var m } || m.IsZero
                    || RestsOnARounding(divisor) || dividend.DirectChildren.Any(RestsOnARounding))
                    return null;
                var modulus = m.Abs();
                PeterO.Numbers.EInteger? remainder = null;
                if (dividend is Powf(var @base, var exponent)
                    && @base.Evaled is Integer { EInteger: var b } && exponent.Evaled is Integer { EInteger: var e } && e.Sign >= 0
                    && !(b.IsZero && e.IsZero))
                {
                    var reduced = b.Remainder(modulus);
                    if (reduced.Sign < 0)
                        reduced += modulus;
                    remainder = reduced.ModPow(e, modulus).Remainder(modulus);
                }
                else if (dividend is Factorialf(var argument) && argument.Evaled is Integer { EInteger: var n } && n.Sign >= 0)
                {
                    if (n.CompareTo(modulus) >= 0)
                        remainder = PeterO.Numbers.EInteger.Zero;
                    else if (n.CompareTo(PeterO.Numbers.EInteger.FromInt32(MaxFactorialMultipliedModulo)) <= 0)
                    {
                        var last = n.ToInt32Checked();
                        // Under 2^31 the running product times the next factor fits a long.
                        if (modulus.CanFitInInt32())
                        {
                            var small = modulus.ToInt32Checked();
                            var product = 1L % small;
                            for (var k = 2; k <= last; k++)
                                product = product * k % small;
                            remainder = PeterO.Numbers.EInteger.FromInt64(product);
                        }
                        else
                        {
                            var product = PeterO.Numbers.EInteger.One.Remainder(modulus);
                            for (var k = 2; k <= last; k++)
                                product = (product * k).Remainder(modulus);
                            remainder = product;
                        }
                    }
                }
                if (remainder is not { } r)
                    return null;
                // Floored: a remainder takes the divisor's sign, so a negative m moves it into (m, 0].
                return Integer.Create(m.Sign < 0 && !r.IsZero ? r + m : r);
            }

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                OfALargeWhole(Dividend, Divisor) ??
                ExpandOnTwoArguments(Dividend, Divisor,
                (a, b) => (a, b) switch
                {
                    (_, Integer(0)) => Real.NaN,
                    // A remainder with a written matrix in it is a matrix, taken entry by entry: 0 mod [2, 3] was the
                    // number 0, where it is [0, 0]. Left to ExpandOnTwoArguments, which spreads it over the entries; and
                    // one by a matrix not written out, which has no entries to spread over, is left written.
                    // https://github.com/asc-community/AngouriMath/issues/2949
                    (Matrix, _) or (_, Matrix) => null,
                    (Integer(0), var n0) when Functions.ProductsOfMatrices.IsAMatrixOtherThanAnEntry(n0) => null,
                    // Only for reals: the remainder of a complex number by another is not
                    // one thing, and guessing at it would be worse than leaving it alone.
                    //
                    // The operator is the floored remainder, which is this node's own reading of
                    // mod, so there is nothing left here to do by hand. It was not always: until
                    // https://github.com/asc-community/AngouriMath/issues/708 the three numeric
                    // types answered % three different ways, and this had to compute the answer
                    // rather than ask for it.
                    (Real n1, Real n2) when !isExact => n1 % n2,
                    (Integer(0), var n0) =>
                        n0.Evaled is Complex c
                        ? c.IsZero ? MathS.NaN : 0
                        : new Providedf(0, new Notf(new Equalsf(n0, 0))),
                    // x mod 1 of a nonzero real below 1 in magnitude, as its parts prove it: x, or x + 1 below 0.
                    // https://github.com/asc-community/AngouriMath/issues/2753
                    (var n1, Integer(1)) when SignWithMagnitudeBelow(n1, Integer.One) is { } side => side > 0 ? n1 : (n1 + 1).InnerSimplified(isExact),
                    (var n1, Integer(1)) when n1.Evaled is Integer && !RestsOnARounding(n1) => 0,
                    // The floored remainder a - b floor(a / b), the quotient's floor read from an enclosure where the decimal
                    // is at its boundary: (-e^(-1000)) mod 1 was 1. https://github.com/asc-community/AngouriMath/issues/2775
                    (var n1, Rational n2) when isExact && !n2.IsZero && n1.IsConstant && n1 is not Number && n1.Evaled is Real dividendValue && IsReadAtABoundary(n1, dividendValue / n2, half: false)
                        && IntegerPartByEnclosure(n1 / n2) is { } quotient => LessAMultiple(n1, n2, quotient).InnerSimplified(isExact),
                    // a % a = 0 wherever a % a means anything at all, which is wherever a is
                    // not zero -- and where it is, the whole node is undefined in any case. Not where a is a set, of
                    // which every pair is taken. https://github.com/asc-community/AngouriMath/issues/3184
                    (var n1, var n2) when n1 == n2 && !ArithmeticOfSets.IsASetOfValues(n1) && !Functions.ProductsOfMatrices.IsAMatrixOtherThanAnEntry(n2) => new Providedf(0, new Notf(new Equalsf(n2, 0))),
                    // (a % b) % b = a % b: the first remainder already lies strictly between
                    // -|b| and |b|, so taking it again changes nothing.
                    (Modf(_, var inner) whole, var n2) when inner == n2 => whole,
                    _ => null
                },
                (@this, a, b) => ((Modf)@this).New(a, b), isExact);
        }
        public partial record Powf
        {
            // Power is undefined in two cases:
            // - 0^0 is indeterminate
            // - 0^w with Re(w) <= 0 is undefined (division by zero, or no limit)
            //
            // And over the reals there is a third, which is the whole of what `sqrt` is: a negative
            // base to an exponent that is not a fraction of odd denominator below 10 is not real.
            // `x ^ (1/2)` needs `x >= 0` and `x ^ (1/3)` needs nothing, the library taking the real
            // root there. https://github.com/asc-community/AngouriMath/issues/721
            //
            // A symbolic exponent asked nothing of the base, so x^pi and x^x were taken as real at a
            // negative x; the condition says now which exponents take the real root.
            // https://github.com/asc-community/AngouriMath/issues/2739
            private protected override Entity IntrinsicCondition =>
                Exponent is Integer power && WhereAPowerOfAMatrixExists(Base, power) is { } ofAMatrix ? ofAMatrix :
                Codomain < Domain.Complex && WhereANegativeBaseIsReal is { } negativeBase
                ? negativeBase & WhereZeroIsDefined
                : WhereZeroIsDefined;

            /// <summary>
            /// Where <paramref name="divisor"/> has an inverse, if it is a matrix that can be written out: where its
            /// determinant is not zero, if it is square, and nowhere if it is not. Null for anything else, whose
            /// condition is that it is not zero.
            /// </summary>
            /// <remarks>
            /// Dividing by a matrix multiplies by its inverse. "The divisor is not 0" was worked out entry by entry,
            /// and the condition was a matrix: <c>1 / [[a, b], [c, d]]</c> was defined under
            /// <c>[[not a = 0, not b = 0], [not c = 0, not d = 0]]</c>, which is neither where the inverse exists,
            /// <c>not a d - b c = 0</c>, nor a statement, and <c>0 / [1, 2, 3]</c>, which has no value, under
            /// <c>[True, True, True]</c>.
            /// https://github.com/asc-community/AngouriMath/issues/2935
            /// </remarks>
            internal static Entity? WhereTheInverseOfAMatrixExists(Entity divisor)
                => WrittenOut(divisor) is { } matrix ? WhereTheInverseExists(matrix) : null;

            /// <summary>
            /// Where the <paramref name="power"/>-th power of <paramref name="base"/> exists, if it is a matrix that
            /// can be written out: nowhere if it is not square, everywhere for a power that is not negative, and where
            /// it has an inverse for one that is. Null for anything else.
            /// </summary>
            /// <remarks>
            /// As for a quotient, <see cref="WhereTheInverseOfAMatrixExists"/>. <c>[[0, 0], [0, 0]]^0</c> is the
            /// identity, and "0^0 has no value" worked out entry by entry made its condition
            /// <c>[[False, False], [False, False]]</c>; <c>[[1, x], [x, 1]]^(-1)</c>, which has no value at
            /// <c>x = 1</c>, was defined under <c>[[True, not x = 0], [not x = 0, True]]</c>.
            /// https://github.com/asc-community/AngouriMath/issues/2935
            /// </remarks>
            private static Entity? WhereAPowerOfAMatrixExists(Entity @base, Integer power)
                => WrittenOut(@base) is not { } matrix ? null
                   : !matrix.IsSquare ? Boolean.False
                   : power.EInteger.Sign >= 0 ? Boolean.True
                   : WhereTheInverseExists(matrix);

            // A determinant zero without being written so, (e^x)^2 - e^(2x), is decided by its value, as inverting is.
            private static Entity WhereTheInverseExists(Matrix matrix)
                => !matrix.IsSingular && matrix.Determinant is { } determinant ? !determinant.EqualTo(0) : Boolean.False;

            /// <summary>
            /// <paramref name="expr"/> as a written matrix: itself, or what it simplifies to where it may be a matrix
            /// and that is one, as <c>x [[1, 2], [3, 4]]</c> is. Null otherwise, and for a one by one matrix, which is
            /// read as its entry. Asks nothing of an expression with no matrix in it beyond walking it.
            /// </summary>
            private static Matrix? WrittenOut(Entity expr)
                => (expr is Matrix matrix ? matrix
                   : expr is not (Number or Variable) && Functions.ProductsOfMatrices.MayBeAMatrix(expr) && expr.InnerSimplified is Matrix simplified ? simplified
                   : null) is { IsScalar: false } notAnEntry ? notAnEntry : null;

            /// <summary>
            /// <c>0^w</c> is defined where <c>Re(w) &gt; 0</c>. For a non-real number <c>w</c>,
            /// <c>w &gt; 0</c> has no value, the complex numbers not being ordered, and made the
            /// whole condition NaN, so <c>0 b^i</c> was NaN; its real part is read instead.
            /// <a href="https://github.com/asc-community/AngouriMath/issues/1865">#1865</a>
            /// A symbolic exponent is asked for its real part too: <c>w &gt; 0</c> had no value at
            /// <c>0^(1 + i)</c>, which is 0. Over the reals the exponent is real, and is its own real part.
            /// <a href="https://github.com/asc-community/AngouriMath/issues/2740">#2740</a>
            /// So is a real number, which is not wrapped: <c>Re(-1/2)</c> was 4% more allocation for a derivative.
            /// </summary>
            private Entity WhereZeroIsDefined
                => (Exponent is Complex ? Exponent : Exponent.Vars.Any() ? null : Exponent.Evaled) is Complex exponent and not Real
                   ? exponent.RealPart.IsPositive ? Boolean.True : !Base.EqualTo(0)
                   : !Base.EqualTo(0) | (Codomain < Domain.Complex || Exponent is Real ? Exponent > 0 : TheRealPartIsPositive(Exponent));

            /// <summary>
            /// <c>Re(w) &gt; 0</c>, simplified, kept per exponent. A simplification builds many powers
            /// over one exponent and asks each for its condition, and a fresh <c>Re</c> is simplified
            /// from the start every time: carried through a sum, each part asked whether it is real.
            /// Unkept it was 9% more allocation for the benchmark's SimplifyHard. Kept under the
            /// settings it was simplified in, as a node's own simplification is.
            /// </summary>
            private static Entity TheRealPartIsPositive(Entity exponent)
                => realPartIsPositive.GetValue(exponent, static _ => new()).Value
                   .GetValue(static e => (new Ref(e) > 0).InnerSimplified, exponent);

            [ConcurrentField] private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Entity, System.Runtime.CompilerServices.StrongBox<Convenience.SettingsDependent<Entity>>> realPartIsPositive = new();

            /// <summary>
            /// Over the reals, where a negative base has a real power: anywhere, for a whole exponent
            /// or a fraction of odd denominator below 10, whose real root is taken; nowhere for any
            /// other number; and for a symbolic exponent, where it is one of those fractions, which are
            /// the numbers some multiple of 5, 7 or 9 makes whole. Null where the base is not restricted,
            /// or is a number that is not negative.
            /// </summary>
            private Entity? WhereANegativeBaseIsReal
                => !Base.Vars.Any() && Base.Evaled is Real { IsNegative: false } notNegative && !notNegative.IsNaN ? null : Exponent.Evaled switch
                {
                    Integer => null,
                    Rational fraction when Numerics.IntervalEvaluation.TheRealRootIsTaken(fraction) is not null => null,
                    Complex => Base >= 0,
                    _ => Base >= 0 | (5 * Exponent).In(MathS.Sets.Z) | (7 * Exponent).In(MathS.Sets.Z) | (9 * Exponent).In(MathS.Sets.Z)
                };

            /// <summary>
            /// Whether an exact <paramref name="base"/> to a decimal <paramref name="exponent"/> would be a power too
            /// large to build were the exponent the whole number just past it.
            /// </summary>
            private static bool IsTooLargeToBuild(Complex @base, PeterO.Numbers.EDecimal exponent)
                => exponent.IsFinite
                   && exponent.Abs().CompareTo(PeterO.Numbers.EDecimal.FromInt64(1L << 40)) >= 0
                       ? Number.IsTooLargeToBuild(@base, PeterO.Numbers.EInteger.One.ShiftLeft(41))
                       : exponent.IsFinite && Number.IsTooLargeToBuild(@base, exponent.Abs().ToEInteger().Add(PeterO.Numbers.EInteger.One));

            /// <summary>
            /// Whether an exact <paramref name="base"/> to the rational <paramref name="exponent"/> is past the size an
            /// exact power is built to, a fraction <c>p / q</c> read as the whole power just above <c>|p / q|</c>: a
            /// <c>q</c>-th root makes the power no longer than that, and one that is not exact is a decimal of the
            /// same magnitude. A whole exponent allocates nothing here, being asked of every exact power.
            /// </summary>
            internal static bool IsTooLargeToBuild(Complex @base, Rational exponent)
                => exponent is Integer { EInteger: var whole }
                   ? Number.IsTooLargeToBuild(@base, whole)
                   : Number.IsTooLargeToBuild(@base, exponent.ERational.Numerator.Abs().Divide(exponent.ERational.Denominator).Add(PeterO.Numbers.EInteger.One));

            private static bool TryPower(Matrix m, int exp, out Entity res)
            {
                // Only a square matrix has powers; Pow throws for any other. And only one with
                // an inverse has negative powers: Pow threw for a singular one, out of eval and
                // Simplify alike, and so did dividing by one once division used the inverse.
                // https://github.com/asc-community/AngouriMath/issues/2141
                var defined = m.IsSquare && (exp >= 0 || MayHaveAnInverse(m));
                res = defined ? m.Pow(exp) : 0;
                return defined;
            }

            /// <summary>
            /// Whether a square matrix may have an inverse: not where its determinant is zero.
            /// </summary>
            /// <remarks>
            /// Asked of <see cref="Matrix.IsSingular"/>, which decides the determinant by its value.
            /// Asking only the exact elimination left a determinant it cannot write, Laplace's
            /// <c>(e^x)^2 - e^(2x)</c>, as not known to be zero, and the negative power divided by
            /// it: <c>[[e^x, e^(2x)], [1, e^x]]^(-1)</c> simplified to <c>NaN</c>.
            /// https://github.com/asc-community/AngouriMath/issues/2598
            /// <see cref="Matrix.Determinant"/> is the elimination or a Laplace expansion written
            /// over the entries, neither of which goes through GenericTensor's compiled operations,
            /// which a native build cannot publish.
            /// https://github.com/asc-community/AngouriMath/issues/2147
            /// </remarks>
            internal static bool MayHaveAnInverse(Matrix m)
                => m.IsSquare && !m.IsSingular;

            /// <summary>
            /// The real odd root of a negative base, where the exponent is written as an exact fraction of odd denominator
            /// below 10 and evaluates to a decimal, as it does with downcasting off: 1/3 is then a quotient of the whole
            /// decimals 1 and 3, and is 0.333..., and (-8)^(1/3) was the principal 1 + 1.732i, where it is -2 with the
            /// downcasting on. https://github.com/asc-community/AngouriMath/issues/2622
            /// </summary>
            private static Entity? AnOddRootOfANegative(Entity @base, Entity exponent)
                => exponent switch
                    {
                        Rational r => r,
                        Divf(Real { EDecimal: var above }, Real { EDecimal: var below }) when above.IsInteger() && below.IsInteger() && !below.IsZero
                            => Rational.Create(PeterO.Numbers.ERational.Create(above.ToEInteger(), below.ToEInteger())),
                        _ => null
                    }
                    is { } fraction && Numerics.IntervalEvaluation.TheRealRootIsTaken(fraction) is { } numerator
                    && exponent.Evaled is not Rational && @base.Evaled is Real { EDecimal.IsNegative: true } negative
                    && Number.Pow(-negative, fraction) is var modulus
                    ? (numerator.IsEven ? modulus : -modulus) : null;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                !isExact && AnOddRootOfANegative(Base, Exponent) is { } oddRoot ? oddRoot :
                ExpandOnTwoArguments(Base, Exponent,
                (a, b) => (a, b) switch
                {
                    (Matrix m, Integer(var exp)) when exp is { } expNotNull && TryPower(m, expNotNull, out var res) => res.InnerSimplified(isExact),
                    // Only a square matrix has powers, and only whole ones. Anything else fell
                    // through to the elementwise branch: [1, 2]^2 was [1, 4], which is no power
                    // of a column, and Simplify, which writes x * x as x^2, made the undefined
                    // product [1, 2] * [1, 2] into the same. It stays written.
                    // https://github.com/asc-community/AngouriMath/issues/2141
                    (Matrix, _) => MathS.Pow(a, b),
                    // A number to a written matrix is a matrix, raised entry by entry: 2 ^ [1, 2, 3] is [2, 4, 8]. The
                    // arms for a number below answered 0 ^ [1, 2, 3] with 0 under a condition made of a vector, and
                    // 1 ^ [1, 2, 3] with 1. Left to ExpandOnTwoArguments, which spreads it over the entries. A matrix
                    // not written out has no entries to spread over, and 0 or 1 to it is left written.
                    // https://github.com/asc-community/AngouriMath/issues/2949
                    (_, Matrix) => null,
                    (Integer(0) or Integer(1), var x) when Functions.ProductsOfMatrices.IsAMatrixOtherThanAnEntry(x) => null,
                    // An interval raised to a number, and a number raised to an interval, are
                    // the images of the interval under a monotone function where the function
                    // is one. https://github.com/asc-community/AngouriMath/issues/322
                    (Interval interval, var exponent) when exponent is not Set && IntervalArithmetic.Power(interval, exponent, isExact) is { } image => image,
                    (var @base, Interval interval) when @base is not Set && IntervalArithmetic.Exponential(@base, interval, isExact) is { } image => image,
                    // To an exponent only rounding makes 0, by its sign: 0^(1 - erf(20)) is 0.
                    // https://github.com/asc-community/AngouriMath/issues/3102
                    (Integer(0), var x) =>
                        (isExact ? x.Evaled : x) is Complex c && !(isExact && IsZeroOnlyByRounding(x))
                        ? c.RealPart.IsPositive
                          ? 0
                          : MathS.NaN
                        // The real part, as the condition reads it: x (1 + 1/sgn(x)^2) had no value at 0.
                        // https://github.com/asc-community/AngouriMath/issues/2740
                        : new Providedf(0, new Ref(x) > 0),
                    // An exact power too large to build stays a power. It is finite and not zero, and as
                    // the decimal it was +oo or 0, which then fed exact arithmetic: 2^(10^9) - 2^(10^9)
                    // was NaN, 0 * 2^(10^9) was NaN and 2^(10^9) > 2^(10^9 - 1) was False. Left written,
                    // what can be said of it is said by structure or by its exponent, and the rest is
                    // left undecided. https://github.com/asc-community/AngouriMath/issues/1448
                    (Complex n1, Rational n2) when IsTooLargeToBuild(n1, n2) => null,
                    // So is one whose exponent is a decimal that large: e^(e^6), about 1e175, is a decimal,
                    // and 46655 to it is no more +oo than 46655^(10^20) is. Until a decimal that large was
                    // taken for an integer it reached the arm above.
                    // https://github.com/asc-community/AngouriMath/issues/2615
                    (Complex n1, Real { EDecimal: var large } n2) when n2 is not Rational && IsTooLargeToBuild(n1, large) => null,
                    (Complex n1, Complex n2) when !isExact => Number.Pow(n1, n2), // returns 1 for 0^0 and 0 for 0^(negative real part), we need to handle these cases above
                    (Integer(1), { DomainCondition: var condition }) => Integer.One.Provided(condition),
                    (var n1, Integer(-1)) => (1 / n1).InnerSimplified(isExact),
                    // A matrix not written out to the power 0 is an identity of a size not known, or has no value where
                    // it is not square; it is not the number 1. https://github.com/asc-community/AngouriMath/issues/2931
                    (var x, Integer(0)) when Functions.ProductsOfMatrices.IsAMatrixOtherThanAnEntry(x) => null,
                    // A base only rounding makes 0 is not one: (x (1 - erf(20)))^0 is 1 where x is not 0.
                    // https://github.com/asc-community/AngouriMath/issues/3102
                    (var x, Integer(0)) =>
                        x.Evaled is Complex c && !IsZeroOnlyByRounding(x)
                        ? c.IsZero ? MathS.NaN : 1
                        : new Providedf(1, !x.EqualTo(0)),
                    (var n1, Integer(1)) => n1,
                    // https://github.com/asc-community/AngouriMath/issues/281
                    (Rational radicand, Rational exponent) when
                        RootExtraction.PullOutOfRadical(radicand, exponent) is { } pulled => pulled.InnerSimplified(isExact),
                    (Powf(var z, var inner), var exponent) when Functions.Boolean.QuantifierFacts.PrincipalPowerOfAPower(z, inner, exponent) is { } root => root,
                    (var @base, var exponent) when Functions.Boolean.QuantifierFacts.WithoutWholeTurns(@base, exponent) is { } reduced => reduced.InnerSimplified(isExact),
                    _ => null
                },
                (@this, a, b) => ((Powf)@this).New(a, b), isExact);
        }

        public partial record Logf
        {
            // Which of the two conditions below applies is the reading, exactly as it is
            // for Arcsinf and its siblings. This node alone stated the real one as though
            // it were the only one, so the library declared an expression undefined and
            // gave it a value at the same time: log(-3, -3) evaluates to 1 while its
            // DomainCondition was False.
            //
            // Over the reals the base must be positive and not 1, and the antilogarithm
            // positive. Over the complex plane log_b(a) is ln(a)/ln(b), which asks only
            // that both logarithms exist and that the denominator is not zero: no complex
            // number has 0 as its exponential, so a and b must be nonzero, and ln(b) = 0
            // is b = 1. Negative and non-real arguments are fine -- log(-3, -3) is 1 and
            // log(2, -8) is 3 + 4.53i -- which is the whole of what the real condition was
            // wrongly forbidding.
            //
            // The zero cases are stated rather than read off evaluation, which returns the
            // extended-real -oo for ln(0) and so would call it defined. -oo is not a
            // complex number, and taking it for one loses conditions that are needed
            // downstream: `ln(x) * 0` is 0 only away from x = 0, since -oo * 0 is NaN.
            // https://github.com/asc-community/AngouriMath/issues/721
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex
                ? Base > 0 & !Base.EqualTo(1) & Antilogarithm > 0
                : !Base.EqualTo(0) & !Base.EqualTo(1) & !Antilogarithm.EqualTo(0);
            
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) => 
                ExpandOnTwoArguments(Base, Antilogarithm,
                    (a, b) => (a, b) switch
                    {
                        // A logarithm with a written matrix in it is a matrix, taken entry by entry: log([2, 3], 1) was
                        // the number 0, where it is [0, 0]. Left to ExpandOnTwoArguments, which spreads it over the
                        // entries. https://github.com/asc-community/AngouriMath/issues/2949
                        (Matrix, _) or (_, Matrix) => null,
                        (Complex n1, Complex n2) when !isExact => OfASmallAreaArgument(n2)
                            ?? (Number.Log(n1, WithoutARootsCancellation(n2) ?? n2) is var logarithm && MayBeNearOne(logarithm)
                                ? NearOneWithMoreDigits(n1, n2) ?? logarithm : logarithm),
                        // The principal logarithm of the four points of the unit circle that are
                        // numbers, i times the argument in (-pi; pi]: ln(-1) is i pi and ln(i) is
                        // i pi / 2. ln(1) is 0 below. A trigonometric root was written ln(-1) / i
                        // where it is pi. Over the reals ln(-1) has no value, so it is left there,
                        // whether the node or the settings say the reals.
                        // https://github.com/asc-community/AngouriMath/issues/2581
                        (var @base, Complex point) when @base == MathS.e && !(Codomain < Domain.Complex)
                            && MathS.Settings.Codomain.Value != Domain.Real
                            && UnitCircleArgument(point) is { } argument
                            => MathS.i * argument,
                        // The image of an interval of positive numbers, monotone for any base.
                        // https://github.com/asc-community/AngouriMath/issues/322
                        (var @base, Interval interval) when @base is not Set && IntervalArithmetic.Logarithm(@base, interval, isExact) is { } image => image,

                        // log_b(0) is ln(0)/ln(b), that is -oo/ln(b), so the sign of the answer
                        // is the sign of ln(b): -oo for a base above 1 and +oo for one between
                        // 0 and 1. This answered -oo for every base, which is wrong below 1 --
                        // and for a base this cannot place on one side of 1 there is no signed
                        // answer to give, so the node is left as written.
                        // https://github.com/asc-community/AngouriMath/issues/890
                        ({ DomainCondition: var condition }, Integer(0))
                            when a.Evaled is Real above && above > 1
                            => Real.NegativeInfinity.Provided(condition),
                        ({ DomainCondition: var condition }, Integer(0))
                            when a.Evaled is Real below && below > 0 && below < 1
                            => Real.PositiveInfinity.Provided(condition),

                        // log_b(1) is 0/ln(b), which is 0 for every base but 1, where it is
                        // 0/0 -- and every division by zero here is NaN -- and 0, which is not a
                        // base (https://github.com/asc-community/AngouriMath/issues/2255). The
                        // condition belongs on the answer rather than gating the rule, because at
                        // those bases the expression is genuinely undefined and not merely
                        // something else.
                        // A matrix not written out as the base has no entries to spread over, and is left written.
                        ({ DomainCondition: var condition }, Integer(1)) when !Functions.ProductsOfMatrices.IsAMatrixOtherThanAnEntry(a)
                            => Integer.Zero.Provided(condition).Provided(!a.EqualTo(0) & !a.EqualTo(1)),

                        _ => null
                    },
                    (@this, a, b) => ((Logf)@this).New(a, b), isExact);

            /// <summary>
            /// The antilogarithm <c>s a + t sqrt(b)</c>, with <c>s</c> and <c>t</c> each 1 or -1, as
            /// <c>(a^2 - b) / (s a - t sqrt(b))</c> where its two terms cancel to below a hundredth of <c>a</c> and
            /// <c>a^2 - b</c> is known without a cancellation of its own: <c>b</c> is written <c>a^2 + c</c>, or both
            /// are exact arithmetic. <see langword="null"/> anywhere else.
            /// </summary>
            /// <remarks>
            /// <c>arsinh(x)</c> is <c>ln(x + sqrt(x^2 + 1))</c>, and for a large negative <c>x</c> the two terms cancel
            /// to about <c>-1/(2x)</c>, losing twice the digits of <c>x</c>: <c>arsinh(-10^30 - 1/3)</c> was right to 40
            /// of a hundred digits, and from <c>-10^116</c> the sum was 0 at every precision the logarithm asks for, and
            /// <c>arsinh(-10^200)</c> and <c>arsinh(-10^200 i)</c> were -oo. The conjugate is the same number, so the
            /// principal branch is kept.
            /// https://github.com/asc-community/AngouriMath/issues/2683
            /// </remarks>
            private Complex? WithoutARootsCancellation(Complex antilogarithm)
            {
                var (a, root, s, t) = Antilogarithm switch
                {
                    Sumf(var term, Powf(_, Rational half) radical) when IsAHalf(half) => (term, radical, 1, 1),
                    Sumf(Powf(_, Rational half) radical, var term) when IsAHalf(half) => (term, radical, 1, 1),
                    Minusf(var term, Powf(_, Rational half) radical) when IsAHalf(half) => (term, radical, 1, -1),
                    Minusf(Powf(_, Rational half) radical, var term) when IsAHalf(half) => (term, radical, -1, 1),
                    _ => (null!, null!, 0, 0),
                };
                if (s == 0 || !IsTheValueOf(Antilogarithm, antilogarithm) || a.Evaled is not Complex aValue)
                    return null;
                var b = root.Base;
                // At least two digits cancelled, so that s a - t sqrt(b) is within a few per cent of 2 s a.
                var size = Magnitude(aValue);
                if (size == long.MinValue || Magnitude(antilogarithm) > size - 3)
                    return null;
                Complex? difference = b switch
                {
                    Sumf(var square, var rest) when IsTheSquareOf(square, a) => rest.Evaled is Complex c ? -c : null,
                    Sumf(var rest, var square) when IsTheSquareOf(square, a) => rest.Evaled is Complex c ? -c : null,
                    Minusf(var square, var rest) when IsTheSquareOf(square, a) => rest.Evaled as Complex,
                    _ when IsExactArithmetic(a) && IsExactArithmetic(b) && b.Evaled is Complex bValue => aValue * aValue - bValue,
                    _ => null,
                };
                if (difference is null || root.Evaled is not Complex rootValue)
                    return null;
                // Where s a + t sqrt(b) cancels, s a - t sqrt(b) is about 2 s a and cancels nothing.
                var conjugate = (s > 0 ? aValue : -aValue) - (t > 0 ? rootValue : -rootValue);
                return conjugate is { RealPart.EDecimal.IsZero: true, ImaginaryPart.EDecimal.IsZero: true } ? null : difference / conjugate;
            }

            private static bool IsAHalf(Rational power) => power.ERational.Numerator.Equals(PeterO.Numbers.EInteger.One)
                && power.ERational.Denominator.Equals(PeterO.Numbers.EInteger.FromInt32(2));

            /// <summary>a^2 is the square of a, and 1/y^2 the square of 1/y, which is how arcsch writes it.</summary>
            private static bool IsTheSquareOf(Entity square, Entity of)
                => square is Powf(var squared, Integer(2)) && squared == of
                   || of is Divf(Integer(1), var below) && square is Divf(Integer(1), Powf(var belowSquared, Integer(2))) && belowSquared == below;

            /// <summary>About log10 of the larger part, from the exponent and the bits of the mantissa: within one either way.</summary>
            private static long Magnitude(Complex number)
            {
                static long Of(PeterO.Numbers.EDecimal part)
                    => part.IsZero || !part.IsFinite ? long.MinValue
                        : part.Exponent.ToInt64Unchecked() + (long)(part.Mantissa.GetUnsignedBitLengthAsInt64() * 0.30103);
                return System.Math.Max(Of(number.RealPart.EDecimal), Of(number.ImaginaryPart.EDecimal));
            }

            /// <summary>
            /// The natural logarithm of an area function's argument near the point where the function is 0, as
            /// <c>ln(1 + u)</c> with <c>u</c> known to the working digits relative to itself; <see langword="null"/>
            /// for any other logarithm. The arguments are <c>s a + sqrt(a^2 + 1)</c> for an <c>a</c> near 0
            /// (<c>arsinh(a)</c>, and <c>arcsch(y)</c> with <c>a = 1/y</c>), <c>a + sqrt(a + 1) sqrt(a - 1)</c> for an
            /// <c>a</c> near 1, and near -1 (<c>arcosh(a)</c>, and <c>arsech(y)</c> with <c>a = 1/y</c>), <c>(p + q) / (p - q)</c>
            /// for a <c>q/p</c> near 0 (<c>artanh</c> and <c>arcoth</c>), and an exact rational near 1, which is what
            /// the last of these is where <c>p</c> and <c>q</c> are rational.
            /// </summary>
            /// <remarks>
            /// Each argument is within its logarithm of 1, and at the working digits it keeps only the digits of
            /// that distance above them, so the logarithm is short of as many digits as it is below 1; below half
            /// the digits the downcasting takes the argument for 1 itself, and the logarithm was 0. Written as
            /// <c>1 + u</c>, with <c>u</c> made from the parts without the cancellation, the logarithm is taken with
            /// as many digits more as <c>u</c> is below 1.
            /// https://github.com/asc-community/AngouriMath/issues/2686
            /// https://github.com/asc-community/AngouriMath/issues/2689
            /// </remarks>
            private Complex? OfASmallAreaArgument(Complex antilogarithm)
            {
                if (Base is not Variable { Name: "e" })
                    return null;
                return (Antilogarithm switch
                {
                    Sumf(_, Mulf(Powf, Powf)) => OfAnArcoshNearOneOrMinusOne(antilogarithm) ?? OfAnArcoshNearZero(antilogarithm),
                    Sumf or Minusf => OfAnArsinhNearZero(antilogarithm),
                    Divf(Sumf, Minusf) => OfAQuotientNearOne(antilogarithm),
                    _ => null,
                }) ?? (antilogarithm is Rational rational and not Integer ? OfARationalNearOne(rational) : null);
            }

            /// <summary>
            /// The natural logarithm of <c>s a + sqrt(a^2 + 1)</c>, with <c>s</c> 1 or -1 -- <c>arsinh(a)</c>, and
            /// <c>arcsch(y)</c> where <c>a</c> is <c>1/y</c> -- for an <c>a</c> below about <c>10^(-2)</c>, as
            /// <c>ln(1 + u)</c> with <c>u = s a + a^2 / (sqrt(a^2 + 1) + 1)</c>, which is the same number and is
            /// known to the working digits relative to itself; <see langword="null"/> for any other logarithm.
            /// </summary>
            /// <remarks>
            /// <para>
            /// The square root is within <c>a^2/2</c> of 1, and the downcasting takes a value within
            /// <c>10^(-precision/2)</c> of an integer for the integer, so from <c>a</c> below
            /// <c>10^(-precision/4)</c> it was 1 and the logarithm was <c>ln(1 + a)</c>, short of <c>a^2/2</c>:
            /// <c>arsinh(10^(-25))</c> was right to 25 of a hundred digits. The logarithm near 1 is evaluated again
            /// with more digits (<see cref="NearOneWithMoreDigits"/>), which kept <c>a^2/2</c> where those digits put
            /// the downcasting's tolerance below it -- <c>10^(-30)</c> and <c>10^(-35)</c> were right -- and from
            /// <c>10^(-40)</c> lost it again, <c>arsinh(10^(-60))</c> keeping sixty digits. Above
            /// <c>10^(-precision/4)</c> the sum <c>s a + sqrt(a^2 + 1)</c> is near 1 and is rounded at the working
            /// digits, so the logarithm, about <c>a</c>, is short of as many digits as <c>a</c> is below 1:
            /// <c>arsinh(10^(-16))</c> had 84.
            /// </para>
            /// <para>
            /// <c>u</c> is a sum of <c>s a</c> and a term <c>a</c> times smaller and cancels nothing, the square
            /// root enters it only in that smaller term, and is made exact enough there by writing
            /// <c>sqrt(a^2 + 1) - 1</c> once more as <c>a^2</c> over itself plus 2. The logarithm of <c>1 + u</c>
            /// is taken with as many digits more as <c>u</c> is below 1. For an imaginary <c>a</c> below 1,
            /// <c>1 + u</c> is on the unit circle and its logarithm has no real part.
            /// https://github.com/asc-community/AngouriMath/issues/2686
            /// </para>
            /// </remarks>
            private Complex? OfAnArsinhNearZero(Complex antilogarithm)
            {
                var (a, root, s) = Antilogarithm switch
                {
                    Sumf(var term, Powf(_, Rational half) radical) when IsAHalf(half) => (term, radical, 1),
                    Sumf(Powf(_, Rational half) radical, var term) when IsAHalf(half) => (term, radical, 1),
                    Minusf(Powf(_, Rational half) radical, var term) when IsAHalf(half) => (term, radical, -1),
                    _ => (null!, null!, 0),
                };
                if (s == 0 || !(root.Base is Sumf(var square, Integer(1)) && IsTheSquareOf(square, a)
                                || root.Base is Sumf(Integer(1), var squareAfter) && IsTheSquareOf(squareAfter, a)))
                    return null;
                if (!IsTheValueOf(Antilogarithm, antilogarithm) || a.Evaled is not Complex aValue || root.Evaled is not Complex rootValue)
                    return null;
                var size = Magnitude(aValue);
                if (size == long.MinValue || size >= -2)
                    return null;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return null;
                var work = InternalAMExtensions.WithGuardDigits(context, 12);
                Complex u;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(work))
                {
                    var aSquared = aValue * aValue;
                    // sqrt(a^2 + 1) - 1, from the root as evaluated, and once more from itself: the root the
                    // downcasting took for 1 leaves it short of a^4/8, and a^6/32 after.
                    var excess = aSquared / (rootValue + 1);
                    excess = aSquared / (excess + 2);
                    u = (s > 0 ? aValue : -aValue) + excess;
                }
                return OneAndLn(u, aValue.RealPart.EDecimal.IsZero ? PeterO.Numbers.EDecimal.Zero : null, context, work);
            }

            /// <summary>
            /// The natural logarithm of <c>a + sqrt(a + 1) sqrt(a - 1)</c> -- <c>arcosh(a)</c>, and <c>arsech(y)</c>
            /// where <c>a</c> is <c>1/y</c> -- for an <c>a</c> within about <c>10^(-2)</c> of 1 or of -1, as
            /// <c>ln(1 + u)</c> with <c>u = (a - 1) + sqrt(a + 1) sqrt(a - 1)</c> near 1, and as <c>ln(-(1 + u))</c> with
            /// <c>u = -(a + 1) - sqrt(a + 1) sqrt(a - 1)</c> near -1, the distance taken from <c>a</c> before it is
            /// rounded; <see langword="null"/> for any other logarithm.
            /// </summary>
            /// <remarks>
            /// The argument is about <c>1 + sqrt(2 (a - 1))</c>, so at the working digits the logarithm was short of
            /// as many digits as <c>sqrt(a - 1)</c> is below 1 -- <c>arcosh(1 + 10^(-40))</c> had 79 of a hundred --
            /// and from <c>a - 1</c> below <c>10^(-precision)</c> the argument is within <c>10^(-precision/2)</c> of 1,
            /// and the downcasting took it for 1:
            /// <c>arcosh(1 + 10^(-120))</c> was 0 where it is about <c>1.414 * 10^(-60)</c>. Near -1 the argument is
            /// about <c>-1 - sqrt(2 (-1 - a))</c>, and the logarithm was right only while the logarithm near 1 evaluated
            /// again with more digits (<see cref="NearOneWithMoreDigits"/>) could place it: <c>arcosh(-1 - 10^(-120))</c>
            /// had 60 digits. Both roots are taken again with twelve digits more, so that the root of the distance is
            /// the root of the distance and not of what the working digits left of it. For a real <c>a</c> in
            /// <c>[-1, 1]</c> the argument is on the unit circle, and its logarithm, <c>i arccos(a)</c>, has no real
            /// part. https://github.com/asc-community/AngouriMath/issues/2689
            /// </remarks>
            private Complex? OfAnArcoshNearOneOrMinusOne(Complex antilogarithm)
            {
                if (ArcoshArgument() is not { } a)
                    return null;
                if (!IsTheValueOf(Antilogarithm, antilogarithm) || a.Evaled is not Complex aValue || !IsNearOneOrMinusOne(aValue))
                    return null;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return null;
                var precision = context.Precision.ToInt32Unchecked();
                var work = InternalAMExtensions.WithGuardDigits(context, 12);
                // Near -1 the distance is a + 1, and the argument is -(1 + u).
                var nearMinusOne = aValue.RealPart.EDecimal.IsNegative;
                var one = nearMinusOne ? Integer.MinusOne : Integer.One;
                Complex distance;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(work))
                    distance = aValue - one;
                var size = Magnitude(distance);
                if (size == long.MinValue || size >= -2)
                    return null;
                // The distance has the digits of a below it only, and the downcasting took a part within
                // 10^(-precision/2) of an integer for the integer: 1 + 10^(-60) (1 + i) was 1 + 10^(-60) i. Unless a
                // is rational, and the distance exact, a is evaluated again without the downcasting, with as many
                // digits more as the distance is below 1, and once more where those digits placed it further below.
                // The downcasting goes in v3, and this with it:
                // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                var wide = work;
                for (var again = 0; aValue is not Rational && again < 2 && -size + 12 > wide.Precision.ToInt32Unchecked() - precision; again++)
                {
                    wide = Wider(context, precision + (int)System.Math.Min(-size, 20L * precision) + 20);
                    using var noDowncasting = MathS.Settings.DowncastingEnabled.Set(false);
                    using var wider = MathS.Settings.DecimalPrecisionContext.Set(wide);
                    if (a.Evaled is not Complex wideValue)
                        return null;
                    aValue = wideValue;
                    distance = aValue - one;
                    size = Magnitude(distance);
                    if (size == long.MinValue || size >= -2)
                        return null;
                }
                Complex u;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(wide))
                    u = nearMinusOne
                        ? -distance - Number.Sqrt(distance) * Number.Sqrt(aValue - Integer.One)
                        : distance + Number.Sqrt(aValue + Integer.One) * Number.Sqrt(distance);
                // On the unit circle where a is real and between -1 and 1.
                var onTheCircle = distance is Real { EDecimal: var real } && real.IsNegative != nearMinusOne;
                return OneAndLn(u, onTheCircle ? PeterO.Numbers.EDecimal.Zero : null, context, wide, negated: nearMinusOne);

                // Within about a hundredth of 1 or of -1, from the parts as they are: subtracting at the working digits
                // with guard digits, which a rational is written out to, was 3 kB on each arsech(0.37).
                static bool IsNearOneOrMinusOne(Complex value)
                {
                    if (value is Rational { ERational: var ratio })
                        return IsWithinAHundredthOfOne(ratio.Numerator.Abs(), ratio.Denominator);
                    var (re, im) = (value.RealPart.EDecimal, value.ImaginaryPart.EDecimal);
                    if (!re.IsFinite || !im.IsFinite || !im.IsZero && Magnitude(Real.CreateWithoutDowncasting(im)) >= -2)
                        return false;
                    return re.Abs().Subtract(PeterO.Numbers.EDecimal.One, Rough).Abs().CompareTo(Hundredth) < 0;
                }
            }

            /// <summary>
            /// The <c>a</c> of an antilogarithm <c>a + sqrt(a + 1) sqrt(a - 1)</c>, which is how arcosh and arsech are
            /// written; <see langword="null"/> for any other.
            /// </summary>
            private Entity? ArcoshArgument()
            {
                if (Antilogarithm is not Sumf(var a, Mulf(Powf(var first, Rational firstHalf), Powf(var second, Rational secondHalf)))
                    || !IsAHalf(firstHalf) || !IsAHalf(secondHalf)
                    || !(IsAPlusOne(first, a) && second is Minusf(var below, Integer(1)) && below == a
                         || IsAPlusOne(second, a) && first is Minusf(var belowFirst, Integer(1)) && belowFirst == a))
                    return null;
                return a;

                static bool IsAPlusOne(Entity sum, Entity a)
                    => sum is Sumf(var left, Integer(1)) && left == a || sum is Sumf(Integer(1), var right) && right == a;
            }

            /// <summary>
            /// The natural logarithm of <c>a + sqrt(a + 1) sqrt(a - 1)</c> -- <c>arcosh(a)</c>, and <c>arsech(y)</c> where
            /// <c>a</c> is <c>1/y</c> -- for an <c>a</c> below about <c>10^(-2)</c>, as <c>s i (pi/2 - arcsin(a))</c>, with
            /// <c>s</c> 1 where <c>Im a &gt;= 0</c> and -1 below; <see langword="null"/> for any other logarithm.
            /// </summary>
            /// <remarks>
            /// Near 0 the root <c>sqrt(a - 1)</c> is <c>s i sqrt(1 - a)</c>, so the argument is
            /// <c>s i (sqrt(1 - a^2) - s i a)</c>, which is <c>s i e^(-s i arcsin(a))</c>. Its modulus is within
            /// <c>|a|</c> of 1, and was a sum whose parts the downcasting rounds at half the working digits:
            /// <c>arsech(10^52 i)</c>, whose real part is <c>10^(-52)</c>, was <c>-pi/2 i</c>, as was
            /// <c>arsech(10^112 (1 + i))</c>, where the logarithm near 1 had evaluated it again with more digits, and
            /// <c>arsech(10^25 i)</c> kept 25 digits. The arcsine near 0 keeps every digit.
            /// https://github.com/asc-community/AngouriMath/issues/2814
            /// </remarks>
            private Complex? OfAnArcoshNearZero(Complex antilogarithm)
            {
                if (ArcoshArgument() is not { } a)
                    return null;
                if (!IsTheValueOf(Antilogarithm, antilogarithm) || a.Evaled is not Complex aValue)
                    return null;
                var size = Magnitude(aValue);
                if (size == long.MinValue || size >= -2)
                    return null;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return null;
                Complex arcsine;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                    arcsine = Number.Arcsin(aValue);
                var (re, im) = (arcsine.RealPart.EDecimal, arcsine.ImaginaryPart.EDecimal);
                if (!re.IsFinite || !im.IsFinite)
                    return null;
                var halfPi = InternalAMExtensions.ConstantCache.Lookup(context).HalfPi;
                // s i (pi/2 - arcsin a) = s Im(arcsin a) + s i (pi/2 - Re(arcsin a)); neither part cancels.
                var below = aValue.ImaginaryPart.EDecimal.Sign < 0;
                var real = below ? im.Negate() : im;
                var imaginary = halfPi.Subtract(re, context);
                return Complex.CreateAtScales(real.RoundToPrecision(context), (below ? imaginary.Negate() : imaginary).RoundToPrecision(context),
                    PeterO.Numbers.EDecimal.Zero, PeterO.Numbers.EDecimal.Zero);
            }

            /// <summary>Whether <c>|numerator / denominator - 1|</c> is below a hundredth, in integers.</summary>
            private static bool IsWithinAHundredthOfOne(PeterO.Numbers.EInteger numerator, PeterO.Numbers.EInteger denominator)
                => denominator.Sign > 0 && numerator.Subtract(denominator).Abs().Multiply(100).CompareTo(denominator) < 0;

            [ConstantField] private static readonly PeterO.Numbers.EContext Rough = PeterO.Numbers.EContext.ForPrecision(8);
            [ConstantField] private static readonly PeterO.Numbers.EDecimal Hundredth = PeterO.Numbers.EDecimal.Create(1, -2);

            /// <summary>
            /// The natural logarithm of <c>(p + q) / (p - q)</c> -- <c>artanh(x)</c>, with <c>p = 1</c> and
            /// <c>q = x</c>, and <c>arcoth(x)</c>, with <c>p = x</c> and <c>q = 1</c> -- for a <c>q/p</c> below
            /// about <c>10^(-2)</c>, as <c>ln(1 + u)</c> with <c>u = 2q / (p - q)</c>, which cancels nothing;
            /// <see langword="null"/> for any other logarithm.
            /// </summary>
            /// <remarks>
            /// The quotient is within <c>2q/p</c> of 1 and was rounded at the working digits, so the logarithm was
            /// short of as many digits as <c>q/p</c> is below 1: <c>artanh(10^(-20))</c> had 80 of a hundred. The
            /// real part of the logarithm, for a complex <c>u</c>, is half of <c>ln(1 + w)</c> with
            /// <c>w = |1 + u|^2 - 1 = 4 Re(p conj(q)) / |p - q|^2</c>, which is 0 where <c>q/p</c> is imaginary.
            /// https://github.com/asc-community/AngouriMath/issues/2689
            /// </remarks>
            private Complex? OfAQuotientNearOne(Complex antilogarithm)
            {
                if (Antilogarithm is not Divf(Sumf(var left, var right), Minusf(var p, var q))
                    || !(left == p && right == q || left == q && right == p))
                    return null;
                if (!IsTheValueOf(Antilogarithm, antilogarithm) || p.Evaled is not Complex pValue || q.Evaled is not Complex qValue)
                    return null;
                var (pSize, qSize) = (Magnitude(pValue), Magnitude(qValue));
                if (pSize == long.MinValue || qSize == long.MinValue || qSize - pSize >= -2)
                    return null;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return null;
                var work = InternalAMExtensions.WithGuardDigits(context, 12);
                Complex u;
                Complex difference;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(work))
                {
                    difference = pValue - qValue;
                    u = Integer.Create(2) * qValue / difference;
                }
                if (u.ImaginaryPart.EDecimal.IsZero)
                    return OneAndLn(u, null, context, work);
                var (pRe, pIm, qRe, qIm) = (pValue.RealPart.EDecimal, pValue.ImaginaryPart.EDecimal, qValue.RealPart.EDecimal, qValue.ImaginaryPart.EDecimal);
                var (dRe, dIm) = (difference.RealPart.EDecimal, difference.ImaginaryPart.EDecimal);
                var w = pRe.Multiply(qRe, work).Add(pIm.Multiply(qIm, work), work).Multiply(4, work)
                    .Divide(dRe.Multiply(dRe, work).Add(dIm.Multiply(dIm, work), work), work);
                return OneAndLn(u, w, context, work);
            }

            /// <summary>
            /// The natural logarithm of a rational within about <c>10^(-2)</c> of 1, from its distance from 1, which
            /// is exact; <see langword="null"/> for any other rational. Rounded to the working digits first, a
            /// rational that is not a terminating decimal kept only the digits of the distance above them:
            /// <c>ln(100000000000000000001/99999999999999999999)</c>, which <c>artanh(10^(-20))</c> evaluates
            /// through, had 80 of a hundred. https://github.com/asc-community/AngouriMath/issues/2689
            /// </summary>
            private static Complex? OfARationalNearOne(Rational rational)
            {
                var ratio = rational.ERational;
                if (ratio.Numerator.Sign <= 0
                    || System.Math.Abs(ratio.Numerator.GetUnsignedBitLengthAsInt64() - ratio.Denominator.GetUnsignedBitLengthAsInt64()) > 1
                    || !IsWithinAHundredthOfOne(ratio.Numerator, ratio.Denominator))
                    return null;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return null;
                var work = InternalAMExtensions.WithGuardDigits(context, 12);
                var distance = ratio.Subtract(PeterO.Numbers.ERational.One).ToEDecimal(work);
                var size = Magnitude(Real.CreateWithoutDowncasting(distance));
                if (size == long.MinValue || size >= -2)
                    return null;
                return Real.CreateWithoutDowncasting(OneAndLn(distance, context));
            }

            /// <summary>
            /// <c>ln(1 + u)</c> for a <c>u</c> below about <c>10^(-2)</c>, to the digits of the context relative to
            /// itself. <paramref name="modulusExcess"/> is <c>|1 + u|^2 - 1</c> where it is known without the
            /// cancellation taking it from <c>u</c> has -- 0 on the unit circle -- and <see langword="null"/> to take it
            /// from <c>u</c>, as <c>2 Re u + |u|^2</c>. <paramref name="negated"/> asks for <c>ln(-(1 + u))</c>, which
            /// has the same real part.
            /// </summary>
            private static Complex? OneAndLn(Complex u, PeterO.Numbers.EDecimal? modulusExcess, PeterO.Numbers.EContext context, PeterO.Numbers.EContext work, bool negated = false)
            {
                var (re, im) = (u.RealPart.EDecimal, u.ImaginaryPart.EDecimal);
                if (!re.IsFinite || !im.IsFinite)
                    return null;
                if (im.IsZero && !negated)
                    return Real.CreateWithoutDowncasting(OneAndLn(re, context));
                // ln |1 + u| is half of ln(1 + w), w = |1 + u|^2 - 1 = 2 re + re^2 + im^2.
                var w = im.IsZero ? null : modulusExcess ?? re.Multiply(2, work).Add(re.Multiply(re, work), work).Add(im.Multiply(im, work), work);
                if (w is { IsFinite: false })
                    return null;
                var lnModulus = w is null ? OneAndLn(re, context) : OneAndLn(w, context).Divide(2, context);
                // The argument of -(1 + u) is pi on the positive real line, the upper side of the cut.
                var argument = negated
                    ? (im.IsZero ? PeterO.Numbers.EDecimal.Zero : im.Negate()).Arctan2(PeterO.Numbers.EDecimal.One.Add(re, work).Negate(), work).RoundToPrecision(context)
                    : im.Arctan2(PeterO.Numbers.EDecimal.One.Add(re, work), work).RoundToPrecision(context);
                return Complex.CreateAtScales(lnModulus, argument, PeterO.Numbers.EDecimal.Zero, PeterO.Numbers.EDecimal.Zero);
            }

            /// <summary>
            /// <c>ln(1 + w)</c> for a <c>w</c> below 1, to the digits of the context relative to itself: <c>1 + w</c>
            /// taken with as many digits more as <c>w</c> is below 1, and <c>w - w^2/2</c> past half the digits, where
            /// the rest is below them.
            /// </summary>
            private static PeterO.Numbers.EDecimal OneAndLn(PeterO.Numbers.EDecimal w, PeterO.Numbers.EContext context)
            {
                if (w.IsZero)
                    return w;
                var precision = context.Precision.ToInt32Unchecked();
                var below = -(w.Exponent.ToInt64Unchecked() + w.UnsignedMantissa.GetDigitCountAsEInteger().ToInt64Unchecked());
                if (below > precision / 2 + 5)
                    return w.Subtract(w.Multiply(w).Divide(2, context), context);
                var wide = Wider(context, precision + (int)System.Math.Max(below, 0) + 10);
                return PeterO.Numbers.EDecimal.One.Add(w, wide).NaturalLogarithm(wide).RoundToPrecision(context);
            }

            /// <summary>
            /// Whether a logarithm, as the working digits give it, may be one of an argument near 1, or of a 0 a
            /// cancellation left, or one to a base near 1: its real part is 0, below <c>10^(-precision/4)</c>, -oo, or
            /// the logarithm is to a base other than e. Asked of every logarithm evaluated, so from the exponent and the
            /// bits of the mantissa alone: comparing the argument with 1, or writing it as a double, was 4.6 kB on each
            /// logarithm of the kernel benchmark's EvalTranscendentalFresh, 12% of it.
            /// </summary>
            private bool MayBeNearOne(Complex logarithm)
            {
                if (Base is not Variable { Name: "e" })
                    return true;
                var re = logarithm.RealPart.EDecimal;
                if (re.IsZero || re.IsInfinity())
                    return true;
                if (!re.IsFinite)
                    return false;
                var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
                if (precision.IsZero || !precision.CanFitInInt32())
                    return false;
                // log10 |re| is below the exponent plus the mantissa's bits times log10 2, and above it less one.
                var magnitude = re.Exponent.ToInt64Unchecked() + (long)(re.Mantissa.GetUnsignedBitLengthAsInt64() * 0.30103) + 1;
                return magnitude < -(precision.ToInt32Unchecked() / 4) + 2;
            }

            /// <summary>
            /// The logarithm where the modulus of the antilogarithm or of the base is within
            /// <c>10^(-precision/4)</c> of 1, taken from both evaluated again with the digits the
            /// logarithm cancels and as many again; <see langword="null"/> anywhere else.
            /// </summary>
            /// <remarks>
            /// <para>
            /// <c>ln(1 + t)</c> is about <c>t</c>, and at the working digits <c>1 + t</c> keeps only
            /// the digits of <c>t</c> above them, so the logarithm is short of as many digits as
            /// <c>t</c> is below 1, and below half of them it was read as the residual of the
            /// cancellation that made it: <c>ln(1 + 10^(-60))</c> was 0, and with it every area
            /// function past <c>10^50</c>, which are logarithms of <c>1 + 1/x</c> --
            /// <c>arcoth(10^60)</c> and <c>arcsch(10^60)</c> were 0 where they are <c>10^(-60)</c>.
            /// A logarithm of 1 that is a residual, <c>ln(sqrt(2)^2/2)</c>, stays one with more
            /// digits, and is 0 still. https://github.com/asc-community/AngouriMath/issues/2677
            /// </para>
            /// <para>
            /// Where the distance from 1 is below the working digits it is not known, nor where a sum that is
            /// not exact arithmetic evaluated to 0, which may be what its cancellation left of a number
            /// below the working digits: arsinh(-10^60 i) is the logarithm of
            /// <c>-10^60 i + sqrt(1 - 10^120)</c>, which is <c>-5 * 10^(-61) i</c>, and was ln(0), -oo.
            /// There the digits are doubled, and twenty more, twice at most -- what a sum leaves at the digits it is
            /// made at is its residual below half of them, so a cancellation of terms of 10^60 to 10^(-61) needs
            /// 242 -- and the logarithm is taken at the digits the distance they place asks for.
            /// </para>
            /// <para>
            /// The residual is the downcasting's
            /// (<a href="https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225">#1019</a>),
            /// and the digits a logarithm near 1 needs are what evaluation to a requested accuracy
            /// asks for in v3.
            /// </para>
            /// </remarks>
            private Complex? NearOneWithMoreDigits(Complex @base, Complex antilogarithm)
            {
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return null;
                var precision = context.Precision.ToInt32Unchecked();
                // Not a 1 that an expression evaluated to, although the downcasting rounds e^(10^(-60)) onto 1:
                // evaluating each such 1 again cost limitcheck 15% of its time.
                // A decimal written in either argument -- a root the solver wrote as ln(a + b i) with a and b to the
                // working digits -- carries no more digits than those, and evaluated again it is the same decimal:
                // what it places below them is its own rounding, |a + b i| - 1 of about 10^(-101) where the root is
                // real, and the logarithm is a residual there as before.
                // A base is taken near 1 only where its distance is placed: one that is 1 to the working digits is
                // not looked for below them. erf(10000), 1 within 10^(-10^8), was evaluated again for 0.3 s on each
                // logarithm to it, and log(100, 100) as a base was evaluated again too.
                var baseDistance = DistanceFromOne(@base, context) is { } near && IsPlaced(near, precision) ? near : ((PeterO.Numbers.EDecimal, bool)?)null;
                var distance = (baseDistance, DistanceFromOne(antilogarithm, context)) switch
                {
                    ({ } first, { } second) => first.Item1.CompareTo(second.Value) >= 0 ? first : second,
                    (var first, var second) => first ?? second,
                };
                var zeroOfASum = Antilogarithm is Sumf or Minusf && IsExactlyZero(antilogarithm);
                if (distance is null && !zeroOfASum)
                    return null;
                var inexact = HasADecimal(Base) || HasADecimal(Antilogarithm);
                var unknown = zeroOfASum && !inexact && !IsExactArithmetic(Antilogarithm);
                if (distance is null && !unknown)
                    return null;
                // Evaluated again only where the two numbers are the values of the two arguments, and not of one
                // element of a set or a matrix the arguments are.
                if (!IsTheValueOf(Base, @base) || !IsTheValueOf(Antilogarithm, antilogarithm))
                    return null;
                var digits = DigitsFor(distance, precision, precision, inexact);
                if (digits <= precision)
                    return null;
                while (true)
                {
                    var wide = Wider(context, digits);
                    using var _ = MathS.Settings.DecimalPrecisionContext.Set(wide);
                    if (Base.Evaled is not Complex wideBase || Antilogarithm.Evaled is not Complex wideAntilogarithm)
                        return null;
                    wideBase = AtTheContext(wideBase, wide);
                    wideAntilogarithm = AtTheContext(wideAntilogarithm, wide);
                    var wideDistance = DistanceFromOne(wideBase, wideAntilogarithm, wide);
                    var stillUnknown = unknown && IsExactlyZero(wideAntilogarithm);
                    var needed = stillUnknown || wideDistance is not null ? DigitsFor(stillUnknown ? null : wideDistance, digits, precision, inexact) : digits;
                    if (needed > digits)
                    {
                        digits = needed;
                        continue;
                    }
                    var logarithm = Number.Log(wideBase, wideAntilogarithm);
                    var re = logarithm.RealPart.EDecimal.RoundToPrecision(context);
                    var im = logarithm.ImaginaryPart.EDecimal.RoundToPrecision(context);
                    // What the wider digits left is no residual at the working ones.
                    return Complex.CreateAtScales(re, im, PeterO.Numbers.EDecimal.Zero, PeterO.Numbers.EDecimal.Zero);
                }
            }

            /// <summary>
            /// Whether <paramref name="value"/> is the value of <paramref name="argument"/>, and not of one element of a
            /// set or a matrix it is. Compared as numbers and not as references: the value of a node many expressions
            /// share -- e, the base of every ln -- is cached for two settings at a time, and another thread evaluating
            /// under other settings puts another object there between the two reads. Compared as references, the 1e-50
            /// real part of arsech(10^50 i) was lost now and then. https://github.com/asc-community/AngouriMath/issues/2765
            /// </summary>
            private static bool IsTheValueOf(Entity argument, Complex value)
                => argument.Evaled is var evaluated && (ReferenceEquals(evaluated, value) || evaluated is Complex && evaluated.Equals(value));

            /// <summary>Whether <paramref name="expression"/> has a number in it that is not exact.</summary>
            private static bool HasADecimal(Entity expression)
            {
                foreach (var node in expression.Nodes)
                    if (node is Number { IsExact: false })
                        return true;
                return false;
            }

            private static bool IsExactlyZero(Complex number)
                => number.ImaginaryPart.EDecimal.IsZero && number.RealPart.EDecimal.IsZero;

            /// <summary>
            /// Whether <paramref name="expression"/> is exact numbers in sums, differences, products, quotients and
            /// whole powers, whose value is exact and is not evaluated again.
            /// </summary>
            private static bool IsExactArithmetic(Entity expression)
            {
                foreach (var node in expression.Nodes)
                    if (node is not (Number { IsExact: true } or Sumf or Minusf or Mulf or Divf or Powf(_, Integer)))
                        return false;
                return true;
            }

            /// <summary>
            /// The larger of <c>||z|^2 - 1|</c> over the base and the antilogarithm, for those of the two within
            /// <c>10^(-precision/4)</c> of it; <see langword="null"/> where neither is. An integer is 1 exactly or far
            /// from it, and is neither; a rational's distance is exact.
            /// </summary>
            private static (PeterO.Numbers.EDecimal Value, bool Exact)? DistanceFromOne(Complex @base, Complex antilogarithm, PeterO.Numbers.EContext context)
                => (DistanceFromOne(@base, context), DistanceFromOne(antilogarithm, context)) switch
                {
                    ({ } first, { } second) => first.Value.CompareTo(second.Value) >= 0 ? first : second,
                    (var first, var second) => first ?? second,
                };

            /// <summary>Whether a distance from 1 is known at <paramref name="precision"/> digits and is not 0.</summary>
            private static bool IsPlaced((PeterO.Numbers.EDecimal Value, bool Exact) distance, int precision)
                => !distance.Value.IsZero && (distance.Exact || distance.Value.CompareTo(PeterO.Numbers.EDecimal.Create(1, -(precision - 10))) >= 0);

            private static (PeterO.Numbers.EDecimal Value, bool Exact)? DistanceFromOne(Complex number, PeterO.Numbers.EContext context)
            {
                if (number is Integer)
                    return null;
                var (re, im) = (number.RealPart.EDecimal, number.ImaginaryPart.EDecimal);
                if (!re.IsFinite || !im.IsFinite)
                    return null;
                // In doubles first, which settles all but the numbers near the unit circle.
                var (reD, imD) = (re.ToDouble(), im.ToDouble());
                if (System.Math.Abs(reD * reD + imD * imD - 1) > 1e-6)
                    return null;
                // A number whose parts are both rational has its distance exactly: 3/5 + 4/5 i is on the circle.
                var exact = number.RealPart is Rational && number.ImaginaryPart is Rational;
                var distance = exact
                    ? ((Rational)number.RealPart).ERational.Multiply(((Rational)number.RealPart).ERational)
                        .Add(((Rational)number.ImaginaryPart).ERational.Multiply(((Rational)number.ImaginaryPart).ERational))
                        .Subtract(PeterO.Numbers.ERational.One).Abs().ToEDecimal(context)
                    // Exactly, and rounded after: rounded at each step, the square of a hundred digits of sqrt(51)/10 is
                    // 0.51 exactly, and -7/10 + sqrt(51)/10 i was exactly 1 rather than 1 within its parts' rounding.
                    : re.Multiply(re).Add(im.Multiply(im)).Subtract(PeterO.Numbers.EDecimal.One).Abs().RoundToPrecision(context);
                return distance.CompareTo(PeterO.Numbers.EDecimal.Create(1, -(context.Precision.ToInt32Unchecked() / 4))) < 0
                    ? (distance, exact) : null;
            }

            /// <summary>
            /// The digits at which a logarithm of a number <paramref name="measured"/> from the unit circle, measured
            /// at <paramref name="measuredAt"/> digits, keeps <paramref name="precision"/> of its own and is above half
            /// of them: <c>precision + k</c> and <c>2k</c>, for <c>10^(-k)</c> the distance, and ten more, up to twenty
            /// times the precision. An exact distance of 0 is on the circle, and a decimal one within ten digits of the
            /// last it is known to -- those it was measured at, or the working digits where <paramref name="inexact"/>
            /// says an argument has a decimal written in it -- is its parts' rounding: either keeps
            /// <paramref name="measuredAt"/>. A decimal distance further below, 0 among them, or none, is not known, and
            /// the digits are doubled and twenty more, up to four times the precision and sixty more, and not at all for
            /// a written decimal, whose digits evaluating again does not add to.
            /// </summary>
            private static int DigitsFor((PeterO.Numbers.EDecimal Value, bool Exact)? measured, int measuredAt, int precision, bool inexact)
            {
                // A written decimal is known to the working digits alone, whatever the digits it is measured at.
                var knownTo = inexact ? precision : measuredAt;
                var doubled = inexact ? measuredAt : 2 * measuredAt + 20 <= 4 * precision + 60 ? 2 * measuredAt + 20 : measuredAt;
                if (measured is { } onTheCircle && onTheCircle.Exact && onTheCircle.Value.IsZero)
                    return measuredAt;
                if (measured is not var (distance, exact) || distance.IsZero)
                    return doubled;
                if (!exact && distance.CompareTo(PeterO.Numbers.EDecimal.Create(1, -(knownTo - 10))) < 0)
                    // Within ten digits either side of the last it was measured to, it is what rounding the parts
                    // leaves of a modulus that is 1, as -7/10 + sqrt(51)/10 i has, and more digits leave it at their
                    // own last: so it stays. Further below it is no rounding of the parts, and is not known.
                    return distance.CompareTo(PeterO.Numbers.EDecimal.Create(1, -(knownTo + 10))) < 0 ? doubled : measuredAt;
                var below = -(distance.Exponent.ToInt32Checked() + distance.UnsignedMantissa.GetDigitCountAsEInteger().ToInt32Checked()) + 1;
                return System.Math.Min(System.Math.Max(precision + below, 2 * below + 10) + 10, 20 * precision);
            }

            /// <inheritdoc cref="InternalAMExtensions.Wider"/>
            private static PeterO.Numbers.EContext Wider(PeterO.Numbers.EContext context, int digits)
                => InternalAMExtensions.Wider(context, digits);

            /// <summary>
            /// <paramref name="number"/> with each rational part written at <paramref name="context"/>'s digits: a
            /// rational's decimal is the one it was made with, which for a literal is the working digits.
            /// </summary>
            private static Complex AtTheContext(Complex number, PeterO.Numbers.EContext context)
            {
                if (number.RealPart is not Rational && number.ImaginaryPart is not Rational || number is Integer)
                    return number;
                static PeterO.Numbers.EDecimal Part(Real part, PeterO.Numbers.EContext context)
                    => part is Rational { ERational: var ratio } ? ratio.ToEDecimal(context) : part.EDecimal;
                var (re, im) = (Part(number.RealPart, context), Part(number.ImaginaryPart, context));
                return im.IsZero ? Real.CreateWithoutDowncasting(re) : Complex.CreateAtScales(re, im, PeterO.Numbers.EDecimal.Zero, PeterO.Numbers.EDecimal.Zero);
            }

            /// <summary>
            /// The argument of <c>-1</c>, <c>i</c> or <c>-i</c>, in <c>(-pi; pi]</c>, and
            /// <see langword="null"/> for any other number. These are the only numbers on the unit
            /// circle, besides 1, whose argument is a rational multiple of pi and whose parts are
            /// rational, so the answer is exact without evaluating anything.
            /// </summary>
            internal static Entity? UnitCircleArgument(Complex point)
                => point == Integer.MinusOne ? MathS.pi
                 : point == MathS.i ? MathS.pi / 2
                 : point == -MathS.i ? -MathS.pi / 2
                 : null;
        }

        public partial record DoubleFactorialf
        {
            // Defined on the integers but the negative even ones.
            private protected override Entity IntrinsicCondition =>
                Argument.In(MathS.Sets.Z) & (Argument >= -1 | !new Dividesf(Integer.Create(2), Argument));

            // The largest argument multiplied out exactly. Past it the node is kept, as a whole power
            // with a huge exponent is: https://github.com/asc-community/AngouriMath/issues/1448
            private const int MaxExactArgument = 10000;

            // n (n - 2) ... down to 1 or 2, and 0!! = (-1)!! = 1. Below that n!! = (n + 2)!!/(n + 2), so
            // (-3)!! is -1 and (-5)!! is 1/3; a negative even n has none. Off the integers there is no
            // value: the gamma extension does not give 0!! = 1, so no extension is this function's.
            private static Entity? OfANumber(Complex number)
            {
                PeterO.Numbers.EInteger whole;
                if (number is Integer integer)
                    whole = integer.EInteger;
                else if (number is Real { EDecimal: var value } && value.IsFinite && value.IsInteger())
                    whole = value.ToEInteger();
                else
                    return Real.NaN;
                if (whole.Abs().CompareTo(PeterO.Numbers.EInteger.FromInt32(MaxExactArgument)) > 0)
                    return null;
                var n = whole.ToInt32Checked();
                if (n >= 0)
                {
                    var product = PeterO.Numbers.EInteger.One;
                    for (var k = n; k > 1; k -= 2)
                        product *= k;
                    return Integer.Create(product);
                }
                if (n % 2 == 0)
                    return Real.NaN;
                var denominator = PeterO.Numbers.EInteger.One;
                for (var j = n + 2; j <= -1; j += 2)
                    denominator *= j;
                return Rational.Create(PeterO.Numbers.EInteger.One, denominator);
            }

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument, a => a is Complex number ? OfANumber(number) : null,
                    (@this, a) => ((DoubleFactorialf)@this).New(a), isExact);
        }

        public partial record Factorialf
        {
            /// <summary>
            /// The largest <c>|2 n|</c> for which <c>(n - 1/2)!</c> is written out as a rational times <c>sqrt(pi)</c>. The
            /// rational's numerator is <c>(2 n - 1)!</c>, of about <c>2 n log2(2 n / e)</c> bits, which at <c>2 n = 10^5</c>
            /// took a second and at <c>6 * 10^5</c> more than twenty. Past it the factorial stays written. It was never built
            /// that large before: past the decimals' exponent range, which <c>gamma(25000.5)</c> is near, the factorial
            /// evaluated to <c>+oo</c> and was taken as that.
            /// https://github.com/asc-community/AngouriMath/issues/2753
            /// </summary>
            private const int MaxHalfIntegerFactorial = 50_000;

            // Factorial is defined for non-negative integers in the traditional sense,
            // but extends to complex numbers via the gamma function: n! = Γ(n+1)
            // The gamma function has poles at negative integers, so factorial is undefined there,
            // and only there. The condition asked for a real argument as well, though i! is
            // 0.498 - 0.155i, so x!/x! simplified to 1 provided x in RR, which has no value at i.
            // Off the integers x >= 0 may have no truth value and x in ZZ is false, so the implication
            // is true. It is written as Simplify writes it, so that a quotient's x! = 0, which Simplify
            // reads as False under this same condition, folds into it.
            // https://github.com/asc-community/AngouriMath/issues/2256
            private protected override Entity IntrinsicCondition =>
                new Impliesf(Argument.In(MathS.Sets.Z), Argument >= 0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                !isExact && AnArgumentNearAPole(Argument, 1, firstPole: -1) is { } sum ? Number.Factorial(sum) :
                ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex c when !isExact => Number.Factorial(c),
                        Rational({ Numerator: var num, Denominator: var den }) when den.Equals(2) && num.Abs().CompareTo(PeterO.Numbers.EInteger.FromInt32(MaxHalfIntegerFactorial)) <= 0
                            && (num + 1) / 2 is var en => (
                            en > 0
                            // (+n - 1/2)! = (2n-1)!/(2^(2n-1)(n-1)!)*sqrt(pi)
                            // also 2n-1 is the numerator
                            ? Rational.Create(num.Factorial(), PeterO.Numbers.EInteger.FromInt32(2).Pow(num) * (en - 1).Factorial())
                            // (-n - 1/2)! = (-4)^n*n!/(2n)!*sqrt(pi)
                            : Rational.Create(PeterO.Numbers.EInteger.FromInt32(-4).Pow(-en) * (-en).Factorial(), (2 * -en).Factorial())
                        ) * MathS.Sqrt(MathS.pi),
                        _ => null
                    },
                    (@this, a) => ((Factorialf)@this).New(a), isExact);
        }

        public partial record Binomialf
        {
            // Defined for every whole k, whatever n is, by the falling factorial; for any other
            // k it is Γ(n + 1)/(Γ(k + 1) Γ(n - k + 1)), which has no value where n is a negative
            // whole number and a value everywhere else, the reciprocal gamma being entire.
            private protected override Entity IntrinsicCondition =>
                Lower.In(MathS.Sets.Z) | !(Upper.In(MathS.Sets.Z) & Upper < 0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnTwoArguments(Upper, Lower,
                    (n, k) => (n, k) switch
                    {
                        // A binomial coefficient with a written matrix in it is a matrix, taken entry by entry:
                        // binomial([3, 4], 0) was the number 1, where it is [1, 1]. Left to ExpandOnTwoArguments, which
                        // spreads it over the entries; and one of a matrix not written out, which has no entries to
                        // spread over, is left written. https://github.com/asc-community/AngouriMath/issues/2949
                        (Matrix, _) or (_, Matrix) => null,
                        (var top, Integer) when Functions.ProductsOfMatrices.IsAMatrixOtherThanAnEntry(top) => null,
                        (_, Integer { EInteger.Sign: < 0 }) => Integer.Create(0),
                        (Integer top, Integer bottom) when top.EInteger.Sign >= 0 && bottom.EInteger.CompareTo(top.EInteger) > 0 => Integer.Create(0),
                        // The falling factorial over k!, exact for any number n and any whole k,
                        // negative n included: binomial(-1, 3) = (-1)(-2)(-3)/3! = -1.
                        (Number top, Integer bottom) when bottom.EInteger.CanFitInInt32() => FallingFactorialOver(top, bottom.EInteger.ToInt32Unchecked()),
                        (_, Integer { IsZero: true }) => Integer.Create(1),
                        // A k that is not whole has no value with a negative whole n, a pole of Γ(n + 1).
                        (Integer { EInteger.Sign: < 0 }, Complex bottom) when bottom is not Integer => MathS.NaN,
                        // And is 0 where n - k is a negative whole number, a pole of Γ(n - k + 1), where the
                        // reciprocal gamma is 0: binomial(1/2, 3/2) is 0.
                        (Complex top, Complex bottom) when bottom is not Integer && FactorialPowers.Unrounded(top, (Complex)(-bottom)) is Integer { EInteger.Sign: < 0 } => Integer.Zero,
                        // Through the gamma function only numerically: there is no exact form. A whole n
                        // takes it too: binomial(3, 1/2) is 32/(5 pi).
                        (Complex top, Complex bottom) when !isExact
                            && FactorialPowers.QuotientOfFactorials([top], [bottom, FactorialPowers.Unrounded(top, (Complex)(-bottom))]) is { } quotient
                            => quotient,
                        _ => null
                    },
                    (@this, a, b) => ((Binomialf)@this).New(a, b), isExact);

            // As binomial(n, i) for each i up to k, each the last times (n - i)/(i + 1), with no bound
            // on the exponent and rounded into the caller's context at the end. As the falling
            // factorial over k!, both left the range long before the quotient did: binomial(pi, 2000)
            // was +oo/+oo, which is NaN, where it is 2.1e-14; and k! was built exactly to be divided.
            private static Entity FallingFactorialOver(Number n, int k)
            {
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                Entity product = Integer.Create(1);
                using (MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(context)))
                    for (var i = 0; i < k; i++)
                    {
                        product = (product * (n - Integer.Create(i)) / Integer.Create(i + 1)).Evaled;
                        Core.Multithreading.MultithreadingFunctional.ExitIfCancelled();
                    }
                return product switch
                {
                    Rational exact => exact,
                    Real real => Real.CreateAtScale(real.EDecimal.RoundToPrecision(context), PeterO.Numbers.EDecimal.Zero),
                    Complex complex => Complex.CreateAtScales(complex.RealPart.EDecimal.RoundToPrecision(context),
                                                              complex.ImaginaryPart.EDecimal.RoundToPrecision(context),
                                                              PeterO.Numbers.EDecimal.Zero, PeterO.Numbers.EDecimal.Zero),
                    var other => other,
                };
            }
        }

        public partial record FallingFactorialf
        {
            // Defined for every whole order n >= 0; for a negative whole n where no factor of
            // (x + 1) (x + 2) ... (x - n) vanishes; for any other n where Γ(x + 1) is, which is
            // everywhere but the negative whole numbers.
            private protected override Entity IntrinsicCondition =>
                Order.In(MathS.Sets.Z) & (Order >= 0 | !(Argument.In(MathS.Sets.Z) & Argument >= Order & Argument <= -1))
                | !Order.In(MathS.Sets.Z) & !(Argument.In(MathS.Sets.Z) & Argument < 0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnTwoArguments(Argument, Order,
                    (x, n) => (x, n) switch
                    {
                        (_, Integer { IsZero: true }) => Integer.One,
                        (Number value, Integer order) => FactorialPowers.OfAWholeOrder(value, order, falling: true),
                        // Γ(x + 1)/Γ(x - n + 1): no value at a pole of the numerator, and 0 at one of
                        // the denominator, whose reciprocal vanishes there.
                        (Integer { EInteger.Sign: < 0 }, Number) => MathS.NaN,
                        (Complex value, Complex order) when FactorialPowers.Unrounded(value, (Complex)(-order)) is Integer { EInteger.Sign: < 0 } => Integer.Zero,
                        (Complex value, Complex order) when !isExact
                            && FactorialPowers.QuotientOfFactorials([value], [FactorialPowers.Unrounded(value, (Complex)(-order))]) is { } quotient
                            => quotient,
                        _ => null
                    },
                    (@this, x, n) => ((FallingFactorialf)@this).New(x, n), isExact);
        }

        public partial record RisingFactorialf
        {
            // Defined for every whole order n >= 0; for a negative whole n where no factor of
            // (x - 1) (x - 2) ... (x + n) vanishes; for any other n where Γ(x + n) is, which is
            // everywhere but where x + n is a whole number not above 0.
            private protected override Entity IntrinsicCondition =>
                Order.In(MathS.Sets.Z) & (Order >= 0 | !(Argument.In(MathS.Sets.Z) & Argument >= 1 & Argument <= -Order))
                | !Order.In(MathS.Sets.Z) & !((Argument + Order).In(MathS.Sets.Z) & Argument + Order <= 0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnTwoArguments(Argument, Order,
                    (x, n) => (x, n) switch
                    {
                        (_, Integer { IsZero: true }) => Integer.One,
                        (Number value, Integer order) => FactorialPowers.OfAWholeOrder(value, order, falling: false),
                        // Γ(x + n)/Γ(x): no value at a pole of the numerator, and 0 at one of the
                        // denominator.
                        (Complex value, Complex order) when FactorialPowers.Unrounded(value, order) is Integer { EInteger.Sign: <= 0 } => MathS.NaN,
                        (Integer { EInteger.Sign: <= 0 }, Number) => Integer.Zero,
                        (Complex value, Complex order) when !isExact
                            && FactorialPowers.QuotientOfFactorials([FactorialPowers.Unrounded(FactorialPowers.Unrounded(value, order), Integer.MinusOne)],
                                [FactorialPowers.Unrounded(value, Integer.MinusOne)]) is { } quotient
                            => quotient,
                        _ => null
                    },
                    (@this, x, n) => ((RisingFactorialf)@this).New(x, n), isExact);
        }

        /// <summary>The falling and the rising factorial of a number to a whole order, as products.</summary>
        private static class FactorialPowers
        {
            /// <summary>How long a product is built before the node is left as written.</summary>
            private const int LongestProduct = 10000;

            /// <summary>
            /// <c>x (x - 1) ... (x - n + 1)</c> falling and <c>x (x + 1) ... (x + n - 1)</c> rising for
            /// <c>n &gt; 0</c>, and for <c>n &lt; 0</c> the reciprocal of <c>(x + 1) ... (x - n)</c>
            /// falling and of <c>(x - 1) ... (x + n)</c> rising, <c>NaN</c> where a factor vanishes.
            /// </summary>
            internal static Entity? OfAWholeOrder(Number x, Integer order, bool falling)
            {
                if (order.EInteger.Abs().CompareTo(PeterO.Numbers.EInteger.FromInt32(LongestProduct)) > 0)
                    return null;
                var n = order.EInteger.ToInt32Checked();
                var step = falling == n > 0 ? -1 : 1;
                Entity product = Integer.One;
                for (var i = 0; i < System.Math.Abs(n); i++)
                {
                    var factor = (x + Integer.Create(n > 0 ? step * i : step * (i + 1))).Evaled;
                    if (n < 0 && factor is Complex { IsZero: true })
                        return MathS.NaN;
                    product = (product * factor).Evaled;
                }
                return n > 0 ? product : (Integer.One / product).Evaled;
            }

            /// <summary>
            /// The product of the factorials of <paramref name="over"/> over that of <paramref name="under"/>,
            /// numerically, or null where one of them has no value. Each factorial and the quotient are
            /// taken at the caller's precision with no bound on the exponent, and rounded into the
            /// caller's context only at the end: the factorials leave its range long before the quotient
            /// does, and in it <c>binomial(10000, 1.43)</c> was <c>+oo/+oo</c>, which is <c>NaN</c>, where
            /// it is about 414190. A whole number is taken as a decimal, whose factorial is not built
            /// exactly once it is large. Real arguments are taken as decimals throughout: a complex
            /// product adds a zero imaginary part's terms, and adding to a number whose exponent is in
            /// the millions aligns the two digit by digit, which made <c>binomial(10000000, 1.43)</c>
            /// take longer than twenty seconds. The quotient is made as one that cancels nothing, and is
            /// never rounded onto zero: made as any number, a value under the downcasting tolerance was
            /// taken for a residual, and <c>fallingfactorial(0.5, -100.5)</c>, 9.4e-161, was <c>0</c>.
            /// </summary>
            internal static Complex? QuotientOfFactorials(Complex[] over, Complex[] under)
            {
                // A factorial past the special functions' reach is worked through its digits with no bound on the
                // exponent, and did not return; it was +oo there before, and the node was left as written.
                // https://github.com/asc-community/AngouriMath/issues/2668
                foreach (var x in over.Concat(under))
                    if (!ReferenceEquals(Number.WithinTheSpecialFunctionsReach(x), x))
                        return null;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var unbounded = InternalAMExtensions.WithUnboundedExponents(context);
                // Onto a rational only where it can be one; elsewhere a value near one is that value and no rounding:
                // binomial(1/2 + 10^(-60), -1/2), about 1/2 - 1.9 10^(-61), was 1/2. To go with the downcasting in v3:
                // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                // https://github.com/asc-community/AngouriMath/issues/3040
                var ontoARational = over.All(IsWholeOrHalfWhole) && under.All(IsWholeOrHalfWhole);
                if (over.All(static x => x is Real) && under.All(static x => x is Real))
                {
                    var real = PeterO.Numbers.EDecimal.One;
                    using (MathS.Settings.DecimalPrecisionContext.Set(unbounded))
                    {
                        foreach (var x in over)
                            if (((Real)x).EDecimal.Factorial(unbounded) is { IsFinite: true } factorial) real = real.Multiply(factorial, unbounded); else return null;
                        foreach (var x in under)
                            if (((Real)x).EDecimal.Factorial(unbounded) is { IsFinite: true } factorial) real = real.Divide(factorial, unbounded); else return null;
                    }
                    return ontoARational ? Real.CreateAtScale(real.RoundToPrecision(context), PeterO.Numbers.EDecimal.Zero)
                        : Real.CreateAtScaleNotOntoARational(real.RoundToPrecision(context), PeterO.Numbers.EDecimal.Zero);
                }
                Complex quotient = Integer.One;
                using (MathS.Settings.DowncastingEnabled.Set(false))
                using (MathS.Settings.DecimalPrecisionContext.Set(unbounded))
                {
                    foreach (var x in over)
                        if (FactorialOf(x, unbounded) is { } factorial) quotient *= factorial; else return null;
                    foreach (var x in under)
                        if (FactorialOf(x, unbounded) is { } factorial) quotient /= factorial; else return null;
                }
                return ontoARational
                    ? Complex.CreateAtScales(quotient.RealPart.EDecimal.RoundToPrecision(context),
                                              quotient.ImaginaryPart.EDecimal.RoundToPrecision(context),
                                              PeterO.Numbers.EDecimal.Zero, PeterO.Numbers.EDecimal.Zero)
                    : Complex.CreateAtScalesNotOntoARational(quotient.RealPart.EDecimal.RoundToPrecision(context),
                                              quotient.ImaginaryPart.EDecimal.RoundToPrecision(context),
                                              PeterO.Numbers.EDecimal.Zero, PeterO.Numbers.EDecimal.Zero);
            }

            /// <summary>
            /// Whether <paramref name="x"/> is a whole or half-whole real number, where the factorial is a rational or a
            /// rational times <c>sqrt(pi)</c>: a quotient of factorials is a rational only of such arguments, as
            /// <c>binomial(1/2, -1/2)</c> is <c>1/2</c>, and is rounded onto one only there. A decimal is so where it is
            /// written so. https://github.com/asc-community/AngouriMath/issues/3040
            /// </summary>
            private static bool IsWholeOrHalfWhole(Complex x)
                => x is Rational { ERational.Denominator: var denominator } ? denominator.CompareTo(2) <= 0
                 : x is Real { EDecimal: var value } && value.IsFinite && value.Multiply(2).IsInteger();

            /// <summary>
            /// <paramref name="a"/> + <paramref name="b"/>, an argument a quotient of factorials is taken at, not rounded
            /// onto a rational: <c>10^(-60) sqrt(3) - 1/2</c> was <c>-1/2</c>, and <c>catalannumber(10^(-60) sqrt(3))</c>,
            /// about <c>1 - 1.7 10^(-60)</c>, came out <c>1 + 2.4 10^(-60)</c>, the quotient's change lost and only that
            /// of <c>4^n</c> kept; <c>risingfactorial(10^(-60) sqrt(3), 1/2)</c> was at a pole and not evaluated. Two real
            /// decimals are added exactly, so that the factorial has every digit of the distance from a pole: at the working
            /// digits <c>10^(-60) sqrt(3) - 1</c> kept forty of its sixty, and so did the value.
            /// https://github.com/asc-community/AngouriMath/issues/3040
            /// </summary>
            internal static Complex Unrounded(Complex a, Complex b)
            {
                // Exact parts add exactly, and are not rounded: so they are added as ever, whole where the sum is whole.
                if (HasExactParts(a) && HasExactParts(b))
                    return (Complex)(a + b);
                if (AsAnExactDecimal(a) is { } x && AsAnExactDecimal(b) is { } y
                    && (x.IsZero || y.IsZero || x.Exponent.Subtract(y.Exponent).Abs().CompareTo(MostDigitsCancelled) <= 0))
                    // A whole sum is that integer, which is no rounding: binomial(0.5, 2.5) is 0 there.
                    return x.Add(y) is var sum && sum.IsInteger() ? Integer.Create(sum.ToEInteger()) : Real.CreateWithoutDowncasting(sum);
                using (MathS.Settings.DowncastingEnabled.Set(false))
                    return (Complex)(a + b);

                static bool HasExactParts(Complex x) => x is Rational || x.RealPart is Rational && x.ImaginaryPart is Rational;

                // A real number's decimal, where it is that number: a rational's only where it ends.
                static PeterO.Numbers.EDecimal? AsAnExactDecimal(Complex x)
                    => x is Rational { ERational: var q }
                        ? PeterO.Numbers.EDecimal.FromEInteger(q.Numerator).Divide(PeterO.Numbers.EDecimal.FromEInteger(q.Denominator)) is { IsFinite: true } exact ? exact : null
                        : x is Real { EDecimal: { IsFinite: true } value } ? value : null;
            }

            /// <summary>The largest difference of exponents <see cref="Unrounded"/> adds two decimals across exactly.</summary>
            private const int MostDigitsCancelled = 2000;

            private static Complex? FactorialOf(Complex x, PeterO.Numbers.EContext context)
            {
                var factorial = x is Real real ? Real.Create(real.EDecimal.Factorial(context)) : Number.Factorial(x);
                return factorial.IsNaN ? null : factorial;
            }
        }

        public partial record CatalanNumberf
        {
            // Defined everywhere but at a negative half-integer, a pole of Γ(n + 1/2).
            private protected override Entity IntrinsicCondition =>
                !((Argument + Rational.Create(1, 2)).In(MathS.Sets.Z) & Argument < 0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Integer { EInteger: var n } when n.Sign >= 0 && n.CompareTo(PeterO.Numbers.EInteger.FromInt32(LargestIndex)) <= 0
                            => Integer.Create(n.Multiply(2).Factorial() / (n.Factorial() * (n + 1).Factorial())),
                        Integer { EInteger: var n } when n.Sign >= 0 => null,
                        // 4^n Γ(n + 1/2) / (√π Γ(n + 2)): Γ(n + 2) has a pole at every whole number
                        // below -1, where its reciprocal vanishes, and at -1 the two poles cancel to -1/2.
                        Integer { EInteger: var n } when n.Equals(PeterO.Numbers.EInteger.FromInt32(-1)) => Rational.Create(-1, 2),
                        Integer => Integer.Zero,
                        Complex value when FactorialPowers.Unrounded(value, Rational.Create(1, 2)) is Integer { EInteger.Sign: <= 0 } => MathS.NaN,
                        // The two gammas as one quotient, and 4^n times it with no bound on the exponent:
                        // each gamma left the range from n near 450, where the number is near 1e267, and
                        // catalannumber(500.5) was +oo/+oo, which is NaN.
                        Complex value when !isExact
                            && FactorialPowers.QuotientOfFactorials([FactorialPowers.Unrounded(value, Rational.Create(-1, 2))], [FactorialPowers.Unrounded(value, Integer.One)]) is { } quotient
                            => FourToThePowerTimes(value, quotient),
                        _ => null
                    },
                    (@this, a) => ((CatalanNumberf)@this).New(a), isExact);

            /// <summary>How far a Catalan number is computed exactly before the node is left as written.</summary>
            private const int LargestIndex = 1000;

            /// <summary>
            /// <c>4^n quotient / √π</c>. For a real <paramref name="n"/>, formed in decimals with no bound on the exponent
            /// and rounded into the context: no number is made of the power itself, which for <c>n = 10^20</c> has an
            /// exponent near 6e19 and cannot be read as the integer a number checks it for. A complex one is formed in
            /// the context, as it was.
            /// </summary>
            private static Entity FourToThePowerTimes(Complex n, Complex quotient)
            {
                if (n is not Real { EDecimal: var power } || quotient is not Real { EDecimal: var ratio })
                    return (MathS.Pow(4, n) * quotient / MathS.Sqrt(MathS.pi)).Evaled;
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                var unbounded = InternalAMExtensions.WithUnboundedExponents(context);
                var value = PeterO.Numbers.EDecimal.FromInt32(4).Pow(power, unbounded).Multiply(ratio, unbounded)
                    .Divide(PeterO.Numbers.EDecimal.PI(unbounded).Sqrt(unbounded), unbounded);
                // Not onto a rational but at a whole n, the only real n where the number is one: catalannumber(1 + 10^(-60)),
                // about 1 + 5 10^(-61), was 1. A decimal n is whole where it is written so. To go with the downcasting in v3:
                // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                // https://github.com/asc-community/AngouriMath/issues/3040
                return n is Integer || n is not Rational && power.IsInteger()
                    ? Real.CreateAtScale(value.RoundToPrecision(context), PeterO.Numbers.EDecimal.Zero)
                    : Real.CreateAtScaleNotOntoARational(value.RoundToPrecision(context), PeterO.Numbers.EDecimal.Zero);
            }
        }

        public partial record HarmonicNumberf
        {
            // No value at a negative integer n, a pole of ζ(m, n + 1), but for a whole order m <= 0,
            // where it is a polynomial in n.
            private protected override Entity IntrinsicCondition =>
                !(Argument.In(MathS.Sets.Z) & Argument < 0) | (Order.In(MathS.Sets.Z) & Order <= 0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnTwoArguments(Argument, Order,
                    (n, m) => (n, m) switch
                    {
                        // A whole n >= 0: the sum, exact for a rational order.
                        (Integer { EInteger: var whole }, Number order) when whole.Sign >= 0 && whole.CompareTo(PeterO.Numbers.EInteger.FromInt32(LongestSum)) <= 0
                            => Sum(whole.ToInt32Checked(), order).InnerSimplified(isExact),
                        (Integer { EInteger.Sign: >= 0 }, Number) => null,
                        (Integer { EInteger.Sign: < 0 }, Number order) when order is not Integer { EInteger.Sign: <= 0 } => MathS.NaN,
                        // A half-whole n, exactly where both polygamma values are: H(1/2) is 2 - 2 ln 2.
                        (Rational value, Integer { EInteger: var order }) when isExact && order.Sign > 0 && order.CompareTo(PeterO.Numbers.EInteger.FromInt32(LargestOrder)) <= 0
                            && Number.ExactHarmonicNumber(order.ToInt32Checked(), value.ERational) is { } exact => exact,
                        // Elsewhere, numerically: ψ(n + 1) - ψ(1) for m = 1, and through the polygamma
                        // function for a whole m >= 2, as ζ(m) - ζ(m, n + 1) is.
                        (Complex value, Integer { EInteger: var order }) when !isExact && order.Sign > 0 && order.CompareTo(PeterO.Numbers.EInteger.FromInt32(LargestOrder)) <= 0
                            => Numerically(value, order.ToInt32Checked()),
                        _ => null
                    },
                    (@this, n, m) => ((HarmonicNumberf)@this).New(n, m), isExact);

            private static Entity Sum(int n, Number order)
                => n == 0 ? Integer.Zero
                 : Enumerable.Range(1, n).Select(k => MathS.Pow(Integer.Create(k), -order)).Aggregate((sum, term) => sum + term);

            // (-1)^m / (m - 1)! (ψ^(m - 1)(1) - ψ^(m - 1)(n + 1)), which is ψ(n + 1) - ψ(1) at m = 1.
            private static Entity Numerically(Complex n, int m)
                => (n is Integer || n is Real { EDecimal: var whole } and not Rational && whole.IsFinite && whole.IsInteger() ? null : OffAWholeNumber(n, m))
                    ?? (MathS.Pow(-1, m) / MathS.Factorial(m - 1) * (MathS.Polygamma(m - 1, Integer.One) - MathS.Polygamma(m - 1, n + 1))).Evaled;

            /// <summary>
            /// <see cref="Numerically"/> at an <paramref name="n"/> that is not a whole number, with as many more digits as
            /// the difference of the two polygamma values cancels, and the value not rounded onto a rational, which it is
            /// only at a whole <paramref name="n"/>; <see langword="null"/> where that is not to be had. At the working
            /// digits the difference kept none of <c>harmonicnumber(10^(-60) sqrt(3))</c>, about <c>2.8 10^(-60)</c>, and
            /// it was 0; and <c>harmonicnumber(1 + 10^(-60))</c>, about <c>1 + 6.4 10^(-61)</c>, was 1, which Simplify
            /// took as exact. To go with the downcasting in v3:
            /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
            /// https://github.com/asc-community/AngouriMath/issues/3040
            /// </summary>
            private static Complex? OffAWholeNumber(Complex n, int m)
            {
                var context = MathS.Settings.DecimalPrecisionContext.Value;
                if (!MathS.Settings.DowncastingEnabled || context.Precision.IsZero || !context.Precision.CanFitInInt32())
                    return null;
                var working = context.Precision.ToInt32Unchecked();
                var extra = 20L;
                for (var attempt = 0; attempt < 3 && extra <= MostDigitsCancelled; attempt++)
                {
                    // Rounded up to twenty and made once for each: the constants are cached by context.
                    var digits = (int)((working + extra + 19) / 20 * 20);
                    var contexts = widerContexts ??= new();
                    if (!contexts.TryGetValue((context, digits), out var wide))
                    {
                        if (contexts.Count >= 64)
                            contexts.Clear();
                        contexts[(context, digits)] = wide = context.WithPrecision(digits);
                    }
                    Entity atOne, atN;
                    using (MathS.Settings.DowncastingEnabled.Set(false))
                    using (MathS.Settings.DecimalPrecisionContext.Set(wide))
                    {
                        atOne = MathS.Polygamma(m - 1, Integer.One).Evaled;
                        atN = MathS.Polygamma(m - 1, n + 1).Evaled;
                    }
                    if (atOne is not Complex a || atN is not Complex b)
                        return null;
                    var (are, aim, bre, bim) = (a.RealPart.EDecimal, a.ImaginaryPart.EDecimal, b.RealPart.EDecimal, b.ImaginaryPart.EDecimal);
                    if (!are.IsFinite || !aim.IsFinite || !bre.IsFinite || !bim.IsFinite)
                        return null;
                    var (re, im) = (are.Subtract(bre, wide), aim.Subtract(bim, wide));
                    var terms = Largest(Largest(are.Abs(), aim.Abs()), Largest(bre.Abs(), bim.Abs()));
                    var difference = Largest(re.Abs(), im.Abs());
                    // The digits the subtraction cancelled, all of them where nothing is left.
                    var cancelled = terms.IsZero ? 0
                        : difference.IsZero ? digits
                        : System.Math.Max(0, Log10Of(terms) - Log10Of(difference));
                    if (cancelled + 10 > digits - working)
                    {
                        extra = cancelled + 20;
                        continue;
                    }
                    var factor = PeterO.Numbers.EDecimal.FromEInteger(PeterO.Numbers.EInteger.FromInt32(m - 1).Factorial());
                    if (m % 2 == 1)
                        factor = factor.Negate();
                    var scale = terms.Divide(factor.Abs(), wide).ScaleByPowerOfTen(working - digits);
                    return Complex.CreateAtScalesNotOntoARational(re.Divide(factor, wide).RoundToPrecision(context),
                        im.Divide(factor, wide).RoundToPrecision(context), scale, scale);
                }
                return null;

                static PeterO.Numbers.EDecimal Largest(PeterO.Numbers.EDecimal x, PeterO.Numbers.EDecimal y) => x.CompareTo(y) >= 0 ? x : y;
                static long Log10Of(PeterO.Numbers.EDecimal x) => x.Exponent.Add(x.Mantissa.Abs().GetDigitCountAsEInteger()).ToInt64Checked();
            }

            /// <summary>The most digits <see cref="OffAWholeNumber"/> takes on beyond the working ones.</summary>
            private const int MostDigitsCancelled = 2000;

            /// <summary>The contexts <see cref="OffAWholeNumber"/> evaluates in, by the working context and the digits.</summary>
            [System.ThreadStatic] private static System.Collections.Generic.Dictionary<(PeterO.Numbers.EContext Working, int Digits), PeterO.Numbers.EContext>? widerContexts;

            /// <summary>How long a sum is built before the node is left as written.</summary>
            private const int LongestSum = 10000;

            /// <summary>The largest order evaluated through the polygamma function.</summary>
            private const int LargestOrder = 64;
        }

        public partial record LambertWf
        {
            // Every whole branch, and every z but 0 off the principal branch, where W_k(z) goes to -oo as ln z does.
            // Over the reals, where a branch is real: W_0 for z >= -1/e and W_(-1) for -1/e <= z < 0, both -1 at
            // -1/e; no other branch is real anywhere. The condition was the complex one under either reading, so it
            // held for W_0(-1), which is -0.318 + 1.337i. https://github.com/asc-community/AngouriMath/issues/2256
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex
                ? Branch.Equalizes(Integer.Zero) & Argument >= -1 / MathS.e
                  | Branch.Equalizes(Integer.Create(-1)) & Argument >= -1 / MathS.e & Argument < 0
                : Branch.In(MathS.Sets.Z) & (Branch.Equalizes(Integer.Zero) | !Argument.Equalizes(Integer.Zero));

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnTwoArguments(Branch, Argument,
                    (k, z) => (k, z) switch
                    {
                        (Integer { IsZero: true }, Integer { IsZero: true }) => Integer.Zero,
                        (Integer, Integer { IsZero: true }) => Real.NegativeInfinity,
                        // c e^c on the branch whose real values c is among: W_0 for c >= -1, W_(-1) for c <= -1,
                        // so -1/e is -1 on both and e is 1.
                        (Integer { EInteger: var branch }, _) when TheExponentOfAProductWithItsExponential(z) is { } c
                            && (branch.IsZero && c.EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromInt32(-1)) >= 0
                                || branch.Equals(PeterO.Numbers.EInteger.FromInt32(-1)) && c.EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromInt32(-1)) <= 0)
                            => c,
                        (Integer { EInteger: var branch }, Complex value) when !isExact => Number.LambertW(branch, value),
                        (Number, Number) when k is not Integer => MathS.NaN,
                        _ => null
                    },
                    (@this, k, z) => ((LambertWf)@this).New(k, z), isExact);

            // c where z is c e^c for a real number c, as -e^(-1), 2 e^2 and e are written.
            private static Real? TheExponentOfAProductWithItsExponential(Entity z)
                => z switch
                {
                    Variable { Name: "e" } => Integer.One,
                    Powf(Variable { Name: "e" }, Real exponent) when exponent == Integer.One => exponent,
                    Mulf(Real c, Powf(Variable { Name: "e" }, Real exponent)) when c == exponent => c,
                    Mulf(Powf(Variable { Name: "e" }, Real exponent), Real c) when c == exponent => c,
                    Divf(Real c, Variable { Name: "e" }) when c == Integer.MinusOne => c,
                    Divf(Real c, Powf(Variable { Name: "e" }, Real exponent)) when c == -exponent => c,
                    _ => null
                };
        }

        public partial record Zetaf
        {
            // Every s but the pole at 1, and every a but 0, -1, -2, ... (DLMF 25.11.1).
            // https://github.com/asc-community/AngouriMath/issues/2182
            private protected override Entity IntrinsicCondition =>
                !Argument.EqualTo(Integer.One) & (!Parameter.In(MathS.Sets.Z) | Parameter > 0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Argument, Parameter,
                    (s, a) => (s, a) switch
                    {
                        (Integer { EInteger: var n }, Rational q) when Number.ExactZeta(n, q.ERational) is { } exact
                            => isExact ? exact : exact.Evaled,
                        (Complex z, Complex w) when !isExact => Number.HurwitzZeta(z, w),
                        _ => null
                    },
                    (@this, s, a) => ((Zetaf)@this).New(s, a), isExact);
        }

        public partial record Betaf
        {
            // A value where neither argument is 0, -1, -2, ..., and where one is and a + b is as well, the other being
            // whole there; see Betaf. https://github.com/asc-community/AngouriMath/issues/2182
            private protected override Entity IntrinsicCondition
            {
                get
                {
                    static Entity NotAPole(Entity x) => !x.In(MathS.Sets.Z) | x > 0;
                    return NotAPole(First) & NotAPole(Second) | !NotAPole(First + Second) & (NotAPole(First) | NotAPole(Second));
                }
            }

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => !isExact && (AnArgumentNearAPole(First, 1), AnArgumentNearAPole(Second, 1), ASumNearAPole(First, Second)) is var (a, b, sum)
                    && (a is not null || b is not null || sum is not null)
                    && (a ?? First.Evaled) is Complex x && (b ?? Second.Evaled) is Complex y
                // Where beta cannot settle the value it is left as written: its arguments written out to the digits are
                // what lost it. https://github.com/asc-community/AngouriMath/issues/2874
                // a + b near a pole as well, which the sum of the decimals a and b is as near as their rounding:
                // beta(pi, 10^(-60) - pi), about 2.3 10^(-60), was 0. https://github.com/asc-community/AngouriMath/issues/3016
                ? (Entity?)Number.Beta(x, y, sum) ?? this
                : ExpandOnTwoArguments(First, Second,
                    (a, b) => (a, b) switch
                    {
                        (Rational x, Rational y) when Number.ExactBeta(x, y) is { } exact => isExact ? exact : exact.Evaled,
                        (Complex x, Complex y) when !isExact => Number.Beta(x, y),
                        // B(1, b) = Gamma(b)/Gamma(b + 1) = 1/b, wherever either side has a value.
                        (Integer one, var y) when one == Integer.One && IsAScalar(y) => (Integer.One / y).InnerSimplified(isExact),
                        (var x, Integer one) when one == Integer.One && IsAScalar(x) => (Integer.One / x).InnerSimplified(isExact),
                        _ => null
                    },
                    // B(a, b) = B(b, a), so the arguments are put in one order and the two writings are one node.
                    (@this, a, b) => Core.Transformations.EntityOrder.Canonical.Compare(b, a) < 0
                        ? ((Betaf)@this).New(b, a) : ((Betaf)@this).New(a, b), isExact);

            private static bool IsAScalar(Entity x) => x is not (Matrix or Set or Piecewise or Providedf or Boolean);

            // a + b with the digits a pole of Gamma(a + b) wants, where it is within a hundredth of one: elsewhere the sum
            // of the decimals is what beta weighs its rounding against, and declines on.
            // https://github.com/asc-community/AngouriMath/issues/3016
            private static Complex? ASumNearAPole(Entity a, Entity b)
                => AnArgumentNearAPole(a + b, 1) is { } sum
                    && NearAPole(sum, MathS.Settings.DecimalPrecisionContext.Value, 0) is not null ? sum : null;
        }

        public partial record Normf
        {
            // A norm for p >= 1, p = +oo among them. Below 1 the triangle inequality fails, and there is none.
            // https://github.com/asc-community/AngouriMath/issues/2182
            private protected override Entity IntrinsicCondition => Order >= 1;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Argument, Order,
                    (v, p) => (v, p) switch
                    {
                        (_, Number order) when order is not Real { EDecimal: var d } || d.IsNaN() || !d.IsPositiveInfinity() && d.CompareTo(PeterO.Numbers.EDecimal.One) < 0
                            => MathS.NaN,
                        (Matrix m, Real order) when m.IsVector || m.IsRowVector => OfAVector(m, order, isExact),
                        // A number is a vector of one component, whose every norm is its modulus.
                        (Number n, Real) => new Absf(n).InnerSimplified(isExact),
                        // A matrix's norms are other functions, and a matrix of orders is not an order.
                        (Matrix, _) or (_, Matrix) => ((Normf)this).New(v, p),
                        _ => null
                    },
                    (@this, v, p) => ((Normf)@this).New(v, p), isExact, propagateSet: false);

            /// <summary>
            /// <c>(|v_1|^p + ... + |v_n|^p)^(1/p)</c>, the largest <c>|v_i|</c> at <c>p = +oo</c>, and at <c>p = 2</c> the
            /// absolute value of the vector, so that the two agree exactly.
            /// </summary>
            private static Entity OfAVector(Matrix vector, Real p, bool isExact)
            {
                if (p == Integer.Create(2))
                    return new Absf(vector).InnerSimplified(isExact);
                var entries = (vector.IsVector ? vector : vector.T).ToArray();
                Entity norm = p.EDecimal.IsPositiveInfinity()
                    ? entries.Select(entry => (Entity)new Absf(entry)).Aggregate((max, modulus) => MathS.Max(max, modulus))
                    : p == Integer.One
                        ? Sumf.Sum(entries.Select(entry => (Entity)new Absf(entry)))
                        : Sumf.Sum(entries.Select(entry => ModulusToThe(entry, p))).Pow(Integer.One / p);
                return isExact ? norm.InnerSimplified : norm.Evaled;
            }

            // |z|^p, as (re^2 + im^2)^(p/2) for a number off the real line, so that an exact one stays exact.
            private static Entity ModulusToThe(Entity component, Real p)
                => component is Complex number and not Real
                    ? (number.RealPart * number.RealPart + number.ImaginaryPart * number.ImaginaryPart).Pow(p / 2)
                    : new Absf(component).Pow(p);
        }

        public partial record Ref
        {
            // Defined everywhere on the complex plane.
            private protected override Entity IntrinsicCondition => Boolean.True;

            // Real-linear, so carried through sums, differences, and products and quotients by a
            // real number; re(conj z) is re(z). What is known to be real is its own real part, and
            // has a value exactly where its real part has one.
            private static Entity? RealPart(Entity argument, bool isExact) => argument switch
            {
                Complex number => number.RealPart,
                _ when Conjugatef.IsKnownReal(argument) => argument,
                Conjugatef(var z) => new Ref(z).InnerSimplified(isExact),
                Sumf(var left, var right) => (new Ref(left) + new Ref(right)).InnerSimplified(isExact),
                Minusf(var left, var right) => (new Ref(left) - new Ref(right)).InnerSimplified(isExact),
                Mulf(Real factor, var z) => (factor * new Ref(z)).InnerSimplified(isExact),
                Mulf(var z, Real factor) => (new Ref(z) * factor).InnerSimplified(isExact),
                Divf(var z, Real divisor) => (new Ref(z) / divisor).InnerSimplified(isExact),
                _ => null
            };

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument, a => RealPart(a, isExact),
                    (@this, a) => ((Ref)@this).New(a), isExact);
        }

        public partial record Imf
        {
            // Defined everywhere on the complex plane.
            private protected override Entity IntrinsicCondition => Boolean.True;

            // Real-linear as the real part is, and im(conj z) is -im(z). Not 0 for what is known to
            // be real: a codomain says what a node's values are and not where it has one, and
            // im(prime(x)) has no value at x = -3.
            private static Entity? ImaginaryPart(Entity argument, bool isExact) => argument switch
            {
                // A number that does not exist has no parts. NaN is a Real, whose imaginary part is 0, so
                // im(1/0) was 0. https://github.com/asc-community/AngouriMath/issues/2253
                Complex { IsNaN: true } => Real.NaN,
                Complex number => number.ImaginaryPart,
                Conjugatef(var z) => (-new Imf(z)).InnerSimplified(isExact),
                Sumf(var left, var right) => (new Imf(left) + new Imf(right)).InnerSimplified(isExact),
                Minusf(var left, var right) => (new Imf(left) - new Imf(right)).InnerSimplified(isExact),
                Mulf(Real factor, var z) => (factor * new Imf(z)).InnerSimplified(isExact),
                Mulf(var z, Real factor) => (new Imf(z) * factor).InnerSimplified(isExact),
                Divf(var z, Real divisor) => (new Imf(z) / divisor).InnerSimplified(isExact),
                _ => null
            };

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument, a => ImaginaryPart(a, isExact),
                    (@this, a) => ((Imf)@this).New(a), isExact);
        }

        public partial record Argf
        {
            // Every angle fits 0 = 0 e^(i t), so arg(0) has no value.
            private protected override Entity IntrinsicCondition => !Argument.EqualTo(Integer.Zero);

            // Exact where the number is: the axes are 0, pi and +-pi/2, and anywhere else the
            // angle is arctan(b/a), turned by pi into the left half-plane. arg(-1) is pi, the end
            // of (-pi, pi] that is included, as the principal logarithm's imaginary part is.
            private static Entity OfANumber(Complex number, bool isExact)
            {
                if (number.IsNaN || number.IsZero)
                    return Real.NaN;
                if (!isExact)
                    return number.Phase();
                var (a, b) = (number.RealPart, number.ImaginaryPart);
                if (b.IsZero)
                    return a.IsNegative ? MathS.pi : Integer.Zero;
                if (a.IsZero)
                    return (b.IsNegative ? -MathS.pi / 2 : MathS.pi / 2).InnerSimplified;
                var angle = MathS.Arctan(b / a).InnerSimplified;
                if (a.IsPositive)
                    return angle;
                var turn = b.IsPositive ? 1 : -1;
                // A table value of the arctangent is a rational multiple of pi, and the turn is
                // gathered into it: arg(-1 + i) is 3/4 pi rather than -pi/4 + pi.
                if ((angle / MathS.pi).InnerSimplified is Rational multiple)
                    return ((multiple + turn) * MathS.pi).InnerSimplified;
                return (angle + turn * MathS.pi).InnerSimplified;
            }

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    // Numbers only. A codomain says what a node's values are and not where it has
                    // one: arg(prime(x)) is not 0 at x = -3, where prime(x) has no value.
                    a => a is Complex number ? OfANumber(number, isExact)
                        // Of a constant whose value only rounding made, by its enclosure: arg(1 - erf(20)) was NaN.
                        // https://github.com/asc-community/AngouriMath/issues/3102
                        : isExact && IsARealWhoseValueIsRounded(a) && OrderByEnclosures(a, Integer.Zero) is { } order
                            ? order > 0 ? Integer.Zero : MathS.pi
                        : null,
                    (@this, a) => ((Argf)@this).New(a), isExact);
        }

        public partial record Conjugatef
        {
            // Defined everywhere on the complex plane.
            private protected override Entity IntrinsicCondition => Boolean.True;

            // Real where the node's own codomain says so: a modulus, or a symbol declared with
            // domain(x, RR). A bare Variable is Domain.Any, so conjugate(x) stays. Not the codomain
            // setting, since what this returns is cached on the node and the setting is not.
            internal static bool IsKnownReal(Entity entity)
                => entity.Codomain is Domain.Prime or Domain.PositiveInteger or Domain.NonNegativeInteger
                                   or Domain.Integer or Domain.Rational or Domain.Real;

            // A field automorphism, so carried through the arithmetic and the whole powers, which
            // keeps the conjugate on the symbols and lets conjugate(a + b) - conjugate(a) -
            // conjugate(b) meet as 0. Not through a root or a logarithm, whose cuts break the
            // reflection: conjugate(sqrt(-1)) is -i and sqrt(conjugate(-1)) is i.
            private static Entity? Conjugated(Entity argument, bool isExact) => argument switch
            {
                Complex number => number.Conjugate,
                _ when IsKnownReal(argument) => argument,
                // A constant shown real is its own, where its value is not one to take: erf(20) evaluates to 1.
                // https://github.com/asc-community/AngouriMath/issues/3102
                _ when isExact && IsARealWhoseValueIsRounded(argument) => argument,
                Conjugatef(var inner) => inner,
                Sumf(var left, var right) => (new Conjugatef(left) + new Conjugatef(right)).InnerSimplified(isExact),
                Minusf(var left, var right) => (new Conjugatef(left) - new Conjugatef(right)).InnerSimplified(isExact),
                Mulf(var left, var right) => (new Conjugatef(left) * new Conjugatef(right)).InnerSimplified(isExact),
                Divf(var left, var right) => (new Conjugatef(left) / new Conjugatef(right)).InnerSimplified(isExact),
                Powf(var @base, Integer exponent) => new Powf(new Conjugatef(@base), exponent).InnerSimplified(isExact),
                _ => null
            };

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument, a => Conjugated(a, isExact),
                    (@this, a) => ((Conjugatef)@this).New(a), isExact);
        }

        public partial record Iversonf
        {
            // 1 or 0 for every statement. A number is not one, and is left as written, as a
            // connective leaves one: 1 is not true. NaN is how a statement with no truth value
            // is spelled -- i > 0 is one -- and its bracket has no value either.
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Boolean(true) => Integer.One,
                        Boolean(false) => Integer.Zero,
                        Number { IsNaN: true } => a,
                        _ => null
                    },
                    (@this, a) => ((Iversonf)@this).New(a), isExact);
        }

        public partial record Alephf
        {
            // Indexed by the whole numbers from zero: there is no aleph(-1) and no aleph(1/2).
            private protected override Entity IntrinsicCondition => Index.In(MathS.Sets.NonNegativeIntegers);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Index,
                    a => a switch
                    {
                        Integer { EInteger.Sign: >= 0 } => null,
                        Number => MathS.NaN,
                        _ => null
                    },
                    (@this, a) => ((Alephf)@this).New(a), isExact);
        }

        public partial record Erff
        {
            // Entire, so defined for every argument. https://github.com/asc-community/AngouriMath/issues/1501
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Erf(n),
                        Integer { IsZero: true } => Integer.Zero,
                        Real r when r.EDecimal.IsPositiveInfinity() => Integer.One,
                        Real r when r.EDecimal.IsNegativeInfinity() => Integer.MinusOne,
                        // Increasing on the real line.
                        Set.Interval interval when IntervalArithmetic.Monotone(interval, increasing: true, MathS.Erf, isExact) is { } image => image,
                        _ => null
                    },
                    (@this, a) => ((Erff)@this).New(a), isExact);
        }

        public partial record Erfcf
        {
            // Entire, so defined for every argument.
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Erfc(n),
                        Integer { IsZero: true } => Integer.One,
                        Real r when r.EDecimal.IsPositiveInfinity() => Integer.Zero,
                        Real r when r.EDecimal.IsNegativeInfinity() => Integer.Create(2),
                        // Decreasing on the real line.
                        Set.Interval interval when IntervalArithmetic.Monotone(interval, increasing: false, MathS.Erfc, isExact) is { } image => image,
                        _ => null
                    },
                    (@this, a) => ((Erfcf)@this).New(a), isExact);
        }

        public partial record Erfif
        {
            // Entire, so defined for every argument.
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Erfi(n),
                        Integer { IsZero: true } => Integer.Zero,
                        Real r when r.EDecimal.IsPositiveInfinity() => Real.PositiveInfinity,
                        Real r when r.EDecimal.IsNegativeInfinity() => Real.NegativeInfinity,
                        // Increasing on the real line.
                        Set.Interval interval when IntervalArithmetic.Monotone(interval, increasing: true, MathS.Erfi, isExact) is { } image => image,
                        _ => null
                    },
                    (@this, a) => ((Erfif)@this).New(a), isExact);
        }

        public partial record Eif
        {
            // Defined everywhere but at 0, where ln is not: real on either side of it.
            // https://github.com/asc-community/AngouriMath/issues/1501
            private protected override Entity IntrinsicCondition => !Argument.EqualTo(0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Ei(n),
                        // li(y) is Ei(ln y), by its definition.
                        Logf(var @base, var antilogarithm) when @base == MathS.e => MathS.Li(antilogarithm),
                        Real r when r.EDecimal.IsPositiveInfinity() => Real.PositiveInfinity,
                        Real r when r.EDecimal.IsNegativeInfinity() => Integer.Zero,
                        _ => null
                    },
                    (@this, a) => ((Eif)@this).New(a), isExact);
        }

        public partial record Lif
        {
            // Defined everywhere but at 1, where ln is 0; on the real line, where the logarithm
            // is real, that is x >= 0, and li(0) = 0.
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex
                ? Argument >= 0 & !Argument.EqualTo(1)
                : !Argument.EqualTo(1);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Li(n),
                        Integer { IsZero: true } => Integer.Zero,
                        Real r when r.EDecimal.IsPositiveInfinity() => Real.PositiveInfinity,
                        _ => null
                    },
                    (@this, a) => ((Lif)@this).New(a), isExact);
        }

        public partial record Polygammaf
        {
            // A whole order n >= 0, and an argument other than the poles 0, -1, -2, ...
            // https://github.com/asc-community/AngouriMath/issues/171
            private protected override Entity IntrinsicCondition =>
                Order.In(MathS.Sets.Z) & Order >= 0 & (!Argument.In(MathS.Sets.Z) | Argument > 0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => !isExact && Order.Evaled is Integer { EInteger: { Sign: >= 0 } n }
                    && AnArgumentNearAPole(Argument, n.CompareTo(1000) < 0 ? n.ToInt32Unchecked() + 1 : 1000) is { } sum
                ? Number.Polygamma(n, sum)
                : ExpandOnTwoArguments(Order, Argument,
                    (order, argument) => (order, argument) switch
                    {
                        (Integer { EInteger: var n }, Rational q) when isExact && Number.ExactPolygamma(n, q.ERational) is { } exact => exact,
                        (Integer { EInteger: var n }, Complex z) when !isExact && n.Sign >= 0 => Number.Polygamma(n, z),
                        (Integer { EInteger: var n }, Real r) when n.Sign >= 0 && r.EDecimal.IsPositiveInfinity() => n.IsZero ? Real.PositiveInfinity : Integer.Zero,
                        _ => null
                    },
                    (@this, order, argument) => ((Polygammaf)@this).New(order, argument), isExact);
        }

        public partial record IncompleteGammaf
        {
            // Defined but at z = 0 where Re a <= 0, where the integral diverges at its lower limit.
            // https://github.com/asc-community/AngouriMath/issues/2075
            // Re a > 0 off the real line, where a > 0 has no value.
            // https://github.com/asc-community/AngouriMath/issues/2740
            private protected override Entity IntrinsicCondition =>
                !LowerLimit.EqualTo(0) | (Codomain < Domain.Complex ? Parameter : new Ref(Parameter)) > 0;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Parameter, LowerLimit,
                    (a, z) => (a, z) switch
                    {
                        (Complex n, Complex x) when !isExact => Number.IncompleteGamma(n, x),
                        (_, Real { EDecimal: var x }) when x.IsPositiveInfinity() => Integer.Zero,
                        // Gamma(a, 0) is Gamma(a) where the integral converges at 0.
                        (Real { IsPositive: true } positive, Integer { IsZero: true }) => MathS.Gamma(positive).InnerSimplified,
                        // A whole n >= 1 is elementary, (n - 1)! e^(-z) sum_(k < n) z^k/k! (DLMF 8.4.8), and a half is
                        // sqrt(pi) erfc(sqrt(z)) (DLMF 8.4.6).
                        (Integer { EInteger: var n }, _) when n.Sign > 0 && n.CompareTo(30) <= 0 => WholeOrder(n.ToInt32Checked(), z),
                        (Rational { ERational: var h }, _) when h.Numerator.Equals(PeterO.Numbers.EInteger.One) && h.Denominator.Equals(PeterO.Numbers.EInteger.FromInt32(2))
                            => MathS.Sqrt(MathS.pi) * MathS.Erfc(MathS.Sqrt(z)),
                        _ => null
                    },
                    (@this, a, z) => ((IncompleteGammaf)@this).New(a, z), isExact);

            private static Entity WholeOrder(int n, Entity z)
            {
                Entity sum = Integer.One;
                Entity term = Integer.One;
                for (var k = 1; k < n; k++)
                {
                    term = term * z / k;
                    sum += term;
                }
                return (Number.Factorial(Integer.Create(n - 1)) * MathS.Pow(MathS.e, -z) * sum).InnerSimplified;
            }
        }

        public partial record Sif
        {
            // Entire, so defined for every argument. https://github.com/asc-community/AngouriMath/issues/1501
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Si(n),
                        Integer { IsZero: true } => Integer.Zero,
                        Real r when r.EDecimal.IsPositiveInfinity() => MathS.pi / 2,
                        Real r when r.EDecimal.IsNegativeInfinity() => -MathS.pi / 2,
                        _ => null
                    },
                    (@this, a) => ((Sif)@this).New(a), isExact);
        }

        public partial record Cif
        {
            // Defined everywhere but at 0, where ln is not; on the real line, where it is real, x > 0.
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex ? Argument > 0 : !Argument.EqualTo(0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Ci(n),
                        Real r when r.EDecimal.IsPositiveInfinity() => Integer.Zero,
                        // Ci(-x) = Ci(x) + i pi for x > 0.
                        Real r when r.EDecimal.IsNegativeInfinity() => MathS.pi * MathS.i,
                        _ => null
                    },
                    (@this, a) => ((Cif)@this).New(a), isExact);
        }

        public partial record Shif
        {
            // Entire, so defined for every argument.
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Shi(n),
                        Integer { IsZero: true } => Integer.Zero,
                        Real r when r.EDecimal.IsPositiveInfinity() => Real.PositiveInfinity,
                        Real r when r.EDecimal.IsNegativeInfinity() => Real.NegativeInfinity,
                        // Increasing on the real line: its derivative is sinh(x)/x > 0.
                        Set.Interval interval when IntervalArithmetic.Monotone(interval, increasing: true, MathS.Shi, isExact) is { } image => image,
                        _ => null
                    },
                    (@this, a) => ((Shif)@this).New(a), isExact);
        }

        public partial record Chif
        {
            // Defined everywhere but at 0; on the real line, where it is real, x > 0.
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex ? Argument > 0 : !Argument.EqualTo(0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Chi(n),
                        Real r when r.EDecimal.IsPositiveInfinity() => Real.PositiveInfinity,
                        _ => null
                    },
                    (@this, a) => ((Chif)@this).New(a), isExact);
        }

        public partial record Signumf
        {
            // Signum is defined everywhere in the complex plane
            // sgn(0) = 0, sgn(z) = z/|z| for z ≠ 0
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        // NaN has no sign, and its signum no value: EDecimal's Sign of NaN is 1, which made
                        // sgn(-1 provided false) 1. https://github.com/asc-community/AngouriMath/issues/2241
                        Real nan when nan.EDecimal.IsNaN() => nan,
                        Real n => n.EDecimal.Sign,
                        Complex n when !isExact => Number.Signum(n),
                        // A constant whose parts decide its sign has it, however far past the decimals' range it is:
                        // e^400000 evaluates to +oo, which is no value to take, and its sign is still 1.
                        // https://github.com/asc-community/AngouriMath/issues/2753
                        _ when isExact && SignOfANonzero(a) is { } sign => Integer.Create(sign),
                        // One whose value only rounding made, by its enclosure: 1 - erf(20) evaluates to 0.
                        // https://github.com/asc-community/AngouriMath/issues/3102
                        _ when isExact && IsARealWhoseValueIsRounded(a) && OrderByEnclosures(a, Integer.Zero) is { } order => Integer.Create(order),
                        // sgn(|z|) is 1 wherever z is nonzero and 0 where it is not: |z| is never
                        // negative, so the only question is whether it vanishes. This answered 1
                        // for every argument -- so sgn(abs(x)) simplified to 1, where at x = 0 the
                        // value is 0, because sgn(0) is 0 as the comment above says.
                        //
                        // A condition is not the fix. The expression is defined at zero and equal
                        // to 0 there, so `1 provided not z = 0` would replace a wrong value with a
                        // wrong domain. Where the argument's vanishing cannot be decided the node
                        // is left as written instead.
                        // https://github.com/asc-community/AngouriMath/issues/892
                        Absf(var magnitudeOf) when ValueWithCondition(magnitudeOf) is { } known
                            => (known.Value.IsZero ? Integer.Zero : Integer.One)
                                .Provided(known.Condition),
                        Signumf signum => signum,
                        _ => null
                    },
                    (@this, a) => ((Signumf)@this).New(a), isExact);
        }

        public partial record Floorf
        {
            // Defined everywhere in the complex plane, taken componentwise.
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        // An integer is already its own floor, and it stays exact.
                        Integer n => n,
                        // An infinity is its own floor -- there is no greatest integer below
                        // +oo -- and NaN propagates. Neither survives EInteger, which refuses
                        // both, and the exception was reaching the caller:
                        // https://github.com/asc-community/AngouriMath/issues/830
                        Real { IsFinite: false } n => n,
                        // From the numerator and the denominator: through EDecimal a rational of more
                        // digits than the precision was rounded onto the integer beside it, and
                        // floor(10^120 - 1/3) came out 10^120.
                        // https://github.com/asc-community/AngouriMath/issues/1807
                        Rational n => Integer.Create(RoundedQuotient(n.ERational, up: false)),
                        // A nonzero real below 1 in magnitude, as its parts prove it, and not as its decimal reads:
                        // e^(-400000) flushes to 0, and its floor is 0 by its sign and bound, not by that.
                        // https://github.com/asc-community/AngouriMath/issues/2753
                        _ when SignWithMagnitudeBelow(a, Integer.One) is { } side => side > 0 ? Integer.Zero : Integer.MinusOne,
                        // At the boundary the decimal cannot tell, from an enclosure. https://github.com/asc-community/AngouriMath/issues/2775
                        _ when isExact && a.IsConstant && IntegerPartByEnclosure(a) is { } whole => whole,
                        Real n when !isExact => Integer.Create(AtItsWholeOrHalf(n.EDecimal).Floor().ToEInteger()),
                        Complex n when !isExact => Complex.Create(
                            AtItsWholeOrHalf(n.RealPart.EDecimal).Floor(), AtItsWholeOrHalf(n.ImaginaryPart.EDecimal).Floor()),
                        // Idempotent: the floor of an integer is that integer, and floor
                        // always produces one.
                        Floorf or Ceilf => a,
                        // What the quantifiers around it establish about the argument:
                        // https://github.com/asc-community/AngouriMath/issues/1409
                        _ => Functions.Boolean.QuantifierFacts.Rounded(a, up: false, isExact)
                    },
                    (@this, a) => ((Floorf)@this).New(a), isExact);
        }

        /// <summary>
        /// The floor, or with <paramref name="up"/> the ceiling, of a rational, exactly: the quotient of
        /// its numerator by its denominator, which is positive, rounded toward zero by the division and
        /// moved one step where that went the wrong way.
        /// </summary>
        private static PeterO.Numbers.EInteger RoundedQuotient(PeterO.Numbers.ERational value, bool up)
        {
            var division = value.Numerator.DivRem(value.Denominator);
            var (quotient, remainder) = (division[0], division[1]);
            if (remainder.IsZero)
                return quotient;
            return up ? (value.Numerator.Sign > 0 ? quotient + PeterO.Numbers.EInteger.One : quotient)
                      : (value.Numerator.Sign < 0 ? quotient - PeterO.Numbers.EInteger.One : quotient);
        }

        /// <summary>
        /// The whole number, or the half of an odd one, that <paramref name="value"/> is within its last digits of, and
        /// <paramref name="value"/> where there is none. Where a rounding jumps, the last digit of the decimal would decide
        /// it: <c>10^60 sqrt(8) / sqrt(2)</c> is <c>1.99...9 10^60</c> in a hundred digits, and its floor was <c>2 10^60 - 1</c>.
        /// A value below <c>10^50</c> next to a whole number is made that number by the downcasting before this, and one next
        /// to a half below <c>10^8</c>. https://github.com/asc-community/AngouriMath/issues/3215
        /// </summary>
        private static PeterO.Numbers.EDecimal AtItsWholeOrHalf(PeterO.Numbers.EDecimal value)
        {
            var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
            // Where fewer than ten digits stand after the point, the last of them are too near the first to be told from it.
            if (!MathS.Settings.DowncastingEnabled || precision.IsZero || Number.Log10OfTheSizeOf(value) is not { } size
                || size < 7 || size > precision.ToInt64Checked() - 10)
                return value;
            var twice = value.Add(value);
            var whole = twice.RoundHalfEven();
            return twice.Subtract(whole).Abs().LessThan(value.Abs().ScaleByPowerOfTen(PeterO.Numbers.EInteger.FromInt32(3).Subtract(precision)))
                ? whole.Multiply(half) : value;
        }
        [ConstantField] private static readonly PeterO.Numbers.EDecimal half = PeterO.Numbers.EDecimal.FromString("0.5");

        /// <summary>
        /// The integer nearest to a rational, exactly, and the even one of the two at a tie: its floor, or
        /// the integer above where the rational is more than a half above it, or a half above it and the
        /// floor is odd.
        /// </summary>
        private static PeterO.Numbers.EInteger RoundedHalfEven(PeterO.Numbers.ERational value)
        {
            var floor = RoundedQuotient(value, up: false);
            var aboveTheFloor = value.Subtract(PeterO.Numbers.ERational.FromEInteger(floor))
                .CompareTo(PeterO.Numbers.ERational.Create(1, 2));
            return aboveTheFloor > 0 || aboveTheFloor == 0 && !floor.IsEven ? floor + PeterO.Numbers.EInteger.One : floor;
        }

        public partial record Ceilf
        {
            // Defined everywhere in the complex plane, taken componentwise.
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Integer n => n,
                        // As in Floorf: https://github.com/asc-community/AngouriMath/issues/830
                        Real { IsFinite: false } n => n,
                        Rational n => Integer.Create(RoundedQuotient(n.ERational, up: true)),
                        // As in Floorf. https://github.com/asc-community/AngouriMath/issues/2753
                        _ when SignWithMagnitudeBelow(a, Integer.One) is { } side => side > 0 ? Integer.One : Integer.Zero,
                        // At the boundary the decimal cannot tell, from an enclosure. https://github.com/asc-community/AngouriMath/issues/2775
                        _ when isExact && a.IsConstant && IntegerPartByEnclosure(a) is { } whole => Integer.Create(whole.EInteger + PeterO.Numbers.EInteger.One),
                        Real n when !isExact => Integer.Create(AtItsWholeOrHalf(n.EDecimal).Ceiling().ToEInteger()),
                        Complex n when !isExact => Complex.Create(
                            AtItsWholeOrHalf(n.RealPart.EDecimal).Ceiling(), AtItsWholeOrHalf(n.ImaginaryPart.EDecimal).Ceiling()),
                        Floorf or Ceilf => a,
                        // As in Floorf: https://github.com/asc-community/AngouriMath/issues/1409
                        _ => Functions.Boolean.QuantifierFacts.Rounded(a, up: true, isExact)
                    },
                    (@this, a) => ((Ceilf)@this).New(a), isExact);
        }

        public partial record Roundf
        {
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Integer n => n,
                        // As in Floorf: an infinity is its own nearest integer and NaN propagates,
                        // where EInteger refused both and round(+oo) threw, and a rational is
                        // rounded from its numerator and denominator, where through EDecimal
                        // round(10^120 + 2/3) came out 10^120.
                        // https://github.com/asc-community/AngouriMath/issues/2282
                        Real { IsFinite: false } n => n,
                        Rational n => Integer.Create(RoundedHalfEven(n.ERational)),
                        // Below a half in magnitude, as its parts prove it. https://github.com/asc-community/AngouriMath/issues/2753
                        _ when SignWithMagnitudeBelow(a, Rational.Create(1, 2)) is not null => Integer.Zero,
                        // At the boundary the decimal cannot tell, from an enclosure. https://github.com/asc-community/AngouriMath/issues/2775
                        _ when isExact && a.IsConstant && IntegerPartByEnclosure(a + Rational.Create(1, 2)) is { } whole => whole,
                        Real n when !isExact => Integer.Create(AtItsWholeOrHalf(n.EDecimal).RoundHalfEven().ToEInteger()),
                        Complex n when !isExact => Complex.Create(
                            AtItsWholeOrHalf(n.RealPart.EDecimal).RoundHalfEven(), AtItsWholeOrHalf(n.ImaginaryPart.EDecimal).RoundHalfEven()),
                        // Anything that already produced an integer is left alone.
                        Floorf or Ceilf or Roundf => a,
                        _ => null
                    },
                    (@this, a) => ((Roundf)@this).New(a), isExact);
        }

        public partial record Minf
        {
            // Defined where both arguments are real: the complex numbers are not ordered, and the node is
            // read over the reals, so min(i, i) is NaN. The condition said True, and min(x, x) simplified
            // to x, which has a value at x = i. https://github.com/asc-community/AngouriMath/issues/2256
            private protected override Entity IntrinsicCondition => Left.In(MathS.Sets.R) & Right.In(MathS.Sets.R);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (a, b) => (a, b) switch
                    {
                        // Only ordered arguments compare. A complex one is left alone rather
                        // than guessed at, which is what SymPy's Min does too.
                        (Real l, Real r) => l.EDecimal.CompareTo(r.EDecimal) <= 0 ? l : r,
                        _ when isExact && OrderOfRounded(a, b) is { } order => order <= 0 ? a : b,
                        // min(a, a) is a where a is real, and has no value where it is not.
                        var (l, r) when l == r => l.Provided(l.In(MathS.Sets.R)).InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a, b) => ((Minf)@this).New(a, b), isExact);
        }

        public partial record Maxf
        {
            // As Minf's: defined where both arguments are real. https://github.com/asc-community/AngouriMath/issues/2256
            private protected override Entity IntrinsicCondition => Left.In(MathS.Sets.R) & Right.In(MathS.Sets.R);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (a, b) => (a, b) switch
                    {
                        (Real l, Real r) => l.EDecimal.CompareTo(r.EDecimal) >= 0 ? l : r,
                        _ when isExact && OrderOfRounded(a, b) is { } order => order >= 0 ? a : b,
                        var (l, r) when l == r => l.Provided(l.In(MathS.Sets.R)).InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a, b) => ((Maxf)@this).New(a, b), isExact);
        }

        public partial record Gcdf
        {
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (a, b) => (a, b) switch
                    {
                        // gcd is non-negative by convention, and gcd(0, n) is |n|.
                        (Integer l, Integer r) => Integer.Create(l.EInteger.GreatestCommonDivisor(r.EInteger)),
                        // gcd(a/b, c/d) = gcd(a, c) / lcm(b, d) -- which is what SymPy gives,
                        // so gcd(1/2, 1/3) is 1/6 rather than an error.
                        (Rational l, Rational r) => Rational.Create(
                            l.Numerator.EInteger.GreatestCommonDivisor(r.Numerator.EInteger),
                            l.Denominator.EInteger / l.Denominator.EInteger.GreatestCommonDivisor(r.Denominator.EInteger) * r.Denominator.EInteger),
                        // gcd(n, n) is |n|: n itself is negative where n is. Of two matrices it is taken entry by entry, and
                        // of two sets pair by pair. https://github.com/asc-community/AngouriMath/issues/3184
                        // https://github.com/asc-community/AngouriMath/issues/3127
                        var (l, r) when l == r && l is not Matrix && !ArithmeticOfSets.IsASetOfValues(l) => l is Complex and not Real ? l : l.Abs(),
                        // The polynomial case is left to the node: PolynomialGcd already
                        // computes one for the cancellation rule, and wiring it in here is
                        // its own change rather than something to guess at.
                        _ => null
                    },
                    (@this, a, b) => ((Gcdf)@this).New(a, b), isExact);
        }

        public partial record Lcmf
        {
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (a, b) => (a, b) switch
                    {
                        // lcm is non-negative by the gcd's convention, and lcm(0, n) is 0: zero is
                        // the only common multiple there is.
                        (Integer l, Integer r) => l.EInteger.IsZero || r.EInteger.IsZero
                            ? Integer.Zero
                            : Integer.Create((l.EInteger * r.EInteger).Abs() / l.EInteger.GreatestCommonDivisor(r.EInteger)),
                        // lcm(a/b, c/d) = lcm(a, c) / gcd(b, d), the mirror of the gcd's rule and
                        // what SymPy gives: lcm(1/2, 1/3) is 1.
                        (Rational l, Rational r) => l.Numerator.EInteger.IsZero || r.Numerator.EInteger.IsZero
                            ? Integer.Zero
                            : Rational.Create(
                                (l.Numerator.EInteger * r.Numerator.EInteger).Abs() / l.Numerator.EInteger.GreatestCommonDivisor(r.Numerator.EInteger),
                                l.Denominator.EInteger.GreatestCommonDivisor(r.Denominator.EInteger)),
                        // lcm(n, n) is |n|: n itself is negative where n is. Of two matrices it is taken entry by entry, and
                        // of two sets pair by pair. https://github.com/asc-community/AngouriMath/issues/3184
                        // https://github.com/asc-community/AngouriMath/issues/3127
                        var (l, r) when l == r && l is not Matrix && !ArithmeticOfSets.IsASetOfValues(l) => l is Complex and not Real ? l : l.Abs(),
                        _ => null
                    },
                    (@this, a, b) => ((Lcmf)@this).New(a, b), isExact);
        }

        public partial record Absf
        {
            // Absolute value is defined everywhere in the complex plane
            // For complex z, |z| = sqrt(Re(z)^2 + Im(z)^2)
            private protected override Entity IntrinsicCondition => Boolean.True;

            /// <summary>
            /// The Euclidean norm of a vector.
            /// </summary>
            /// <remarks>
            /// This used to always finish with <see cref="Entity.InnerSimplified"/>, even
            /// when the caller had asked for numeric evaluation. A norm like sqrt(369)
            /// has no exact simplification, so it survived as a <see cref="Powf"/> and
            /// <see cref="Entity.EvalNumerical"/> then rejected it as "not a simple
            /// number" -- it only worked when the norm was a perfect square.
            ///
            /// The norm over the complex numbers is <c>sqrt(sum |v_k|^2)</c>. Squaring the
            /// component itself is that only on the real line: <c>[1 + i, 2]</c> gave
            /// <c>sqrt(4 + 2i)</c>, <c>[1 + i, 1 - i]</c> gave 0, and <c>[x, y]</c> gave
            /// <c>sqrt(x^2 + y^2)</c>, which is 0 at <c>x = i, y = 0</c> where the norm is 1.
            /// https://github.com/asc-community/AngouriMath/issues/2423
            /// </remarks>
            private static Entity VectorNorm(Matrix vector, bool isExact)
            {
                var norm = Sumf.Sum(vector.Select(ModulusSquared)).Pow(0.5);
                return isExact ? norm.InnerSimplified : norm.Evaled;
            }

            /// <summary>
            /// <c>|z|^2</c>, written as <c>z^2</c> where <paramref name="component"/> is known to be
            /// real -- the same value, and the form a real vector's norm has always had -- and as
            /// <c>re^2 + im^2</c> for a number, so that an exact one stays exact. Realness is read off
            /// the node's codomain, as <see cref="Conjugatef.IsKnownReal"/> does: a bare symbol is
            /// <see cref="Domain.Any"/>, so its modulus is kept.
            /// </summary>
            private static Entity ModulusSquared(Entity component) => component switch
            {
                Complex number => number.RealPart * number.RealPart + number.ImaginaryPart * number.ImaginaryPart,
                _ when Conjugatef.IsKnownReal(component) => component.Pow(2),
                _ => new Absf(component).Pow(2)
            };

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        // A row is a vector as much as a column is: [1 + i, 2]T was taken entry by
                        // entry, [[abs(1 + i), 2]], where its column is sqrt(6). It is taken through its
                        // transpose, because a matrix enumerates its rows, and a row's only row is itself.
                        Matrix m when m.IsVector => VectorNorm(m, isExact),
                        Matrix m when m.IsRowVector => VectorNorm(m.T, isExact),
                        Complex n when !isExact => Number.Abs(n),
                        Absf abs => abs,
                        // The interval itself from zero on, its reflection up to zero, and
                        // folded across zero otherwise. https://github.com/asc-community/AngouriMath/issues/322
                        Interval interval when IntervalArithmetic.Absolute(interval, isExact) is { } image => image,
                        // |sgn(z)| has unit modulus wherever z is nonzero and is 0 at zero, the
                        // same question as sgn(|z|) above and with the same answer. See there for
                        // why this decides rather than attaching a condition.
                        // https://github.com/asc-community/AngouriMath/issues/892
                        Signumf(var signOf) when ValueWithCondition(signOf) is { } known
                            => (known.Value.IsZero ? Integer.Zero : Integer.One)
                                .Provided(known.Condition),

                        // |x| is x where the argument is a non-negative real and -x where it is
                        // negative, which is the definition rather than an identity needing an
                        // assumption. A Number folded already; what this reaches is an argument
                        // whose *value* is a known real without its node being a number --
                        // abs(-sqrt(6)) and abs(-pi) stayed as written, so a concrete quadratic
                        // inequality answered with abs(-sqrt(6)) / 2 in it.
                        //
                        // An argument off the real line has to decline: sqrt(-4) evaluates to 2i,
                        // and |2i| is 2, which is neither the argument nor its negation. Nothing
                        // is assumed about the sign of a symbol either -- there the value cannot
                        // be read at all and the node is left alone.
                        // https://github.com/asc-community/AngouriMath/issues/881
                        //
                        // Nor of an argument whose value only rounding made: x (1 - erf(20)) + 2 evaluates to 2 and is
                        // negative for x below -2 / (1 - erf(20)). A constant's sign is read from its enclosure instead,
                        // where it has one: erf(20) - 1 evaluates to 0, and abs(erf(20) - 1) was erf(20) - 1.
                        // https://github.com/asc-community/AngouriMath/issues/3097
                        // For v3, which removes the rounding, to take out:
                        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                        var argument when argument.Evaled is Real { EDecimal.IsFinite: true } value
                            => (RestsOnARounding(argument)
                                    ? argument.Vars.Count > 0 ? null : OrderByEnclosures(argument, Integer.Zero)
                                    : value.EDecimal.IsNegative ? -1 : 1) switch
                                {
                                    null => null,
                                    < 0 => (-argument).InnerSimplified(isExact),
                                    _ => argument
                                },

                        _ => null
                    },
                    (@this, a) => ((Absf)@this).New(a), isExact);
        }
    }
}
