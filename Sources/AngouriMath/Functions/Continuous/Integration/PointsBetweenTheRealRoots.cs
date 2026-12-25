//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PeterO.Numbers;
using static AngouriMath.Entity;
using NumericComplex = System.Numerics.Complex;

namespace AngouriMath.Functions.Algebra
{
    /// <summary>
    /// Points of the real line between consecutive real roots of the polynomials an integrand holds under a root, a
    /// logarithm, a modulus or a sign, added to a fixed set of sample points.
    /// </summary>
    /// <remarks>
    /// A fixed set of points misses an interval that falls between two of them. The intervals that matter to whether
    /// an antiderivative is real, and to whether a factor taken out of a root is, end where such a polynomial changes
    /// sign: <c>((x^2 - 1/400)^2)^(1/4)</c> is <c>K sqrt(x^2 - 1/400)</c> with <c>K = -i</c> on <c>(-1/20, 1/20)</c>,
    /// where no fixed point lies, and there the rest was integrated for the reals and the answer's derivative was not
    /// the integrand. Two points are placed in each gap, at fractions of it that are not simple ones, so neither falls
    /// on the root of a numerator symmetric about the gap. The roots are found in doubles: a point only has to lie
    /// inside its gap, and what is measured there is measured exactly.
    /// https://github.com/asc-community/AngouriMath/issues/2902
    /// </remarks>
    internal static class PointsBetweenTheRealRoots
    {
        /// <summary>
        /// <paramref name="fixedPoints"/>, followed by the points between the real roots of the polynomials in
        /// <paramref name="integrand"/>, as decimals.
        /// </summary>
        internal static string[] With(string[] fixedPoints, Entity integrand, Variable x)
        {
            var roots = RealRoots(integrand, x);
            if (roots.Count < 2)
                return fixedPoints;
            var points = new List<string>(fixedPoints);
            for (var i = 0; i + 1 < roots.Count && points.Count < fixedPoints.Length + MostPoints; i++)
            {
                var (left, right) = (roots[i], roots[i + 1]);
                // A gap too small to place a point in, as a double root found twice, is no interval.
                if (right - left <= 1e-9 * System.Math.Max(1, System.Math.Abs(left)))
                    continue;
                foreach (var fraction in Fractions)
                    points.Add(Written(left + fraction * (right - left)));
            }
            return points.ToArray();
        }

        /// <summary>
        /// Points on either side of every zero of the arguments of the moduli, the signs and the roots of even powers
        /// in <paramref name="expr"/>, whose symbols but <paramref name="x"/> are numbers; none where it holds no such
        /// node.
        /// </summary>
        /// <remarks>
        /// There a constant factor between two functions can change on the way across: <c>abs(x - 5)</c> is
        /// <c>-(x - 5)</c> at every point below 5, and <c>x - 5</c> above it. The zeros of an argument that is no
        /// polynomial are not looked for, and a spread along the line stands for them.
        /// https://github.com/asc-community/AngouriMath/issues/3159
        /// </remarks>
        internal static List<string> OnEitherSideOfEverySign(Entity expr, Variable x)
        {
            var points = new List<string>();
            List<double>? roots = null;
            foreach (var argument in ArgumentsOfSigns(expr, x))
            {
                roots ??= new();
                if (TreeAnalyzer.TryGetPolynomial(argument, x, out _) && RealRootsOf(argument, x) is { } found)
                    roots.AddRange(found);
                else if (points.Count == 0)
                    points.AddRange(AlongTheLine);
            }
            if (roots is null || roots.Count == 0)
                return points;
            roots.Sort();
            points.Add(Written(roots[0] - 0.73));
            for (var i = 0; i + 1 < roots.Count && i < MostPoints; i++)
                if (roots[i + 1] - roots[i] > 1e-9 * System.Math.Max(1, System.Math.Abs(roots[i])))
                    points.Add(Written(roots[i] + Fractions[0] * (roots[i + 1] - roots[i])));
            points.Add(Written(roots[roots.Count - 1] + 0.73));
            return points;
        }

        /// <summary>The arguments in <paramref name="expr"/> whose sign a modulus, a sign or a root of an even power reads.</summary>
        private static IEnumerable<Entity> ArgumentsOfSigns(Entity expr, Variable x)
        {
            foreach (var node in expr.Nodes)
                if (node switch
                    {
                        Absf(var argument) => argument,
                        Signumf(var argument) => argument,
                        Powf(Powf(var argument, Number.Integer { EInteger.IsEven: true }), Number.Rational and not Number.Integer) => argument,
                        _ => null
                    } is { } read && read.ContainsNode(x))
                    yield return read;
        }

        /// <summary>
        /// The real roots, in doubles and in order, of the polynomials in <paramref name="integrand"/> under a root, a
        /// logarithm, a modulus or a sign, each factor taken on its own.
        /// </summary>
        internal static List<double> RealRoots(Entity integrand, Variable x)
        {
            var roots = new List<double>();
            foreach (var piece in Pieces(integrand, x).Distinct())
            {
                var (above, below) = Functions.SingleQuotient.Of(piece);
                foreach (var side in new[] { above, below })
                    if (RealRootsOf(side, x) is { } found)
                        roots.AddRange(found);
            }
            roots.Sort();
            return roots;
        }

        /// <summary>The arguments of the roots, logarithms, moduli and signs in <paramref name="integrand"/>.</summary>
        private static IEnumerable<Entity> Pieces(Entity integrand, Variable x)
        {
            foreach (var node in integrand.Nodes)
            {
                var argument = node switch
                {
                    Powf(var @base, Number.Rational exponent) when exponent is not Number.Integer => @base,
                    Logf(var @base, var arg) when !@base.ContainsNode(x) => arg,
                    Absf(var arg) => arg,
                    Signumf(var arg) => arg,
                    _ => null,
                };
                if (argument is null || !argument.ContainsNode(x) || argument.Vars.Any(symbol => symbol != x))
                    continue;
                yield return argument;
                // And each factor apart, under its whole power: the roots of (x^2 - 1/400)^4 are found to four digits
                // as written, and those of x^2 - 1/400 to all of them.
                var (above, below) = Functions.SingleQuotient.Of(argument);
                foreach (var factor in Mulf.LinearChildren(above).Concat(Mulf.LinearChildren(below)))
                {
                    var bare = factor is Powf(var raised, Number.Integer) ? raised : factor;
                    if (bare != argument && bare.ContainsNode(x))
                        yield return bare;
                }
            }
        }

        /// <summary>
        /// The real roots of <paramref name="polynomial"/>, in doubles, or <see langword="null"/> where it is not a
        /// polynomial in <paramref name="x"/> of degree two to <see cref="LargestDegree"/> with real coefficients. A
        /// linear one has one root, and between it and the next there is a gap only with a second polynomial.
        /// </summary>
        private static List<double>? RealRootsOf(Entity polynomial, Variable x)
        {
            if (!polynomial.ContainsNode(x) || !TreeAnalyzer.TryGetPolynomial(polynomial, x, out var monomials))
                return null;
            var degree = 0;
            foreach (var power in monomials.Keys)
            {
                if (power.Sign < 0 || power.CompareTo(EInteger.FromInt32(LargestDegree)) > 0)
                    return null;
                degree = System.Math.Max(degree, power.ToInt32Checked());
            }
            if (degree < 1)
                return null;
            var coefficients = new double[degree + 1];
            foreach (var (power, coefficient) in monomials.Select(pair => (pair.Key.ToInt32Checked(), pair.Value)))
            {
                if (coefficient.ContainsNode(x) || coefficient.Evaled is not Number.Real { IsFinite: true } value)
                    return null;
                coefficients[power] += value.EDecimal.ToDouble();
            }
            if (coefficients[degree] == 0 || coefficients.Any(c => double.IsNaN(c) || double.IsInfinity(c)))
                return null;
            if (degree == 1)
                return new List<double> { -coefficients[0] / coefficients[1] };
            return RealRootsInDoubles(coefficients);
        }

        /// <summary>
        /// The real roots of the polynomial with <paramref name="coefficients"/>, lowest first, by Durand and Kerner's
        /// simultaneous iteration: the real parts of those on or near the line.
        /// </summary>
        private static List<double> RealRootsInDoubles(double[] coefficients)
        {
            var degree = coefficients.Length - 1;
            var monic = coefficients.Select(c => c / coefficients[degree]).ToArray();
            var roots = new NumericComplex[degree];
            var seed = new NumericComplex(0.4, 0.9);
            for (var i = 0; i < degree; i++)
                roots[i] = NumericComplex.Pow(seed, i);
            for (var iteration = 0; iteration < 500; iteration++)
            {
                var moved = 0.0;
                for (var i = 0; i < degree; i++)
                {
                    var below = NumericComplex.One;
                    for (var j = 0; j < degree; j++)
                        if (j != i)
                            below *= roots[i] - roots[j];
                    if (below == NumericComplex.Zero)
                        below = new NumericComplex(1e-12, 0);
                    var step = Value(monic, roots[i]) / below;
                    roots[i] -= step;
                    moved = System.Math.Max(moved, step.Magnitude);
                }
                if (moved < 1e-15)
                    break;
            }
            // A root of multiplicity m is found only to about the m-th root of the rounding, with an imaginary part as
            // large: one near the line is taken as real, since a point placed for a pair just off it costs a measurement
            // and nothing else.
            var real = new List<double>();
            foreach (var root in roots)
                if (!double.IsNaN(root.Real) && !double.IsInfinity(root.Real)
                    && System.Math.Abs(root.Imaginary) <= 1e-2 * System.Math.Max(1, root.Magnitude))
                    real.Add(root.Real);
            return real;
        }

        private static NumericComplex Value(double[] lowestFirst, NumericComplex at)
        {
            var sum = NumericComplex.Zero;
            for (var k = lowestFirst.Length - 1; k >= 0; k--)
                sum = sum * at + lowestFirst[k];
            return sum;
        }

        /// <summary>A point as the decimal the sample points are written in, to twelve digits.</summary>
        internal static string Written(double point)
            => EDecimal.FromString(point.ToString("R", CultureInfo.InvariantCulture))
                .RoundToPrecision(EContext.ForPrecision(12)).ToString();

        /// <summary>Where in each gap the two points are, as fractions of it.</summary>
        [ConstantField]
        private static readonly double[] Fractions = { 0.382, 0.617 };

        /// <summary>On both sides of 0 and further apart away from it, where the zeros of <c>ln(x) - 3</c> are.</summary>
        [ConstantField]
        private static readonly string[] AlongTheLine = { "-41.3", "-13.1", "-7.3", "-4.1", "-2.37", "-1.19", "-0.53", "0.13", "2.2", "4.6", "5.9", "8.7", "13.7", "29.3", "61.7" };

        /// <summary>The largest degree a polynomial's roots are looked for at.</summary>
        private const int LargestDegree = 8;

        /// <summary>The most points added, which bounds what is evaluated for an integrand of many pieces.</summary>
        private const int MostPoints = 16;
    }
}
