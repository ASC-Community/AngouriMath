//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using NumericsComplex = System.Numerics.Complex;

namespace AngouriMath.Functions
{
    /// <summary>
    /// An expression in the caller's names evaluated in <c>double</c> at one value of them, with an estimate of the error: what
    /// answers cheaply, for nearly every coefficient and root, a question whose answer in full takes intervals or a domain
    /// condition. Each answer is one sided: false where nothing is shown.
    /// </summary>
    internal static class SampleInDouble
    {
        /// <summary>
        /// Whether <paramref name="value"/> in <c>double</c>, at one value of its names, is further from 0 than a thousand times
        /// the error rounding is estimated to have put in it. A coefficient in a solve of an equation in an equation can have
        /// thousands of nodes, and enclosing each at forty digits doubled the time of such a solve.
        /// </summary>
        internal static bool IsApartFromZero(Entity value)
        {
            var (at, error) = At(value, null, default);
            var size = NumericsComplex.Abs(at);
            // NaN is what is not read, and is not apart from 0.
            return size > 1000 * error && size < double.PositiveInfinity;
        }

        /// <summary>
        /// Whether <paramref name="value"/> in <c>double</c>, at one value of its names, is no further from 0 than a thousand times
        /// the error rounding is estimated to have put in it: what a root put back into its equation leaves.
        /// </summary>
        internal static bool IsWithinRoundingOfZero(Entity value)
        {
            var (at, error) = At(value, null, default);
            return NumericsComplex.Abs(at) <= 1000 * error && error < double.PositiveInfinity;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> in <c>double</c> has two values at two values of its names, each of which is another in
        /// the second; null where it is not read. The names are not gathered, which would allocate a set for each node.
        /// </summary>
        internal static bool? ChangesWithTheNames(Entity expr)
        {
            var (first, error) = At(expr, null, default);
            var (second, other) = At(expr, null, (new(0.71875, 0.328125), 0));
            var apart = NumericsComplex.Abs(second - first);
            return apart < double.PositiveInfinity ? apart > 1000 * (error + other) : null;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is shown to have a value at <paramref name="root"/> for <paramref name="x"/>, at one
        /// value of its other names.
        /// </summary>
        internal static bool HasAValue(Entity expr, Variable x, Entity root)
        {
            var (at, _) = At(expr, x, At(root, null, default));
            return NumericsComplex.Abs(at) < double.PositiveInfinity;
        }

        /// <summary>
        /// <paramref name="expr"/> in <c>double</c> with <paramref name="valueOfX"/> for <paramref name="x"/> and a value for each
        /// other name, and an estimate of its error; NaN for a node this does not read, and for a power or a logarithm of a
        /// number whose side of the branch cut the error leaves open. With no <paramref name="x"/>, each name <c>v</c> is
        /// <c>v + s v^2</c> with <paramref name="valueOfX"/> for <c>s</c>, which keeps no difference or ratio of two names.
        /// </summary>
        private static (NumericsComplex Value, double Error) At(Entity expr, Variable? x, (NumericsComplex Value, double Error) valueOfX)
        {
            const double epsilon = 1e-15;
            var unread = (new NumericsComplex(double.NaN, double.NaN), double.NaN);
            switch (expr)
            {
                case Real real:
                    return Rounded(InDouble(real), 0);
                case Complex { RealPart: var real, ImaginaryPart: var imaginary }:
                    return Rounded(new(InDouble(real), InDouble(imaginary)), 0);
                case Variable name when name == x:
                    return valueOfX;
                case Variable name:
                    if (name == MathS.pi || name == MathS.e)
                        return Rounded(name == MathS.pi ? System.Math.PI : System.Math.E, 0);
                    var pin = PinOf(name.Name);
                    return Rounded(x is null ? pin + valueOfX.Value * pin * pin : pin, 0);
                case Sumf(var left, var right):
                {
                    var ((a, ea), (b, eb)) = (At(left, x, valueOfX), At(right, x, valueOfX));
                    return Rounded(a + b, ea + eb);
                }
                case Minusf(var left, var right):
                {
                    var ((a, ea), (b, eb)) = (At(left, x, valueOfX), At(right, x, valueOfX));
                    return Rounded(a - b, ea + eb);
                }
                case Mulf(var left, var right):
                {
                    var ((a, ea), (b, eb)) = (At(left, x, valueOfX), At(right, x, valueOfX));
                    return Rounded(a * b, NumericsComplex.Abs(a) * eb + NumericsComplex.Abs(b) * ea);
                }
                case Divf(var left, var right):
                {
                    var ((a, ea), (b, eb)) = (At(left, x, valueOfX), At(right, x, valueOfX));
                    var quotient = a / b;
                    return NumericsComplex.Abs(b) > 2 * eb ? Rounded(quotient, 2 * (ea + NumericsComplex.Abs(quotient) * eb) / NumericsComplex.Abs(b)) : unread;
                }
                case Powf(var @base, var exponent):
                {
                    var ((a, ea), (p, ep)) = (At(@base, x, valueOfX), At(exponent, x, valueOfX));
                    var (size, most) = (NumericsComplex.Abs(a), NumericsComplex.Abs(a) + ea);
                    var power = NumericsComplex.Pow(a, p);
                    if (exponent is Integer { IsPositive: true })
                        return Rounded(power, p.Real * System.Math.Pow(most, p.Real - 1) * ea);
                    // A base that can be 0: its power is no more than that of the most it can be.
                    if (!(size > 2 * ea))
                        return exponent is Rational { IsPositive: true } ? (NumericsComplex.Zero, 2 * System.Math.Pow(most, p.Real)) : unread;
                    if (exponent is not Integer && !IsOffTheCut(a, ea))
                        return unread;
                    return Rounded(power, NumericsComplex.Abs(power) * 2 * (NumericsComplex.Abs(p) * (ea / size + epsilon)
                        + NumericsComplex.Abs(NumericsComplex.Log(a)) * ep));
                }
                case Logf(var @base, var antilogarithm):
                {
                    var ((a, ea), (b, eb)) = (At(antilogarithm, x, valueOfX), At(@base, x, valueOfX));
                    if (!(IsOffTheCut(a, ea) && IsOffTheCut(b, eb)))
                        return unread;
                    var (above, below) = (NumericsComplex.Log(a), NumericsComplex.Log(b));
                    var logarithm = above / below;
                    return Rounded(logarithm, 2 * (ea / NumericsComplex.Abs(a) + epsilon
                        + NumericsComplex.Abs(logarithm) * (eb / NumericsComplex.Abs(b) + epsilon)) / NumericsComplex.Abs(below));
                }
                case Sinf(var argument):
                {
                    var (a, ea) = At(argument, x, valueOfX);
                    return Rounded(NumericsComplex.Sin(a), 2 * System.Math.Cosh(a.Imaginary) * ea);
                }
                case Cosf(var argument):
                {
                    var (a, ea) = At(argument, x, valueOfX);
                    return Rounded(NumericsComplex.Cos(a), 2 * System.Math.Cosh(a.Imaginary) * ea);
                }
                case Arcsinf(var argument):
                {
                    var (a, ea) = At(argument, x, valueOfX);
                    // The derivative is 1 / sqrt(1 - a^2), and the cuts are on the real line outside [-1, 1].
                    var toTheEnds = NumericsComplex.Abs(1 - a * a);
                    return toTheEnds > 4 * ea * (1 + NumericsComplex.Abs(a)) && (System.Math.Abs(a.Real) < 1 || System.Math.Abs(a.Imaginary) > 2 * ea)
                        ? Rounded(NumericsComplex.Asin(a), 2 * ea / System.Math.Sqrt(toTheEnds)) : unread;
                }
                default:
                    return unread;
            }

            // A small rational without a decimal on the way, which is most of what this would allocate.
            static double InDouble(Real number)
                => number is Rational { ERational: { Numerator: var numerator, Denominator: var denominator } }
                   && numerator.CanFitInInt32() && denominator.CanFitInInt32()
                   ? (double)numerator.ToInt32Unchecked() / denominator.ToInt32Unchecked()
                   : number.EDecimal.ToDouble();

            static (NumericsComplex, double) Rounded(NumericsComplex value, double error) => (value, error + epsilon * NumericsComplex.Abs(value));

            static bool IsOffTheCut(NumericsComplex value, double error)
                => NumericsComplex.Abs(value) > 2 * error && (value.Real > 0 || System.Math.Abs(value.Imaginary) > 2 * error);

            // Two names given one value make a difference of them 0, which is then decided as any other. Off the real line, so that
            // few of the numbers met are on a branch cut.
            static NumericsComplex PinOf(string name)
            {
                var hash = 17u;
                foreach (var letter in name)
                    hash = unchecked(hash * 16777619u ^ letter);
                return new(0.6 + hash % 9973 / 2718.0, 0.05 + hash / 9973 % 97 / 500.0);
            }
        }
    }
}
