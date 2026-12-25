//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    internal static class AnalyticalInequalitySolver
    {
        /// <summary>
        /// Considers expr > 0, and answers <see langword="null"/> for an inequality it cannot
        /// read, which <see cref="Entity.Solve(Variable)"/> reports as unsupported and the
        /// library's own callers read as not solved.
        /// </summary>
        /// <remarks>
        /// With <paramref name="whereZero"/> it is the strict part of <c>expr &gt;= 0</c>, to which the caller adds the roots
        /// of <paramref name="expr"/>. Those are written over the leading coefficient and say nothing where a symbol makes
        /// it 0, so that case is answered here with its zeros: <c>a x + b &gt;= 0</c> holds at every x where a and b are 0.
        /// <paramref name="whereZero"/> is the condition for a zero to count: a quotient has none where its denominator is 0.
        /// <paramref name="withTheRoot"/> includes the root of a linear <paramref name="expr"/>, which is what is left there.
        /// https://github.com/asc-community/AngouriMath/issues/3163
        /// </remarks>
        internal static Set? Solve(Entity expr, Variable x, Entity? whereZero = null, bool withTheRoot = false)
        {
            switch (expr)
            {
                case Providedf(var e, var predicate): return Solve(e, x, whereZero)?.Filter(predicate, x);
                case Piecewise p: return EquationSolver.SolvePiecewiseOrNull(p, x, (piece, name) => Solve(piece, name, whereZero));
            }
            {
                if (MathS.Utils.TryGetPolyLinear(expr, x, out var a, out var b))
                {
                    if (NotRoundedToZero(a) is not { } slope)
                        return null;
                    if (NotRoundedToZero(b) is not { } intercept)
                        if (slope != a.InnerSimplified)
                            return null;
                        else
                            intercept = b.InnerSimplified;
                    (a, b) = (slope, intercept);
                    // Where x has cancelled, x + 1 > x is 1 > 0, true on the whole line or on
                    // none of it. The root -b/0 below it was NaN, the interval from it a number,
                    // and the answer a cast that threw.
                    if (a == Integer.Zero)
                        return Constantly(b, x);
                    // Without a constant term it is 0, and not 0 / a, whose condition on a would be one on the case a = 0 too.
                    var root = b == Integer.Zero ? Integer.Zero : PolynomialSolver.SolveLinear(a, b).First();
                    if (root is Complex and not Real)
                        return Empty;
                    // a*x + b > 0 is x > -b/a for a positive a and x < -b/a for a negative one,
                    // and for a = 0 it is not an inequality in x at all -- it is b > 0, which
                    // holds everywhere or nowhere.
                    Set below = new Interval(Real.NegativeInfinity, false, root, withTheRoot);
                    Set above = new Interval(root, withTheRoot, Real.PositiveInfinity, false);
                    if (a is Real { IsNegative: true })
                        return below;
                    if (a is Real)
                        return above;
                    return BySignOf(a, x, whenPositive: above, whenNegative: below,
                                    whenZero: Everywhere(b, x, whereZero));
                }
            }
            {
                if (MathS.Utils.TryGetPolyQuadratic(expr, x, out var a, out var b, out var c))
                {
                    if (NotRoundedToZero(a) is not { } quadratic)
                        return null;
                    // The roots are divided by a alone: beside one that is its own value, b and c are taken as written,
                    // but where c is 0 and a root is -b / a.
                    var (linear, constant) = (b.InnerSimplified, c.InnerSimplified);
                    if (quadratic != a.InnerSimplified)
                    {
                        if (NotRoundedToZero(b) is not { } linearApart || NotRoundedToZero(c) is not { } constantApart)
                            return null;
                        (linear, constant) = (linearApart, constantApart);
                    }
                    else if (constant == Integer.Zero)
                        linear = NotRoundedToZero(b) ?? linear;
                    (a, b, c) = (quadratic, linear, constant);
                    var roots = PolynomialSolver.SolveQuadratic(a, b, c, nearRootsExactly: false);
                    var discriminant = (MathS.Sqr(b) - 4 * a * c).InnerSimplified;
                    var ascending = false;
                    // A discriminant whose terms cancel past the working digits is read again, expanded, and
                    // its sign is taken where an enclosure agrees with it; where the enclosure shows a sign
                    // that no form of it is read with, the inequality is not answered. Where it evaluated to 0
                    // and no enclosure is read, the expanded form is taken as before (#2893).
                    // Simplifying can flush it to 0 itself, so it is read as written there.
                    var asWritten = discriminant == Integer.Zero ? MathS.Sqr(b) - 4 * a * c : discriminant;
                    var cancels = a.Evaled is Real { IsZero: false } && PolynomialSolver.CancelsPastTheWorkingDigits(asWritten, MathS.Sqr(b), 4 * a * c);
                    var exactly = cancels ? PolynomialSolver.NonzeroPastTheCancellation(asWritten) : null;
                    if (cancels && PolynomialSolver.SignPastTheWorkingDigits(asWritten) is { } sign)
                    {
                        if (exactly?.Evaled is not Real { EDecimal: var exactValue } || exactValue.Sign != sign)
                            return null;
                    }
                    else if (cancels && asWritten.Evaled is not Complex { IsZero: true })
                        exactly = null;
                    if (exactly is not null && a.Evaled is Real leading)
                    {
                        // The roots were written with sqrt of the discriminant as it was, which
                        // evaluates to 0 just as it does, so both evaluated to their midpoint.
                        // Written with the exact one, their difference can still cancel past
                        // what evaluation keeps, so the abs that orders them in AscendingEndpoints
                        // read 10^(-60) as 0 and swapped them -- but the sign of a orders them:
                        // -sqrt(D)/(2a) is the lower for a positive a. Where they evaluate alike,
                        // an interval between them is kept, since Interval.OneNumber tells them
                        // apart past the working digits (#2885).
                        if (exactly.Evaled is Real { IsNegative: true })
                            discriminant = exactly;
                        else
                        {
                            var (lower, upper) = leading.IsNegative
                                ? (-b + MathS.Sqrt(exactly), -b - MathS.Sqrt(exactly))
                                : (-b - MathS.Sqrt(exactly), -b + MathS.Sqrt(exactly));
                            // Simplified, the two can come out as one: of (x - pi)(x - pi - pi 10^(-150)) both
                            // were their midpoint. Then they are taken as written, and where even those are not
                            // shown apart, the inequality is not answered.
                            var (low, high) = ((lower / (2 * a)).Simplify(), (upper / (2 * a)).Simplify());
                            if (!PolynomialSolver.ShownApartPastTheWorkingDigits(low, high))
                            {
                                (low, high) = ((lower / (2 * a)).InnerSimplified, (upper / (2 * a)).InnerSimplified);
                                if (!PolynomialSolver.ShownApartPastTheWorkingDigits(low, high))
                                    return null;
                            }
                            discriminant = exactly;
                            roots = new[] { low, high };
                            ascending = true;
                        }
                    }
                    // Read off the discriminant and not off the roots. Whether a root comes back
                    // as something `is Complex` depends on how far the radical simplified:
                    // sqrt(-4) is the literal 2i and sqrt(-12) is a product that is not one, so
                    // x^2 + 1 was recognised as never reaching zero and 3*x^2 + 1 was not.
                    // Where the leading coefficient vanishes there is no parabola: what is left
                    // is b*x + c, which the linear branch above answers -- unless b vanishes
                    // too, and then there is no x in it at all and the statement is a
                    // comparison of constants, true on the whole line or on none of it.
                    var degenerate = (b * x + c).InnerSimplified;
                    if ((!degenerate.ContainsNode(x) ? Everywhere(degenerate, x, whereZero)
                        : whereZero is not null && a is not Real ? OrZero(Solve(degenerate, x, whereZero, withTheRoot: true), whereZero, x)
                        : Solve(degenerate, x)) is not { } whenDegenerate)
                        return null;
                    // A leading coefficient that is zero outright, as in x^2 + 1 > x^2, leaves
                    // nothing of the parabola, and its roots would be divided by it.
                    if (a == Integer.Zero)
                        return degenerate.ContainsNode(x) ? whenDegenerate : Constantly(degenerate, x);
                    // No real root means the parabola never crosses zero, so it is above it
                    // everywhere or below it everywhere -- and which of those is the sign of the
                    // leading coefficient. Returning the empty set regardless answered
                    // x^2 + 1 > 0 with nothing, where it holds at every real x.
                    Set NeverZero() => ByLeadingSign(a, x, SpecialSet.Create(Domain.Real), Empty,
                                                     whenDegenerate);
                    if (discriminant.Evaled is Real { IsNegative: true }
                        || roots.Any(root => root is Complex and not Real))
                        return NeverZero();
                    if (!ascending)
                        roots = InExactOrder(TreeAnalyzer.SortRealsAndNonReals(roots).ToList());
                    var (root1, root2, endpointCondition) = ascending
                        ? (roots.First(), roots.Last(), null)
                        : AscendingEndpoints(roots.First(), roots.Last());
                    // A parabola is above zero between its roots when it opens downwards and
                    // outside them when it opens upwards, and which of those it does is the
                    // sign of the leading coefficient. That test read `a is Real { IsNegative:
                    // true }`, which a symbol fails -- so every symbolic leading coefficient
                    // was answered as though it were positive, and a*x^2 - 1 < 0 came back with
                    // the complement of its solution set.
                    Set between = new Interval(root1, false, root2, false);
                    Set outside = new Interval(Real.NegativeInfinity, false, root1, false)
                        .Unite(new Interval(root2, false, Real.PositiveInfinity, false));
                    // What the endpoints needed is said of them, and not of the case in which there are none.
                    var crossingZero = ByLeadingSign(a, x, Assuming(endpointCondition, outside, x), Assuming(endpointCondition, between, x), whenDegenerate);
                    // The discriminant's sign is a second undecidable question, and an
                    // independent one: (x + 1)(x + 2) < a negates to a leading coefficient of
                    // -1, concrete and negative, while its discriminant 1 + 4a is symbolic. So
                    // this split is made on its own evidence rather than only where the leading
                    // coefficient is a symbol.
                    if (discriminant.Evaled is Real)
                        return crossingZero;
                    return crossingZero.Filter(discriminant >= 0, x)
                        .Unite(NeverZero().Filter(discriminant < 0, x));
                }
            }
            // Degree three and up, where the coefficients are rational: the sign of a
            // polynomial between consecutive real roots is constant, so the answer is the
            // union of the intervals where it is positive. See PolynomialSignTable for what
            // makes the root list complete, which is the whole difficulty.
            if (PolynomialSignTable.TrySolve(expr, x, out var bySign))
                return bySign;
            // A quotient of polynomials: N/D > 0 exactly where N D > 0, since D^2 is positive
            // wherever the quotient is defined and N D is zero where D is, so the strict
            // inequality leaves the poles out by itself. x/(1 + x) > 1 is -1/(1 + x) > 0, which
            // is -(1 + x) > 0, x < -1 -- the pre-image Sullivan and Mackey's §7.3.5 Try 1 gives
            // as (-1, oo), wrongly. The product is polynomial, so this recursion ends there.
            // https://github.com/asc-community/AngouriMath/issues/1409
            var (numerator, denominator) = SingleQuotient.Of(expr);
            if (denominator.ContainsNode(x) && denominator != Integer.One)
                return Solve(numerator * denominator, x,
                    whereZero is null || denominator.Vars.All(name => name == x) ? whereZero
                    : Both(whereZero == Entity.Boolean.True ? null : whereZero, !denominator.Equalizes(Integer.Zero)));
            // Only polynomial inequalities are read, and of those only the ones whose real
            // roots can be established completely; see Unsupported for what is said of the rest.
            return null;
        }

        /// <summary>
        /// <paramref name="coefficient"/>, simplified, where its value is its own: one that only rounding makes 0, or
        /// that divides by such a one, is written with the tails of its error functions, and is <see langword="null"/>
        /// where that does not give it a value.
        /// </summary>
        /// <remarks>
        /// <c>1 - erf(20)</c> is <c>5.4 10^(-176)</c> and evaluates to 0, so that the end <c>2 / (1 - erf(20))</c> of
        /// <c>x (1 - erf(20)) &gt; 2</c> evaluates to <c>NaN</c> and the interval from it was empty; <c>2 / erfc(20)</c>, the
        /// same number, evaluates to <c>3.7 10^175</c>. One that cancels as it is written, <c>sqrt(6) - sqrt(2) sqrt(3)</c>, is 0.
        /// https://github.com/asc-community/AngouriMath/issues/3097
        /// For v3, which removes the rounding, to take out:
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </remarks>
        private static Entity? NotRoundedToZero(Entity coefficient)
        {
            var simplified = coefficient.InnerSimplified;
            if (simplified.Vars.Any()
                || !(simplified.Evaled is Complex { IsZero: true } ? simplified is not Number && Entity.RestsOnARounding(simplified)
                     : simplified.Evaled.IsNaN && DividesByARoundedZero(coefficient)))
                return simplified;
            if (IdenticalZero.CancelsOverItsAtoms(coefficient))
                return Integer.Zero;
            // A term that is still rounded leaves the value of the others, whose sign can be the other one: x / (1 + x (1 - erf(20))) > 2
            // was { }, its leading coefficient 2 - 2 erf(20)^2 - 3 erfc(20), which is erfc(20) - 2 erfc(20)^2, evaluating to -3 erfc(20).
            // https://github.com/asc-community/AngouriMath/issues/3102
            var written = Entity.WithErrorFunctionTailsWritten(coefficient);
            if (EvaluatesApartFromZero(written))
                return written;
            return PolynomialSolver.WithErrorFunctionsAsTails(coefficient) is { } tails && EvaluatesApartFromZero(tails) ? tails : null;

            static bool EvaluatesApartFromZero(Entity constant)
                => constant.Evaled is Real { IsFinite: true, IsZero: false } && PolynomialSolver.EvaluatesToItsValue(constant);
        }

        /// <summary>Whether <paramref name="expr"/> has a divisor with no name in it that only rounding makes 0.</summary>
        internal static bool DividesByARoundedZero(Entity expr) => expr.Nodes.Any(IsAQuotientByARoundedZero);

        private static bool IsAQuotientByARoundedZero(Entity node)
            => node is Divf(_, var divisor) && divisor is not Number && divisor.Vars.Count == 0
               && divisor.Evaled is Complex { IsZero: true } && Entity.RestsOnARounding(divisor);

        /// <summary>
        /// <paramref name="expr"/> with each such divisor written as <see cref="NotRoundedToZero"/> does, before
        /// <c>x / (1 - erf(20))</c> is read as <c>x / 0</c>; <see langword="null"/> where there is one it cannot write.
        /// https://github.com/asc-community/AngouriMath/issues/3097
        /// </summary>
        internal static Entity? WithDivisorsNotRoundedToZero(Entity expr)
        {
            var written = expr.Replace(static node => IsAQuotientByARoundedZero(node) && node is Divf(var dividend, var divisor)
                && NotRoundedToZero(divisor) is { } apart ? dividend / apart : node);
            return DividesByARoundedZero(written) ? null : written;
        }

        /// <summary>
        /// Whether <paramref name="difference"/> has a coefficient in it that only rounding makes 0, so that the statement
        /// about it is left as it is where it was not answered.
        /// https://github.com/asc-community/AngouriMath/issues/3097
        /// </summary>
        internal static bool HasACoefficientRoundedToZero(Entity difference, Variable x)
            => Entity.HasAProductOfARoundedZero(difference) || DividesByARoundedZero(difference)
               || TreeAnalyzer.TryGetPolynomial(difference, x, out var monomials) && monomials.Any(monomial => NotRoundedToZero(monomial.Value) is null);

        /// <summary>
        /// <paramref name="difference"/>, a polynomial in <paramref name="x"/>, with each coefficient that only rounding makes 0
        /// written as <see cref="NotRoundedToZero"/> does; <see langword="null"/> where there is none, or one it cannot write.
        /// </summary>
        internal static Entity? WithCoefficientsNotRoundedToZero(Entity difference, Variable x)
        {
            if (!TreeAnalyzer.TryGetPolynomial(difference, x, out var monomials) || monomials.Count == 0
                || monomials.OrderByDescending(monomial => monomial.Key).First().Value is var leading && NotRoundedToZero(leading) == leading.InnerSimplified)
                return null;
            Entity polynomial = Integer.Zero;
            var changed = false;
            foreach (var monomial in monomials)
            {
                if (monomial.Value.ContainsNode(x) || NotRoundedToZero(monomial.Value) is not { } coefficient)
                    return null;
                changed |= coefficient != monomial.Value.InnerSimplified;
                polynomial += coefficient * MathS.Pow(x, Integer.Create(monomial.Key));
            }
            return changed ? polynomial.InnerSimplified : null;
        }

        /// <summary>What <see cref="Entity.Solve(Variable)"/> says of an inequality this solver declines.</summary>
        internal const string Unsupported =
            "Only polynomial inequalities are supported, and of those only the ones "
            + "whose real roots can be established completely: linear and quadratic "
            + "with any coefficients, and higher degrees where the coefficients are "
            + "rational and no irreducible factor is of degree five or more";

        /// <summary>
        /// The three answers a coefficient of unknown sign may have, joined into one set that
        /// is whichever of them the sign turns out to select.
        /// </summary>
        /// <remarks>
        /// The conditions are mutually exclusive and cover every case, so the union of the
        /// three conditional sets is the case split -- each is empty except the one whose
        /// condition holds. This is what a piecewise would say, said in a way that is still a
        /// <see cref="Set"/>: <see cref="Piecewise"/> is an <see cref="Entity"/>, so
        /// <see cref="Solve"/> cannot hand one back.
        /// <para/>
        /// Unlike the ordering of the endpoints, which has a closed form
        /// (<see cref="AscendingEndpoints"/>), this genuinely needs the split: lying between
        /// the roots and lying outside them differ topologically and not arithmetically, so no
        /// single interval covers both.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/762">#762</a>
        /// </remarks>
        private static Set BySignOf(Entity coefficient, Variable x,
                                    Set whenPositive, Set whenNegative, Set whenZero)
            => whenPositive.Filter(coefficient > 0, x)
                .Unite(whenNegative.Filter(coefficient < 0, x))
                .Unite(whenZero.Filter(coefficient.Equalizes(0), x));

        /// <summary>
        /// Whichever of the two the leading coefficient selects, read off directly where its
        /// sign is known and left as a case split where it is not, so that a concrete
        /// coefficient produces exactly the interval it always did.
        /// </summary>
        private static Set ByLeadingSign(Entity a, Variable x,
                                         Set whenPositive, Set whenNegative, Set whenZero)
            => a is Real { IsNegative: true } ? whenNegative
             : a is Real ? whenPositive
             : BySignOf(a, x, whenPositive, whenNegative, whenZero);

        /// <summary>
        /// The solutions of a statement that does not mention <paramref name="x"/> at all:
        /// every real number where it holds, and none where it does not.
        /// </summary>
        private static Set Everywhere(Entity constant, Variable x, Entity? whereZero = null)
            => whereZero is null ? SpecialSet.Create(Domain.Real).Filter(constant > 0, x)
             : OrZero(SpecialSet.Create(Domain.Real).Filter(constant >= 0, x), whereZero, x)!;

        /// <summary><paramref name="answer"/>, to a statement that is not strict, where <paramref name="whereZero"/> holds.</summary>
        private static Set? OrZero(Set? answer, Entity whereZero, Variable x)
            => whereZero == Entity.Boolean.True ? answer : answer?.Filter(whereZero, x);

        /// <summary>
        /// <c>c &gt; 0</c> for a <c>c</c> without <c>x</c>: every real where it evaluates to
        /// <c>True</c>, none where to <c>False</c>, and the reals filtered by it otherwise.
        /// </summary>
        private static Set Constantly(Entity constant, Variable x)
            => (constant > Integer.Zero).Evaled switch
            {
                Entity.Boolean(true) => SpecialSet.Create(Domain.Real),
                Entity.Boolean(false) => Empty,
                _ => Everywhere(constant, x),
            };

        /// <summary>
        /// The answer under a condition it needed, or the answer itself where there was none.
        /// </summary>
        private static Set Assuming(Entity? condition, Set answer, Variable x)
            => condition is null ? answer : answer.Filter(condition, x);

        /// <summary>
        /// <paramref name="roots"/>, two rationals among them swapped where the sort put them the wrong way
        /// round. The sort compares their values to the working digits, which are alike for <c>2</c> and
        /// <c>2 + 10^(-100)</c>, and kept them in the order the formula wrote them, which descends where the
        /// leading coefficient is negative: <c>-(x - 2)(x - 2 - 10^(-100)) &gt; 0</c> was the empty interval from
        /// <c>2 + 10^(-100)</c> to <c>2</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// </summary>
        private static IEnumerable<Entity> InExactOrder(List<Entity> roots)
            => roots is [Rational first, Rational second] && first.ERational.CompareTo(second.ERational) > 0
                ? new Entity[] { second, first }
                : roots;

        /// <summary>
        /// The two roots as (smaller, larger).
        /// </summary>
        /// <remarks>
        /// <see cref="TreeAnalyzer.SortRealsAndNonReals"/> orders the roots it can compare
        /// and leaves the rest in the order the quadratic formula produced them, which is
        /// <c>(-b - sqrt(D))/(2a)</c> before <c>(-b + sqrt(D))/(2a)</c> -- ascending only
        /// while <c>a</c> is positive. Solving <c>expr &lt;= 0</c> negates the expression and
        /// so arrives here with a negative leading coefficient, which is how
        /// <c>(x - a)(x + a) &lt;= 0</c> came to be answered with an interval running from
        /// <c>|a|</c> to <c>-|a|</c>: empty, with the whole solution set lost.
        /// <para/>
        /// Written with <c>abs</c> rather than as a case split on the sign of the symbol,
        /// because the ordering has a closed form -- <c>min(p, q)</c> is
        /// <c>(p + q - |p - q|)/2</c> and <c>max(p, q)</c> is <c>(p + q + |p - q|)/2</c>. So
        /// the answer is the single interval <c>[-|a|; |a|]</c>, which is right for either
        /// sign of <c>a</c> and for <c>a = 0</c>, rather than three branches each holding on
        /// part of the line. It also keeps the result a <see cref="Set"/>: a piecewise is an
        /// <see cref="Entity"/> and not one, so returning it here is not open in any case.
        /// <para/>
        /// Where both roots are real numbers the sort above has already ordered them, and
        /// they are handed back untouched so that nothing a concrete coefficient produces
        /// changes shape.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/757">#757</a>
        /// </remarks>
        private static (Entity Lower, Entity Upper, Entity? Condition) AscendingEndpoints(Entity first, Entity second)
        {
            if (first is Real && second is Real)
                return (first, second, null);
            var spread = MathS.Abs(first - second);
            var (lower, lowerCondition) = WithoutCondition(((first + second - spread) / 2).Simplify());
            var (upper, upperCondition) = WithoutCondition(((first + second + spread) / 2).Simplify());
            return (lower, upper, Both(lowerCondition, upperCondition));
        }

        /// <summary>
        /// An endpoint split into its value and whatever the simplification had to assume to
        /// reach it, since a <see cref="Providedf"/> where an endpoint belongs makes the
        /// interval an <see cref="Entity"/> rather than a <see cref="Set"/>.
        /// </summary>
        /// <remarks>
        /// Ordering the roots of <c>a*x^2 - 1</c> cancels an <c>a</c> against itself, which
        /// holds only away from zero, so the condition is real and is carried into the answer
        /// rather than dropped from it -- by the same <see cref="Set.Filter"/> that carries the
        /// sign of the leading coefficient.
        /// </remarks>
        private static (Entity Value, Entity? Condition) WithoutCondition(Entity expr)
        {
            Entity? condition = null;
            while (expr is Providedf(var inner, var predicate))
            {
                condition = Both(condition, predicate);
                expr = inner;
            }
            return (expr, condition);
        }

        private static Entity? Both(Entity? left, Entity? right)
            => left is null ? right
             : right is null || left == right ? left
             : left & right;
    }
}
