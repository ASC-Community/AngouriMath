//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Generic;
using System.Linq;
using AngouriMath.Extensions;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;
using Big = System.Numerics.BigInteger;

namespace AngouriMath.Functions.Algebra.NumericalSolving
{
    /// <summary>
    /// Finds the roots an answer to a polynomial equation is short of, by counting them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A polynomial <c>p</c> with rational coefficients, or rational ones and <c>i</c>, has as many different
    /// roots as the degree of <c>s = p / gcd(p, p')</c>, and Sturm's theorem counts the real ones. Neither rounds.
    /// So an answer with fewer is known to be short. Then all roots of <c>s</c> are found, each in a disc of its own,
    /// and those the answer does not have are added. A root the answer has is left as it is written.
    /// </para>
    /// <para>
    /// That each disc has one root is shown in whole numbers. For different numbers <c>z_1 ... z_n</c> let
    /// <c>w_i = s(z_i) / (a prod (z_i - z_j))</c>, with <c>a</c> the leading coefficient. The roots of <c>s</c> are
    /// the eigenvalues of <c>diag(z) - (w_i)</c>, a matrix with <c>w_i</c> in each place of a row, or column. By
    /// Gershgorin's theorem they are in the discs around <c>z_i</c> of the radius <c>n |w_i|</c>, and where no two of
    /// these meet, one is in each.
    /// </para>
    /// <para>
    /// With other numbers in it, as <c>pi</c> or <c>sqrt(2)</c>, a polynomial is not divided by its divisor, but the discs are
    /// found as well: each such number is known within a bound, and what that adds to <c>|w_i|</c> is added to the radius. Where no two
    /// discs meet, there are as many roots as the degree. The disc around a real <c>z_i</c> is its own mirror image, so for a polynomial with real
    /// coefficients the root in it is real. Where two meet, there may be a repeated root, and nothing is said.
    /// </para>
    /// https://github.com/asc-community/AngouriMath/issues/3238
    /// </remarks>
    internal static class CountedRoots
    {
        /// <summary>The highest degree that is read.</summary>
        private const int MostDegree = 64;
        /// <summary>The most bits of a coefficient.</summary>
        private const int MostCoefficientBits = 1 << 14;
        /// <summary>The most bits after the point the roots are worked out in.</summary>
        private const int MostBits = 1 << 13;
        /// <summary>The bits after the point of the first points: e^-300 is above 2^-500, and e^300 times 2^500 is a double.</summary>
        private const int FirstBits = 500;
        /// <summary>The most bits after the point where a coefficient is known within a bound.</summary>
        private const int MostBitsWithinABound = 1 << 12;

        /// <summary>
        /// <paramref name="roots"/> with the roots of <paramref name="equation"/> that it is short of, or itself where
        /// it is not shown to be short of one; and <see langword="null"/> where it is, and they are not found or not told apart by the working digits.
        /// Over the reals only a real root is missed.
        /// </summary>
        internal static Set? Completed(FiniteSet roots, Entity equation, Variable x)
        {
            if (DegreeAtMost(equation, x) is not (>= 1 and <= MostDegree and var most) || roots.Count >= most
                || roots.Any(root => root.Vars.Any()))
                return roots;
            var overTheReals = MathS.Settings.Codomain.Value == Core.Domain.Real;
            var found = new List<(Entity Root, Complex Value)>();
            foreach (var root in roots)
            {
                if (root.Evaled is not Complex { IsFinite: true } value)
                    return roots;
                found.Add((root, value));
            }
            List<Disc> discs;
            if (Read(equation, x) is { } read)
            {
                if (read.Degree < 1)
                    return roots;
                var different = read.WithoutRepeatedRoots();
                var real = different.RealRootCount();
                if (overTheReals ? found.Count(root => root.Value is Real) >= real : found.Count >= different.Degree)
                    return roots;
                if (All(different, real, different.OnTheImaginaryAxis().RealRootCount()) is not { } all)
                    return null;
                discs = all;
            }
            else if (AllWithinABound(WithoutPowers(equation), x, overTheReals) is { } bounded)
                discs = bounded;
            else
                return roots;

            // Each root of the answer belongs to the nearest disc. One that is not clearly nearer to it than the next disc is, or a second one
            // for the same disc, is a number that is not a root to these digits: then the roots that were counted are the answer.
            var owner = new Entity?[discs.Count];
            var matched = true;
            foreach (var (root, value) in found)
            {
                var (re, im) = (value.RealPart.EDecimal, value.ImaginaryPart.EDecimal);
                var nearest = Enumerable.Range(0, discs.Count).OrderBy(index => discs[index].DistanceSquared(re, im)).First();
                var apart = Enumerable.Range(0, discs.Count).Where(index => index != nearest)
                    .Select(index => discs[index].DistanceSquared(discs[nearest].Re, discs[nearest].Im)).DefaultIfEmpty(EDecimal.PositiveInfinity).Min();
                if (owner[nearest] is not null || discs[nearest].DistanceSquared(re, im).Multiply(16).CompareTo(apart) >= 0)
                    matched = false;
                else
                    owner[nearest] = root;
            }
            var wanted = Enumerable.Range(0, discs.Count).Where(index => !overTheReals || discs[index].Im.IsZero).ToList();
            if (matched && wanted.All(index => owner[index] is not null))
                return roots;
            var answer = matched
                ? roots.Concat(wanted.Where(index => owner[index] is null).Select(index => discs[index].Root)).ToSet()
                : wanted.Select(index => owner[index] ?? discs[index].Root).ToSet();
            // Two roots can be one number to the working digits, and then a set has only one of them.
            return answer.Count >= wanted.Count ? answer : null;
        }

        /// <summary>A root, and the numbers it is to the working digits.</summary>
        private readonly record struct Disc(Entity Root, EDecimal Re, EDecimal Im)
        {
            internal EDecimal DistanceSquared(EDecimal re, EDecimal im)
            {
                var context = EContext.ForPrecision(40).WithUnlimitedExponents();
                var (a, b) = (Re.Subtract(re), Im.Subtract(im));
                return a.Multiply(a, context).Add(b.Multiply(b, context), context);
            }
        }

        // ---- reading

        /// <summary>
        /// A bound for the degree of an expression made of sums, products and whole powers of <paramref name="x"/> and of
        /// expressions without it, or <see langword="null"/> for another.
        /// </summary>
        private static int? DegreeAtMost(Entity expression, Variable x)
            => expression switch
            {
                Variable name when name == x => 1,
                _ when !expression.ContainsNode(x) => 0,
                Sumf(var a, var b) => DegreeAtMost(a, x) is { } p && DegreeAtMost(b, x) is { } q ? Math.Max(p, q) : null,
                Minusf(var a, var b) => DegreeAtMost(a, x) is { } p && DegreeAtMost(b, x) is { } q ? Math.Max(p, q) : null,
                Mulf(var a, var b) => DegreeAtMost(a, x) is { } p && DegreeAtMost(b, x) is { } q && p + q <= MostDegree ? p + q : null,
                Divf(var a, var b) when !b.ContainsNode(x) => DegreeAtMost(a, x),
                Powf(var a, Integer { EInteger: var power }) when power.Sign > 0 && power.CompareTo(MostDegree) <= 0
                    => DegreeAtMost(a, x) is { } p && p * power.ToInt32Checked() is <= MostDegree and var degree ? degree : null,
                _ => null
            };

        /// <summary>
        /// The polynomial, or <see langword="null"/> where a number in it is not a fraction of whole numbers, with or without
        /// <c>i</c>, or is too long.
        /// </summary>
        private static Polynomial? Read(Entity expression, Variable x)
        {
            var result = expression switch
            {
                Variable name when name == x => new Polynomial(new[] { Big.Zero, Big.One }, new[] { Big.Zero, Big.Zero }, Big.One),
                Rational number => Constant(number, Integer.Zero),
                Complex { RealPart: Rational re, ImaginaryPart: Rational im } => Constant(re, im),
                Sumf(var a, var b) => Read(a, x) is { } p && Read(b, x) is { } q ? p.Plus(q, 1) : null,
                Minusf(var a, var b) => Read(a, x) is { } p && Read(b, x) is { } q ? p.Plus(q, -1) : null,
                Mulf(var a, var b) => Read(a, x) is { } p && Read(b, x) is { } q ? p.Times(q) : null,
                Divf(var a, var b) => Read(b, x) is { Degree: 0, IsZero: false } q && Read(a, x) is { } p ? p.Times(q.Inverse()) : null,
                Powf(var a, Integer { EInteger: var power }) when power.Abs().CompareTo(MostCoefficientBits) <= 0 && (power.Sign > 0 || !a.ContainsNode(x))
                    => Read(a, x) is { } p && (power.Sign > 0 || !p.IsZero) ? Power(power.Sign < 0 ? p.Inverse() : p, power.Abs().ToInt32Checked()) : null,
                _ => null
            };
            return result is { } read && read.IsShort ? read : null;

            static Polynomial Constant(Rational re, Rational im)
            {
                var (a, b, c, d) = (ToBig(re.ERational.Numerator), ToBig(re.ERational.Denominator), ToBig(im.ERational.Numerator), ToBig(im.ERational.Denominator));
                return new(new[] { a * d }, new[] { c * b }, b * d);
            }

            static Polynomial? Power(Polynomial p, int power)
            {
                var result = new Polynomial(new[] { Big.One }, new[] { Big.Zero }, Big.One);
                for (var bit = MostCoefficientBits; bit > 0; bit >>= 1)
                {
                    result = result.Times(result);
                    if ((power & bit) != 0)
                        result = result.Times(p);
                    if (!result.IsShort)
                        return null;
                }
                return result;
            }
        }

        /// <summary>
        /// An expression with the roots of a product, <c>(x - pi)^2 (x^3 - 2)</c>, and each factor once.
        /// </summary>
        private static Entity WithoutPowers(Entity expression)
            => expression switch
            {
                Minusf(var a, Integer { IsZero: true }) => WithoutPowers(a),
                Mulf(var a, var b) => WithoutPowers(a) * WithoutPowers(b),
                Divf(var a, var b) => WithoutPowers(a) / b,
                Powf(var a, Integer { IsPositive: true }) => WithoutPowers(a),
                _ => expression
            };

        /// <summary>
        /// A polynomial known within a bound: each coefficient is as far from the one of <c>Value</c> as the one of <c>Error</c> at most.
        /// </summary>
        private sealed record Bounded(Polynomial Value, Polynomial Error, bool IsReal)
        {
            internal Bounded? Plus(Bounded other, int sign, int bits)
                => Rounded(Value.Plus(other.Value, sign), Error.Plus(other.Error, 1), IsReal && other.IsReal, bits);

            internal Bounded? Times(Bounded other, int bits)
                => Rounded(Value.Times(other.Value),
                    Value.Sizes().Times(other.Error).Plus(Error.Times(other.Value.Sizes()), 1).Plus(Error.Times(other.Error), 1), IsReal && other.IsReal, bits);

            private static Bounded? Rounded(Polynomial value, Polynomial error, bool isReal, int bits)
            {
                if (error.IsZero)
                    return value.IsShort ? new(value, error, isReal) : null;
                var (near, off) = value.RoundedTo(bits);
                return near.IsShort ? new(near, error.Plus(off, 1).RoundedUpTo(bits), isReal) : null;
            }
        }

        /// <summary>
        /// The polynomial, with each number in it that is not a fraction, or one and <c>i</c>, enclosed; or <see langword="null"/> where one is not.
        /// </summary>
        private static Bounded? ReadWithinABound(Entity expression, Variable x, int bits)
        {
            if (!expression.ContainsNode(x))
                return Read(expression, x) is { } exact ? new(exact, Zero, exact.Im.All(c => c.IsZero)) : Enclosed(expression);
            return expression switch
            {
                Variable => new(Read(x, x)!, Zero, true),
                Sumf(var a, var b) => ReadWithinABound(a, x, bits) is { } p && ReadWithinABound(b, x, bits) is { } q ? p.Plus(q, 1, bits) : null,
                Minusf(var a, var b) => ReadWithinABound(a, x, bits) is { } p && ReadWithinABound(b, x, bits) is { } q ? p.Plus(q, -1, bits) : null,
                Mulf(var a, var b) => ReadWithinABound(a, x, bits) is { } p && ReadWithinABound(b, x, bits) is { } q ? p.Times(q, bits) : null,
                Divf(var a, var b) when !b.ContainsNode(x) => ReadWithinABound(a, x, bits) is { } p && ReadWithinABound(1 / b, x, bits) is { } q ? p.Times(q, bits) : null,
                Powf(var a, Integer { IsPositive: true } power) when power.EInteger.CompareTo(MostDegree) <= 0 => Power(ReadWithinABound(a, x, bits), power.EInteger.ToInt32Checked()),
                _ => null
            };

            Bounded? Power(Bounded? p, int power)
            {
                var result = p;
                for (var k = 1; k < power && result is not null; k++)
                    result = result.Times(p!, bits);
                return result;
            }

            Bounded? Enclosed(Entity number)
            {
                if (number.Vars.Any() || Numerics.PreciseEvaluation.Of(number, (int)(bits * 0.302) + 10) is not { IsFinite: true } enclosure
                    || !IsReadable(enclosure.Re) || !IsReadable(enclosure.Im))
                    return null;
                var scale = EDecimal.FromEInteger(EInteger.One.ShiftLeft(bits));
                var ((re, offRe), (im, offIm)) = (Scaled(enclosure.Re), Scaled(enclosure.Im));
                return new(new(new[] { re }, new[] { im }, Big.One << bits), new(new[] { offRe + offIm }, new[] { Big.Zero }, Big.One << bits), enclosure.IsReal);

                (Big Value, Big Error) Scaled(Numerics.PreciseInterval part)
                    => part.IsZero ? (Big.Zero, Big.Zero)
                        : (ToBig(part.Low.Multiply(scale).ToEInteger()), ToBig(part.High.Subtract(part.Low).Multiply(scale).ToEInteger()) + 2);
                static bool IsReadable(Numerics.PreciseInterval part)
                    => part.IsZero || part.Magnitude.CompareTo(EDecimal.Create(1, 300)) < 0 && part.Magnitude.CompareTo(EDecimal.Create(1, -300)) > 0;
            }
        }

        private static Polynomial Zero => new(new[] { Big.Zero }, new[] { Big.Zero }, Big.One);

        private static Big ToBig(EInteger value) => new(value.ToBytes(true));

        private static EInteger ToEInteger(Big value) => EInteger.FromBytes(value.ToByteArray(), true);

        /// <summary>
        /// The bits of a whole number, or up to 8 more.
        /// </summary>
        private static int Bits(Big value) => 8 * value.ToByteArray().Length;

        /// <summary>
        /// A polynomial with the coefficients <c>(re[k] + im[k] i) / denominator</c>, the lowest power first, and none for a power above
        /// <see cref="Degree"/>, which is 0 for 0 too.
        /// </summary>
        private sealed class Polynomial
        {
            internal readonly Big[] Re, Im;
            private readonly Big denominator;

            internal Polynomial(Big[] re, Big[] im, Big denominator)
            {
                var length = re.Length;
                while (length > 1 && re[length - 1].IsZero && im[length - 1].IsZero)
                    length--;
                Array.Resize(ref re, length);
                Array.Resize(ref im, length);
                var common = Big.Abs(denominator);
                for (var k = 0; k < length && !common.IsOne; k++)
                    common = Big.GreatestCommonDivisor(Big.GreatestCommonDivisor(common, re[k]), im[k]);
                if (denominator.Sign < 0)
                    common = -common;
                (Re, Im) = common.IsOne ? (re, im) : (re.Select(c => c / common).ToArray(), im.Select(c => c / common).ToArray());
                this.denominator = denominator / common;
            }

            internal int Degree => Re.Length - 1;
            internal bool IsZero => Degree == 0 && Re[0].IsZero && Im[0].IsZero;
            internal bool IsShort => Degree <= MostDegree && Bits(denominator) <= MostCoefficientBits && Re.Concat(Im).All(c => Bits(c) <= MostCoefficientBits);

            internal Polynomial Plus(Polynomial other, int sign)
            {
                var length = Math.Max(Re.Length, other.Re.Length);
                var (re, im) = (new Big[length], new Big[length]);
                for (var k = 0; k < length; k++)
                {
                    if (k <= Degree)
                        (re[k], im[k]) = (Re[k] * other.denominator, Im[k] * other.denominator);
                    if (k <= other.Degree)
                        (re[k], im[k]) = (re[k] + sign * other.Re[k] * denominator, im[k] + sign * other.Im[k] * denominator);
                }
                return new(re, im, denominator * other.denominator);
            }

            internal Polynomial Times(Polynomial other)
            {
                var (re, im) = (new Big[Degree + other.Degree + 1], new Big[Degree + other.Degree + 1]);
                for (var j = 0; j <= Degree; j++)
                    for (var k = 0; k <= other.Degree; k++)
                    {
                        re[j + k] += Re[j] * other.Re[k] - Im[j] * other.Im[k];
                        im[j + k] += Re[j] * other.Im[k] + Im[j] * other.Re[k];
                    }
                return new(re, im, denominator * other.denominator);
            }

            /// <summary>For each coefficient a number that is not below its size.</summary>
            internal Polynomial Sizes()
                => new(Re.Zip(Im, (a, b) => Big.Abs(a) + Big.Abs(b)).ToArray(), Re.Select(_ => Big.Zero).ToArray(), denominator);

            /// <summary>The coefficients with so many bits after the point, and a bound for what that leaves out.</summary>
            internal (Polynomial Value, Polynomial Error) RoundedTo(int bits)
            {
                var (re, im, off) = (new Big[Degree + 1], new Big[Degree + 1], new Big[Degree + 1]);
                for (var k = 0; k <= Degree; k++)
                {
                    re[k] = Big.DivRem(Re[k] << bits, denominator, out var rest);
                    im[k] = Big.DivRem(Im[k] << bits, denominator, out var other);
                    off[k] = (rest.IsZero ? 0 : 1) + (other.IsZero ? 0 : 1);
                }
                return (new(re, im, Big.One << bits), new(off, off.Select(_ => Big.Zero).ToArray(), Big.One << bits));
            }

            /// <summary>Coefficients that are not below 0, rounded up to so many bits after the point.</summary>
            internal Polynomial RoundedUpTo(int bits)
                => new(Re.Select(c => c.IsZero ? c : (c << bits) / denominator + 1).ToArray(), Im, Big.One << bits);

            /// <summary>
            /// <see cref="Normal"/>, and <paramref name="error"/> times the number the polynomial is multiplied by, rounded up. Both are in whole numbers.
            /// </summary>
            internal (Polynomial Value, Polynomial Error) NormalWith(Polynomial error)
            {
                var normal = Normal();
                var (above, below) = (normal.Re[Degree] * denominator, error.denominator * Big.Max(Big.Abs(Re[Degree]), Big.Abs(Im[Degree])));
                return (normal, new(error.Re.Select(c => c.IsZero ? c : c * above / below + 1).ToArray(), error.Im, Big.One));
            }

            /// <summary>1 over a number that is not 0.</summary>
            internal Polynomial Inverse()
                // d/(a + b i) = d (a - b i)/(a^2 + b^2)
                => new(new[] { Re[0] * denominator }, new[] { -Im[0] * denominator }, Re[0] * Re[0] + Im[0] * Im[0]);

            /// <summary>
            /// The shortest whole multiple of the polynomial over its leading coefficient. It has the same roots, and its leading coefficient is above 0.
            /// </summary>
            private Polynomial Normal()
            {
                if (IsZero)
                    return this;
                var (a, b) = (Re[Degree], Im[Degree]);
                var (re, im) = (new Big[Degree + 1], new Big[Degree + 1]);
                var common = Big.Zero;
                for (var k = 0; k <= Degree; k++)
                {
                    (re[k], im[k]) = (Re[k] * a + Im[k] * b, Im[k] * a - Re[k] * b);
                    common = Big.GreatestCommonDivisor(Big.GreatestCommonDivisor(common, re[k]), im[k]);
                }
                return new(re.Select(c => c / common).ToArray(), im.Select(c => c / common).ToArray(), Big.One);
            }

            /// <summary>
            /// The quotient and the remainder, both times whole numbers above 0. The divisor is <see cref="Normal"/>.
            /// </summary>
            private (Polynomial Quotient, Polynomial Remainder) Over(Polynomial divisor)
            {
                var (re, im) = ((Big[])Re.Clone(), (Big[])Im.Clone());
                var length = Math.Max(1, Degree - divisor.Degree + 1);
                var (quotientRe, quotientIm) = (new Big[length], new Big[length]);
                var leading = divisor.Re[divisor.Degree];
                for (var power = Degree - divisor.Degree; power >= 0; power--)
                {
                    var (a, b) = (re[power + divisor.Degree], im[power + divisor.Degree]);
                    if (a.IsZero && b.IsZero)
                        continue;
                    for (var k = 0; k < length; k++)
                        (quotientRe[k], quotientIm[k]) = (quotientRe[k] * leading, quotientIm[k] * leading);
                    (quotientRe[power], quotientIm[power]) = (a, b);
                    for (var k = 0; k < re.Length; k++)
                        (re[k], im[k]) = (re[k] * leading, im[k] * leading);
                    for (var k = 0; k <= divisor.Degree; k++)
                    {
                        re[power + k] -= a * divisor.Re[k] - b * divisor.Im[k];
                        im[power + k] -= a * divisor.Im[k] + b * divisor.Re[k];
                    }
                }
                return (new(quotientRe, quotientIm, Big.One), new(re, im, Big.One));
            }

            private static Polynomial Gcd(Polynomial a, Polynomial b)
            {
                (a, b) = (a.Normal(), b.Normal());
                while (!b.IsZero)
                    (a, b) = (b, a.Degree < b.Degree ? a : a.Over(b).Remainder.Normal());
                return a;
            }

            private Polynomial Derivative()
                => Degree == 0 ? new(new[] { Big.Zero }, new[] { Big.Zero }, Big.One)
                    : new(Re.Skip(1).Select((c, k) => c * (k + 1)).ToArray(), Im.Skip(1).Select((c, k) => c * (k + 1)).ToArray(), Big.One);

            /// <summary><c>p / gcd(p, p')</c>: it has each root of <c>p</c> once. In whole numbers, with the leading one above 0.</summary>
            internal Polynomial WithoutRepeatedRoots() => Over(Gcd(this, Derivative())).Quotient.Normal();

            /// <summary>
            /// How many real roots there are. At a real number the polynomials with the real and with the imaginary parts
            /// of the coefficients are both real, so a real root is one of both, and of their common divisor.
            /// </summary>
            internal int RealRootCount()
            {
                var none = Re.Select(_ => Big.Zero).ToArray();
                var both = Gcd(new(Re, none, Big.One), new(Im, none, Big.One));
                return RationalPolynomial.Create(both.Re.Select(c => ERational.FromEInteger(ToEInteger(c))).ToList()).DistinctRealRootCount() ?? 0;
            }

            /// <summary><c>p(i y)</c>, whose real roots are the roots <c>i y</c> of <c>p</c>.</summary>
            internal Polynomial OnTheImaginaryAxis()
            {
                var (re, im) = (new Big[Degree + 1], new Big[Degree + 1]);
                for (var k = 0; k <= Degree; k++)
                    (re[k], im[k]) = (k % 4) switch { 0 => (Re[k], Im[k]), 1 => (-Im[k], Re[k]), 2 => (-Re[k], -Im[k]), _ => (Im[k], -Re[k]) };
                return new(re, im, Big.One);
            }

            /// <summary>The value at <c>(re + im i) / scale</c>, times <c>scale^n</c>: exact.</summary>
            internal (Big Re, Big Im) At(Big re, Big im, Big scale)
            {
                var (a, b) = (Re[Degree], Im[Degree]);
                var power = Big.One;
                for (var k = Degree - 1; k >= 0; k--)
                {
                    power *= scale;
                    (a, b) = (a * re - b * im + Re[k] * power, a * im + b * re + Im[k] * power);
                }
                return (a, b);
            }
        }

        // ---- all roots

        /// <summary>
        /// All roots of a polynomial without repeated ones, of which so many are real and so many imaginary, or
        /// <see langword="null"/> where more digits are needed than <see cref="MostBits"/>.
        /// </summary>
        private static List<Disc>? All(Polynomial polynomial, int real, int imaginary)
        {
            var digits = MathS.Settings.DecimalPrecisionContext.Value.WithUnlimitedExponents();
            var wanted = (int)(digits.Precision.ToInt32Checked() * 3.33) + 12;
            var points = FirstPoints(polynomial);
            var bits = FirstBits;
            for (var next = Math.Max(FirstBits, 2 * wanted); next <= MostBits; next *= 2)
            {
                points = points.Select(point => (point.Re << (next - bits), point.Im << (next - bits))).ToArray();
                bits = next;
                Iterate(polynomial, points, bits);
                if (Radii(polynomial, points, bits) is not { } radii)
                    continue;
                // A disc with a real root touches the real axis, and each has one root. So if as many touch it as there are real roots, these are real.
                // The same holds for the imaginary axis.
                var onReal = Touching(point => point.Im);
                var onImaginary = Touching(point => point.Re);
                if (onReal.Count(on => on) != real || onImaginary.Count(on => on) != imaginary)
                    continue;
                var precise = true;
                for (var index = 0; index < points.Length && precise; index++)
                    precise = (onReal[index] || IsPrecise(points[index].Im, radii[index])) && (onImaginary[index] || IsPrecise(points[index].Re, radii[index]));
                if (precise)
                    return points.Select((point, index) => Written(point, radii[index], onImaginary[index], onReal[index])).ToList();

                // The radii have as many bits again after the point.
                List<bool> Touching(Func<(Big Re, Big Im), Big> part) => points.Select((point, index) => Big.Abs(part(point)) << bits <= radii[index]).ToList();
                bool IsPrecise(Big part, Big radius) => radius << wanted <= Big.Abs(part) << bits;
            }
            return null;

            Disc Written((Big Re, Big Im) point, Big radius, bool onImaginary, bool onReal)
            {
                // The leading coefficient a times a root is a whole number, or has whole parts, if the root is rational. The nearest one
                // can be another root, as 0 is for the root 0.1038 of x (x^3 + 6 x^2 + 9 x - 1). In the disc there is only this one.
                var leading = polynomial.Re[polynomial.Degree];
                var (n, m) = (Nearest(point.Re * leading), Nearest(point.Im * leading));
                var (offRe, offIm) = ((n << bits) - point.Re * leading, (m << bits) - point.Im * leading);
                if ((offRe * offRe + offIm * offIm) << (2 * bits) <= radius * radius * leading * leading
                    && polynomial.At(n, m, leading) is { Re.IsZero: true, Im.IsZero: true })
                {
                    var (exactRe, exactIm) = (Fraction(n, leading), Fraction(m, leading));
                    return new(Complex.FromExactParts(exactRe, exactIm), Rounded(exactRe), Rounded(exactIm));
                }
                var (x, y) = (onImaginary ? EDecimal.Zero : Decimal(point.Re), onReal ? EDecimal.Zero : Decimal(point.Im));
                // No fraction that is near it: it is not one.
                return new(Complex.CreateAtScalesNotOntoARational(x, y, EDecimal.Zero, EDecimal.Zero), x, y);
            }

            Big Nearest(Big value) => (value + (Big.One << (bits - 1))) >> bits;
            static ERational Fraction(Big numerator, Big denominator) => ERational.Create(ToEInteger(numerator), ToEInteger(denominator));
            EDecimal Rounded(ERational value) => EDecimal.FromEInteger(value.Numerator).Divide(EDecimal.FromEInteger(value.Denominator), digits);
            EDecimal Decimal(Big value) => EDecimal.FromEInteger(ToEInteger(value)).Divide(EDecimal.FromEInteger(EInteger.One.ShiftLeft(bits)), digits);
        }

        /// <summary>
        /// All roots of a polynomial that has different ones only and numbers in it that are known within a bound, or <see langword="null"/> where this is not shown.
        /// </summary>
        private static List<Disc>? AllWithinABound(Entity equation, Variable x, bool realOnly)
        {
            var digits = MathS.Settings.DecimalPrecisionContext.Value.WithUnlimitedExponents();
            var wanted = (int)(digits.Precision.ToInt32Checked() * 3.33) + 12;
            for (var bits = Math.Max(FirstBits, 2 * wanted); bits <= MostBitsWithinABound; bits *= 2)
            {
                if (ReadWithinABound(equation, x, bits) is not { Value.Degree: >= 1 } read || read.Error.Degree > read.Value.Degree || realOnly && !read.IsReal)
                    return null;
                var (polynomial, error) = read.Value.NormalWith(read.Error);
                var points = FirstPoints(polynomial).Select(point => (Re: point.Re << (bits - FirstBits), Im: point.Im << (bits - FirstBits))).ToArray();
                Iterate(polynomial, points, bits);
                if (read.IsReal)
                    for (var index = 0; index < points.Length; index++)
                        if (Big.Abs(points[index].Im) >> (bits / 2) == Big.Zero)
                            points[index].Im = Big.Zero;
                if (Radii(polynomial, points, bits, error) is not { } radii)
                    continue;
                var discs = new List<Disc>();
                for (var index = 0; index < points.Length; index++)
                {
                    var (point, radius) = (points[index], radii[index]);
                    var (onReal, onImaginary) = (Big.Abs(point.Im) << bits <= radius, Big.Abs(point.Re) << bits <= radius);
                    // One that touches the real axis beside its point can have a root that is not real, and its mirror image is in another.
                    if (onReal && read.IsReal && !point.Im.IsZero || !IsPrecise(point.Re) && !onImaginary || !IsPrecise(point.Im) && !onReal || radius << wanted > Big.One << (2 * bits))
                        break;
                    // A disc with 0 in it: 0 where that is a root, and otherwise a smaller number, for which there are too few bits.
                    if (onReal && onImaginary && !IsRoot(Integer.Zero))
                        break;
                    discs.Add(Written(onImaginary ? Big.Zero : point.Re, onReal ? Big.Zero : point.Im));
                    bool IsPrecise(Big part) => radius << wanted <= Big.Abs(part) << bits;
                }
                if (discs.Count == points.Length)
                    return discs;

                Disc Written(Big re, Big im)
                {
                    // A fraction with a small denominator is tried in the equation.
                    for (var below = 1; below <= 12; below++)
                    {
                        var (n, m) = (Nearest(re * below), Nearest(im * below));
                        if (Big.Abs((n << bits) - re * below) >> (bits / 2) != Big.Zero || Big.Abs((m << bits) - im * below) >> (bits / 2) != Big.Zero)
                            continue;
                        var (exactRe, exactIm) = (ERational.Create(ToEInteger(n), EInteger.FromInt32(below)), ERational.Create(ToEInteger(m), EInteger.FromInt32(below)));
                        var exact = Complex.FromExactParts(exactRe, exactIm);
                        if (IsRoot(exact))
                            return new(exact, exactRe.ToEDecimal(digits), exactIm.ToEDecimal(digits));
                        break;
                    }
                    var (a, b) = (Decimal(re), Decimal(im));
                    return new(Complex.CreateAtScalesNotOntoARational(a, b, EDecimal.Zero, EDecimal.Zero), a, b);
                }
                bool IsRoot(Complex number) => equation.Substitute(x, number) is var value && value.InnerSimplified is Complex { IsZero: true } && !Entity.RestsOnARounding(value);
                Big Nearest(Big value) => (value + (Big.One << (bits - 1))) >> bits;
                EDecimal Decimal(Big value) => EDecimal.FromEInteger(ToEInteger(value)).Divide(EDecimal.FromEInteger(EInteger.One.ShiftLeft(bits)), digits);
            }
            return null;
        }

        /// <summary>
        /// The radius <c>n |w_i|</c> of the disc around each point, rounded up, with twice as many bits after the point as the points have;
        /// or <see langword="null"/> where two discs meet. It is one for each polynomial whose coefficients are as far from these as those of
        /// <paramref name="error"/> at most.
        /// </summary>
        private static Big[]? Radii(Polynomial polynomial, (Big Re, Big Im)[] points, int bits, Polynomial? error = null)
        {
            var n = points.Length;
            var radii = new Big[n];
            for (var i = 0; i < n; i++)
            {
                // s(z_i) times 2^(n bits), and a prod (z_i - z_j) times 2^((n - 1) bits)
                var (a, b) = polynomial.At(points[i].Re, points[i].Im, Big.One << bits);
                var (c, d) = (polynomial.Re[n], Big.Zero);
                var size = a * a + b * b;
                if (error is not null)
                {
                    // |s(z)| and the sum of the errors times |z|^k; and the least the leading coefficient can be.
                    var most = Root(size + 1) + 1 + (error.At(Big.Abs(points[i].Re) + Big.Abs(points[i].Im), Big.Zero, Big.One << bits).Re << ((n - error.Degree) * bits));
                    size = most * most;
                    if (error.Degree == n)
                        c -= error.Re[n];
                    if (c.Sign <= 0)
                        return null;
                }
                for (var j = 0; j < n; j++)
                    if (j != i)
                    {
                        var (u, v) = (points[i].Re - points[j].Re, points[i].Im - points[j].Im);
                        (c, d) = (c * u - d * v, c * v + d * u);
                    }
                var below = c * c + d * d;
                if (below.IsZero)
                    return null;
                // The square of n |w_i| 2^(2 bits), where w_i 2^bits is the quotient of the two numbers.
                radii[i] = Root(((size * n * n) << (2 * bits)) / below + 1) + 1;
            }
            for (var i = 0; i < n; i++)
                for (var j = 0; j < i; j++)
                {
                    var (u, v, sum) = (points[i].Re - points[j].Re, points[i].Im - points[j].Im, radii[i] + radii[j]);
                    if ((u * u + v * v) << (2 * bits) <= sum * sum)
                        return null;
                }
            return radii;
        }

        /// <summary>The whole part of the square root.</summary>
        private static Big Root(Big value)
        {
            var root = Big.One << (Bits(value) / 2 + 1);
            while (true)
            {
                var next = (root + value / root) >> 1;
                if (next >= root)
                    return root;
                root = next;
            }
        }

        /// <summary>
        /// The method of Ehrlich and Aberth: <c>z - w/(1 - w sum 1/(z - z_j))</c> for <c>w = p(z)/p'(z)</c>. What it gives is checked by <see cref="Radii"/>.
        /// </summary>
        private static void Iterate(Polynomial polynomial, (Big Re, Big Im)[] points, int bits)
        {
            var n = points.Length;
            var leading = polynomial.Re[n];
            var re = polynomial.Re.Select(c => (c << bits) / leading).ToArray();
            var im = polynomial.Im.Select(c => (c << bits) / leading).ToArray();
            var one = Big.One << bits;
            Big? least = null;
            var worse = 0;
            for (var sweep = 0; sweep < 40 + 4 * n && worse < 4; sweep++)
            {
                var largest = Big.Zero;
                for (var i = 0; i < n; i++)
                {
                    var (x, y) = points[i];
                    var (value, slope) = ((Re: one, Im: Big.Zero), (Re: Big.Zero, Im: Big.Zero));
                    for (var k = n - 1; k >= 0; k--)
                    {
                        slope = (((slope.Re * x - slope.Im * y) >> bits) + value.Re, ((slope.Re * y + slope.Im * x) >> bits) + value.Im);
                        value = (((value.Re * x - value.Im * y) >> bits) + re[k], ((value.Re * y + value.Im * x) >> bits) + im[k]);
                    }
                    var (a, b) = Over(value, slope);
                    var sum = (Re: Big.Zero, Im: Big.Zero);
                    for (var j = 0; j < n; j++)
                        if (j != i)
                        {
                            var (c, d) = Over((one, Big.Zero), (x - points[j].Re, y - points[j].Im));
                            sum = (sum.Re + c, sum.Im + d);
                        }
                    var step = Over((a, b), (one - ((a * sum.Re - b * sum.Im) >> bits), -((a * sum.Im + b * sum.Re) >> bits)));
                    points[i] = (x - step.Re, y - step.Im);
                    largest = Big.Max(largest, Big.Max(Big.Abs(step.Re), Big.Abs(step.Im)));
                }
                if (largest <= 2)
                    return;
                // Once the steps are short and no longer get shorter, only rounding is left.
                if (least is { } before && largest >= before)
                    worse += largest << (bits / 4) < one ? 1 : 0;
                else
                    (least, worse) = (largest, 0);
            }

            (Big Re, Big Im) Over((Big Re, Big Im) above, (Big Re, Big Im) below)
            {
                var size = below.Re * below.Re + below.Im * below.Im;
                // Two points that are the same, or a slope of 0: a small step in some direction.
                return size.IsZero ? (one >> 3, one >> 4)
                    : (((above.Re * below.Re + above.Im * below.Im) << bits) / size, ((above.Im * below.Re - above.Re * below.Im) << bits) / size);
            }
        }

        /// <summary>
        /// Points about as far from 0 as the roots, with <see cref="FirstBits"/> bits after the point, by Newton's polygon: for a side of the upper hull of the points <c>(k, ln |a_k|)</c> from
        /// <c>k</c> to <c>m</c>, there are about <c>m - k</c> roots of the size <c>|a_k / a_m|^(1/(m - k))</c>.
        /// </summary>
        private static (Big Re, Big Im)[] FirstPoints(Polynomial polynomial)
        {
            var sizes = polynomial.Re.Zip(polynomial.Im, (a, b) => a.IsZero && b.IsZero ? double.NegativeInfinity : Big.Log(Big.Abs(a) + Big.Abs(b))).ToArray();
            var points = new List<(Big, Big)>();
            var k = 0;
            // A root 0 has a point of its own.
            while (double.IsNegativeInfinity(sizes[k]))
            {
                points.Add((Big.Zero, Big.Zero));
                k++;
            }
            while (k < polynomial.Degree)
            {
                var m = Enumerable.Range(k + 1, polynomial.Degree - k).OrderByDescending(j => (sizes[j] - sizes[k]) / (j - k)).ThenByDescending(j => j).First();
                var size = Math.Exp(Math.Min(300, Math.Max(-300, (sizes[k] - sizes[m]) / (m - k)))) * Math.Pow(2, FirstBits);
                for (var j = 0; j < m - k; j++)
                {
                    var angle = 2 * Math.PI * j / (m - k) + 0.7 + k;
                    points.Add((new Big(size * Math.Cos(angle)), new Big(size * Math.Sin(angle))));
                }
                k = m;
            }
            return points.ToArray();
        }
    }
}
