//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Exceptions;
using PeterO.Numbers;

namespace AngouriMath.Functions.Algebra
{
    using static Entity;
    using static Entity.Number;
    internal static partial class LimitFunctional
    {
        /// <summary>For which values of its symbols a constant of a limit is 0.</summary>
        private enum Vanishes
        {
            /// <summary>For none that was tried. A single value, as 1 for <c>a - 1</c>, is not looked for.</summary>
            Never,
            /// <summary>For some and not for others, or for all that were tried without a proof.</summary>
            Sometimes,
            /// <summary>For every value it has one for: <c>a - a</c>, <c>ln(a / a)</c>, <c>0 provided not a = 0</c>.</summary>
            Always
        }

        /// <summary>
        /// The values the symbols of a constant are read at to see whether it vanishes: of either sign, small and not, and
        /// off the real line. <c>sqrt(a^2) - a</c> is 0 for a positive a, <c>sqrt(a^2) - abs(a)</c> for a real one, and
        /// <c>a^2 - a * a</c> for each.
        /// </summary>
        [ConstantField] private static readonly Complex[] ParameterValues =
        {
            Rational.Create(3719, 10000), Rational.Create(-13171, 10000), Rational.Create(47119, 10000), Rational.Create(-6143, 10000),
            Complex.Create(Rational.Create(7213, 10000), Rational.Create(13127, 10000)),
            Complex.Create(Rational.Create(-19139, 10000), Rational.Create(-8171, 10000)),
        };

        /// <summary>Below this in modulus a value read at a hundred digits is a rounding of 0.</summary>
        [ConstantField] private static readonly EDecimal RoundingOfZero = EDecimal.FromString("1E-60");

        /// <summary>
        /// For which values of its symbols <paramref name="constant"/>, a limit or a part of one, is 0. The condition it
        /// may carry is on the symbols and not on the approach, and is not asked.
        /// </summary>
        /// <remarks>
        /// The limits of a difference and of a logarithm at a symbolic point come back as they were assembled, and the
        /// evaluation, which cancels no symbols, reads <c>ln(a / a)</c> as a number that is not 0. Only a constant with a
        /// symbol written in it more than once can cancel, so nothing else is read. It is evaluated first, and simplified
        /// only where it is 0 at every value, so that <see cref="Vanishes.Always"/> is proved and not sampled.
        /// https://github.com/asc-community/AngouriMath/issues/3066
        /// </remarks>
        private static Vanishes WhereItVanishes(Entity constant)
        {
            while (constant is Providedf(var under, _))
                constant = under;
            if (constant is Number number)
                return number is Complex { IsZero: true } ? Vanishes.Always : Vanishes.Never;
            // A limit, a derivative or an integral left as it is binds a symbol of its own. It is not evaluated here: that
            // asks it again, and a limit asked twice at each level of a search is asked 2^n times at the n-th.
            if (constant is Variable || constant.Nodes.Any(static node => node is CalculusOperator))
                return Vanishes.Never;
            var value = constant.Evaled;
            if (value is Complex { IsZero: true } or Providedf(Complex { IsZero: true }, _))
                return Vanishes.Always;
            if (value is Number)
                return Vanishes.Never;
            var symbols = constant.Vars.ToList();
            if (!symbols.Any(symbol => constant.Nodes.Count(node => node == symbol) > 1))
                return Vanishes.Never;
            var (zeros, others) = (0, 0);
            var readings = symbols.Count > 1 ? 2 * ParameterValues.Length : ParameterValues.Length;
            for (var reading = 0; reading < readings; reading++)
            {
                var at = constant;
                // Each symbol at a value of its own, so that a - b is not 0 for want of one: all of one kind at first, as
                // both positive, and then of different kinds.
                for (var i = 0; i < symbols.Count; i++)
                    at = at.Substitute(symbols[i], ParameterValues[(reading < ParameterValues.Length ? reading : reading + i) % ParameterValues.Length]
                                                   * Rational.Create(17 + i, 17));
                Entity read;
                try { read = at.Evaled; }
                catch (InvalidNumberException) { continue; }
                if (read is not Complex { IsFinite: true, IsNaN: false } there)
                    continue;
                if (there.RealPart.EDecimal.Abs().CompareTo(RoundingOfZero) < 0 && there.ImaginaryPart.EDecimal.Abs().CompareTo(RoundingOfZero) < 0)
                    zeros++;
                else
                    others++;
            }
            if (zeros == 0)
                return Vanishes.Never;
            return others == 0 && constant.Simplify() is Integer { IsZero: true } or Providedf(Integer { IsZero: true }, _)
                ? Vanishes.Always : Vanishes.Sometimes;
        }

        /// <summary>
        /// Whether a coefficient read on an approach is 0 for some values of the other symbols and not known to be for
        /// all. One with the variable of the approach in it is not a constant, and is not read.
        /// </summary>
        internal static bool MayVanishForSomeParameters(Entity coefficient)
            => coefficient is not Number && !(currentApproach is { X: var x } && coefficient.ContainsNode(x))
               && WhereItVanishes(coefficient) is Vanishes.Sometimes;

        /// <summary>
        /// <paramref name="limit"/>, assembled out of the limits of parts, with a 0 written another way in it as 0 where
        /// that leaves it without a value, so that it is read as the indeterminate form it is; <see langword="null"/>
        /// where it is one for some values of the symbols and not for others; and otherwise as it came.
        /// </summary>
        /// <remarks>
        /// <c>0 / (0 provided not cos(a) = 0)</c>, from (x - a) / (tan(x) - tan(a)) at a, evaluates to 0 under the condition
        /// that 0 is not 0, and was the answer where the limit is cos(a)^2; and <c>+oo * (sqrt(a^2) - abs(a))</c>, from
        /// (sqrt(a^2 + x) - abs(a)) / x at 0, is 0 * oo for every real a, where the limit is 1 / (2 abs(a)), and an infinity
        /// for others. The evaluation of the first form is what stopped the search, and the second answered for the values
        /// at which the factor is not 0.
        /// https://github.com/asc-community/AngouriMath/issues/3066
        /// https://github.com/asc-community/AngouriMath/issues/3068
        /// </remarks>
        internal static Entity? AsTheFormItIs(Entity limit, Variable x)
        {
            if (limit is Number or Variable || limit.ContainsNode(x) || !limit.Vars.Any() || limit.Nodes.Any(static node => node is CalculusOperator))
                return limit;
            var undecided = false;
            var form = limit.Replace(node =>
            {
                switch (node)
                {
                    case Divf(var dividend, var divisor):
                        return Zero(divisor) ? new Divf(Zero(dividend) ? Integer.Zero : dividend, Integer.Zero) : node;
                    case Mulf(var left, var right) when IsInfiniteInModulus(left):
                        return Zero(right) ? new Mulf(left, Integer.Zero) : node;
                    case Mulf(var left, var right) when IsInfiniteInModulus(right):
                        return Zero(left) ? new Mulf(Integer.Zero, right) : node;
                    case Powf(var @base, var exponent) when exponent.Evaled is Real { IsNaN: false } power && (power.IsNegative || power.IsZero):
                        return Zero(@base) ? new Powf(Integer.Zero, exponent) : node;
                    default:
                        return node;
                }
            });
            if (undecided)
                return null;
            return ReferenceEquals(form, limit) || form.Evaled != MathS.NaN ? limit : form;

            bool Zero(Entity part)
            {
                var vanishes = WhereItVanishes(part);
                undecided |= vanishes is Vanishes.Sometimes;
                return vanishes is Vanishes.Always;
            }
        }

        /// <summary>Whether a limit's value is an infinity times or beside what the symbols leave finite, as <c>+oo * a</c> is.</summary>
        private static bool IsInfiniteInModulus(Entity value)
            => value switch
            {
                Number { IsFinite: false, IsNaN: false } => true,
                Mulf(var left, var right) => IsInfiniteInModulus(left) || IsInfiniteInModulus(right),
                Sumf(var left, var right) => IsInfiniteInModulus(left) || IsInfiniteInModulus(right),
                Minusf(var left, var right) => IsInfiniteInModulus(left) || IsInfiniteInModulus(right),
                Divf(var dividend, _) => IsInfiniteInModulus(dividend),
                Powf(var @base, var exponent) => IsInfiniteInModulus(@base) && exponent.Evaled is Real { IsPositive: true },
                Providedf(var under, _) => IsInfiniteInModulus(under),
                _ => false
            };

        /// <summary>
        /// Whether two one-sided limits are equal, written alike or by their values, or <see langword="null"/> where that is
        /// not known: one of them holds a limit left as it is, or at none of the values of their symbols both have a value,
        /// as at none <c>sqrt((-oo) a)</c> and <c>sqrt((+oo) a)</c> do, the sides of sqrt(a/x - 1) at 0.
        /// https://github.com/asc-community/AngouriMath/issues/3210
        /// </summary>
        private static bool? SidesAgree(Entity fromLeft, Entity fromRight)
        {
            if (fromLeft == fromRight)
                return true;
            // https://github.com/asc-community/AngouriMath/issues/3211
            if (HoldsAnUndecidedLimit(fromLeft) || HoldsAnUndecidedLimit(fromRight))
                return null;
            return ExpressionNumerical.AreEqual(fromLeft, fromRight, MathS.UnsafeAndInternal.CheckPoints, mustBeRead: false, out var compared)
                ? compared ? true : null : false;
        }

        /// <summary>
        /// Whether two one-sided limits are equal for some values of their symbols, so that a two-sided limit that is not
        /// there for others is not there for no value at all: <c>1/2 * 1/(a * (2 a)^(-1/2))</c> and
        /// <c>-1/2 i * 1/(a * (-2 a)^(-1/2))</c>, the sides of sqrt(x - a) / sqrt(x^2 - a^2) at a, are both 1/sqrt(2 a) for
        /// a positive a and opposite for a negative one.
        /// https://github.com/asc-community/AngouriMath/issues/3067
        /// </summary>
        private static bool AgreeForSomeParameters(Entity fromLeft, Entity fromRight)
            => (fromLeft.Vars.Any() || fromRight.Vars.Any())
               && WhereItVanishes(fromLeft - fromRight) is not Vanishes.Never;

        /// <summary>
        /// Whether the values of <paramref name="expr"/> 10^-6 and 10^-9 away from <paramref name="dest"/> tend to different
        /// limits on its two sides, at each real value the other symbols are read at: to two numbers, to infinities in two
        /// directions, or to a number and an infinity.
        /// </summary>
        /// <remarks>
        /// A witness, asked only where neither side's own limit is found: abs(a x) / x at 0 is abs(a) and -abs(a) there, and
        /// has no limit. Sides that differ at some of the values and not at others, or whose values do not settle, are not
        /// known to. https://github.com/asc-community/AngouriMath/issues/3093
        /// Of an expression without other symbols it says so only with <paramref name="orWithoutSymbols"/>.
        /// </remarks>
        private static bool SidesDifferByValue(Entity expr, Variable x, Entity dest, bool orWithoutSymbols = false)
        {
            var symbols = expr.Vars.Concat(dest.Vars).Where(symbol => symbol != x).Distinct().ToList();
            if (symbols.Count is 0 && !orWithoutSymbols)
                return false;
            var values = ParameterValues.OfType<Real>().ToList();
            var read = false;
            for (var pass = 0; pass < (symbols.Count > 1 ? 2 : 1) * (symbols.Count > 0 ? values.Count : 1); pass++)
            {
                var (reading, at) = (expr, dest);
                for (var i = 0; i < symbols.Count; i++)
                {
                    // All of one sign at first, and then of both.
                    var value = values[(pass < values.Count ? pass : pass + i) % values.Count] * Rational.Create(17 + i, 17);
                    (reading, at) = (reading.Substitute(symbols[i], value), at.Substitute(symbols[i], value));
                }
                if (at.Evaled is not Complex { IsFinite: true } point
                    || Tendency(-1) is not var (fromLeft, isInfiniteOnTheLeft) || Tendency(1) is not var (fromRight, isInfiniteOnTheRight))
                    continue;
                if (isInfiniteOnTheLeft == isInfiniteOnTheRight && !AreApart(fromLeft, fromRight))
                    return false;
                read = true;

                // The number the values settle at, or the direction they grow in.
                (Complex Value, bool IsInfinite)? Tendency(int sign)
                {
                    if (ValueAt(Rational.Create(sign, 1_000_000)) is not { } far || ValueAt(Rational.Create(sign, 1_000_000_000)) is not { } near)
                        return null;
                    if (!AreApart(far, near))
                        return (near, false);
                    if (near.Abs() <= 10 * far.Abs() || far.IsZero)
                        return null;
                    var (before, after) = ((Complex)(far / far.Abs()).Evaled, (Complex)(near / near.Abs()).Evaled);
                    return AreApart(before, after) ? null : (after, true);
                }

                Complex? ValueAt(Rational offset)
                    => reading.Substitute(x, point + offset).Evaled is Complex { IsFinite: true, IsNaN: false } value ? value : null;
            }
            return read;

            // By more than a thousandth of the larger, or of 1.
            static bool AreApart(Complex one, Complex other)
                => 1000 * (one - other).Abs() > one.Abs() + other.Abs() + 1;
        }
    }
}
