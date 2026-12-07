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
                /// Values that differ by more than <see cref="MathS.Settings.DowncastingTolerance"/>,
                /// relative to the larger of them and 1, are different numbers, as a miss on the key
                /// has always said. Nearer than that the evaluations cannot tell, and the two are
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
                    var digits = EnclosureDigits;
                    if (PreciseEvaluation.Of(left, digits) is { } leftBox
                        && PreciseEvaluation.Of(right, digits) is { } rightBox
                        && (Apart(leftBox.Re, rightBox.Re) || Apart(leftBox.Im, rightBox.Im)))
                        return false;
                    var difference = (left - right).Simplify();
                    if (difference is Integer { IsZero: true })
                        return true;
                    if (difference is Complex { RealPart: Rational, ImaginaryPart: Rational })
                        return false;
                    return null;
                }

                /// <summary>
                /// Whether two finite evaluations are within <see cref="MathS.Settings.DowncastingTolerance"/>
                /// of each other in both parts, relative to the larger of their parts and 1. Values
                /// that are not finite are near nothing: two equal infinities share a key.
                /// </summary>
                private static bool AreNear(Complex left, Complex right)
                {
                    if (!left.IsFinite || !right.IsFinite)
                        return false;
                    var context = Thirty;
                    var gap = EDecimal.Max(
                        left.RealPart.EDecimal.Subtract(right.RealPart.EDecimal, context).Abs(),
                        left.ImaginaryPart.EDecimal.Subtract(right.ImaginaryPart.EDecimal, context).Abs());
                    return gap.CompareTo(MathS.Settings.DowncastingTolerance.Multiply(Scale(left, right), context)) <= 0;
                }

                [AngouriMath.Core.ConstantField]
                private static readonly EContext Thirty = EContext.ForPrecision(30);

                private static EDecimal Scale(Complex left, Complex right)
                    => EDecimal.Max(EDecimal.One, EDecimal.Max(
                        EDecimal.Max(left.RealPart.EDecimal.Abs(), left.ImaginaryPart.EDecimal.Abs()),
                        EDecimal.Max(right.RealPart.EDecimal.Abs(), right.ImaginaryPart.EDecimal.Abs())));

                private static bool Apart(PreciseInterval left, PreciseInterval right)
                    => left.High.CompareTo(right.Low) < 0 || right.High.CompareTo(left.Low) < 0;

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
                /// <paramref name="entity"/>, which has no variables, against the members of the
                /// set near it, where its key is not one of theirs: <see langword="true"/> where
                /// one of them is the same number, <see langword="false"/> where each is apart from
                /// it, and <see langword="null"/> where one is neither shown the same nor apart.
                /// The key of the member found is in <paramref name="key"/>.
                /// </summary>
                private static bool? MemberWithTheValueOf(Dictionary<Entity, Entity> members, Entity entity, Complex value, out Entity? key)
                {
                    key = null;
                    var undecided = false;
                    foreach (var pair in members)
                    {
                        if (pair.Key is not Complex memberValue || IsExact(value) && IsExact(memberValue) || !AreNear(value, memberValue))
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
                    foreach (var key in members.Keys)
                        if (key is Complex { IsFinite: true } candidate && !IsExact(candidate))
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
                        if (pair.Key is Complex { IsFinite: true } value && pair.Value.Vars.Count == 0)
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
                    var merged = new Dictionary<Entity, Entity>(members.Count);
                    for (var k = 0; k < entries.Length; k++)
                        if (mergedInto[k] == k)
                            merged[entries[k].Value.Evaled] = entries[k].Value;
                    return merged;
                }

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
