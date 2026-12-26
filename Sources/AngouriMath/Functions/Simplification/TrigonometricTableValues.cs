//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using PeterO.Numbers;

namespace AngouriMath.Functions
{
    using static Entity;
    using static Entity.Number;
    using TrigTable = List<(int n, Entity res)>;
    internal static class TrigonometryTableValues
    {
        /// <summary>
        /// An angle that is a rational part of a full circle, reduced to lowest
        /// terms within <c>[0; 1)</c>. The tables hold the angles <c>2pi/n</c>, and are read by such a fraction alone, so that
        /// which entry is read takes no digits. They were read by decimals, to all but ten of the working digits: with ten
        /// digits every entry agreed with every angle, and <c>sin(pi/2)</c> was <c>sqrt(3)/2</c>, and the angles of the
        /// tables had the digits set when they were first read, so that no other setting found them.
        /// https://github.com/asc-community/AngouriMath/issues/3225
        /// </summary>
        internal readonly struct PartOfACircle
        {
            private readonly int numerator, denominator;

            /// <param name="numerator">Any whole number whose size leaves the arithmetic here within an <see cref="int"/></param>
            /// <param name="denominator">A positive one</param>
            internal PartOfACircle(int numerator, int denominator)
            {
                numerator %= denominator;
                if (numerator < 0)
                    numerator += denominator;
                var (a, b) = (numerator, denominator);
                while (b != 0)
                    (a, b) = (b, a % b);
                (this.numerator, this.denominator) = (numerator / a, denominator / a);
            }

            internal PartOfACircle Doubled => new(2 * numerator, denominator);
            internal PartOfACircle HalfACircleLess => new(2 * numerator - denominator, 2 * denominator);
            internal PartOfACircle TakenFromHalfACircle => new(denominator - 2 * numerator, 2 * denominator);
            internal PartOfACircle Negated => new(-numerator, denominator);

            /// <summary>Whether the sine is negative: past half the circle.</summary>
            internal bool HasANegativeSine => 2 * numerator > denominator;
            /// <summary>Whether the cosine is negative: strictly between a quarter of the circle and three.</summary>
            internal bool HasANegativeCosine => 4 * numerator > denominator && 4 * numerator < 3 * denominator;

            /// <summary>Whether the cosine is 0.</summary>
            internal bool IsAQuarterOrThree => denominator == 4;

            /// <summary>The value <paramref name="table"/> holds for the angle; null where it holds none.</summary>
            internal Entity? In(TrigTable table)
            {
                // The angle 0, which is 0/1 here, is the full circle, 2pi/1.
                if (numerator <= 1)
                    foreach (var (n, value) in table)
                        if (n == denominator)
                            return IsWrittenThroughTheComplexNumbers(value) ? null : value;
                return null;
            }
        }

        /// <summary>
        /// The largest denominator of a part of the circle any lookup answers. The tables hold <c>2pi/n</c> for <c>n</c> up to
        /// 24, and the lookups reach their negations, their differences from half a circle, and the angles whose double is one.
        /// </summary>
        internal const int LargestDenominator = 48;

        /// <summary>
        /// The part of the circle that <paramref name="angle"/>, an evaluated angle, is within its rounding of, of those a
        /// lookup answers. That the angle is it is for the caller to settle: it is near it, to all but ten of the working
        /// digits, relative to the angle and the period, as what evaluating an exact angle and reducing it leaves. With few
        /// digits ten of them are all, and the distance is held below half of the least one between two such parts besides,
        /// so that there is never a choice. https://github.com/asc-community/AngouriMath/issues/1944
        /// https://github.com/asc-community/AngouriMath/issues/3225
        /// </summary>
        internal static PartOfACircle? Nearest(EDecimal angle)
        {
            if (!angle.IsFinite)
                return null;
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            var twoPi = InternalAMExtensions.ConstantCache.Lookup(context).TwoPi;
            var reduced = Number.CtxMod(Number.CtxAdd(Number.CtxMod(angle, twoPi), twoPi), twoPi);
            if (!reduced.IsFinite)
                return null;
            // Which part it is near takes a double: they are a two-thousandth of the circle apart or more.
            var part = reduced.ToDouble() / (2 * System.Math.PI);
            for (var denominator = 1; denominator <= LargestDenominator; denominator++)
            {
                var numerator = System.Math.Round(part * denominator);
                if (System.Math.Abs(part - numerator / denominator) > NearInParts)
                    continue;
                var exact = Number.CtxDivide(Number.CtxMultiply(twoPi, (int)numerator), denominator);
                return AgreesToTheWorkingDigits(reduced, exact, angle.Abs().Add(twoPi)) ? new((int)numerator, denominator) : null;
            }
            return null;
        }

        /// <summary>Less than half of <c>1/47 - 1/48</c>, the least distance between two parts of denominators up to 48.</summary>
        private const double NearInParts = 1E-4;

        /// <summary>
        /// Whether two evaluations agree to all but ten of the working digits, relative to <paramref name="scale"/>: what
        /// evaluating an exact argument leaves. It was an absolute 1e-16, so <c>sin(pi/6 + 10^(-20))</c> was exactly
        /// <c>1/2</c> and <c>tan(pi/4 + 10^(-18))</c> exactly 1. Farther apart, the table is not asked, which leaves the
        /// value unanswered rather than wrong. https://github.com/asc-community/AngouriMath/issues/1944
        /// With ten digits or fewer it holds of any two, so a caller asks it only of a value it found to be near.
        /// </summary>
        internal static bool AgreesToTheWorkingDigits(EDecimal a, EDecimal b, EDecimal scale)
            => a.Subtract(b).Abs().CompareTo(scale.ScaleByPowerOfTen(10 - MathS.Settings.DecimalPrecisionContext.Value.Precision.ToInt32Checked())) <= 0;

        /// <summary>
        /// Whether a value is written through numbers that are not real: <c>i</c>, or a square root
        /// of a negative number. Every angle here is real, so such a value is a real number whose
        /// radical form needs the complex numbers, casus irreducibilis, and the function of its angle
        /// is the shorter answer: <c>cos(2pi/7)</c> is
        /// <c>(-1 + cbrt((7 + 21 sqrt(-3))/2) + cbrt((7 - 21 sqrt(-3))/2))/6</c>, and no real
        /// radical form exists. <c>sin(pi/7)</c> simplified to the half-angle of it, many times
        /// longer than the input. Such an entry is passed over rather than removed, so the closed form
        /// stays on record. https://github.com/asc-community/AngouriMath/issues/2143
        /// </summary>
        private static bool IsWrittenThroughTheComplexNumbers(Entity value)
            => value.Nodes.Any(node => node is Complex and not Real
                || node is Powf(Real { IsNegative: true }, Rational { ERational.Denominator.IsEven: true }));

        /// <summary>
        /// Tries a lookup on the angle and then on the angle turned by half a circle,
        /// taking the sign back over the turn if <paramref name="oddOverHalfTurn"/>. Sine
        /// and cosine both change sign; the tangent's period *is* half a circle, so it does
        /// not.
        /// </summary>
        /// <remarks>
        /// Every angle in the tables below is written <c>2pi/n</c>, so they name nothing at
        /// all between <c>2pi/5</c> and <c>2pi/3</c> -- the whole lower half of the circle
        /// is missing, and most of the second quadrant with it. The identities each Pull
        /// tries reach some of what is missing and not the rest, which is why
        /// <c>sin(2pi/3)</c> was answered exactly while its neighbour <c>sin(5pi/3)</c>, the
        /// same value negated, was left as written. Turning the argument by half a circle
        /// and taking the sign back is what the tables are short of. It is applied once,
        /// around the lookups rather than inside them, so it cannot turn back and loop.
        /// https://github.com/asc-community/AngouriMath/issues/743
        /// </remarks>
        private static bool OrHalfTurn(System.Func<PartOfACircle, Entity?> lookup,
            PartOfACircle angle, bool oddOverHalfTurn,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity? res)
        {
            if (lookup(angle) is { } here)
            {
                res = here;
                return true;
            }
            if (lookup(angle.HalfACircleLess) is { } turned)
            {
                // Folded here rather than left to whoever receives it. The negation is built
                // above a value that is already in its final form, so nothing downstream is
                // obliged to look at it again -- and where the answer is wrapped rather than
                // rebuilt, nothing does: cos(0 ^ y) came back as `-(-1) provided ...` and
                // needed a second InnerSimplified to become `1 provided ...`, which is an
                // idempotence failure rather than a cosmetic one.
                // https://github.com/asc-community/AngouriMath/issues/930
                res = oddOverHalfTurn ? (-turned).InnerSimplified : turned;
                return true;
            }
            res = null;
            return false;
        }

        /// <summary>Sine read off the table itself, which is where the exact values are.</summary>
        // sin(x) = sin(pi - x)
        private static Entity? SinFromTable(PartOfACircle angle) => angle.In(TableSin) ?? angle.TakenFromHalfACircle.In(TableSin);

        /// <summary>
        /// Sine built out of the cosine of the doubled angle. Tried only after every table
        /// reading has been, because what it builds is a nested radical where the table has
        /// a flat one: at 6pi/5 it gives sqrt((1 + (sqrt(5) - 1)/4) / 2) for a value the
        /// table names as (sqrt(5) + 1)/4, and the roots of x^5 = 1 then come back written
        /// two different ways.
        /// </summary>
        private static Entity? SinFromDoubledAngle(PartOfACircle angle)
        {
            // sin(x) = +-sqrt((1 - cos(2x)) / 2)
            if (angle.Doubled.In(TableCos) is not { } cosine)
                return null;
            Entity res = MathS.Sqrt((1 - cosine) / 2);
            return angle.HasANegativeSine ? res * -1 : res;
        }

        internal static bool PullSin(PartOfACircle angle,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity? res)
            => OrHalfTurn(SinFromTable, angle, oddOverHalfTurn: true, out res)
            || (res = SinFromDoubledAngle(angle)) is not null;

        // cos(x) = cos(-x)
        private static Entity? CosFromTable(PartOfACircle angle) => angle.In(TableCos) ?? angle.Negated.In(TableCos);

        private static Entity? CosFromDoubledAngle(PartOfACircle angle)
        {
            // cos(x) = +-sqrt((1 + cos(2x)) / 2)
            if (angle.Doubled.In(TableCos) is not { } cosine)
                return null;
            Entity res = MathS.Sqrt((1 + cosine) / 2);
            return angle.HasANegativeCosine ? res * -1 : res;
        }

        internal static bool PullCos(PartOfACircle angle,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity? res)
            => OrHalfTurn(CosFromTable, angle, oddOverHalfTurn: true, out res)
            || (res = CosFromDoubledAngle(angle)) is not null;

        // tan(x) = -tan(pi - x)
        private static Entity? TanFromTable(PartOfACircle angle)
            => angle.In(TableTan) ?? (angle.TakenFromHalfACircle.In(TableTan) is { } negated ? negated * -1 : null);

        // tan(x) = sqrt((1 - cos(2x)) / (1 + cos(2x))), of an angle whose double is a table's 2pi/n for n of at least 3, and so
        // in the first quadrant or the third
        private static Entity? TanFromDoubledAngle(PartOfACircle angle)
            => angle.Doubled.In(TableCos) is { } cosine ? MathS.Sqrt((1 - cosine) / (1 + cosine)) : null;

        internal static bool PullTan(PartOfACircle angle,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity? res)
            => OrHalfTurn(TanFromTable, angle, oddOverHalfTurn: false, out res)
            || (res = TanFromDoubledAngle(angle)) is not null;

        /// <summary>
        /// The cotangent, one over the tangent; and 0 at a quarter of the circle and at three, where the tangent has no value
        /// and one over it was <c>NaN</c> with 13 to 17 digits. https://github.com/asc-community/AngouriMath/issues/3225
        /// </summary>
        internal static bool PullCotan(PartOfACircle angle,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity? res)
        {
            res = angle.IsAQuarterOrThree ? Integer.Zero : PullTan(angle, out var tangent) ? (1 / tangent).InnerSimplified : null;
            return res is not null;
        }

        private static Entity Sqrt(Entity a) => MathS.Pow(a, f1_2);
        private static Entity Cbrt(Entity a) => MathS.Pow(a, f1_3);
        [ConstantField] private static readonly Entity f1_2 = Rational.Create(1, 2);
        [ConstantField] private static readonly Entity f1_3 = Rational.Create(1, 3);
        [ConstantField] private static readonly Entity f1_4 = Rational.Create(1, 4);
        [ConstantField] private static readonly Entity f1_5 = Rational.Create(1, 5);
        [ConstantField] private static readonly Entity f1_6 = Rational.Create(1, 6);
        [ConstantField] private static readonly Entity f1_8 = Rational.Create(1, 8);
        [ConstantField] private static readonly Entity f1_16 = Rational.Create(1, 16);
        [ConstantField] private static readonly Entity i = MathS.i;
        /// <summary>The angle <c>2pi/n</c> of a table, which is told by its <paramref name="n"/>.</summary>
        private static int TwoPiOver(int n) => n;

        /// <summary>
        /// Credit: https://en.wikipedia.org/wiki/Trigonometric_constants_expressed_in_real_radicals#List_of_trigonometric_constants_of_2%CF%80/n
        /// Although some formulas have been changed because they are wrong on Wikipedia
        /// </summary>
        // TODO: Some values here (e.g. sin(2pi/7)) are not present on Wikipedia. Needs additional reference sources.
        [ConstantField] private static readonly TrigTable TableSin = new()
        {
            (TwoPiOver(1), 0),
            (TwoPiOver(2), 0),
            (TwoPiOver(3), f1_2 * Sqrt(3)),
            (TwoPiOver(4), 1),
            (TwoPiOver(5), f1_4 * Sqrt(10 + 2 * Sqrt(5))),
            (TwoPiOver(6), f1_2 * Sqrt(3)),
            (TwoPiOver(7), Sqrt(1 - MathS.Pow(f1_6 * (-1 + Cbrt((7 + 21 * Sqrt(-3)) / 2) + Cbrt((7 - 21 * Sqrt(-3)) / 2)), 2))),
            (TwoPiOver(8), f1_2 * Sqrt(2)),
            // TODO: Why was this removed but not other TwoPiOver(9) values?
            // (TwoPiOver(9), i / 2 * (Cbrt((-1 - Sqrt(-3)) / 2) - Cbrt((-1 + Sqrt(-3)) / 2))),
            (TwoPiOver(10), f1_4 * Sqrt(10 - 2 * Sqrt(5))),
            (TwoPiOver(12), f1_2),
            // (TwoPiOver(14), f1_24 * Sqrt(3 * (112 - Cbrt(14336 + Sqrt(-5549064193)) - Cbrt(14336 - Sqrt(-5549064193))))),
            // Incorrect simplification! sin(2pi/14) = 0.433883739117558120475768332848358754609990727787459876444...
            //                  Above simplification = 0.433883739105630062845060102366441172904921259133054243740...
            (TwoPiOver(15), f1_8 * (Sqrt(15) + Sqrt(3) - Sqrt(10 - 2 * Sqrt(5)))),
            (TwoPiOver(16), f1_2 * Sqrt(2 - Sqrt(2))),
            (TwoPiOver(17), f1_4 * Sqrt(8 - Sqrt(2 * (
                                                15 + Sqrt(17) + Sqrt(34 - 2 * Sqrt(17)) - 2 * Sqrt(
                                                    17 + 3 * Sqrt(17) - Sqrt(170 + 38 * Sqrt(17))
                                                    )
                                                )))),
            (TwoPiOver(18), i * f1_4 * (Cbrt(4 - 4 * Sqrt(-3)) - Cbrt(4 + 4 * Sqrt(-3)))),
            (TwoPiOver(20), f1_4 * (Sqrt(5) - 1)),
            (TwoPiOver(24), f1_4 * (Sqrt(6) - Sqrt(2)))
        };

        [ConstantField] private static readonly TrigTable TableCos = new()
        {
            (TwoPiOver(1), 1),
            (TwoPiOver(2), -1),
            (TwoPiOver(3), -f1_2),
            (TwoPiOver(4), 0),
            (TwoPiOver(5), f1_4 * (Sqrt(5) - 1)),
            (TwoPiOver(6), f1_2),
            (TwoPiOver(7), f1_6 * (-1 + Cbrt((7 + 21 * Sqrt(-3)) / 2) + Cbrt((7 - 21 * Sqrt(-3)) / 2))),
            (TwoPiOver(8), f1_2 * Sqrt(2)),
            (TwoPiOver(9), f1_2 * (Cbrt((-1 + Sqrt(-3)) / 2) + Cbrt((-1 - Sqrt(-3)) / 2))),
            (TwoPiOver(10), f1_4 * (Sqrt(5) + 1)),
            (TwoPiOver(12), f1_2 * Sqrt(3)),
            // (TwoPiOver(14), f1_24 * Sqrt(3 * (80 + Cbrt(14336 + Sqrt(-5549064193)) + Cbrt(14336 - Sqrt(-5549064193))))),
            // Incorrect simplification! cos(2pi/14) = 0.900968867902419126236102319507445051165919162131857150053...
            //                  Above simplification = 0.900968867908163376042627598612270994870357666484835165523...
            (TwoPiOver(15), f1_8 * (1 + Sqrt(5) + Sqrt(30 - 6 * Sqrt(5)))),
            (TwoPiOver(16), f1_2 * Sqrt(2 + Sqrt(2))),
            (TwoPiOver(17), f1_16 * (-1 + Sqrt(17) + Sqrt(34 - 2 * Sqrt(17)) + 2 * Sqrt(
                17 + 3 * Sqrt(17) - Sqrt(34 - 2 * Sqrt(17)) - 2 * Sqrt(34 + 2 * Sqrt(17))
                ))),
            (TwoPiOver(18), f1_4 * (Cbrt(4 + 4 * Sqrt(-3)) + Cbrt(4 - 4 * Sqrt(-3)))),
            (TwoPiOver(20), f1_4 * Sqrt(10 + 2 * Sqrt(5))),
            (TwoPiOver(24), f1_4 * (Sqrt(6) + Sqrt(2)))
        };

        [ConstantField] private static readonly TrigTable TableTan = new()
        {
            (TwoPiOver(1), 0),
            (TwoPiOver(2), 0),
            (TwoPiOver(3), -Sqrt(3)),
            (TwoPiOver(4), Real.NaN), // tan (pi / 2) is undefined
            (TwoPiOver(5), Sqrt(5 + 2 * Sqrt(5))),
            (TwoPiOver(6), Sqrt(3)),
            (TwoPiOver(8), 1),
            (TwoPiOver(10), Sqrt(5 - 2 * Sqrt(5))),
            (TwoPiOver(12), f1_3 * Sqrt(3)),
            // (TwoPiOver(14), Sqrt(
            //     (112 - Cbrt(14336 + Sqrt(-5549064193)) - Cbrt(14336 - Sqrt(-5549064193)))
            //     /
            //     (80 + Cbrt(14336 + Sqrt(-5549064193)) + Cbrt(14336 - Sqrt(-5549064193)))
            //     )),
            // Incorrect simplification! tan(2pi/14) = 0.481574618807528644332162353056970575219078891752299935554...
            //                  Above simplification = 0.231914113463908048843246525445639553891057785614708159332...
            (TwoPiOver(15), f1_2 * (-3 * Sqrt(3) - Sqrt(15) + Sqrt(50 + 22 * Sqrt(5)))),
            (TwoPiOver(16), Sqrt(2) - 1),
            (TwoPiOver(20), f1_5 * Sqrt(25 - 10 * Sqrt(5))),
            (TwoPiOver(24), 2 - Sqrt(3))
        };
    }
}