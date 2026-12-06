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
        /// a real number, or two decimals too close to tell apart.
        /// </summary>
        /// <remarks>
        /// Two spellings of one number round apart in their last digits, <c>1/sqrt(2)</c> a
        /// little below <c>sqrt(2)/2</c>, so their decimals do not order them: they are equal where
        /// their difference cancels to an exact 0, and undecided otherwise. Read off the decimals,
        /// <c>1/sqrt(2) in [0; sqrt(2)/2)</c> was decided yes.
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
            return x.EDecimal.IsFinite && y.EDecimal.IsFinite && !x.EDecimal.IsZero && !y.EDecimal.IsZero
                && (a - b).Evaled is Number.Complex { IsZero: true } ? 0 : null;
        }

        internal static (ConditionalSet one, ConditionalSet another) MergeToOneVariable
            (ConditionalSet one, ConditionalSet another)
        {
            var stat1 = another.Predicate.Substitute(another.Var, one.Var);
            return (one, (ConditionalSet)another.New(one.Var, stat1));
        }
    }
}
