//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using PeterO.Numbers;
using System;
using System.Linq.Expressions;
using System.Numerics;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Core.Compilation.IntoLinq
{
    /// <summary>
    /// A result computed in double precision and asked for as a whole number. Its decimals are cut off, and a double off a
    /// whole number by its rounding alone was cut to the wrong one: <c>x^(2/3)</c> over <c>int</c> was 3 at 8, from
    /// 3.9999999999999996. A double that close does not say which side of the whole number the value is on, or whether it is
    /// that number, so the value is evaluated there, and its decimals are cut off.
    /// https://github.com/asc-community/AngouriMath/issues/3167
    /// </summary>
    internal sealed class WholeResults
    {
        private readonly Entity expr;
        private readonly Variable[] variables;

        private WholeResults(Entity expr, Variable[] variables) => (this.expr, this.variables) = (expr, variables);

        /// <summary>
        /// <paramref name="value"/>, what <paramref name="expr"/> is computed to, and where it lies beside a whole number, a
        /// number that has the decimals of the evaluated value cut off. <see langword="null"/> where it is no double or
        /// float, or an argument is not a number.
        /// </summary>
        internal static Expression? Read(Expression value, Entity expr, IReadOnlyList<(Type type, Variable variable)> typesAndNames, ParameterExpression[] arguments)
        {
            if (value.Type != typeof(double) && value.Type != typeof(float)
                || !typesAndNames.All(argument => IsNumber(argument.type)))
                return null;
            var reader = new WholeResults(expr, typesAndNames.Select(argument => argument.variable).ToArray());
            var computed = Expression.Variable(value.Type);
            var widened = Expression.Convert(computed, typeof(double));
            Func<double, double, bool> isBeside = IsBesideAWhole;
            Func<double, object[], double> evaluated = reader.Evaluated;
            // The arguments as an array, by calls, since NewArrayInit is not for ahead-of-time compilation.
            Func<object[], int, object, object[]> with = With;
            Expression passed = Expression.Call(((Func<int, object[]>)NoneOf).Method, Expression.Constant(arguments.Length));
            for (var i = 0; i < arguments.Length; i++)
                passed = Expression.Call(with.Method, passed, Expression.Constant(i), Expression.Convert(arguments[i], typeof(object)));
            return Expression.Block(new[] { computed },
                Expression.Assign(computed, value),
                Expression.Condition(
                    Expression.Call(isBeside.Method, widened, Expression.Constant(value.Type == typeof(double) ? DoubleRounding : SingleRounding)),
                    Expression.Call(Expression.Constant(reader), evaluated.Method, widened, passed),
                    widened));

            static bool IsNumber(Type type)
                => type == typeof(int) || type == typeof(long) || type == typeof(BigInteger) || type == typeof(double) || type == typeof(float);
        }

        private static object[] NoneOf(int count) => new object[count];

        private static object[] With(object[] arguments, int index, object argument)
        {
            arguments[index] = argument;
            return arguments;
        }

        // The relative error a power has at most where its value fits a long: the exponent, rounded to half a unit in the
        // last place, is multiplied by the logarithm of the base, which makes 2^(-53) times the logarithm of the value,
        // below 45, and the power is rounded once more. The same for a float, whose last place is 2^(-24).
        private const double DoubleRounding = 1.0 / (1L << 46);
        private const double SingleRounding = 1.0 / (1L << 17);

        /// <summary>
        /// Whether <paramref name="value"/> is not whole and near a whole number other than 0. A sum that cancels has a larger
        /// error than its value says, so that one is taken as near within 10^(-9) at least. Too wide a reach costs an
        /// evaluation and no answer.
        /// </summary>
        private static bool IsBesideAWhole(double value, double rounding)
        {
            var whole = Math.Round(value);
            var off = Math.Abs(value - whole);
            return off > 0 && whole != 0 && off <= Math.Min(0.25, Math.Max(1e-9, rounding * Math.Abs(whole)));
        }

        /// <summary>The evaluated value without its decimals, and <paramref name="computed"/> where there is none beside it.</summary>
        private double Evaluated(double computed, object[] arguments)
        {
            var substituted = expr;
            for (var i = 0; i < variables.Length; i++)
                substituted = substituted.Substitute(variables[i], arguments[i] switch
                {
                    int n => n,
                    long n => n,
                    BigInteger n => n,
                    float n => n,
                    double n => n,
                    _ => throw new Exceptions.AngouriBugException("Not a number")
                });
            if (substituted.Evaled is not Real { IsFinite: true, EDecimal: var value }
                || value.Subtract(EDecimal.FromDouble(computed)).Abs().CompareTo(EDecimal.One) > 0)
                return computed;
            // The value is rounded too, to the digits evaluation keeps, and is whole where it is to half of them.
            var whole = value.RoundToIntegerNoRoundedFlag(EContext.Unlimited.WithRounding(ERounding.HalfEven));
            var reach = whole.Abs().Add(EDecimal.One).ScaleByPowerOfTen(-MathS.Settings.DecimalPrecisionContext.Value.Precision / 2);
            return (value.Subtract(whole).Abs().CompareTo(reach) <= 0 ? whole : EDecimal.FromEInteger(value.ToEInteger())).ToDouble();
        }
    }
}
