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
        /// positive power or a modulus of one. A quotient by one is 0, so <c>x / ln(0)</c> is none.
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
