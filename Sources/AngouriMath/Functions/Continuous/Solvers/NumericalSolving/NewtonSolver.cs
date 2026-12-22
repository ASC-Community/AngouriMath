//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using AngouriMath.Extensions;
using AngouriMath.Functions.Algebra.NumericalSolving;
using PeterO.Numbers;

namespace AngouriMath.Functions.Algebra.NumericalSolving
{
    using static Entity.Number;
    using NumericsComplex = System.Numerics.Complex;
    internal static class NewtonSolver
    {
        /// <summary>Performs a grid search with each iteration done by NewtonIter</summary>
        /// <param name="expr">The equation with one variable to be solved</param>
        /// <param name="v">The variable to solve over</param>
        /// <param name="settings">
        /// Some settings regarding how we should perform the Newton solver process
        /// A complex number, thus, if stepCount.Im == 0, no operations will be performed at all. If you
        /// need to iterate over real numbers only, set it to 1, i. e. new Number(your_number, 1)
        /// How many approximations we need to do before we reach the most precise result.
        /// </param>
        internal static HashSet<Complex> SolveNt(Entity expr, Entity.Variable v, MathS.Settings.NewtonSetting settings)
            => Search(expr, v, settings, forTheSolver: false)!;

        /// <summary>
        /// <see cref="SolveNt(Entity, Entity.Variable, MathS.Settings.NewtonSetting)"/> for the
        /// solver's last resort, which answers a set: <see langword="null"/> where the expression
        /// or its derivative holds a node the compiler has no form for, where that method throws
        /// <see cref="Core.Exceptions.UncompilableNodeException"/> -- an unevaluated derivative,
        /// integral or limit binds the variable and has no value at a point -- and where the
        /// roots it finds are not isolated, so that they are samples of a continuum rather than
        /// the set. https://github.com/asc-community/AngouriMath/issues/1603
        /// </summary>
        internal static HashSet<Complex>? TrySolveNt(Entity expr, Entity.Variable v, MathS.Settings.NewtonSetting settings)
            => Search(expr, v, settings, forTheSolver: true);

        private static HashSet<Complex>? Search(Entity expr, Entity.Variable v, MathS.Settings.NewtonSetting settings, bool forTheSolver)
        {
            if (SearchAtOneScale(expr, v, settings, forTheSolver) is not { } found)
                return null;
            // The grid, the steps the iteration settles to and the residual a root is kept by are all in
            // absolute terms, made for roots and values of about unit size. An equation whose numbers are
            // powers of ten far from 1 can have its roots, and its values, at that size instead:
            // 10^20 arcsin(x / 10^20) = x pi / 3 has the roots of arcsin(t) = t pi / 3 times 10^20, which the
            // grid from -10 to 10 does not reach, and was answered with 0 alone. So it is searched once more
            // for each such size of its numbers, in x = 10^e t and divided by the size its values have there,
            // and the roots found are put back. A root found at more than one size is kept once.
            // https://github.com/asc-community/AngouriMath/issues/2643
            foreach (var exponent in ExponentsOfItsNumbers(expr))
            {
                var size = Rational.Create(EInteger.FromInt32(10).Pow(Math.Abs(exponent)));
                Entity scaleOfX = exponent > 0 ? size : 1 / size;
                var inT = expr.Substitute(v, scaleOfX * v);
                if (SizeOfItsValues(inT, v) is { } valueSize)
                    inT = (inT / valueSize).InnerSimplified;
                // A search at another size that cannot be run, or whose points are not isolated, adds nothing; the
                // answer at unit size stands as it was.
                if (SearchAtOneScale(inT, v, settings, forTheSolver) is not { } atThisScale)
                    continue;
                foreach (var t in atThisScale)
                {
                    var root = Complex.Create(t.RealPart.EDecimal.ScaleByPowerOfTen(exponent), t.ImaginaryPart.EDecimal.ScaleByPowerOfTen(exponent));
                    if (!found.Any(known => AreOneRootAtAnySize(known, root)) && HoldsAsWritten(expr, v, root))
                        found.Add(root);
                }
            }
            return found;
        }

        /// <summary>
        /// Whether a root found at another size holds in <paramref name="expr"/> itself: defined there, and leaving a
        /// residual that is no evidence against it beside the terms the equation adds up to.
        /// </summary>
        /// <remarks>
        /// A search at another size is of the equation divided by the size of its values at a few points, and a point
        /// where the equation is small beside that size passes the search's absolute floor without being a root.
        /// <c>(1 + 4 10^30 x)^(1/3) + sqrt(-1 - 10^30 x) = -4</c>, which has no roots, is about <c>10^30</c> in size away
        /// from 0 and <c>5 + i</c> at 0, and 0 came back from the search at <c>10^30</c>. It was then dropped as no root
        /// of the equation, and the search, which had found nothing at unit size, answered <c>{ }</c>, where an empty search
        /// leaves an equation unsolved. So a search at another size adds only roots that hold as the equation is
        /// written, and never makes the answer of the search at unit size empty where it was not.
        /// https://github.com/asc-community/AngouriMath/issues/2643
        /// </remarks>
        private static bool HoldsAsWritten(Entity expr, Entity.Variable v, Complex root)
        {
            var substituted = expr.Substitute(v, root);
            return !AnalyticalSolving.StatementSolver.IsUndefinedExactly(substituted)
                && substituted.Evaled is Complex { IsFinite: true }
                && !AnalyticalSolving.StatementSolver.IsEvidenceAgainst(substituted);
        }

        /// <summary>
        /// The decimal exponents, at least two in size, of the whole and rational numbers in
        /// <paramref name="expr"/>, the largest first and at most <see cref="MostOtherScales"/> of them.
        /// </summary>
        private static List<int> ExponentsOfItsNumbers(Entity expr)
            => expr.InnerSimplified.Nodes.OfType<Rational>()
                .Where(number => !number.ERational.IsZero)
                .Select(number => (int)Math.Round(Math.Log10(Math.Abs(number.ERational.ToDouble()))))
                .Where(exponent => Math.Abs(exponent) >= 2 && Math.Abs(exponent) < 300)
                .Distinct()
                .OrderByDescending(exponent => Math.Abs(exponent)).ThenByDescending(exponent => exponent)
                .Take(MostOtherScales)
                .ToList();

        /// <summary>How many sizes other than 1 an equation is searched at.</summary>
        private const int MostOtherScales = 6;

        /// <summary>
        /// The power of ten nearest the largest value <paramref name="expr"/> takes at a few points of
        /// about unit size, or <see langword="null"/> where it takes none there.
        /// </summary>
        private static Entity? SizeOfItsValues(Entity expr, Entity.Variable v)
        {
            var largest = 0.0;
            foreach (var point in new[] { "0.37", "-0.83", "1.29", "-2.11", "0.61i" })
                if (expr.Substitute(v, point.ToEntity()).Evaled is Complex { IsFinite: true, IsNaN: false } value)
                    largest = Math.Max(largest, value.Abs().EDecimal.ToDouble());
            if (largest == 0 || double.IsInfinity(largest) || double.IsNaN(largest))
                return null;
            var exponent = (int)Math.Round(Math.Log10(largest));
            var power = Rational.Create(EInteger.FromInt32(10).Pow(Math.Abs(exponent)));
            return exponent >= 0 ? power : 1 / power;
        }

        /// <summary>
        /// Whether two roots found at different sizes are one, to a part in 10^9 of the larger, or both 0: relative
        /// at every size, where <see cref="AreTheSameRoot"/> is for roots of one search and absolute below 1.
        /// </summary>
        private static bool AreOneRootAtAnySize(Complex a, Complex b)
        {
            var difference = ((Complex)(a - b)).Abs().EDecimal;
            var size = EDecimal.Max(a.Abs().EDecimal, b.Abs().EDecimal);
            return difference.IsZero || difference.CompareTo(size.Multiply(EDecimal.Create(1, -9))) <= 0;
        }

        /// <summary>The search at the size the settings give, which is unit size by default.</summary>
        private static HashSet<Complex>? SearchAtOneScale(Entity expr, Entity.Variable v, MathS.Settings.NewtonSetting settings, bool forTheSolver)
        {
            // Perform one iteration of searching for a root with Newton-Raphson method
            static Complex NewtonIter(FastExpression f, FastExpression df, NumericsComplex value, int precision)
            {
                var prev = value;

                // Converged means the last step was small beside the point, not only small: near a
                // zero that every term shares, t ^ ln(-2) + t ^ ln(4) at t = 0, the iteration crawls
                // and its steps fall under any fixed tolerance while it is still a fifth of the way
                // from where it stops, and those points came back as roots. So below 1 the step is
                // measured against the point; from 1 up the tolerance is what it always was.
                // https://github.com/asc-community/AngouriMath/issues/2424
                NumericsComplex ChooseGood()
                {
                    var tolerance = (double)MathS.Settings.PrecisionErrorCommon.Value;
                    var scale = Math.Min(1, Math.Max(NumericsComplex.Abs(value), tolerance));
                    return NumericsComplex.Abs(prev - value) > tolerance * scale ? double.NaN : value;
                }

                int minCheckIters = (int)Math.Sqrt(precision);
                for (int i = 0; i < precision; i++)
                {
                    if (i == precision - 1)
                        prev = value;//.Copy();
                    var dfv = df.Substitute(value);
                    if (dfv == 0)
                        return ChooseGood();
                    value -= f.Substitute(value) / dfv;
                    if (i > minCheckIters && prev == value)
                        return value;
                }
                return ChooseGood();
            }
            if (expr.Vars.Single() != v)
                throw new Core.Exceptions.WrongNumberOfArgumentsException($"{nameof(expr)} should only contain {nameof(Entity.Variable)} {nameof(v)}");

            using var _ = MathS.Settings.FloatToRationalIterCount.Set(0);
            var res = new HashSet<Complex>();
            var derivative = WithoutConditions(expr.Differentiate(v).Simplify());
            var function = WithoutConditions(expr.Simplify());
            if (forTheSolver && !(derivative.HasCompiledForm && function.HasCompiledForm))
                return null;
            var df = derivative.Compile(v);
            var f = function.Compile(v);
            void IterateFrom(NumericsComplex start)
            {
                var root = NewtonIter(f, df, start, settings.Precision);
                if (root.IsFinite && f.Call(root.ToNumerics()).ToNumber().Abs() <
                    MathS.Settings.PrecisionErrorCommon.Value)
                    res.Add(root);
            }
            // The shares are worked out by CtxDivide, which rounds to the working precision,
            // rather than by EDecimal's own operator, which has no context and answers NaN
            // whenever the quotient does not terminate in base ten. Only step counts of the
            // form 2^a * 5^b divide exactly, so for 3, 6, 7, 9, 12, 21 and most other values
            // every share but the first came out NaN, and with it every starting point: the
            // grid quietly shrank to the single corner where x and y are both zero. The
            // default of 10 divides exactly, which is why this went unseen -- and why asking
            // for a finer search made the answer worse rather than better. x^3 - 2x gives all
            // three of its roots at 10 steps and only one at 21.
            for (int x = 0; x < settings.StepCount.Re; x++)
                for (int y = 0; y < settings.StepCount.Im; y++)
                {
                    var xShare = CtxDivide((EDecimal)x, settings.StepCount.Re);
                    var yShare = CtxDivide((EDecimal)y, settings.StepCount.Im);
                    var value = Complex.Create(
                        settings.From.Re * xShare + settings.To.Re * (1 - xShare),
                        settings.From.Im * yShare + settings.To.Im * (1 - yShare));
                    IterateFrom(value.ToNumerics());
                }
            foreach (var start in RealSignChanges(f, settings))
                IterateFrom(start);
            // An equation in real numbers has its non-real roots in conjugate pairs, wherever its
            // functions are their own conjugates off their cuts, as the elementary ones are; but
            // the grid can reach one of a pair and not the other. 2^x = x^2 came back with
            // 7.6545 + 11.9537i and without 7.6545 - 11.9537i. So each conjugate is iterated from,
            // and kept, like any other candidate, only where the equation holds there: across a
            // cut the pair can fail to be one. https://github.com/asc-community/AngouriMath/issues/2546
            if (HasOnlyRealNumbers(expr))
                foreach (var root in res.Where(root => !root.ImaginaryPart.IsZero).ToList())
                    IterateFrom(NumericsComplex.Conjugate(root.ToNumerics()));
            // Rounded and collapsed first, then verified: both cut down the duplicates the
            // grid search produces, so there is less to verify, and what gets verified is
            // the values actually handed back.
            var distinct = OnePerRoot(WithoutIterationNoise(res), f);
            distinct.RemoveWhere(root => !Satisfies(expr, v, root));
            // A root the search finds is one of a finite set only where it is isolated. Where the
            // equation holds midway between two of them as well, it holds along the segment, and
            // the points the grid converged to are samples of the solutions and not the set:
            // `abs(x) - x = 0` came back as fifty-one points of [0, 10], and `max(x, 0) = x`, once
            // `max` compiled, did too. The solver leaves such an equation unsolved; asked for by
            // name, the search still returns the points it found.
            // https://github.com/asc-community/AngouriMath/issues/1420
            if (forTheSolver && !AreIsolated(distinct, f))
                return null;
            var unconditioned = WithoutConditions(expr);
            var steps = StepsIn(unconditioned, v);
            var refined = new HashSet<Complex>();
            var unsettled = new List<(Complex Root, Complex CarriedTo)>();
            foreach (var root in distinct)
                if ((steps.Count == 0 ? root : OnItsPiece(unconditioned, v, steps, root)) is { } start
                    && Refined(function, derivative, v, start, out var carriedTo) is { } kept)
                {
                    if (carriedTo is { } to)
                        unsettled.Add((kept, to));
                    else
                        WithTheMostDigits(refined, kept);
                }
            // A root of even multiplicity on the real line is a sign change of the derivative and not of the
            // expression, and the scan above sees only the latter: the grid is left to reach it, and Newton's
            // method from the grid goes to a double root's neighbourhood only if it starts in its basin.
            // sin(arcsin(x/2) + x^2) = -1 touches at 1.8714025198266534, where arcsin(x/2) + x^2 = 3 pi/2, and no
            // point of the grid went there, so over the reals it was answered { }. So each sign change of the
            // derivative along the real line where the expression is within the search's tolerance of 0 is a
            // candidate as well, kept only where the derivative's root it is carried to is a root of the expression.
            // https://github.com/asc-community/AngouriMath/issues/3042
            if (steps.Count == 0)
                foreach (var extremum in RealSignChanges(df, settings))
                    if (f.Call(extremum).ToNumber().Abs() < MathS.Settings.PrecisionErrorCommon.Value
                        && (Complex)extremum.ToNumber() is var candidate
                        && !refined.Any(known => AreTheSameRoot(known, candidate)) && Satisfies(expr, v, candidate)
                        && Refined(function, derivative, v, candidate, out var notSettled, onlyWhereItIsZero: true) is { } touching)
                        WithTheMostDigits(refined, touching);
            // A candidate whose refinement settled at a point where the expression did not read 0 is given to the digits
            // the search found it to, and a double root found in double is off by up to the square root of its precision,
            // far outside the room copies of one root are merged in. Where the steps from it settled at a root another
            // candidate was carried to, or where another such candidate's steps settled, it is a copy of that root and not
            // another: sin(x + sin(x)/2) = 1, in t = e^(i x), has a double root at 0.43513085903670945... + 0.90036722258974714...i,
            // and of the forty candidates around it one was carried by the steps to the root of the derivative there, to
            // 110 digits, where the expression came out 1.9 10^-111 rather than 0; it was answered beside the root as
            // 0.43513088001432 + 0.90036730014279i, 8 10^-8 off. https://github.com/asc-community/AngouriMath/issues/3046
            var settledAt = new List<Complex>();
            foreach (var (root, to) in unsettled)
            {
                if (refined.Any(known => AreTheSameRoot(known, to)) || settledAt.Any(known => AreTheSameRoot(known, to)))
                    continue;
                settledAt.Add(to);
                WithTheMostDigits(refined, root);
            }
            return refined;
        }

        /// <summary>
        /// <paramref name="root"/> added to <paramref name="roots"/>, where none of them is the same root; and where one is,
        /// whichever of the two is given to more digits kept. Candidates the search kept apart, near-copies of a root it
        /// stopped short of, are carried to one root, each to the digits its own last step leaves: <c>(x - 1)^3 (2 + sin(x))
        /// = 10^-12</c> had 1.0000706019963592... three times, at three lengths.
        /// https://github.com/asc-community/AngouriMath/issues/3042
        /// </summary>
        private static void WithTheMostDigits(HashSet<Complex> roots, Complex root)
        {
            if (roots.FirstOrDefault(known => AreTheSameRoot(known, root)) is not { } same)
            {
                roots.Add(root);
                return;
            }
            if (LastPlace(root).CompareTo(LastPlace(same)) < 0)
            {
                roots.Remove(same);
                roots.Add(root);
            }

            // The place of the last digit given, the lower of the two parts' where both are written.
            static EInteger LastPlace(Complex number)
            {
                var (re, im) = (number.RealPart.EDecimal, number.ImaginaryPart.EDecimal);
                if (re.IsZero)
                    return im.Exponent;
                if (im.IsZero)
                    return re.Exponent;
                return re.Exponent.CompareTo(im.Exponent) <= 0 ? re.Exponent : im.Exponent;
            }
        }

        /// <summary>
        /// The significant digits a root the search found in <c>double</c> is given to where it cannot be
        /// refined: a <c>double</c> holds fifteen to seventeen, and the iteration that found the root loses
        /// some of them near a root that is not simple. The third root of <c>(3 - t)^(1/3) + sqrt(4 + t) = 3</c>
        /// came out of the search as <c>33.51422140524465476</c>, and it is <c>33.51422140524466378</c>.
        /// </summary>
        private const int DoubleDigits = 14;

        /// <summary>
        /// <paramref name="root"/>, found in <c>double</c>, carried to the working precision by Newton's
        /// steps in the library's own evaluation, and given to the digits the error left is known to; or
        /// <see langword="null"/> where the first of those steps is longer than a thousandth of the root's
        /// size, at least 1, so that no root is near it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A <c>double</c> widened to an <c>EDecimal</c> keeps every digit of its binary fraction, about
        /// fifty, and only the first sixteen are the root's: <c>cos(x) = x</c> was
        /// <c>0.7390851332151606722931092008366249501705169677734375</c>, where the root is
        /// <c>0.7390851332151606416553120876…</c>. A printed digit that is wrong is a wrong answer.
        /// https://github.com/asc-community/AngouriMath/issues/2613
        /// </para>
        /// <para>
        /// Downcasting takes the residual of a cancellation below ten to the minus half the digits for zero,
        /// so at the working precision <c>f</c> reads 0 fifty digits short of the root. The steps are therefore
        /// taken at twice the working digits and twenty more, where that floor is past them. Downcasting stays
        /// on: with it off, an odd root of a negative number is the principal one and not the real one, so
        /// <c>(3 - t)^(1/3)</c> at <c>t = 33.5</c> is <c>1.562 + 2.706i</c> and not <c>-3.124</c>, and the steps
        /// went to another root. The last step measures the error that is left, and the root is given to the
        /// digits that error leaves, at most all but eight of the working digits. A multiple root, to which
        /// these steps converge only linearly, is carried to a simple root of a derivative instead, below. A
        /// refinement that fails gives the root to the <see cref="DoubleDigits"/> a <c>double</c> is sure of,
        /// or with <paramref name="onlyWhereItIsZero"/>, for a point that is a candidate only for being near
        /// 0, gives <see langword="null"/>. Where it fails after the steps for a multiple root settled near the
        /// point where the function did not read 0, <paramref name="carriedTo"/> is where they settled, so that
        /// the caller can tell a copy of a root from another root; otherwise it is <see langword="null"/>. Before
        /// that, a point within a thousandth of the real or imaginary axis is carried along the axis, where a branch
        /// cut lies and a root on it is read; and a point whose steps were carried to a point where the expression is
        /// not within the search's tolerance of 0 is no root, but the limit of the expression continued across a cut,
        /// and gives <see langword="null"/>.
        /// </para>
        /// </remarks>
        private static Complex? Refined(Entity function, Entity derivative, Entity.Variable v, Complex root, out Complex? carriedTo, bool onlyWhereItIsZero = false)
        {
            carriedTo = null;
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                return onlyWhereItIsZero ? null : RoundedTo(root, DoubleDigits);
            var precision = context.Precision.ToInt32Checked();
            if (root.IsZero)
                return !onlyWhereItIsZero || function.Substitute(v, root).Evaled is Complex { IsZero: true } ? root : null;
            var digits = 2 * precision + 20;
            var enough = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(precision - 6)));
            switch (Converged((at, working) => NewtonStep(function, derivative, at, working), out var current, out var last))
            {
                case Outcome.NoRootNear:
                    return null;
                // The steps are to make the root the search found more precise, not to go to another, which
                // the compiled form the search iterates on and the evaluation may differ on. A root that moves
                // further than its double could have been off by is kept as the search gave it, to the digits a
                // double holds. Further relative to the root, at every size: against max(1, |root|) the allowance
                // would be 10^-10 outright for a root of 10^-30, room to go to another root of a rescaled equation.
                case Outcome.Converged when IsNear(current):
                    return RoundedTo(current, KnownDigits(current, last!));
            }
            // Newton's steps go to a multiple root only linearly, a half of the error at a time at a double root,
            // and a double stops about the square root of its precision short of one, so they neither settle in the
            // steps given nor stay within the drift of a simple root. sin(arcsin(x^2) + x) = 1 has its root
            // 0.8241323123025224 double, where sin(u) - 1 does, and came back as thirty points around it, each off the
            // real line by up to 3 10^-7 and given to fourteen digits of which as few as seven were right; over the reals
            // every one was dropped and the equation answered { }. cos(arcsin(x^2) + x) = 1 had -0.87672621235304 for
            // -0.8767262153950624. A root of multiplicity m is a simple root of the (m - 1)-th derivative, and that is
            // what the point is carried to, where the function is then read as 0 too. The multiplicity is read at the
            // point, where f'^2 / (f'^2 - f f'') is m for f = c (x - r)^m, to within the point's distance from r.
            // Where it is 1, or where the function is not 0 at the root of the derivative -- two roots close together,
            // or a pair off the real line beside a near touch -- the point is carried by Schroeder's steps, Newton's on
            // f / f', which has a simple root at each root of f. A root of multiplicity m found in double is off by up
            // to about the m-th root of 10^-16, inside the thousandth the first step is allowed.
            // https://github.com/asc-community/AngouriMath/issues/3042
            var derivatives = new List<Entity> { function, derivative, derivative.Differentiate(v) };
            var wentTo = new List<Complex>();
            if (Multiplicity() is { } multiplicity)
            {
                while (derivatives.Count <= multiplicity)
                    derivatives.Add(derivatives[derivatives.Count - 1].Differentiate(v));
                var (lower, upper) = (derivatives[multiplicity - 1], derivatives[multiplicity]);
                if (Converged((at, working) => NewtonStep(lower, upper, at, working), out var multiple, out var itsLast) is Outcome.Converged
                    && IsWithinAThousandth(multiple))
                {
                    if (ReadsZero(multiple))
                        return RoundedTo(multiple, KnownDigits(multiple, itsLast!));
                    carriedTo = multiple;
                }
                wentTo.Add(multiple);
            }
            // Schroeder's steps settle at a point where f' is 0 as well, which is no root unless f is 0 there too.
            if (Converged(SchroederStep, out var near, out var lastNear, aZeroStepIsUnmeasured: true) is Outcome.Converged && IsWithinAThousandth(near))
            {
                if (ReadsZero(near))
                {
                    carriedTo = null;
                    return RoundedTo(near, KnownDigits(near, lastNear!));
                }
                carriedTo ??= near;
            }
            wentTo.Add(near);
            // A root on a branch cut is reached by these steps only from the side the cut's value continues, and a step
            // that lands a hair across reads the other side's value. Where the cut lies along an axis, as it does for an
            // elementary function of an argument that is real there, the point is carried along the axis instead and
            // read on it. sin(arcsin(x^2) + x) = -1 has the root -1.6213479461032523...i on the imaginary axis, where
            // x^2 is on arcsin's cut and arcsin(x^2) + x is -pi/2; every step towards it from beside the axis crossed
            // it, where the expression is -11.8, and it was answered only as points off the axis by 3 10^-7.
            // https://github.com/asc-community/AngouriMath/issues/3054
            if (OnAnAxis() is { } onTheAxis)
            {
                carriedTo = null;
                return onTheAxis;
            }
            // A point the steps were carried to that is no root even to the search's tolerance, a thousandth away, says
            // that the expression is not continuous between the two: the candidate was near a root of the expression
            // continued across a cut, and of no root of the expression as defined. Beside a root the steps only go nearer
            // it, where the expression is nearer 0. sin(arcsin(x^2) + x) = -1 has 0 as the limit of the expression
            // continued from Re x < 0 at 1.6213479461032523...i, where it is -11.8, and it was answered with points
            // such as -1.871181E-7 + 1.6213478782219i, which no root is near. A point the steps carried to an axis, to far
            // below what the search's double could tell, went to the point of the axis, and the expression is read there too:
            // a hair to the side it can read 0, the limit of the side the steps came from. cos(arccos(-x^2) + x) = 1 is 0 at
            // 2.5939160904942630...i - 10^-30 and 88.5 on the axis, and -5.66122E-8 + 2.5939156648658i was answered after
            // Schroeder's steps went there.
            if (wentTo.Concat(wentTo.Select(OntoTheAxisItReached).OfType<Complex>()).Any(IsBesideAJump))
            {
                carriedTo = null;
                return null;
            }
            // A point that is a candidate only for being near 0 where the slope is is a root only where shown to be one.
            if (onlyWhereItIsZero)
            {
                carriedTo = null;
                return null;
            }
            // Where those do not settle either, the Newton steps that stayed near are given to the digits they leave.
            return last is { } lastNewton && IsNear(current) ? RoundedTo(current, KnownDigits(current, lastNewton)) : RoundedTo(root, DoubleDigits);

            bool IsWithinAThousandth(Complex at)
                => (at - root).Abs().EDecimal.CompareTo(EDecimal.Max(EDecimal.One, root.Abs().EDecimal).Multiply(EDecimal.Create(1, -3))) <= 0;

            // The function is 0 at the point at all the digits the steps are taken in.
            bool ReadsZero(Complex at)
            {
                using var _ = MathS.Settings.DecimalPrecisionContext.Set(At(digits));
                return function.Substitute(v, at).Evaled is Complex { IsZero: true };
            }

            // The multiplicity, from 2 to 6, that f'^2 / (f'^2 - f f'') reads at the found point to within a quarter,
            // or null. Read at all the digits, where f at a double root found in double, about 10^-32, is not taken for 0.
            int? Multiplicity()
            {
                using var _ = MathS.Settings.DecimalPrecisionContext.Set(At(digits));
                if (function.Substitute(v, root).Evaled is not Complex { IsFinite: true } value
                    || derivative.Substitute(v, root).Evaled is not Complex { IsFinite: true } slope
                    || derivatives[2].Substitute(v, root).Evaled is not Complex { IsFinite: true } bend)
                    return null;
                var denominator = (Complex)(slope * slope - value * bend);
                if (denominator.IsZero || (Complex)(slope * slope / denominator) is not { IsFinite: true } ratio)
                    return null;
                var re = ratio.RealPart.EDecimal.ToDouble();
                var nearest = (int)System.Math.Round(re);
                return nearest is >= 2 and <= 6 && System.Math.Abs(re - nearest) < 0.25 && System.Math.Abs(ratio.ImaginaryPart.EDecimal.ToDouble()) < 0.25
                    ? nearest : null;
            }

            // The point of the real or imaginary axis that the point is within 10^-30 of its size of, where the candidate
            // was not, or null.
            Complex? OntoTheAxisItReached(Complex at)
            {
                var (re, im) = (at.RealPart.EDecimal, at.ImaginaryPart.EDecimal);
                var reached = at.Abs().EDecimal.Multiply(EDecimal.Create(1, -30));
                if (!im.IsZero && !root.ImaginaryPart.EDecimal.IsZero && im.Abs().CompareTo(reached) <= 0)
                    return Complex.Create(re, EDecimal.Zero);
                if (!re.IsZero && !root.RealPart.EDecimal.IsZero && re.Abs().CompareTo(reached) <= 0)
                    return Complex.Create(EDecimal.Zero, im);
                return null;
            }

            // A point within a thousandth where the expression is finite and at least the search's tolerance off 0.
            bool IsBesideAJump(Complex at)
            {
                if (!IsWithinAThousandth(at))
                    return false;
                using var _ = MathS.Settings.DecimalPrecisionContext.Set(At(precision));
                return function.Substitute(v, at).Evaled is Complex { IsFinite: true } value
                    && !value.Abs().EDecimal.LessThan(MathS.Settings.PrecisionErrorCommon.Value);
            }

            // The root on the real or the imaginary axis that the point is within a thousandth of, carried there by
            // Schroeder's steps kept on the axis and read as 0 on it, or null.
            Complex? OnAnAxis()
            {
                var (re, im) = (root.RealPart.EDecimal, root.ImaginaryPart.EDecimal);
                foreach (var (offTheAxis, onTheAxis, keep) in new (EDecimal, Complex, Func<Complex, Complex>)[]
                {
                    (im, Complex.Create(re, EDecimal.Zero), at => Complex.Create(at.RealPart.EDecimal, EDecimal.Zero)),
                    (re, Complex.Create(EDecimal.Zero, im), at => Complex.Create(EDecimal.Zero, at.ImaginaryPart.EDecimal)),
                })
                {
                    if (offTheAxis.IsZero || onTheAxis.IsZero || !IsWithinAThousandth(onTheAxis))
                        continue;
                    if (Converged((at, working) => SchroederStep(at, working) is var (next, _) && keep(next) is var kept ? (kept, at - kept) : null,
                            out var there, out var lastThere, aZeroStepIsUnmeasured: true, from: onTheAxis) is Outcome.Converged
                        && IsWithinAThousandth(there) && ReadsZero(there))
                        return RoundedTo(there, KnownDigits(there, lastThere!));
                }
                return null;
            }

            bool IsNear(Complex at) => (at - root).Abs().EDecimal.CompareTo(EDecimal.Create(1, -10).Multiply(root.Abs().EDecimal)) <= 0;

            // Each step at about twice the digits of the last, since that is what each makes right, up to
            // the digits above. A step is taken in the digits it is computed at, so the
            // point is not rounded back to the working precision between steps. The last step is the
            // error left in the point it started from, and the point it leads to has no more.
            // With aZeroStepIsUnmeasured, a step of 0 is the value read as 0 below the downcasting floor, which at a
            // multiple root is a long way short of it: f = c (x - r)^2 reads 0 at 220 digits from |x - r| of 10^-55.
            // The last step that was not 0 then measures what is known.
            Outcome Converged(Func<Complex, int, (Complex Next, Complex Step)?> stepOf, out Complex at, out Complex? lastStep, bool aZeroStepIsUnmeasured = false, Complex? from = null)
            {
                at = from ?? root;
                lastStep = null;
                for (int count = 0, working = 40; count < 16; count++, working *= 2)
                {
                    if (stepOf(at, System.Math.Min(digits, working)) is not var (next, step))
                        return Outcome.Failed;
                    // A root is where the Newton step from it is short, and not only where the value is small: a
                    // function that tends to 0 far out is under any tolerance there, and the step from such a point
                    // is as long as the point. x - i cos(arcsin(x)) is 1 / (2x) for large x, and points of size 10^8
                    // were answered as roots of it; in double it is 0 there outright. At a root found in double the
                    // first step is the error left, about 10^-16 of its size, and at a root of order m about the m-th
                    // root of that over m, inside a thousandth up to m = 6. A first step of 0 can be the value read as 0
                    // below the downcasting floor at these digits, as 1 / (2x) is at 10^31, and is taken again at all
                    // of them. https://github.com/asc-community/AngouriMath/issues/2763
                    if (count == 0 && (step.IsZero && working < digits && stepOf(at, digits) is var (_, again) ? again : step) is var first
                        && first.Abs().EDecimal.CompareTo(EDecimal.Max(EDecimal.One, root.Abs().EDecimal).Multiply(EDecimal.Create(1, -3))) > 0)
                        return Outcome.NoRootNear;
                    // A step not much shorter than the one before is the linear approach to a multiple root, which
                    // these steps will not finish; a simple root's is about the square of the one before.
                    if (count >= 2 && lastStep is { } before && !before.IsZero
                        && step.Abs().EDecimal.CompareTo(before.Abs().EDecimal.Divide(EDecimal.FromInt32(10), EContext.ForPrecision(20))) > 0)
                        return Outcome.Failed;
                    at = next;
                    if (!(aZeroStepIsUnmeasured && step.IsZero))
                        lastStep = step;
                    if (working >= digits && step.Abs().EDecimal.CompareTo(at.Abs().EDecimal.Multiply(enough)) <= 0)
                        return lastStep is null ? Outcome.Failed : Outcome.Converged;
                }
                return Outcome.Failed;
            }

            // The digits the last step leaves known, at most all but eight of the working digits.
            int KnownDigits(Complex at, Complex lastStep)
            {
                var known = precision - 8;
                var scale = at.Abs().EDecimal;
                var moved = lastStep.Abs().EDecimal;
                if (!scale.IsZero && !moved.IsZero)
                {
                    var place = (int)System.Math.Floor(-moved.Divide(scale, EContext.ForPrecision(20)).Log10(EContext.ForPrecision(20)).ToDouble()) - 2;
                    known = System.Math.Min(known, System.Math.Max(place, 1));
                }
                return known;
            }

            EContext At(int digits)
            {
                var largest = context.HasExponentRange && context.EMax.CanFitInInt32()
                    ? System.Math.Max(context.EMax.ToInt32Unchecked(), 2 * digits) : 2 * digits;
                return context.WithPrecision(digits).WithExponentRange(-2 * digits, largest);
            }

            // The Newton step at a point, g / g', and the point it leads to, at the given digits, or null
            // where it has no value.
            (Complex Next, Complex Step)? NewtonStep(Entity g, Entity slopeOfG, Complex at, int digits)
            {
                using var _ = MathS.Settings.DecimalPrecisionContext.Set(At(digits));
                if (g.Substitute(v, at).Evaled is not Complex value
                    || slopeOfG.Substitute(v, at).Evaled is not Complex slope
                    || !value.IsFinite || !slope.IsFinite || slope.IsZero)
                    return null;
                var step = value / slope;
                var next = at - step;
                return step.IsFinite && next.IsFinite ? (next, step) : null;
            }

            // Schroeder's step at a point, f f' / (f'^2 - f f''), and the point it leads to, at the given digits, or
            // null where it has no value. A value of 0 is a root, and its step is 0.
            (Complex Next, Complex Step)? SchroederStep(Complex at, int digits)
            {
                using var _ = MathS.Settings.DecimalPrecisionContext.Set(At(digits));
                if (function.Substitute(v, at).Evaled is not Complex { IsFinite: true } value)
                    return null;
                if (value.IsZero)
                    return (at, value);
                if (derivative.Substitute(v, at).Evaled is not Complex { IsFinite: true } slope
                    || derivatives[2].Substitute(v, at).Evaled is not Complex { IsFinite: true } bend)
                    return null;
                var denominator = (Complex)(slope * slope - value * bend);
                if (denominator.IsZero)
                    return null;
                var step = (Complex)(value * slope / denominator);
                var next = (Complex)(at - step);
                return step.IsFinite && next.IsFinite ? (next, step) : null;
            }
        }

        /// <summary>How the steps that refine a root ended.</summary>
        private enum Outcome { Converged, Failed, NoRootNear }

        /// <summary>
        /// The outermost floors, ceilings, roundings and signs in <paramref name="expr"/> whose argument holds
        /// <paramref name="v"/>: the nodes that are constant on pieces and jump between them.
        /// </summary>
        private static List<Entity> StepsIn(Entity expr, Entity.Variable v)
        {
            var steps = new List<Entity>();
            void Walk(Entity node)
            {
                if (node is Entity.Floorf or Entity.Ceilf or Entity.Roundf or Entity.Signumf && node.ContainsNode(v))
                {
                    if (!steps.Contains(node))
                        steps.Add(node);
                    return;
                }
                foreach (var child in node.DirectChildren)
                    Walk(child);
            }
            Walk(expr);
            return steps;
        }

        /// <summary>The step <paramref name="step"/> is, of <paramref name="argument"/>.</summary>
        private static Entity StepOf(Entity step, Entity argument) => step switch
        {
            Entity.Floorf => new Entity.Floorf(argument),
            Entity.Ceilf => new Entity.Ceilf(argument),
            Entity.Roundf => new Entity.Roundf(argument),
            _ => new Entity.Signumf(argument),
        };

        /// <summary>
        /// Where <paramref name="root"/>, a point the search found for <paramref name="expr"/>, which holds the
        /// <paramref name="steps"/>, is a root: the root of the piece it lies on, with every step held at its value
        /// there, where that root lies on the piece; <see langword="null"/> where it lies on another piece, so that
        /// the point is no root; and <paramref name="root"/> itself where that is not decided.
        /// </summary>
        /// <remarks>
        /// Beside a jump the equation on one piece can tend to 0 at the jump and not reach it. Left of 0,
        /// <c>x^2 - floor(x) - 1</c> is <c>x^2</c>, whose double root 0 is on the piece to the right, and Newton's
        /// method in <c>double</c> stops about 10^-8 short of a double root, where the residual, 10^-16, is under any
        /// tolerance: <c>x^2 - floor(x) = 1</c> was answered with five points between -10^-8 and -2.7 10^-9 beside
        /// <c>sqrt(2)</c>, and <c>2 cosh(2x - 2) - 2 floor(-2x + 2) = 2</c> with 0.99999984175792 beside 1. So each
        /// step is held at its value at the point, the root of that smooth function is found by Newton's method on
        /// <c>g / g'</c>, which converges to a multiple root as fast as to a simple one, and the steps are read at
        /// it: where one has another value there, the point was a root of the piece's equation and not of this
        /// one. A step whose argument is exact at the root is read exactly; one that is not, and is within the
        /// rounding of its jump, is not decided, and the point is kept as it was.
        /// https://github.com/asc-community/AngouriMath/issues/2855
        /// </remarks>
        private static Complex? OnItsPiece(Entity expr, Entity.Variable v, List<Entity> steps, Complex root)
        {
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                return root;
            var precision = context.Precision.ToInt32Checked();
            var digits = 2 * precision + 20;
            var held = new Dictionary<Entity, Entity>();
            foreach (var step in steps)
            {
                if (step.Substitute(v, root).Evaled is not Complex { IsFinite: true } value)
                    return root;
                // A sign off the real line is the argument over its modulus, which is not constant near it.
                if (step is Entity.Signumf && !(value is Real || value.ImaginaryPart.EDecimal.IsZero)
                    || step is Entity.Signumf && value.RealPart.EDecimal.IsZero)
                    return root;
                held[step] = value;
            }
            var g = expr.Substitute(held);
            if (!g.ContainsNode(v))
                return root;
            var g1 = g.Differentiate(v);
            // A simple root found in double is within about 10^-16 of the point, and so on its piece unless a jump is
            // nearer than that, which nothing here could decide; the Newton step from it says so. Only a point the
            // search stopped short at, a multiple root's, is searched for its root and read on its piece.
            if (g.Substitute(v, root).Evaled is Complex { IsFinite: true } atRoot
                && g1.Substitute(v, root).Evaled is Complex { IsFinite: true, IsZero: false } slopeAtRoot
                && (atRoot / slopeAtRoot) is Complex { IsFinite: true } newtonStep
                && newtonStep.Abs().EDecimal.CompareTo(EDecimal.Max(EDecimal.One, root.Abs().EDecimal).Multiply(EDecimal.Create(1, -12))) <= 0)
                return root;
            var g2 = g1.Differentiate(v);
            var current = root;
            var converged = false;
            using (MathS.Settings.DecimalPrecisionContext.Set(
                context.WithPrecision(digits).WithExponentRange(-2 * digits,
                    context.HasExponentRange && context.EMax.CanFitInInt32() ? System.Math.Max(context.EMax.ToInt32Unchecked(), 2 * digits) : 2 * digits)))
            {
                var enough = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(digits - 10)));
                for (var count = 0; count < 60; count++)
                {
                    if (g.Substitute(v, current).Evaled is not Complex { IsFinite: true } value)
                        return root;
                    if (value.IsZero)
                    {
                        converged = true;
                        break;
                    }
                    if (g1.Substitute(v, current).Evaled is not Complex { IsFinite: true } slope
                        || g2.Substitute(v, current).Evaled is not Complex { IsFinite: true } curvature)
                        return root;
                    var denominator = (Complex)(slope * slope - value * curvature);
                    if (denominator.IsZero || (Complex)(value * slope / denominator) is not { IsFinite: true } move)
                        return root;
                    current = (Complex)(current - move);
                    if (move.Abs().EDecimal.CompareTo(EDecimal.Max(EDecimal.One, current.Abs().EDecimal).Multiply(enough)) <= 0)
                    {
                        converged = true;
                        break;
                    }
                }
            }
            // The root of the piece is the point's, close to it; one that went far is another, and decides nothing.
            if (!converged || ((Complex)(current - root)).Abs().EDecimal.CompareTo(
                    EDecimal.Max(EDecimal.One, root.Abs().EDecimal).Multiply(EDecimal.Create(1, -3))) > 0)
                return root;
            var rounded = RoundedTo(current, precision);
            var undecided = false;
            var side = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(precision / 2)));
            foreach (var step in steps)
            {
                var argument = ((Entity)step.DirectChildren[0]).Substitute(v, rounded).InnerSimplified;
                if (argument is Rational)
                {
                    if (StepOf(step, argument).Evaled is not Complex exact)
                        return root;
                    if (exact != held[step])
                        return null;
                    continue;
                }
                if (argument.Evaled is not Complex { IsFinite: true } at)
                    return root;
                // Read on either side of the argument, in each of its parts; where those differ the jump is within
                // the rounding, and the step's value at the root is not known.
                var width = EDecimal.Max(EDecimal.One, at.Abs().EDecimal).Multiply(side);
                Complex? read = null;
                foreach (var (re, im) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
                {
                    var shifted = Complex.Create(at.RealPart.EDecimal.Add(width.Multiply(EDecimal.FromInt32(re))),
                                                 at.ImaginaryPart.EDecimal.Add(width.Multiply(EDecimal.FromInt32(im))));
                    if (StepOf(step, at.ImaginaryPart.EDecimal.IsZero ? Real.Create(shifted.RealPart.EDecimal) : shifted).Evaled is not Complex value)
                        return root;
                    if (read is { } first && first != value)
                    {
                        undecided = true;
                        break;
                    }
                    read = value;
                }
                if (!undecided && read is { } decided && decided != held[step])
                    return null;
            }
            return undecided ? root : current;
        }

        /// <summary>
        /// <paramref name="number"/> with each part to <paramref name="digits"/> significant digits of the
        /// larger part's size, so that a part near zero beside the other keeps no digits the other does not.
        /// </summary>
        private static Complex RoundedTo(Complex number, int digits)
        {
            var re = number.RealPart.EDecimal;
            var im = number.ImaginaryPart.EDecimal;
            var larger = re.Abs().CompareTo(im.Abs()) >= 0 ? re : im;
            if (larger.IsZero || !larger.IsFinite)
                return number;
            // The place of the last digit kept: the larger part's leading digit, less the digits.
            var leading = larger.Abs().Log10(EContext.ForPrecision(20)).ToDouble();
            var place = EInteger.FromInt32((int)System.Math.Floor(leading) - digits + 1);
            var context = EContext.ForRounding(ERounding.HalfEven);
            return Complex.Create(re.Quantize(place, context).Reduce(null), im.Quantize(place, context).Reduce(null));
        }

        /// <summary>Whether every number written in <paramref name="expr"/> is real.</summary>
        private static bool HasOnlyRealNumbers(Entity expr)
            => expr.Nodes.All(node => node is not Complex number || number.ImaginaryPart.IsZero);

        /// <summary>
        /// Whether no two of the real <paramref name="roots"/> that are more than a thousandth
        /// apart have the equation holding midway between them as well.
        /// </summary>
        private static bool AreIsolated(HashSet<Complex> roots, FastExpression f)
        {
            var reals = roots
                .Where(root => root.ImaginaryPart.IsZero)
                .Select(root => root.RealPart.EDecimal.ToDouble())
                .OrderBy(root => root)
                .ToList();
            for (var i = 1; i < reals.Count; i++)
                if (reals[i] - reals[i - 1] > 1e-3
                    && f.Call(new NumericsComplex((reals[i - 1] + reals[i]) / 2, 0)).ToNumber().Abs() < MathS.Settings.PrecisionErrorCommon.Value)
                    return false;
            return true;
        }

        /// <summary>
        /// How much of the value at a real point may be imaginary before the expression
        /// is taken not to be real-valued there, relative to the real part's own size.
        /// </summary>
        private const double NotRealHere = 1e-9;

        /// <summary>
        /// Extra starting points, read off the sign changes of the expression along the
        /// real axis.
        /// </summary>
        /// <remarks>
        /// The grid is two-dimensional, so its resolution along the real axis is only the
        /// square root of what it costs: the default 10 x 10 lays real starting points 2
        /// apart, and two roots closer together than that share one, so which of them gets
        /// reached is left to where the iteration happens to go. A polynomial usually
        /// survives that, its basins being interleaved across the whole plane -- the roots
        /// of <c>x*(x - 1/2)*(x + 1/2)</c> all come back. An expression that is only real
        /// on a small interval does not: outside <c>[-1, 1]</c> every starting point hands
        /// <c>arcsin</c> a complex value and the iteration wanders off. That is
        /// https://github.com/asc-community/AngouriMath/issues/115 -- <c>arcsin(x) - x*pi/3</c>
        /// has roots at -1/2, 0 and 1/2, and only 0 came back. It is not a matter of
        /// iterating harder: all three were already inside the region being searched.
        /// <para/>
        /// A sign change is a far cheaper witness of a root than a Newton run is -- one
        /// evaluation against the sixty an iteration to precision 30 costs. So the scan can
        /// afford as many points as the whole grid has, <see cref="MathS.Settings.NewtonSetting.StepCount"/>
        /// multiplied out, which lays them 0.2 apart by default rather than 2, and it costs
        /// a couple of percent of what the grid already spends. Newton then runs only from
        /// the brackets, of which a well-behaved expression has a handful.
        /// <para/>
        /// This is additive, not a replacement. A sign change witnesses a root of odd
        /// multiplicity on an interval where the expression is real; it says nothing about
        /// a repeated root like <c>x^2</c>, nor about any root off the real axis. Those stay
        /// the grid's to find, and the grid is left as it was.
        /// </remarks>
        private static IEnumerable<NumericsComplex> RealSignChanges(
            FastExpression f, MathS.Settings.NewtonSetting settings)
        {
            // The value at a real point, or null where the expression is not real-valued
            // there. arcsin outside [-1, 1] is the case that matters: half the default
            // region is outside the domain of the reporter's own equation, and the
            // intermediate value theorem has nothing to say about a complex value.
            double? RealValueAt(double at)
            {
                var value = f.Call(new NumericsComplex(at, 0));
                if (double.IsNaN(value.Real) || double.IsInfinity(value.Real)
                    || double.IsNaN(value.Imaginary) || double.IsInfinity(value.Imaginary))
                    return null;
                return Math.Abs(value.Imaginary)
                    > NotRealHere * (1 + Math.Abs(value.Real)) ? null : value.Real;
            }
            var count = (long)settings.StepCount.Re * settings.StepCount.Im;
            if (count < 2)
                yield break;
            var from = settings.From.Re.ToDouble();
            var to = settings.To.Re.ToDouble();
            var starts = new List<double>();
            // What the closer look below may spend, in evaluations, beyond the scan itself.
            var budget = CloserLookBudget * count;
            var previousAt = double.NaN;
            double? previous = null;
            for (long i = 0; i <= count; i++)
            {
                var share = (double)i / count;
                var at = from * share + to * (1 - share);
                var value = RealValueAt(at);
                if (value is 0d)
                    starts.Add(at);
                else if (i > 0)
                    Bracket(previousAt, previous, at, value, 0);
                previousAt = at;
                previous = value;
            }
            foreach (var start in starts)
                yield return new NumericsComplex(start, 0);

            // The starting points [a, b] holds: the bracket halved down to its root where the
            // values at the ends differ in sign, and otherwise a closer look where the scan cannot
            // say there is none.
            void Bracket(double a, double? atA, double b, double? atB, int depth)
            {
                if (atA is { } valueA && atB is { } valueB && (valueA < 0) != (valueB < 0))
                {
                    // The bracket halved down to the root, rather than its midpoint: the
                    // bracket holds a root and Newton converges fastest from as near it as we
                    // can say it is. From the midpoint it could not converge at all where the
                    // slope is unbounded inside the bracket -- (x^2 - 3x - 3)^(1/3)
                    // + sqrt(3x - 4) = 3 has its root at 3.7962, past the cube root's zero at
                    // 3.7913, and from 3.7 the iteration went off the real line and its one
                    // real root was never answered. A pole between the two is halved down to as
                    // well, and its value there rejects it as it did before.
                    starts.Add(Halved(a, valueA, b, RealValueAt));
                    return;
                }
                if (depth >= CloserLookDepth || budget <= 0)
                    return;
                // Two ends of one sign, or an end where the expression has no real value, can still
                // hold roots: two of them, or one beside a pole or beside a point the expression is
                // not defined at, the scan's resolution of 0.2 cannot tell apart. tan(x) = 2x is
                // -0.34 at 4.6 and -21 at 4.8, and between them are its root at 4.6042 and the pole
                // at 3pi/2; 1/gamma(x) = x/10 has no value at -9 and its root is 2.5e-6 from it.
                // So the interval is halved where its midpoint says the expression does not just
                // go from one end's value to the other's: it changes sign there, has no real value
                // there, or is nearer 0 or further from it than both ends. Only the halves that
                // say so again are halved further, so a smooth stretch costs one evaluation and
                // each root or pole a chain down to CloserLookDepth.
                // https://github.com/asc-community/AngouriMath/issues/2545
                var middle = (a + b) / 2;
                budget--;
                var atMiddle = RealValueAt(middle);
                if (atMiddle is 0d)
                {
                    starts.Add(middle);
                    return;
                }
                var worthHalving = atA is not { } endA || atB is not { } endB
                    ? atA is not null || atB is not null || atMiddle is not null
                    : atMiddle is not { } m
                        || (m < 0) != (endA < 0)
                        || Math.Abs(m) < Math.Min(Math.Abs(endA), Math.Abs(endB))
                        || Math.Abs(m) > Math.Max(Math.Abs(endA), Math.Abs(endB));
                if (!worthHalving)
                    return;
                Bracket(a, atA, middle, atMiddle, depth + 1);
                Bracket(middle, atMiddle, b, atB, depth + 1);
            }
        }

        /// <summary>
        /// How many times an interval of the real scan may be halved for a closer look: from the
        /// default spacing of 0.2, down to about 1e-8.
        /// </summary>
        private const int CloserLookDepth = 24;

        /// <summary>
        /// The evaluations the closer look may spend, per point of the real scan, so that an
        /// expression that oscillates without end, <c>sin(1/x)</c> near 0, cannot halve without end.
        /// </summary>
        private const int CloserLookBudget = 16;

        /// <summary>
        /// A point of <c>[low, high]</c>, or <c>[high, low]</c>, as near a sign change of
        /// <paramref name="valueAt"/> as halving the interval gets in double precision, given
        /// the value at <paramref name="low"/>. Stops where a midpoint has no real value.
        /// </summary>
        private static double Halved(double low, double atLow, double high, Func<double, double?> valueAt)
        {
            for (var step = 0; step < 64; step++)
            {
                var middle = (low + high) / 2;
                if (middle == low || middle == high || valueAt(middle) is not { } here)
                    return middle;
                if (here == 0)
                    return middle;
                if ((here < 0) == (atLow < 0))
                    (low, atLow) = (middle, here);
                else
                    high = middle;
            }
            return (low + high) / 2;
        }

        /// <summary>
        /// How far apart two candidates may be, relative to their own size, and still be
        /// the same root.
        /// </summary>
        /// <remarks>
        /// The search starts from a grid and iterates in double precision, so the same root
        /// reached from different starting points comes back agreeing to about sixteen
        /// significant digits and differing after that. Left as they were, those were
        /// counted as separate answers: x^5 + 3x + 1 came back with 28 roots and x^6 + x + 1
        /// with 23, four of the 28 being -0.83907243306660750, -0.83907243306660761,
        /// -0.83907243306660773 and -0.83907243306660784.
        ///
        /// The measured room is wide. Candidates for one root lie within 1e-15 of each other
        /// relative to their size, while the nearest two distinct roots over the twelve
        /// polynomials tried are 0.42 apart. This is 1e-13: a hundred times above the noise
        /// and still twelve orders below the closest two roots that were ever told apart.
        /// </remarks>
        [ConstantField] private static readonly EDecimal SameRootTolerance = EDecimal.Create(1, -13);

        private static bool AreTheSameRoot(Complex a, Complex b)
        {
            var apart = EDecimal.Max(
                a.RealPart.EDecimal.Subtract(b.RealPart.EDecimal).Abs(),
                a.ImaginaryPart.EDecimal.Subtract(b.ImaginaryPart.EDecimal).Abs());
            var size = EDecimal.Max(EDecimal.One, EDecimal.Max(
                a.RealPart.EDecimal.Abs(), a.ImaginaryPart.EDecimal.Abs()));
            return !apart.GreaterThan(size.Multiply(SameRootTolerance));
        }

        /// <summary>
        /// One candidate per root, keeping whichever of each group leaves the equation
        /// closest to zero. Ordered first, so that which candidate is compared against
        /// which does not depend on the order the grid happened to produce them in.
        /// </summary>
        private static HashSet<Complex> OnePerRoot(HashSet<Complex> roots, FastExpression f)
        {
            // A residual that is not a finite number ranks last.
            EDecimal Residual(Complex root)
            {
                var residual = f.Call(root.ToNumerics());
                return double.IsNaN(residual.Real) || double.IsInfinity(residual.Real)
                    || double.IsNaN(residual.Imaginary) || double.IsInfinity(residual.Imaginary)
                    ? EDecimal.PositiveInfinity
                    : residual.ToNumber().Abs().EDecimal;
            }
            var kept = new List<Complex>();
            foreach (var root in roots
                .OrderBy(root => root.RealPart.EDecimal)
                .ThenBy(root => root.ImaginaryPart.EDecimal))
            {
                var same = kept.FindIndex(other => AreTheSameRoot(other, root));
                if (same < 0)
                    kept.Add(root);
                else if (Residual(root).CompareTo(Residual(kept[same])) < 0)
                    kept[same] = root;
            }
            return new HashSet<Complex>(kept);
        }

        /// <summary>
        /// Rounds away the part of each root that the iteration cannot have got right.
        /// </summary>
        /// <remarks>
        /// The iteration works in <see cref="System.Numerics.Complex"/>, so a
        /// component below roughly 1e-15 of the root is noise from the iteration and not
        /// part of the answer. It matters because the search starts from a grid: the same
        /// root reached from different starting points differs in those last digits, so
        /// left in, the one real root of <c>x^5 + 3x + 1</c> comes back as four different
        /// complex numbers with imaginary parts around 1e-19. Rounded, they are one root
        /// again, and the set collapses them.
        /// </remarks>
        private static HashSet<Complex> WithoutIterationNoise(HashSet<Complex> roots)
        {
            using var _ = MathS.Settings.PrecisionErrorZeroRange.Set(EDecimal.Create(1, -15));
            return new HashSet<Complex>(roots.Select(root =>
                Complex.Create(root.RealPart.EDecimal, root.ImaginaryPart.EDecimal)));
        }

        /// <summary>
        /// Strips the domain conditions off an expression. Simplification leaves them
        /// behind -- log(a) + log(b) only collapses to log(a * b) where both are positive,
        /// for one -- and the compiler has no way to represent an <see cref="Entity.Providedf"/>,
        /// so <c>x + ln(x) = 0</c> used to come out of the public solver as an
        /// <see cref="Core.Exceptions.UncompilableNodeException"/>. Newton iterates on the
        /// unconditioned expression and <see cref="Satisfies"/> re-imposes the conditions.
        /// </summary>
        private static Entity WithoutConditions(Entity expr)
            => expr.Replace(node => node is Entity.Providedf(var inner, _) ? inner : node);

        /// <summary>
        /// Whether a candidate root really is one, checked against the expression as it
        /// was handed in rather than against the simplified form Newton iterated on.
        /// Simplification can widen the domain: <c>ln(x) + ln(x+1)</c> becomes
        /// <c>ln(x * (x+1))</c>, whose root -1.618... leaves the original at 2*pi*i, and
        /// the solver reported it as a root of the original equation.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> for anything that cannot be checked, so that a root is
        /// only ever dropped on positive evidence that it is spurious. A point where the
        /// expression is undefined at exact arguments is such evidence: the compiled form
        /// takes <c>0^i</c> to be 0, and <c>x^i + x</c> was answered with the root 0.
        /// </returns>
        private static bool Satisfies(Entity expr, Entity.Variable v, Complex root)
        {
            var substituted = expr.Substitute(v, root);
            if (AnalyticalSolving.StatementSolver.IsUndefinedExactly(substituted))
                return false;
            return substituted.Evaled is not Complex residual
                || !residual.IsFinite
                || residual.Abs().EDecimal.LessThan(MathS.Settings.PrecisionErrorCommon);
        }
    }
}

namespace AngouriMath
{
    partial record Entity : ILatexizeable
    {
        /// <summary>
        /// Searches for numerical solutions via Newton's method
        /// <a href="https://en.wikipedia.org/wiki/Newton%27s_method"/>
        /// To change parameters see <see cref="MathS.Settings.NewtonSolver"/>
        /// </summary>
        public HashSet<Number.Complex> SolveNt(Variable v) =>
            NewtonSolver.SolveNt(this, v, MathS.Settings.NewtonSolver);
    }
}