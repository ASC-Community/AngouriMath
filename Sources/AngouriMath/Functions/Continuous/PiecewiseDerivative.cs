//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Generic;
using static AngouriMath.Entity.Number;

namespace AngouriMath
{
    partial record Entity
    {
        partial record Piecewise
        {
            /// <summary>
            /// Each case is differentiated with its own condition known to hold, as a <c>provided</c> is. Where one case
            /// gives way to another the derivative is that of neither unless both meet there, in value and in slope: it is
            /// claimed at such a point where that is shown, and excluded otherwise, as the modulus's is at 0.
            /// </summary>
            /// <remarks>
            /// <c>piecewise(x provided x &gt; 0, x^2 provided true)</c> was given the derivative 0 at 0, where the slopes are 1
            /// and 0, and <c>piecewise(1 provided x &gt; 0, 0 provided true)</c> the derivative 0 at its jump. A side on which no
            /// case holds is outside the domain, and the derivative at its edge is the one-sided one, as for a <c>provided</c>.
            /// https://github.com/asc-community/AngouriMath/issues/3165
            /// </remarks>
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
            {
                var derivative = (Piecewise)New(Cases.Select(c => c.New(TreeAnalyzer.Assuming(c.Predicate, () => c.Expression.DerivativeOver(variable)), c.Predicate)));
                if (!Cases.Any(c => c.Predicate.ContainsNode(variable)))
                    return derivative;
                return new Joints(this, derivative, variable).Answer() ?? MathS.Derivative(this, variable);
            }

            /// <summary>The points at which the case a piecewise takes can change, and its derivative at them.</summary>
            private sealed class Joints
            {
                private readonly Piecewise function;
                private readonly Piecewise derivative;
                private readonly Variable x;

                // The comparisons the predicates are made of, each by the difference of its sides: it changes its truth only
                // where that is 0 or is not continuous.
                private readonly List<(Entity Left, Entity Right, Entity Difference)> comparisons = new();
                private readonly List<Entity> excluded = new();
                private readonly List<(Entity Slope, Entity Predicate)> isolated = new();

                internal Joints(Piecewise function, Piecewise derivative, Variable x)
                    => (this.function, this.derivative, this.x) = (function, derivative, x);

                /// <summary>The derivative, or <see langword="null"/> where a predicate is not read.</summary>
                internal Entity? Answer()
                {
                    foreach (var c in function.Cases)
                        if (!Read(c.Predicate))
                            return null;
                    foreach (var (_, _, difference) in comparisons)
                    {
                        var continuous = TreeAnalyzer.WhereContinuous(difference, x);
                        if (continuous == Boolean.False)
                            return null;
                        if (continuous != Boolean.True)
                            Exclude(continuous);
                    }
                    var points = new List<Entity>();
                    foreach (var (left, right, difference) in comparisons)
                        if (RootsOf(difference) is { } roots)
                            points.AddRange(roots.Where(root => !points.Contains(root)));
                        else if (!IsConstantBesideWhatIsExcluded(difference) && !MeetWherever(left, right, difference))
                        {
                            if (IsZeroOnAStretch(difference))
                                return null;
                            Exclude(!left.EqualTo(right));
                        }
                    foreach (var point in points)
                        At(point);
                    Entity answer = isolated.Count == 0 ? derivative
                        : derivative.New(isolated.Select(at => new Providedf(at.Slope, at.Predicate)).Concat(derivative.Cases));
                    return excluded.Count == 0 ? answer : answer.Provided(excluded.Aggregate((a, b) => a & b));
                }

                /// <summary>
                /// Whether <paramref name="difference"/> has the derivative 0, and so, being continuous, one value on each stretch
                /// between the points where it or that derivative is not defined, which are excluded. The truth of the
                /// comparison does not change on such a stretch: <c>ln(e^x) = x</c> holds at every real x, and is no place where
                /// one case gives way to another.
                /// </summary>
                private bool IsConstantBesideWhatIsExcluded(Entity difference)
                {
                    if (!MayBeConstantIn(difference, x) || IdenticallyZero(difference.DerivativeOver(x), x) is not { } zero)
                        return false;
                    foreach (var defined in new[] { difference.DomainCondition, zero is Providedf { Predicate: var condition } ? condition : Boolean.True })
                        if (defined.InnerSimplified is var where && where != Boolean.True)
                            Exclude(where);
                    return true;
                }

                /// <summary>
                /// Whether <paramref name="difference"/> is found to be 0 on a stretch of the line and not at single points, as
                /// <c>abs(x) - x</c> is from 0 on: it is where it is 0 at a point picked at random. The derivative does exist inside
                /// such a stretch, and to exclude every point where the two sides are equal would deny it.
                /// </summary>
                /// <remarks>
                /// An analytic function that is 0 on a stretch is 0 everywhere, so only a difference with a node that is not analytic
                /// is asked, and <c>e^(-x)</c>, which is as good as 0 at a large x, is not taken for one that is 0 there.
                /// </remarks>
                private bool IsZeroOnAStretch(Entity difference)
                {
                    if (!difference.Nodes.Any(node => node.ContainsNode(x) && !IsAnalytic(node)))
                        return false;
                    var pinned = difference;
                    var pin = Rational.Create(17, 13);
                    foreach (var symbol in difference.Vars.Where(symbol => symbol != x).ToList())
                        pinned = pinned.Substitute(symbol, pin = (Rational)(pin + Rational.Create(5, 7)));
                    return OnTheLine.Any(point => pinned.Substitute(x, (Entity)point).Evaled is Complex { IsFinite: true } value
                        && value.Abs().EDecimal.CompareTo(Negligible) < 0);
                }

                private static bool IsAnalytic(Entity node)
                    => node is Variable or Sumf or Minusf or Mulf or Divf or Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf
                        or Erff or Erfcf or Erfif or Factorialf
                        or Powf(_, Integer) or Powf(Number { IsConstant: true } or Variable { IsConstant: true }, _);

                [ConstantField]
                private static readonly string[] OnTheLine = { "-311/7", "-97/11", "-41/13", "-17/12", "-7/19", "5/17", "13/11", "37/16", "59/9", "331/8" };

                /// <summary>Far above what rounding leaves of a difference that is 0, and far below one that is not.</summary>
                [ConstantField]
                private static readonly PeterO.Numbers.EDecimal Negligible = PeterO.Numbers.EDecimal.Create(1, -50);

                private void Exclude(Entity condition)
                {
                    if (!excluded.Contains(condition))
                        excluded.Add(condition);
                }

                /// <summary>Collects the comparisons of <paramref name="predicate"/>; false where a part of it is not read.</summary>
                private bool Read(Entity predicate)
                {
                    if (!predicate.ContainsNode(x))
                        return true;
                    switch (predicate)
                    {
                        case Andf or Orf or Notf or Xorf or Impliesf:
                            return predicate.DirectChildren.All(Read);
                        case ComparisonSign when predicate.DirectChildren.All(static side => side is not (Statement or Set)):
                            Compare(predicate.DirectChildren[0], predicate.DirectChildren[1]);
                            return true;
                        case Set.Inf(var element, Set set) when !set.ContainsNode(x):
                            switch (set)
                            {
                                case Set.SpecialSet.Reals or Set.SpecialSet.Complexes:
                                    return TreeAnalyzer.IsRealValued(element, x);
                                case Set.Interval interval:
                                    if (!TreeAnalyzer.IsRealValued(element, x))
                                        return false;
                                    foreach (var end in new[] { interval.Left, interval.Right })
                                        if (end.Evaled is not Real { IsFinite: false })
                                            Compare(element, end);
                                    return true;
                                case Set.FiniteSet finite:
                                    foreach (var member in finite)
                                        Compare(element, member);
                                    return true;
                                // Every set of whole numbers: the truth is one off them, on the whole line but them.
                                case Set.SpecialSet.Integers or Set.SpecialSet.NonNegativeIntegers or Set.SpecialSet.PositiveIntegers or Set.SpecialSet.Primes:
                                    if (!TreeAnalyzer.IsRealValued(element, x) || TreeAnalyzer.WhereContinuous(element, x) != Boolean.True)
                                        return false;
                                    Exclude(!element.In(set));
                                    return true;
                                default:
                                    return false;
                            }
                        default:
                            return false;
                    }

                    void Compare(Entity left, Entity right)
                    {
                        if (!comparisons.Any(known => known.Left == left && known.Right == right))
                            comparisons.Add((left, right, left - right));
                    }
                }

                /// <summary>
                /// The real zeros and poles of <paramref name="difference"/> where it is a quotient of polynomials with numbers for
                /// coefficients, or <c>c x + b</c> with a number c; <see langword="null"/> where they are not found.
                /// </summary>
                private List<Entity>? RootsOf(Entity difference)
                {
                    var divisors = new List<Entity>();
                    var (numerator, denominator) = SingleQuotient.OverLeastCommonDenominator(difference, divisors);
                    divisors.Add(denominator);
                    if (divisors.Any(divisor => divisor.ContainsNode(x)))
                    {
                        var ends = divisors.Append(numerator).Select(RootsOf).ToList();
                        return ends.Contains(null) ? null : ends.SelectMany(static found => found!).ToList();
                    }
                    if (!difference.ContainsNode(x))
                        return new();
                    if (TreeAnalyzer.TryGetPolyLinear(difference, x, out var slope, out var constant)
                        && slope.Evaled is Real { IsFinite: true, IsZero: false } && !RestsOnARounding(slope))
                        return new() { (-constant / slope).InnerSimplified };
                    if (!TreeAnalyzer.TryGetPolynomial(difference, x, out var monomials)
                        || !monomials.All(monomial => monomial.Key.Sign >= 0 && monomial.Value.Evaled is Real { IsFinite: true } && !RestsOnARounding(monomial.Value))
                        || Functions.Algebra.AnalyticalSolving.AnalyticalEquationSolver.Solve(difference, x) is not Set.FiniteSet roots
                        || !roots.All(static root => root.Evaled is Complex { IsFinite: true }))
                        return null;
                    return roots.Where(static root => root.Evaled is Real).ToList();
                }

                /// <summary>
                /// Whether the cases of the piecewise meet, in value and in slope, wherever <paramref name="left"/> is
                /// <paramref name="right"/>, the one comparison they are chosen by: <c>sin(x)^2</c> where <c>sin(x) &gt; 0</c> and 0
                /// elsewhere do.
                /// </summary>
                private bool MeetWherever(Entity left, Entity right, Entity difference)
                {
                    if (right.ContainsNode(x) || left is Variable || !HasAValueEverywhere(left)
                        || comparisons.Any(other => other.Difference != difference)
                        || function.Cases.Concat(derivative.Cases).Any(c => TreeAnalyzer.WhereContinuous(c.Expression, x) != Boolean.True))
                        return false;
                    return AllMeet(function) && AllMeet(derivative);

                    // Where it has none the comparison does not hold, and the case changes there too.
                    static bool HasAValueEverywhere(Entity node)
                        => node is Variable or Number or Sumf or Minusf or Mulf or Sinf or Cosf or Absf or Powf(_, Integer { IsNegative: false } and not Integer { IsZero: true })
                           && node.DirectChildren.All(HasAValueEverywhere);

                    bool AllMeet(Piecewise piecewise)
                    {
                        var values = piecewise.Cases.Select(c => c.Expression.Substitute(left, right).InnerSimplified).ToList();
                        return values.All(value => !value.AnyNode(static node => node is Derivativef or Real { IsFinite: false }) && AreEqual(value, values[0]));
                    }
                }

                /// <summary>What the derivative is at <paramref name="point"/>, where a comparison changes its truth.</summary>
                private void At(Entity point)
                {
                    var (left, here, right) = (CaseAt(point, ApproachFrom.Left), CaseAt(point, null), CaseAt(point, ApproachFrom.Right));
                    // Nowhere defined at the point, or one case all around it.
                    if (here is None || here is { } same && left == same && right == same)
                        return;
                    if (here is { } at && left is { } before && right is { } after
                        && (before is not None || after is not None)
                        && ValueAt(at, point) is { } value
                        && (before is None ? null : SlopeBeside(before, point, ApproachFrom.Left, value)) is var fromTheLeft
                        && (after is None ? null : SlopeBeside(after, point, ApproachFrom.Right, value)) is var fromTheRight
                        && (before is None || fromTheLeft is not null) && (after is None || fromTheRight is not null)
                        && (fromTheLeft ?? fromTheRight) is { } slope
                        && (fromTheLeft is null || fromTheRight is null || AreEqual(fromTheLeft, fromTheRight)))
                    {
                        // The formula of the case taken at the point says its slope, unless the case holds at the point alone.
                        if (derivative.Cases.ElementAt(at).Expression.Substitute(x, point).InnerSimplified is var written
                            && !written.AnyNode(static node => node is Derivativef) && AreEqual(written, slope))
                            return;
                        isolated.Add((slope, x.EqualTo(point)));
                    }
                    else
                        Exclude(!x.EqualTo(point));
                }

                /// <summary>No case holds.</summary>
                private const int None = -1;

                /// <summary>
                /// The index of the case taken at <paramref name="point"/>, or next to it on <paramref name="side"/>;
                /// <see cref="None"/> where none is, and <see langword="null"/> where that is not decided.
                /// </summary>
                private int? CaseAt(Entity point, ApproachFrom? side)
                {
                    var index = 0;
                    foreach (var c in function.Cases)
                    {
                        // At the point itself a comparison may have no value, and is then passed over.
                        if ((Holds(c.Predicate) ?? (side is null && point is Rational ? c.Predicate.Substitute(x, point).Evaled switch
                                { Boolean known => known == Boolean.True, { IsNaN: true } => false, _ => (bool?)null } : null)) is not { } holds)
                            return null;
                        if (holds)
                            return index;
                        index++;
                    }
                    return None;

                    // A predicate without a value is passed over, as evaluation passes it over.
                    bool? Holds(Entity predicate)
                    {
                        if (!predicate.ContainsNode(x))
                            return predicate.Evaled switch { Boolean known => known == Boolean.True, { IsNaN: true } => false, _ => null };
                        return predicate switch
                        {
                            Notf(var operand) => !Holds(operand),
                            Andf(var a, var b) => (Holds(a), Holds(b)) switch { (false, _) or (_, false) => false, (true, true) => true, _ => null },
                            Orf(var a, var b) => (Holds(a), Holds(b)) switch { (true, _) or (_, true) => true, (false, false) => false, _ => null },
                            Xorf(var a, var b) => Holds(a) is { } l && Holds(b) is { } r ? l != r : null,
                            Impliesf(var a, var b) => (Holds(a), Holds(b)) switch { (false, _) or (_, true) => true, (true, false) => false, _ => null },
                            Equalsf(var a, var b) => Sign(a, b) is { } sign ? sign == 0 : null,
                            Greaterf(var a, var b) => Sign(a, b) is { } sign ? sign > 0 : null,
                            GreaterOrEqualf(var a, var b) => Sign(a, b) is { } sign ? sign >= 0 : null,
                            Lessf(var a, var b) => Sign(a, b) is { } sign ? sign < 0 : null,
                            LessOrEqualf(var a, var b) => Sign(a, b) is { } sign ? sign <= 0 : null,
                            Set.Inf(_, Set.SpecialSet.Reals or Set.SpecialSet.Complexes) => true,
                            Set.Inf(_, Set.SpecialSet) => side is null ? null : false,
                            Set.Inf(var element, Set.Interval interval) =>
                                (Sign(element, interval.Left), Sign(element, interval.Right)) is ({ } low, { } high)
                                    ? (low > 0 || low == 0 && interval.LeftClosed) && (high < 0 || high == 0 && interval.RightClosed) : null,
                            Set.Inf(var element, Set.FiniteSet finite) =>
                                finite.Select(member => Sign(element, member)).ToList() is var signs && signs.Contains(0) ? true
                                    : signs.Contains(null) ? null : false,
                            _ => null,
                        };
                    }

                    // The sign of a - b there: its own where it is not 0 at the point, and that of its first derivative
                    // that is not 0 beside a zero.
                    int? Sign(Entity a, Entity b)
                    {
                        var difference = a - b;
                        // Beside a pole the sign of a quotient is that of the product.
                        if (side is not null && SingleQuotient.Of(difference) is var (numerator, denominator) && denominator.ContainsNode(x))
                            difference = numerator * denominator;
                        for (var order = 0; order <= 4; order++)
                        {
                            var value = difference.Substitute(x, point).InnerSimplified;
                            if (value.Evaled is Real { IsFinite: true, IsZero: false } real)
                                return real.EDecimal.Sign * (side == ApproachFrom.Left && order % 2 == 1 ? -1 : 1);
                            if (!IsZero(value))
                                return null;
                            if (side is null)
                                return 0;
                            difference = difference.DerivativeOver(x).InnerSimplified;
                        }
                        return difference == Integer.Zero ? 0 : null;
                    }
                }

                /// <summary>The value of the case at <paramref name="point"/> itself, or null where it has none.</summary>
                private Entity? ValueAt(int index, Entity point)
                    => AValue(function.Cases.ElementAt(index).Expression.Substitute(x, point).InnerSimplified);

                /// <summary>
                /// The one-sided slope at <paramref name="point"/> of the case beside it, from <paramref name="value"/> there, and
                /// null where there is none or it is not found: the value of the case's derivative where both are continuous at
                /// the point, and otherwise the limit of the difference quotient, <c>x sin(1/x)</c> for <c>x^2 sin(1/x)</c>.
                /// </summary>
                private Entity? SlopeBeside(int index, Entity point, ApproachFrom side, Entity value)
                {
                    var expression = function.Cases.ElementAt(index).Expression;
                    if (ValueWhereContinuous(expression, point) is { } continued)
                    {
                        if (!AreEqual(continued, value))
                            return null;
                        if (ValueWhereContinuous(derivative.Cases.ElementAt(index).Expression, point) is { } slope)
                            return slope;
                    }
                    return AValue(((expression - value) / (x - point)).Simplify().Limit(x, point, side).InnerSimplified);
                }

                private Entity? ValueWhereContinuous(Entity expression, Entity point)
                    => TreeAnalyzer.WhereContinuous(expression, x).Substitute(x, point).Evaled == Boolean.True
                        ? AValue(expression.Substitute(x, point).InnerSimplified) : null;

                private static Entity? AValue(Entity value)
                    => value.AnyNode(static node => node is Limitf or Derivativef or Real { IsFinite: false }) || value.Evaled.IsNaN ? null
                        : value is Providedf { Expression: var inner } ? inner : value;

                private static bool AreEqual(Entity a, Entity b) => a == b || IsZero((a - b).InnerSimplified);

                private static bool IsZero(Entity value)
                    => value == Integer.Zero
                       || (value.Vars.Any() ? value.Simplify() == Integer.Zero : value.Evaled is Complex { IsZero: true } && !RestsOnARounding(value));
            }
        }
    }
}
