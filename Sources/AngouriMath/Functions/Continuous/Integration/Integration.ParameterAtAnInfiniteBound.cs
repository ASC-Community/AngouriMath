//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Convenience;
using AngouriMath.Functions;
using AngouriMath.Functions.Algebra;
using PeterO.Numbers;

namespace AngouriMath
{
    partial record Entity
    {
        /// <summary>
        /// <paramref name="value"/>, the integral of <paramref name="expr"/> between two bounds through its
        /// <paramref name="antiderivative"/>, where no parameter leaves an infinite bound standing inside it; otherwise the
        /// integral on the conditions on the parameter under which it is known, or <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// An infinite bound substituted beside a parameter is settled by the arithmetic once the parameter is a number,
        /// or it is not: <c>e^(-oo a)</c> is, and <c>+oo/(+oo + a)</c>, at the end of <c>1/(x + a)^2</c>, is <c>NaN</c> for
        /// every <c>a</c> where the integral over <c>[0, +oo)</c> is <c>1/a</c> for a positive one. And at two infinite bounds
        /// two such values that print alike cancelled, although the bounds go to infinity independently: that of
        /// <c>x/(x^2 + a)</c> over the line was 0 where it has no value for any <c>a</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3076
        /// https://github.com/asc-community/AngouriMath/issues/3077
        /// </para>
        /// <para>
        /// So a value that holds an infinity is compared, at a few values of the parameters, with the integral taken there,
        /// where every limit is one of numbers, and it is kept where they agree. Where they do not it is taken again: by the
        /// change of variable that takes the parameter out of the integrand (<see cref="ThroughItsHomogeneity"/>), or from the
        /// limits at the bounds, which do not depend on where the poles are, on the condition that no pole is between
        /// them (<see cref="WhereNothingBreaks"/>). The comparison only ever withdraws an answer; the conditions come from
        /// the integrand.
        /// </para>
        /// </remarks>
        private static Entity? WithAParameterAtAnInfiniteBound(Entity expr, Entity antiderivative, Variable x, Entity from, Entity to, Entity? value)
        {
            if (value is null || !IsAnInfinity(from) && !IsAnInfinity(to))
                return value;
            var parameters = expr.Vars.Concat(from.Vars).Concat(to.Vars).Where(variable => variable != x).Distinct()
                .OrderBy(variable => variable.Name, System.StringComparer.Ordinal).ToList();
            if (parameters.Count == 0 || !HoldsAnInfinity(value) && !value.InnerSimplified.IsNaN)
                return value;

            if (settledAtInfiniteBounds is null || settledAtInfiniteBoundsUnder is null || !SettingsState.StillHolds(settledAtInfiniteBoundsUnder))
            {
                settledAtInfiniteBounds = new();
                settledAtInfiniteBoundsUnder = SettingsState.Snapshot();
            }
            var into = settledAtInfiniteBounds;
            var stamp = settledAtInfiniteBoundsUnder;
            var key = (expr, x, from, to);
            if (!into.TryGetValue(key, out var settled))
            {
                settled = Settled();
                // What a caller's budget of limits left undecided is not settled for one without it.
                if (SettingsState.StillHolds(stamp) && !LimitFunctional.UnderALimitBudget)
                {
                    if (into.Count >= 256)
                        into.Clear();
                    into[key] = settled;
                }
            }
            return settled;

            Entity? Settled()
            {
                var known = new ValuesOfAParameter(antiderivative, x, from, to, parameters);
                var twice = IsAnInfinity(from) && IsAnInfinity(to);
                if (antiderivative is not Piecewise pieces || value is not Piecewise values || pieces.Cases.Count() != values.Cases.Count()
                    || pieces.Cases.Any(@case => @case.Predicate.ContainsNode(x)))
                {
                    // Compared where its own condition holds: elsewhere a pole is between the bounds, and the limits asked for there are lost.
                    var (unconditioned, own) = value is Providedf(var body, var condition) ? (body, condition) : (value, Boolean.True);
                    var undefinedAsAWhole = false;
                    return known.Agree(unconditioned, own, twice, out var undefinedAtMost) ? value
                        : ThroughItsHomogeneity(expr, x, from, to, parameters)
                            ?? (WithItsLimits(antiderivative, value, Boolean.True) is { } limited && !ReferenceEquals(limited, value) ? limited : null)
                            // As a whole, where it differs at one value of a parameter alone, as at a = 0.
                            ?? (known.Agree(value, Boolean.True, twice, out undefinedAsAWhole) ? value : null)
                            ?? WhereNothingBreaks(antiderivative, x, from, to, Boolean.True, known)
                            ?? (undefinedAtMost || undefinedAsAWhole && known.IsUndefined(value, Boolean.True) is not true ? value : null);
                }
                var cases = new List<(Providedf Case, Providedf Valued, bool Agrees, bool UndefinedAtMost)>();
                var again = new List<Providedf>();
                // With a value in none of the cases as they are written, the first that is not settled leaves the integral, before it is taken for the others.
                var anyHasAValue = values.Cases.Any(valued => known.IsUndefined(valued.Expression, valued.Predicate) is false);
                foreach (var (@case, valued) in pieces.Cases.Zip(values.Cases, (@case, valued) => (@case, valued)))
                {
                    var agrees = known.Agree(valued.Expression, valued.Predicate, twice, out var undefined);
                    // Asked at the first that does not, before the integral is taken at the parameters of the others.
                    if (!agrees && cases.All(before => before.Agrees) && ThroughItsHomogeneity(expr, x, from, to, parameters) is { } homogeneous)
                        return homogeneous;
                    cases.Add((@case, valued, agrees, undefined));
                    if (!anyHasAValue && !IsAdded(cases[^1], false))
                        return null;
                }
                // One of the cases that has no limit withdraws none that is right as it is written, at a value where it holds. Without such a case
                // there is an answer only where each has a value or is seen to diverge.
                var anyAgrees = cases.Any(@case => (@case.Agrees || @case.UndefinedAtMost) && known.IsUndefined(@case.Valued.Expression, @case.Valued.Predicate) is false);
                return !anyHasAValue || cases.All(@case => IsAdded(@case, anyAgrees)) ? new Piecewise(again) : null;

                bool IsAdded((Providedf Case, Providedf Valued, bool Agrees, bool UndefinedAtMost) one, bool anyAgrees)
                {
                    var (@case, valued, agrees, undefinedAtMost) = one;
                    var limited = WithItsLimits(@case.Expression, valued.Expression, @case.Predicate);
                    if (limited is null && !anyAgrees)
                        return false;
                    if (limited is not null && !ReferenceEquals(limited, valued.Expression))
                        again.Add(new Providedf(limited, valued.Predicate));
                    else if (agrees)
                        again.Add(valued);
                    else if (WhereNothingBreaks(@case.Expression, x, from, to, @case.Predicate, known) is { } settledCase)
                        again.Add(new Providedf(settledCase, @case.Predicate));
                    // A case that is undefined wherever it is tried claims nothing, and is not a reason to leave the others unanswered.
                    else if (undefinedAtMost || known.IsUndefined(valued.Expression, valued.Predicate) is not false && anyAgrees)
                        again.Add(valued);
                    else
                        return false;
                    return true;
                }

                // A case that is undefined wherever it holds, as +oo/+oo is, with the limit at an infinite bound in place of the end there. The other
                // end, the steps of the antiderivative between the bounds and the conditions are kept. Null where the integral is finite, and
                // no limit is found.
                // https://github.com/asc-community/AngouriMath/issues/3244
                Entity? WithItsLimits(Entity ofTheCase, Entity substituted, Entity predicate)
                {
                    var (unconditioned, where) = (substituted, predicate);
                    while (unconditioned is Providedf(var body, var condition))
                        (unconditioned, where) = (body, where & condition);
                    if (unconditioned.InnerSimplified is Number { IsNaN: false } || !HoldsAnInfinity(unconditioned))
                        return substituted;
                    var there = known.WhereItHolds(where, predicate);
                    // Seen to diverge at a value alone, as where a pole is at a bound, with no more of them asked.
                    if (known.IsUndecided && !there.AnyIsFinite(where) && there.IsUndefined(unconditioned, where) is true)
                        return null;
                    // On an equation, that of -2/(a + 2 +oo) + 2/(a + 2 t) is +oo/+oo only once it is over one denominator.
                    if (!there.AnyIsFinite(where) || !predicate.Nodes.Any(node => node is Equalsf) && there.IsUndefined(unconditioned, where) is not true
                            && there.IsUndefined(unconditioned.Simplify(), where) is not true)
                        return substituted;
                    var limited = unconditioned;
                    var pieces = new List<Entity>();
                    foreach (var (bound, other) in new[] { (to, from), (from, to) })
                        if (IsAnInfinity(bound))
                        {
                            if (AtTheBound(ofTheCase, x, bound, other, continuousInside: false) is not { } end || !limited.ContainsNode(end)
                                || LimitThere(bound, other) is not { } limit)
                                return ReferenceEquals(there, known) ? substituted : null;
                            pieces.Add(bound == to ? limit : -limit);
                            limited = limited.Substitute(end, limit);
                        }
                    limited = (InOneDirection(pieces.ToArray()) ?? limited).InnerSimplified;
                    // A logarithm of a root that is imaginary between the bounds can cross its cut there, which is no step that is known of: compared
                    // at more values, as whether it does is a question of several of the parameters at once.
                    var mayCross = ofTheCase.Nodes.Any(node => node is Logf && node.Nodes.Any(root => root is Powf(var radicand, Number.Rational and not Integer)
                        && radicand.ContainsNode(x) && radicand.Vars.Any(parameters.Contains)));
                    return there.IsUndefined(limited, predicate) is not true && there.Compared(limited, where, out var agreed, out _) && agreed > 0
                        && (!mayCross || known.AtOthers().Compared(limited, where, out _, out _))
                        ? substituted.Substitute(unconditioned, limited) : ReferenceEquals(there, known) ? substituted : null;

                    Entity? LimitThere(Entity bound, Entity other)
                    {
                        var limitOf = ofTheCase;
                        // A parameter that is one number where the case holds is written as that: a x is 0 at a = 0.
                        if (predicate is Equalsf(var left, Integer { IsZero: true }) && left.Vars.Distinct().Where(static name => !name.IsConstant).ToList() is { Count: 1 } names
                            && EquationSolver.Solve(left, names[0]) is Set.FiniteSet { Count: 1 } only)
                            limitOf = limitOf.Substitute(names[0], only.First()).InnerSimplified;
                        Entity given = Boolean.True;
                        while (limitOf is Providedf(var body, var condition) && !condition.ContainsNode(x))
                            (limitOf, given) = (body, given & condition);
                        if (limitOf.Nodes.Take(MostNodes).Count() == MostNodes)
                            return null;
                        // An arctangent that is settled there once the parameters are numbers is kept as it is: the sign of a decides that of a x.
                        var settled = new List<(Variable Name, Entity Value)>();
                        var rest = limitOf.Replace(node =>
                        {
                            if (node is not Arctanf || !node.ContainsNode(x) || !node.Vars.Any(parameters.Contains)
                                || node.Substitute(x, bound) is var value && there.IsUndefined(value, where) is not false)
                                return node;
                            settled.Add((Variable.CreateTemp(ofTheCase.Vars.Concat(settled.Select(one => one.Name))), value));
                            return settled[^1].Name;
                        });
                        return LimitWithin(rest, x, bound, other, FewLimits) is { } limit
                            ? new Providedf(settled.Aggregate(limit, (all, one) => all.Substitute(one.Name, one.Value)), given).InnerSimplified : null;
                    }
                }
            }
        }

        /// <summary>
        /// Whether two integrals out to an infinite bound each hold one that a parameter leaves standing, and their sum holds
        /// none: the bounds go to infinity independently, and the infinities cancelled only as two equal expressions do.
        /// </summary>
        private static bool TheirInfinitiesCancel(Entity one, Entity other)
        {
            // The value of an arctangent is finite where its argument is not.
            if (one.Evaled is Number || other.Evaled is Number || new[] { one, other }.Any(half => !HoldsAnInfinity(half.Replace(node => node is Arctanf ? Integer.Zero : node))))
                return false;
            var sum = (one + other).Simplify();
            return !sum.IsNaN && !HoldsAnInfinity(sum is Providedf(var inner, _) ? inner : sum);
        }

        [System.ThreadStatic] private static Dictionary<(Entity, Variable, Entity, Entity), Entity?>? settledAtInfiniteBounds;
        [System.ThreadStatic] private static object?[]? settledAtInfiniteBoundsUnder;

        private static bool IsAnInfinity(Entity bound) => bound.Evaled is Number.Real { EDecimal: var at } && at.IsInfinity();

        /// <summary>
        /// A definite integral at a few values of its parameters, through its antiderivative there, each taken once and only
        /// when it is asked for.
        /// </summary>
        private sealed class ValuesOfAParameter
        {
            /// <summary>The values tried, the first ones first; the whole ones after them are for a case of one value.</summary>
            [ConstantField] private static readonly Number.Real[] Tried =
            {
                Integer.Create(3), Number.Rational.Create(-1, 2), Number.Rational.Create(1, 2), Integer.Create(-3),
                Integer.One, Integer.MinusOne, Integer.Zero, Integer.Create(2), Integer.Create(-2)
            };
            private const int EnoughValues = 4;

            private readonly Entity antiderivative, from, to;
            private readonly Variable x;
            private readonly IReadOnlyList<Variable> parameters;
            /// <summary>How many limits one of them may ask in all: one that converges is decided within a few dozen.</summary>
            private const int LimitsAtAValue = 300;
            /// <summary>
            /// How many of them left undecided settle that the rest are not asked: that of <c>sin(x) cos(a x)</c> over
            /// <c>[0, +oo)</c> is undecided at every one, and each takes seconds.
            /// </summary>
            private const int UndecidedValues = 2;
            internal bool IsUndecided => taken.Count(value => value.Value is null) == UndecidedValues;
            private readonly Dictionary<int, Number.Complex?> taken = new();
            /// <summary>One of them in the others, where a case holds on that alone.</summary>
            private (Variable Parameter, Entity InTheOthers)? written;
            /// <summary>
            /// How far on the value of each parameter after the first is. Beyond 2 the values are no whole ones, at which a pole is at a bound
            /// more often, and beyond 8 those of one parameter are four times as large.
            /// </summary>
            private int shift;

            internal ValuesOfAParameter(Entity antiderivative, Variable x, Entity from, Entity to, IReadOnlyList<Variable> parameters)
                => (this.antiderivative, this.x, this.from, this.to, this.parameters) = (antiderivative, x, from, to, parameters);

            // The parameters take values of different indices, so that no two are equal.
            private Entity At(Entity entity, int index)
            {
                if (written is var (parameter, inTheOthers))
                    entity = entity.Substitute(parameter, inTheOthers);
                for (var i = 0; i < parameters.Count; i++)
                {
                    var tried = Tried[(index + i * (index % 3 + 1 + shift)) % Tried.Length];
                    entity = entity.Substitute(parameters[i], shift <= 2 ? tried : (tried + Number.Rational.Create(1, 3)) * (shift > 8 && i == shift % parameters.Count ? 4 : 1));
                }
                return entity;
            }

            /// <summary>The integral itself there, or <see langword="null"/> where it is not found.</summary>
            private Number.Complex? Taken(int index)
            {
                if (taken.TryGetValue(index, out var known))
                    return known;
                if (IsUndecided)
                    return null;
                // What is left undecided for want of limits here must not be remembered for a caller with more of them.
                var (remembered, under) = (limitsAtBounds, limitsAtBoundsUnder);
                limitsAtBounds = null;
                try { return taken[index] = LimitFunctional.WithinABudget(LimitsAtAValue, Through); }
                finally { (limitsAtBounds, limitsAtBoundsUnder) = (remembered, under); }

                Number.Complex? Through()
                {
                    var there = At(antiderivative, index).InnerSimplified;
                    var (first, last) = (At(from, index), At(to, index));
                    // Undefined as a whole, it is no antiderivative at this value.
                    return first.Evaled is Number.Real lower && last.Evaled is Number.Real upper
                        && SamplePoints(lower < upper ? lower : upper, lower < upper ? upper : lower)
                            .Any(point => there.Substitute(x, point).Evaled is Number.Complex { IsFinite: true })
                        ? AcrossTheRange(there, x, first, last)?.Evaled as Number.Complex
                        : null;
                }
            }

            /// <summary>
            /// Whether <paramref name="value"/> is the integral at the values tried where <paramref name="condition"/> holds;
            /// where the integral is found at none, whether <paramref name="value"/> claims nothing that is in doubt.
            /// </summary>
            /// <param name="value">What is compared.</param>
            /// <param name="condition">Where it is claimed.</param>
            /// <param name="cancels">Whether two of its infinities could cancel when it is simplified.</param>
            /// <param name="undefinedAtMost">
            /// Whether it differs only by being undefined where the integral is infinite, both of which say that it diverges.
            /// </param>
            /// <remarks>
            /// Simplified as well as written: <c>-2/(2 +oo + a + 1) + 2/(a + 1)</c> is <c>2/(a + 1)</c> at each <c>a</c>, and over
            /// one denominator it is <c>NaN</c>.
            /// </remarks>
            internal bool Agree(Entity value, Entity condition, bool cancels, out bool undefinedAtMost)
            {
                undefinedAtMost = false;
                if (!Compared(value, condition, out var agreed, out var undefined))
                    return false;
                var simplified = value.Simplify();
                var bare = simplified;
                while (bare is Providedf(var inner, _))
                    bare = inner;
                if (cancels && !bare.IsNaN && !HoldsAnInfinity(bare) || !Compared(simplified, condition, out _, out var undefinedSimplified))
                    return false;
                undefinedAtMost = undefined + undefinedSimplified > 0;
                // Seen nowhere, it is asked without its condition, under which the infinities in it are not taken together.
                return !undefinedAtMost && (agreed > 0 || !simplified.IsNaN && IsUndefined(value, condition) is not true
                    && !(value is Providedf(var unconditioned, _) && unconditioned.Simplify().IsNaN));
            }

            /// <summary>
            /// Whether it is nowhere seen to differ, with how often it was seen to agree, and how often it is undefined where
            /// the integral is infinite.
            /// </summary>
            internal bool Compared(Entity value, Entity condition, out int agreed, out int undefined)
            {
                agreed = undefined = 0;
                var compared = 0;
                for (var index = 0; index < Tried.Length && compared < EnoughValues; index++)
                {
                    if (At(condition, index).Evaled is not Boolean holds || !(bool)holds)
                        continue;
                    compared++;
                    if (Taken(index) is not { } integral || At(value, index).Evaled is not Number.Complex claimed)
                        continue;
                    if (claimed.IsNaN && !integral.IsNaN && !integral.IsFinite)
                        undefined++;
                    else if (Same(claimed, integral))
                        agreed++;
                    else
                        return false;
                }
                return true;
            }

            /// <summary>
            /// Whether <paramref name="value"/> is undefined at each of the values tried where <paramref name="condition"/>
            /// holds; <see langword="null"/> where it holds at none.
            /// </summary>
            internal bool? IsUndefined(Entity value, Entity condition)
            {
                var where = Enumerable.Range(0, Tried.Length).Where(index => At(condition, index).Evaled is Boolean holds && (bool)holds).ToList();
                return where.Count == 0 ? null : where.All(index => At(value, index).Evaled.IsNaN);
            }

            /// <summary>
            /// These, or, where <paramref name="condition"/> holds at none of them with a finite integral, others where it does: at last with one
            /// parameter written in the others as an equation in <paramref name="predicate"/> says.
            /// </summary>
            internal ValuesOfAParameter WhereItHolds(Entity condition, Entity predicate)
            {
                return Others().FirstOrDefault(others => others.AnyIsFinite(condition)) ?? this;

                IEnumerable<ValuesOfAParameter> Others()
                {
                    yield return this;
                    // Not found at these, it is not looked for at more, which takes as long again.
                    if (IsUndecided)
                        yield break;
                    // No further where the condition holds at enough of them, as where the integral diverges at each.
                    var held = HeldAt(condition);
                    for (var further = parameters.Count > 1 ? 1 : 9; further <= 16 && held < EnoughValues; further++)
                    {
                        var others = new ValuesOfAParameter(antiderivative, x, from, to, parameters) { shift = further };
                        yield return others;
                        held += others.HeldAt(condition);
                    }
                    held = 0;
                    foreach (var equality in predicate.Nodes.OfType<Equalsf>())
                        foreach (var parameter in parameters)
                            if (equality.ContainsNode(parameter) && TreeAnalyzer.TryGetPolynomial(equality.Left - equality.Right, parameter, out _)
                                && EquationSolver.Solve(equality.Left - equality.Right, parameter) is Set.FiniteSet solutions)
                                foreach (var solution in solutions)
                                {
                                    if (held >= EnoughValues)
                                        yield break;
                                    var others = new ValuesOfAParameter(antiderivative, x, from, to, parameters) { written = (parameter, solution) };
                                    yield return others;
                                    held += others.HeldAt(condition);
                                }
                }
            }

            /// <summary>The integral at other values of the parameters.</summary>
            internal ValuesOfAParameter AtOthers() => new(antiderivative, x, from, to, parameters) { shift = 1 };

            private int HeldAt(Entity condition) => Enumerable.Range(0, Tried.Length).Count(index => At(condition, index).Evaled is Boolean holds && (bool)holds);

            /// <summary>Whether the integral is finite at one of the values where <paramref name="condition"/> holds.</summary>
            internal bool AnyIsFinite(Entity condition)
                => Enumerable.Range(0, Tried.Length).Where(index => At(condition, index).Evaled is Boolean holds && (bool)holds).Take(EnoughValues).Any(index => Taken(index) is { IsFinite: true });

            /// <summary>Whether the integral is found at one of the values where <paramref name="condition"/> holds.</summary>
            internal bool AnyIsFound(Entity condition)
                => Enumerable.Range(0, Tried.Length).Any(index => At(condition, index).Evaled is Boolean holds && (bool)holds && Taken(index) is not null);

            private static bool Same(Number.Complex claimed, Number.Complex integral)
            {
                if (claimed.IsNaN || integral.IsNaN)
                    return claimed.IsNaN && integral.IsNaN;
                return SamePart(claimed.RealPart.EDecimal, integral.RealPart.EDecimal) && SamePart(claimed.ImaginaryPart.EDecimal, integral.ImaginaryPart.EDecimal);

                bool SamePart(EDecimal one, EDecimal other)
                    => !one.IsFinite || !other.IsFinite ? one.CompareTo(other) == 0
                        : one.Subtract(other).Abs().CompareTo(EDecimal.Create(1, -9).Multiply(EDecimal.One.Add(integral.IsFinite ? integral.Abs().EDecimal : EDecimal.One))) < 0;
            }
        }

        /// <summary>
        /// The integral through the change of variable that takes a parameter out of it: with <c>f(c t, c^k s) = c^m f(t, s)</c>
        /// for every <c>c &gt; 0</c>, and bounds that scale as <c>x</c> does, <c>x = c t</c> with <c>c = abs(a)^(1/k)</c> makes
        /// it <c>c^(m + 1)</c> times the integral with <c>a</c> replaced by its sign. <see langword="null"/> where the
        /// integrand is not of that kind in any parameter, or neither integral is found.
        /// </summary>
        /// <remarks>
        /// Each sign is an integral with one parameter less, and one that diverges is seen to: <c>1/(x + a)^2</c> over
        /// <c>[0, +oo)</c> is <c>1/a</c> for <c>a &gt; 0</c> through <c>1/(t + 1)^2</c>, and <c>+oo</c> for <c>a &lt; 0</c>
        /// through <c>1/(t - 1)^2</c>, whose pole is in the range.
        /// </remarks>
        private static Entity? ThroughItsHomogeneity(Entity expr, Variable x, Entity from, Entity to, IReadOnlyList<Variable> parameters)
        {
            foreach (var parameter in parameters)
                foreach (var (numerator, denominator) in new[] { (1, 1), (-1, 1), (2, 1), (-2, 1), (1, 2), (-1, 2), (3, 1), (-3, 1), (4, 1), (-4, 1) })
                {
                    var weight = ERational.Create(numerator, denominator);
                    if (WeightOf(expr, x, parameter, weight) is not { } degree || !Scales(from) || !Scales(to))
                        continue;
                    var positive = At(Integer.One);
                    var negative = At(Integer.MinusOne);
                    if (positive is null && negative is null)
                        return null;
                    var power = Number.Rational.Create(degree.Add(ERational.One).Divide(weight));
                    if (positive is { IsNaN: true } && negative is { IsNaN: true })
                        return Real.NaN;
                    if (positive is not null && positive == negative)
                        return new Providedf(Times(positive, MathS.Abs(parameter)), !new Equalsf(parameter, Integer.Zero));
                    var cases = new List<Providedf>();
                    // Where the integral has no value, leaving the case out says so.
                    if (positive is { IsNaN: false })
                        cases.Add(new Providedf(Times(positive, parameter), parameter > 0));
                    if (negative is { IsNaN: false })
                        cases.Add(new Providedf(Times(negative, -parameter), parameter < 0));
                    return cases.Count == 0 ? null : cases.Count == 1 ? cases[0] : new Piecewise(cases);

                    bool Scales(Entity bound) => IsAnInfinity(bound) || bound.Evaled is Integer { IsZero: true }
                        || bound.ContainsNode(parameter) && WeightOf(bound, x, parameter, weight) is { } boundWeight && boundWeight.CompareTo(ERational.One) == 0;

                    Entity? At(Entity sign)
                    {
                        var integral = expr.Substitute(parameter, sign).Integrate(x, from.Substitute(parameter, sign), to.Substitute(parameter, sign)).InnerSimplified;
                        return integral.Nodes.Any(node => node is Integralf) ? null
                            : integral.Evaled is Number.Complex { IsNaN: true } ? Real.NaN : integral;
                    }

                    // An infinity is not moved by a positive factor.
                    Entity Times(Entity integral, Entity size)
                        => integral.Evaled is Number.Real { IsFinite: false } infinite ? infinite : power.IsZero ? integral : integral * MathS.Pow(size, power);
                }
            return null;
        }

        /// <summary>
        /// The <c>m</c> for which <paramref name="expr"/> is <c>c^m</c> times itself when <paramref name="x"/> is multiplied by
        /// <c>c</c> and <paramref name="parameter"/> by <c>c^k</c>, for every <c>c &gt; 0</c>, with <c>k</c> the
        /// <paramref name="weight"/>; or <see langword="null"/> where that is not seen.
        /// </summary>
        private static ERational? WeightOf(Entity expr, Variable x, Variable parameter, ERational weight)
        {
            if (expr == x)
                return ERational.One;
            if (expr == parameter)
                return weight;
            if (!expr.ContainsNode(x) && !expr.ContainsNode(parameter))
                return ERational.Zero;
            if (expr is not ContinuousNode)
                return null;
            var weights = new List<ERational>();
            foreach (var child in expr.DirectChildren)
                if (Of(child) is { } childWeight)
                    weights.Add(childWeight);
                else
                    return null;
            switch (expr)
            {
                case Sumf or Minusf:
                    return weights[0].CompareTo(weights[1]) == 0 ? weights[0] : null;
                case Mulf:
                    return weights[0].Add(weights[1]);
                case Divf:
                    return weights[0].Subtract(weights[1]);
                case Absf:
                    return weights[0];
                case Signumf:
                    return ERational.Zero;
                // (c^m b)^q = c^(m q) b^q for a positive c^m, at either root of a negative b.
                case Powf(var @base, Number.Rational { ERational: { IsFinite: true } exponent }) when @base.ContainsNode(x) || @base.ContainsNode(parameter):
                    return Of(@base)?.Multiply(exponent);
                // With an argument that does not change, neither does the function of it.
                case Powf or Logf or Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arcsinf or Arccosf or Arctanf or Arccotanf
                    or Arcsecantf or Arccosecantf or Erff or Erfcf or Erfif or Eif or Sif or Cif or Shif or Chif or Lif:
                    return weights.All(childWeight => childWeight.IsZero) ? ERational.Zero : null;
                default:
                    return null;
            }

            ERational? Of(Entity child) => WeightOf(child, x, parameter, weight);
        }

        /// <summary>
        /// <c>F(b) - F(a)</c> through the limits of <paramref name="antiderivative"/> at the bounds, on the condition that it
        /// does not break between them; <see langword="null"/> where that condition or a limit is not found.
        /// </summary>
        /// <remarks>
        /// The limit at an infinite bound of <c>-e^x/(a + e^x)/a</c> is <c>-1/a</c> wherever the pole at <c>ln(-a)</c> is, and it is
        /// the integral's end only where that pole is not in the range. What a break is read from, <c>u</c>, keeps its sign
        /// all over the range exactly where it has one sign at the bounds and at each zero of its derivative between them,
        /// since it is monotonic from each of those to the next: <c>a + e^x</c> has no zero on <c>[0, +oo)</c> just where
        /// <c>a + 1 &gt; 0</c>, and <c>x^2 + a</c> none on the line just where <c>a &gt; 0</c>.
        /// </remarks>
        private static Entity? WhereNothingBreaks(Entity antiderivative, Variable x, Entity from, Entity to, Entity predicate, ValuesOfAParameter known)
        {
            if (!known.AnyIsFound(predicate))
                return null;
            var conditions = new List<Entity>();
            antiderivative = WithItsPowersDecayed(antiderivative, x, from, to, conditions);
            // A condition on the parameters alone is not the limit's to take.
            while (antiderivative is Providedf(var body, var condition) && !condition.ContainsNode(x))
            {
                conditions.Add(condition);
                antiderivative = body;
            }
            if (!TryUnbroken(antiderivative, x, from, to, conditions)
                || LimitWithin(antiderivative, x, to, from) is not { } atTheTop || LimitWithin(antiderivative, x, from, to) is not { } atTheBottom)
                return null;
            var value = InOneDirection(atTheTop, -atTheBottom)
                ?? (IsAnInfinity(atTheTop) ? atTheTop : IsAnInfinity(atTheBottom) ? (-atTheBottom).InnerSimplified : atTheTop - atTheBottom);
            var needed = conditions.Select(condition => condition.InnerSimplified).Where(condition => condition != Boolean.True && condition != predicate).Distinct().ToList();
            var where = needed.Count == 0 ? Boolean.True : needed.Aggregate((all, one) => all & one);
            // Seen to be the integral somewhere at least, so that a condition that never holds is no answer.
            return known.Compared(value, predicate & where, out var agreed, out _) && agreed > 0
                ? needed.Count == 0 ? value : new Providedf(value, where)
                : null;
        }

        /// <summary>The most limits a case that is undefined is taken to its limit in, so that one that is not decided costs little.</summary>
        private const int FewLimits = 10;
        /// <summary>One of this size or over it, as of a cubic with a parameter, is not taken to its limit: that costs gigabytes and is not decided.</summary>
        private const int MostNodes = 200;

        /// <summary>
        /// The limit of <paramref name="antiderivative"/> at <paramref name="bound"/> from inside the range, or
        /// <see langword="null"/> where it is not decided or holds an infinity a parameter decides the sign of.
        /// </summary>
        private static Entity? LimitWithin(Entity antiderivative, Variable x, Entity bound, Entity otherBound, int limits = LimitsAtABound)
        {
            var limit = IsAnInfinity(bound)
                ? LimitAtTheBound(antiderivative, x, bound, ((Number.Real)bound.Evaled).EDecimal.IsPositiveInfinity() ? ApproachFrom.Left : ApproachFrom.Right, limits: limits)
                : AtTheBound(antiderivative, x, bound, otherBound, continuousInside: false)?.InnerSimplified;
            return limit is null || limit.IsNaN || limit.Nodes.Any(node => node is Limitf) || limit is not Number && HoldsAnInfinity(limit) ? null : limit;
        }

        /// <summary>
        /// <paramref name="antiderivative"/> with each power <c>u^g</c> of a <c>u</c> that grows without bound at an infinite
        /// bound, <c>g</c> a parameter's, replaced by its limit 0 for a negative <c>g</c>, where it stands alone and both
        /// bounds are infinite; that <c>g &lt; 0</c> is added to <paramref name="conditions"/>.
        /// </summary>
        /// <remarks><c>(x^2 + 1)^(1 - a)</c>, the antiderivative of <c>x/(x^2 + 1)^a</c>, decays just where <c>1 - a &lt; 0</c>.</remarks>
        private static Entity WithItsPowersDecayed(Entity antiderivative, Variable x, Entity from, Entity to, List<Entity> conditions)
        {
            if (!IsAnInfinity(from) || !IsAnInfinity(to))
                return antiderivative;
            foreach (var power in antiderivative.Nodes.OfType<Powf>().Distinct().ToList())
                if (power.Base.ContainsNode(x) && !power.Exponent.ContainsNode(x) && power.Exponent.Vars.Any()
                    && StandsAlone(antiderivative, power, x)
                    && new[] { from, to }.All(bound => LimitWithin(power.Base, x, bound, bound) is Number.Real { EDecimal: var at } && at.IsPositiveInfinity())
                    && AntiderivativeBreaks.Inside(MathS.Ln(power.Base), x, Real.NegativeInfinity, Real.PositiveInfinity) is { Count: 0 })
                {
                    conditions.Add(power.Exponent < 0);
                    antiderivative = antiderivative.Replace(node => node == power ? Integer.Zero : node).InnerSimplified;
                }
            return antiderivative;
        }

        /// <summary>
        /// Adds to <paramref name="conditions"/> what the parameters must satisfy for <paramref name="node"/> not to break
        /// strictly between the bounds, read node by node as <see cref="AntiderivativeBreaks.Inside"/> reads it, and says
        /// whether that was found.
        /// </summary>
        private static bool TryUnbroken(Entity node, Variable x, Entity from, Entity to, List<Entity> conditions)
        {
            if (!node.ContainsNode(x))
                return true;
            if (node.Vars.All(variable => variable == x) && from.Evaled is Number.Real lower && to.Evaled is Number.Real upper)
                return AntiderivativeBreaks.Inside(node, x, lower < upper ? lower : upper, lower < upper ? upper : lower) is { Count: 0 };
            var unbroken = node switch
            {
                Variable or Sumf or Minusf or Mulf or Absf or Sinf or Cosf or Erff or Erfcf or Erfif or Sif or Shif => true,
                Powf(var @base, _) when !@base.ContainsNode(x) => @base.Evaled is Number.Real { IsPositive: true } || @base.Vars.Any(),
                Powf(_, Integer { IsNegative: false }) => true,
                Powf(var @base, _) => TryToKeepItsSign(@base, x, from, to, conditions),
                Divf(_, var denominator) => !denominator.ContainsNode(x) || TryToKeepItsSign(denominator, x, from, to, conditions),
                Logf(var @base, var argument) => !@base.ContainsNode(x) && TryToKeepItsSign(argument, x, from, to, conditions),
                Signumf(var argument) => TryToKeepItsSign(argument, x, from, to, conditions),
                Arccotanf(var argument) => IsRealWithRealRoots(argument) && TryToKeepItsSign(argument, x, from, to, conditions),
                Eif(var argument) => TryToKeepItsSign(argument, x, from, to, conditions),
                Cif(var argument) => TryToKeepItsSign(argument, x, from, to, conditions),
                Chif(var argument) => TryToKeepItsSign(argument, x, from, to, conditions),
                // Its cut is met only off the real line.
                Arctanf(var argument) => IsRealWithRealRoots(argument),
                _ => false
            };
            return unbroken && node.DirectChildren.All(child => TryUnbroken(child, x, from, to, conditions));

            // Real for real parameters where the roots of the parameters in it are, which is added.
            bool IsRealWithRealRoots(Entity argument)
            {
                foreach (var part in argument.Nodes)
                    if (part is Powf(var radicand, Number.Rational and not Integer))
                    {
                        if (radicand.ContainsNode(x))
                            return false;
                        conditions.Add(radicand > 0);
                    }
                    else if (part is not (Variable or Number.Real or Sumf or Minusf or Mulf or Divf or Powf(_, Integer)))
                        return false;
                return true;
            }
        }

        /// <summary>
        /// Adds to <paramref name="conditions"/> that <paramref name="argument"/> has one sign at the bounds and at the zeros
        /// of its derivative between them, and so all over the range; says whether those zeros were found.
        /// </summary>
        private static bool TryToKeepItsSign(Entity argument, Variable x, Entity from, Entity to, List<Entity> conditions)
        {
            if (IsASumOfEvenPowers(argument, x))
                return true;
            switch (argument)
            {
                case Mulf(var left, var right):
                    return (!left.ContainsNode(x) || TryToKeepItsSign(left, x, from, to, conditions))
                        && (!right.ContainsNode(x) || TryToKeepItsSign(right, x, from, to, conditions));
                case Divf(var numerator, _):
                    // Its denominator is read as one.
                    return !numerator.ContainsNode(x) || TryToKeepItsSign(numerator, x, from, to, conditions);
                case Powf(var @base, Number.Real { IsPositive: true }) when @base.ContainsNode(x):
                    return TryToKeepItsSign(@base, x, from, to, conditions);
                case Powf(var @base, _) when !@base.ContainsNode(x):
                    return true;
            }
            var (first, last) = (from.Evaled as Number.Real, to.Evaled as Number.Real);
            var numeric = first is not null && last is not null;
            var (lower, upper) = !numeric ? (Real.NegativeInfinity, Real.PositiveInfinity) : first! < last! ? (first!, last!) : (last!, first!);
            if (numeric && argument.Vars.All(variable => variable == x))
                return AntiderivativeBreaks.Inside(MathS.Ln(argument), x, lower, upper) is { Count: 0 };
            var derivative = argument.Differentiate(x).InnerSimplified;
            var turns = new List<(Entity At, Number.Real Value)>();
            if (derivative.ContainsNode(x)
                && (derivative.Vars.Any(variable => variable != x)
                    || AntiderivativeBreaks.Inside(derivative, x, lower, upper) is not { Count: 0 }
                    || !AntiderivativeBreaks.ZerosOf(derivative, x, lower, upper, turns)
                    // Beside a bound that is no number, a turn anywhere may be between them or not.
                    || !numeric && turns.Count > 0))
                return false;
            var values = new List<Entity>();
            foreach (var point in turns.Select(turn => turn.At).Prepend(from).Append(to))
            {
                var there = IsAnInfinity(point) ? LimitWithin(argument, x, point, point) : argument.Substitute(x, point).InnerSimplified;
                if (there is null || there.IsNaN)
                    return false;
                // A zero at a bound is not between them.
                if (there is not Number.Complex { IsZero: true })
                    values.Add(there);
                else if (point != from && point != to)
                    return false;
            }
            if (values.OfType<Number>().Any(value => value is not Number.Real))
                return false;
            var signs = values.OfType<Number.Real>().Select(value => value.IsPositive).Distinct().ToList();
            var symbolic = values.Where(value => value is not Number).ToList();
            if (signs.Count > 1)
                return false;
            if (signs.Count == 1)
                conditions.AddRange(symbolic.Select(value => signs[0] ? value > 0 : value < 0));
            else
                conditions.AddRange(symbolic.Skip(1).Select(value => symbolic[0] * value > 0));
            return true;
        }
    }
}
