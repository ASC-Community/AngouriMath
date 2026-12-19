//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Numerics;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        partial record Set
        {
            partial record FiniteSet
            {
                /// <summary>
                /// Whether two members without variables whose evaluations differ are the same number:
                /// <see langword="true"/> where their difference simplifies to 0,
                /// <see langword="false"/> where their values are apart, and <see langword="null"/>
                /// where neither is shown.
                /// </summary>
                /// <remarks>
                /// <para>
                /// A finite set keys its members by their evaluations, which are rounded to the
                /// working digits, so one number written two ways can be two keys:
                /// <c>sqrt(8)</c> evaluates to <c>...283145</c> and <c>2 sqrt(2)</c> to
                /// <c>...283146</c>. A miss on the key was taken for "not a member", and
                /// <c>sqrt(8) in { 2 sqrt(2) }</c> was false.
                /// https://github.com/asc-community/AngouriMath/issues/2755
                /// </para>
                /// <para>
                /// Values that are not near, as <see cref="AreNear"/> says, are different numbers, as a
                /// miss on the key has always said. Nearer than that the evaluations cannot tell, and the two are
                /// compared by enclosures in twice the working digits, which are apart only where
                /// the numbers are, and then by simplifying their difference, which is 0 only where
                /// they are equal. A difference that simplifies to a nonzero rational settles them
                /// apart. Anything else is not decided, and so is a pair of which one is a decimal:
                /// an evaluated set has its members rounded, and <c>2.8284...145</c> and
                /// <c>2.8284...146</c> are where <c>sqrt(8)</c> and <c>2 sqrt(2)</c> were.
                /// </para>
                /// </remarks>
                internal static bool? SameNumber(Entity left, Complex leftValue, Entity right, Complex rightValue)
                {
                    if (!AreNear(leftValue, rightValue))
                        return false;
                    // A decimal is what an evaluation rounded, and two that agree this far are
                    // not told apart by it, as an equality of two such decimals is not decided.
                    if (left is Number { IsExact: false } || right is Number { IsExact: false })
                        return null;
                    // Two members that evaluate alike to the working digits share a key, and are told apart
                    // only by more: the roots sqrt(2) -+ 10^(-150) of x^2 - 2 sqrt(2) x + 2 - 10^(-300) were
                    // one. https://github.com/asc-community/AngouriMath/issues/2913
                    var alike = leftValue == rightValue;
                    if (alike)
                        return SameNumberAlike(left, right);
                    var digits = EnclosureDigits;
                    if (PreciseEvaluation.Of(left, digits) is { } leftBox
                        && PreciseEvaluation.Of(right, digits) is { } rightBox
                        && (Apart(leftBox.Re, rightBox.Re) || Apart(leftBox.Im, rightBox.Im)))
                        return false;
                    // Members written with more digits than those come apart further on, as members that evaluate
                    // alike do, and their difference simplified can be 0 when they are not: the roots sqrt(2) - 10^(-100)
                    // and sqrt(2) of a quartic, in Ferrari's radicals, were one.
                    // https://github.com/asc-community/AngouriMath/issues/2913
                    if (ApartAsTheDigitsRise(left, right, onlyPastTheWorkingDigits: true))
                        return false;
                    // Not simplified at length, as for members that evaluate alike: the difference of two roots of
                    // 4 x^4 - 4 sqrt(2) x + 3 + (1 - erf(25)) (sqrt(2) - 1) = 0 in Ferrari's radicals took most of a minute.
                    // https://github.com/asc-community/AngouriMath/issues/2891
                    if ((left - right).Complexity > MostComplexityToSimplify)
                        return (left - right).InnerSimplified is Integer { IsZero: true } ? true : null;
                    var difference = (left - right).Simplify();
                    if (difference is Integer { IsZero: true })
                        return true;
                    if (difference is Complex { RealPart: Rational, ImaginaryPart: Rational })
                        return false;
                    return null;
                }

                /// <summary>
                /// Whether two finite evaluations are within ten digits more than
                /// <see cref="MathS.Settings.DowncastingTolerance"/> of each other in both parts, relative to the
                /// larger of their parts and 1. Values that are not finite are near nothing: two equal
                /// infinities share a key.
                /// </summary>
                /// <remarks>
                /// An evaluation rounds each part within the tolerance onto a rational, and can be off by about
                /// as much, so values the tolerance apart can be one number. <c>(4 + pi / 10^50 + sqrt(pi^2 / 10^100)) / 2</c>
                /// is <c>2 + pi 10^(-50)</c> and evaluates to 2, as its radicand is rounded onto 0, so
                /// <c>2 + pi 10^(-50)</c> was not near it, and not in the roots of
                /// <c>x^2 - (4 + pi 10^(-50)) x + 2 (2 + pi 10^(-50)) = 0</c>.
                /// https://github.com/asc-community/AngouriMath/issues/2885
                /// </remarks>
                private static bool AreNear(Complex left, Complex right)
                {
                    if (!left.IsFinite || !right.IsFinite)
                        return false;
                    var context = Thirty;
                    var gap = EDecimal.Max(
                        left.RealPart.EDecimal.Subtract(right.RealPart.EDecimal, context).Abs(),
                        left.ImaginaryPart.EDecimal.Subtract(right.ImaginaryPart.EDecimal, context).Abs());
                    return gap.CompareTo(MathS.Settings.DowncastingTolerance.ScaleByPowerOfTen(10).Multiply(Scale(left, right), context)) <= 0;
                }

                [AngouriMath.Core.ConstantField]
                private static readonly EContext Thirty = EContext.ForPrecision(30);

                private static EDecimal Scale(Complex left, Complex right)
                    => EDecimal.Max(EDecimal.One, EDecimal.Max(
                        EDecimal.Max(left.RealPart.EDecimal.Abs(), left.ImaginaryPart.EDecimal.Abs()),
                        EDecimal.Max(right.RealPart.EDecimal.Abs(), right.ImaginaryPart.EDecimal.Abs())));

                // Twice the working digits: two numbers the evaluations put within their last digit
                // of each other, as pi and pi + 10^(-100) are, are told apart where they differ.
                private static int EnclosureDigits
                {
                    get
                    {
                        var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
                        return precision.CanFitInInt32() ? System.Math.Min(System.Math.Max(2 * precision.ToInt32Unchecked(), 50), 2000) : 2000;
                    }
                }

                /// <summary>
                /// <see cref="SameNumber"/> for two members whose evaluations to the working digits are the same,
                /// which share a key. Decided once for each pair of members, since a set is built again from the
                /// members of another many times over in a solve.
                /// </summary>
                private static bool? SameNumberAlike(Entity left, Entity right)
                {
                    var precision = EnclosureDigits;
                    var decided = alikeDecisions.GetValue(left, static _ => new());
                    lock (decided)
                        foreach (var (other, at, same) in decided)
                            if (ReferenceEquals(other, right) && at == precision)
                                return same;
                    var result = DecideAlike(left, right);
                    lock (decided)
                        decided.Add((right, precision, result));
                    return result;
                }

                [AngouriMath.Core.ConstantField]
                private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Entity, List<(Entity Other, int Precision, bool? Same)>> alikeDecisions = new();

                /// <summary>
                /// <paramref name="member"/> enclosed to <paramref name="digits"/>, worked out once for each member and
                /// number of digits: three roots that evaluate alike are three pairs, and each root is in two.
                /// </summary>
                private static PreciseComplexInterval? EnclosureOf(Entity member, int digits)
                {
                    var enclosed = enclosures.GetValue(member, static _ => new());
                    lock (enclosed)
                        foreach (var (at, box) in enclosed)
                            if (at == digits)
                                return box;
                    var result = PreciseEvaluation.Of(member, digits);
                    lock (enclosed)
                        enclosed.Add((digits, result));
                    return result;
                }

                [AngouriMath.Core.ConstantField]
                private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Entity, List<(int Digits, PreciseComplexInterval? Box)>> enclosures = new();

                /// <summary>
                /// Whether two members that evaluate alike are one number: the same once simplified, or enclosures
                /// apart, or their difference simplified to 0 or to another number. The enclosures start at the digits
                /// the longest number either is written with has beyond the working ones, where two such members first
                /// come apart, and rise to twice that, and no further than <see cref="MostEnclosureDigits"/>: the roots
                /// <c>a</c> and <c>a +- 10^(-150)</c> of a cubic written with numbers of 300 digits come apart in its
                /// <c>D0</c>, of 600. A difference is not simplified at length: of two roots in Cardano's radicals it
                /// took more than a minute.
                /// https://github.com/asc-community/AngouriMath/issues/2913
                /// </summary>
                private static bool? DecideAlike(Entity left, Entity right)
                {
                    if (left.InnerSimplified == right.InnerSimplified)
                        return true;
                    if (ApartAsTheDigitsRise(left, right, onlyPastTheWorkingDigits: false))
                        return false;
                    if ((left - right).Complexity > MostComplexityToSimplify)
                        return (left - right).InnerSimplified is Integer { IsZero: true } ? true : null;
                    return (left - right).Simplify() switch
                    {
                        Integer { IsZero: true } => true,
                        Complex { RealPart: Rational, ImaginaryPart: Rational } => false,
                        _ => null,
                    };
                }

                /// <summary>
                /// Whether enclosures of two members leave them apart, at digits starting from those the longest number
                /// either is written with has beyond the working ones, and rising to twice that, at most
                /// <see cref="MostEnclosureDigits"/>; where <paramref name="onlyPastTheWorkingDigits"/>, never where
                /// that start is the working enclosure digits, which the caller has tried.
                /// </summary>
                private static bool ApartAsTheDigitsRise(Entity left, Entity right, bool onlyPastTheWorkingDigits)
                {
                    // And the orders the numbers span, a tail erfc(a) counted by its size: the roots 1/sqrt(2) -+ 2.4 10^(-274) i
                    // of 4 x^4 - 4 sqrt(2) x + 3 + (1 - erf(25))^2, written with no number of more than three digits, come apart
                    // past 274, and their difference was simplified, which took minutes.
                    // https://github.com/asc-community/AngouriMath/issues/2891
                    var written = System.Math.Max(WrittenSize(left), WrittenSize(right));
                    var start = System.Math.Min(MostEnclosureDigits, System.Math.Max(EnclosureDigits, EnclosureDigits / 2 + written));
                    if (onlyPastTheWorkingDigits && start <= EnclosureDigits)
                        return false;
                    var most = System.Math.Min(MostEnclosureDigits, start + 2 * written + EnclosureDigits / 2);
                    using var sharing = PreciseEvaluation.SharingPowers();
                    for (var digits = start; ; digits = System.Math.Min(2 * digits, most))
                    {
                        if (EnclosureOf(left, digits) is { } leftBox
                            && EnclosureOf(right, digits) is { } rightBox
                            && (Apart(leftBox.Re, rightBox.Re) || Apart(leftBox.Im, rightBox.Im)))
                            return true;
                        if (digits >= most)
                            return false;
                    }
                }

                private static int WrittenSize(Entity member)
                    => System.Math.Max(Functions.Algebra.AnalyticalSolving.StatementSolver.MostDigitsWritten(member),
                        Functions.Algebra.AnalyticalSolving.StatementSolver.OrdersSpanned(member));

                /// <summary>The most digits two members that evaluate alike are enclosed to, to tell them apart.</summary>
                private const int MostEnclosureDigits = 2000;

                /// <summary>
                /// The most nodes the difference of two members that evaluate alike may have to be simplified, to
                /// show it is 0: past that, simplifying it costs more than a duplicate member does.
                /// </summary>
                private const int MostComplexityToSimplify = 60;

                /// <summary>
                /// <paramref name="entity"/>, which has no variables, against the members of the
                /// set near it, where its key is not one of theirs: <see langword="true"/> where
                /// one of them is the same number, <see langword="false"/> where each is apart from
                /// it, and <see langword="null"/> where one is neither shown the same nor apart.
                /// The key of the member found is in <paramref name="key"/>.
                /// </summary>
                /// <remarks>
                /// A member keyed by itself, as its evaluation is a rational only rounding made, is compared
                /// by that evaluation too, and so is an <paramref name="entity"/> that is not a number and
                /// evaluates to a rational: two exact keys that differ are two numbers only where each is the
                /// number it is the key of. <c>2 + pi 10^(-60)</c> evaluates to 2, the member written
                /// <c>-(-2 - pi / 10^60)</c> was keyed by itself and passed over, and <c>2 + pi 10^(-60)</c> was
                /// not in the roots <c>{ -(-2 - pi / 10^60), 5 }</c> of <c>(x - 2 - pi 10^(-60)) (x - 5) = 0</c>,
                /// nor in <c>{ 2 + pi 10^(-60) }</c>. https://github.com/asc-community/AngouriMath/issues/2885
                /// </remarks>
                private static bool? MemberWithTheValueOf(Dictionary<Entity, Entity> members, Entity entity, Complex value, out Entity? key)
                {
                    key = null;
                    var undecided = false;
                    var entityRounded = entity is not Number && IsExact(value);
                    foreach (var pair in members)
                    {
                        var memberValue = ValueOf(pair);
                        var memberRounded = false;
                        if (memberValue is null && ReferenceEquals(pair.Key, pair.Value)
                            && pair.Value.Evaled is Complex evaluated && IsExact(evaluated))
                            (memberValue, memberRounded) = (evaluated, true);
                        if (memberValue is null || !AreNear(value, memberValue))
                            continue;
                        if (IsExact(value) && IsExact(memberValue) && !entityRounded && !memberRounded)
                            continue;
                        // Such a member is not the rational it evaluates to, as an enclosure shows it apart.
                        if (memberRounded && entity is Number && value == memberValue)
                            continue;
                        switch (SameNumber(entity, value, pair.Value, memberValue))
                        {
                            case true:
                                key = pair.Key;
                                return true;
                            case null:
                                undecided = true;
                                break;
                        }
                    }
                    return undecided ? null : false;
                }

                /// <summary>
                /// A finite set without variables against the members of the set that are finite
                /// sets, as written, by each holding the other's: <c>{ sqrt(8) }</c> is the
                /// member <c>{ 2 sqrt(2) }</c>. <see langword="true"/> where one is the same set,
                /// <see langword="false"/> where each is shown another, <see langword="null"/>
                /// where one is neither.
                /// </summary>
                private static bool? MemberWithTheMembersOf(Dictionary<Entity, Entity> members, FiniteSet set)
                {
                    var undecided = false;
                    foreach (var pair in members)
                    {
                        if (pair.Key is not FiniteSet || pair.Value is not FiniteSet member || member.Vars.Count != 0)
                            continue;
                        if (!set.TryIsSubsetOf(member, out var inside) || inside && !member.TryIsSubsetOf(set, out inside))
                            undecided = true;
                        else if (inside)
                            return true;
                    }
                    return undecided ? null : false;
                }

                /// <summary>
                /// <paramref name="members"/> with the members that are the same number written
                /// two ways made one, the simplest of the spellings at the place of the first.
                /// Members whose evaluations are near but not shown the same are both kept, as a
                /// set whose members are not known to differ is written.
                /// https://github.com/asc-community/AngouriMath/issues/2755
                /// </summary>
                /// <remarks>
                /// Two exact keys that differ are different numbers, so a set whose members all
                /// evaluate to rationals is returned as it is, and so is one whose members are
                /// apart in doubles: this runs on every set that is built.
                /// </remarks>
                private static Dictionary<Entity, Entity> WithRespelledMembersMerged(Dictionary<Entity, Entity> members)
                {
                    if (members.Count < 2)
                        return members;
                    var anyInexact = false;
                    foreach (var pair in members)
                        if (ValueOf(pair) is { IsFinite: true } candidate && !IsExact(candidate))
                        {
                            anyInexact = true;
                            break;
                        }
                    if (!anyInexact)
                        return members;
                    List<(int Index, Complex Value, double Re, double Im)>? numbers = null;
                    var anInexactKey = false;
                    var index = 0;
                    foreach (var pair in members)
                    {
                        if (ValueOf(pair) is { IsFinite: true } value && pair.Value.Vars.Count == 0)
                        {
                            (numbers ??= new()).Add((index, value, Roughly(value.RealPart.EDecimal), value is Real ? 0 : Roughly(value.ImaginaryPart.EDecimal)));
                            anInexactKey |= !IsExact(value);
                        }
                        index++;
                    }
                    if (numbers is null || numbers.Count < 2 || !anInexactKey)
                        return members;
                    // Doubles carry sixteen digits, and two values near in the working digits are
                    // within the doubles' own rounding of each other, which the window allows many
                    // times over; it is only a sieve for the comparison of the decimals.
                    var largest = 1.0;
                    foreach (var number in numbers)
                        largest = System.Math.Max(largest, System.Math.Max(System.Math.Abs(number.Re), System.Math.Abs(number.Im)));
                    var window = System.Math.Max(MathS.Settings.DowncastingToleranceAsDouble, 1e-12) * largest;
                    numbers.Sort(static (a, b) => a.Re.CompareTo(b.Re));
                    var entries = members.ToArray();
                    int[]? mergedInto = null;
                    for (var i = 0; i < numbers.Count; i++)
                        for (var j = i + 1; j < numbers.Count && !(numbers[j].Re - numbers[i].Re > window); j++)
                        {
                            if (System.Math.Abs(numbers[j].Im - numbers[i].Im) > window
                                || IsExact(numbers[i].Value) && IsExact(numbers[j].Value))
                                continue;
                            var (first, second) = numbers[i].Index < numbers[j].Index ? (numbers[i], numbers[j]) : (numbers[j], numbers[i]);
                            // Members keyed by themselves at one evaluation were compared as they were keyed.
                            if (entries[first.Index].Key is not Complex && entries[second.Index].Key is not Complex
                                && first.Value == second.Value)
                                continue;
                            if (mergedInto is not null && (mergedInto[first.Index] != first.Index || mergedInto[second.Index] != second.Index))
                                continue;
                            if (SameNumber(entries[first.Index].Value, first.Value, entries[second.Index].Value, second.Value) is not true)
                                continue;
                            if (mergedInto is null)
                            {
                                mergedInto = new int[entries.Length];
                                for (var k = 0; k < mergedInto.Length; k++)
                                    mergedInto[k] = k;
                            }
                            mergedInto[second.Index] = first.Index;
                            entries[first.Index] = new(entries[first.Index].Key, Simplificator.PickSimplest(entries[first.Index].Value, entries[second.Index].Value));
                        }
                    if (mergedInto is null)
                        return members;
                    var merged = new List<Entity>(members.Count);
                    for (var k = 0; k < entries.Length; k++)
                        if (mergedInto[k] == k)
                            merged.Add(entries[k].Value);
                    return Keyed(merged, noCheck: true);
                }

                /// <summary>
                /// The value a member is keyed by, or for a member keyed by itself because another shares its
                /// evaluation, that evaluation; <see langword="null"/> for a member whose key is no number.
                /// A member keyed by itself because its evaluation is a rational only rounding made is not
                /// valued by it. https://github.com/asc-community/AngouriMath/issues/2913
                /// </summary>
                private static Complex? ValueOf(KeyValuePair<Entity, Entity> pair)
                    => pair.Key is Complex value ? value
                       // By reference, as such a member is put, and before anything is read of a member that is not
                       // one: comparing each member with its key as trees, and reading its variables, cost SolveHard
                       // 3% more allocation.
                       : ReferenceEquals(pair.Key, pair.Value) && pair.Value.Evaled is Complex evaluated && !IsExact(evaluated)
                         ? evaluated : null;

                /// <summary>
                /// <paramref name="value"/> as a double to about fifteen digits, from the leading bits of
                /// its mantissa: the conversion that rounds correctly costs microseconds on a hundred digits,
                /// and a set is built far more often than it has two members near each other. Beyond the
                /// doubles' range it is an infinity or 0, which every member near it shares.
                /// </summary>
                private static double Roughly(EDecimal value)
                {
                    if (value.IsZero)
                        return 0;
                    var mantissa = value.Mantissa;
                    var bits = mantissa.Abs().GetUnsignedBitLengthAsInt64();
                    var shift = (int)System.Math.Max(0, bits - 62);
                    var leading = (double)mantissa.ShiftRight(shift).ToInt64Unchecked();
                    if (!value.Exponent.CanFitInInt32())
                        return value.Exponent.Sign > 0 ? leading * double.PositiveInfinity : 0;
                    // 2^shift written into the exponent bits, exact for every shift a double can hold;
                    // past that the value is beyond the doubles' range.
                    var twoToTheShift = shift <= 1023 ? System.BitConverter.Int64BitsToDouble((long)(shift + 1023) << 52) : double.PositiveInfinity;
                    return leading * twoToTheShift * System.Math.Pow(10, value.Exponent.ToInt32Unchecked());
                }

                /// <summary>A key that is a rational, or has rational parts: it is the number exactly.</summary>
                private static bool IsExact(Complex value) => value.RealPart is Rational && value.ImaginaryPart is Rational;
            }
        }
    }
}
