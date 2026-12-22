//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using Antlr4.Runtime.Misc;

namespace AngouriMath
{
    internal static class InnerEvalZeroedSinCosConditions
    {
        internal static bool IsSinDefinitelyZero(Entity angle)
            => 
               // ignore too big entities
               angle.Complexity < 100
               
               // is it of the form n * pi?
               && MathS.UnsafeAndInternal.DivideByEntityStrict(angle, MathS.pi) is { Evaled: Integer } turns
               && !Entity.RestsOnARounding(turns);
        
        internal static bool IsCosDefinitelyZero(Entity angle)
            => 
                // ignore too big entities
                angle.Complexity < 100
               
                // is it of the form n / m * pi?
                && MathS.UnsafeAndInternal.DivideByEntityStrict(angle, MathS.pi) is { Evaled: Rational angleRat } turns
                && !Entity.RestsOnARounding(turns)
                
                // if n / m is integer + 1/2
                
                // if it's divided by 1/2
                && angleRat % TrigonometricAngleExpansion.OneHalf == 0
                
                // but is not integer
                && angleRat is not Integer;
    }
    
    partial record Entity
    {
        /// <summary>A lookup in <see cref="TrigonometryTableValues"/>: the value of a function at a real angle.</summary>
        private delegate bool TableLookup(Complex angle, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity? value);

        /// <summary>
        /// The largest denominator of a number of half turns any table angle has. The tables hold <c>2pi/n</c> for
        /// <c>n</c> up to 24, a denominator of at most 24 in half turns, and the lookups reach their negations, their
        /// differences from a half turn and half of each of them, which doubles it.
        /// </summary>
        private const int LargestTableDenominator = 48;

        /// <summary>
        /// The value at <paramref name="argument"/> of the function <paramref name="function"/>, read off a table by
        /// <paramref name="lookup"/>. The tables are read by a decimal, which agrees with a table angle to the working
        /// digits for an angle as near it as that, and for any angle whose decimal has no digits left to reduce by the
        /// period. An argument that is a rational number of half turns is therefore read through that number: reduced by
        /// the period exactly, refused where its denominator is one no table angle has, and otherwise looked up at the
        /// decimal of the reduced angle, which no other table angle is within the working digits of. Read through the
        /// decimal, <c>sin(pi / 10^100)</c> was 0, <c>cos(pi / 10^100)</c> was 1, and <c>sin(10^100 pi + pi/6)</c> was
        /// <c>sin(pi/10)</c>. https://github.com/asc-community/AngouriMath/issues/3039
        /// Any other argument is held to an enclosure, since one nearer a table angle than the working digits reach was
        /// read as it: <c>sin(1/10^99)</c> and <c>sin(pi + 1/10^150)</c> were 0.
        /// https://github.com/asc-community/AngouriMath/issues/2775
        /// </summary>
        private static bool TableValue(TableLookup lookup, System.Func<Entity, Entity> function, Entity argument, Complex evaluated,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity? value)
        {
            if (MathS.UnsafeAndInternal.DivideByEntityStrict(argument, MathS.pi) is { } turns && IsRationalArithmetic(turns)
                && turns.Evaled is Rational { ERational: var halfTurns })
            {
                var two = PeterO.Numbers.ERational.FromInt32(2);
                var reduced = halfTurns.Remainder(two);
                if (reduced.IsNegative)
                    reduced = reduced.Add(two);
                reduced = reduced.InLowestTerms();
                if (reduced.Denominator.CompareTo(LargestTableDenominator) > 0)
                {
                    value = null;
                    return false;
                }
                var angle = Number.CtxMultiply(reduced.ToEDecimal(MathS.Settings.DecimalPrecisionContext), MathS.DecimalConst.pi);
                return lookup(Real.Create(angle), out value);
            }
            // A table angle is a rational multiple of pi, which no nonzero algebraic number is.
            if (IsRationalArithmetic(argument) && argument.Evaled is not Integer { IsZero: true })
            {
                value = null;
                return false;
            }
            return lookup(evaluated, out value) && IsNotShownApart(function(argument), value);
        }

        /// <summary>
        /// <see cref="TableValue"/>'s check for the inverse functions, whose tables are read by the argument: a rational one
        /// was compared exactly by the table, and any other is held to an enclosure, as <c>arctan(e^(-1000))</c> is not 0.
        /// https://github.com/asc-community/AngouriMath/issues/2775
        /// </summary>
        private static bool InverseTableValueHolds(System.Func<Entity, Entity> function, Entity argument, Entity value)
            => argument.Evaled is Rational || IsNotShownApart(function(argument), value);

        public partial record Sinf
        {
            private protected override Entity IntrinsicCondition => Boolean.True;
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Sin(n),
                        { Evaled: Complex n } arg when isExact && !RestsOnARounding(arg) && TableValue(TrigonometryTableValues.PullSin, static x => new Sinf(x), arg, n, out var res) => res,
                        _ when Functions.Boolean.QuantifierFacts.WithoutWholePeriods(a, 2, static x => new Sinf(x), "Complex.sin_add_int_mul_two_pi") is { } reduced => reduced.InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a) => ((Sinf)@this).New(a), isExact);
        }

        public partial record Cosf
        {
            private protected override Entity IntrinsicCondition => Boolean.True;
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Cos(n),
                        { Evaled: Complex n } when isExact && !RestsOnARounding(a) && TableValue(TrigonometryTableValues.PullCos, static x => new Cosf(x), a, n, out var res) => res,
                        _ when Functions.Boolean.QuantifierFacts.WithoutWholePeriods(a, 2, static x => new Cosf(x), "Complex.cos_add_int_mul_two_pi") is { } reduced => reduced.InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a) => ((Cosf)@this).New(a), isExact);
        }

        public partial record Secantf
        {
            private protected override Entity IntrinsicCondition => !MathS.Cos(Argument).EqualTo(0); // Sec(x) = 1/cos(x) is undefined when cos(x) = 0
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                InnerEvalZeroedSinCosConditions.IsCosDefinitelyZero(Argument.InnerSimplified) ? MathS.NaN
                : ExpandOnOneArgument(Argument, a =>
                    a switch
                    {
                        { Evaled: Complex n } when !isExact || !RestsOnARounding(a) =>
                            isExact
                            ? TableValue(TrigonometryTableValues.PullCos, static x => new Cosf(x), a, n, out var res)
                              ? (1 / res).InnerSimplified
                              : null
                            : Secant(n),
                        _ when Functions.Boolean.QuantifierFacts.WithoutWholePeriods(a, 2, static x => new Secantf(x), "Complex.cos_add_int_mul_two_pi") is { } reduced => reduced.InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a) => ((Secantf)@this).New(a), isExact);
        }

        public partial record Cosecantf
        {
            private protected override Entity IntrinsicCondition => !MathS.Sin(Argument).EqualTo(0); // Csc(x) = 1/sin(x) is undefined when sin(x) = 0
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                InnerEvalZeroedSinCosConditions.IsSinDefinitelyZero(Argument.InnerSimplified) ? MathS.NaN
                : ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        { Evaled: Complex n } when !isExact || !RestsOnARounding(a) =>
                            isExact
                            ? TableValue(TrigonometryTableValues.PullSin, static x => new Sinf(x), a, n, out var res)
                              ? (1 / res).InnerSimplified
                              : null
                            : Cosecant(n),
                        _ when Functions.Boolean.QuantifierFacts.WithoutWholePeriods(a, 2, static x => new Cosecantf(x), "Complex.sin_add_int_mul_two_pi") is { } reduced => reduced.InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a) => ((Cosecantf)@this).New(a), isExact);
        }

        public partial record Arcsecantf
        {
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex
                ? MathS.Abs(Argument) >= 1 // Arcsec is defined for |x| >= 1 for reals
                : !Argument.EqualTo(0); // Arcsec is undefined at 0 in complex
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Arcsecant(n),
                        _ => null
                    },
                    (@this, a) => ((Arcsecantf)@this).New(a), isExact);
        }

        public partial record Arccosecantf
        {
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex
                ? MathS.Abs(Argument) >= 1 // Arccsc is defined for |x| >= 1 for reals
                : !Argument.EqualTo(0); // Arccsc is undefined at 0 in complex
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Complex n when !isExact => Number.Arccosecant(n),
                        _ => null
                    },
                    (@this, a) => ((Arccosecantf)@this).New(a), isExact);
        }

        public partial record Tanf
        {
            private protected override Entity IntrinsicCondition =>
                !MathS.Cos(Argument).EqualTo(0); // Tan(x) = sin(x)/cos(x) is undefined when cos(x) = 0

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                InnerEvalZeroedSinCosConditions.IsCosDefinitelyZero(Argument.InnerSimplified) ? MathS.NaN
                : ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        { Evaled: Complex n } when !isExact || !RestsOnARounding(a) =>
                            isExact
                            ? TableValue(TrigonometryTableValues.PullTan, static x => new Tanf(x), a, n, out var res) ? res : null
                            : Number.Tan(n),
                        _ when Functions.Boolean.QuantifierFacts.WithoutWholePeriods(a, 1, static x => new Tanf(x), "Complex.tan_add_int_mul_pi") is { } reduced => reduced.InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a) => ((Tanf)@this).New(a), isExact);
        }
        
        public partial record Cotanf
        {
            private protected override Entity IntrinsicCondition => !MathS.Sin(Argument).EqualTo(0); // Cotan(x) = cos(x)/sin(x) is undefined when sin(x) = 0
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                InnerEvalZeroedSinCosConditions.IsSinDefinitelyZero(Argument.InnerSimplified) ? MathS.NaN
                : ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        { Evaled: Complex n } when !isExact || !RestsOnARounding(a) =>
                            isExact
                            ? TableValue(TrigonometryTableValues.PullTan, static x => new Tanf(x), a, n, out var res) ? (1 / res).InnerSimplified : null
                            : Number.Cotan(n),
                        _ when Functions.Boolean.QuantifierFacts.WithoutWholePeriods(a, 1, static x => new Cotanf(x), "Complex.tan_add_int_mul_pi") is { } reduced => reduced.InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a) => ((Cotanf)@this).New(a), isExact);
        }

        public partial record Arcsinf
        {
            // Arcsin is defined for |x| <= 1 if we restrict to reals, but everywhere in complex
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex ? MathS.Abs(Argument) <= 1 : Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                a => a switch
                {
                    Complex n when !isExact => Number.Arcsin(n),
                    { Evaled: Complex n } when isExact && !RestsOnARounding(a) && InverseTrigonometricTableValues.PullArcsin(n, out var res) && InverseTableValueHolds(static x => new Arcsinf(x), a, res) => res,
                    // Increasing on [-1; 1]. https://github.com/asc-community/AngouriMath/issues/322
                    Set.Interval interval when IntervalArithmetic.MonotoneOn(interval, -1, 1, increasing: true, MathS.Arcsin, isExact) is { } image => image,
                    _ => null
                },
                (@this, a) => ((Arcsinf)@this).New(a), isExact);
        }
        
        public partial record Arccosf
        {
            // Arccos is defined for |x| <= 1 if we restrict to reals, but everywhere in complex
            private protected override Entity IntrinsicCondition =>
                Codomain < Domain.Complex ? MathS.Abs(Argument) <= 1 : Boolean.True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                a => a switch
                {
                    Complex n when !isExact => Number.Arccos(n),
                    { Evaled: Complex n } when isExact && !RestsOnARounding(a) && InverseTrigonometricTableValues.PullArccos(n, out var res) && InverseTableValueHolds(static x => new Arccosf(x), a, res) => res,
                    // Decreasing on [-1; 1]. https://github.com/asc-community/AngouriMath/issues/322
                    Set.Interval interval when IntervalArithmetic.MonotoneOn(interval, -1, 1, increasing: false, MathS.Arccos, isExact) is { } image => image,
                    _ => null
                },
                (@this, a) => ((Arccosf)@this).New(a), isExact);
        }
        
        public partial record Arctanf
        {
            // arctan(z) = (i/2)(ln(1 - iz) - ln(1 + iz)) has poles where 1 + z^2 = 0, at z = i and z = -i, where it
            // evaluates to an infinity, as ln(0) does: undefined there, as the tangent is where its cosine is 0.
            // The condition said True, and arctan(x) - arctan(x) simplified to 0, which has a value at i.
            // https://github.com/asc-community/AngouriMath/issues/2256
            private protected override Entity IntrinsicCondition => !(1 + Argument.Pow(2)).EqualTo(0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                a => a switch
                {
                    Complex n when !isExact => Number.Arctan(n),
                    Real r when r.EDecimal.IsPositiveInfinity() => MathS.pi / 2,
                    Real r when r.EDecimal.IsNegativeInfinity() => -MathS.pi / 2,
                    // The two finite angles arctan names outright, kept here beside the
                    // infinite ones rather than offered to the simplifier as candidates:
                    // there it lost to arctan(1) on node count, so a sum that came to
                    // pi/4 stopped one step short of it.
                    Integer(1) => MathS.pi / 4,
                    Integer(-1) => -MathS.pi / 4,
                    { Evaled: Complex n } when isExact && !RestsOnARounding(a) && InverseTrigonometricTableValues.PullArctan(n, out var res) && InverseTableValueHolds(static x => new Arctanf(x), a, res) => res,
                    // Increasing everywhere. https://github.com/asc-community/AngouriMath/issues/322
                    Set.Interval interval when IntervalArithmetic.Monotone(interval, increasing: true, MathS.Arctan, isExact) is { } image => image,
                    _ => null
                },
                (@this, a) => ((Arctanf)@this).New(a), isExact);
        }
        
        public partial record Arccotanf
        {
            // arccot(z) = arctan(1/z), so its poles are arctan's, z = i and z = -i. At 0 it is pi/2.
            // https://github.com/asc-community/AngouriMath/issues/2256
            private protected override Entity IntrinsicCondition => !(1 + Argument.Pow(2)).EqualTo(0);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) =>
                ExpandOnOneArgument(Argument,
                a => a switch
                {
                    Complex n when !isExact => Number.Arccotan(n),
                    { Evaled: Complex n } when isExact && !RestsOnARounding(a) && InverseTrigonometricTableValues.PullArccotan(n, out var res) && InverseTableValueHolds(static x => new Arccotanf(x), a, res) => res,
                    _ => null
                },
                (@this, a) => ((Arccotanf)@this).New(a), isExact);
        }
    }
}
