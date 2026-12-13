//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Generic;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using NumericsComplex = System.Numerics.Complex;

namespace AngouriMath.Core.Compilation
{
    /// <summary>A hyperbolic function, or an inverse one, the compilers recognise by its spelling.</summary>
    internal enum HyperbolicFunction
    {
        Sinh, Cosh, Tanh, Coth, Sech, Csch,
        Arsinh, Arcosh, Artanh, Arcoth, Arsech, Arcsch,
    }

    /// <summary>
    /// The hyperbolic functions and their inverses as the compilers take them. The parser spells each with
    /// exponentials or a logarithm (<see cref="MathS.Hyperbolic"/>), which evaluation and simplification read; compiled
    /// as written, in double precision, the spellings overflow or cancel. <c>tanh(400 + i)</c> divided an infinity by
    /// an infinity and was NaN, <c>arsinh(-10^8)</c> took the logarithm of <c>-10^8 + 10^8</c> and was <c>-oo</c>, and
    /// <c>sinh(10^(-17))</c> subtracted two numbers that round to 1 and was 0. A node spelled exactly as the parser
    /// spells one of these is compiled as the function instead, by a form that neither overflows before the value
    /// does nor cancels. https://github.com/asc-community/AngouriMath/issues/2826
    /// </summary>
    internal static class CompiledHyperbolic
    {
        /// <summary>
        /// The function and its argument where <paramref name="node"/> is the parser's spelling of one, and
        /// <see langword="null"/> otherwise. <paramref name="normalised"/> is what the compiler has done to the
        /// expression before compiling it, such as writing <c>e</c> as its value, applied to the spelling compared.
        /// </summary>
        internal static (HyperbolicFunction Function, Entity Argument)? Recognised(Entity node, Func<Entity, Entity>? normalised = null)
        {
            if (node is not (Divf or Logf or Mulf))
                return null;
            foreach (var (function, argument) in Candidates(node))
                if (Spelled(function, argument) is var spelled && (normalised is null ? spelled : normalised(spelled)) == node)
                    return (function, argument);
            return null;
        }

        private static Entity Spelled(HyperbolicFunction function, Entity x) => function switch
        {
            HyperbolicFunction.Sinh => MathS.Hyperbolic.Sinh(x),
            HyperbolicFunction.Cosh => MathS.Hyperbolic.Cosh(x),
            HyperbolicFunction.Tanh => MathS.Hyperbolic.Tanh(x),
            HyperbolicFunction.Coth => MathS.Hyperbolic.Cotanh(x),
            HyperbolicFunction.Sech => MathS.Hyperbolic.Sech(x),
            HyperbolicFunction.Csch => MathS.Hyperbolic.Cosech(x),
            HyperbolicFunction.Arsinh => MathS.Hyperbolic.Arsinh(x),
            HyperbolicFunction.Arcosh => MathS.Hyperbolic.Arcosh(x),
            HyperbolicFunction.Artanh => MathS.Hyperbolic.Artanh(x),
            HyperbolicFunction.Arcoth => MathS.Hyperbolic.Arcotanh(x),
            HyperbolicFunction.Arsech => MathS.Hyperbolic.Arsech(x),
            _ => MathS.Hyperbolic.Arcosech(x),
        };

        /// <summary>The functions <paramref name="node"/> has the outline of, each with the argument it would have.</summary>
        private static IEnumerable<(HyperbolicFunction, Entity)> Candidates(Entity node)
        {
            // (e^x - e^(-x)) / 2 and (e^(2x) - 1) / (e^(2x) + 1); (e^x + e^(-x)) / 2 and (e^(2x) + 1) / (e^(2x) - 1)
            if (node is Divf(Minusf(Powf(_, var odd), _), _))
            {
                yield return (HyperbolicFunction.Sinh, odd);
                if (odd is Mulf(Integer(2), var half))
                    yield return (HyperbolicFunction.Tanh, half);
            }
            if (node is Divf(Sumf(Powf(_, var even), _), _))
            {
                yield return (HyperbolicFunction.Cosh, even);
                if (even is Mulf(Integer(2), var half))
                    yield return (HyperbolicFunction.Coth, half);
            }
            // 1 / cosh(x) and 1 / sinh(x)
            if (node is Divf(_, Divf(Sumf(Powf(_, var ofCosh), _), _)))
                yield return (HyperbolicFunction.Sech, ofCosh);
            if (node is Divf(_, Divf(Minusf(Powf(_, var ofSinh), _), _)))
                yield return (HyperbolicFunction.Csch, ofSinh);
            // ln(1 / x + ...), and ln(x + ...). The reciprocal first: arsech(x) is spelled as arcosh(1 / x) is, and
            // compiled as arcosh of a rounded 1 / x it kept 9 digits at x = 0.9999999.
            if (node is Logf(_, Sumf(var first, _)))
            {
                if (first is Divf(_, var reciprocal))
                {
                    yield return (HyperbolicFunction.Arsech, reciprocal);
                    yield return (HyperbolicFunction.Arcsch, reciprocal);
                }
                yield return (HyperbolicFunction.Arsinh, first);
                yield return (HyperbolicFunction.Arcosh, first);
            }
            // 1/2 ln((1 + x) / (1 - x)) and 1/2 ln((x + 1) / (x - 1))
            if (node is Mulf(_, Logf(_, Divf(Sumf(var augend, var addend), _))))
            {
                yield return (HyperbolicFunction.Artanh, addend);
                yield return (HyperbolicFunction.Arcoth, augend);
            }
        }

        private const double Ln2 = 0.69314718055994530942;

        /// <summary>
        /// The function over the reals, NaN where the spelling has no real value. Every form here is available on
        /// every target: <c>Math.Asinh</c> and its neighbours are not on netstandard2.0.
        /// </summary>
        public static double Real(double x, HyperbolicFunction function) => function switch
        {
            HyperbolicFunction.Sinh => Math.Sinh(x),
            HyperbolicFunction.Cosh => Math.Cosh(x),
            HyperbolicFunction.Tanh => Math.Tanh(x),
            HyperbolicFunction.Coth => x == 0 ? double.NaN : 1 / Math.Tanh(x),
            HyperbolicFunction.Sech => 1 / Math.Cosh(x),
            HyperbolicFunction.Csch => x == 0 ? double.NaN : 1 / Math.Sinh(x),
            HyperbolicFunction.Arsinh => Arsinh(x),
            HyperbolicFunction.Arcosh => Arcosh(x),
            HyperbolicFunction.Artanh => Artanh(x),
            HyperbolicFunction.Arcoth => Arcoth(x),
            HyperbolicFunction.Arsech => Arsech(x),
            _ => Arcsch(x),
        };

        /// <summary><c>ln(1 + t)</c>, accurate where <c>t</c> is small (Goldberg's form, <c>Math.Log1P</c> not being on every target).</summary>
        private static double Log1p(double t)
        {
            var u = 1 + t;
            return u == 1 ? t : Math.Log(u) * t / (u - 1);
        }

        /// <summary>Odd, so taken at <c>|x|</c>: at <c>x = -10^8</c> the spelling's <c>x + sqrt(x^2 + 1)</c> cancelled to 0.</summary>
        private static double Arsinh(double x)
        {
            var a = Math.Abs(x);
            var r = a > 1e8 ? Math.Log(a) + Ln2
                : a > 0.5 ? Math.Log(a + Math.Sqrt(a * a + 1))
                : Log1p(a + a * a / (1 + Math.Sqrt(1 + a * a)));
            return x < 0 ? -r : r;
        }

        private static double Arcosh(double x)
        {
            if (!(x >= 1))
                return double.NaN;
            if (x > 1e8)
                return Math.Log(x) + Ln2;
            if (x < 2)
            {
                var d = x - 1;
                return Log1p(d + Math.Sqrt(d * (x + 1)));
            }
            return Math.Log(x + Math.Sqrt(x + 1) * Math.Sqrt(x - 1));
        }

        private static double Artanh(double x)
        {
            var a = Math.Abs(x);
            if (!(a < 1))
                return x == -1 ? double.NegativeInfinity : double.NaN;
            var r = 0.5 * Log1p(2 * a / (1 - a));
            return x < 0 ? -r : r;
        }

        private static double Arcoth(double x)
        {
            var a = Math.Abs(x);
            if (!(a > 1))
                return x == -1 ? double.NegativeInfinity : double.NaN;
            var r = 0.5 * Log1p(2 / (a - 1));
            return x < 0 ? -r : r;
        }

        private static double Arsech(double x)
        {
            if (!(x > 0 && x <= 1))
                return double.NaN;
            if (x < 0.5)
                return Math.Log(1 + Math.Sqrt((1 - x) * (1 + x))) - Math.Log(x);
            var d = (1 - x) / x;
            return Log1p(d + Math.Sqrt(d * (d + 2)));
        }

        private static double Arcsch(double x)
        {
            if (x == 0)
                return double.NaN;
            var a = Math.Abs(x);
            var r = a < 1e-8 ? Ln2 - Math.Log(a) : Arsinh(1 / a);
            return x < 0 ? -r : r;
        }

        /// <summary>The function over the complex numbers, on the branch evaluation takes.</summary>
        public static NumericsComplex Complex(NumericsComplex z, HyperbolicFunction function) => function switch
        {
            HyperbolicFunction.Sinh => Sinh(z),
            HyperbolicFunction.Cosh => Cosh(z),
            HyperbolicFunction.Tanh => Tanh(z),
            HyperbolicFunction.Coth => RealProducts.Quotient(NumericsComplex.One, Tanh(z)),
            HyperbolicFunction.Sech => Sech(z),
            HyperbolicFunction.Csch => Csch(z),
            HyperbolicFunction.Arsinh => Arsinh(z),
            HyperbolicFunction.Arcosh => Arcosh(z),
            HyperbolicFunction.Artanh => Artanh(z),
            HyperbolicFunction.Arcoth => Arcoth(z),
            // The spelling of arcsch is that of arsinh at 1 / x, which keeps its digits there; arsech's is arcosh's,
            // which near 1 does not, and is taken from 1 + z and 1 - z instead.
            HyperbolicFunction.Arsech => Arsech(z),
            _ => Arsinh(RealProducts.Quotient(NumericsComplex.One, z)),
        };

        /// <summary><c>x y</c>, and 0 where either is 0, so that a part that is 0 stays 0 beside an overflow.</summary>
        private static double Times(double x, double y) => x == 0 || y == 0 ? 0 : x * y;

        /// <summary>
        /// <paramref name="z"/> times a real <paramref name="k"/>, part by part: as a product of two complex numbers
        /// the zero imaginary part of <paramref name="k"/> times an infinite part was NaN.
        /// </summary>
        private static NumericsComplex Scaled(NumericsComplex z, double k) => new(z.Real * k, z.Imaginary * k);

        /// <summary>
        /// <c>f e^|a| / 2</c>, without overflowing where the product does not: past <c>|a| = 709</c>, <c>cosh a</c>
        /// is infinite in a double while <c>cosh a cos b</c> need not be.
        /// </summary>
        private static double HalfExp(double a, double f)
        {
            var h = Math.Exp(Math.Abs(a) / 2);
            return Times(Times(f, 0.5 * h), h);
        }

        private static NumericsComplex Sinh(NumericsComplex z)
        {
            var (a, b) = (z.Real, z.Imaginary);
            if (Math.Abs(a) <= 709)
                return new(Times(Math.Sinh(a), Math.Cos(b)), Times(Math.Cosh(a), Math.Sin(b)));
            var sign = a < 0 ? -1 : 1;
            return new(sign * HalfExp(a, Math.Cos(b)), HalfExp(a, Math.Sin(b)));
        }

        private static NumericsComplex Cosh(NumericsComplex z)
        {
            var (a, b) = (z.Real, z.Imaginary);
            if (Math.Abs(a) <= 709)
                return new(Times(Math.Cosh(a), Math.Cos(b)), Times(Math.Sinh(a), Math.Sin(b)));
            var sign = a < 0 ? -1 : 1;
            return new(HalfExp(a, Math.Cos(b)), sign * HalfExp(a, Math.Sin(b)));
        }

        /// <summary>
        /// Kahan's form, <c>(beta rho s + i t) / (1 + beta s^2)</c> with <c>t = tan b</c>, <c>beta = 1 + t^2</c>,
        /// <c>s = sinh a</c> and <c>rho = sqrt(1 + s^2)</c>, which neither cancels near 0 nor near a pole; and past
        /// <c>|a| = 22</c>, where the real part is <c>+-1</c> to the last digit, <c>+-1 + 4 i sin b cos b e^(-2|a|)</c>.
        /// </summary>
        private static NumericsComplex Tanh(NumericsComplex z)
        {
            var (a, b) = (z.Real, z.Imaginary);
            if (Math.Abs(a) > 22)
                return new(a < 0 ? -1 : 1, Times(4 * Math.Sin(b) * Math.Cos(b), Math.Exp(-2 * Math.Abs(a))));
            var t = Math.Tan(b);
            var beta = 1 + t * t;
            var s = Math.Sinh(a);
            var rho = Math.Sqrt(1 + s * s);
            var denominator = 1 + beta * s * s;
            return new(beta * rho * s / denominator, t / denominator);
        }

        /// <summary><c>1 / cosh z</c>, and past <c>|a| = 20</c>, <c>2 e^(-|a|) (cos b - i sgn(a) sin b)</c>, which underflows to 0 where the quotient of an overflow was NaN.</summary>
        private static NumericsComplex Sech(NumericsComplex z)
        {
            var (a, b) = (z.Real, z.Imaginary);
            if (Math.Abs(a) <= 20)
                return RealProducts.Quotient(NumericsComplex.One, Cosh(z));
            var scale = 2 * Math.Exp(-Math.Abs(a));
            return new(Times(scale, Math.Cos(b)), -(a < 0 ? -1 : 1) * Times(scale, Math.Sin(b)));
        }

        /// <summary><c>1 / sinh z</c>, and past <c>|a| = 20</c>, <c>2 sgn(a) e^(-|a|) (cos b - i sgn(a) sin b)</c>.</summary>
        private static NumericsComplex Csch(NumericsComplex z)
        {
            var (a, b) = (z.Real, z.Imaginary);
            if (Math.Abs(a) <= 20)
                return RealProducts.Quotient(NumericsComplex.One, Sinh(z));
            var sign = a < 0 ? -1 : 1;
            var scale = 2 * Math.Exp(-Math.Abs(a));
            return new(sign * Times(scale, Math.Cos(b)), -Times(scale, Math.Sin(b)));
        }

        /// <summary><c>sec z = sech(i z)</c>, which underflows to 0 far off the real line, where <c>1 / cos z</c> was NaN.</summary>
        public static NumericsComplex Secant(NumericsComplex z) => Sech(new(-z.Imaginary, z.Real));

        /// <summary><c>csc z = i csch(i z)</c>.</summary>
        public static NumericsComplex Cosecant(NumericsComplex z)
        {
            var c = Csch(new(-z.Imaginary, z.Real));
            return new(-c.Imaginary, c.Real);
        }

        /// <summary>
        /// <c>-i arcsin(i z)</c>, which is <c>ln(z + sqrt(z^2 + 1))</c> on both sides of every cut as the library takes
        /// them (<see cref="ComplexBranches.Arcsin"/>), and cancels at neither end.
        /// </summary>
        private static NumericsComplex Arsinh(NumericsComplex z)
        {
            z = ComplexBranches.Unsigned(z);
            var w = ComplexBranches.Arcsin(new(-z.Imaginary, z.Real));
            return new(w.Imaginary, -w.Real);
        }

        /// <summary>
        /// <c>2 ln(sqrt((z + 1) / 2) + sqrt((z - 1) / 2))</c>, Kahan's form, whose square under the logarithm is the
        /// spelling's <c>z + sqrt(z + 1) sqrt(z - 1)</c>, and whose sum has a real part that is not negative, so that
        /// the factor 2 takes no branch.
        /// </summary>
        private static NumericsComplex Arcosh(NumericsComplex z)
        {
            z = ComplexBranches.Unsigned(z);
            if (z.Imaginary == 0 && !double.IsNaN(z.Real))
                return OnTheRealLine(z.Real);
            var above = NumericsComplex.Sqrt(ComplexBranches.Unsigned(new((z.Real + 1) / 2, z.Imaginary / 2)));
            var below = NumericsComplex.Sqrt(ComplexBranches.Unsigned(new((z.Real - 1) / 2, z.Imaginary / 2)));
            return Scaled(Log1p(new NumericsComplex(above.Real - 1 + below.Real, above.Imaginary + below.Imaginary)), 2);
        }

        /// <summary>
        /// <c>arcosh x</c> of a real <c>x</c>, whose parts are exact where they are 0 or <c>pi</c>: <c>i arccos x</c> between -1
        /// and 1, and <c>arcosh |x| + i pi</c> below -1, as the spelling has them. Kahan's form left a real part of
        /// <c>10^(-17)</c> on <c>i arccos x</c>, and a function of it with a cut on the imaginary axis took the other side.
        /// </summary>
        private static NumericsComplex OnTheRealLine(double x)
            => x >= 1 ? new(Arcosh(x), 0)
                : x >= -1 ? new(0, Math.Acos(x))
                : new(Arcosh(-x), Math.PI);

        /// <summary>
        /// <see cref="Arcosh(NumericsComplex)"/> at <c>w = 1 / z</c>, with <c>(w + 1) / 2</c> and <c>(w - 1) / 2</c> taken
        /// near <c>z = 1</c> as <c>(1 + z) / 2z</c> and <c>(1 - z) / 2z</c>: there the rounding of <c>1 / z</c> is most of
        /// <c>w - 1</c>, and <c>arsech(0.9999999)</c> kept 9 digits. Far from 1 it is the other way about, and the small
        /// imaginary part of <c>(1 - z) / 2z</c> took its sign from a cancellation.
        /// </summary>
        private static NumericsComplex Arsech(NumericsComplex z)
        {
            z = ComplexBranches.Unsigned(z);
            if (z.Imaginary == 0 && !double.IsNaN(z.Real) && z.Real != 0)
            {
                var x = z.Real;
                return x > 0 && x <= 1 ? new(Arsech(x), 0)
                    : x < 0 && x >= -1 ? new(Arsech(-x), Math.PI)
                    : OnTheRealLine(1 / x);
            }
            NumericsComplex plus, minus;
            if (NumericsComplex.Abs(1 - z) < 0.5)
            {
                var twice = Scaled(z, 2);
                (plus, minus) = (RealProducts.Quotient(1 + z, twice), RealProducts.Quotient(1 - z, twice));
            }
            else
            {
                var w = RealProducts.Quotient(NumericsComplex.One, z);
                (plus, minus) = (new NumericsComplex((w.Real + 1) / 2, w.Imaginary / 2), new NumericsComplex((w.Real - 1) / 2, w.Imaginary / 2));
            }
            var above = NumericsComplex.Sqrt(ComplexBranches.Unsigned(plus));
            var below = NumericsComplex.Sqrt(ComplexBranches.Unsigned(minus));
            return Scaled(Log1p(new NumericsComplex(above.Real - 1 + below.Real, above.Imaginary + below.Imaginary)), 2);
        }

        /// <summary>
        /// <c>ln(1 + w)</c> over the complex numbers, accurate where <c>w</c> is small, on the logarithm's own
        /// branch: <c>w</c> is read without a signed zero.
        /// </summary>
        private static NumericsComplex Log1p(NumericsComplex w)
        {
            w = ComplexBranches.Unsigned(w);
            var (u, v) = (w.Real, w.Imaginary);
            if (!(Math.Abs(u) < 0.5 && Math.Abs(v) < 0.5))
                return NumericsComplex.Log(ComplexBranches.Unsigned(1 + w));
            return new(0.5 * Log1p(u * (2 + u) + v * v), Math.Atan2(v, 1 + u));
        }

        /// <summary>
        /// <c>arctan z = -i artanh(i z)</c>, which keeps a small <c>z</c> and a large one, where
        /// <see cref="System.Numerics.Complex.Atan(System.Numerics.Complex)"/> takes <c>ln(1 - i z) - ln(1 + i z)</c> and
        /// loses the imaginary part of <c>arctan(10^(-17) e^(0.3 i))</c>. Odd, and taken at <c>-z</c> below the real
        /// line, so that the cut below <c>-i</c> is on the side evaluation takes, <c>arctan(-2i) = -pi/2 - 0.549i</c>.
        /// </summary>
        public static NumericsComplex Arctangent(NumericsComplex z)
        {
            z = ComplexBranches.Unsigned(z);
            if (z.Imaginary < 0)
                return -Arctangent(-z);
            var w = Artanh(new NumericsComplex(-z.Imaginary, z.Real));
            return new(w.Imaginary, -w.Real);
        }

        /// <summary>
        /// <c>ln((1 + z) / (1 - z)) / 2</c> part by part: the real part is <c>ln(1 + 4x / |1 - z|^2) / 4</c>, which keeps a
        /// small <c>z</c>, and the imaginary part half the argument of <c>(1 - x^2 - y^2) + 2yi</c>, whose sign no
        /// cancellation decides, where the quotient computed the small imaginary part of <c>2z / (1 - z)</c> as the
        /// difference of two large products and could take the wrong side of the cut. Odd, so taken at <c>-z</c> left of
        /// the imaginary axis, except on the cut, where the spelling takes the upper side on both halves.
        /// </summary>
        private static NumericsComplex Artanh(NumericsComplex z)
        {
            z = ComplexBranches.Unsigned(z);
            var (x, y) = (z.Real, z.Imaginary);
            if (x < 0 && !(y == 0 && x <= -1))
                return -Artanh(-z);
            var h = Hypot(x, y);
            if (h > 1e150)
                // 1/z beside the imaginary part i pi/2 of a point this far out.
                return new((x / h) / h, (y < 0 ? -Math.PI / 2 : Math.PI / 2) - (y / h) / h);
            var imaginary = 0.5 * Math.Atan2(2 * y + 0.0, (1 - x) * (1 + x) - y * y);
            if (x < 0)
                return new(0.5 * Math.Log(Math.Abs((1 + x) / (1 - x))), imaginary);
            return new(0.25 * Log1p(4 * x / ((1 - x) * (1 - x) + y * y)), imaginary);
        }

        /// <summary>
        /// <c>ln((z + 1) / (z - 1)) / 2</c> part by part as <see cref="Artanh(NumericsComplex)"/> is: the real part
        /// <c>ln(1 + 4x / |z - 1|^2) / 4</c>, which keeps a large <c>z</c>, and the imaginary part half the argument of
        /// <c>(x^2 + y^2 - 1) - 2yi</c>. Odd, so taken at <c>-z</c> left of the imaginary axis, except on the cut
        /// between -1 and 1, where the spelling takes the upper side.
        /// </summary>
        private static NumericsComplex Arcoth(NumericsComplex z)
        {
            z = ComplexBranches.Unsigned(z);
            var (x, y) = (z.Real, z.Imaginary);
            if (x < 0 && !(y == 0 && x >= -1))
                return -Arcoth(-z);
            var h = Hypot(x, y);
            if (h > 1e150)
                return new((x / h) / h, -(y / h) / h);
            var imaginary = 0.5 * Math.Atan2(-2 * y + 0.0, (x - 1) * (x + 1) + y * y);
            if (x < 0)
                return new(0.5 * Math.Log(Math.Abs((x + 1) / (x - 1))), imaginary);
            return new(0.25 * Log1p(4 * x / ((x - 1) * (x - 1) + y * y)), imaginary);
        }

        /// <summary><c>sqrt(x^2 + y^2)</c> without overflowing on the way.</summary>
        private static double Hypot(double x, double y)
        {
            (x, y) = (Math.Abs(x), Math.Abs(y));
            if (x < y)
                (x, y) = (y, x);
            if (x == 0 || double.IsInfinity(x))
                return x;
            var r = y / x;
            return x * Math.Sqrt(1 + r * r);
        }
    }
}
