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
        /// <summary>
        /// A union of numeric intervals and listed real numbers written as its disjoint pieces:
        /// the listed numbers first, in increasing order, then the intervals in increasing order,
        /// a point at an open end closing it and an empty interval dropped. <c>x^2 &gt;= x</c> is
        /// solved to <c>{ 0, 1 } \/ (-oo; 0) \/ (1; +oo)</c>, which is <c>(-oo; 0] \/ [1; +oo)</c>,
        /// and two ways of writing one set of numbers come out the same. <see langword="null"/>
        /// where a piece is anything else, or the union is written so already.
        /// https://github.com/asc-community/AngouriMath/issues/1409
        /// </summary>
        internal static Set? CanonicalUnion(Set set)
        {
            // Ends are compared as numbers, not as their decimals, and a comparison that is not
            // decided leaves the union as written. https://github.com/asc-community/AngouriMath/issues/2732
            var undecided = false;
            var pieces = new List<(Entity Left, bool LeftClosed, Entity Right, bool RightClosed)>();
            bool Collect(Entity piece)
            {
                switch (piece)
                {
                    case Unionf(var left, var right):
                        return Collect(left) && Collect(right);
                    case Interval(var left, var leftClosed, var right, var rightClosed) when left.Evaled is Number.Real && right.Evaled is Number.Real:
                        var order = Compare(left, right, ref undecided);
                        if (order < 0 || order == 0 && leftClosed && rightClosed)
                            pieces.Add((left, leftClosed, right, rightClosed));
                        return true;
                    case FiniteSet listed when listed.All(static member => member.Evaled is Number.Real):
                        foreach (var member in listed)
                            pieces.Add((member, true, member, true));
                        return true;
                    default:
                        return false;
                }
            }
            if (!Collect(set) || undecided)
                return null;
            // By the left end, a closed end before an open one at the same point.
            // An insertion sort: the pieces are few, and a comparer passed as a delegate would have to capture.
            for (var i = 1; i < pieces.Count; i++)
            {
                var moved = pieces[i];
                var j = i - 1;
                for (; j >= 0; j--)
                {
                    var byLeft = Compare(pieces[j].Left, moved.Left, ref undecided);
                    if (byLeft < 0 || byLeft == 0 && (pieces[j].LeftClosed || !moved.LeftClosed))
                        break;
                    pieces[j + 1] = pieces[j];
                }
                pieces[j + 1] = moved;
            }
            var merged = new List<(Entity Left, bool LeftClosed, Entity Right, bool RightClosed)>();
            foreach (var piece in pieces)
            {
                if (merged.Count == 0)
                {
                    merged.Add(piece);
                    continue;
                }
                var last = merged[^1];
                var gap = Compare(piece.Left, last.Right, ref undecided);
                if (gap > 0 || gap == 0 && !last.RightClosed && !piece.LeftClosed)
                {
                    merged.Add(piece);
                    continue;
                }
                var further = Compare(piece.Right, last.Right, ref undecided);
                merged[^1] = further > 0 ? (last.Left, last.LeftClosed, piece.Right, piece.RightClosed)
                    : further == 0 ? (last.Left, last.LeftClosed, last.Right, last.RightClosed || piece.RightClosed)
                    : last;
            }
            var points = new List<Entity>();
            var intervals = new List<Set>();
            foreach (var piece in merged)
                if (Compare(piece.Left, piece.Right, ref undecided) == 0)
                    points.Add(piece.Left);
                else
                    intervals.Add(new Interval(piece.Left, piece.LeftClosed, piece.Right, piece.RightClosed));
            if (undecided)
                return null;
            Set canonical = intervals.Count == 0 ? new FiniteSet(points)
                : (points.Count == 0 ? intervals : intervals.Prepend(new FiniteSet(points)))
                    .Aggregate(static (left, right) => new Unionf(left, right));
            return canonical == set ? null : canonical;
        }

        private static PeterO.Numbers.EDecimal At(Entity end) => ((Number.Real)end.Evaled).EDecimal;

        /// <summary>The order of two ends by <see cref="Order(Entity, Entity)"/>, and by their decimals where that is not decided, which it records.</summary>
        private static int Compare(Entity a, Entity b, ref bool undecided)
        {
            if (Order(a, b) is { } order)
                return order;
            undecided = true;
            return At(a).CompareTo(At(b));
        }

        /// <summary>
        /// The union of listed members and a set: the members the set does not hold, listed
        /// beside it, and a member at an open end of an interval closing that end.
        /// </summary>
        /// <remarks>
        /// Closing an end adds the end only where the interval is not empty. <c>(2; 1)</c> is
        /// empty, and so is <c>[2; 1)</c>, so <c>{ 2 } \/ (2; 1)</c> was <c>[2; 1)</c>, and the 2
        /// was lost; it is <c>{ 2 }</c>. Where the ends do not say whether the interval is
        /// empty, as in <c>{ a } \/ (a; b)</c>, the member stays beside it: that is <c>[a; b)</c>
        /// for <c>a &lt; b</c> and <c>{ a }</c> otherwise. An end is matched by value, the
        /// member keeping the interval's spelling of it.
        /// https://github.com/asc-community/AngouriMath/issues/2756
        /// </remarks>
        internal static Set UniteFiniteSetAndSet(FiniteSet finite, Set set)
        {
            if (set is FiniteSet another)
                return FiniteSet.Unite(finite, another);
            if (set is Interval empty && IsEmpty(empty))
                return finite;
            var sb = new FiniteSetBuilder();
            if (set is Interval(var left, var leftClosed, var right, var rightClosed) inter)
            {
                var newLeftClosed = leftClosed;
                var newRightClosed = rightClosed;
                var notEmpty = IsNotEmpty(inter);
                foreach (var el in finite)
                    if (!set.TryContains(el, out var contains) || !contains)
                    {
                        if (notEmpty && Order(el, left) == 0)
                            newLeftClosed = true;
                        else if (notEmpty && Order(el, right) == 0)
                            newRightClosed = true;
                        else
                            sb.Add(el);
                    }
                set = inter.New(left, newLeftClosed, right, newRightClosed);
            }
            else
            {
                foreach (var el in finite)
                    if (!set.TryContains(el, out var contains) || !contains)
                        sb.Add(el);
            }
            return sb.IsEmpty ? set : sb.ToFiniteSet().Unite(set);
        }

        /// <summary>
        /// The union of two intervals: one interval where they overlap or touch, and as written
        /// where they do not, or where that cannot be told.
        /// </summary>
        /// <remarks>
        /// An empty interval adds nothing -- one whose left end is above its right, or at it with
        /// an end open -- so <c>[0; 1] \/ [1; 0]</c> is <c>[0; 1]</c>. Two intervals that touch are
        /// one only when neither is empty. Touching was tested first, so <c>[1; 0]</c>, touching
        /// <c>[0; 1]</c> at 0, was joined to it into <c>{ 1 }</c>, and <c>[a; b] \/ [b; a]</c> into
        /// <c>{ b }</c>. Ends that are not numbers do not say whether an interval is empty, unless
        /// the ends are one expression closed at both or one end is infinite, as in
        /// <c>(-oo; x] \/ [x; +oo)</c>; otherwise the union is left as written.
        /// https://github.com/asc-community/AngouriMath/issues/1634
        /// <para>
        /// The ends are compared by value and kept as written, so an end like <c>sqrt(2)/2</c>
        /// is read as a number. https://github.com/asc-community/AngouriMath/issues/2756
        /// </para>
        /// </remarks>
        internal static Set UniteIntervalAndInterval(Interval A, Interval B)
        {
            if (IsEmpty(A))
                return B;
            if (IsEmpty(B))
                return A;
            if (!IsNotEmpty(A) || !IsNotEmpty(B))
                return A.Unite(B);
            if (A.Left == B.Right && (A.LeftClosed || B.RightClosed))
                return new Interval(B.Left, B.LeftClosed, A.Right, A.RightClosed);
            if (A.Right == B.Left && (A.RightClosed || B.LeftClosed))
                return new Interval(A.Left, A.LeftClosed, B.Right, B.RightClosed);
            if (Order(A.Left, A.Right) is not { } aWidth ||
                Order(B.Left, B.Right) is not { } bWidth ||
                Order(A.Left, B.Left) is not { } lefts ||
                Order(A.Right, B.Right) is not { } rights ||
                Order(A.Left, B.Right) is not { } aAfterB ||
                Order(B.Left, A.Right) is not { } bAfterA)
                return A.Unite(B);
            // Neither is empty, so ends that are equal are a point closed at both.
            if (aWidth == 0)
                return UniteFiniteSetAndSet(new FiniteSet(A.Left), B);
            if (bWidth == 0)
                return UniteFiniteSetAndSet(new FiniteSet(B.Left), A);
            if (aAfterB == 0 && !A.LeftClosed && !B.RightClosed)
                return A.Unite(B);
            if (bAfterA == 0 && !B.LeftClosed && !A.RightClosed)
                return A.Unite(B);
            if (aAfterB > 0)
                return A.Unite(B);
            if (bAfterA > 0)
                return A.Unite(B);
            if (lefts < 0 && rights > 0)
                return A;
            if (lefts > 0 && rights < 0)
                return B;
            var (left, leftClosed) =
                lefts == 0 ?
                (A.Left, A.LeftClosed || B.LeftClosed) :
                (lefts > 0 ? (B.Left, B.LeftClosed) : (A.Left, A.LeftClosed));
            var (right, rightClosed) =
                rights == 0 ?
                (A.Right, A.RightClosed || B.RightClosed) :
                (rights < 0 ? (B.Right, B.RightClosed) : (A.Right, A.RightClosed));
            return new Interval(left, leftClosed, right, rightClosed);
        }

        /// <summary>
        /// Known to be empty: the left end above the right by value, or at it with an end open.
        /// </summary>
        internal static bool IsEmpty(Interval interval)
            => interval.Left == interval.Right
                ? !(interval.LeftClosed && interval.RightClosed)
                : Order(interval.Left, interval.Right) is { } order
                    && (order > 0 || order == 0 && !(interval.LeftClosed && interval.RightClosed));

        /// <summary>
        /// Known not to be empty: the ends in order by value, the same end at both sides and
        /// closed, or an end at an infinity, beyond any end the other side can have.
        /// </summary>
        internal static bool IsNotEmpty(Interval interval)
            => Order(interval.Left, interval.Right) is { } order
                ? order < 0 || order == 0 && interval.LeftClosed && interval.RightClosed
                : interval.Left == Real.NegativeInfinity || interval.Right == Real.PositiveInfinity;

        internal static Set UniteCSetAndCSet(ConditionalSet intLeft, ConditionalSet intRight)
        {
            (intLeft, intRight) = MergeToOneVariable(intLeft, intRight);
            return new ConditionalSet(intLeft.Var, (intLeft.Predicate | intRight.Predicate).InnerSimplified);
        }
    }
}
