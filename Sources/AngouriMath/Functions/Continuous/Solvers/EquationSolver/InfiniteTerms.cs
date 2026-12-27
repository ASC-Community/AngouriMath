//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    /// <summary>
    /// What an infinite number in an equation says of its roots, as <c>ln(0)</c>, which simplifies to <c>-oo</c>.
    /// </summary>
    /// <remarks>
    /// <c>L f(x) = v</c> has no root for an infinite <c>L</c>: the left side is infinite, or has no value where
    /// <c>f(x)</c> is 0. Dividing by <c>L</c> asks <c>f(x) = v / L</c>, which is <c>f(x) = 0</c>, so
    /// <c>ln(x) ln(0) = 2</c> was answered <c>{ 1 }</c>, where its left side is <c>0 ln(0)</c>. The check that puts a root
    /// back into the equation keeps one with no value there, since a decimal root can have none by rounding.
    /// https://github.com/asc-community/AngouriMath/issues/2956
    /// </remarks>
    internal static class InfiniteTerms
    {
        /// <summary>
        /// Whether <paramref name="expr"/>, simplified, is infinite or has no value whatever finite numbers its names are:
        /// an infinite number, a sum with such a term, a product with such a factor, a quotient with such a dividend, a
        /// positive power, a modulus or a logarithm of one. A quotient by one is 0, so <c>x / ln(0)</c> is none.
        /// </summary>
        internal static bool IsNeverFinite(Entity expr) => expr switch
        {
            Complex number => !PartsAreFinite(number),
            Sumf(var left, var right) => IsNeverFinite(left) || IsNeverFinite(right),
            Minusf(var left, var right) => IsNeverFinite(left) || IsNeverFinite(right),
            Mulf(var left, var right) => IsNeverFinite(left) || IsNeverFinite(right),
            Divf(var dividend, _) => IsNeverFinite(dividend),
            Powf(var @base, Real { IsPositive: true }) => IsNeverFinite(@base),
            Absf(var argument) => IsNeverFinite(argument),
            Logf(var @base, var antilogarithm) => @base.Evaled is Real { IsFinite: true } && IsNeverFinite(antilogarithm),
            _ => false
        };

        /// <summary>
        /// Whether <paramref name="written"/> has a part that simplifies to an infinite number only because a number in it
        /// evaluates to 0, or to another rational, that it is not shown to be. <c>ln(1 - erf(250))</c>, near <c>-62506</c>,
        /// is <c>-oo</c> so, and an equation with it can have a root.
        /// The rounding is downcasting's, which v3 removes, and this check with it.
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        internal static bool HasOneOnlyRoundingMade(Entity written)
            => HasAnInfiniteNumber(written.InnerSimplified)
               && written.Nodes.Any(static node => node is not Number && node.InnerSimplified is Complex value && !PartsAreFinite(value)
                    && node.Nodes.Any(static part => part.Evaled is Rational rational && part.InnerSimplified is not Rational
                                                     && !IsNotShownApart(part, rational)));

        /// <summary>
        /// The <paramref name="x"/> with <paramref name="left"/> equal to <paramref name="right"/>, where an infinite number
        /// stands beside <paramref name="x"/> in either once it is simplified, or <see langword="null"/> where the equation
        /// can be solved as one of finite numbers.
        /// </summary>
        /// <remarks>
        /// Two infinite sides are equal where they have one sign, as <c>x + oo</c> and <c>oo</c> are, and are not solved by
        /// subtracting one from the other. A power with an infinite part, <c>(1/2)^oo</c> or <c>oo^(-1)</c>, is 0 or infinite,
        /// and its base or exponent is not found through its inverse. A limit or an integral can be another number at some
        /// <paramref name="x"/> than its general form says: the limit of <c>x t</c> is <c>x oo</c>, and 0 at 0.
        /// Those are left as the equation.
        /// https://github.com/asc-community/AngouriMath/issues/3199
        /// </remarks>
        internal static Set? SolveBesideAnInfinity(Entity left, Entity right, Variable x)
        {
            Entity one = left.InnerSimplified, another = right.InnerSimplified;
            bool inOne = HasAnInfinitePart(one), inAnother = HasAnInfinitePart(another);
            if (!inOne && !inAnother || !one.ContainsNode(x) && !another.ContainsNode(x))
                return null;
            var unsolved = new Set.ConditionalSet(x, left.Equalizes(right));
            if (inOne && inAnother)
                return unsolved;
            var (finite, infinite) = inOne ? (another, one) : (one, another);
            var isAnotherSomewhere = left.Nodes.Concat(right.Nodes).Any(node => node is Limitf or Integralf && node.FreeVariables.Contains(x));
            var hasNoRoot = IsNeverFinite(infinite)
                ? !isAnotherSomewhere || HasOneInfiniteTerm(infinite, x)
                : !isAnotherSomewhere && finite.Evaled is Complex { IsZero: false }
                    && infinite is Powf(var @base, var exponent) && (IsNeverFinite(@base) || IsNeverFinite(exponent));
            return hasNoRoot ? Set.Empty : unsolved;
        }

        /// <summary>
        /// Whether <paramref name="statement"/> has a limit or an integral with <paramref name="x"/> in it whose general form
        /// has an infinite number beside <paramref name="x"/>: at some <paramref name="x"/> it can be another number, as the
        /// limit of <c>x t</c> at +oo is <c>x oo</c>, and 0 at 0. Solved as that form, <c>limit(x t, t, +oo) &lt; 5</c>
        /// left out the 0.
        /// https://github.com/asc-community/AngouriMath/issues/3220
        /// </summary>
        internal static bool HoldsALimitThatIsInfiniteInGeneral(Entity statement, Variable x)
            => LimitsInfiniteInGeneral(statement, x).Any();

        /// <summary>
        /// Whether each such limit is its general form at every member of <paramref name="set"/>: the form is an infinite
        /// number times a factor shown not to be 0 there.
        /// </summary>
        internal static bool AreTheirGeneralFormOver(Entity statement, Variable x, Entity set, bool isExact)
            => LimitsInfiniteInGeneral(statement, x).All(general =>
                Mulf.LinearChildren(general).ToList() is var factors && factors.Any(static factor => factor is Complex number && !PartsAreFinite(number))
                && factors.Where(factor => factor.ContainsNode(x)).All(factor => !HasAnInfinitePart(factor)
                    && Functions.Boolean.Quantifiers.Decide(Functions.Boolean.Quantifiers.Kind.All, x, set, !factor.EqualTo(Integer.Zero), isExact) == Entity.Boolean.True));

        private static IEnumerable<Entity> LimitsInfiniteInGeneral(Entity statement, Variable x)
            => statement.Nodes.Where(node => node is Limitf or Integralf && node.FreeVariables.Contains(x)).Select(static node => node.InnerSimplified)
                .Where(general => general.ContainsNode(x) && HasAnInfinitePart(general) && !HasOneInfiniteTerm(general, x));

        /// <summary>
        /// Whether <paramref name="member"/>, simplified, has an infinite number beside <paramref name="x"/>. It can be infinite,
        /// and a member of no interval, though it is more than the only finite end of one.
        /// https://github.com/asc-community/AngouriMath/issues/3220
        /// </summary>
        internal static bool CanBeInfinite(Entity member, Variable x)
            => member.InnerSimplified is var simplified && simplified.ContainsNode(x) && HasAnInfinitePart(simplified);

        /// <summary>Whether one term of <paramref name="sum"/> is infinite whatever <paramref name="x"/> is, and no other has an infinite number in it.</summary>
        private static bool HasOneInfiniteTerm(Entity sum, Variable x)
        {
            var infinite = Sumf.LinearChildren(sum).Where(HasAnInfinitePart).Take(2).ToList();
            return infinite.Count == 1 && !infinite[0].ContainsNode(x) && IsNeverFinite(infinite[0]);
        }

        /// <summary>
        /// Whether an infinite number is a part of <paramref name="expr"/>, but for the infinite ends of a set, an integral or
        /// a limit and those a condition compares with, none of which is a part of a value.
        /// </summary>
        private static bool HasAnInfinitePart(Entity expr)
        {
            if (expr is Complex number)
                return !PartsAreFinite(number);
            if (expr is Set or Statement or Limitf or Integralf)
                return false;
            // A quotient by an infinite number is 0.
            if (expr is Divf(var dividend, Complex divisor) && !PartsAreFinite(divisor))
                return HasAnInfinitePart(dividend);
            foreach (var child in expr.DirectChildren)
                if (HasAnInfinitePart(child))
                    return true;
            return false;
        }

        // Written without Nodes: every equation is asked this, and few have an infinite number.
        private static bool HasAnInfiniteNumber(Entity expr)
        {
            if (expr is Complex number)
                return !PartsAreFinite(number);
            foreach (var child in expr.DirectChildren)
                if (HasAnInfiniteNumber(child))
                    return true;
            return false;
        }
    }
}
