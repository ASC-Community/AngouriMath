//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Core.Sets
{
    internal static partial class SetOperators
    {
        /// <summary>
        /// The order of two ends of intervals, or of a point and an end, by value: negative where
        /// <paramref name="a"/> is below <paramref name="b"/>, 0 where they are equal, positive
        /// where it is above; <see langword="null"/> where that is not decided -- an end that is not
        /// a real number, or two values the evaluations cannot tell apart and nothing else settles.
        /// </summary>
        /// <remarks>
        /// Two spellings of one number round apart in their last digits, <c>1/sqrt(2)</c> a
        /// little below <c>sqrt(2)/2</c>, so their decimals do not order them, and read off the
        /// decimals <c>1/sqrt(2) in [0; sqrt(2)/2)</c> was decided yes. Values that close are
        /// equal only where <see cref="FiniteSet.SameNumber"/> shows it, by their difference
        /// simplifying to 0, and ordered only where enclosures in twice the working digits, or a
        /// rational difference, put them apart. A difference that merely evaluates to 0 shows
        /// nothing: the evaluation rounds anything below half the working digits to 0, so
        /// <c>pi + 10^(-60)</c> would be <c>pi</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2756
        /// </remarks>
        internal static int? Order(Entity a, Entity b)
        {
            if (a == b)
                return 0;
            if (a.Evaled is not Real { IsNaN: false } x || b.Evaled is not Real { IsNaN: false } y)
                return null;
            if (Ordered(a, b, x, y) is { } order)
                return order;
            switch (FiniteSet.SameNumber(a, x, b, y))
            {
                case true:
                    return 0;
                case null:
                    return null;
            }
            // Not the same number: which side each is on, where that is shown.
            if (Numerics.PreciseEvaluation.Of(a, EnclosureDigits) is { } left
                && Numerics.PreciseEvaluation.Of(b, EnclosureDigits) is { } right)
            {
                if (left.Re.High.CompareTo(right.Re.Low) < 0)
                    return -1;
                if (right.Re.High.CompareTo(left.Re.Low) < 0)
                    return 1;
            }
            return (a - b).Simplify() is Rational { IsZero: false } difference ? difference.ERational.Sign : null;
        }

        /// <summary>Twice the working digits, as <see cref="FiniteSet.SameNumber"/> encloses in.</summary>
        private static int EnclosureDigits
        {
            get
            {
                var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
                return precision.CanFitInInt32() ? System.Math.Min(System.Math.Max(2 * precision.ToInt32Unchecked(), 50), 2000) : 2000;
            }
        }

        internal static (ConditionalSet one, ConditionalSet another) MergeToOneVariable
            (ConditionalSet one, ConditionalSet another)
        {
            var stat1 = another.Predicate.Substitute(another.Var, one.Var);
            return (one, (ConditionalSet)another.New(one.Var, stat1));
        }
    }
}
