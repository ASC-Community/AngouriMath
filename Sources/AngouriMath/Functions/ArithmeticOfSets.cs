//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions
{
    /// <summary>
    /// Which expressions stand for a set of values and not for one. Arithmetic of two sets takes every pair, so
    /// <c>a * a</c> is not <c>a^2</c> and <c>a - a</c> is not 0 where <c>a</c> is a set: <c>[-1; 1] * [-1; 1]</c> has
    /// -1 in it, and a power of a set, which takes a power of each member, does not.
    /// https://github.com/asc-community/AngouriMath/issues/3184
    /// </summary>
    internal static class ArithmeticOfSets
    {
        /// <summary>
        /// Whether <paramref name="expr"/> is a set, or a function or an arithmetic operation of one, which has a value for
        /// each member: <c>sin([0; 1])</c>. What is asked or computed of a set as a whole, a statement, a size or a
        /// sum over it, is one value.
        /// </summary>
        internal static bool IsASetOfValues(Entity expr)
        {
            // The first child is walked by the loop and the others by recursion: a long sum is a chain nested to the left.
            while (true)
            {
                switch (expr)
                {
                    case Set:
                        return true;
                    case Number or Variable or Statement or Cardf or CalculusOperator or Matrix or Lambda or Application:
                        return false;
                }
                var children = expr.DirectChildren;
                if (children.Count == 0)
                    return false;
                for (var i = 1; i < children.Count; i++)
                    if (IsASetOfValues(children[i]))
                        return true;
                expr = children[0];
            }
        }

        /// <summary>
        /// Whether <paramref name="expr"/> has arithmetic with one set of values in it twice. Every rule of simplification
        /// reads the two as one number, which cancels and gathers. A sum of intervals is not counted, as <c>a + a</c> is
        /// <c>2 a</c> for one, nor is a listed set, whose arithmetic evaluation carries out.
        /// </summary>
        internal static bool HasASetTwice(Entity expr)
        {
            // Asked by every simplification, so nothing is allocated where there is no set.
            if (!HasASet(expr))
                return false;
            foreach (var node in expr.Nodes)
                if (node is Sumf or Minusf or Mulf or Divf or Powf or Modf or Logf && IsASetOfValues(node) && Twice(node))
                    return true;
            return false;
        }

        private static bool HasASet(Entity expr)
        {
            while (true)
            {
                if (expr is Set)
                    return true;
                var children = expr.DirectChildren;
                if (children.Count == 0)
                    return false;
                for (var i = 1; i < children.Count; i++)
                    if (HasASet(children[i]))
                        return true;
                expr = children[0];
            }
        }

        private static bool Twice(Entity node)
        {
            if (node is Sumf)
            {
                var onlyIntervals = true;
                foreach (var term in Sumf.LinearChildren(node))
                    onlyIntervals &= term is Interval || !IsASetOfValues(term);
                if (onlyIntervals)
                    return false;
            }
            return Repeats(node, new HashSet<Entity>());
        }

        private static bool Repeats(Entity expr, HashSet<Entity> met)
        {
            if (expr is FiniteSet || !IsASetOfValues(expr))
                return false;
            if (expr is Set)
                return !met.Add(expr);
            foreach (var child in expr.DirectChildren)
                if (Repeats(child, met))
                    return true;
            return false;
        }
    }
}
