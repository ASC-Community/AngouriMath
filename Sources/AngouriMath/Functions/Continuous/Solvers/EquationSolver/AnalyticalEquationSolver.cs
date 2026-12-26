//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Exceptions;
using AngouriMath.Core.Multithreading;
using AngouriMath.Extensions;
using AngouriMath.Functions.Algebra;
using System;
using System.Linq.Expressions;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath
{
    partial record Entity : ILatexizeable
    {
        /// <summary>
        /// Attempt to find analytical roots of a custom equation.
        /// It solves the given expression assuming that it is
        /// equal to zero. No need to make it equal to 0 yourself;
        /// however, if you prefer so, consider using the .Solve()
        /// method instead
        /// </summary>
        /// <param name="x">
        /// The variable over which to solve the equation
        /// </param>
        /// <example>
        /// <code>
        /// Entity expr = "x + 8 - 4";
        /// Console.WriteLine(expr.SolveEquation("x"));
        /// </code>
        /// Will print "{ -4 }"
        /// </example>
        /// <returns>
        /// Returns <see cref="Set"/>
        /// </returns>
        public Set SolveEquation(Variable x) => EquationSolver.SolveInTheCodomain(this, x);
    }
}

namespace AngouriMath.Functions
{
    internal static partial class TreeAnalyzer
    {
        /// <summary>
        /// Searches for a subtree containing `ent` and being minimal possible size.
        /// For example, for expr = MathS.Sqr(x) + 2 * (MathS.Sqr(x) + 3) the result
        /// will be MathS.Sqr(x) while for MathS.Sqr(x) + x the minimum subtree is x.
        /// Further, it will be used for solving with variable replacing, for example,
        /// there's no pattern for solving equation like sin(x)^2 + sin(x) + 1 = 0,
        /// but we can first solve t^2 + t + 1 = 0, and then root = sin(x).
        /// </summary>
        public static Entity GetMinimumSubtree(Entity expr, Variable x)
        {
            if (!expr.ContainsNode(x))
                throw new AngouriBugException($"{nameof(expr)} must contain {nameof(x)}");

            // The idea is the following:
            // We must get a subtree that has more occurances than 1,
            // But at the same time it should cover all references to `ent`
            var xs = expr.CountNode(x);
            return
                expr.Nodes
                .TakeWhile(e => e != x) // Requires Entity enumeration to be depth-first!!
                .Where(e => e.ContainsNode(x)) // e.g. when expr is sin((x+1)^2)+3, this step results in [sin((x+1)^2)+3, sin((x+1)^2), (x+1)^2, x+1]
                .LastOrDefault(sub => expr.CountNode(sub) * sub.CountNode(x) == xs)
                // if `expr` contains 2 `sub`s and `sub` contains 3 `x`s, then there should be 6 `x`s in `expr` (6 == `xs`)
                ?? x;
        }
    }
}

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    internal static class AnalyticalEquationSolver
    {
        /// <summary>The inverse of the share of its own size a downcast guess may move a root by.</summary>
        [ConstantField] private static readonly EDecimal TenMillion = EDecimal.FromInt32(10_000_000);

        /// <summary>
        /// Whether the search last asked on this thread for the real roots of a quotient of polynomials found some and not all of
        /// them, by their count.
        /// </summary>
        [System.ThreadStatic] private static bool searchMissedARealRoot;

        /// <summary>Equation solver</summary>
        /// <param name="compensateSolving">
        /// Compensate solving is needed when you formatted an equation to (something - const)
        /// and compensateSolving "compensates" this by applying expression inverter,
        /// aka compensating the equation formed by the previous solver
        /// </param>
        /// <param name="expr">Expression</param>
        /// <param name="x">Variable to solve over</param>
        internal static Set Solve(Entity expr, Variable x, bool compensateSolving = false)
        {
            // An inversion that could not write its preimage leaves this equation unsolved, as
            // the set of x for which it holds. At this level and no further out, so the roots
            // found beside it stay: (x - 1) x! = 0 is { 1 } and the x with x! = 0.
            var outermost = questionsBeingAsked is not { Count: > 0 };
            // Asked of the equation as it was written, since simplified it has -oo for ln(0) and for ln(1 - erf(250)) alike.
            // https://github.com/asc-community/AngouriMath/issues/2956
            if (outermost && !compensateSolving && InfiniteTerms.HasOneOnlyRoundingMade(expr))
                return new ConditionalSet(x, expr.Equalizes(0));
            // Subtracting a side takes oo from oo, and dividing by oo or taking the root of that degree is no inverse:
            // x * (+oo) = +oo was { } and x^(+oo) = 0 was { 0 }.
            // https://github.com/asc-community/AngouriMath/issues/3199
            if (outermost && !compensateSolving
                && (expr is Minusf(var left, var right) ? InfiniteTerms.SolveBesideAnInfinity(left, right, x) : InfiniteTerms.SolveBesideAnInfinity(expr, 0, x)) is { } besideAnInfinity)
                return besideAnInfinity;
            if (SolveInverting(expr, x, compensateSolving) is { } solved)
                return solved;
            // One left unsolved for a term rounded away is stated as asked: simplifying it would round the same
            // numbers again, (L - F sqrt(5)) / 2 into L/2 - F/2 sqrt(5), with numbers it was not written with.
            // https://github.com/asc-community/AngouriMath/issues/2891
            if (outermost && PolynomialSolver.ATermWasRoundedAway)
            {
                PolynomialSolver.ATermWasRoundedAway = false;
                return new ConditionalSet(x, expr.Equalizes(0));
            }
            return new ConditionalSet(x, (compensateSolving ? expr : expr.InnerSimplified).Equalizes(0));
        }

        /// <summary>
        /// The roots, or <see langword="null"/> where an inversion on the way has no written
        /// preimage.
        /// </summary>
        private static Set? SolveInverting(Entity expr, Variable x, bool compensateSolving)
        {
            if (!compensateSolving) expr = expr.InnerSimplified; // don't simplify away the 0 on the right hand side of the subtraction

            var outermost = questionsBeingAsked is not { Count: > 0 };
            if (outermost)
                PolynomialSolver.ATermWasRoundedAway = false;
            // A factor that is 0 for every value of the names is 0, as x * 0 = 0 is read: x (a - a) = 0 was { 0 }, the root of the
            // other factor, and x / (a - a) = 0, which has a value nowhere, too.
            // https://github.com/asc-community/AngouriMath/issues/3088
            if (outermost && PolynomialSolver.WithItsIdenticalZerosWritten(expr, x) is var written
                && !ReferenceEquals(written, expr))
                expr = written.InnerSimplified;

            // A question this thread is already in the middle of asking is not asked again inside
            // itself: the answer to it is whatever the call asking it first settles, and asking it
            // again only asks it again. Two spellings that undo each other made that a cycle --
            // TryRewriteInOneFunction writes cos(x)^2 as 1 - sin(x)^2, the spellings of what it
            // writes include the simplifier's cos(x)^2 again, and that spelling is handed back to
            // the compensated pass, which rewrites it again. e^(-x) = sin(3x) went round it until
            // the stack overflowed. Left unsolved here, at the inner asking, so the outer one goes
            // on to the routes after the one that cycled.
            // https://github.com/asc-community/AngouriMath/issues/2680
            var question = new Question(expr, x, compensateSolving, MathS.Settings.Codomain.Value);
            var asked = questionsBeingAsked ??= new List<Question>();
            foreach (var earlier in asked)
                if (earlier.Equals(question))
                    return null;
            // A polynomial on the way with a term whose coefficient is 0 only by rounding is another equation without it,
            // and so is any spelling of this one that drops it: the outermost question is then left unsolved, whatever
            // route answered. 4 (x - 1/sqrt(2)) (x - 1/sqrt(2) - (1 - erf(25))) (x^2 + sqrt(2) x + 3/2) = 0 written out,
            // declined as a polynomial, was answered { } through a replacement that had lost its x^3 term.
            // https://github.com/asc-community/AngouriMath/issues/2891
            // Once one has been met, nothing asked inside is answered either, since the answer will not be used.
            if (PolynomialSolver.ATermWasRoundedAway)
                return null;
            asked.Add(question);
            Set? solved;
            try
            {
                solved = SolveInvertingAsked(expr, x, compensateSolving);
            }
            finally
            {
                asked.RemoveAt(asked.Count - 1);
            }
            // Nor is an answer of no root one, where a product in the equation is 0 only by rounding: the routes evaluate, and
            // e^(x (1 - erf(20))) = 2 was 1 = 2.
            // https://github.com/asc-community/AngouriMath/issues/3087
            if (solved is { IsSetEmpty: true } && Entity.HasAProductOfARoundedZero(expr))
            {
                PolynomialSolver.ATermWasRoundedAway = true;
                return null;
            }
            // The flag is left set for Solve, which states the equation as asked.
            return outermost && PolynomialSolver.ATermWasRoundedAway ? null : solved;
        }

        /// <summary>
        /// An equation <see cref="SolveInverting"/> is asked: the residual, as it reaches it, the
        /// variable, whether it is compensating, and the domain the roots are read over.
        /// </summary>
        private readonly record struct Question(Entity Expr, Variable X, bool Compensating, Core.Domain Codomain);

        /// <summary>The questions this thread's solve is inside, outermost first.</summary>
        [ThreadStatic] private static List<Question>? questionsBeingAsked;

        private static Set? SolveInvertingAsked(Entity expr, Variable x, bool compensateSolving)
        {
            if (expr == x)
                return new Entity[] { 0 }.ToSet();

            // ln(x) ln(0) - 2 is infinite or has no value at every x, and 0 at none.
            // https://github.com/asc-community/AngouriMath/issues/2956
            if (InfiniteTerms.IsNeverFinite(expr))
                return Set.Empty;

            // An equation that does not mention x at all has either no solutions or every
            // solution, and which of the two is decided by whether what is left is zero.
            // Where that is not decidable the honest answer is the condition itself: `a = b`
            // answered `{ }`, which asserts that no x satisfies it -- and every x does,
            // whenever a happens to equal b.
            // https://github.com/asc-community/AngouriMath/issues/278
            if (!compensateSolving && !expr.ContainsNode(x))
            {
                if (expr.Evaled is Complex evaluated)
                    return evaluated.IsZero ? (Set)MathS.Sets.C : Set.Empty;
                // `a - a` is zero and does not look it until the simplifier has been asked,
                // and answering the condition there would be as wrong as answering the empty
                // set -- it would say "provided a = a" where the answer is every x. Only an
                // equation with no x in it at all reaches this, so the simplification is paid
                // for once and never inside a loop.
                var residual = expr.Simplify();
                if (residual.Evaled is Complex simplified)
                    return simplified.IsZero ? (Set)MathS.Sets.C : Set.Empty;
                return new ConditionalSet(x, residual.Equalizes(0));
            }

            // tan(arcsin(x)) = i has no root, since tan(w) = i for no w; the spellings tried for it
            // went on to Newton's method and answered points far out where it nearly holds.
            // https://github.com/asc-community/AngouriMath/issues/2763
            if (!compensateSolving && OmittedValueSolver.Solve(expr, x) is { } neverTaken)
                return neverTaken;

            // Over the reals an equation in moduli of linear functions is solved by cases, between
            // the kinks: |x - 2| = |x - 3| is x = 5/2, Sullivan and Mackey's Prob 1.5.16.
            // https://github.com/asc-community/AngouriMath/issues/1573
            if (MathS.Settings.Codomain.Value == Core.Domain.Real && ModulusSolver.SolveOverTheReals(expr, x) is { } overTheReals)
                return overTheReals;

            // Over the complex numbers, one with x inside a modulus, a conjugate, a real or an
            // imaginary part and outside it as well is solved in the real and imaginary parts of
            // x, exactly: x |x| = 4 is { 2 }. Asked here, of the equation as it was asked, rather
            // than of each spelling below, every one of which would be the same system to solve.
            // https://github.com/asc-community/AngouriMath/issues/2139
            if (!compensateSolving && MathS.Settings.Codomain.Value != Core.Domain.Real
                && ModulusSolver.IsInsideAndOutsideAFunctionThatIsNotHolomorphic(expr, x)
                && ModulusSolver.SolveOverTheComplexNumbers(expr, x) is { } overTheComplexNumbers)
                return overTheComplexNumbers;

            // A sum of rational multiples of logarithms of polynomials to one base is a polynomial
            // equation once exponentiated, and each of that one's roots is put back into this one,
            // since over the complex numbers ln(u) + ln(v) is ln(u v) only up to 2 pi i:
            // ln(x) + ln(x + 1) = 0 is { (sqrt(5) - 1) / 2 }, which Newton's method found in
            // decimals. Asked of the equation as it was asked, as the route above is.
            // Each reads rational multipliers only, so a constant the sum is written times is divided out
            // first: sqrt(2) ln(x) + sqrt(2) ln(x + 1) = 0 went to Newton's method.
            var gathered = !compensateSolving && expr.Nodes.Any(node => node is Logf or Arcsinf or Arccosf or Arctanf or Arccotanf or Arcsecantf or Arccosecantf)
                ? PolynomialCandidates.DividedByACommonConstant(expr, x) ?? expr : expr;
            if (!compensateSolving && LogarithmSolver.Solve(gathered, x) is { } byExponentiating)
                return byExponentiating;

            // So is a sum of integer multiples of arctangents of polynomials, by taking the tangent:
            // arctan(x) + arctan(2x) = pi/4 is { (sqrt(17) - 3) / 4 }, where Newton's method answered
            // a decimal, and arctan(x) - arctan(2x) = 1, whose roots are complex, was not answered.
            if (!compensateSolving && ArctangentSolver.Solve(gathered, x) is { } byTheTangent)
                return byTheTangent;

            // And an equation between two inverse trigonometric functions, by their squared sines
            // and cosines: arcsin(-2x) = arccos(3x + 2) is 13x^2 + 12x + 3 = 0, where Newton's
            // method left its complex roots out.
            if (!compensateSolving && InverseTrigonometricPairSolver.Solve(gathered, x) is { } bySquares)
                return bySquares;

            // And a factorial or gamma function beside a polynomial, which has infinitely many roots,
            // by its whole roots and the equation for the rest: x + x! = x^3 is 5 and the rest, where
            // Newton's method answered 13 decimals as though they were all of them.
            // https://github.com/asc-community/AngouriMath/issues/2538
            if (!compensateSolving && FactorialSolver.Solve(expr, x) is { } byWholeNumbers)
                return byWholeNumbers;

            // Whether a candidate root really is one. The loose tolerance that guesses the
            // rational must not also be what decides this: at 1e-7, x^41 + 6x + 1 accepted
            // -1/6, whose residual is -1.25e-32 -- small, but the difference between an
            // answer and a decoration (https://github.com/asc-community/AngouriMath/issues/235).
            // Where the residual comes out as an exact ratio, which is the case whenever the
            // equation and the candidate are both rational, it is required to be exactly zero.
            // Where it does not -- an equation carrying pi or a decimal, say -- it is required to be
            // zero at the working precision, under the tolerance evaluation itself rounds to zero
            // with: 1e-50 at a hundred digits. PrecisionErrorZeroRange, 1e-16, took the -1e-24 that
            // x^2 - 3x - 1e-24 leaves at 0 for zero.
            // https://github.com/asc-community/AngouriMath/issues/2482
            static bool IsGenuineRoot(Complex residual) => Number.IsZeroAtTheWorkingPrecision(residual);

            // Applies an attempt to downcast roots
            static Entity TryDowncast(Entity equation, Variable x, Entity root)
            {
                // A rational is its value, and the guess, read from its decimals, can be another rational: the
                // root 2 + 10^(-120) of x^2 - (4 + 10^(-120)) x + 2 (2 + 10^(-120)) was 2, which the equation
                // also has, and the answer was { 2 }. https://github.com/asc-community/AngouriMath/issues/2885
                // So is a complex number with rational parts: 1/3 + 10^(-150) i was rounded to 1/3.
                // https://github.com/asc-community/AngouriMath/issues/2913
                if (root is Complex { RealPart: Rational, ImaginaryPart: Rational })
                    return root;
                if (root.Evaled is not Complex preciseValue)
                    return root;
                Complex downcasted;
                using (MathS.Settings.FloatToRationalIterCount.Set(20))
                using (MathS.Settings.PrecisionErrorZeroRange.Set(1e-7m))
                    downcasted = Complex.Create(preciseValue.RealPart, preciseValue.ImaginaryPart);
                // Checked outside the scope the guess is made in: inside it a residual under 1e-7
                // evaluates to 0, so x^2 - 3x - 1e-12 had the root 0, which leaves -1e-12, and
                // [[1, 2], [3, 6.000000000001]] the eigenvalue 0. The loose tolerance goes with
                // downcasting in v3.
                // https://github.com/asc-community/AngouriMath/issues/2482
                // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                // The guess is a rational near the root, never another root: under the loose tolerance a
                // root below 1e-7 rounds to 0, which x^2 - 10^-8 x = 0 also has, so the residual there was
                // zero and the answer { 0 }. A guess that moves the root by more than 1e-7 of its own size
                // is not taken. Measured on the parts, exactly and without a square root: the modulus at
                // a hundred digits was 5% more allocation on solving x^2 + x + 1.
                var (realBefore, imaginaryBefore) = (preciseValue.RealPart.EDecimal, preciseValue.ImaginaryPart.EDecimal);
                var moved = downcasted.RealPart.EDecimal.Subtract(realBefore).Abs()
                    .Add(downcasted.ImaginaryPart.EDecimal.Subtract(imaginaryBefore).Abs());
                if (!moved.IsZero && moved.Multiply(TenMillion).CompareTo(realBefore.Abs().Add(imaginaryBefore.Abs())) > 0)
                    return root.InnerSimplified;
                if (equation.Substitute(x, downcasted).Evaled is not Complex error)
                    return root;
                var genuine = IsGenuineRoot(error);
                // The root the guess is not, simplified under the solver's own settings rather than
                // the loose tolerance the guess is made with, which would round it.
                // https://github.com/asc-community/AngouriMath/issues/2479
                // Nor is the guess taken where the root is shown to be another number. The equation holds at
                // the guess to the working digits where it is the equation's other root, or nearer a root than
                // those digits: of x^2 - (7 + pi 10^(-60)) x + 5 (2 + pi 10^(-60)) = 0 the root
                // 2 + pi 10^(-60) was rounded to 2, which is no root; of (x - 2)^2 + (pi 10^(-30))^2 = 0 the roots
                // 2 -+ i pi 10^(-30) were both 2, and its <= 0 was { 2 }. The root is enclosed past the working
                // digits. So is a rational root beside it, which a root nearer it than the working digits
                // rounds to: the roots 1/3 and 1/3 +- 10^(-60) of a cubic were each answered 1/3.
                // https://github.com/asc-community/AngouriMath/issues/2885
                // https://github.com/asc-community/AngouriMath/issues/2913
                return genuine && downcasted.RealPart is Rational && downcasted.ImaginaryPart is Rational
                       && !PolynomialSolver.ShownApartPastTheWorkingDigits(root, downcasted)
                       ? downcasted : root.InnerSimplified;
            }

            MultithreadingFunctional.ExitIfCancelled();

            switch (expr)
            {
                case Minusf(var subtrahend, var minuend) when !minuend.ContainsNode(x) && compensateSolving:
                    if (subtrahend == x)
                        return new[] { minuend }.ToSet();
                    Entity? lastChild = null;
                    foreach (var child in subtrahend.DirectChildren)
                        if (child.ContainsNode(x))
                            if (lastChild is null)
                                lastChild = child;
                            else goto default;
                    if (lastChild is null)
                        goto default;
                    // TODO: optimize?
                    return subtrahend.Invert(minuend, lastChild)?.Select(result => Solve(lastChild - result, x, compensateSolving: true)).Unite();
                // A power is zero exactly where its base is, so f(x)^n = 0 has the roots of
                // f(x) = 0 and no others. Routing it that way rather than leaving it to the
                // replacement machinery below is what makes it answer *identically* to the
                // equation it is: without this (x^2 + x + 1)^2 = 0 is answered
                // { -1/2 + -sqrt(-3/4), -1/2 + sqrt(-3/4) } where x^2 + x + 1 = 0 gives
                // { (-1 - sqrt(-3))/2, (-1 + sqrt(-3))/2 }, and takes about four times as
                // long to get there. https://github.com/asc-community/AngouriMath/issues/744
                //
                // Only for an exponent that is a positive number and free of x. A negative
                // one is never zero, and one that moves with x is a different equation; both
                // are left to the inversion below, which is what has always answered them.
                case Powf(var @base, var power)
                    when @base.ContainsNode(x) && !power.ContainsNode(x)
                         && power.Evaled is Real { IsPositive: true }:
                    return Solve(@base, x, compensateSolving);
                // Inverting isolates x only where x occurs once, which is what Invert's own
                // documentation requires and what this case did not check. Given
                // sin(x^2 + x) = 0 it inverted the sine, then the sum, then the square, and
                // handed back { +-sqrt(2*pi*n_1 - x), ... } -- the equation rearranged rather
                // than solved, since the x left on the right stayed where it stood. Where the
                // variable occurs more than once, the replacement machinery below is what
                // answers: it solves sin(t) = 0 and then t = x^2 + x for each root, which is
                // how the same equation written cos(x^2 + x + 1) = 1 was answered correctly
                // all along -- a right-hand side of zero is the only reason this case was
                // reached at all. https://github.com/asc-community/AngouriMath/issues/744
                case Function when expr.Nodes.Count(node => node == x) == 1:
                    return expr.Invert(0, x)?.Select(ent => TryDowncast(expr, x, ent)).ToSet();
                // Solved knowing the condition, as a provided expression is differentiated: the
                // roots are filtered by it anyway, and what holds under it can be stated by it.
                // https://github.com/asc-community/AngouriMath/issues/212
                case Providedf(var expression, var predicate):
                    return EquationSolver.FilterRoots(TreeAnalyzer.Assuming(predicate, () => Solve(expression, x, compensateSolving)), predicate, x);
                case Piecewise p:
                    return EquationSolver.SolvePiecewise(p, x, (e, x) => Solve(e, x, compensateSolving));
                // A quotient is zero exactly where its numerator is and its denominator is not
                // zero: (x^2 - x)/(x^2 + x) = 0 is x = 1, x = 0 being a zero of both. Left to the
                // spellings below, (18x^2 - 3x^3 - 4x^4 + x^5)/(9x^2 - 6x^4 + x^6) = 0 was taken
                // by a substitution t = x^2 into powers t^(3/2) and t^(5/2) and given to Newton's
                // method, which answered three near-copies of 3 beside it and left out -2. Only
                // where the numerator's roots are finitely many numbers, each of which can be put
                // into the denominator; anything else is left to the routes below.
                //
                // And where they are families, each family is met with the quotient's poles as a
                // product's are, below. Left to the routes below, a quotient of sines and cosines
                // whose slopes have a ratio that is not rational, sin(2x/pi) / sec(2x + 1/2), is no
                // polynomial in one e^(i u x), and its numerator's family pi^2 n / 2 was reached
                // only by way of conditions or Newton's method.
                // https://github.com/asc-community/AngouriMath/issues/2882
                case Divf(var numerator, var denominator)
                    when numerator.ContainsNode(x) && denominator.ContainsNode(x)
                         && Solve(numerator, x, compensateSolving) is FiniteSet zeros
                         && zeros.All(root => !root.Vars.Any() || IsAFamilyOfThisSolve(root)):
                {
                    var quotient = expr;
                    bool IsAZeroOfTheQuotient(Entity root)
                        => denominator.Substitute(x, root) is var divisor && divisor.Evaled is not Complex value
                           || value.IsFinite && !(value is Rational rational ? rational.IsZero : IsZero(value))
                           // One that is not 0 and is nearer it than the working digits tell, as 1 - erf(20).
                           // https://github.com/asc-community/AngouriMath/issues/3102
                           || value.IsFinite && Entity.IsARationalOnlyRoundingMade(divisor, Integer.Zero);
                    List<Entity>? poles = null;
                    var kept = new List<Entity>();
                    foreach (var root in zeros)
                        if (!root.Vars.Any())
                        {
                            if (IsAZeroOfTheQuotient(root) && WhereItHasAValue(quotient, x, root) is { } there)
                                kept.Add(there);
                        }
                        else
                            kept.AddRange(SolutionParameters.AwayFromPoles(root, poles ??= PolesOf(quotient, x, compensateSolving),
                                member => IsAZeroOfTheQuotient(member) ? WhereItHasAValue(quotient, x, member) : null, quotient, x));
                    return kept.ToSet();
                }
                // A product is zero exactly where one of its factors is. Without this the
                // factors are expanded back into a polynomial and the equation is answered
                // by the general formula for whatever degree that turns out to be, so
                // (x - 1)(x^2 - 3) = 0 -- handed over already factored -- came back as two
                // nested cube roots of 26 + 18i rather than as 1 and +-sqrt(3).
                // https://github.com/asc-community/AngouriMath/issues/272
                //
                // A factor free of x contributes no roots. It could still be zero itself,
                // which would make every x a solution, but that is a reading the solver
                // does not take anywhere else either: a * (x^2 - 3) = 0 already answered
                // +-sqrt(3) by dividing a out, so nothing changes here.
                case Mulf(var left, var right) when left.ContainsNode(x) || right.ContainsNode(x):
                {
                    var factors = new List<Entity>(2);
                    if (left.ContainsNode(x)) factors.Add(left);
                    if (right.ContainsNode(x)) factors.Add(right);
                    var product = expr;
                    // Zeroing one factor makes the product zero only where the others are
                    // defined: x * (1/x) is undefined at 0, not zero there. This has to be
                    // checked here rather than left to the verification every solver shares,
                    // because that deliberately keeps a root whose residual does not
                    // evaluate to a number at all -- a root is only dropped on positive
                    // evidence, and NaN is not evidence (see SolveStatement.IsSpurious).
                    // And 0 times anything with a name in it evaluates to 0, so the value does not say it for
                    // a product with a name: x (ln(x) - a) at 0 is 0 (-oo - a), and evaluates to 0. The
                    // product's domain condition does.
                    // https://github.com/asc-community/AngouriMath/issues/3091
                    // A root can have a parameter in its condition alone: abs(x) = 0 is 0 provided r_1 in RR.
                    // https://github.com/asc-community/AngouriMath/issues/3109
                    bool ProductIsDefinedAt(Entity root)
                        => (root is Providedf(var bare, _) ? bare : root) is var value && value.Vars.Any()
                           || (product.Substitute(x, value).Evaled is not Complex there || there.IsFinite)
                              && WhereItHasAValue(product, x, root) is not null;
                    var fromFactors = factors.Select(factor => Solve(factor, x, compensateSolving)).Unite();
                    // Collapsed first: uniting sets builds a Unionf, and the roots cannot be
                    // looked at one at a time until it is a finite set again. Where a factor was not
                    // solved, the roots of the others are: x (x^a - b) = 0.
                    if (fromFactors.InnerSimplified is not FiniteSet found)
                        return WhereTheProductIsDefined(fromFactors);
                    return WhereTheProductIsDefined(found);

                    Set WhereTheProductIsDefined(Set roots)
                        => roots switch
                        {
                            FiniteSet listed => ThoseWhereTheProductIsDefined(listed),
                            Unionf(Set one, Set other) => MathS.Union(WhereTheProductIsDefined(one), WhereTheProductIsDefined(other)),
                            _ => roots
                        };

                    // A family is checked member by member against the poles, which are where
                    // the product's domain condition fails: tan(x) cos(x) = 0 is pi n, not also
                    // pi/2 + 2 pi n, where the tangent has no value, and ln(x) sin(x) = 0 has no
                    // root at 0. https://github.com/asc-community/AngouriMath/issues/2852
                    Set ThoseWhereTheProductIsDefined(FiniteSet listed)
                    {
                        List<Entity>? poles = null;
                        var kept = new List<Entity>();
                        foreach (var root in listed)
                            if (!(root is Providedf(var value, _) ? value : root).Vars.Any(IsAParameterOfThisSolve))
                            {
                                if (ProductIsDefinedAt(root) && WhereItHasAValue(product, x, root) is { } there)
                                    kept.Add(there);
                            }
                            else
                                kept.AddRange(SolutionParameters.AwayFromPoles(root, poles ??= PolesOf(product, x, compensateSolving),
                                    member => ProductIsDefinedAt(member) ? WhereItHasAValue(product, x, member) : null, product, x));
                        return kept.ToSet();
                    }
                }
                default:
                    break;
            }

            // An equation in trigonometric functions of a x + b with real slopes, two of them with a
            // ratio that is not rational, is no polynomial in one e^(i u x), and a root of it is one of
            // infinitely many with no common period; what a product or a quotient of such factors has
            // is answered factor by factor above. The routes below found finitely many of them, by
            // Newton's method, and asked the same of every spelling of the equation on the way:
            // sin(x/2) + sin(x/pi) = 0 was answered as the five roots near 0.
            // https://github.com/asc-community/AngouriMath/issues/2882
            if (TrigonometricSolver.HasIncommensurateSlopes(expr, x))
                return Unsolved(expr, x);

            // The same equation written out as a sum. Where a rational root can be divided
            // out, what is left is a polynomial of lower degree, and the factors are then
            // solved one at a time by the case above -- which is how x^3 - x^2 - 3x + 3 is
            // answered exactly, and how a quintic is answered at all.
            // https://github.com/asc-community/AngouriMath/issues/272
            if (Functions.PolynomialFactoring.TrySplitOffRationalRoots(expr, x, out var split)
                && split is Mulf)
                return Solve(split, x, compensateSolving);

            // A polynomial with no rational root at all may still factor, and then each
            // factor is a lower-degree equation the product case above answers exactly.
            // x^5 + 2x^3 - 2x^2 - 4 is (x^2 + 2)(x^3 - 2): three of its five roots are
            // cube roots of two, which no search for a rational root can reach and which
            // the general machinery below reaches only numerically, if at all.
            // Degree four and up, and not two-termed -- see IsWorthFactoringToSolve for why
            // anything smaller has already been dealt with by the line above.
            // https://github.com/asc-community/AngouriMath/issues/746
            if (Functions.PolynomialFactorization.IsWorthFactoringToSolve(expr, x)
                && Functions.PolynomialFactorization.TryFactorIntoIrreducibles(expr, x, out var factored)
                && factored is Mulf)
                return Solve(factored, x, compensateSolving);

            if (PolynomialSolver.SolveAsPolynomial(expr, x, out var isIdentity, out var monomials) is { } poly)
            {
                var formulas = poly.ToList();
                if (monomials is null || RootsWhoseValuesMiss(expr, x, monomials, formulas, out _) is not { } missed)
                    return formulas.Select(e => TryDowncast(expr, x, e.InnerSimplified)).ToSet();
                if (WithTheMissedRootByTheProduct(expr, x, monomials, formulas, missed) is { } exact)
                    return exact.Select(e => TryDowncast(expr, x, e)).ToSet();
                return RootsInPlaceOfFormulasThatMiss(expr, x) is { } numericRoots
                    ? numericRoots.Select(ent => TryDowncast(expr, x, ent)).ToSet()
                    : Unsolved(expr, x);
            }
            if (isIdentity)
                return MathS.Sets.C;

            // A linear function times an exponential of another, by the Lambert W function: x e^x = 2
            // is lambertw(2), on every branch over the complex numbers. Answered with no roots only
            // where none is real. Ahead of the spellings and the exponential solvers, which reach
            // x 2^x = 5 through a decimal; it needs an exponential, so no polynomial is answered here,
            // and a factor linear in x, so a sum of exponentials is still theirs. https://github.com/asc-community/AngouriMath/issues/2182
            if (LambertWSolver.Solve(expr, x) is FiniteSet lambert)
                return (Set)lambert.Select(ent => TryDowncast(expr, x, ent)).ToSet().InnerSimplified;

            // A polynomial whose coefficients are constants, and whose roots the Durand-Kerner iteration
            // has already found would not come apart, is not solved by any spelling of it either: the
            // routes above have declined, and the spellings below only reach it again. Asking each of
            // them took sin(3x) + cos(x/2 + pi/4) = 0, whose polynomial in t = e^(i x/2) has a double
            // root, past 20 seconds. https://github.com/asc-community/AngouriMath/issues/2888
            if (MathS.Settings.AllowNewton && expr.Vars.Count == 1
                && Algebra.NumericalSolving.DurandKerner.IsKnownToCluster(expr, x, MathS.Settings.DecimalPrecisionContext.Value))
                return Unsolved(expr, x);

            // If the replacement isn't one-variable one,
            // then solving over replacements is already useless,
            // so we skip this part and go to other solvers
            var rootsOfAReplacementNotFound = false;
            if (!compensateSolving)
            {
                var newVar = Variable.CreateTemp(expr.Vars);
                // Here we find all possible replacements and find one that has at least one solution
                Set? unsettled = null;
                var noReplacementRoot = false;
                var inOneLine = InOneLine(expr, x);
                foreach (var alt in inOneLine is null ? SpellingsToSolveOver(expr) : SpellingsToSolveOver(expr).Prepend(inOneLine))
                {
                    MultithreadingFunctional.ExitIfCancelled();
                    if (!alt.ContainsNode(x))
                        // There are either 0 or +oo solutions, and which of the two it is
                        // is decided by whether what is left of the equation is zero.
                        return alt.Evaled is Complex { IsZero: true } ? MathS.Sets.C : Set.Empty;
                    var minimumSubtree = TreeAnalyzer.GetMinimumSubtree(alt, x);
                    if (minimumSubtree == x)
                        continue;
                    // Here we are trying to solve for this replacement. Over the reals the
                    // replacement is real only where the subtree it stands for is real at every
                    // real x: i x is not, and e^u = -1 has the real root pi for u = i x. Where it
                    // is not, the replacement is solved over the complex numbers, and the roots
                    // in x are read over the reals when they are solved for below.
                    // https://github.com/asc-community/AngouriMath/issues/2425
                    // Where it is, a replacement with no real root is an x with none: e^(x^2) = -1.
                    // And over the complex numbers alike, since a root x gives its subtree as a
                    // root of the replacement: cos(arcsin(t)) = -1/2 has none, so neither has
                    // cos(arcsin(2x - 1)) = -1/2, which was left unsolved for it.
                    // https://github.com/asc-community/AngouriMath/issues/2711
                    Entity solutionsSet;
                    var readOverTheReals = MathS.Settings.Codomain.Value == Core.Domain.Real;
                    // And so where the subtree is real wherever it has a value over the reals, as it has at a
                    // root: e^(x + 1 - sqrt(x)) = e^(5/3) replaced x + 1 - sqrt(x), not real below 0, and was
                    // answered at 5/3 + 2 pi i n for every whole n. https://github.com/asc-community/AngouriMath/issues/3003
                    var realReplacement = readOverTheReals && (TreeAnalyzer.IsRealValued(minimumSubtree, x)
                        || TreeAnalyzer.IsKnownToBeReal(x) && SolutionParameters.IsRealWithItsParameters(minimumSubtree, x)
                        || SolutionParameters.IsRealWhereItHasAValue(minimumSubtree, x));
                    // The spelling in one line is asked for exact roots only: Newton's method finds some of the roots there are,
                    // and others from another spelling, so it is left to the equation as it was written.
                    // https://github.com/asc-community/AngouriMath/issues/3110
                    using (ReferenceEquals(alt, inOneLine) ? MathS.Settings.AllowNewton.Set(false) : (IDisposable?)null)
                    {
                        if (readOverTheReals && !realReplacement)
                            using (MathS.Settings.Codomain.Set(Core.Domain.Complex))
                                solutionsSet = Solve(alt.Substitute(minimumSubtree, newVar), newVar).InnerSimplified;
                        // And where x is known real, as a system's unknowns are while it is solved over the reals,
                        // so is the replacement for a subtree real at every real x: abs(x - y) = a, x + y = b
                        // replaced x - y, and answered a e^(i r_1) for it. https://github.com/asc-community/AngouriMath/issues/2908
                        else if (realReplacement && TreeAnalyzer.IsKnownToBeReal(x))
                            solutionsSet = TreeAnalyzer.Assuming(newVar.In(Core.Domain.Real),
                                () => Solve(alt.Substitute(minimumSubtree, newVar), newVar).InnerSimplified);
                        else
                            solutionsSet = Solve(alt.Substitute(minimumSubtree, newVar), newVar).InnerSimplified;
                    }
                    // An equation every value of the replacement satisfies is one that every x does: a sin(x) = a sin(x) is
                    // a t = a t. https://github.com/asc-community/AngouriMath/issues/3088
                    if (solutionsSet == MathS.Sets.C)
                        return MathS.Sets.C;
                    // A polynomial or a quotient of them in the subtree that is left unsolved has roots that were not found, and
                    // the search below would find some of the x for some of them.
                    if (solutionsSet is ConditionalSet && MathS.Settings.AllowNewton && expr.Vars.Count == 1
                        && HasRootsNotFound(alt.Substitute(minimumSubtree, newVar), newVar))
                        rootsOfAReplacementNotFound = true;
                    if (solutionsSet is FiniteSet { IsSetEmpty: true })
                    {
                        // A real replacement with no real root settles it, and another spelling is not asked:
                        // cos(sqrt(x) - y) = -3 has none for sqrt(x), and its spelling through cos(sqrt(x)) cos(y)
                        // and sin(sqrt(x)) sin(y) was answered with logarithms that are real nowhere.
                        // https://github.com/asc-community/AngouriMath/issues/3010
                        if (realReplacement)
                            return Set.Empty;
                        // Nor where x cancels, and what is left is not 0: (a tan(x) + b) / (tan(x) - c) = a is
                        // (a c + b) / (tan(x) - c) = 0, which the spellings in e^(i x) took seconds not to find a root of.
                        // https://github.com/asc-community/AngouriMath/issues/3088
                        if (alt.Vars.Any(name => name != x) && IdenticalZero.LeavesNoRootIn(alt, x))
                            return Set.Empty;
                        // Nor where the subtree is a line in x and there is a name beside it. The equation in the replacement is
                        // the one without the shift, which is solved, and another spelling takes the line apart:
                        // (cos(x - a) - 1) / sin(x - a) has no root for x - a, each zero of the dividend being one of the divisor,
                        // and through sin(a) and cos(a) it was answered with logarithms equal to a + 2 pi n, not shown to be
                        // zeros of the divisor. https://github.com/asc-community/AngouriMath/issues/3110
                        if (alt.Vars.Any(name => name != x) && !minimumSubtree.Differentiate(x).InnerSimplified.ContainsNode(x))
                            return Set.Empty;
                        noReplacementRoot = true;
                    }
                    if (solutionsSet is FiniteSet { IsSetEmpty: false } enums)
                    {
                        // Over the reals, a replacement solved over the complex numbers can be a line
                        // L + c n in a whole n with c off the real line, of which the subtree is real
                        // at some n alone: e^(x + 1 - sqrt(x)) = e^(5/3) was answered at every whole n,
                        // and is real at n = 0 alone. Those roots are read where x is real, and where
                        // they are not decided the equation is left unsolved rather than answered with
                        // members that are not real. https://github.com/asc-community/AngouriMath/issues/3003
                        var undecided = false;
                        Set RootsOf(Entity solution)
                        {
                            if (readOverTheReals && !realReplacement)
                            {
                                if (SolutionParameters.RealRootsAlongALine(minimumSubtree, solution, x, out var notDecided) is { } real)
                                    return real;
                                undecided |= notDecided;
                            }
                            var roots = Solve(minimumSubtree - solution, x, compensateSolving: true);
                            // A subtree real at every real x is the replacement's root at a real root in x, so each root
                            // in x is real only where that root is: sin(x y) + cos(x y) = 2 y has x y = ln(w) / i + 2 pi n,
                            // real only where 4 y^2 - 2 <= 0, and its roots in x were answered at every y. So is a real
                            // multiple of the square root of such a subtree, which over the reals is real at a real root:
                            // sqrt(x) = a - 1 + i a has no real root, -1 being one only through sqrt(-1) = i.
                            // https://github.com/asc-community/AngouriMath/issues/3010
                            if (realReplacement && !EquationSolver.IsSolvingASystem && !roots.IsSetEmpty
                                && (IsRealAtEveryRealX(minimumSubtree) || IsARealMultipleOfASquareRoot(minimumSubtree))
                                && StatementSolver.WhereAReplacementRootIsReal(solution) is { } whereReal
                                && whereReal is not Entity.Boolean { Value: true })
                            {
                                return whereReal is Entity.Boolean { Value: false } ? Set.Empty : Within(roots, whereReal);
                            }
                            // Any other subtree can take a value that is not real at a real root, as ln(x) is i pi at -1, so
                            // its roots in x are not read through the replacement's root. Each is real where its imaginary
                            // part is 0, and where the replacement's root is written through a number off the real line no
                            // later shape reads it: sin(x + sqrt(x)) + cos(x + sqrt(x)) = y + 1 has the roots of
                            // x + sqrt(x) = ln(w) / i + 2 pi n, provided only that they solve it, and at y = 21/10 and n = 0
                            // one is 0.1035 + 0.8201 i. https://github.com/asc-community/AngouriMath/issues/3010
                            if (realReplacement && !EquationSolver.IsSolvingASystem && roots is FiniteSet { IsSetEmpty: false } listedRoots
                                && solution.Nodes.Any(node => !node.Vars.Any() && node is Complex and not Real))
                            {
                                var real = new List<Entity>();
                                foreach (var root in listedRoots)
                                    switch (StatementSolver.WhereItsImaginaryPartVanishes(root))
                                    {
                                        case Entity.Boolean { Value: false }:
                                            break;
                                        case Entity.Boolean { Value: true }:
                                            real.Add(root);
                                            break;
                                        case var whereZero:
                                            real.AddRange((FiniteSet)Within(new[] { root }.ToSet(), whereZero));
                                            break;
                                    }
                                return real.ToSet();
                            }
                            return roots;
                        }
                        bool IsRealAtEveryRealX(Entity subtree)
                            => TreeAnalyzer.IsRealValued(subtree, x) || TreeAnalyzer.IsKnownToBeReal(x) && SolutionParameters.IsRealWithItsParameters(subtree, x);
                        bool IsARealMultipleOfASquareRoot(Entity subtree)
                            => subtree switch
                            {
                                Mulf(var number, var rest) when !number.Vars.Any() && number.Evaled is Real { IsFinite: true, IsZero: false } => IsARealMultipleOfASquareRoot(rest),
                                Mulf(var rest, var number) when !number.Vars.Any() && number.Evaled is Real { IsFinite: true, IsZero: false } => IsARealMultipleOfASquareRoot(rest),
                                Powf(var radicand, Rational { ERational: var half }) => half.Numerator.Equals(EInteger.One) && half.Denominator.Equals(EInteger.FromInt32(2)) && IsRealAtEveryRealX(radicand),
                                _ => false,
                            };
                        // Each listed root provided the condition as well, where it has not that condition already; a set
                        // of another kind is kept as it is.
                        static Set Within(Set roots, Entity condition)
                            => roots switch
                            {
                                FiniteSet listed => listed.Select(root => root is Providedf(var expression, var already)
                                    ? StatementSolver.HasTheConjunct(already, condition) ? root : expression.Provided(StatementSolver.Conjoined(already, condition))
                                    : root.Provided(condition)).ToSet(),
                                Unionf(Set left, Set right) => MathS.Union(Within(left, condition), Within(right, condition)),
                                _ => roots,
                            };
                        searchMissedARealRoot = false;
                        var solutions = enums.Select(RootsOf).ToList().Unite().InnerSimplified;
                        // Nor is another spelling asked where the search is known to have missed a root: it is no nearer to them there,
                        // and (x^71 - 3x^70 + x^2 - 2x - 2)/(x - 3), one of x^70 + x + 1 + 1/(x - 3), takes it minutes.
                        if (undecided || searchMissedARealRoot)
                            return Unsolved(expr, x);
                        if (solutions is FiniteSet els)
                            return els.Select(ent => TryDowncast(expr, x, ent)).ToSet();
                        else if (solutions is Set { IsSetEmpty: false } set)
                            // A set that is not finite is an answer nothing settled -- a
                            // condition, or a union with one in it -- and another spelling
                            // may settle it: x^4 * x^y - 2 as written comes back as a
                            // condition, and the spelling x^(4 + y) - 2 comes back as a root.
                            // Kept in case no spelling does better.
                            unsettled ??= set;
                    }
                }
                if (unsettled is { } condition)
                    return condition;
                if (noReplacementRoot)
                    return Set.Empty;
                // // //
            }

            // An equation in both sin(u) and cos(u), where one of them appears only at even
            // powers, is a polynomial in the other once cos^2 is written as 1 - sin^2 -- and
            // the replacement machinery above then solves it as one. This has to come before
            // the trigonometric solver, which writes both in terms of e^(i u) and so answers
            // a quadratic in sin(a x) with a quartic in e^(i a x).
            // https://github.com/asc-community/AngouriMath/issues/270
            // Solved without compensation, whatever this call was given. The rewrite keeps
            // the whole left-hand side of `... = 0` rather than peeling a constant off it,
            // so there is nothing to compensate -- and compensating skips the replacement
            // machinery, which is the only thing that can solve what the rewrite produces.
            // Passed `true`, this fired, produced `1 - sin(x)^2 + sin(x)` and then answered
            // it through the exponential solver anyway, which is the route it exists to
            // avoid. What comes back mentions only one of the two functions, but the
            // simplifier's spellings of it can give the other back -- 1 - sin(x)^2 is cos(x)^2
            // -- and that spelling reaches this rewrite again: the same question, which
            // SolveInverting does not ask again inside itself.
            // https://github.com/asc-community/AngouriMath/issues/2680
            if (TrigonometricSolver.TryRewriteInOneFunction(expr, x, out var inOneFunction)
                && Solve(inOneFunction, x) is FiniteSet { IsSetEmpty: false } elsPythagorean)
                return (Set)elsPythagorean.Select(ent => TryDowncast(expr, x, ent)).ToSet().InnerSimplified;

            // if no replacement worked, try trigonometric solver
            if (TrigonometricSolver.TrySolveLinear(expr, x, out var trig, out var unsolvedPolynomial) && trig is FiniteSet elsTrig)
                return (Set)elsTrig.Select(ent => TryDowncast(expr, x, ent)).ToSet().InnerSimplified;
            if (unsolvedPolynomial)
                return Unsolved(expr, x);
            // // //

            MultithreadingFunctional.ExitIfCancelled();

            // Two powers of numeric bases, by logarithms -- before the multiplicative solver,
            // which reaches the same equations by a substitution that goes through a decimal.
            // https://github.com/asc-community/AngouriMath/issues/1007
            if (ExponentialSolver.SolveTwoPowersOfNumericBases(expr, x) is { } expTwo
                && expTwo is FiniteSet elsExpTwo && (elsExpTwo.Any() || MathS.Settings.Codomain.Value == Core.Domain.Real))
                return (Set)elsExpTwo.Select(ent => TryDowncast(expr, x, ent)).ToSet().InnerSimplified;
            // // //

            // if no trigonometric rules helped, try exponential-multiplicative solver
            if (ExponentialSolver.SolveMultiplicative(expr, x) is { } expMul && expMul is FiniteSet elsExpMul)
                return (Set)elsExpMul.Select(ent => TryDowncast(expr, x, ent)).ToSet().InnerSimplified;
            // // //

            // if no exponential-multiplicative rules helped, try exponential-linear solver
            if (ExponentialSolver.SolveLinear(expr, x, out var hasRootsNotFound) is { } expLin && expLin is FiniteSet elsExpLin)
                return (Set)elsExpLin.Select(ent => TryDowncast(expr, x, ent)).ToSet().InnerSimplified;
            // // //

            // if no exponential-linear rules helped, common denominator might help
            if (CommonDenominatorSolver.TrySolveGCD(expr, x, out var commonDenom) && commonDenom is FiniteSet elsCd)
                return (Set)elsCd.Select(ent => TryDowncast(expr, x, ent)).ToSet().InnerSimplified;
            // // //

            // if we have fractioned polynomials
            if (FractionedPolynoms.TrySolve(expr, x, out var fractioned) && fractioned is FiniteSet elsFracs)
                return (Set)elsFracs.Select(ent => TryDowncast(expr, x, ent)).ToSet().InnerSimplified;
            // // //

            // A polynomial with rational coefficients that no route above writes in closed form has
            // all its roots by the Durand-Kerner iteration, which settles every root of each square-free
            // part at once or answers nothing. Newton's method is started inside a bounded region, and
            // answered the roots it found there as though they were all: x^5 - 30x^4 + 1 = 0 has a root
            // near 30, and was answered with one root of its five. It is numerical, so it is asked
            // only where Newton's method would have been: turning that off asks for analytical answers.
            // So does one whose coefficients are real constants, sqrt(2) or pi among them, which
            // Newton's method left the same way: x^5 + 37x^4 - 4x^2 - 2 sqrt(2) x + 4 = 0 has a root
            // near -18.5, and was answered with four roots of its five. And so does one whose
            // coefficients are complex constants, e^i among them, or with negative powers of x, which
            // is what an equation in sines and cosines is in t = e^(i u x): cos(3x/2 + 1) - cos(x/3) = 1/2
            // is of degree 18 in t = e^(i x/6), and Newton's method answered 8 of its 18 roots.
            // https://github.com/asc-community/AngouriMath/issues/2888
            var clustered = false;
            if (MathS.Settings.AllowNewton && expr.Vars.Count == 1
                && (SumOverSet.NumericRoots(expr, x)
                    ?? RootsOfAPolynomialWithNonRealCoefficients(expr, x)
                    ?? Algebra.NumericalSolving.DurandKerner.RootsOf(expr, x, MathS.Settings.DecimalPrecisionContext.Value, out clustered)) is { Count: > 0 } numeric)
                return numeric.Select(ent => TryDowncast(expr, x, ent)).ToSet();

            // An identity is satisfied by every x, and not by the points a numerical search
            // starts from: `sqrt(x)^2 - x` is zero wherever it is evaluated, so every start of
            // Newton's grid converged at once and each was kept, two hundred numbers for an
            // equation every number satisfies. Asked of the simplifier here, where every
            // analytical route has declined, since it is a whole simplification; and only an
            // unconditional zero, since `(x^2 - 1)/(x - 1) - x - 1` is zero for every x but 1.
            // https://github.com/asc-community/AngouriMath/issues/1420
            // Nor is a quotient of polynomials asked whose numerator has a coefficient that is not 0:
            // (x^71 - 3x^70 + x^2 - 2x - 2)/(x - 3), a spelling of x^70 + x + 1 + 1/(x - 3), does not simplify in a minute.
            if (expr.Vars.Count == 1 && !IsAQuotientThatIsNotZero(expr, x) && expr.Simplify() is Integer { IsZero: true })
                return MathS.Sets.C;

            // An expression real for every complex x -- x only ever inside a modulus -- is one
            // real condition on the two real unknowns x is made of, so what solves it is a
            // curve: |x - 2| = |x - 3| is the line Re x = 5/2. Newton's method would find points
            // of it and answer them as the set. Left unsolved; over the reals it is solved by
            // cases, above. https://github.com/asc-community/AngouriMath/issues/1573
            if (ModulusSolver.IsRealForEveryComplex(expr, x))
                return Unsolved(expr, x);

            // Over the complex numbers, x inside a modulus or another function that is not
            // holomorphic and outside it as well is not the search's either: Newton's method
            // assumes a holomorphic function, and its near-copies of a root came back as roots.
            // Left unsolved where it is not solved in the parts of x, above; over the reals it is
            // solved by cases. https://github.com/asc-community/AngouriMath/issues/2139
            if (MathS.Settings.Codomain.Value != Core.Domain.Real && ModulusSolver.IsInsideAndOutsideAFunctionThatIsNotHolomorphic(expr, x))
                return Unsolved(expr, x);

            // Over the reals, a polynomial in x and in moduli of polynomials is solved by cases, above, each piece a
            // polynomial; where that declined, a root of a piece was not decided, and Newton's method can miss what the
            // cases could not decide. Its answer is kept only where every number in it is real and a root: for
            // x^4 - 10 x^2 - |x| + 10^-70 = 0 it came back with 0 beside the roots near 3.21, which is none, in place of
            // the two near 10^-70, and |x| + x^2 = 10^-120 with six numbers off the real line. Those are left unsolved;
            // |x - 1| + x^2 = 1 + 10^-40, whose roots it finds, is still answered.
            // https://github.com/asc-community/AngouriMath/issues/2777
            var solvedByCases = MathS.Settings.Codomain.Value == Core.Domain.Real && ModulusSolver.IsAPolynomialInModuliOfPolynomials(expr, x);

            // A quotient of polynomials is zero where its numerator is and none of its denominators
            // is, and that is decided exactly; Newton's method below crawls to a repeated root and
            // stops short of it, which no check can then tell from a root beside a pole.
            // https://github.com/asc-community/AngouriMath/issues/2853
            Entity? unsettledNumerator = null;
            if (expr.Vars.Count == 1 && RootsOfAQuotientOfPolynomials(expr, x, out unsettledNumerator) is { } ofTheQuotient)
                return ofTheQuotient is FiniteSet quotientRoots
                    ? quotientRoots.Select(root => TryDowncast(expr, x, root)).ToSet()
                    : ofTheQuotient;

            // A numerical search that comes back with nothing has not shown there is
            // nothing to find: Newton's method is started from finitely many points inside
            // a bounded region, so an empty result is a fact about the search rather than
            // about the equation. Where it does find roots the answer is theirs, unchanged.
            // And one the compiler has no form for -- `floor(x)`, or the derivative `max(x, 1)`
            // has -- is not the search's to run, and is left unsolved rather than thrown out of
            // `Solve`. https://github.com/asc-community/AngouriMath/issues/1603
            // And a polynomial whose coefficients are constants has as many roots as its degree, so
            // where the search found fewer it has missed some, or met a repeated root it cannot tell
            // from a cluster, and where it found more it has answered near-copies of one, and the
            // answer is left unsolved: the Durand-Kerner iteration above declined to settle them,
            // x^5 - 2 sqrt(2) x^4 + 2 x^3 + pi x^2 - 2 sqrt(2) pi x + 2 pi = 0, which is
            // (x - sqrt(2))^2 (x^3 + pi), came back with a dozen numbers near sqrt(2), and
            // 3 sin(17x/9 + 3) + 2 sin(-11x/9 + pi/3) = 0, of degree 34 in t = e^(i x/9), came back
            // with 16 roots of its 34 while the iteration stopped at degree 32. Where the iteration
            // declined because two of its approximations would not come apart, the search cannot do
            // better, and is not asked: sin(3x) + cos(x/2 + pi/4) = 0 has a double root in
            // t = e^(i x/2), and asking it of each spelling of the polynomial took over 20 seconds.
            // https://github.com/asc-community/AngouriMath/issues/2888
            if (MathS.Settings.AllowNewton && expr.Vars.Count == 1 && clustered)
                return Unsolved(expr, x);
            // An equation in trigonometric functions of a x + b with real slopes that has a root has
            // infinitely many, and the search answers only the finitely many it finds. Those with no
            // common period are left unsolved above; this is the same for any that reach here.
            // https://github.com/asc-community/AngouriMath/issues/2882
            if (MathS.Settings.AllowNewton && expr.Vars.Count == 1 && TrigonometricSolver.IsPeriodicInRealLinearArguments(expr, x))
                return Unsolved(expr, x);
            if (MathS.Settings.AllowNewton && expr.Vars.Count == 1)
            {
                // How many roots a polynomial has is not known where it is not read, for its degree or its many constants,
                // and the search finds some of them without a sign that there are more.
                var most = DistinctRootsAtMost(expr, x);
                if (most is null && Algebra.NumericalSolving.DurandKerner.IsWrittenAsAPolynomial(expr, x)
                    || rootsOfAReplacementNotFound || hasRootsNotFound
                    || InARootOf(expr, x) is var (inTheRoot, root) && HasRootsNotFound(inTheRoot, root))
                    return Unsolved(expr, x);
                // Nor those of a quotient, x^70 + x + 1 + 1/(x - 3) = 0 being of degree 71. Over the reals it has few, which the search
                // can find: they are counted exactly where the coefficients are rational.
                if (unsettledNumerator is not null && HasRootsNotFound(unsettledNumerator, x))
                    return Unsolved(expr, x);
                var realRoots = unsettledNumerator is not null && MathS.Settings.Codomain.Value == Core.Domain.Real
                    ? RealRootsOfAQuotient(expr, x) : null;
                if (NumericalSolving.NewtonSolver.TrySolveNt(expr, x, MathS.Settings.NewtonSolver) is not { } roots
                    || WithRootsAtRadicandZeros(expr, x, roots.Select(ent => TryDowncast(expr, x, ent)).ToList()).ToSet() is not FiniteSet { IsSetEmpty: false } found
                    || solvedByCases && !AreRealRootsEach(found, expr, x))
                    return Unsolved(expr, x);
                if (most is { } count)
                    return found.Count == count ? found : Unsolved(expr, x);
                if (realRoots is { } real && found.Count(root => root.Evaled is Real) != real)
                {
                    searchMissedARealRoot = true;
                    return Unsolved(expr, x);
                }
                // Nor has one that found some, none of which is left once those off the real line, or where a condition
                // fails, are dropped: sin(x) = ln(x - 20) was answered { } over the reals, where 21.54... is a root.
                // https://github.com/asc-community/AngouriMath/issues/3226
                NumericalSolving.SearchedRoots.Note();
                return found;
            }

            return Unsolved(expr, x);
        }

        /// <summary>
        /// How many roots <paramref name="expr"/> has, counted with their multiplicities but for 0,
        /// which is counted once or not at all where it is excluded, where it is a polynomial in
        /// <paramref name="x"/>, with negative powers or without, whose coefficients are constants;
        /// <see langword="null"/> otherwise.
        /// </summary>
        internal static int? DistinctRootsAtMost(Entity expr, Variable x)
        {
            if (!Algebra.NumericalSolving.DurandKerner.TryGetMonomials(expr, x, out var monomials, out var zeroExcluded))
                return null;
            EInteger? lowest = null, highest = null;
            foreach (var monomial in monomials)
            {
                var (power, coefficient) = (monomial.Key, monomial.Value);
                if (coefficient.Vars.Count > 0 || coefficient.EvalNumerical() is not Complex { IsFinite: true } value)
                    return null;
                if (value.IsZero)
                    continue;
                lowest = lowest is null || power.CompareTo(lowest) < 0 ? power : lowest;
                highest = highest is null || power.CompareTo(highest) > 0 ? power : highest;
            }
            if (lowest is null || highest is null)
                return null;
            var count = highest.Subtract(lowest).Add(lowest.Sign > 0 && !zeroExcluded ? 1 : 0);
            return count.CanFitInInt32() ? count.ToInt32Checked() : null;
        }

        /// <summary>
        /// Whether <paramref name="root"/> is a family whose every parameter is a whole number this
        /// solve minted, so that <see cref="SolutionParameters.AwayFromPoles"/> can meet it with poles.
        /// </summary>
        private static bool IsAFamilyOfThisSolve(Entity root)
            => SolutionParameters.Current is { } scope
               && root.Vars.All(parameter => scope.IsOwnWholeParameter(parameter) && scope.SetOf(parameter) == MathS.Sets.Z);

        /// <summary>Whether <paramref name="name"/> is a parameter this solve minted, and not a name of the caller's.</summary>
        private static bool IsAParameterOfThisSolve(Variable name) => SolutionParameters.Current?.SetOf(name) is not null;

        /// <summary>
        /// <paramref name="root"/>, a root of a factor or of the dividend of <paramref name="expr"/>, where
        /// <paramref name="expr"/> has a value at it, by the condition that says where it has one with
        /// <paramref name="root"/> written for <paramref name="x"/>; <see langword="null"/> where it has none at any value
        /// of the names. Only an expression with a name besides <paramref name="x"/> is read: another's value at a number
        /// says it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>x (ln(x) - a)</c> has a value where <c>not x = 0</c>, so 0 is no root of it, and
        /// <c>(x - a) (ln(x - a) - 2)</c> where <c>not x - a = 0</c>, which at <c>a</c> is <c>not a - a = 0</c>.
        /// </para>
        /// <para>
        /// A condition that leaves out single values of the names, <c>not a = 0</c> for the root 0 of <c>x / (x - a)</c>, is
        /// not written, as it is not for <c>b / a</c> as the root of <c>a x = b</c>. One that leaves out more is: 0 is a root of
        /// <c>x (x^a - b)</c> provided <c>Re(a) &gt; 0</c>.
        /// </para>
        /// https://github.com/asc-community/AngouriMath/issues/3091
        /// </remarks>
        internal static Entity? WhereItHasAValue(Entity expr, Variable x, Entity root)
        {
            if (!expr.Vars.Any(name => name != x))
                return root;
            var (bare, condition) = root is Providedf(var expression, var predicate) ? (expression, predicate) : (root, (Entity?)null);
            if (SampleInDouble.HasAValue(expr, x, bare))
                return root;
            var there = AtTheRoot(expr.DomainCondition);
            if (there == Entity.Boolean.False)
                return null;
            if (there == Entity.Boolean.True || condition is not null && StatementSolver.HasTheConjunct(condition, there))
                return root;
            return bare.Provided(condition is null ? there : condition & there);

            // The condition at the root, with "not u = v" read as holding where u and v are not the same for every value of
            // the names, and as failing where they are.
            Entity AtTheRoot(Entity condition)
            {
                switch (condition)
                {
                    case Andf(var left, var right):
                        // What does not say anything of x is a condition on the equation, not on the root.
                        var one = left.ContainsNode(x) ? AtTheRoot(left) : Entity.Boolean.True;
                        var other = right.ContainsNode(x) ? AtTheRoot(right) : Entity.Boolean.True;
                        return one == Entity.Boolean.False || other == Entity.Boolean.True ? one
                               : other == Entity.Boolean.False || one == Entity.Boolean.True ? other
                               : one & other;
                    case Orf(var left, var right):
                        var (first, second) = (AtTheRoot(left), AtTheRoot(right));
                        return first == Entity.Boolean.True || second == Entity.Boolean.False ? first
                               : second == Entity.Boolean.True || first == Entity.Boolean.False ? second
                               : first | second;
                    case Notf(Equalsf(var left, var right)):
                        // 0^b is 0 wherever it has a value, which its own condition says: sin(x) / x^b has none at 0.
                        // https://github.com/asc-community/AngouriMath/issues/3096
                        var difference = (left - right).Substitute(x, bare).Replace(static node
                            => node is Powf(var @base, var exponent) && exponent.Vars.Any() && !@base.Vars.Any()
                               && @base.Evaled is Complex { IsZero: true } && !Entity.RestsOnARounding(@base) ? Integer.Zero : node);
                        return difference.Vars.Any() ? IdenticalZero.Of(difference) != IdenticalZero.Verdict.Yes
                               : difference.Evaled is not Complex { IsZero: true } || Entity.RestsOnARounding(difference);
                    default:
                        var simplified = condition.Substitute(x, bare).InnerSimplified;
                        return simplified.Evaled is Entity.Boolean decided ? decided : simplified;
                }
            }
        }

        /// <summary>
        /// What the domain condition of <paramref name="expr"/> says of <paramref name="x"/>, with <paramref name="root"/>
        /// written for it, or <see langword="null"/> where it says nothing of it.
        /// https://github.com/asc-community/AngouriMath/issues/3101
        /// </summary>
        internal static Entity? ConditionAt(Entity expr, Variable x, Entity root)
        {
            Entity? there = null;
            foreach (var part in PartsOfTheDomainCondition(expr, x))
            {
                var at = part.Substitute(x, root).InnerSimplified;
                if (at != Entity.Boolean.True && (there is null || !StatementSolver.HasTheConjunct(there, at)))
                    there = there is null ? at : there & at;
            }
            return there;
        }

        /// <summary>The conjuncts of the domain condition of <paramref name="expr"/> that say something of <paramref name="x"/>.</summary>
        internal static IEnumerable<Entity> PartsOfTheDomainCondition(Entity expr, Variable x)
        {
            var pending = new Stack<Entity>();
            pending.Push(expr.DomainCondition);
            while (pending.Count > 0)
                switch (pending.Pop())
                {
                    case Andf(var left, var right):
                        pending.Push(right);
                        pending.Push(left);
                        break;
                    case var part when part.ContainsNode(x):
                        yield return part;
                        break;
                }
        }

        /// <summary>
        /// The points and the families where <paramref name="expr"/> has no value, as far as its
        /// domain condition says it with <c>not u = v</c>, or with <c>u in ZZ implies u &gt;= 0</c>,
        /// the factorial's: the roots of each such <c>u = v</c>, and of <c>u = -1 - k</c> for whole
        /// <c>k &gt;= 0</c>, that are listed. A condition of another shape, or a root set that is not
        /// listed, gives none, so a member is kept that may be a pole rather than dropped.
        /// <c>tan(x) cos(x)</c> is defined where <c>not cos(x) = 0</c>, whose roots are
        /// <c>pi/2 + 2 pi n</c> and <c>-pi/2 + 2 pi n</c>, and <c>gamma(x)</c>, which is
        /// <c>(x - 1)!</c>, where <c>x - 1 in ZZ implies x - 1 &gt;= 0</c>: everywhere but <c>-k</c> for whole <c>k &gt;= 0</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2852
        /// </summary>
        internal static List<Entity> PolesOf(Entity expr, Variable x, bool compensateSolving = false)
            => PolesOf(expr, expr.DomainCondition, x, compensateSolving);

        /// <summary><see cref="PolesOf(Entity, Variable, bool)"/>, of the poles where <paramref name="condition"/>, a part of the domain condition, fails.</summary>
        internal static List<Entity> PolesOf(Entity expr, Entity condition, Variable x, bool compensateSolving = false)
        {
            var poles = new List<Entity>();
            var pending = new Stack<Entity>();
            pending.Push(condition);
            while (pending.Count > 0)
                switch (pending.Pop())
                {
                    case Andf(var left, var right):
                        pending.Push(left);
                        pending.Push(right);
                        break;
                    case Notf(Equalsf(var left, var right)) when left.ContainsNode(x) || right.ContainsNode(x):
                        if (Solve(left - right, x, compensateSolving).InnerSimplified is FiniteSet zeros)
                            poles.AddRange(zeros);
                        break;
                    // x^b has a value where not x = 0 or Re(b) > 0: 0 is where it may have none.
                    // https://github.com/asc-community/AngouriMath/issues/3096
                    case Orf(Notf(Equalsf(var left, var right)), _) when left.ContainsNode(x) || right.ContainsNode(x):
                        pending.Push(!left.EqualTo(right));
                        break;
                    case Impliesf(Inf(var argument, var integers), GreaterOrEqualf(var bounded, Integer { IsZero: true }))
                        when integers == MathS.Sets.Z && bounded == argument && argument.ContainsNode(x):
                        var k = SolutionParameters.Mint(expr, "k", MathS.Intersection(MathS.Sets.Z, MathS.Sets.Interval(Integer.Zero, true, Real.PositiveInfinity, false)));
                        if (Solve(argument + 1 + k, x, compensateSolving).InnerSimplified is FiniteSet negatives)
                            poles.AddRange(negatives);
                        break;
                }
            return poles;
        }

        /// <summary>
        /// Whether every member of <paramref name="found"/> is a real number that the check every solve's roots pass
        /// keeps as a root of <paramref name="expr"/>, and a rational one is a root exactly.
        /// </summary>
        private static bool AreRealRootsEach(FiniteSet found, Entity expr, Variable x)
        {
            foreach (var root in found)
            {
                if (root.Evaled is not Complex { IsFinite: true } value || !(value is Real || value.ImaginaryPart.EDecimal.IsZero))
                    return false;
                // A rational is a root exactly or not at all, and the equation at it is a rational: |x - 1| + x^2 = 1 + 10^-98
                // was answered { 0, 1 }, each leaving 10^-98, which the check below reads beside terms of 1 as rounding.
                if (root is Rational rational && expr.Substitute(x, rational).InnerSimplified is Rational { ERational.IsZero: false })
                    return false;
            }
            return StatementSolver.WithoutSpuriousRoots(found, expr, x) is FiniteSet kept && kept.Count == found.Count;
        }

        /// <summary>
        /// The positions of those of <paramref name="formulas"/>, the roots the formula for the degree
        /// writes for <paramref name="expr"/>, whose values miss: one far smaller than the largest that is a
        /// rational at which the polynomial is exactly not zero, or a number at which it is not zero beside
        /// its own terms there; <see langword="null"/> where none is shown to. <paramref name="monomials"/>
        /// are the polynomial's coefficients by power. <paramref name="read"/> is whether every value and
        /// coefficient was read, so that none is shown to miss because each was checked. Where
        /// <paramref name="only"/> is given, that root alone is checked, whatever its size.
        /// </summary>
        /// <remarks>
        /// A root much smaller than the others is what is left of terms near the large ones cancelling,
        /// and evaluation takes a difference under about half of its digits beside its terms for zero.
        /// x^4 - 10 x^2 + x + 10^-70 has a root near -10^-70, which the quartic formula writes as two
        /// square roots near 3.16 subtracted, and it simplified to 0, which failed the equation and was
        /// dropped as a spurious root: over the reals the answer lacked a root, and a modulus whose piece
        /// it is declined, which left x^4 - 10 x^2 - |x| + 10^-70 = 0 to Newton's method, which missed
        /// both roots near 10^-70. Near the edge of that rounding the difference is only partly lost:
        /// Cardano's root near 10^-50 of x^3 - 10 x^2 + x - 10^-50 evaluated to 4.9e-51. The polynomial is
        /// summed here term by term at the value, with no exponent floor, so the terms the value is a root
        /// beside are those at it, 10^-50 and not 10. Only a root a quarter of the digits or more below the
        /// largest is summed: one of the size of the others is not what a cancellation leaves, and summing
        /// every root was a tenth more allocation on solving x^2 + x + 1. The rounding is the decimals', a
        /// temporary reading before v3.
        /// https://github.com/asc-community/AngouriMath/issues/2777
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </remarks>
        private static List<int>? RootsWhoseValuesMiss(Entity expr, Variable x, Dictionary<EInteger, Entity> monomials, List<Entity> formulas,
            out bool read, int? only = null)
        {
            read = false;
            List<int>? missed = null;
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            var work = InternalAMExtensions.WithUnboundedExponents(context);
            var values = new Complex[formulas.Count];
            var largestRoot = EDecimal.Zero;
            for (var i = 0; i < formulas.Count; i++)
            {
                // Evaluated as the roots are taken below, which keeps the value for them.
                if (formulas[i].InnerSimplified.Evaled is not Complex { IsFinite: true } value)
                    return null;
                values[i] = value;
                largestRoot = EDecimal.Max(largestRoot, value.RealPart.EDecimal.Abs().Add(value.ImaginaryPart.EDecimal.Abs(), work));
            }
            var tolerance = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(context.Precision.ToInt32Checked() / 4)));
            var small = largestRoot.Multiply(tolerance, work);
            List<KeyValuePair<int, EDecimal>>? coefficients = null;
            for (var i = 0; i < formulas.Count; i++)
            {
                var (re, im) = (values[i].RealPart.EDecimal, values[i].ImaginaryPart.EDecimal);
                // A rational written as one is a root the formula found exactly.
                if (only is { } at ? i != at : formulas[i] is Rational || re.Abs().Add(im.Abs(), work).CompareTo(small) > 0)
                    continue;
                if (formulas[i].InnerSimplified is Rational rational)
                {
                    if (expr.Substitute(x, rational).InnerSimplified is Rational { ERational.IsZero: false })
                        (missed ??= new()).Add(i);
                    continue;
                }
                if (coefficients is null)
                {
                    coefficients = new List<KeyValuePair<int, EDecimal>>();
                    foreach (var monomial in monomials)
                    {
                        if (monomial.Key.Sign < 0 || !monomial.Key.CanFitInInt32()
                            || monomial.Value.Evaled is not Real { EDecimal: { IsFinite: true } coefficient })
                            return missed;
                        if (!coefficient.IsZero)
                            coefficients.Add(new(monomial.Key.ToInt32Unchecked(), coefficient));
                    }
                }
                var (sumRe, sumIm, largest) = (EDecimal.Zero, EDecimal.Zero, EDecimal.Zero);
                foreach (var term in coefficients)
                {
                    var (termRe, termIm) = (term.Value, EDecimal.Zero);
                    for (var power = 0; power < term.Key; power++)
                        (termRe, termIm) = (termRe.Multiply(re, work).Subtract(termIm.Multiply(im, work), work),
                                            termRe.Multiply(im, work).Add(termIm.Multiply(re, work), work));
                    sumRe = sumRe.Add(termRe, work);
                    sumIm = sumIm.Add(termIm, work);
                    largest = EDecimal.Max(largest, termRe.Abs().Add(termIm.Abs(), work));
                }
                if (sumRe.Abs().Add(sumIm.Abs(), work).CompareTo(largest.Multiply(tolerance, work)) > 0)
                    (missed ??= new()).Add(i);
            }
            read = true;
            return missed;
        }

        /// <summary>
        /// <paramref name="formulas"/>, every root of <paramref name="expr"/> counted with its multiplicity, with the one
        /// at <paramref name="missed"/> whose value misses written in place by Vieta's product, the constant term over the
        /// leading one and the other roots, where its value then holds; <see langword="null"/> otherwise.
        /// </summary>
        /// <remarks>
        /// The roots of a polynomial of degree n multiply to (-1)^n a_0 / a_n, so a root that is not zero is that over the
        /// product of the others: the same number, exactly, written with no difference in it to cancel. The small root of
        /// x^2 + (P + Q sqrt(2)) x - 2, with (1 + sqrt(2))^100 = P + Q sqrt(2), is a difference of two numbers near 1.9e38
        /// in the formula, which a hundred digits leave 25 of; as -2 over the large root it keeps them all. Answered by
        /// Durand-Kerner in its place, every root came back in a hundred digits, and the rows of the system
        /// y^2 - 2 = 0, x^2 + (P - Q y) x - 2 = 0 they were put in left 1e-23, or were dropped, where the exact rows hold.
        /// https://github.com/asc-community/AngouriMath/issues/2627
        /// https://github.com/asc-community/AngouriMath/issues/2777
        /// </remarks>
        private static List<Entity>? WithTheMissedRootByTheProduct(Entity expr, Variable x, Dictionary<EInteger, Entity> monomials,
            List<Entity> formulas, List<int> missed)
        {
            if (missed.Count != 1 || monomials.Keys.Any(power => power.Sign < 0))
                return null;
            if (monomials.Keys.Max() is not { } degree || !degree.CanFitInInt32() || degree.ToInt32Unchecked() != formulas.Count
                || !monomials.TryGetValue(EInteger.Zero, out var constant) || constant.Evaled is not Complex { IsFinite: true } atZero
                || atZero.RealPart.EDecimal.IsZero && atZero.ImaginaryPart.EDecimal.IsZero)
                return null;
            Entity others = monomials[degree];
            for (var i = 0; i < formulas.Count; i++)
                if (i != missed[0])
                    others *= formulas[i].InnerSimplified;
            var root = (formulas.Count % 2 == 0 ? constant : -constant) / others;
            var replaced = formulas.Select(formula => formula.InnerSimplified).ToList();
            replaced[missed[0]] = root;
            return RootsWhoseValuesMiss(expr, x, monomials, replaced, out var read, missed[0]) is null && read ? replaced : null;
        }

        /// <summary>
        /// The roots of <paramref name="expr"/>, a rational function of <paramref name="x"/> with a denominator in it:
        /// the roots of its numerator over the least common denominator at which none of the denominators it was
        /// written with vanishes. Unsolved where that is not decided at a root, and <see langword="null"/> where
        /// <paramref name="expr"/> is not such a quotient or its numerator's roots are not found as a finite set. That
        /// numerator is <paramref name="unsettledNumerator"/>, but where it has a repeated root.
        /// </summary>
        /// <remarks>
        /// Asked before Newton's method, which answered these, and which converges to a repeated root slowly
        /// and stops short of it. tan(x) / sec(x) = 1 is, in t = e^(i x), the numerator (t - i)^3 (t + i), whose
        /// roots are the zeros t = +-i of cos(x) where sec has its poles; Newton's method stopped at 1.0000034 i, a
        /// point where the equation is defined and its residual is under the tolerance, and answered
        /// ln(1.000003366349 i) / i + 2 pi n, where the answer is { }. Its repeated roots came back as dozens of
        /// near-copies too: tan(x)^2 cos(x)^2 = 1 as 86 families, and cos(x)^2 / cot(x) = 1/2 as numbers off the
        /// real line good to 7 digits, where the numerator's exact roots are sqrt(i) and -sqrt(i), pi/4 + pi n.
        /// A denominator turned over by dividing by a quotient is one too: 1/(1/c) has no value where c is 0.
        /// A root at which a denominator is neither exactly 0 nor clear of 0 by half the working digits is not
        /// decided, and the equation is left unsolved rather than given to the search again.
        /// https://github.com/asc-community/AngouriMath/issues/2853
        /// </remarks>
        private static Set? RootsOfAQuotientOfPolynomials(Entity expr, Variable x, out Entity? unsettledNumerator)
        {
            unsettledNumerator = null;
            if (!IsRationalIn(expr, x))
                return null;
            var carried = new List<Entity>();
            var (numerator, denominator) = Functions.SingleQuotient.OverLeastCommonDenominator(expr, carried);
            var denominators = carried.Where(factor => factor.ContainsNode(x)).ToList();
            if (denominator.ContainsNode(x))
                denominators.Add(denominator);
            if (denominators.Count == 0)
                return null;
            if (!Algebra.NumericalSolving.DurandKerner.TryGetMonomials(numerator, x, out var monomials, out _) || monomials.Count == 0)
            {
                if (Algebra.NumericalSolving.DurandKerner.IsWrittenAsAPolynomial(numerator, x))
                    unsettledNumerator = numerator;
                return null;
            }
            // Solved without Newton's method, which would bring the near-copies back. A polynomial the formulas
            // do not answer has its roots from the iterations that settle each square-free part, which meet a
            // repeated root as a simple one: those for rational and for Gaussian rational coefficients. With
            // other coefficients a repeated root cannot be told from a cluster, as in the numerator of
            // tan(x)^2 cot(x)^2 / sec(x) = sqrt(2)/2, and where the iteration ends for that the
            // equation is the search's as before.
            Set solved;
            using (MathS.Settings.AllowNewton.Set(false))
                solved = (Set)Solve(numerator, x).InnerSimplified;
            // One with complex rational coefficients is squared into one with rational coefficients only up to
            // degree 16; past it the iteration is asked of the numerator itself, as it is of a polynomial with no
            // denominator. cos(3x/2) + 1 / tan(2x/3) = 2 is, in t = e^(i x/6), a quotient whose numerator is of
            // degree 26, and Newton's method answered 8 of its roots.
            // https://github.com/asc-community/AngouriMath/issues/2882
            IEnumerable<Entity> roots;
            var clustered = false;
            if (solved is FiniteSet exact)
                roots = exact;
            else if (MathS.Settings.AllowNewton
                && (SumOverSet.NumericRoots(numerator, x)
                    ?? RootsOfAPolynomialWithNonRealCoefficients(numerator, x)
                    ?? Algebra.NumericalSolving.DurandKerner.RootsOf(numerator, x, MathS.Settings.DecimalPrecisionContext.Value, out clustered)) is { Count: > 0 } numeric)
                roots = numeric;
            else
            {
                if (!clustered)
                    unsettledNumerator = numerator;
                return null;
            }
            var digits = MathS.Settings.DecimalPrecisionContext.Value.Precision.ToInt32Checked();
            var tolerance = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(digits / 2)));
            var kept = new List<Entity>();
            foreach (var root in roots)
            {
                var atAPole = false;
                foreach (var factor in denominators)
                {
                    if (factor.Substitute(x, root).InnerSimplified is var atRoot && atRoot is Complex { IsZero: true })
                    {
                        atAPole = true;
                        break;
                    }
                    if (atRoot.Evaled is not Complex { IsFinite: true } value || root.Evaled is not Complex { IsFinite: true } point
                        || value.Abs().EDecimal.CompareTo(SizeOfTheTerms(factor, x, point).Multiply(tolerance)) <= 0)
                        return Unsolved(expr, x);
                }
                if (!atAPole)
                    kept.Add(root);
            }
            return kept.ToSet();
        }

        /// <summary>
        /// Whether <paramref name="expr"/>, a polynomial in <paramref name="t"/> or a quotient of them with constants for
        /// coefficients, has roots that no iteration finds, for its degree or for how it is written:
        /// <c>t^70 + t - 3</c>, which <c>x^35 + sqrt(x) - 3</c> is in <c>t = sqrt(x)</c>, and which a search in x answered
        /// with 3 numbers. Where one of its roots is repeated, only their count is in doubt, and the search can find them.
        /// Over the reals it is asked where the polynomial is not read alone: an equation of high degree has few
        /// real roots, <c>e^(70x) + e^x = 3</c> one, and the search finds those.
        /// </summary>
        private static bool HasRootsNotFound(Entity expr, Variable t)
        {
            if (expr.Vars.Any(name => name != t) || !IsRationalIn(expr, t))
                return false;
            var numerator = Functions.SingleQuotient.OverLeastCommonDenominator(expr, new List<Entity>()).Numerator;
            if (!Algebra.NumericalSolving.DurandKerner.TryGetMonomials(numerator, t, out _, out _))
                return Algebra.NumericalSolving.DurandKerner.IsWrittenAsAPolynomial(numerator, t);
            return MathS.Settings.Codomain.Value != Core.Domain.Real
                && SumOverSet.NumericRoots(numerator, t) is null
                && RootsOfAPolynomialWithNonRealCoefficients(numerator, t) is null
                && Algebra.NumericalSolving.DurandKerner.RootsOf(numerator, t, MathS.Settings.DecimalPrecisionContext.Value, out var clustered) is null
                && !clustered;
        }

        /// <summary>
        /// How many distinct real roots <paramref name="expr"/> has, a quotient of polynomials in <paramref name="x"/> with
        /// rational coefficients: those of its numerator or of a denominator less those of a denominator, where it has no value.
        /// <see langword="null"/> where they are not counted.
        /// </summary>
        private static int? RealRootsOfAQuotient(Entity expr, Variable x)
        {
            var carried = new List<Entity>();
            var (numerator, denominator) = Functions.SingleQuotient.OverLeastCommonDenominator(expr, carried);
            var poles = carried.Append(denominator).Where(factor => factor.ContainsNode(x)).Distinct().Aggregate((Entity)Integer.One, (left, right) => left * right);
            return CountOf(numerator * poles) - (poles.ContainsNode(x) ? CountOf(poles) : 0);

            int? CountOf(Entity polynomial) => StatementSolver.DistinctRealRootCount(polynomial, x, Functions.MultivariatePolynomial.MaxDegree);
        }

        /// <summary>
        /// <paramref name="expr"/> in <c>t = x^(1/q)</c>, where <paramref name="x"/> is in it in whole and rational powers of
        /// itself alone, <c>q</c> being the least that makes each a whole power of <c>t</c>; <see langword="null"/> where it
        /// is not so written or is in whole powers. <c>x^(p/q)</c> is <c>(x^(1/q))^p</c> for each whole <c>p</c>.
        /// </summary>
        private static (Entity Expr, Variable T)? InARootOf(Entity expr, Variable x)
        {
            var q = EInteger.One;
            foreach (var node in expr.Nodes)
                if (node is Powf(var @base, Rational and not Integer) && @base != x && @base.ContainsNode(x))
                    return null;
                else if (node is Powf(Variable radicand, Rational and not Integer) && radicand == x)
                {
                    var denominator = ((Rational)((Powf)node).Exponent).ERational.Denominator;
                    q = q.Divide(q.GreatestCommonDivisor(denominator)).Multiply(denominator);
                }
            if (q.Equals(EInteger.One) || q.CompareTo(Functions.MultivariatePolynomial.MaxDegree) > 0)
                return null;
            var t = Variable.CreateTemp(expr.Vars);
            var written = expr.Replace(node => node is Powf(Variable radicand, Rational power) && radicand == x
                ? t.Pow((Rational.Create(q) * power).InnerSimplified) : node).Substitute(x, t.Pow(Integer.Create(q)));
            return IsRationalIn(written, t) ? (written, t) : null;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is a quotient of polynomials in <paramref name="x"/> with a coefficient in its
        /// numerator that is a number seen not to be 0.
        /// </summary>
        private static bool IsAQuotientThatIsNotZero(Entity expr, Variable x)
            => IsRationalIn(expr, x)
                && Algebra.NumericalSolving.DurandKerner.TryGetMonomials(Functions.SingleQuotient.OverLeastCommonDenominator(expr, new List<Entity>()).Numerator, x, out var monomials, out _)
                && monomials.Values.Any(coefficient => coefficient.Evaled is Rational { IsZero: false });

        /// <summary>Whether <paramref name="node"/> is written with sums, products, quotients and whole powers of <paramref name="x"/> alone.</summary>
        private static bool IsRationalIn(Entity node, Variable x)
            => !node.ContainsNode(x) || node switch
            {
                Variable => true,
                Sumf(var left, var right) => IsRationalIn(left, x) && IsRationalIn(right, x),
                Minusf(var left, var right) => IsRationalIn(left, x) && IsRationalIn(right, x),
                Mulf(var left, var right) => IsRationalIn(left, x) && IsRationalIn(right, x),
                Divf(var left, var right) => IsRationalIn(left, x) && IsRationalIn(right, x),
                Powf(var @base, Integer) => IsRationalIn(@base, x),
                _ => false
            };

        /// <summary>
        /// The sum of the moduli of the terms of <paramref name="polynomial"/> at <paramref name="point"/>, what a
        /// value there is small beside; 1 where it is not read as a polynomial in <paramref name="x"/>.
        /// </summary>
        private static EDecimal SizeOfTheTerms(Entity polynomial, Variable x, Complex point)
        {
            if (!Algebra.NumericalSolving.DurandKerner.TryGetMonomials(polynomial, x, out var monomials, out _))
                return EDecimal.One;
            var size = EDecimal.Zero;
            var modulus = point.Abs().EDecimal;
            foreach (var monomial in monomials)
                if (monomial.Value.Evaled is Complex { IsFinite: true } coefficient && monomial.Key.Sign >= 0 && monomial.Key.CanFitInInt32())
                    size = size.Add(coefficient.Abs().EDecimal.Multiply(modulus.Pow(monomial.Key.ToInt32Unchecked())));
                else
                    return EDecimal.One;
            return size.IsZero ? EDecimal.One : size;
        }

        /// <summary>
        /// The roots of <paramref name="expr"/>, a polynomial the value of one of whose formula roots misses, all
        /// of them to the working precision where they are found and settled; <see langword="null"/>
        /// otherwise, where the equation is left unsolved, which claims only that its roots were not found.
        /// </summary>
        /// <remarks>
        /// Found by the Durand-Kerner iteration, which settles every root of each square-free part at
        /// once or answers nothing, and meets roots of every size alike: the root near -10^-70 of
        /// x^4 - 10 x^2 + x + 10^-70 is -9.99...e-71 to the working digits. All of them, rather than the
        /// one in place of the formula that missed, since which numerical root it stood for is read
        /// off the same decimals that missed it. A search, so only where numerical answers are allowed.
        /// https://github.com/asc-community/AngouriMath/issues/2777
        /// </remarks>
        private static IReadOnlyList<Entity>? RootsInPlaceOfFormulasThatMiss(Entity expr, Variable x)
            => MathS.Settings.AllowNewton
               && (SumOverSet.NumericRoots(expr, x)
                   ?? Algebra.NumericalSolving.DurandKerner.RootsOf(expr, x, MathS.Settings.DecimalPrecisionContext.Value)) is { Count: > 0 } numeric
                ? numeric
                : null;

        /// <summary>
        /// Every distinct root of <paramref name="expr"/>, a polynomial in <paramref name="x"/> whose
        /// coefficients are Gaussian rationals and not all real, to the working precision; or
        /// <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The polynomial p times the polynomial with its coefficients conjugated has rational
        /// coefficients, and its roots are the roots of p and their conjugates, since p(z) = 0 exactly
        /// where the conjugated polynomial is 0 at conj z. That product's roots are found as any
        /// polynomial's with rational coefficients is, square-free part by square-free part, and those
        /// at which p vanishes are kept.
        /// </para>
        /// <para>
        /// Newton's method answered these before, and crawls to a repeated root: each start that
        /// crawled there came back as a root of its own, so (x - i)(x^5 - i), of degree 6, was answered
        /// with 17 numbers, 13 of them within 1e-6 of i.
        /// </para>
        /// </remarks>
        private static IReadOnlyList<Entity>? RootsOfAPolynomialWithNonRealCoefficients(Entity expr, Variable x)
        {
            if (!Algebra.NumericalSolving.DurandKerner.TryGetMonomials(expr, x, out var monomials, out var zeroExcluded) || zeroExcluded || monomials.Count == 0)
                return null;
            var degree = 0;
            foreach (var power in monomials.Keys)
            {
                if (power.Sign < 0 || power.CompareTo(EInteger.FromInt32(64)) > 0)
                    return null;
                degree = Math.Max(degree, power.ToInt32Checked());
            }
            if (degree < 1)
                return null;
            var coefficients = new Complex[degree + 1];
            for (var i = 0; i <= degree; i++)
                coefficients[i] = Integer.Zero;
            var nonReal = false;
            foreach (var monomial in monomials)
            {
                var (power, coefficient) = (monomial.Key, monomial.Value);
                if (coefficient.InnerSimplified is not Complex { RealPart: Rational, ImaginaryPart: Rational } exact)
                    return null;
                nonReal |= exact is not Real;
                coefficients[power.ToInt32Checked()] = exact;
            }
            if (!nonReal)
                return null;
            // p(x) conj(p)(x), whose coefficients are real: the k-th is the sum of p_i conj(p_j) over i + j = k.
            Entity product = Integer.Zero;
            for (var k = 0; k <= 2 * degree; k++)
            {
                Complex sum = Integer.Zero;
                for (var i = Math.Max(0, k - degree); i <= Math.Min(k, degree); i++)
                    sum += coefficients[i] * Complex.Create(coefficients[k - i].RealPart, -coefficients[k - i].ImaginaryPart);
                if (sum is not Rational real)
                    return null;
                if (!real.IsZero)
                    product += real * MathS.Pow(x, k);
            }
            if (SumOverSet.NumericRoots(product, x) is not { } candidates)
                return null;
            // A root of p leaves p as small as the working precision allows, and a root of the
            // conjugated polynomial alone leaves it as far from 0 as the two polynomials' roots are apart.
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            var digits = context.Precision.ToInt32Checked();
            var tolerance = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(digits / 2)));
            var roots = new List<Entity>();
            foreach (var candidate in candidates)
            {
                if (candidate.Evaled is not Complex z)
                    return null;
                Complex value = Integer.Zero;
                var scale = EDecimal.Zero;
                var radius = EDecimal.Max(z.Abs().EDecimal, EDecimal.One);
                for (var i = degree; i >= 0; i--)
                {
                    value = value * z + coefficients[i];
                    scale = scale.Multiply(radius, context).Add(coefficients[i].Abs().EDecimal, context);
                }
                if (value.Abs().EDecimal.CompareTo(scale.Multiply(tolerance, context)) <= 0)
                    roots.Add(z);
            }
            // At most as many as the degree, and at least one, as a polynomial of degree one or more has.
            return roots.Count >= 1 && roots.Count <= degree ? roots : null;
        }

        /// <summary>
        /// The quotient <paramref name="expr"/> with the lines in <paramref name="x"/> it is made of written as multiples of one of
        /// them, <c>(cos(x - a) - 1) / sin(-(x - a))</c> for <c>(cos(x - a) - 1) / sin(a - x)</c>, where there are several, a name
        /// is in each, and all are 0 at one <paramref name="x"/>; otherwise <see langword="null"/>. No subtree but
        /// <paramref name="x"/> is common to them as they are written, so the equation was solved with the lines taken apart, and a
        /// zero of the divisor was not told from a root. Only a quotient, which has such zeros: a sum solved with the lines taken
        /// apart has the same roots, and one that is not solved is asked twice.
        /// https://github.com/asc-community/AngouriMath/issues/3110
        /// </summary>
        private static Entity? InOneLine(Entity expr, Variable x)
        {
            if (expr is not Divf || !expr.Vars.Any(name => name != x))
                return null;
            var lines = new Dictionary<Entity, (Entity Slope, Entity Constant)>();
            if (!Gather(expr) || lines.Count < 2)
                return null;
            var (slope0, constant0) = lines.Values.First();
            if (lines.Values.Skip(1).Any(line
                => IdenticalZero.Of(line.Constant * slope0 - constant0 * line.Slope) != IdenticalZero.Verdict.Yes))
                return null;
            // The one the others are whole multiples of, so that the roots are read back through a line of the equation.
            var (one, slope) = lines.Where(line => lines.Values.All(other => (other.Slope / line.Value.Slope).InnerSimplified is Integer))
                .Select(line => (line.Key, line.Value.Slope)).FirstOrDefault();
            if (one is null)
                (one, slope) = (x + (constant0 / slope0).Simplify(), Integer.One);
            return expr.Replace(node => !lines.TryGetValue(node, out var line) ? node
                : (line.Slope / slope).InnerSimplified is var times && times == Integer.One ? one : times * one);

            // The largest lines with a number for the slope, and whether x is in nothing else. One is not 0 where the others are
            // where it is x itself, or a multiple of it.
            bool Gather(Entity node)
            {
                if (!node.ContainsNode(x) || lines.ContainsKey(node))
                    return true;
                if (!IsALine(node))
                    return node.DirectChildren.All(Gather);
                var constant = node.Substitute(x, Integer.Zero).InnerSimplified;
                if (constant.Vars.Count == 0 || node.Differentiate(x).InnerSimplified is not Complex { IsFinite: true, IsZero: false } rate)
                    return false;
                lines.Add(node, (rate, constant));
                return true;
            }

            bool IsALine(Entity node)
                => node == x || node switch
                {
                    Sumf or Minusf => node.DirectChildren.All(child => !child.ContainsNode(x) || IsALine(child)),
                    Mulf(var left, var right) => left.ContainsNode(x) != right.ContainsNode(x) && IsALine(left.ContainsNode(x) ? left : right),
                    Divf(var dividend, var divisor) => !divisor.ContainsNode(x) && IsALine(dividend),
                    _ => false,
                };
        }

        /// <summary>
        /// The spellings of an equation the replacement machinery tries, in order: the
        /// equation as it stands, and then every alternative the simplifier can offer.
        /// </summary>
        /// <remarks>
        /// The alternatives are built only if they are reached. <see cref="Entity.Alternate"/>
        /// is a whole level-4 simplification of the equation -- the same search
        /// <see cref="Entity.Simplify(int)"/> runs, sorted -- and the replacement loop asked
        /// for it before trying anything, at every depth of its own recursion, when in the
        /// ordinary case the equation as written is the spelling that solves. On SolveHard
        /// that search was 268 MB of the top-level call and a third of each level below it,
        /// to produce a first candidate the loop then solved and never looked past.
        /// https://github.com/asc-community/AngouriMath/issues/746
        /// </remarks>
        private static IEnumerable<Entity> SpellingsToSolveOver(Entity expr)
        {
            yield return expr;
            foreach (var alt in expr.Alternate(4))
                if (alt != expr)
                    yield return alt;
        }

        /// <summary>
        /// <paramref name="found"/>, with each point where a radicand in <paramref name="expr"/> is zero
        /// and <paramref name="expr"/> is exactly zero, and without the decimals that are near copies of one.
        /// </summary>
        /// <remarks>
        /// A radical's derivative is infinite where its radicand is zero, and Newton's method does not
        /// converge to a root there: sin(sqrt(x)) = x was answered { 0.7686… } without its root 0, and
        /// cos(1 - sqrt(x)) - x = cos(1) { 0.3900… } without 0. Those points are finitely many and exact,
        /// so each is put into the equation, and kept only where it simplifies to 0.
        /// https://github.com/asc-community/AngouriMath/issues/2495
        /// So is an arcsine's, an arccosine's, an arcsecant's or an arccosecant's where its argument is 1 or -1,
        /// the ends of the real interval where it is real: arccos(x) + x = 1 was answered with two numbers near
        /// -1.27 -+ 1.30i without its root 1, and over the reals with { }.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </remarks>
        private static IEnumerable<Entity> WithRootsAtRadicandZeros(Entity expr, Variable x, List<Entity> found)
        {
            var atZeros = new List<Entity>();
            var radicands = expr.Nodes
                .OfType<Powf>()
                .Where(power => power.Base.ContainsNode(x) && power.Exponent.InnerSimplified is Rational and not Integer)
                .Select(power => power.Base);
            var atTheEnds = expr.Nodes
                .Where(node => node is Arcsinf or Arccosf or Arcsecantf or Arccosecantf)
                .Select(node => ((IUnaryNode)node).NodeChild)
                .Where(argument => argument.ContainsNode(x))
                .SelectMany(argument => new[] { argument - 1, argument + 1 });
            foreach (var radicand in radicands.Concat(atTheEnds).Distinct())
            {
                if (!TreeAnalyzer.TryGetPolynomial(radicand, x, out _)
                    || PolynomialSolver.SolveAsPolynomial(radicand, x, out _) is not { } zeros)
                    continue;
                foreach (var zero in zeros)
                    if (!zero.Vars.Any()
                        && !atZeros.Contains(zero)
                        && expr.Substitute(x, zero).Simplify() is Integer { IsZero: true })
                        atZeros.Add(zero);
            }
            if (atZeros.Count == 0)
                return found;
            bool IsACopyOfOneAtAZero(Entity root)
                => root.Evaled is Complex value
                   && atZeros.Any(zero => zero.Evaled is Complex exact
                       && (value - exact).Abs().EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1e-10")) < 0);
            return atZeros.Concat(found.Where(root => !IsACopyOfOneAtAZero(root)));
        }

        /// <summary>
        /// The answer when every solver above has declined: the equation itself, as the set
        /// of the <paramref name="x"/> that satisfy it.
        /// </summary>
        /// <remarks>
        /// The empty set is a positive claim -- that no <paramref name="x"/> satisfies
        /// <paramref name="equation"/> -- and returning it from an exhausted search asserts
        /// something nothing here established. <c>x^6 + x*y + 1 = 0</c> has six roots for
        /// every <c>y</c> and was answered <c>{ }</c>. A condition asserts only what was
        /// established, which is that these are the roots, whichever they are; the set is
        /// still exactly the solution set, so nothing downstream is told anything false.
        ///
        /// The spelling is the one <see cref="StatementSolver.UnsolvedWhereIndependenceIsDenied"/>
        /// and the <a href="https://github.com/asc-community/AngouriMath/issues/278">#278</a>
        /// case above already use, rather than a second way of saying the same thing.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1036">#1036</a>,
        /// <a href="https://github.com/asc-community/AngouriMath/issues/746">#746</a>
        /// </remarks>
        private static Set Unsolved(Entity equation, Variable x)
            // Written back as an equation between the two sides where there are two, rather
            // than as the residual the solvers pass around. A compensated call is handed its
            // equation unsimplified on purpose, so the difference survives for them to read,
            // and stating it as it stands leaves the reader `x^5 + 3*x - (-1) = 0` where the
            // question was whether `x^5 + 3*x` is -1. The two admit the same x.
            => new ConditionalSet(x, equation is Minusf(var lhs, var rhs)
                ? lhs.Equalizes(rhs)
                : equation.Equalizes(0));
    }
}
