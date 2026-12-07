//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using PeterO.Numbers;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Core.Sets
{
    internal static partial class SetOperators
    {
        internal static (ConditionalSet one, ConditionalSet another) MergeToOneVariable
            (ConditionalSet one, ConditionalSet another)
        {
            var stat1 = another.Predicate.Substitute(another.Var, one.Var);
            return (one, (ConditionalSet)another.New(one.Var, stat1));
        }

        /// <summary>
        /// Negative, zero or positive as the real constant <paramref name="a"/> is below, at or above
        /// <paramref name="b"/>, each given with its value; <see langword="null"/> where that is not decided.
        /// </summary>
        /// <remarks>
        /// Two spellings of one number evaluate to decimals that can differ in the last digit:
        /// <c>(1 + sqrt(5)) / 2</c> and <c>1/2 + sqrt(5) / 2</c> do, so comparing the decimals put
        /// the first strictly inside <c>(0; 1/2 + sqrt(5) / 2)</c>, and <c>x^2 + x &lt;= 1</c> lost its
        /// root. Decimals far enough apart that rounding cannot have put them there are compared as
        /// they are; nearer ones by an interval enclosing the difference, and as equal only where
        /// the difference simplifies to zero. Two decimals that agree are not taken for one number.
        /// https://github.com/asc-community/AngouriMath/issues/2732 Reading the decimals at all goes with
        /// downcasting in v3: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </remarks>
        internal static int? Order(Entity a, Entity.Number.Real aValue, Entity b, Entity.Number.Real bValue)
        {
            if (a == b)
                return 0;
            if (aValue.IsNaN || bValue.IsNaN)
                return null;
            var (x, y) = (aValue.EDecimal, bValue.EDecimal);
            if (a is Entity.Number.Real && b is Entity.Number.Real || !x.IsFinite || !y.IsFinite)
                return x.CompareTo(y);
            var difference = x.Subtract(y);
            var scale = EDecimal.Max(EDecimal.One, EDecimal.Max(x.Abs(), y.Abs()));
            if (difference.Abs().CompareTo(scale.Multiply(ApartShare)) > 0)
                return difference.Sign;
            var gap = a - b;
            foreach (var digits in OrderDigits)
                if (Numerics.PreciseEvaluation.Of(gap, digits) is { Re: var re } && (re.Low.Sign > 0 || re.High.Sign < 0))
                    return re.Low.Sign > 0 ? 1 : -1;
            return gap.Simplify() is Entity.Number.Complex { IsZero: true } ? 0 : null;
        }

        /// <summary><see cref="Order(Entity, Entity.Number.Real, Entity, Entity.Number.Real)"/> of two constants that evaluate to real numbers.</summary>
        internal static int? Order(Entity a, Entity b)
            => a == b ? 0
                : a.Evaled is Entity.Number.Real aValue && b.Evaled is Entity.Number.Real bValue ? Order(a, aValue, b, bValue) : null;

        /// <summary>
        /// How far apart, relative to their size, two hundred-digit decimals are told apart as they
        /// are: half the digits, which no rounding of an evaluation reaches.
        /// </summary>
        [ConstantField] private static readonly EDecimal ApartShare = EDecimal.FromString("1E-50");

        /// <summary>The digits a difference nearer than <see cref="ApartShare"/> is enclosed in, in turn.</summary>
        [ConstantField] private static readonly int[] OrderDigits = { 60, 150 };
    }
}
