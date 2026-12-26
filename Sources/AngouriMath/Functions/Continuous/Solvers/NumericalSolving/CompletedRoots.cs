//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions.Algebra.NumericalSolving
{
    /// <summary>
    /// Whether a list of all the roots of a polynomial that <see cref="DurandKerner"/> gives only by completing its iteration,
    /// with more digits or by reading the polynomial as it is written, is believed.
    /// </summary>
    /// <remarks>
    /// A polynomial equation has no root a rewrite could have added. So where a check after leaves one of the list out, or the
    /// equation is left unsolved with the list in hand, one of the numbers is not known well enough, or the check cannot read it,
    /// and what is left would be an answer that lacks a root without saying so. The equation is solved again without
    /// completing then, as if there were no list. An equation that is a polynomial in <c>sqrt(x)</c> can lose a root of the
    /// polynomial for being on the other branch, and is solved again too.
    /// </remarks>
    internal static class CompletedRoots
    {
        [ThreadStatic] private static bool given;
        [ThreadStatic] private static bool leftOut;
        [ThreadStatic] private static bool areNotAsked;

        /// <summary>Whether the iteration may be completed.</summary>
        internal static bool AreAsked => !areNotAsked;

        /// <summary>Notes that a list of roots that the iteration does not give uncompleted is about to be answered.</summary>
        internal static void NoteGiven() => given = true;

        /// <summary>Notes that a check left out one of the roots found for an equation.</summary>
        internal static void NoteLeftOut() => leftOut = true;

        /// <summary>
        /// The answer of <paramref name="solve"/> to <paramref name="expression"/>, and without completing where it had such a
        /// list and did not answer with the whole of it.
        /// </summary>
        internal static Set? OrWithout(Entity expression, Variable x, Func<Entity, Variable, Set?> solve)
        {
            var before = (given, leftOut);
            (given, leftOut) = (false, false);
            try
            {
                var answer = solve(expression, x);
                if (!given || areNotAsked || !leftOut && answer is not null && !HoldsAnUnsolvedPart(answer))
                    return answer;
                given = false;
                areNotAsked = true;
                SearchedRoots.StartAnew();
                try
                {
                    return solve(expression, x);
                }
                finally
                {
                    areNotAsked = false;
                }
            }
            finally
            {
                (given, leftOut) = (given | before.given, before.leftOut);
            }
        }

        private static bool HoldsAnUnsolvedPart(Set answer)
            => answer switch
            {
                ConditionalSet => true,
                Unionf(Set left, Set right) => HoldsAnUnsolvedPart(left) || HoldsAnUnsolvedPart(right),
                Intersectionf(Set left, Set right) => HoldsAnUnsolvedPart(left) || HoldsAnUnsolvedPart(right),
                SetMinusf(Set left, Set right) => HoldsAnUnsolvedPart(left) || HoldsAnUnsolvedPart(right),
                _ => false
            };
    }
}
