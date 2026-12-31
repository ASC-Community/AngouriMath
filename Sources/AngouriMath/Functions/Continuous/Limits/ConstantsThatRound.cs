//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Functions.Algebra.AnalyticalSolving;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra
{
    /// <summary>
    /// A limit reads the constants in it by their decimals, and one that rounds to 0, 1 or another whole number at the working
    /// digits is read as that number: <c>limit((1 + 10^(-101))^t, t, +oo)</c> was 1, and is +oo. Such a limit is taken with as
    /// many digits as tell its constants from the numbers they round to.
    /// https://github.com/asc-community/AngouriMath/issues/3229
    /// For v3, which removes the rounding, to take out: https://github.com/asc-community/AngouriMath/issues/1498
    /// </summary>
    internal static class ConstantsThatRound
    {
        /// <summary>The most digits a limit is taken with. With a constant that needs more it is left as written.</summary>
        internal const int MostDigits = 10_000;

        /// <summary>The most digits a constant that is not a fraction is evaluated with to tell it from the number it rounds to.</summary>
        private const int MostDigitsOfAConstant = 2000;

        /// <summary>
        /// The digits to take a limit of <paramref name="expr"/> with; <see langword="null"/> where the working ones serve, and a number
        /// above <see cref="MostDigits"/> where more are needed.
        /// </summary>
        internal static int? DigitsFor(Entity expr)
        {
            var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
            if (precision.Sign <= 0 || !precision.CanFitInInt32() || precision.ToInt32Unchecked() is var working && working >= MostDigits)
                return null;
            int? digits = null;
            foreach (var node in expr.Nodes)
                // t / e^(10^20), as t e^(-10^20) is simplified: the divisor is a number, and its decimal an infinity.
                if (node is Divf(_, var divisor) && divisor is not (Number or Variable) && !divisor.Vars.Any() && Entity.IsOnlyTooLarge(divisor))
                    return Unreadable;
                else if (OrdersFromTheNumberItRoundsTo(node, working) is { } orders)
                {
                    if (orders > (MostDigits - 50) / 2)
                        return int.MaxValue;
                    // What is left of a cancellation counts as 0 below 10 to the minus half the digits.
                    digits = System.Math.Max(digits ?? working, 2 * orders + 50);
                }
            return digits;
        }

        /// <summary>
        /// <paramref name="digits"/> digits, and exponents for numbers far smaller than <see cref="MostDigits"/> digits tell from 0.
        /// One instance for each number of digits, as the constants are kept by it.
        /// </summary>
        internal static EContext Context(int digits)
            => contexts.GetOrAdd(digits, static digits => new EContext(digits, ERounding.HalfUp, -1_000_000, 1_000_000, clampNormalExponents: false));

        [ConstantField] private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, EContext> contexts = new();

        /// <summary><c>k</c> where <paramref name="constant"/> rounds to a whole number and is about <c>10^(-k)</c> from it.</summary>
        private static int? OrdersFromTheNumberItRoundsTo(Entity constant, int working)
        {
            if (constant is Integer or Variable or Number and not Rational || constant is not Number && constant.Vars.Any())
                return null;
            // A fraction, or arithmetic that gives one, is exact, and only its decimal is 1.
            if (constant.Evaled is Rational { ERational: var value } and not Integer)
                return value.Abs().Subtract(ERational.One) is { IsZero: false } fromOne
                       && OrdersBelowOne(fromOne.ToEDecimal(EContext.ForPrecision(5))) is var near && near >= working / 2 ? near : null;
            // e^(-10^20) is positive, and below every number there is.
            if (constant is Powf(var @base, _) && constant.Evaled is Integer { IsZero: true } && @base.Evaled is Real { IsPositive: true })
                return Unreadable;
            if (constant.Evaled is not Integer whole || constant.InnerSimplified is Rational || !PolynomialSolver.ShownApartPastTheWorkingDigits(constant, whole))
                return null;
            for (var digits = 2 * working; digits <= MostDigitsOfAConstant; digits *= 2)
                if (Numerics.PreciseEvaluation.Of(constant - whole, digits) is { IsFinite: true } difference
                    && EDecimal.Max(difference.Re.Mignitude, difference.Im.Mignitude) is { IsZero: false } least)
                    return System.Math.Max(OrdersBelowOne(least), 1);
            return Unreadable;
        }

        private const int Unreadable = int.MaxValue;

        /// <summary><c>k</c> for a number of about <c>10^(-k)</c>, or <see cref="Unreadable"/>.</summary>
        private static int OrdersBelowOne(EDecimal value)
            => -(value.Exponent + value.Precision()) is var orders && orders.CompareTo(Unreadable) < 0 ? orders.ToInt32Checked() : Unreadable;

        /// <summary>
        /// <paramref name="expr"/> with its numbers made again at the digits now set: a fraction keeps the decimal it was made with.
        /// </summary>
        internal static Entity AtTheDigitsSet(Entity expr)
            => expr.Replace(static node => node switch
            {
                Integer => node,
                Rational { ERational: var value } => Rational.Create(value),
                Real { IsFinite: true, EDecimal: var value } => Real.Create(value.RoundToPrecision(MathS.Settings.DecimalPrecisionContext.Value)),
                _ => node
            });
    }
}
