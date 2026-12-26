//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>A rounded number that has too few digits for what is claimed of it: that a solution is within 10^(-10) times its size.</summary>
    /// <remarks>
    /// All 8 digits of 1.1673040 are right for the solution 1.16730397..., and that is 2 10^(-8) away from it. So the number is not called wrong for that. It is wrong if no solution agrees with its digits:
    /// none is less than one in the last place away, here 10^(-7). A solution that was rounded or cut to these digits is closer than that. With 11 digits one in the last place is never more than 10^(-10) times the number.
    /// </remarks>
    private sealed record FewDigits(string HasOnly, Fraction LastPlace)
    {
        public string Why => $"{HasOnly}, and 11 are needed";

        public Interval Around(Fraction value) => new(value - LastPlace, value + LastPlace);

        /// <summary>Null if the number has enough digits, or if it is a fraction.</summary>
        public static FewDigits? Of(Complex number)
        {
            // Of u + v i the part counts that is less exact.
            var (size, last, digits) = ((Fraction)0, (Fraction)0, 0);
            foreach (var part in new[] { number.RealPart, number.ImaginaryPart })
            {
                if (!part.IsFinite || FractionOf(part) is not { } value) return null;
                if (Size(value) > size) size = Size(value);
                if (part is Rational) continue;
                var exponent = part.EDecimal.Exponent.ToInt32Checked();
                var place = exponent < 0 ? 1 / Ten(-exponent) : Ten(exponent);
                if (place > last) (last, digits) = (place, part.EDecimal.Precision().ToInt32Checked());
            }
            return last * Ten(10) > size ? new($"{Near.TextOf(number)} has only {digits} digit{(digits == 1 ? "" : "s")}", last) : null;
        }
    }
}
