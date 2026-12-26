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
using AngouriMath.Convenience;
using AngouriMath.Functions.Algebra.AnalyticalSolving;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions.Algebra.NumericalSolving
{
    /// <summary>
    /// Whether the roots being answered on this thread came from a search from finitely many points, which does
    /// not say that there are no others.
    /// </summary>
    /// <remarks>
    /// Newton's method that finds nothing leaves an equation unsolved, since that is a fact about the search and not
    /// about the equation. The same holds where it finds something and all of it is left out after: by the codomain, a
    /// condition, a radicand, or the other side of a conjunction. <c>sin(x) = ln(x - 20)</c> has ten roots off the real
    /// line among those found, and one on it, 21.54..., that is not, and was answered <c>{ }</c> over the reals.
    /// Which filter emptied the list does not matter, so it is noted that a list was searched for, and asked where a
    /// statement is answered.
    /// https://github.com/asc-community/AngouriMath/issues/3226
    /// </remarks>
    internal static class SearchedRoots
    {
        /// <summary>Whether what is answered now may lack roots, having been searched for.</summary>
        [ThreadStatic] private static bool mayLackRoots;

        /// <summary>Notes that a list of roots that is not shown to be all of them is about to be answered.</summary>
        internal static void Note() => mayLackRoots = hasSearched = true;

        /// <summary>Forgets what is noted, for an equation that is solved again.</summary>
        internal static void StartAnew() => mayLackRoots = false;

        /// <summary>Whether a search was made since a statement was asked, whatever its answer rests on.</summary>
        [ThreadStatic] private static bool hasSearched;

        /// <summary>
        /// Notes, where one of <paramref name="sides"/> of a conjunction is empty, that the conjunction is, whatever a
        /// search for the roots of the other left out. Each side was answered by <see cref="UnlessNothingIsLeft"/>, so one that
        /// is empty is known to be.
        /// </summary>
        internal static void NoteAConjunction(params Set[] sides)
        {
            if (mayLackRoots && System.Array.Exists(sides, IsEmpty))
                mayLackRoots = false;
        }

        // A decimal root is provided its condition, and is left out where that is simplified.
        private static bool IsEmpty(Set set) => set.IsSetEmpty || set.InnerSimplified is Set { IsSetEmpty: true };

        /// <summary>
        /// The answer of <paramref name="solve"/> to <paramref name="expression"/>, a statement or what is to be 0, or the
        /// set of <paramref name="x"/> for which it holds where the answer is the empty set and rests on a search.
        /// </summary>
        internal static Set? UnlessNothingIsLeft(Entity expression, Variable x, Func<Entity, Variable, Set?> solve)
        {
            var before = mayLackRoots;
            mayLackRoots = false;
            try
            {
                var answer = CompletedRoots.OrWithout(expression, x, solve);
                if (mayLackRoots && answer is { } && IsEmpty(answer))
                {
                    if (MathS.Settings.Codomain.Value != Core.Domain.Real || !HasNoRealRoot(expression, x) && !HasNoRootBetweenTwoRadicals(expression, x))
                        answer = new ConditionalSet(x, expression is Statement or Providedf or Piecewise ? expression : expression.Equalizes(Integer.Zero));
                    mayLackRoots = false;
                }
                // A set of the numbers with a property says exactly that.
                else if (answer is null or ConditionalSet)
                    mayLackRoots = false;
                return answer;
            }
            finally
            {
                mayLackRoots |= before;
            }
        }

        /// <summary>
        /// The solution set of <paramref name="statement"/>, as <see cref="StatementSolver.Solved"/> gives it, and whether
        /// it may lack solutions: one that does shows what it lists to be solutions, and not that there is no other.
        /// </summary>
        internal static Set? Solved(Entity statement, Variable x, out bool mayLackSolutions) => Asked(StatementSolver.Solved, statement, x, out mayLackSolutions);

        /// <summary><see cref="Solved"/>, of <see cref="StatementSolver.Solve"/>, which does not simplify the set.</summary>
        internal static Set? Solving(Entity statement, Variable x, out bool mayLackSolutions) => Asked(StatementSolver.Solve, statement, x, out mayLackSolutions);

        // What a search found, under the settings it was made in. A quantifier it leaves undecided is asked again by every
        // candidate Simplify tries, and exists x in RR : sin(x) = ln(x - 20) took fifteen searches, at a second each.
        [ThreadStatic] private static Dictionary<(Func<Entity, Variable, Set?> Solve, Entity Statement, Variable X), (Set? Answer, bool MayLackSolutions)>? searched;
        [ThreadStatic] private static object?[]? searchedUnder;
        private const int MostSearchesRemembered = 64;

        private static Set? Asked(Func<Entity, Variable, Set?> solve, Entity statement, Variable x, out bool mayLackSolutions)
        {
            if (searched is null || searchedUnder is null || !SettingsState.StillHolds(searchedUnder))
                (searched, searchedUnder) = (new(), SettingsState.Snapshot());
            var (remembered, under) = (searched, searchedUnder);
            var question = (solve, statement, x);
            if (CompletedRoots.AreAsked && remembered.TryGetValue(question, out var known))
            {
                mayLackSolutions = known.MayLackSolutions;
                hasSearched = true;
                return known.Answer;
            }
            var (before, hadSearched) = (mayLackRoots, hasSearched);
            mayLackRoots = hasSearched = false;
            try
            {
                var answer = solve(statement, x);
                mayLackSolutions = mayLackRoots;
                // With another name in it, a statement is answered by what is known of the name where it is asked.
                if (hasSearched && CompletedRoots.AreAsked && statement.Vars.All(name => name == x) && SettingsState.StillHolds(under))
                {
                    if (remembered.Count >= MostSearchesRemembered)
                        remembered.Clear();
                    remembered[question] = (answer, mayLackSolutions);
                }
                return answer;
            }
            finally
            {
                (mayLackRoots, hasSearched) = (before, hadSearched || hasSearched);
            }
        }

        /// <summary>
        /// Whether <paramref name="expression"/>, an equation or what is to be 0, is shown to have no real root, whatever a
        /// search finds: where its sides differ by something of one sign at every real <paramref name="x"/> it has a
        /// value at, as those of <c>x^2 + e^x = -2</c> do. Asked where it is read over the reals, or is real at every real
        /// <paramref name="x"/>.
        /// </summary>
        internal static bool HasNoRealRoot(Entity expression, Variable x)
        {
            if (expression is Equalsf(var left, var right))
                expression = left - right;
            else if (expression is Statement or Providedf or Piecewise)
                return false;
            return (MathS.Settings.Codomain.Value == Core.Domain.Real || TreeAnalyzer.IsRealValued(expression, x))
                && (SolutionParameters.IsShownToHoldWhereDefined(new Greaterf(expression, Integer.Zero))
                    || SolutionParameters.IsShownToHoldWhereDefined(new Lessf(expression, Integer.Zero)));
        }

        /// <summary>
        /// Whether <paramref name="expression"/>, read over the reals, is an equation <c>a P^(1/n) = b Q^(1/n)</c> of
        /// polynomials that is shown to have no root with real sides.
        /// </summary>
        /// <remarks>
        /// Every root is one of <c>a^n P = b^n Q</c>, a polynomial equation, all of whose roots are found. So where each of
        /// those makes a radicand of an even root negative, or the sides differ, there is none:
        /// <c>(x - 4)^(1/4) = (4x - 4)^(1/4)</c> can hold at 0 alone, where both radicands are -4.
        /// </remarks>
        private static bool HasNoRootBetweenTwoRadicals(Entity expression, Variable x)
        {
            if (expression is Equalsf(var left, var right))
                expression = left - right;
            var terms = Sumf.LinearChildren(expression);
            if (terms.Count != 2 || Read(terms[0]) is not var (first, firstRadicand, index) || Read(terms[1]) is not var (second, secondRadicand, other) || index != other)
                return false;
            Entity power = index;
            var candidates = Solving((first.Pow(power) * firstRadicand - ((-second).Pow(power) * secondRadicand)).Equalizes(Integer.Zero), x, out var mayLackSolutions);
            return !mayLackSolutions && candidates is FiniteSet listed && listed.All(candidate =>
                ValueAt(firstRadicand, candidate) is { } atTheFirst && ValueAt(secondRadicand, candidate) is { } atTheSecond
                && (index % 2 == 0 && (IsClearlyNegative(atTheFirst) || IsClearlyNegative(atTheSecond))
                    || expression.Substitute(x, candidate).Evaled is Complex { IsFinite: true, IsNaN: false } difference
                        && difference.Abs().EDecimal.CompareTo(EDecimal.Create(1, -10)) > 0));

            // The constant, the radicand and n of a P^(1/n).
            (Entity Coefficient, Entity Radicand, int Index)? Read(Entity term)
            {
                Entity coefficient = Integer.One;
                (Entity Radicand, int Index)? radical = null;
                foreach (var factor in Mulf.LinearChildren(term))
                    if (factor.Evaled is Rational constant)
                        coefficient *= constant;
                    else if (radical is null && factor is Powf(var radicand, var exponent) && exponent.Evaled is Rational { ERational: var written }
                        && written.Numerator.Equals(EInteger.One) && written.Denominator.CompareTo(1) > 0 && written.Denominator.CompareTo(10) < 0
                        && TreeAnalyzer.TryGetPolynomial(radicand, x, out var monomials) && monomials.All(monomial => monomial.Key.Sign >= 0 && monomial.Value.Evaled is Rational))
                        radical = (radicand, written.Denominator.ToInt32Checked());
                    else
                        return null;
                return radical is var (inside, n) ? (coefficient, inside, n) : null;
            }

            Real? ValueAt(Entity radicand, Entity candidate) => radicand.Substitute(x, candidate).Evaled as Real;

            static bool IsClearlyNegative(Real value) => value.EDecimal.CompareTo(EDecimal.Create(-1, -20)) < 0;
        }
    }
}
