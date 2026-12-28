//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Functions;

namespace AngouriMath
{
    partial record Entity
    {
        /// <summary>
        /// Where no logarithm of <paramref name="antiderivative"/> that is over a square root with a letter under it steps by
        /// <c>2 pi i</c> between the bounds, for letters that are real; <see langword="null"/> where that is not decided.
        /// </summary>
        /// <remarks>
        /// With <c>w = sqrt(R)</c> the argument is <c>u = (P + S w)/(Q + T w)</c>, real where <c>R &gt;= 0</c>. Where <c>R &lt; 0</c> its
        /// imaginary part has the sign of <c>N = S Q - P T</c>, so that u is on the cut where it is negative at a zero of N, or at one of R.
        /// The logarithm has its value from above the cut there, and steps where u goes on below it, <c>N &lt; 0</c>: that of
        /// <c>1/(sqrt(x^2 + a) (x^2 + 1))</c> at 0 for <c>a &lt; 0</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3246
        /// </remarks>
        private static Entity? WhereNoLogarithmOverARootSteps(Entity antiderivative, Variable x, Entity from, Entity to, Entity? given)
        {
            if (from == to || !antiderivative.Nodes.Any(node => node is Logf(_, var argument) && RootsOver(argument, x).Any()))
                return Boolean.True;
            if (antiderivative is Piecewise cases)
            {
                Entity all = Boolean.True;
                foreach (var @case in cases.Cases)
                    if (WhereNoLogarithmOverARootSteps(@case.Expression, x, from, to, given is null ? @case.Predicate : given & @case.Predicate) is not { } inTheCase)
                        return null;
                    else if (inTheCase != Boolean.True)
                        all = Both(all, new Notf(@case.Predicate) | inTheCase);
                return all;
            }
            if (antiderivative is Logf(var @base, var antilogarithm))
                return @base.ContainsNode(x) ? null : WhereItDoesNotStep(antilogarithm);
            Entity condition = Boolean.True;
            foreach (var child in antiderivative.DirectChildren.Distinct())
                if (WhereNoLogarithmOverARootSteps(child, x, from, to, given) is not { } one)
                    return null;
                else
                    condition = Both(condition, one);
            return condition;

            Entity? WhereItDoesNotStep(Entity u)
            {
                var roots = u.Nodes.OfType<Powf>().Where(node => node.ContainsNode(x) && node.Exponent is Number.Rational and not Number.Integer).Distinct().ToList();
                var half = Number.Rational.Create(1, 2);
                // sqrt(A)/sqrt(B) is 1/w for a w over B where A > 0, and is real where both are negative.
                var quotient = roots.Count == 2 && roots.All(root => root.Exponent == half)
                    ? u.Nodes.OfType<Divf>().FirstOrDefault(node => roots.Contains(node.Dividend) && roots.Contains(node.Divisor)) : null;
                if (roots.Count != 1 && quotient is null || (quotient?.Divisor ?? roots[0]) is not Powf(var radicand, Number.Rational power) root || power.Abs() != half)
                    return null;
                var w = Variable.CreateUnique(u, "w");
                var inW = u.Substitute(quotient ?? (Entity)root, w);
                var (above, below) = inW is Divf(var numerator, var denominator) ? (numerator, denominator) : (inW, Number.Integer.One);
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
                // Where A is 0 the one of a quotient is s/t, and where only A is negative its imaginary part has the other sign.
                if (quotient is not null && (sign >= 0 || SignOf(s / t) <= 0))
                    return null;
                // Above the cut wherever it is not real, or real everywhere.
                if (sign > 0 || quotient is null && IsASumOfEvenPowers(radicand, x))
                    return Boolean.True;
                Entity steps = Boolean.True;
                if (n.ContainsNode(x))
                {
                    if (!TreeAnalyzer.TryGetPolyLinear(n, x, out var slope, out var intercept) || SignOf(s / t) is not (var there and not 0))
                        return null;
                    if (there < 0)
                        steps = new GreaterOrEqualf(radicand.Substitute(x, -intercept / slope), Number.Integer.Zero) | OnOneSide(n);
                }
                if (SignOf(p / q) is not (var atTheRoot and not 0))
                    return null;
                if (atTheRoot > 0)
                    return steps.InnerSimplified;
                var isLinear = TreeAnalyzer.TryGetPolyLinear(radicand, x, out var rises, out var constant);
                if (quotient is { Dividend: Powf(var other, _) })
                    return isLinear ? (new LessOrEqualf(other.Substitute(x, -constant! / rises!), Number.Integer.Zero) | OnOneSide(radicand)).InnerSimplified : null;
                Entity? a = null, b = null, c = null;
                if (!isLinear && !TreeAnalyzer.TryGetPolyQuadratic(radicand, x, out a, out b, out c))
                    return null;
                // Below it wherever it is not real, so that the steps at two zeros of R cancel.
                if (!n.ContainsNode(x))
                    return (sign < 0 ? OnOneSide(radicand) : new Greaterf(n, Number.Integer.Zero) | OnOneSide(radicand)).InnerSimplified;
                if (isLinear)
                    return Both(steps, IsAboveAt(-constant! / rises!, OnOneSide(radicand))).InnerSimplified;
                // R is negative just below the zero that has the root of the discriminant added, whatever the sign of a, and just above the other.
                var discriminant = (MathS.Sqr(b!) - 4 * a! * c!).InnerSimplified;
                var (upper, lower) = ((-b! + MathS.Sqrt(discriminant)) / (2 * a!), (-b! - MathS.Sqrt(discriminant)) / (2 * a!));
                return Both(steps, new Lessf(discriminant, Number.Integer.Zero) | new LessOrEqualf(discriminant, Number.Integer.Zero) & OnOneSide(radicand)
                    | IsAboveAt(upper, OnOneSide(x - upper)) & IsAboveAt(lower, OnOneSide(lower - x))).InnerSimplified;

                Entity IsAboveAt(Entity zero, Entity otherwise) => new Greaterf(n.Substitute(x, zero), Number.Integer.Zero) | otherwise;
            }

            // Negative at both bounds or at none.
            Entity OnOneSide(Entity expr)
                => new GreaterOrEqualf(expr.Substitute(x, from), Number.Integer.Zero) & new GreaterOrEqualf(expr.Substitute(x, to), Number.Integer.Zero)
                    | new Lessf(expr.Substitute(x, from), Number.Integer.Zero) & new Lessf(expr.Substitute(x, to), Number.Integer.Zero);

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
                foreach (var said in given is null ? Enumerable.Empty<Entity>() : Conjuncts(given))
                    if (said is Greaterf or Lessf && said.DirectChildren[0] - said.DirectChildren[1] is var side)
                        foreach (var ratio in new[] { expr / side, expr * side })
                            if (Bare(ratio.Simplify()) is Number.Real { IsFinite: true, IsZero: false } number)
                                return number.EDecimal.Sign * (said is Greaterf ? 1 : -1);
                return 0;
            }

            static IEnumerable<Entity> Conjuncts(Entity all) => all is Andf(var left, var right) ? Conjuncts(left).Concat(Conjuncts(right)) : new[] { all };

            static Entity Bare(Entity expr) => expr is Providedf(var inner, _) ? inner : expr;

            static Entity Both(Entity one, Entity other) => one == Boolean.True ? other : other == Boolean.True ? one : one & other;
        }

        /// <summary>The roots of an even index in <paramref name="expr"/> with <paramref name="x"/> and a letter in the radicand.</summary>
        private static IEnumerable<Powf> RootsOver(Entity expr, Variable x)
            => expr.Nodes.OfType<Powf>().Where(node => node.Exponent is Number.Rational { Denominator.EInteger.IsEven: true } && node.Base.ContainsNode(x)
                && node.Base.Vars.Any(name => name != x && !name.IsConstant));
    }
}
