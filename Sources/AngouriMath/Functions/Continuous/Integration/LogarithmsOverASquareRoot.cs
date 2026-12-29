//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Functions;
using AngouriMath.Functions.Algebra;
using AngouriMath.Convenience;

namespace AngouriMath
{
    partial record Entity
    {
        /// <summary>
        /// Where no logarithm or arctangent in <paramref name="antiderivative"/> that is over a root or a logarithm of
        /// <paramref name="x"/> steps at its cut between the bounds, for letters that are real. Where that is not decided and a step may be seen at numbers, or
        /// too few of them are read, it is where no radicand is negative between the bounds, nor what a logarithm is of, and <see langword="null"/> where a step is
        /// seen there as well.
        /// </summary>
        /// <remarks>
        /// With <c>w = sqrt(R)</c> the argument is <c>u = (P + S w)/(Q + T w)</c>, real where <c>R &gt;= 0</c>. Where <c>R &lt; 0</c> its
        /// imaginary part has the sign of <c>N = S Q - P T</c>, so that u is on the cut where it is negative at a zero of N, or at one of R.
        /// The logarithm has its value from above the cut there, and steps where u goes on below it, <c>N &lt; 0</c>: that of
        /// <c>1/(sqrt(x^2 + a) (x^2 + 1))</c> at 0 for <c>a &lt; 0</c>. A step is <c>2 pi i</c> times what the logarithm is multiplied by there.
        /// https://github.com/asc-community/AngouriMath/issues/3246
        /// <c>arctan(ln(x)/sqrt(a))</c> steps by <c>pi</c> at -1, as <c>ln(x) = ln(-x) + pi i</c> there. No step of this one is placed.
        /// https://github.com/asc-community/AngouriMath/issues/3247
        /// </remarks>
        private static Entity? WhereNothingStepsAtItsCut(Entity antiderivative, Variable x, Entity from, Entity to, Entity? given, System.Lazy<Entity?> value)
        {
            var hasLetterBounds = from.Vars.Concat(to.Vars).Any(static name => !name.IsConstant);
            if (from == to || !HoldsOne(antiderivative))
                return Boolean.True;
            // Simplify asks for the same one many times where the integral stays unevaluated.
            if (whereNoneSteps is null || whereNoneStepsUnder is null || !SettingsState.StillHolds(whereNoneStepsUnder))
                (whereNoneSteps, whereNoneStepsUnder) = (new(), SettingsState.Snapshot());
            var (into, stamp) = (whereNoneSteps, whereNoneStepsUnder);
            var key = (antiderivative, x, from, to, given);
            if (into.TryGetValue(key, out var found))
                return found;
            var isDecided = true;
            var condition = In(antiderivative, antiderivative, given);
            found = isDecided ? condition : WhereNoStepIsSeen();
            // With the letters put in first it may have its value.
            if (found == Boolean.False)
                found = null;
            if (SettingsState.StillHolds(stamp))
            {
                if (into.Count >= 256)
                    into.Clear();
                into[key] = found;
            }
            return found;

            bool HoldsOne(Entity part) => part.Nodes.Any(MayStep);

            // With numbers for all the letters it is asked elsewhere.
            bool MayStep(Entity node)
                => ArgumentOverACut(node) is { } argument && argument.Nodes.Any(inner => RealWhereNotNegative(inner, x) is not null)
                    && (hasLetterBounds || argument.Vars.Any(name => name != x && !name.IsConstant));

            // sqrt(R) c is on two rays from 0, for R > 0 and R < 0, and arctan has no cut at 0: where c is not of x, only c^2 R = -1 is at an
            // end of its cut, where the arctangent is unbounded, and that is a pole and no step.
            bool IsATimesOneRoot(Entity argument)
            {
                if (argument.Nodes.OfType<Powf>().FirstOrDefault(node => RealWhereNotNegative(node, x) is not null) is not { Exponent: Number.Rational { Numerator: var up, Denominator: var index } } root
                    || up != 1 || index != 2)
                    return false;
                var w = Variable.CreateUnique(argument, "w");
                return TreeAnalyzer.TryGetPolyLinear(argument.Substitute(root, w), w, out var times, out var rest) && !times.ContainsNode(x) && rest == Number.Integer.Zero;
            }

            // The condition of the logarithms in a part of the whole, where the case given holds.
            Entity In(Entity part, Entity whole, Entity? given)
            {
                Entity all = Boolean.True;
                if (!HoldsOne(part))
                    return all;
                if (MayStep(part))
                {
                    if (part is Logf logarithm && WhereItDoesNotStep(logarithm, whole, x, from, to, given) is { } where)
                        return where;
                    if (part is Arctanf(var argument) && IsATimesOneRoot(argument))
                        return all;
                    isDecided = false;
                }
                else if (part is Piecewise cases)
                    foreach (var @case in cases.Cases)
                    {
                        var inTheCase = In(@case.Expression, whole.Substitute(part, @case.Expression), given is null ? @case.Predicate : given & @case.Predicate);
                        if (inTheCase != Boolean.True)
                            all = BothHold(all, new Notf(@case.Predicate) | inTheCase);
                    }
                else
                    foreach (var child in part.DirectChildren.Distinct())
                        all = BothHold(all, In(child, whole, given));
                return all;
            }

            // A search and no proof: a step that is between the bounds at none of the values read is not found, and the integral has
            // the value there that it had.
            Entity? WhereNoStepIsSeen()
            {
                // The case of an equation holds at few values, and its integral is defined at fewer.
                var (read, narrowed, enough) = (0, false, given is not null && TheConjuncts(given).Any(static one => one is Equalsf) ? 2 : 6);
                var noneIsNegative = NoRadicandIsNegative(out var isReal);
                var clear = new List<(Entity At, Number.Real From, Number.Real To)>();
                foreach (var (values, start, end) in BreaksBetweenTheBounds.SamplesOf(antiderivative, x, from, to, given))
                {
                    var there = At(antiderivative).InnerSimplified;
                    if (At(condition).Evaled != Boolean.True || !IsFinite(there, start) || !IsFinite(there, end))
                        continue;
                    // All is real there, and nothing steps; nor within a range already read, unless that was read much more coarsely.
                    var (lower, upper) = start < end ? (start, end) : (end, start);
                    if (isReal && noneIsNegative is not null && At(noneIsNegative).Evaled == Boolean.True
                        || clear.Any(range => range.From <= lower && upper <= range.To && range.To - range.From is Number.Real { IsFinite: true } length
                            && length <= 4 * (upper - lower) && range.At == there))
                    {
                        read++;
                        continue;
                    }
                    var crossings = AntiderivativeBreaks.CutCrossings(there, x, lower, upper);
                    // One that is not settled matters only where the integral has a value.
                    if (crossings is null && (narrowed || value.Value is { } whole && At(whole).Evaled is not Number.Complex { IsFinite: true }))
                        continue;
                    read++;
                    if (crossings is { Count: 0 })
                    {
                        clear.Add((there, lower, upper));
                        continue;
                    }
                    // The rest is read under the narrower condition, and a step that is seen must not be under it.
                    if (narrowed || noneIsNegative is not { } real || crossings is not null && At(real).Evaled == Boolean.True)
                        return null;
                    if (isReal)
                        return real;
                    (condition, narrowed) = (real, true);

                    Entity At(Entity expr) => values.Aggregate(expr, static (all, pair) => all.Substitute(pair.Key, pair.Value));
                }
                return narrowed || read >= enough ? condition : noneIsNegative;

                bool IsFinite(Entity expr, Entity at) => expr.Substitute(x, at).Evaled is Number.Complex { IsFinite: true };
            }

            // Between the bounds, nor what a logarithm inside is of; null where one is no quadratic polynomial. Where the arguments hold
            // nothing else that may not be real, they are real there, and nothing steps.
            Entity? NoRadicandIsNegative(out bool isReal)
            {
                Entity zero = Number.Integer.Zero;
                Entity all = Boolean.True;
                var nodes = antiderivative.Nodes.Where(MayStep).SelectMany(static node => ArgumentOverACut(node)!.Nodes).Distinct().ToList();
                isReal = nodes.All(node => node is Variable or Number.Real or Sumf or Minusf or Mulf or Divf or Powf(_, Number.Integer) || RealWhereNotNegative(node, x) is not null);
                foreach (var node in nodes.Select(node => RealWhereNotNegative(node, x)).OfType<Entity>().Distinct())
                {
                    // ln(q) is not negative where q is not below 1.
                    var radicand = node is Logf(var @base, var q) && @base == MathS.e ? (q - 1).InnerSimplified : node;
                    // Not negative at both bounds, where both sides of a quotient of linear ones keep their signs.
                    if (radicand is Divf(var over, var under) && under.ContainsNode(x) && !IsAnInfinity(from) && !IsAnInfinity(to)
                        && TreeAnalyzer.TryGetPolyLinear(over, x, out _, out _) && TreeAnalyzer.TryGetPolyLinear(under, x, out _, out _))
                    {
                        all = BothHold(all, IsNotNegativeAt(radicand, x, from) & IsNotNegativeAt(radicand, x, to) & new GreaterOrEqualf(over.Substitute(x, from) * over.Substitute(x, to), zero)
                            & new Greaterf(under.Substitute(x, from) * under.Substitute(x, to), zero));
                        continue;
                    }
                    if (!TreeAnalyzer.TryGetPolyQuadratic(radicand, x, out var a, out var b, out var c))
                        return null;
                    all = BothHold(all, IsNotNegativeAt(radicand, x, from) & IsNotNegativeAt(radicand, x, to));
                    if (a != zero)
                        all = BothHold(all, new LessOrEqualf(a, zero) | new LessOrEqualf(MathS.Sqr(b) - 4 * a * c, zero) | new GreaterOrEqualf(Slope(from) * Slope(to), zero));

                    // Its sign for a > 0.
                    Entity Slope(Entity at) => at.Evaled is Number.Real { IsFinite: false, IsNaN: false } infinite ? Number.Integer.Create(infinite.IsNegative ? -1 : 1) : 2 * a * at + b;
                }
                return all.InnerSimplified;
            }
        }

        [System.ThreadStatic] private static Dictionary<(Entity, Variable, Entity, Entity, Entity?), Entity?>? whereNoneSteps;
        [System.ThreadStatic] private static object?[]? whereNoneStepsUnder;

        /// <summary>Where <paramref name="logarithm"/> of <paramref name="whole"/> does not step between the bounds, or <see langword="null"/>.</summary>
        private static Entity? WhereItDoesNotStep(Logf logarithm, Entity whole, Variable x, Entity from, Entity to, Entity? given)
        {
            Entity zero = Number.Integer.Zero;
            var u = logarithm.Antilogarithm;
            var standIn = Variable.CreateUnique(whole, "u");
            var factor = whole.Substitute(logarithm, standIn).Differentiate(standIn).Replace(static node => Bare(node)).InnerSimplified;
            var condition = WithoutItsFactor();
            // (a - 1)/2 for ln(1 - sqrt(x + a)), whose logarithm is not there at a = 1.
            return condition is null || condition == Boolean.True || factor is Number || factor.ContainsNode(x)
                || !factor.Nodes.All(static node => node is Variable or Number.Real or Sumf or Minusf or Mulf or Powf(_, Number.Integer { EInteger.Sign: > 0 }))
                ? condition : new Equalsf(factor, zero) | condition;

            Entity? WithoutItsFactor()
            {
                var roots = u.Nodes.OfType<Powf>().Where(node => node.ContainsNode(x) && node.Exponent is Number.Rational and not Number.Integer).Distinct().ToList();
                var half = Number.Rational.Create(1, 2);
                // sqrt(A)/sqrt(B) is 1/w for a w over B where A > 0, and is real where both are negative.
                var quotient = roots.Count == 2 && roots.All(root => root.Exponent == half)
                    ? u.Nodes.OfType<Divf>().FirstOrDefault(node => roots.Contains(node.Dividend) && roots.Contains(node.Divisor)) : null;
                if (logarithm.Base.ContainsNode(x) || factor.ContainsNode(standIn) || roots.Count != 1 && quotient is null
                    || (quotient?.Divisor ?? roots[0]) is not Powf(var radicand, Number.Rational power) root || power.Abs() != half)
                    return null;
                var w = Variable.CreateUnique(u, "w");
                var inW = u.Substitute(quotient ?? (Entity)root, w);
                var (above, below) = inW switch
                {
                    Divf(var numerator, var denominator) => (numerator, denominator),
                    Sumf(var rest, Divf(var numerator, var denominator)) => (numerator + rest * denominator, denominator),
                    _ => (inW, Number.Integer.One)
                };
                if (!TreeAnalyzer.TryGetPolyLinear(above, w, out var s, out var p) || !TreeAnalyzer.TryGetPolyLinear(below, w, out var t, out var q))
                    return null;
                // Of 1/w it is that of w once both are multiplied by it.
                if (power.IsNegative || quotient is not null)
                    (p, s, q, t) = (s, p, t, q);
                // Real but for w: a root of a letter is where the case says that its radicand is not negative.
                if (new[] { p, s, q, t }.Concat(roots.Select(static one => one.Base)).SelectMany(static part => part.Nodes).Any(node => !(node is Variable or Number.Real
                        or Sumf or Minusf or Mulf or Divf or Powf(_, Number.Integer) or Powf(Variable { IsConstant: true }, _)
                        || node is Powf(var ofTheRoot, Number.Rational { Denominator: var index }) && index == 2 && SignOf(ofTheRoot) > 0)))
                    return null;
                var n = Bare((s * q - p * t).Simplify());
                // Without its positive factors, which are not real outside the case.
                foreach (var positive in n.Nodes.OfType<Powf>().Where(node => node.Exponent is Number.Rational { Denominator: var index } && index == 2 && SignOf(node.Base) > 0).Distinct().ToList())
                    if (TreeAnalyzer.TryGetPolyLinear(n.Substitute(positive, w), w, out var times, out var rest) && rest.Evaled is Number.Complex { IsZero: true })
                        n = times;
                var sign = n.ContainsNode(x) ? 0 : SignOf(n);
                // At a zero of A the one of a quotient is s/t, and where only A is negative its imaginary part has the other sign.
                if (quotient is { Dividend: Powf(var other, _) })
                    return sign != 0 && AtAZeroOf(radicand, other, p / q, sign) is { } atB && AtAZeroOf(other, radicand, s / t, -sign) is { } atA
                        ? BothHold(atA, atB).InnerSimplified : null;
                // Above the cut wherever it is not real, or real everywhere.
                if (sign > 0 || IsASumOfEvenPowers(radicand, x))
                    return Boolean.True;
                if (radicand is Divf(var ofA, var ofB))
                    return sign != 0 && AtAZeroOf(ofA, ofB, p / q, 0) is { } atA0 && AtAZeroOf(ofB, ofA, s / t, 0) is { } atB0
                        ? BothHold(atA0, atB0).InnerSimplified : null;
                // Written without a quotient, which has a condition of its own where its divisor is 0: R = a x^2 + b x + c, N = slope x + intercept.
                if (!TreeAnalyzer.TryGetPolyQuadratic(radicand, x, out var a, out var b, out var c) || !TreeAnalyzer.TryGetPolyLinear(n, x, out var slope, out var intercept))
                    return null;
                Entity steps = Boolean.True;
                if (n.ContainsNode(x))
                {
                    if (SignOf(s / t) is not (var there and not 0))
                        return null;
                    if (there < 0 && !IsZero(factor.Substitute(x, -intercept / slope)))
                        steps = new GreaterOrEqualf(a * MathS.Sqr(intercept) - b * slope * intercept + c * MathS.Sqr(slope), zero) | OnOneSide(n);
                }
                if (SignOf(p / q) is not (var atTheRoot and not 0))
                    return null;
                if (atTheRoot > 0)
                    return steps.InnerSimplified;
                if (a == zero)
                    return BothHold(steps, new Greaterf((intercept * b - slope * c) * b, zero) | OnOneSide(radicand)).InnerSimplified;
                var rootOfIt = MathS.Sqrt((MathS.Sqr(b) - 4 * a * c).InnerSimplified);
                // The steps at two zeros of R cancel where N has one sign, and where the logarithm is multiplied by the same at both.
                if (!n.ContainsNode(x) && (!factor.ContainsNode(x) || IsZero(factor.Substitute(x, (rootOfIt - b) / (2 * a)) - factor.Substitute(x, (-rootOfIt - b) / (2 * a)))))
                    return (sign < 0 ? OnOneSide(radicand) : new Greaterf(n, zero) | OnOneSide(radicand)).InnerSimplified;
                var discriminant = rootOfIt is Powf(var under, _) ? under : MathS.Sqr(rootOfIt);
                // R is negative just below the zero that has the root of the discriminant added, whatever the sign of a, and just above the other.
                var atBoth = At(rootOfIt, a * (2 * a * x + b - rootOfIt)) & At(-rootOfIt, -a * (2 * a * x + b + rootOfIt));
                return BothHold(steps, new Lessf(discriminant, zero) | new LessOrEqualf(discriminant, zero) & OnOneSide(radicand)
                    | (a is Number ? atBoth : new Notf(new Equalsf(a, zero)) & atBoth)).InnerSimplified;

                // It steps at the zero of two that are linear, or at both of two a x^2 + c: where the other has the other sign, or, for
                // the two under one root and a sign of 0, always. The zero itself is on the side where the argument is real.
                Entity? AtAZeroOf(Entity one, Entity another, Entity there, int sign)
                {
                    if (SignOf(there) is var its and >= 0)
                        return its == 0 ? null : Boolean.True;
                    if (!TreeAnalyzer.TryGetPolyQuadratic(one, x, out var a, out var b, out var c) || !TreeAnalyzer.TryGetPolyQuadratic(another, x, out var a2, out var b2, out var c2)
                        || !(a == zero && a2 == zero || b == zero && b2 == zero && !factor.ContainsNode(x)))
                        return null;
                    var theOther = (c2 * (a + b) - (a2 + b2) * c) * (a + b);
                    return sign == 0 ? OnOneSide(theOther * one) : new GreaterOrEqualf(sign * theOther, zero) | OnOneSide(-sign * one);
                }

                Entity At(Entity plusOrMinus, Entity past) => new Greaterf(a * (slope * (plusOrMinus - b) + 2 * a * intercept), zero) | OnOneSide(past);
            }

            // Negative at both bounds or at none.
            Entity OnOneSide(Entity expr)
                => IsNotNegativeAt(expr, x, from) & IsNotNegativeAt(expr, x, to) | IsNegativeAt(expr, x, from) & IsNegativeAt(expr, x, to);

            static bool IsZero(Entity expr) => Bare(expr.Simplify()).Evaled is Number.Complex { IsZero: true };

            // -1 or 1, as the case says, and 0 where it does not.
            int SignOf(Entity expr)
            {
                if (SignInTheCase(expr) is var said and not 0)
                    return said;
                var sign = 1;
                foreach (var factor in Mulf.LinearChildren(Bare(expr.Simplify())))
                    sign *= factor switch
                    {
                        Number.Real number => number.IsFinite ? number.EDecimal.Sign : 0,
                        // 0 only where the logarithm is divided by it.
                        Powf(Variable, Number.Integer { EInteger.IsEven: true }) => 1,
                        Sumf when IsASumOfEvenPowers(factor, x) => 1,
                        Powf(var ofTheRoot, Number.Rational { Denominator: var index }) when index == 2 => SignOf(ofTheRoot) > 0 ? 1 : 0,
                        _ => SignInTheCase(factor)
                    };
                return sign;
            }

            int SignInTheCase(Entity expr)
            {
                foreach (var said in given is null ? Enumerable.Empty<Entity>() : TheConjuncts(given))
                    if (said is Greaterf or Lessf && said.DirectChildren[0] - said.DirectChildren[1] is var side)
                        foreach (var ratio in new[] { expr / side, expr * side })
                            if (Bare(ratio.Simplify()) is Number.Real { IsFinite: true, IsZero: false } number)
                                return number.EDecimal.Sign * (said is Greaterf ? 1 : -1);
                return 0;
            }

            static Entity Bare(Entity expr) => expr is Providedf(var inner, _) ? inner : expr;
        }

        private static IEnumerable<Entity> TheConjuncts(Entity all) => all is Andf(var left, var right) ? TheConjuncts(left).Concat(TheConjuncts(right)) : new[] { all };

        // At an infinite bound by the leading term, as a x^2 + b x has no value there.
        private static Entity IsNotNegativeAt(Entity expr, Variable x, Entity at)
        {
            Entity zero = Number.Integer.Zero;
            if (at.Evaled is not Number.Real { IsFinite: false, IsNaN: false } infinite || !TreeAnalyzer.TryGetPolyQuadratic(expr, x, out var a, out var b, out var c))
                return new GreaterOrEqualf(expr.Substitute(x, at), zero);
            var along = infinite.IsNegative ? -b : b;
            return (new Greaterf(a, zero) | new Equalsf(a, zero) & (new Greaterf(along, zero) | new Equalsf(along, zero) & new GreaterOrEqualf(c, zero))).InnerSimplified;
        }

        private static Entity IsNegativeAt(Entity expr, Variable x, Entity at)
            => at.Evaled is Number.Real { IsFinite: false } ? new Notf(IsNotNegativeAt(expr, x, at)).InnerSimplified : new Lessf(expr.Substitute(x, at), Number.Integer.Zero);

        private static Entity BothHold(Entity one, Entity other) => one == Boolean.True ? other : other == Boolean.True ? one : one & other;

        // Of a function that steps by a constant at its cut.
        private static Entity? ArgumentOverACut(Entity node)
            => node switch { Logf(_, var argument) => argument, Arctanf(var argument) => argument, Arccotanf(var argument) => argument, _ => null };

        /// <summary>The radicand of a root over <paramref name="x"/>, or what a logarithm is of: where it is not negative the node is real.</summary>
        private static Entity? RealWhereNotNegative(Entity node, Variable x)
            => node switch
            {
                Powf(var radicand, Number.Rational and not Number.Integer) when radicand.ContainsNode(x) => radicand,
                Logf(Number.Real or Variable { IsConstant: true }, var argument) when argument.ContainsNode(x) => argument,
                _ => null
            };
    }
}
