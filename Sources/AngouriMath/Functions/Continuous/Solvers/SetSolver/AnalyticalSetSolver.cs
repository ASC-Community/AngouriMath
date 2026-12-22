//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core.Sets;
using AngouriMath.Extensions;
using AngouriMath.Functions.Algebra;
using AngouriMath.Functions.Algebra.AnalyticalSolving;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions.Continuous.Solvers.SetSolver
{
    internal static class AnalyticalSetSolver
    {
        internal static Set Solve(Entity left, Entity right, Variable x)
        {
            switch (left, right)
            {
                case (Providedf(var l, var predicate), _): return EquationSolver.FilterRoots(Solve(l, right, x), predicate, x);
                case (_, Providedf(var r, var predicate)): return EquationSolver.FilterRoots(Solve(left, r, x), predicate, x);
                case (Piecewise p, _): return EquationSolver.SolvePiecewise(p, x, (e, x) => Solve(e, right, x));
                case (_, Piecewise p): return EquationSolver.SolvePiecewise(p, x, (e, x) => Solve(left, e, x));
            }

            left = left.Replace(Patterns.SetOperatorRules);
            right = right.Replace(Patterns.SetOperatorRules);
            var (inLeft, inRight) = (left.FreeVariables.Contains(x), right.FreeVariables.Contains(x));
            if (!inLeft && !inRight)
                return left.EqualTo(right).InnerSimplified switch
                {
                    Entity.Boolean { Value: true } => SolutionParameters.Free,
                    Entity.Boolean { Value: false } => Empty,
                    _ => Unsolved(),
                };
            // The unknown is itself a set.
            if (left == x && !inRight)
                return new FiniteSet(right);
            if (right == x && !inLeft)
                return new FiniteSet(left);
            if (AsEquationsOfMembers(left, right, x) is { } equations)
                return StatementSolver.Solve(equations, x) ?? Unsolved();
            // As in the equation solver, an inversion with no written form leaves it unsolved, and so
            // does an unknown that is not one operand of one side, which is no claim that there is no
            // root: { x + 1 } = { 2 } was { }. https://github.com/asc-community/AngouriMath/issues/3081
            if (left.DirectChildren.Count<Entity>(c => c == x) + right.DirectChildren.Count<Entity>(c => c == x) != 1
                || left.Nodes.Count(node => node == x) + right.Nodes.Count(node => node == x) != 1)
                return Unsolved();
            return (inLeft ? left.Invert(right, x) : right.Invert(left, x))?.ToSet() ?? Unsolved();

            Set Unsolved() => new ConditionalSet(x, left.EqualTo(right));
        }

        /// <summary>
        /// A statement on the members or the ends equivalent to <paramref name="left"/> <c>=</c>
        /// <paramref name="right"/>, or <see langword="null"/> where it is not read as one: two sets of one
        /// member are equal where the members are, and an interval equals one that is known not empty and
        /// not a point where their ends are equal and closed alike.
        /// </summary>
        /// <remarks>
        /// A member with no value is not in the set, <c>{ 1/x }</c> being <c>{ }</c> at 0, so two sets of one
        /// member are read only where one of the members has a value everywhere.
        /// https://github.com/asc-community/AngouriMath/issues/3081
        /// </remarks>
        private static Entity? AsEquationsOfMembers(Entity left, Entity right, Variable x)
        {
            switch (left, right)
            {
                case (FiniteSet { Count: 1 } one, FiniteSet { Count: 1 } another):
                    var (member, other) = (one.Elements.First(), another.Elements.First());
                    return HasAValue(member) || HasAValue(other) ? member.EqualTo(other) : null;
                case (Interval sought, Interval known) when IsAnInterval(known):
                    return EndsEqual(sought, known);
                case (Interval known, Interval sought) when IsAnInterval(known):
                    return EndsEqual(sought, known);
                default:
                    return null;
            }

            static bool HasAValue(Entity member) => member.DomainCondition.InnerSimplified is Entity.Boolean { Value: true };

            static bool IsAnInterval(Interval interval)
                => IsAnEnd(interval.Left, interval.LeftClosed) && IsAnEnd(interval.Right, interval.RightClosed)
                    && SetOperators.Order(interval.Left, interval.Right) < 0;

            static bool IsAnEnd(Entity end, bool closed) => end.Evaled is Real { IsNaN: false } value && (value.IsFinite || !closed);

            static Entity EndsEqual(Interval sought, Interval known)
            {
                if (sought.LeftClosed != known.LeftClosed || sought.RightClosed != known.RightClosed)
                    return Entity.Boolean.False;
                return sought.Left == known.Left ? sought.Right.EqualTo(known.Right)
                    : sought.Right == known.Right ? sought.Left.EqualTo(known.Left)
                    : sought.Left.EqualTo(known.Left) & sought.Right.EqualTo(known.Right);
            }
        }
    }
}
