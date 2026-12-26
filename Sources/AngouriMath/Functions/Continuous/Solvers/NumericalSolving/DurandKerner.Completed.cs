//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Generic;
using System.Linq;
using PeterO.Numbers;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra.NumericalSolving
{
    // All the roots of a polynomial for which the iteration at the working precision gives none, or not each as it is: with more
    // digits, with the root 0 divided out, and with a part of a root that is rounding made 0. Up to a degree and an amount of
    // work, and where it gives nothing the iteration is asked as it is without this. See CompletedRoots for what is believed.
    internal static partial class DurandKerner
    {
        /// <summary>
        /// The most digits carried beyond the working precision, where the steps come to rest above the tolerance
        /// with <see cref="GuardDigits"/>.
        /// </summary>
        /// <remarks>
        /// A step is <c>p(z) / prod (z - z_j)</c>, and near a root <c>p(z)</c> is what is left of terms that cancel, so it
        /// is known to the digits carried less those that cancel, and is then divided by a product of distances that is
        /// small where roots are close together. For <c>((((4 - x)^2 - x)^2 - x)^2 - x)^2 - x</c>, of degree 16 with
        /// sixteen real roots between 2 and 7.3, the steps came to rest at <c>1.7 10^-99</c> with ten digits beyond the
        /// hundred, above the <c>1.7 10^-102</c> asked for, and the thousand sweeps ended with no answer.
        /// </remarks>
        private const int MostGuardDigits = 640;

        /// <summary>
        /// How many sweeps in a row may leave the largest step no smaller than it has been, once it is below
        /// <see cref="Effort.Near"/>, before the steps are taken to have come to rest. Close to simple roots the step is
        /// squared at every sweep, and near a repeated root it is still a fixed part smaller, so a step that does not shrink
        /// there is the rounding of the values it is made of.
        /// </summary>
        private const int SweepsAtRest = 3;

        /// <summary>The highest degree of a polynomial that is completed, or read as it is written.</summary>
        internal const int MostCompletedDegree = 40;

        /// <summary>
        /// The most work spent on completing one polynomial, a sweep being the square of the degree times the digits carried:
        /// 80 sweeps at degree 40 with 110 digits, and 500 at degree 16.
        /// </summary>
        private const long MostWork = 14_000_000;

        /// <summary>The least working precision at which a part of a root is made 0 for being rounding.</summary>
        private const int LeastDigitsForAnAxis = 30;

        /// <summary>What an iteration may still spend, and where it came to rest.</summary>
        private sealed class Effort
        {
            private long left = MostWork;

            /// <summary>Below which a step that no longer shrinks is at rest.</summary>
            internal EDecimal Near = EDecimal.Zero;

            /// <summary>The least step of an iteration that came to rest above its tolerance; otherwise <see langword="null"/>.</summary>
            internal EDecimal? Rest;

            internal bool Spend(long work) => (left -= work) >= 0;
        }

        /// <summary>
        /// The roots of the polynomial whose coefficients, lowest power first, <paramref name="coefficients"/> gives to a
        /// number of digits, the parts of them and the imaginary ones <see langword="null"/> where they are real; all of them,
        /// or <see langword="null"/>. <paramref name="completed"/> says that they are not those the iteration gives without
        /// this, and <paramref name="clustered"/>, with no roots, that it gives none either, for a cluster.
        /// </summary>
        /// <remarks>
        /// Where the constant term is 0, exactly, so is a root. The iteration has no scale to settle that one to, and gave
        /// <c>2.7 10^-1313</c> for it, at which each term of the polynomial is as small as the next: that is read as no root.
        /// </remarks>
        private static IReadOnlyList<Complex>? Completed(Func<int, (EDecimal[] Real, EDecimal[]? Imaginary)?> coefficients, EContext context,
            int separationDigits, bool exact, out bool clustered, out bool completed)
        {
            (clustered, completed) = (false, false);
            var digits = context.Precision.ToInt32Checked();
            if (!CompletedRoots.AreAsked || coefficients(digits) is not var (real, imaginary) || real.Length - 1 > MostCompletedDegree)
                return null;
            var zeros = ZerosOf(real, imaginary);
            var effort = new Effort();
            var roots = new List<Complex>();
            if (zeros < real.Length - 1)
            {
                if (CompletedScaled(WithoutZeros, context, separationDigits, exact, effort, out clustered, out completed) is not { } others)
                {
                    clustered &= !completed && zeros == 0;
                    completed = false;
                    return null;
                }
                foreach (var root in others)
                {
                    var (re, im) = (root.RealPart.EDecimal, root.ImaginaryPart.EDecimal);
                    if (IsFarBelow(re, im) || IsFarBelow(im, re))
                    {
                        if (digits >= LeastDigitsForAnAxis && OnAnAxis(WithoutZeros, re, im, context, effort) is var (onRe, onIm))
                        {
                            completed |= onRe.CompareTo(re) != 0 || onIm.CompareTo(im) != 0;
                            roots.Add(AsARoot(onRe, onIm));
                            continue;
                        }
                        if (completed || zeros > 0)
                        {
                            completed = false;
                            return null;
                        }
                    }
                    roots.Add(root);
                }
            }
            if (zeros > 0)
            {
                roots.Add(Integer.Zero);
                completed = true;
            }
            return roots;

            // The coefficients of the polynomial divided by the power of its variable that it has as a factor.
            (EDecimal[] Real, EDecimal[]? Imaginary)? WithoutZeros(int precision)
                => coefficients(precision) is not var (re, im) || ZerosOf(re, im) != zeros ? null
                   : zeros == 0 ? (re, im) : (re.Skip(zeros).ToArray(), im?.Skip(zeros).ToArray());

            static int ZerosOf(EDecimal[] re, EDecimal[]? im)
            {
                var zeros = 0;
                while (zeros < re.Length - 1 && re[zeros].IsZero && (im is null || im[zeros].IsZero))
                    zeros++;
                return zeros;
            }

            bool IsFarBelow(EDecimal part, EDecimal other)
                => !part.IsZero && part.Abs().CompareTo(other.Abs().ScaleByPowerOfTen(-(digits / 2))) < 0;
        }

        /// <summary>
        /// Whether one of <paramref name="monomials"/> evaluates to 0 without being shown to be 0: it can be another number
        /// below the digits, and then the polynomial has another degree, or not the root 0.
        /// </summary>
        private static bool HoldsAZeroNotShownToBeOne(Dictionary<EInteger, Entity> monomials)
            => monomials.Values.Any(static coefficient => coefficient.EvalNumerical() is Complex { IsZero: true }
                && !(coefficient.InnerSimplified is Integer { IsZero: true } && !Entity.RestsOnARounding(coefficient)));

        /// <summary><see cref="CompletedOfUnitSize"/> of a polynomial whose roots are of any size, as <see cref="Roots(EDecimal[], EDecimal[], EContext, int, ValueTuple{EDecimal[], EDecimal[], EContext}?, ref bool)"/> scales them.</summary>
        private static IReadOnlyList<Complex>? CompletedScaled(Func<int, (EDecimal[] Real, EDecimal[]? Imaginary)?> coefficients, EContext context,
            int separationDigits, bool exact, Effort effort, out bool clustered, out bool completed)
        {
            (clustered, completed) = (false, false);
            if (coefficients(context.Precision.ToInt32Checked()) is not var (real, imaginary))
                return null;
            var exponent = ExponentOfTheRoots(real, imaginary);
            if (exponent == 0)
                return CompletedOfUnitSize(coefficients, context, separationDigits, exact, effort, out clustered, out completed);
            // p(10^e w) has the coefficients c_k 10^(e k).
            EDecimal[]? Scaled(EDecimal[]? coefficients)
            {
                if (coefficients is null)
                    return null;
                var scaled = new EDecimal[coefficients.Length];
                for (var k = 0; k < coefficients.Length; k++)
                    scaled[k] = coefficients[k].ScaleByPowerOfTen(EInteger.FromInt64(exponent * k));
                return scaled;
            }
            if (CompletedOfUnitSize(precision => coefficients(precision) is var (re, im) ? (Scaled(re)!, Scaled(im)) : null,
                    context, separationDigits, exact, effort, out clustered, out completed) is not { } roots)
                return null;
            var power = EInteger.FromInt64(exponent);
            var back = new List<Complex>(roots.Count);
            foreach (var root in roots)
                back.Add(AsARoot(
                    root.RealPart.EDecimal.ScaleByPowerOfTen(power).RoundToPrecision(context),
                    root.ImaginaryPart.EDecimal.ScaleByPowerOfTen(power).RoundToPrecision(context)));
            return back;
        }

        /// <summary>
        /// The roots of the polynomial, of about unit size, each approximation at least <c>10^-separationDigits</c> from the
        /// others, as <see cref="RootsOfUnitSize"/> gives them; and where the steps come to rest above the tolerance, with as many
        /// digits more as they did, from there. <see langword="null"/> where they are not settled within the
        /// <paramref name="effort"/>, or not that far apart, which is <paramref name="clustered"/>. Where the coefficients are not
        /// <paramref name="exact"/>, the roots are settled with them to twice the precision as well, and where one moved by more
        /// than half the working digits it is one of a cluster too. <paramref name="completed"/> says that it is not what
        /// <see cref="RootsOfUnitSize"/> gives.
        /// </summary>
        private static IReadOnlyList<Complex>? CompletedOfUnitSize(Func<int, (EDecimal[] Real, EDecimal[]? Imaginary)?> coefficients, EContext context,
            int separationDigits, bool exact, Effort effort, out bool clustered, out bool completed)
        {
            (clustered, completed) = (false, false);
            var digits = context.Precision.ToInt32Checked();
            if (coefficients(digits) is not var (real, imaginary))
                return null;
            var degree = real.Length - 1;
            var work = context.WithPrecision(digits + GuardDigits);
            var (monic, monicIm) = Monic(real, imaginary, work);

            // The start, the digits and the separation are those of RootsOfUnitSize, until the steps come to rest.
            var radius = EDecimal.One;
            for (var i = 0; i < degree; i++)
                radius = EDecimal.Max(radius, EDecimal.One.Add(Size(monic[i], monicIm?[i] ?? EDecimal.Zero), work));
            var r = radius.ToDouble();
            // Far outside the roots a step takes a degree-th of the way in, so a circle of radius r is some n ln(r) sweeps
            // from them, and Cauchy's bound grows with the coefficients: those of a polynomial of degree 64 with its roots
            // near 1 reach 10^18, which is past the sweeps there are. Fujiwara's bound is within a factor of 2 n of the
            // farthest root, so its circle is the one where the other was not enough, or cannot be.
            var closer = Math.Min(r, Math.Pow(10, Log10OfTheBound(real, imaginary)));
            var re = new EDecimal[degree];
            var im = new EDecimal[degree];
            void StartFrom(double circle)
            {
                for (var i = 0; i < degree; i++)
                {
                    var angle = 2 * Math.PI * i / degree + 0.4;
                    re[i] = EDecimal.FromDouble(circle * Math.Cos(angle));
                    im[i] = EDecimal.FromDouble(circle * Math.Sin(angle));
                }
            }
            var start = SettledInDoubles(monic, monicIm, r);
            completed = start is null;
            start ??= SettledInDoubles(monic, monicIm, closer, evenAtRest: true);
            if (start is not null)
                for (var i = 0; i < degree; i++)
                    (re[i], im[i]) = (EDecimal.FromDouble(start[i].Real), EDecimal.FromDouble(start[i].Imaginary));
            else
                StartFrom(degree * Math.Log(r) > MaxSweeps / 2 ? closer : r);

            var separation = EDecimal.Create(EInteger.One, EInteger.FromInt32(-separationDigits));
            effort.Near = radius.ScaleByPowerOfTen(-Math.Min(20, digits / 4));
            for (var guard = GuardDigits; ;)
            {
                var ended = Settle(monic, monicIm, re, im, Tolerance(digits), separation, work, effort);
                if (ended is Settling.Settled && !exact)
                {
                    if (coefficients(guard == GuardDigits ? 2 * digits : 2 * digits + guard) is not var (finerReal, finerImaginary))
                        return null;
                    // Settled again from where they are with the coefficients to the finer precision,
                    // each approximation goes on to the root it is nearest; a simple root's moves by
                    // about the error of the coarser coefficients, and one of a cluster's by far more.
                    var finerWork = context.WithPrecision(2 * digits + guard);
                    var (finerMonic, finerMonicIm) = Monic(finerReal, finerImaginary, finerWork);
                    var finerRe = (EDecimal[])re.Clone();
                    var finerIm = (EDecimal[])im.Clone();
                    ended = Settle(finerMonic, finerMonicIm, finerRe, finerIm, Tolerance(2 * digits), separation, finerWork, effort);
                    if (ended is Settling.Settled)
                    {
                        var moved = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(digits / 2))).Multiply(radius, work);
                        for (var i = 0; i < degree; i++)
                            if (finerRe[i].Subtract(re[i], finerWork).Abs().Add(finerIm[i].Subtract(im[i], finerWork).Abs(), finerWork).CompareTo(moved) > 0)
                            {
                                clustered = true;
                                return null;
                            }
                        (re, im) = (finerRe, finerIm);
                    }
                    else if (effort.Rest is not null)
                        effort.Rest = effort.Rest.Multiply(EDecimal.Create(EInteger.One, EInteger.FromInt32(digits)), work);
                }
                if (ended is Settling.Settled)
                    break;
                clustered = ended is Settling.Clustered;
                if (clustered || guard >= MostGuardDigits || !effort.Spend(0))
                    return null;
                completed = true;
                // As many digits more as the steps came to rest above the tolerance, from where they did.
                if (effort.Rest is { } rest)
                    guard = (int)Math.Min(MostGuardDigits, guard + GuardDigits + Math.Ceiling(Log10OfModulus(rest) - Log10OfModulus(Tolerance(digits))));
                else
                {
                    guard = Math.Min(MostGuardDigits, 4 * guard);
                    StartFrom(closer);
                }
                if (coefficients(digits + guard) is not var (carried, carriedImaginary))
                    return null;
                effort.Rest = null;
                work = context.WithPrecision(digits + guard);
                (monic, monicIm) = Monic(carried, carriedImaginary, work);
            }

            // Below which a step is one of rounding, to that many digits.
            EDecimal Tolerance(int digits) => EDecimal.Create(EInteger.One, EInteger.FromInt32(-(digits + 2))).Multiply(radius, work);

            var half = separation.Divide(EDecimal.FromInt32(2), work);
            var roots = new List<Complex>(degree);
            for (var i = 0; i < degree; i++)
            {
                // Only real coefficients pair a non-real root with its conjugate.
                var (rootRe, rootIm) = (re[i], imaginary is null && im[i].Abs().CompareTo(half) < 0 ? EDecimal.Zero : im[i]);
                roots.Add(AsARoot(rootRe.RoundToPrecision(context), rootIm.RoundToPrecision(context)));
            }
            return roots;
        }

        /// <summary>
        /// The root <paramref name="a"/> + i <paramref name="b"/>, of which one part is far below the other, with that part 0
        /// where it is less than the error of the root when the coefficients are known to four times the digits;
        /// <see langword="null"/> where that is not decided.
        /// </summary>
        /// <remarks>
        /// <c>1 + 1.2 10^-220 i</c>, which is 1, was no root over the reals. The error is that of <c>p(z)</c>,
        /// <c>10^-precision</c> of the size of its terms, over <c>p'(z)</c>. A part that is above it, as of <c>1 + 10^-40 i</c>,
        /// stays.
        /// </remarks>
        private static (EDecimal Re, EDecimal Im)? OnAnAxis(Func<int, (EDecimal[] Real, EDecimal[]? Imaginary)?> coefficients, EDecimal a, EDecimal b, EContext context, Effort effort)
        {
            var digits = context.Precision.ToInt32Checked();
            if (coefficients(4 * digits) is not var (real, imaginary))
                return null;
            var degree = real.Length - 1;
            var precise = context.WithPrecision(4 * digits);
            var (zRe, zIm) = (a, b);
            for (var step = 0; step < 10 && effort.Spend(8L * degree * digits); step++)
            {
                var (pRe, pIm, dRe, dIm, size) = (EDecimal.Zero, EDecimal.Zero, EDecimal.Zero, EDecimal.Zero, EDecimal.Zero);
                var modulus = Size(zRe, zIm).RoundToPrecision(EContext.ForPrecision(20));
                for (var k = degree; k >= 0; k--)
                {
                    (dRe, dIm) = Times(dRe, dIm, zRe, zIm, precise);
                    (dRe, dIm) = (dRe.Add(pRe, precise), dIm.Add(pIm, precise));
                    (pRe, pIm) = Times(pRe, pIm, zRe, zIm, precise);
                    (pRe, pIm) = (pRe.Add(real[k], precise), pIm.Add(imaginary?[k] ?? EDecimal.Zero, precise));
                    size = size.Multiply(modulus, precise).Add(Size(real[k], imaginary?[k] ?? EDecimal.Zero), precise);
                }
                if (dRe.IsZero && dIm.IsZero)
                    return null;
                var (stepRe, stepIm) = Over(pRe, pIm, dRe, dIm, precise);
                (zRe, zIm) = (zRe.Subtract(stepRe, precise), zIm.Subtract(stepIm, precise));
                var error = size.Divide(EDecimal.Max(dRe.Abs(), dIm.Abs()), precise).ScaleByPowerOfTen(3 - 4 * digits);
                if (Size(stepRe, stepIm).CompareTo(error) <= 0)
                    return (zRe.Abs().CompareTo(error) <= 0 ? EDecimal.Zero : zRe.RoundToPrecision(context),
                        zIm.Abs().CompareTo(error) <= 0 ? EDecimal.Zero : zIm.RoundToPrecision(context));
            }
            return null;
        }

        /// <summary>
        /// The monomials of <paramref name="polynomial"/> in <paramref name="w"/>, by power, multiplied out over the
        /// rationals with each other constant in it as a name, so that like terms are gathered at each step;
        /// <see langword="null"/> where it is not written with sums, products, whole powers and finite constants alone, or is
        /// past what a <see cref="Functions.MultivariatePolynomial"/> holds, or of a degree past <see cref="MostCompletedDegree"/>.
        /// </summary>
        /// <remarks>
        /// For one with more terms than an expansion may have: that of <c>((((sqrt(2) - x)^2 - x)^2 - x)^2 - x)^2 - x</c> is
        /// refused before like terms are gathered, though gathered they are seventeen, and Newton's method answered 14 of its
        /// 16 roots.
        /// </remarks>
        internal static Dictionary<EInteger, Entity>? MonomialsAsWritten(Entity polynomial, Entity.Variable w)
        {
            var names = new Dictionary<Entity, Entity.Variable>();
            // Asked first, since a constant is evaluated to be named.
            if (!CompletedRoots.AreAsked || WrittenDegree(polynomial, w) is not { } degree || degree > MostCompletedDegree || Named(polynomial) is not { } named)
                return null;
            var indices = new Dictionary<Entity.Variable, int> { [w] = 0 };
            foreach (var name in names.Values)
                indices[name] = indices.Count;
            if (Functions.MultivariatePolynomial.TryParse(named, indices, Functions.MultivariatePolynomial.MaxVariables,
                    Functions.MultivariatePolynomial.MaxIntermediateTerms) is not { } read)
                return null;
            var variables = indices.OrderBy(pair => pair.Value).Select(pair => pair.Key).ToList();
            var monomials = new Dictionary<EInteger, Entity>();
            foreach (var coefficient in read.CoefficientsIn(0))
            {
                var written = coefficient.Value.ToEntity(variables);
                foreach (var name in names)
                    written = written.Substitute(name.Value, name.Key);
                monomials[EInteger.FromInt32(coefficient.Key)] = written;
            }
            return monomials.Count == 0 ? null : monomials;

            Entity? Named(Entity node)
            {
                if (node is Rational || node == w)
                    return node;
                if (!node.ContainsNode(w))
                {
                    if (node.Vars.Count > 0 || node.Evaled is not Complex { IsFinite: true })
                        return null;
                    if (!names.TryGetValue(node, out var name))
                        names[node] = name = Entity.Variable.CreateTemp(names.Values.Append(w));
                    return name;
                }
                return node switch
                {
                    Entity.Sumf(var left, var right) => Named(left) is { } a && Named(right) is { } b ? a + b : null,
                    Entity.Minusf(var left, var right) => Named(left) is { } a && Named(right) is { } b ? a - b : null,
                    Entity.Mulf(var left, var right) => Named(left) is { } a && Named(right) is { } b ? a * b : null,
                    Entity.Divf(var dividend, Rational divisor) => !divisor.IsZero && Named(dividend) is { } a ? a / divisor : null,
                    Entity.Divf(var dividend, var divisor) => !divisor.ContainsNode(w) && Named(dividend) is { } a && Named(1 / divisor) is { } b ? a * b : null,
                    Entity.Powf(var @base, Integer { EInteger.Sign: > 0 } exponent) => Named(@base) is { } a ? a.Pow(exponent) : null,
                    _ => null
                };
            }
        }

        /// <summary>
        /// The degree in <paramref name="w"/> that <paramref name="expression"/> is written with, whether or not its highest
        /// terms cancel, where it is written as a polynomial in <paramref name="w"/> with sums, products and whole powers of it and
        /// quotients by what it is not in; otherwise <see langword="null"/>.
        /// </summary>
        private static long? WrittenDegree(Entity expression, Entity.Variable w)
            => !expression.ContainsNode(w) ? 0 : expression switch
            {
                Entity.Variable => 1,
                Entity.Sumf(var left, var right) => WrittenDegree(left, w) is { } a && WrittenDegree(right, w) is { } b ? Math.Max(a, b) : null,
                Entity.Minusf(var left, var right) => WrittenDegree(left, w) is { } a && WrittenDegree(right, w) is { } b ? Math.Max(a, b) : null,
                Entity.Mulf(var left, var right) => WrittenDegree(left, w) is { } a && WrittenDegree(right, w) is { } b ? a + b : null,
                Entity.Divf(var dividend, var divisor) => divisor.ContainsNode(w) ? null : WrittenDegree(dividend, w),
                Entity.Powf(var @base, Integer { EInteger: { Sign: > 0 } exponent }) when exponent.CompareTo(MostCompletedDegree) <= 0
                    => WrittenDegree(@base, w) is { } a and <= MostCompletedDegree ? a * exponent.ToInt32Checked() : null,
                _ => null
            };
    }
}
