//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Core.Sets
{
    internal static partial class SetOperators
    {
        internal static Set SetSubtractSetAndFiniteSet(Set set, FiniteSet finite)
        {
            // The members shown to be in the subtrahend go, and the difference stays written for
            // the rest that might be: { a, 1 } \ { 1 } is { a } \ { 1 }.
            // https://github.com/asc-community/AngouriMath/issues/2770
            if (set is FiniteSet another)
            {
                var left = FiniteSet.WithoutMembersOf(another, finite, out var decided);
                if (decided)
                    return left;
                set = left;
            }
            var fsb = new FiniteSetBuilder(finite);
            foreach (var el in finite)
                if (set.TryContains(el, out var contains) && !contains)
                    fsb.Remove(el);
            return fsb.IsEmpty ? set : set.SetSubtract(fsb.ToFiniteSet());
        }

        private static bool Implies(this bool assumption, bool conclusion)
            => !assumption || conclusion;

        /// <summary>
        /// What is left of <paramref name="A"/> with <paramref name="B"/> taken out: the part of
        /// <paramref name="A"/> below <paramref name="B"/> and the part above it, each an
        /// interval, a point or nothing.
        /// </summary>
        /// <remarks>
        /// Each part ends where <paramref name="B"/> begins, and holds that end where
        /// <paramref name="B"/> does not: <c>[0; 10] \ (2; 3)</c> is <c>[0; 2] \/ [3; 10]</c>,
        /// and <c>[0; 10] \ (0; 3)</c> is <c>{ 0 } \/ [3; 10]</c>. One interval from an end of
        /// <paramref name="A"/> to the far end of <paramref name="B"/> was answered for the first,
        /// <c>[0; 3]</c>, the end of the cut was read from the other end of
        /// <paramref name="B"/>, and an end of <paramref name="A"/> that <paramref name="B"/> left
        /// was lost. The ends are compared by their values, as the intersection compares them,
        /// and kept as written. Where an end has no value the difference is left as it is, unless
        /// the ends are the same and <paramref name="B"/> holds every end <paramref name="A"/>
        /// holds; then it holds all of <paramref name="A"/>. Where <paramref name="A"/> holds an
        /// end that <paramref name="B"/> does not, what is left depends on the order of the ends:
        /// <c>[a; b] \ (a; b)</c> is <c>{ a, b }</c> where <c>a &lt; b</c> and nothing where
        /// <c>a &gt; b</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2290
        /// </remarks>
        internal static Set SetSubtractIntervalAndInterval(Interval A, Interval B)
        {
            if (A == B)
                return Empty;
            if (A.Left == B.Left && A.Right == B.Right && A.LeftClosed.Implies(B.LeftClosed) && A.RightClosed.Implies(B.RightClosed))
                return Empty;
            if (IsEmpty(A))
                return Empty;
            if (IsEmpty(B))
                return A;
            // Every pair of the four ends ordered, which each part below is read by.
            if (Order(A.Left, A.Right) is null ||
                Order(B.Left, B.Right) is null ||
                Order(A.Left, B.Left) is null ||
                Order(A.Right, B.Right) is null ||
                Order(A.Right, B.Left) is not { } aBeforeB ||
                Order(A.Left, B.Right) is not { } aAfterB)
                return A.SetSubtract(B);
            // Below B: from A's left end to whichever comes first, A's right end or B's left end.
            var (belowEnd, belowEndClosed) =
                aBeforeB < 0 ? (A.Right, A.RightClosed) :
                aBeforeB > 0 ? (B.Left, !B.LeftClosed) :
                (A.Right, A.RightClosed && !B.LeftClosed);
            // Above B: from whichever comes last, A's left end or B's right end, to A's right end.
            var (aboveStart, aboveStartClosed) =
                aAfterB > 0 ? (A.Left, A.LeftClosed) :
                aAfterB < 0 ? (B.Right, !B.RightClosed) :
                (A.Left, A.LeftClosed && !B.RightClosed);
            var below = Part(A.Left, A.LeftClosed, belowEnd, belowEndClosed);
            var above = Part(aboveStart, aboveStartClosed, A.Right, A.RightClosed);
            return (below, above) switch
            {
                (null, null) => Empty,
                ({ } low, null) => low,
                (null, { } high) => high,
                (FiniteSet { Count: 1 } low, FiniteSet { Count: 1 } high) => new FiniteSet(low.First(), high.First()),
                ({ } low, { } high) => low.Unite(high),
            };

            // A part's ends are ends of A and B, whose order is known; null where the part is empty.
            static Set? Part(Entity left, bool leftClosed, Entity right, bool rightClosed)
                => Order(left, right) is not { } order ? throw new System.InvalidOperationException("The ends of a part are ordered above")
                 : order < 0 ? new Interval(left, leftClosed, right, rightClosed)
                 : order == 0 && leftClosed && rightClosed ? new FiniteSet(left)
                 : null;
        }

        internal static Set SetSubtractCSetAndCSet(ConditionalSet intLeft, ConditionalSet intRight)
        {
            (intLeft, intRight) = MergeToOneVariable(intLeft, intRight);
            return new ConditionalSet(intLeft.Var, (intLeft.Predicate & !intRight.Predicate).InnerSimplified);
        }
    }
}
