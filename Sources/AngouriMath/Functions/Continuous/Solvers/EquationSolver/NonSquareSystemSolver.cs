//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Budgets;
using AngouriMath.Core.Exceptions;
using AngouriMath.Functions;
using PeterO.Numbers;
using System;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    /// <summary>
    /// A system with more or fewer equations than unknowns that neither the triangularisation nor
    /// <see cref="LinearSystemSolver"/> takes, such as <c>x^2 + y^2 = 1</c> for <c>x</c> and
    /// <c>y</c>, or <c>sin(x) = 0</c> and <c>x = 0</c> for <c>x</c>. Each unknown is eliminated in
    /// turn, an unknown that nothing is left to constrain becomes a parameter, and every family
    /// found is substituted back into every equation.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/212">#212</a>
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>An answer is given only where it is shown to hold.</b> The elimination trusts each solve
    /// it makes, and a solve can answer for a case its equation does not cover. So each family is
    /// kept only where every equation, with the family substituted, simplifies to <c>0</c>. A family
    /// that says where it holds is checked there: <c>sqrt(y) = x</c> is solved for <c>y</c> as
    /// <c>x^2</c> provided <c>x</c> is where <c>sqrt</c> takes its values, and <c>sqrt(t^2) - t</c>
    /// is zero wherever that holds.
    /// </para>
    /// <para>
    /// <b>A decline declines the whole system.</b> An equation left with no unknown in it is zero,
    /// a number away from zero, or neither as far as can be told, like <c>(a + b)/2 - c</c>. A
    /// branch where one is away from zero has no solutions and is dropped. A branch where one
    /// cannot be told gives no answer for the system, rather than leaving the other branches to
    /// read as all of its solutions.
    /// </para>
    /// <para>
    /// A square system does not come here. It is the eliminator's in
    /// <see cref="EquationSolver.InSolveSystem"/>, whose answers this would change.
    /// </para>
    /// </remarks>
    internal static class NonSquareSystemSolver
    {
        /// <summary>
        /// The solutions of <paramref name="equations"/> in <paramref name="variables"/>, a list of
        /// values in their order for each family, or <see langword="null"/> where none were found.
        /// </summary>
        internal static List<List<Entity>>? Solve(List<Entity> equations, Variable[] variables, BudgetLedger ledger)
            => SolveOrNone(equations, variables, ledger) is { Count: > 0 } families ? families : null;

        /// <summary>
        /// As <see cref="Solve"/>, but empty where the system has no solutions, and
        /// <see langword="null"/> only where that could not be told. Where
        /// <paramref name="generic"/>, an equation left with none of the unknowns, in symbols that
        /// are not, is taken as away from zero, as solving <c>a x = 1</c> takes <c>a</c>: the system
        /// is the case where a divisor is zero, and a condition on the symbols alone is that case
        /// within the case.
        /// </summary>
        internal static List<List<Entity>>? SolveOrNone(List<Entity> equations, Variable[] variables, BudgetLedger ledger, bool generic = false)
        {
            // One parameter per unknown that is left free, the same in every branch. Each is
            // minted against the equations and the parameters already minted, since CreateUnique
            // compares whole names in use and would otherwise hand back the same name twice.
            var parameters = new Variable?[variables.Length];
            Entity nameSource = equations.Count > 0 ? Sumf.Sum(equations) : Integer.Zero;
            Variable ParameterFor(int index)
            {
                if (parameters[index] is { } minted)
                    return minted;
                var parameter = SolutionParameters.Mint(nameSource, "t", SolutionParameters.Free);
                nameSource += parameter;
                return parameters[index] = parameter;
            }

            if (Eliminate(equations, variables, variables.Length, ParameterFor, ledger, generic) is not { } families)
                return null;
            var own = new HashSet<Variable>(equations.SelectMany(equation => equation.Vars));
            foreach (var family in families)
            {
                // A family that says where it holds, as y = t^2 provided t is where sqrt takes its
                // values, is checked there and nowhere else.
                var condition = family.OfType<Providedf>().Select(entry => entry.Predicate).Aggregate((Entity?)null, (all, one) => all is null ? one : all & one);
                var bare = family.Select(entry => entry is Providedf(var value, _) ? value : entry).ToList();
                foreach (var equation in equations)
                {
                    var substituted = equation;
                    for (var index = 0; index < variables.Length; index++)
                        substituted = substituted.Substitute(variables[index], (condition is null ? family : bare)[index]);
                    // An n_1 a family brings from a periodic root stands for every whole number,
                    // as it was minted to.
                    var whole = substituted.Vars.Where(name => !own.Contains(name) && SolutionParameters.Current?.SetOf(name) == MathS.Sets.Z).Distinct().ToList();
                    if (!Vanishes(substituted, whole) && (condition is null || !VanishesWhere(substituted, condition, whole)))
                        return null;
                }
            }
            return families;
        }

        /// <summary>
        /// The solutions in the first <paramref name="count"/> of <paramref name="variables"/>, each
        /// a list of their values in order. Empty where there are none, and
        /// <see langword="null"/> where that could not be told.
        /// </summary>
        private static List<List<Entity>>? Eliminate(List<Entity> equations, Variable[] variables, int count,
            Func<int, Variable> parameterFor, BudgetLedger ledger, bool generic, int rotations = 0)
        {
            // Charged as InSolveSystem charges it: one unit for each candidate explored.
            if (!ledger.Spend())
                throw new NotSufficientlySupportedException(
                    "this system of equations is not solvable within the budget. Raise "
                    + "MathS.Settings.Budget to allow more, or pass a cancellation token with "
                    + "MathS.Multithreading.SetLocalCancellationToken");

            // No unknown is left, so each equation holds as it stands or does not.
            if (count == 0)
            {
                var told = true;
                foreach (var equation in equations)
                    switch (Holds(equation, generic))
                    {
                        case false:
                            return new();
                        case null:
                            told = false;
                            break;
                    }
                return told ? new() { new() } : null;
            }

            // An equation that is zero for every value of its symbols constrains nothing. A copy of
            // another, put through the root of the one it copies, is one: `2x - 2y` after `y = x` is
            // `2x - 2x`, which still mentions `x`, and solving it for `x` gives all of CC, which is no
            // root to go on with, so the system was declined. It is decided by value and dropped.
            // Only a zero is: `x - x - 1` is away from zero at every point and stays, and the
            // system that left it has no solution. https://github.com/asc-community/AngouriMath/issues/2601
            var constraining = equations.Where(equation => !Vanishes(equation, WholeIn(equation))).ToList();
            if (constraining.Count < equations.Count)
                equations = constraining;

            // No equation is left, so every unknown left is free.
            if (equations.Count == 0)
            {
                var free = new List<Entity>();
                for (var index = 0; index < count; index++)
                    free.Add(parameterFor(index));
                return new() { free };
            }

            // An equation that none of the unknowns left is in, and that is a number away from
            // zero, leaves no solution however the rest is solved.
            if (equations.Any(equation => !MentionsAny(equation, variables, count) && Holds(equation, generic) == false))
                return new();

            // A factor free of the last unknown is solved apart from what is left of its
            // equation, and the system holds where either is zero. Solved as it stands, the
            // equation would be divided by that factor: x y - x for y is y = x/x, which leaves out
            // every solution with x = 0. https://github.com/asc-community/AngouriMath/issues/2738
            if (FactorFreeOfTheLast(equations, variables, count) is var (at, factor, remainder))
            {
                var whereTheFactorIs = new List<Entity>(equations);
                whereTheFactorIs[at] = factor;
                var whereTheRestIs = new List<Entity>(equations);
                whereTheRestIs[at] = remainder;
                if (Eliminate(whereTheFactorIs, variables, count, parameterFor, ledger, generic) is not { } first
                    || Eliminate(whereTheRestIs, variables, count, parameterFor, ledger, generic) is not { } second)
                    return null;
                first.AddRange(second);
                return first;
            }

            var variable = variables[count - 1];
            // The equation with the fewest occurrences of the unknown first, which is solved by
            // inverting it and has the plainest roots: of `cos(x) = sin(x)` and `x = pi/4`, the
            // first is solved as ln(sqrt(i))/i and the second as pi/4.
            var candidates = Enumerable.Range(0, equations.Count)
                .Where(i => equations[i].ContainsNode(variable))
                .OrderBy(i => equations[i].Nodes.Count(node => node == variable))
                .ThenBy(i => equations[i].Complexity)
                .ToList();
            var refused = new List<int>();
            for (var tried = 0; tried < candidates.Count + refused.Count; tried++)
            {
                var again = tried >= candidates.Count;
                var i = again ? refused[tried - candidates.Count] : candidates[tried];
                // An empty set is passed over as InSolveSystem passes it over: substituting an
                // earlier unknown can leave an occurrence that cancels, and then the solve has
                // nothing to say about this one.
                // A family that comes as an indexed union is read with a parameter for its index.
                if (SolutionParameters.Each(AngouriMath.Functions.Algebra.EquationSolver.SolveBound(equations[i], variable).InnerSimplified, equations[i]) is not { Count: > 0 } roots)
                    continue;
                var rest = new List<Entity>(equations);
                rest.RemoveAt(i);
                var whereTheLeadingIsZero = new List<List<Entity>>();
                if (!RootsAreComplete(equations[i], variables, count, roots, rest, again, out var degenerate))
                {
                    if (!again && ReadsTheDivisors)
                        refused.Add(i);
                    continue;
                }
                if (degenerate.Any(system =>
                    {
                        if (Eliminate(system, variables, count, parameterFor, ledger, generic: true) is not { } found)
                            return true;
                        whereTheLeadingIsZero.AddRange(found);
                        return false;
                    }))
                    continue;
                if (EachRoot(roots, rest, variables, count, parameterFor, ledger, generic) is { } solutions)
                {
                    solutions.AddRange(whereTheLeadingIsZero);
                    return solutions;
                }
                // This equation's roots left a question that could not be told. Another
                // equation's may not: `sin(x) = 0` gives x = 2 pi n_1, where `x = 0` gives 0.
            }

            if (candidates.Count > 0)
            {
                // An equation the unknown is written in but cancels from has no root in it, and
                // reads as no equation in it at all once the terms that cancel are taken out:
                // 4 + 2x - y - (2 - x - 2y)/2 - 2 is 1 + 5x/2. Left as it was, it is the only
                // equation y is in, so neither another candidate nor another unknown first is
                // tried, and x + 2y - 2z = 2, 2x - y + z = -2, with a third equation that is
                // zero, was declined. https://github.com/asc-community/AngouriMath/issues/2907
                var cancelled = equations.Select(equation => equation.ContainsNode(variable)
                    && equation.Expand().InnerSimplified is var without && !without.ContainsNode(variable) ? without : equation).ToList();
                if (!cancelled.SequenceEqual(equations))
                    return Eliminate(cancelled, variables, count, parameterFor, ledger, generic, rotations);
                // Another unknown may be told first, from an equation this one is not in: with
                // x^2 = 0 beside y^3 + x y^2 = a, y is a cube root that divides by x, and x is 0.
                // The unknowns are rotated, so that the one before this is eliminated first, at
                // most once round. https://github.com/asc-community/AngouriMath/issues/2738
                if (rotations >= count - 1 || !equations.Any(equation => !equation.ContainsNode(variable) && MentionsAny(equation, variables, count - 1)))
                    return null;
                var rotated = (Variable[])variables.Clone();
                for (var index = count - 1; index > 0; index--)
                    rotated[index] = variables[index - 1];
                rotated[0] = variable;
                Variable RotatedParameterFor(int index) => parameterFor(index == 0 ? count - 1 : index < count ? index - 1 : index);
                if (Eliminate(equations, rotated, count, RotatedParameterFor, ledger, generic, rotations + 1) is not { } found)
                    return null;
                foreach (var family in found)
                {
                    var first = family[0];
                    family.RemoveAt(0);
                    family.Insert(count - 1, first);
                }
                return found;
            }
            // Nothing constrains this unknown, so it is a parameter in every solution of the rest.
            var others = Eliminate(equations, variables, count - 1, parameterFor, ledger, generic);
            others?.ForEach(family => family.Add(parameterFor(count - 1)));
            return others;
        }

        /// <summary>
        /// The solutions where the last of the unknowns is each of <paramref name="roots"/> in
        /// turn, or <see langword="null"/> where that could not be told for one of them.
        /// </summary>
        private static List<List<Entity>>? EachRoot(List<Entity> roots, List<Entity> rest, Variable[] variables, int count,
            Func<int, Variable> parameterFor, BudgetLedger ledger, bool generic)
        {
            var variable = variables[count - 1];
            var solutions = new List<List<Entity>>();
            foreach (var root in roots)
            {
                var substituted = rest.Select(equation => equation.Substitute(variable, root)).ToList();
                if (Eliminate(substituted, variables, count - 1, parameterFor, ledger, generic) is not { } families)
                    return null;
                foreach (var family in families)
                {
                    var value = SolutionParameters.Apart(root, family, substituted, variable);
                    for (var index = 0; index < count - 1; index++)
                        value = value.Substitute(variables[index], family[index]);
                    value = value.InnerSimplified;
                    // A root with no value where the rest put the others, as 2/(x + 1) at x = -1,
                    // gives no solution there. Where it divided by the leading coefficient, the
                    // case is solved apart. https://github.com/asc-community/AngouriMath/issues/2738
                    if (!value.Vars.Any() && value.Evaled is Complex { IsNaN: true } or Complex { IsFinite: false })
                        continue;
                    family.Add(value);
                    solutions.Add(family);
                }
            }
            return solutions;
        }

        /// <summary>
        /// The symbols in <paramref name="expression"/> that stand for every whole number, as the
        /// n_1 of a periodic root does: <c>sin(x)</c> after <c>x = pi n_1</c> is zero for each.
        /// </summary>
        private static List<Variable> WholeIn(Entity expression)
            => expression.Vars.Where(name => SolutionParameters.Current?.SetOf(name) == MathS.Sets.Z).Distinct().ToList();

        /// <summary>
        /// Whether <paramref name="expression"/> mentions any of the first <paramref name="count"/>
        /// of <paramref name="variables"/>.
        /// </summary>
        private static bool MentionsAny(Entity expression, Variable[] variables, int count)
        {
            for (var index = 0; index < count; index++)
                if (expression.ContainsNode(variables[index]))
                    return true;
            return false;
        }

        /// <summary>
        /// A factor of one of <paramref name="equations"/> that is free of the last unknown but not
        /// of the others, with the equation's index and what is left of it, or
        /// <see langword="null"/> where no equation has one. <c>x y - x</c> for <c>y</c> is
        /// <c>x (y - 1)</c>, and solving it for <c>y</c> as it stands divides by <c>x</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2738
        /// </summary>
        internal static (int Index, Entity Factor, Entity Remainder)? FactorFreeOfTheLast(List<Entity> equations, Variable[] variables, int count)
        {
            var variable = variables[count - 1];
            for (var i = 0; i < equations.Count; i++)
            {
                var equation = equations[i];
                if (!equation.ContainsNode(variable) || !MentionsAny(equation, variables, count - 1))
                    continue;
                // A polynomial over the rationals: the content in the last unknown, the greatest
                // common divisor of its coefficients.
                var symbols = equation.Vars.Distinct().ToArray();
                if (symbols.Length <= MultivariatePolynomial.MaxVariables)
                {
                    var indices = new Dictionary<Variable, int>(symbols.Length);
                    for (var index = 0; index < symbols.Length; index++)
                        indices[symbols[index]] = index;
                    if (MultivariatePolynomial.TryParse(equation, indices) is { } polynomial)
                    {
                        var main = indices[variable];
                        var rest = Enumerable.Range(0, symbols.Length).Where(index => index != main).ToList();
                        if (polynomial.DegreeIn(main) > 0
                            && PolynomialGcd.ContentIn(polynomial, main, rest, 0) is { IsConstant: false } content
                            && Enumerable.Range(0, count - 1).Any(index => indices.TryGetValue(variables[index], out var at) && content.DegreeIn(at) > 0)
                            && polynomial.DivideExact(content) is { } primitive
                            // Multiplied back, so that a split is only made where it is one.
                            && primitive.Multiply(content) is { } product && product.SameAs(polynomial))
                            return (i, content.ToEntity(symbols), primitive.ToEntity(symbols));
                        continue;
                    }
                }
                // Otherwise the factors of a product, as x e^y - x is not but x (e^y - 1) is.
                if (equation is not Mulf)
                    continue;
                var factors = Mulf.LinearChildren(equation);
                var free = factors.Where(factor => !factor.ContainsNode(variable) && MentionsAny(factor, variables, count - 1)
                    && factor is not Powf(_, Real { IsNegative: true })).ToList();
                if (free.Count == 0)
                    continue;
                var others = factors.Where(factor => !free.Contains(factor)).ToList();
                return (i, Mulf.Multiply(free.ToArray()), others.Count == 0 ? Integer.One : Mulf.Multiply(others.ToArray()));
            }
            return null;
        }

        /// <summary>
        /// Whether <paramref name="roots"/>, the roots of <paramref name="equation"/> in the last of
        /// the first <paramref name="count"/> unknowns, are every root wherever they have a value,
        /// with the systems <paramref name="degenerate"/> left to solve where they have none.
        /// </summary>
        /// <remarks>
        /// A root divides by the leading coefficient in the unknown, and where that is zero the
        /// equation has a lower degree and solutions of its own: <c>x z + y</c> for <c>z</c> is
        /// <c>-y/x</c>, and <c>x = y = 0</c> leaves <c>z</c> free. That case is the system
        /// <paramref name="rest"/> with the leading coefficient and the lower terms. Past the
        /// quadratic formula a root can divide by more than the leading coefficient, and is taken
        /// only where it divides by no unknown; and so is a root of an equation that is not a
        /// polynomial in the unknown: <c>e^(x y) = 1</c> for <c>y</c> is <c>2 pi i n / x</c>, and
        /// every <c>y</c> is a solution at <c>x = 0</c>. Where the equation has no solution at a zero
        /// of a divisor, nothing is left out: <c>1/x + 1/y = 5</c> has none at <c>x = 0</c> nor at
        /// <c>x = 1/5</c>. That is asked where <paramref name="readTheDivisors"/>; see <see cref="ReadingTheDivisors"/>.
        /// https://github.com/asc-community/AngouriMath/issues/2738,
        /// https://github.com/asc-community/AngouriMath/issues/3144
        /// </remarks>
        internal static bool RootsAreComplete(Entity equation, Variable[] variables, int count, IReadOnlyList<Entity> roots,
            List<Entity> rest, bool readTheDivisors, out List<List<Entity>> degenerate)
        {
            degenerate = new List<List<Entity>>();
            var variable = variables[count - 1];
            if (CoefficientsIn(equation, variable) is not { Count: > 0 } coefficients || coefficients.Keys.Last().Sign <= 0)
            {
                var others = variables.Take(count - 1).ToArray();
                if (roots.Any(root => DividesByAnUnknown(root, variables, count - 1))
                    && !(readTheDivisors && NoneWhereTheRootsDivideByZero(equation, variable, others, roots)))
                {
                    refusedForADivisor = true;
                    return false;
                }
                if (WhereTheEquationHasOtherRoots(equation, variable, others, roots) is not { } places)
                    return false;
                // With the value put in, no equation of the rest is solved for it: x^2 y + x y^2 = 3 is -3 = 0 at x = 0.
                foreach (var (other, value, holdThere) in places)
                {
                    var restThere = rest.Select(one => one.Substitute(other, value).InnerSimplified).ToList();
                    // (x - 1) / (y - 1) = 0 is -1 / (y - 1) = 0 at x = 0, which has no root.
                    if (!restThere.Any(one => one.Vars.Distinct().ToList() is [var only] && only == variable
                            && AngouriMath.Functions.Algebra.EquationSolver.SolveBound(one, variable).InnerSimplified is FiniteSet { IsSetEmpty: true }))
                        degenerate.Add(restThere.Concat(holdThere).ToList());
                }
                return true;
            }
            var degree = coefficients.Keys.Last();
            var leading = coefficients[degree];
            if (degree.CompareTo(2) > 0 && coefficients.Values.Any(coefficient => MentionsAny(coefficient, variables, count - 1))
                && roots.Any(root => DividesByAnUnknown(root, variables, count - 1)))
                return false;
            if (MentionsAny(leading, variables, count - 1))
            {
                var lower = coefficients.Where(term => term.Key.CompareTo(degree) < 0)
                    .Select(term => term.Key.IsZero ? term.Value : term.Value * MathS.Pow(variable, Integer.Create(term.Key)))
                    .ToList();
                degenerate.Add(new List<Entity>(rest) { leading, lower.Count == 0 ? Integer.Zero : Sumf.Sum(lower) });
            }
            return true;
        }

        /// <summary>
        /// What <paramref name="solve"/> answers, asked again, where it declines the system for a root that divides by an
        /// unknown, with the places where a divisor is zero solved for. The system as a whole is first solved without
        /// that, and each candidate is within the second: a root that divides by no unknown is the plainer one to go on with.
        /// https://github.com/asc-community/AngouriMath/issues/3144
        /// </summary>
        internal static List<List<Entity>>? ReadingTheDivisors(Func<List<List<Entity>>?> solve)
        {
            refusedForADivisor = false;
            if (solve() is { } rows)
                return rows;
            if (!refusedForADivisor)
                return null;
            ReadsTheDivisors = true;
            try
            {
                return solve();
            }
            finally
            {
                ReadsTheDivisors = false;
            }
        }

        /// <summary>Whether a candidate declined for a divisor is tried again; see <see cref="ReadingTheDivisors"/>.</summary>
        [field: ThreadStatic] internal static bool ReadsTheDivisors { get; private set; }

        [ThreadStatic] private static bool refusedForADivisor;

        /// <summary>
        /// The coefficients of <paramref name="equation"/> as a polynomial in
        /// <paramref name="variable"/>, by power, with none that is zero for every value, or
        /// <see langword="null"/> where it is not a polynomial in it.
        /// </summary>
        private static SortedDictionary<EInteger, Entity>? CoefficientsIn(Entity equation, Variable variable)
        {
            if (!TreeAnalyzer.TryGetPolynomial(equation, variable, out var monomials) || monomials.Keys.Any(power => power.Sign < 0))
                return null;
            var coefficients = new SortedDictionary<EInteger, Entity>();
            foreach (var monomial in monomials)
                if (!Vanishes(monomial.Value, WholeIn(monomial.Value)))
                    coefficients[monomial.Key] = monomial.Value;
            return coefficients;
        }

        /// <summary>
        /// <paramref name="equation"/> without its terms in <paramref name="variable"/> whose
        /// coefficient is zero for every value, where it is a polynomial in it, or one in it and its
        /// reciprocal, and has any.
        /// </summary>
        /// <remarks>
        /// A coefficient that cancels is not always written <c>0</c>: eliminating <c>y</c> from
        /// <c>a x + a y = 1</c> leaves <c>x + y = 2</c> as <c>x + (1 - a x)/a - 2</c>, whose term in
        /// <c>x</c> is <c>(1 - a/a) x</c>, and solving it for <c>x</c> divided by that. The root was
        /// no number for any <c>a</c>, and was answered.
        /// https://github.com/asc-community/AngouriMath/issues/2825
        /// </remarks>
        internal static Entity WithoutVanishingTerms(Entity equation, Variable variable)
        {
            if (!equation.ContainsNode(variable))
                return equation;
            // A negative power is a term like any other here: taking out one whose coefficient is
            // zero for every value leaves the same equation, whatever the power.
            if (TreeAnalyzer.TryGetPolynomial(equation, variable, out var monomials)
                && monomials.Values.All(coefficient => !coefficient.ContainsNode(variable)))
                return WithoutVanishing(monomials, variable) ?? equation;
            // Where the unknown is in a denominator that is not a power of it, as in
            // b - b (x c)/(x c) + 1, the terms are the numerator's, collected, over the
            // denominator, which keeps where the equation has no value, as dividing by each
            // denominator that turning a quotient over moved into the numerator does.
            var carried = new List<Entity>();
            var (numerator, denominator) = SingleQuotient.OverLeastCommonDenominator(equation, carried);
            if (denominator == Integer.One
                || !TreeAnalyzer.TryGetPolynomial(numerator, variable, out var numeratorMonomials)
                || numeratorMonomials.Values.Any(coefficient => coefficient.ContainsNode(variable)))
                return equation;
            var top = WithoutVanishing(numeratorMonomials, variable) ?? Collected(numeratorMonomials, variable);
            var without = top / carried.Aggregate(denominator, (product, factor) => product * factor);
            return without == equation ? equation : without;
        }

        /// <summary>
        /// The sum of <paramref name="monomials"/> in <paramref name="variable"/> without those
        /// whose coefficient is zero for every value, or <see langword="null"/> where there is none.
        /// </summary>
        private static Entity? WithoutVanishing(Dictionary<EInteger, Entity> monomials, Variable variable)
        {
            var kept = monomials.Where(monomial => ExactlyZero(monomial.Value) switch
            {
                bool zero => !zero,
                null => !Vanishes(monomial.Value, WholeIn(monomial.Value)),
            }).ToList();
            if (kept.Count == monomials.Count)
                return null;
            return kept.Count == 0 ? Integer.Zero : Collected(kept, variable);
        }

        /// <summary>The sum of <paramref name="monomials"/> in <paramref name="variable"/>.</summary>
        private static Entity Collected(IEnumerable<KeyValuePair<EInteger, Entity>> monomials, Variable variable)
            => Sumf.Sum(monomials.Select(term => term.Key.IsZero ? term.Value : term.Value * MathS.Pow(variable, Integer.Create(term.Key))));

        /// <summary>
        /// Whether <paramref name="expression"/>, a rational function of its symbols over the
        /// rationals, is zero for every value: <see langword="true"/> where it is exactly 0 at each
        /// of three points with rational coordinates, <see langword="false"/> where it is a number
        /// other than 0 at one, and <see langword="null"/> where it is not such a function or has
        /// no value at a point.
        /// </summary>
        /// <remarks>
        /// <c>Simplify</c> does not always show such a function to be zero: a coefficient left by
        /// eliminating from <c>a^2 x + a c y + c z = c</c>, <c>c y - 3x - z = 0</c> and their sum
        /// came back as <c>-3 + ((3 a c^2 - a^3)/c - a^2 + a (3 - 3c) + 3c)/(a + c) + a^2/c</c>.
        /// Evaluated exactly it is 0 where it is not 0 only on the zeros of its numerator, which
        /// the three points are chosen to miss.
        /// https://github.com/asc-community/AngouriMath/issues/2825
        /// </remarks>
        internal static bool? ExactlyZero(Entity expression)
        {
            if (!expression.Vars.Any() || !expression.Nodes.All(node => node is Rational or Variable or Sumf or Minusf or Mulf or Divf
                    || node is Powf(_, Integer)))
                return null;
            var coordinates = new[] { (1009, 997), (-733, 1021), (1213, 587), (-389, 1129), (877, 1301), (1051, 431), (-613, 941), (991, 1259), (-1187, 653) };
            for (var point = 0; point < 3; point++)
            {
                var at = expression;
                var index = point * 3;
                foreach (var symbol in expression.Vars.Distinct().ToList())
                {
                    var (numerator, denominator) = coordinates[index++ % coordinates.Length];
                    at = at.Substitute(symbol, Rational.Create(numerator, denominator));
                }
                switch (at.Evaled)
                {
                    case Rational { IsZero: true }:
                        continue;
                    case Rational:
                        return false;
                    default:
                        return null;
                }
            }
            return true;
        }

        /// <summary>
        /// Whether <paramref name="root"/> divides by an expression in the first
        /// <paramref name="count"/> of <paramref name="variables"/>, and so may have no value
        /// where the equation it solves still has solutions: <c>e^(x y) = 1</c> for <c>y</c> is
        /// <c>2 pi i n / x</c>, which has no value at <c>x = 0</c>, where every <c>y</c> is a
        /// solution. https://github.com/asc-community/AngouriMath/issues/2738
        /// </summary>
        private static bool DividesByAnUnknown(Entity root, Variable[] variables, int count)
        {
            if (root is Providedf(var value, _))
                root = value;
            return root.Nodes.Any(node => node switch
            {
                Divf(_, var divisor) => MentionsAny(divisor, variables, count),
                Powf(var @base, var exponent) => MentionsAny(@base, variables, count)
                    && !(exponent.Evaled is Real { IsNegative: false } && !exponent.Vars.Any()),
                _ => false,
            });
        }

        /// <summary>
        /// Whether <paramref name="equation"/> has no solution in <paramref name="variable"/> wherever one of its
        /// <paramref name="roots"/> divides by zero, so that the roots leave none out. Symbols that are not unknowns are
        /// taken as in <see cref="SolveOrNone"/> where a divisor is zero. <see langword="false"/> where it is not known.
        /// </summary>
        private static bool NoneWhereTheRootsDivideByZero(Entity equation, Variable variable, Variable[] others, IReadOnlyList<Entity> roots)
        {
            foreach (var divisor in roots.SelectMany(root => DivisorsIn(root, others)).Distinct())
                if (!others.Where(divisor.ContainsNode).Any(other => NoneWhereZero(divisor, other)))
                    return false;
            return true;

            // The zeros of the divisor in one unknown, none left out themselves, and the equation at each.
            bool NoneWhereZero(Entity divisor, Variable other)
            {
                if (AngouriMath.Functions.Algebra.EquationSolver.SolveBound(divisor, other).InnerSimplified is not FiniteSet zeros)
                    return false;
                var values = zeros.Select(zero => zero is Providedf(var value, _) ? value : zero).ToList();
                return NoneWhereTheRootsDivideByZero(divisor, other, others.Where(name => name != other).ToArray(), values)
                    && values.All(value => HasNoSolution(equation.Substitute(other, value).InnerSimplified));
            }

            bool HasNoSolution(Entity at)
            {
                if (at is Providedf(var value, _))
                    at = value;
                if (at.Evaled is Complex { IsNaN: true })
                    return true;
                if (at.ContainsNode(variable))
                    return AngouriMath.Functions.Algebra.EquationSolver.SolveBound(at, variable).InnerSimplified is FiniteSet { IsSetEmpty: true };
                return !MentionsAny(at, others, others.Length) && Holds(at, generic: true) == false;
            }
        }

        /// <summary>
        /// The values of another unknown at which <paramref name="equation"/> has roots in <paramref name="variable"/> that are not among
        /// <paramref name="roots"/>, each as the equations that hold there: an expression that is zero at that value and, unless every
        /// number is a root, the equation itself.
        /// </summary>
        /// <remarks>
        /// Over the reals the root of <c>e^(x y) = 1</c> is <c>0 provided not x = 0</c>, and every <c>y</c> is one at <c>x = 0</c>. A root leaves
        /// a single value out without a condition as well: that of <c>sqrt(x y) = 0</c> is 0, and that of
        /// <c>sqrt(x^2 + y^2) = x + y</c>, which at <c>x = 0</c> has every <c>y &gt;= 0</c>. Such a value is a root in <c>x</c> of the equation at two values
        /// of <c>y</c>, where a root that changes with <c>y</c> is one at a single value of it. The values of <c>y</c> are tried on each
        /// side of 0, and an equation in one other unknown alone is read. <see langword="null"/> where it is a range of values.
        /// https://github.com/asc-community/AngouriMath/issues/3144
        /// </remarks>
        private static List<(Variable Other, Entity Value, List<Entity> HoldThere)>? WhereTheEquationHasOtherRoots(Entity equation, Variable variable, Variable[] others, IReadOnlyList<Entity> roots)
        {
            var places = new List<(Variable Other, Entity Value, List<Entity> HoldThere)>();
            foreach (var equality in LeftOutOf(roots))
                foreach (var other in others.Where(equality.ContainsNode))
                    foreach (var zero in Roots(equality.Left - equality.Right, other))
                        Add(other, zero, there => HasAnotherRoot(there, variable, roots, other, zero));
            if (others.Where(equation.ContainsNode).ToList() is [var single])
                foreach (var (one, another) in new[] { (Rational.Create(7, 3), Rational.Create(31, 7)), (Rational.Create(-13, 5), Rational.Create(-29, 9)) })
                {
                    // Over a range of the other unknown the equation holds at that value, as (abs(x) - x) sin(y) = 0 does for each x >= 0.
                    if (equation.Substitute(variable, one).InnerSimplified is var at && at.ContainsNode(single)
                        && AngouriMath.Functions.Algebra.EquationSolver.SolveBound(at, single).InnerSimplified.Nodes.Any(static node => node is Interval))
                        return null;
                    foreach (var root in Roots(at, single))
                        if (!WholeIn(root).Any())
                            Add(single, root, there => IsZeroThroughout(there.Substitute(variable, another).InnerSimplified));
                }
            return places;

            void Add(Variable other, Entity value, Func<Entity, bool> holdsElsewhere)
            {
                var place = (other - value).InnerSimplified;
                if (places.Any(known => known.HoldThere[0] == place))
                    return;
                var there = equation.Substitute(other, value).InnerSimplified;
                if (IsZeroThroughout(there))
                    places.Add((other, value, new List<Entity> { place }));
                else if (holdsElsewhere(there))
                    places.Add((other, value, new List<Entity> { place, there }));
            }

            // A number away from zero at one value of each name is not zero for all of them, which is told without simplifying.
            static bool IsZeroThroughout(Entity expression)
            {
                var whole = WholeIn(expression);
                var at = expression;
                var index = 2;
                foreach (var name in expression.Vars.Distinct().ToList())
                    at = at.Substitute(name, whole.Contains(name) ? Integer.Create(index++) : Rational.Create(3 * index++ + 1, 7));
                return !(at.Evaled is Complex { IsFinite: true } value && value.Abs() > 1e-20) && Vanishes(expression, whole);
            }
        }

        /// <summary>
        /// Whether the system of <paramref name="equations"/> can have solutions where the one at <paramref name="at"/>, which has no root in the last of
        /// <paramref name="variables"/> in general, has every value of it for one at a single value of another: <c>sqrt(x^2 + y^2) = abs(x)</c> has
        /// every <c>x</c> over the reals at <c>y = 0</c>. <c>(x - 1) / (y - 1) = 0</c> has every <c>y</c> but 1 at <c>x = 1</c>, and beside <c>x^2 = 0</c> that is none.
        /// </summary>
        internal static bool MayHoldAtASingleValue(List<Entity> equations, int at, Variable[] variables, BudgetLedger ledger)
        {
            var others = variables.Take(variables.Length - 1).ToArray();
            if (WhereTheEquationHasOtherRoots(equations[at], variables[variables.Length - 1], others, System.Array.Empty<Entity>()) is not { } places)
                return true;
            var rest = equations.Where((_, index) => index != at).ToList();
            return places.Any(place => SolveOrNone(rest.Select(one => one.Substitute(place.Other, place.Value).InnerSimplified).Concat(place.HoldThere).ToList(),
                variables, ledger, generic: true) is not { Count: 0 });
        }

        /// <summary>The equalities a condition on one of <paramref name="roots"/> denies: <c>x = 0</c> of <c>0 provided not x = 0</c>.</summary>
        private static List<Equalsf> LeftOutOf(IReadOnlyList<Entity> roots)
            => roots.OfType<Providedf>().SelectMany(static root => root.Predicate.Nodes).OfType<Notf>()
                .Select(static not => not.Argument).OfType<Equalsf>().Distinct().ToList();

        /// <summary>The roots in <paramref name="name"/> of <paramref name="of"/>, without their conditions, where they are a list.</summary>
        private static IEnumerable<Entity> Roots(Entity of, Variable name)
            => of.ContainsNode(name) && AngouriMath.Functions.Algebra.EquationSolver.SolveBound(of, name).InnerSimplified is FiniteSet zeros
                ? zeros.Select(static zero => zero is Providedf(var value, _) ? value : zero) : Enumerable.Empty<Entity>();

        /// <summary>
        /// Whether <paramref name="there"/>, the equation <paramref name="roots"/> in <paramref name="variable"/> are of with <paramref name="value"/> put
        /// in for <paramref name="other"/>, has a root that is none of them: <c>(-1)^y = 1</c> has each even number, and <c>x^y = 1</c> otherwise 0 alone.
        /// </summary>
        private static bool HasAnotherRoot(Entity there, Variable variable, IReadOnlyList<Entity> roots, Variable other, Entity value)
        {
            // (x - 1) / (y - 1) = 0 has no value at y = 1, and no root.
            return there.ContainsNode(variable) && !(HasNoValueAt(Rational.Create(7, 3)) && HasNoValueAt(Rational.Create(-13, 5)))
                && AngouriMath.Functions.Algebra.EquationSolver.SolveBound(there, variable).InnerSimplified switch
            {
                FiniteSet found => found.Any(root => !roots.Any(known => known.Substitute(other, value) is var at
                    && (at is Providedf(var inner, _) ? inner : at).Evaled == (root is Providedf(var itself, _) ? itself : root).Evaled)),
                ConditionalSet => false,
                _ => true,
            };

            bool HasNoValueAt(Entity at) => there.Substitute(variable, at).Evaled is Complex { IsFinite: false };
        }

        /// <summary>
        /// Whether <paramref name="equation"/>, with an unknown solved for before in it that is a family, has roots in
        /// <paramref name="variable"/> at a single member of it that are not among <paramref name="roots"/>: <c>x</c> is <c>-r</c> for each positive
        /// <c>r</c> where <c>sgn(x) = -1</c>, and of <c>x^y = 1</c> the root is 0 then, but at <c>r = 1</c> each even number is one. Or the equation
        /// holds for every <paramref name="variable"/> at a member: <c>x^3 y = x y^3</c> does at <c>t = 0</c> where <c>x</c> is <c>y + t</c>, for
        /// <c>floor(x) = y</c>, and <c>sqrt(x^2 + y^2) = x - y</c> for each <c>y &lt;= 0</c> at <c>n = 0</c> where <c>x</c> is <c>2 n</c>.
        /// That member is a root in the parameter at two values of <paramref name="variable"/>,
        /// whole ones since a step is solved for where its value is whole.
        /// https://github.com/asc-community/AngouriMath/issues/3144
        /// </summary>
        internal static bool HasOtherRootsAtAMember(Entity equation, Variable variable, IReadOnlyList<Entity> roots)
        {
            if (SolutionParameters.Current is not { } scope)
                return false;
            foreach (var equality in LeftOutOf(roots))
                foreach (var parameter in equality.Vars.Where(equation.ContainsNode).Distinct())
                    if (scope.SetOf(parameter) is { } range && SolutionParameters.IsOfTheReals(range))
                        foreach (var member in Roots(equality.Left - equality.Right, parameter))
                            if (!(range.TryContains(member, out var contains) && !contains)
                                && HasAnotherRoot(equation.Substitute(parameter, member).InnerSimplified, variable, roots, parameter, member))
                                return true;
            foreach (var parameter in equation.Vars.Distinct())
                if (scope.SetOf(parameter) is { } range)
                    foreach (var (one, another) in new[] { (7, 31), (-7, -31) })
                        foreach (var root in Roots(equation.Substitute(variable, one).InnerSimplified, parameter))
                            // sin(7 t) = 0 has 0 as the member at n = 0.
                            if (root.Vars.Where(name => scope.SetOf(name) is { } whole && !SolutionParameters.IsOfTheReals(whole)).Distinct()
                                    .Aggregate(root, static (at, name) => at.Substitute(name, Integer.Zero)).InnerSimplified is var member
                                && !member.Vars.Any() && !(range.TryContains(member, out var contains) && !contains)
                                && equation.Substitute(variable, another).Substitute(parameter, member).InnerSimplified is var elsewhere
                                && Vanishes(elsewhere, System.Array.Empty<Variable>()))
                                return true;
            return false;
        }

        /// <summary>Whether <paramref name="expression"/>, with an absolute value, a root or a step of a name in it, is 0 at two values of its names on one side of 0.</summary>
        private static bool IsZeroOnASide(Entity expression)
        {
            if (!expression.Nodes.Any(static node => node is Absf or Signumf or Floorf or Ceilf or Powf(_, Rational and not Integer) && node.Vars.Any()))
                return false;
            var names = expression.Vars.Distinct().ToList();
            // A parameter of the answer has a range of its own.
            return names.All(SolutionParameters.IsNoParameter) && (IsZeroAt(Rational.Create(7, 3)) && IsZeroAt(Rational.Create(31, 7)) || IsZeroAt(Rational.Create(-13, 5)) && IsZeroAt(Rational.Create(-29, 9)));

            bool IsZeroAt(Entity value)
                => names.Aggregate(expression, (at, name) => at.Substitute(name, value)).InnerSimplified is var there && Vanishes(there, System.Array.Empty<Variable>());
        }

        /// <summary>What <paramref name="root"/> divides by that mentions one of <paramref name="unknowns"/>.</summary>
        private static IEnumerable<Entity> DivisorsIn(Entity root, Variable[] unknowns)
        {
            if (root is Providedf(var value, _))
                root = value;
            foreach (var node in root.Nodes)
                switch (node)
                {
                    case Divf(_, var divisor) when MentionsAny(divisor, unknowns, unknowns.Length):
                        yield return divisor;
                        break;
                    case Powf(var @base, var exponent) when MentionsAny(@base, unknowns, unknowns.Length)
                            && !(exponent.Evaled is Real { IsNegative: false } && !exponent.Vars.Any()):
                        yield return @base;
                        break;
                    case Logf(var @base, _) when MentionsAny(@base, unknowns, unknowns.Length):
                        yield return @base - 1;
                        break;
                }
        }

        /// <summary>
        /// Whether <paramref name="equation"/>, with no unknown left in it, holds:
        /// <see langword="true"/> where it simplifies to zero, <see langword="false"/> where it is a
        /// number away from zero, and <see langword="null"/> where neither can be told. Where
        /// <paramref name="generic"/>, one in symbols that are not unknowns is away from zero, as
        /// <see cref="SolveOrNone"/> says.
        /// </summary>
        private static bool? Holds(Entity equation, bool generic = false)
        {
            // abs(a) - a is 0 over half of the line, not at single values of a.
            if (generic && Holds(equation) is null && equation.Vars.Any() && WholeIn(equation).Count == 0)
                return IsZeroOnASide(equation) ? null : false;
            if (Vanishes(equation, WholeIn(equation)))
                return true;
            if (equation.Vars.Any() || equation.Evaled is not Complex value || value.IsNaN)
                return null;
            // An exact number that is not zero is not zero. A decimal is taken as away from zero
            // only well past the digits its evaluation may have lost.
            if (value is Rational)
                return false;
            return ((Real)value.Abs()).EDecimal.ToDouble() > 1e-9 ? false : null;
        }

        /// <summary>
        /// Whether <paramref name="expression"/> is zero for every value of its symbols: zero as it
        /// is evaluated, or simplified to zero. A simplification to <c>0 provided C</c> counts only
        /// where <c>C</c> holds with the symbols pinned, since <c>t - c (t/c)</c> simplifies to
        /// <c>0 provided not c = 0</c> for a <c>c</c> that is zero without being written
        /// <c>0</c>, such as <c>(a + 1)^2 - a^2 - 2a - 1</c>.
        /// </summary>
        /// <remarks>
        /// A symbol in <paramref name="whole"/> stands for every whole number, so it is pinned at
        /// one, and the expression is zero where it is zero for each: <c>sin(pi/6 + 2 pi n_1) - 1/2</c>
        /// is decided as <c>forall n_1 in ZZ : sin(pi/6 + 2 pi n_1) - 1/2 = 0</c>, which takes the
        /// whole periods out. https://github.com/asc-community/AngouriMath/issues/212
        /// </remarks>
        internal static bool Vanishes(Entity expression, IReadOnlyList<Variable> whole)
        {
            if (expression.InnerSimplified.Evaled is Complex { IsZero: true })
                return true;
            // Away from zero at a point is not zero everywhere, which settles most without
            // simplifying.
            if (Pinned(expression, whole).Evaled is Complex { IsNaN: false } atAPoint
                && ((Real)atAPoint.Abs()).EDecimal.ToDouble() > 1e-9)
                return false;
            if (whole.Count > 0)
            {
                Entity statement = expression.EqualTo(Integer.Zero);
                foreach (var name in whole)
                    statement = MathS.ForAll(name, MathS.Sets.Z, statement);
                if (statement.Simplify() == Entity.Boolean.True)
                    return true;
            }
            return expression.Simplify() switch
            {
                Providedf(var simplified, var condition) =>
                    simplified.Evaled is Complex { IsZero: true } && Pinned(condition, whole).Evaled is Entity.Boolean { Value: true },
                var simplified => simplified.Evaled is Complex { IsZero: true },
            };
        }

        /// <summary>
        /// Whether <paramref name="expression"/> is zero wherever <paramref name="condition"/> holds,
        /// decided as a statement for every value of its symbols, a whole one for a symbol in
        /// <paramref name="whole"/>: <c>sqrt(t^2) - t</c> is zero where
        /// <c>t = 0 or -pi/2 &lt; arg(t) &lt;= pi/2</c>, which is
        /// <c>forall t in CC : (t = 0 or -pi/2 &lt; arg(t) &lt;= pi/2) implies sqrt(t^2) - t = 0</c>.
        /// https://github.com/asc-community/AngouriMath/issues/212
        /// </summary>
        private static bool VanishesWhere(Entity expression, Entity condition, IReadOnlyList<Variable> whole)
        {
            Entity statement = new Impliesf(condition, expression.EqualTo(Integer.Zero));
            foreach (var name in statement.Vars.Distinct().ToList())
                statement = MathS.ForAll(name, whole.Contains(name) ? MathS.Sets.Z : MathS.Sets.C, statement);
            return statement.Simplify() == Entity.Boolean.True;
        }

        /// <summary>
        /// <paramref name="expression"/> with each of its symbols at a fixed value, a whole one for
        /// a symbol in <paramref name="whole"/>.
        /// </summary>
        private static Entity Pinned(Entity expression, IReadOnlyList<Variable> whole)
        {
            var values = new[] { 1.37, 0.61, 2.23, 1.91, 0.83, 1.13 };
            var wholeValues = new[] { 2, -1, 3 };
            var (index, wholeIndex) = (0, 0);
            foreach (var symbol in expression.Vars.ToList())
                expression = whole.Contains(symbol)
                    ? expression.Substitute(symbol, wholeValues[wholeIndex++ % wholeValues.Length])
                    : expression.Substitute(symbol, values[index++ % values.Length]);
            return expression;
        }
    }
}
