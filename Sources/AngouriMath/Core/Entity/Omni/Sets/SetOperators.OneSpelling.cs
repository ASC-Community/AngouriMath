//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Core.Sets
{
    internal static partial class SetOperators
    {
        /// <summary>
        /// The two operands with each number that the ends of their intervals and the members of their listed
        /// sets write in more than one way written in one of them, for the two to be evaluated.
        /// </summary>
        /// <remarks>
        /// An operation is evaluated by evaluating its operands first, and two spellings of one number come out
        /// as decimals that differ in the last digit, which are then compared as they are: <c>sqrt(8)</c> is
        /// below <c>2 sqrt(2)</c> by 10^(-99), so <c>{ sqrt(8) } /\ (0; 2 sqrt(2))</c> evaluated to
        /// <c>{ 2.828... }</c>, where it is empty. Given one spelling, they evaluate to one decimal. Two are
        /// taken for one number only where <see cref="Order(Entity, Real, Entity, Real)"/> is 0, their
        /// difference being shown to be zero as written, so no two numbers are made one, however near they
        /// are: a tolerance on the decimals would make one of <c>pi</c> and <c>pi + 10^(-99)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3083
        /// </remarks>
        internal static (Entity Left, Entity Right) WithOneSpelling(Entity left, Entity right)
        {
            List<(Entity Written, Complex Value)>? constants = null;
            Collect(left, ref constants);
            Collect(right, ref constants);
            if (constants is null || constants.Count < 2)
                return (left, right);
            constants.Sort(static (one, other) => one.Value.RealPart.EDecimal.CompareTo(other.Value.RealPart.EDecimal));
            Dictionary<Entity, Entity>? spelling = null;
            for (var i = 0; i < constants.Count; i++)
            {
                var (written, value) = constants[i];
                if (spelling is not null && spelling.ContainsKey(written))
                    continue;
                for (var j = i + 1; j < constants.Count && AreNear(value.RealPart, constants[j].Value.RealPart); j++)
                {
                    var (other, otherValue) = constants[j];
                    if (value != otherValue && written != other && AreNear(value.ImaginaryPart, otherValue.ImaginaryPart)
                        && (spelling is null || !spelling.ContainsKey(other))
                        && (value is Real one && otherValue is Real another
                            ? Order(written, one, other, another) == 0
                            : (written - other).Simplify() is Complex { IsZero: true }))
                        (spelling ??= new())[other] = written;
                }
            }
            return spelling is null ? (left, right) : (Respelled(left, spelling), Respelled(right, spelling));

            static bool AreNear(Real one, Real other)
            {
                var (x, y) = (one.EDecimal, other.EDecimal);
                return x.Subtract(y).Abs().CompareTo(EDecimal.Max(EDecimal.One, EDecimal.Max(x.Abs(), y.Abs())).Multiply(ApartShare)) <= 0;
            }
        }

        /// <summary>The ends and members in <paramref name="operand"/>, itself one where it is no set, that are constants and not numbers.</summary>
        private static void Collect(Entity operand, ref List<(Entity Written, Complex Value)>? constants)
        {
            switch (operand)
            {
                case Number or Variable or SpecialSet or ConditionalSet:
                    break;
                case Interval(var left, _, var right, _):
                    Collect(left, ref constants);
                    Collect(right, ref constants);
                    break;
                case FiniteSet listed:
                    foreach (var member in listed)
                        Collect(member, ref constants);
                    break;
                case Unionf or Intersectionf or SetMinusf:
                    foreach (var part in operand.DirectChildren)
                        Collect(part, ref constants);
                    break;
                case Set:
                    break;
                default:
                    if (operand.Vars.Count == 0 && operand.Evaled is Complex { IsFinite: true } value)
                        (constants ??= new()).Add((operand, value));
                    break;
            }
        }

        private static Entity Respelled(Entity operand, Dictionary<Entity, Entity> spelling)
            => operand switch
            {
                Interval interval => interval.New(Respelled(interval.Left, spelling), Respelled(interval.Right, spelling)),
                FiniteSet listed => listed.Apply(member => Respelled(member, spelling)),
                Unionf(var left, var right) => MathS.Union(Respelled(left, spelling), Respelled(right, spelling)),
                Intersectionf(var left, var right) => MathS.Intersection(Respelled(left, spelling), Respelled(right, spelling)),
                SetMinusf(var left, var right) => MathS.SetSubtraction(Respelled(left, spelling), Respelled(right, spelling)),
                _ => spelling.TryGetValue(operand, out var one) ? one : operand,
            };
    }
}
