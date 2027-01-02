//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Budgets;
using AngouriMath.Core.Exceptions;
using AngouriMath.Extensions;
using AngouriMath.Functions.Algebra.AnalyticalSolving;
using System;
using System.Linq;

namespace AngouriMath.Functions.Algebra
{
    using static AngouriMath.Entity.Set;
    using static Entity;
    internal static class EquationSolver
    {
        /// <summary>
        /// Solves one equation as the library's callers see it: a family of roots is an indexed
        /// union over the whole numbers, outside a system. See <see cref="SolutionParameters.Bound"/>.
        /// </summary>
        internal static Set SolveBound(Entity equation, Variable x)
            => SolutionParameters.Bound((equation, x), static question => Solve(question.equation, question.x));

        /// <summary>
        /// <see cref="SolveBound"/> as a caller asked it, in the codomain: over the reals, without
        /// the roots that are not real. See <see cref="StatementSolver.InTheCodomain"/>.
        /// </summary>
        internal static Set SolveInTheCodomain(Entity equation, Variable x)
            => NumericalSolving.SearchedRoots.UnlessNothingIsLeft(equation, x, static (equation, x) => StatementSolver.InTheCodomain(
                SolutionParameters.Bound((equation, x), static question
                    => SolutionParameters.WithItsNamesReal(question.equation, question.x, () =>
                        StatementSolver.WhereARangeHasARealValue(StatementSolver.WhereTheEquationHasARealValue(StatementSolver.WhereTheFamiliesAreReal(
                            SolutionParameters.WithoutRootsRealNowhere(Solve(question.equation, question.x), question.equation, question.x),
                            question.equation, question.x), question.equation, question.x), question.equation, question.x))),
                equation is Equalsf(var left, var right) ? left - right : equation, x))!;

        /// <summary>
        /// Solves one equation, with a parameter a family of roots brings left free: the
        /// <c>n_1</c> of <c>sin(x) = 0</c>, <c>2 pi n_1</c>, which a caller inside the library
        /// substitutes for and a system's row carries.
        /// </summary>
        internal static Set Solve(Entity equation, Variable x)
            => NumericalSolving.SearchedRoots.UnlessNothingIsLeft(equation, x, SolveAsWritten)!;

        /// <summary><see cref="Solve"/>, with the empty set where nothing is left of what a search found.</summary>
        private static Set SolveAsWritten(Entity equation, Variable x)
        {
            // An equality `a = b` is `a - b = 0`, as a statement's own solve reads it: passed on as it
            // stood, `MathS.SolveEquation("x + 1 = 3", x)` was `{ x : x + 1 = 3 and 3 = 0 }`, which is
            // empty, where "x + 1 = 3".Solve("x") is `{ 2 }`.
            // https://github.com/asc-community/AngouriMath/issues/1673
            if (equation is Equalsf(var left, var right))
                equation = left - right;
            using var __ = MathS.Settings.FloatToRationalIterCount.Set(0);
            using var ___ = MathS.Settings.MaxExpansionTermCount.Set(50);
            var solutions = AnalyticalEquationSolver.Solve(equation, x);

            static Entity simplifier(Entity entity) => entity.InnerSimplified;
            static Entity evaluator(Entity entity) => entity.Evaled;
            var factorizer = equation.Vars.Count == 1 ? (Func<Entity, Entity>)evaluator : simplifier;


            if (solutions is FiniteSet finiteSet)
            {
                var finite = finiteSet.Select(simplifier)
                    .Where(elem => elem.IsFinite && factorizer(equation.Substitute(x, elem)).IsFinite).ToSet();
                // An equation written out as expr = 0 has had its answers checked against it
                // since the extraneous root of ln(x) + ln(x+1) = 0 was fixed, but the same
                // equation written as the bare expr came through here instead and was only
                // checked for being finite. The two disagreed:
                // (2^x + 2^(2x) - 6 = 0).Solve(x) gave { 1 } while
                // "2^x + 2^(2x) - 6".SolveEquation(x) gave { 1, ln((-3) ^ (1 / ln(2))) },
                // and the second of those is not a root of anything.
                return StatementSolver.UnsolvedWhereIndependenceIsDenied(
                    StatementSolver.WithTheRootsThatWereMissed(StatementSolver.WithoutSpuriousRoots(finite, equation, x), equation, x), equation.Equalizes(0), x);
            }
            else
                return solutions;
        }

        /// <summary>
        /// What a whole system solve is allowed to spend before it declines.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Both ceilings, because neither is a bound on its own.</b> A step here is one
        /// candidate solution the elimination explores, and that is what compounds: each
        /// elimination turns the next level's coefficients into nested radicals. Measured, the
        /// systems that answer explore very few — a symbolic 2×2 takes 2, cyclic-4 takes 8,
        /// and the largest that answers at all, five uncoupled quartics with 1024 solutions,
        /// takes 341. Cyclic-5 passes 100 000 without finishing. So 10 000 admits everything
        /// known to work with a factor of thirty to spare and still refuses the ones that run
        /// away.
        /// </para>
        /// <para>
        /// The clock is a backstop, not the bound, because a step can be arbitrarily expensive:
        /// cyclic-4 spends five seconds in eight of them. It is set well above what any
        /// answering case needs — the slowest takes about five seconds unloaded — since a
        /// tight clock makes the same system answer or decline depending on what else the
        /// machine is doing, and a flaky answer is worse than a slow one. That was measured
        /// too: at five seconds the uncoupled case passed alone and failed inside the suite.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/896">#896</a>
        /// </para>
        /// </remarks>
        [ConstantField]
        internal static readonly WorkBudget SystemSolveBudget =
            new() { Steps = 10_000, Time = TimeSpan.FromSeconds(60) };

        /// <summary>
        /// Solves a system of equations for <paramref name="vars"/>, one row per solution, or
        /// <see langword="null"/> where it cannot.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Tried in order: a Gröbner basis, where the system is polynomial over Q; row reduction,
        /// where a linear system has fewer equations than unknowns; once for each factor, where
        /// an equation is a product in more than one unknown; <see cref="NonSquareSystemSolver"/>,
        /// where the count is not square or an unknown is in no equation; and elimination.
        /// </para>
        /// <para>
        /// Elimination solves one equation after another with substitution, e.g. <br/>
        /// let { x - y + a = 0, y + 2a = 0 } be a system of equations for variables { x, y } <br/>
        /// Then we first find y from the first equation, <br/>
        /// y = x + a <br/>
        /// then we substitute it to all others <br/>
        /// x + a + 2a = 0 <br/>
        /// then we find x <br/>
        /// x = -3a <br/>
        /// Then we substitute back <br/>
        /// y = -3a + a = -2a <br/>
        /// and each row it answers is put back into the equations as they were written.
        /// </para>
        /// </remarks>
        internal static Matrix? SolveSystem(IEnumerable<Entity> inputEquations, ReadOnlySpan<Variable> vars)
        {
            // A system solved as a step of another, one of its branches, is filtered with the rest of
            // the answer: a branch declined there would be read as a branch with no solution.
            if (MathS.Settings.Codomain.Value != Core.Domain.Real || inRealRows)
                return AllRows(inputEquations, vars, out _);
            var written = inputEquations.ToList();
            // Open here, so that the parameters of the rows still say what they range over below.
            var parameters = SolutionParameters.Open(out var opened);
            inRealRows = true;
            try
            {
                var variables = vars.ToArray();
                // A real solution has its unknowns and the system's symbols real, so each is known real
                // while it is solved: e^(x + y) = e^3 is then x + y = 3 for x, not 3 + 2 pi i n_1 - y, real
                // at n_1 = 0 only, and abs(x) = a is x = a or x = -a, not a e^(i r_1), real at two r_1.
                // https://github.com/asc-community/AngouriMath/issues/2908
                var solved = TreeAnalyzer.Assuming(Real(written, variables), () => AllRows(written, variables, out _)) is { } all
                    ? RealRows(all, written, variables) : null;
                // A modulus or a power whose argument is real as the system wrote it need not be real once an
                // unknown in it is eliminated through a root: x^2 + y^2 = 37/9, abs(x - y) = 7/3 put
                // y = sqrt(37/9 - x^2) into the modulus, and its rows went through 7/3 e^(i r_1), real at
                // two r_1 only. Named as a new unknown, the argument is read where it is real. Where the system
                // so written is not solved, or still turns, its rows are not given back.
                // https://github.com/asc-community/AngouriMath/issues/2908
                if (solved is { } && ThroughATurnOffTheRealLine(solved, written, variables)
                    && TreeAnalyzer.Assuming(Real(written, variables), () => WithItsArgumentsNamed(written, variables)) is var (named, names))
                {
                    var unknowns = variables.Concat(names).ToArray();
                    return TreeAnalyzer.Assuming(Real(named, unknowns), () => AllRows(named, unknowns, out _)) is { } again
                        && RealRows(Projected(again, variables.Length), written, variables) is { } rows
                        && !ThroughATurnOffTheRealLine(rows, written, variables)
                        ? rows : null;
                }
                return solved;
            }
            finally
            {
                inRealRows = false;
                if (opened)
                    parameters.Close();
            }
        }

        /// <summary>That each unknown in <paramref name="variables"/>, and each name in <paramref name="equations"/>, is real.</summary>
        private static Entity Real(List<Entity> equations, Variable[] variables)
            => equations.SelectMany(equation => equation.Vars).Concat(variables).Distinct()
                .Select(name => name.In(Core.Domain.Real)).Aggregate((all, one) => all & one);

        /// <summary>The most arguments <see cref="WithItsArgumentsNamed"/> names, each an unknown more.</summary>
        private const int MostNamedArguments = 4;

        /// <summary>
        /// <paramref name="written"/> with the argument <c>u</c> of each modulus <c>abs(u)</c> and the exponent
        /// <c>u</c> of each power <c>b ^ u</c> of a positive real number <c>b</c> written as a new unknown
        /// <c>w</c>, and <c>w - u</c> added to the equations, where <c>u</c> has an unknown in it and is real
        /// wherever it is defined at real values of its names; or <see langword="null"/> where there is no
        /// such argument, or more than <see cref="MostNamedArguments"/>.
        /// </summary>
        /// <remarks>
        /// A real solution has <c>w</c> real, being <c>u</c> there, so the two systems have the same real
        /// solutions. Solved for <c>w</c>, <c>abs(w) = c</c> is <c>w = c</c> or <c>w = -c</c>, and
        /// <c>e ^ w = e ^ c</c> is <c>w = c</c>: the argument is read as written, and not after an unknown
        /// in it is put in terms of the others, which can leave it real only where they are.
        /// https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        private static (List<Entity> Equations, List<Variable> Names)? WithItsArgumentsNamed(List<Entity> written, Variable[] variables)
        {
            var equations = new List<Entity>(written);
            var names = new List<Variable>();
            // The definitions are appended, and their arguments are named in turn.
            for (var index = 0; index < equations.Count; index++)
                while (equations[index].Nodes.FirstOrDefault(node => ArgumentToName(node) is { } argument
                           && !names.Contains(argument) && variables.Concat(names).Any(argument.ContainsNode)
                           && IsReal(argument)) is { } found)
                {
                    if (names.Count == MostNamedArguments)
                        return null;
                    var argument = ArgumentToName(found)!;
                    var name = Variable.CreateUnique(Sumf.Sum(equations), "w");
                    names.Add(name);
                    Entity Named(Entity node) => node == found ? found switch
                    {
                        Absf => new Absf(name),
                        Powf(var @base, _) => new Powf(@base, name),
                        _ => node
                    } : node;
                    var before = equations[index];
                    for (var other = 0; other < equations.Count; other++)
                        equations[other] = equations[other].Replace(Named);
                    if (equations[index] == before)
                        return null;
                    equations.Add(name - argument);
                }
            return names.Count == 0 ? null : (equations, names);

            // A name already given an argument is real as well.
            bool IsReal(Entity argument)
                => names.Count == 0 ? TreeAnalyzer.IsRealValued(argument, variables[0])
                    : TreeAnalyzer.Assuming(names.Select(name => name.In(Core.Domain.Real)).Aggregate((all, one) => all & one),
                        () => TreeAnalyzer.IsRealValued(argument, variables[0]));

            static Entity? ArgumentToName(Entity node) => node switch
            {
                Absf(var argument) => argument,
                Powf(var @base, var exponent) when !@base.Vars.Any() && @base.Evaled is Complex { ImaginaryPart.IsZero: true } number
                    && number.RealPart.IsPositive && number.RealPart != Integer.One => exponent,
                _ => null
            };
        }

        /// <summary>
        /// Whether an entry of <paramref name="solved"/> has a parameter of its own times a number off the real
        /// line: <c>7/3 e^(i r_1)</c>, or <c>5/3 + 2 pi i n_1</c>. Not the <c>2 pi n_1</c> of a cosine beside a
        /// logarithm over <c>i</c>, which can be real.
        /// </summary>
        private static bool ThroughATurnOffTheRealLine(Matrix solved, List<Entity> written, Variable[] variables)
        {
            var own = new HashSet<Variable>(written.SelectMany(equation => equation.Vars).Concat(variables));
            for (var row = 0; row < solved.RowCount; row++)
                for (var column = 0; column < solved.ColumnCount; column++)
                    if (solved[row, column].Nodes.Any(node => node is Mulf && Mulf.LinearChildren(node).ToList() is var factors
                            && factors.Any(factor => factor is Complex { ImaginaryPart.IsZero: false })
                            && factors.Any(factor => factor is Variable name && !own.Contains(name))))
                        return true;
            return false;
        }

        /// <summary>
        /// The first <paramref name="columns"/> columns of <paramref name="solved"/>, with the condition of an
        /// entry left out put on the first entry of its row.
        /// </summary>
        private static Matrix Projected(Matrix solved, int columns)
        {
            var rows = new List<List<Entity>>(solved.RowCount);
            for (var index = 0; index < solved.RowCount; index++)
            {
                var row = Enumerable.Range(0, columns).Select(column => solved[index, column]).ToList();
                for (var column = columns; column < solved.ColumnCount; column++)
                    if (solved[index, column] is Providedf { Predicate: var condition }
                        && !row.Any(entry => entry is Providedf { Predicate: var kept } && kept.ContainsNode(condition)))
                        row[0] = row[0] is Providedf(var expression, var already)
                            ? expression.Provided(already & condition) : row[0].Provided(condition);
                rows.Add(row);
            }
            return new MatrixBuilder(rows, columns).ToMatrix()!;
        }

        /// <summary>Whether a system over the reals is being solved on this thread, and its rows are to be filtered on the way out.</summary>
        [ThreadStatic] private static bool inRealRows;

        /// <summary>Whether a system over the reals is being solved on this thread, its rows read on the way out.</summary>
        internal static bool IsSolvingASystem => inRealRows;

        /// <summary>
        /// Over the reals, <paramref name="solved"/> without its rows that are not real, which is
        /// <see langword="null"/>, the answer of a system with no solution, where none is left; or
        /// <see langword="null"/> where a row is real for some values of its parameters only.
        /// </summary>
        /// <remarks>
        /// A row is dropped only where an entry is shown not real, as a root of one equation is in
        /// <see cref="StatementSolver.InTheCodomain"/>, and a row that cannot be told is kept.
        /// <c>x^2 + y^2 = 1</c>, <c>x + y = 2</c> has two rows through <c>sqrt(-2)</c> and no real
        /// solution, and <c>x^3 = 1</c>, <c>y = x</c> has one real row of three.
        /// A row cut to its one real member is put back into the system, and declines it where it
        /// is not shown to hold there.
        /// https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        private static Matrix? RealRows(Matrix solved, List<Entity> written, Variable[] variables)
        {
            var rows = new List<List<Entity>>(solved.RowCount);
            var unchanged = true;
            // The system's own symbols, which a function read over the reals takes to be real.
            var symbols = written.SelectMany(equation => equation.Vars).Distinct().Except(variables).ToList();
            for (var index = 0; index < solved.RowCount; index++)
            {
                var row = Enumerable.Range(0, solved.ColumnCount).Select(column => solved[index, column]).ToList();
                if (!SolutionParameters.TryRealMembers(row, symbols, out var real))
                    return null;
                if (real is null)
                {
                    unchanged = false;
                    continue;
                }
                var member = real.ToList();
                if (!member.SequenceEqual(row))
                {
                    unchanged = false;
                    if (member.Any(entry => entry is Providedf) || RowsThatHold(written, variables, new() { member }) is not { Count: 1 })
                        return null;
                }
                if (!rows.Any(other => other.SequenceEqual(member)))
                    rows.Add(member);
            }
            // A row with an entry real at some values of a symbol only is the row at those values: x^2 + y^2 = 0, x = a
            // is (0, 0) provided a = 0, and was [a, i a] and [a, -i a].
            for (var index = rows.Count - 1; index >= 0; index--)
                if (SolutionParameters.RowsWhereTheyCanBeReal(rows[index], symbols) is { } there)
                {
                    unchanged = false;
                    rows.RemoveAt(index);
                    rows.InsertRange(index, there.Where(one => !rows.Any(other => other.SequenceEqual(one))).ToList());
                }
            for (var index = rows.Count - 1; index >= 0; index--)
                switch (WhereReal(rows[index], symbols))
                {
                    case null:
                        break;
                    case { } conditioned when conditioned.Count == 0:
                        rows.RemoveAt(index);
                        unchanged = false;
                        break;
                    case { } conditioned:
                        rows[index] = conditioned;
                        unchanged = false;
                        break;
                }
            if (rows.RemoveAll(row => IsWhereAnEquationIsNotReal(row, written, variables)) > 0)
                unchanged = false;
            if (rows.Count == 0)
                return null;
            return unchanged ? solved : new MatrixBuilder(rows, solved.ColumnCount).ToMatrix();
        }

        /// <summary>
        /// Whether <paramref name="row"/>, of numbers, is where one of the equations <paramref name="written"/> has no real value:
        /// <c>sqrt(x - 1) (y - x) = 0</c>, <c>x y = 5</c> holds at <c>(-sqrt(5), -sqrt(5))</c> over the complex numbers alone, as
        /// <c>sqrt(x - 1)</c> is not real there. What one equation asks of its roots, a system asks of its rows.
        /// https://github.com/asc-community/AngouriMath/issues/2956
        /// </summary>
        private static bool IsWhereAnEquationIsNotReal(List<Entity> row, List<Entity> written, Variable[] variables)
        {
            var values = row.Select(static entry => entry is Providedf(var value, _) ? value : entry).ToList();
            if (values.Any(static value => value.Vars.Any()))
                return false;
            var at = variables.Zip(values, static (name, value) => (name, value)).ToDictionary(static pair => pair.name, static pair => pair.value);
            return written.Any(equation =>
                // Whether a negative base has a real logarithm anywhere is not read here.
                !equation.Nodes.Any(static node => node is Logf(var @base, _) && @base.Vars.Any())
                && Fails((equation is Equalsf(var left, var right) ? left - right : equation).DomainConditionIn(Core.Domain.Real)));

            bool Fails(Entity condition) => condition switch
            {
                Andf(var one, var other) => Fails(one) || Fails(other),
                GreaterOrEqualf(var more, var less) => IsBelow(more - less),
                Greaterf(var more, var less) => IsBelow(more - less),
                LessOrEqualf(var less, var more) => IsBelow(more - less),
                Lessf(var less, var more) => IsBelow(more - less),
                _ => false,
            };

            // A root of decimals, or one at the end of a range, is a rounding away from it at most.
            bool IsBelow(Entity difference)
                => difference.Vars.Any() && difference.Substitute(at).Evaled is Real { IsFinite: true } value && value.EDecimal.ToDouble() < -1e-9;
        }

        /// <summary>
        /// <paramref name="row"/> with each entry provided where it is real, as a root of one equation
        /// is in <see cref="StatementSolver.InTheCodomain"/>: an empty row where an entry is real
        /// nowhere, or <see langword="null"/> where nothing changes.
        /// </summary>
        /// <remarks>
        /// A row whose entries are real for some values of their names only was answered whole:
        /// <c>x + y = a</c>, <c>x y = b</c> with <c>(a &#177; sqrt(a^2 - 4b)) / 2</c>, not real at
        /// <c>a = 0</c>, <c>b = 1</c>, and <c>x^2 + y^2 = 1</c> with <c>[t_1, &#177;sqrt(1 - t_1^2)]</c>,
        /// not real at <c>t_1 = 2</c>. Each entry is decided alone, by an exact condition or one that
        /// keeps it wherever it may be real, so no real member is lost.
        /// https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        private static List<Entity>? WhereReal(List<Entity> row, List<Variable> symbols)
        {
            List<Entity>? result = null;
            for (var column = 0; column < row.Count; column++)
            {
                var entry = row[column];
                var (bare, already) = entry is Providedf(var expression, var condition) ? (expression, condition) : (entry, null);
                if (!bare.Vars.Any() || !SolutionParameters.HasOnlyRealNames(bare, symbols)
                    || StatementSolver.WhereARowEntryIsReal(bare) is not { } whereReal
                    || whereReal is Entity.Boolean { Value: true })
                    continue;
                if (whereReal is Entity.Boolean { Value: false })
                    return new();
                result ??= new(row);
                result[column] = bare.Provided(already is null ? whereReal : already & whereReal);
            }
            return result;
        }

        /// <summary>
        /// <see cref="SolveSystem"/> in every codomain: each row it finds, real or not, with
        /// <paramref name="none"/> saying whether a <see langword="null"/> is the answer that the
        /// system has no solutions, rather than that it could not be solved.
        /// </summary>
        private static Matrix? AllRows(IEnumerable<Entity> inputEquations, ReadOnlySpan<Variable> vars, out bool none)
        {
            none = false;
            var written = inputEquations.ToList();
            var equations = new List<Entity>(written.Select(equation => equation.InnerSimplified));

            // Triangularising first, where the system is polynomial over Q and the answer can
            // be checked exactly. Eliminating in radicals -- which is what InSolveSystem below
            // does -- costs nothing on an uncoupled system and does not finish on a coupled
            // one, so this is tried before the equation count is even insisted on: a Groebner
            // basis has no use for as many equations as unknowns.
            // One ledger for the whole call, drawn on by both paths. Each stage having a
            // budget of its own is what bounded the fast path and left the fall-through
            // unbounded, so the same `Solve` finished or did not depending on which internal
            // path accepted it. https://github.com/asc-community/AngouriMath/issues/896
            // An allowance: a set MathS.Settings.Budget replaces SystemSolveBudget, which is
            // what the exceptions below mean by "raise MathS.Settings.Budget to allow more".
            var ledger = BudgetLedger.For("SolveSystem", SystemSolveBudget, BudgetRole.Allowance);
            // One name stands for one set in the answer, which the scope keeps while it is open.
            var parameters = SolutionParameters.Open(out var opened);
            try
            {
                var variables = new Variable[vars.Length];
                vars.CopyTo(variables);
                // The Gröbner path keeps a ledger of its own, deliberately. It uses the same
                // mechanism for two different things -- a genuine resource ceiling, and a
                // structural refusal like "not polynomial" -- and a ledger that has recorded
                // any ceiling refuses every later spend. Sharing it would therefore read
                // "declined in 8 ms because the system is uncoupled" as "the budget is gone",
                // and the 1024-solution case that the eliminator answers cheaply would raise
                // instead. Measured: it does exactly that.
                //
                // What is shared is the clock. This ledger starts when the call does, so the
                // time the Gröbner path spends is already gone from it when the elimination
                // begins -- which is the bound that was missing, without conflating the two
                // meanings of "stopped".
                if (Groebner.GroebnerSystemSolver.TrySolve(equations, variables, out var triangularised))
                {
                    none = triangularised is null;
                    return triangularised;
                }

                // Fewer equations than unknowns is not a mistake by the caller, which is what an
                // exception here used to say it was. A linear system of that shape has infinitely
                // many solutions and one family that describes them all, so it is answered as
                // that family -- the unknowns a row reduction leaves free become parameters.
                // Only the short count is taken here: a square system that is rank-deficient
                // reaches the eliminator, which already answers it.
                // https://github.com/asc-community/AngouriMath/issues/212
                if (equations.Count < vars.Length
                    && Functions.Algebra.AnalyticalSolving.LinearSystemSolver.TrySolve(
                        equations, variables, out var family))
                {
                    none = family is null;
                    return family;
                }

                // A product is zero where any one of its factors is, and the elimination solves
                // `x * y = 0` for `y` as `0`, which is the answer only where `x` is not zero. So a
                // system with a product in more than one of its unknowns is solved once for each
                // factor, and its solutions are theirs together.
                // https://github.com/asc-community/AngouriMath/issues/2128
                if (Branches(equations, variables) is { } branches)
                    return Together(branches, written, vars, variables, out none);

                // Nor is any other count: `x^2 + y^2 = 1` has a family of solutions in a
                // parameter, and `sin(x) = 0` with `x = 0` has one solution. Those are eliminated,
                // and a system whose answer cannot be shown to hold is declined, as `Solve`
                // documents. https://github.com/asc-community/AngouriMath/issues/212
                // An unknown that no equation mentions is free, as one is in a short system, and
                // the eliminator has no equation to take it from.
                if (equations.Count != vars.Length || variables.Any(variable => !equations.Any(equation => equation.ContainsNode(variable))))
                {
                    if (NonSquareSystemSolver.ReadingTheDivisors(() => NonSquareSystemSolver.SolveOrNone(equations, variables, ledger)) is not { } families)
                        return null;
                    if (families.Count == 0)
                    {
                        none = true;
                        return null;
                    }
                    families = families.SelectMany(row => AwayFromThePoles(row, written, variables)).ToList();
                    if (families.Count == 0)
                    {
                        none = true;
                        return null;
                    }
                    return new MatrixBuilder(families, vars.Length).ToMatrix();
                }
                int initVarCount = vars.Length;

                if (NonSquareSystemSolver.ReadingTheDivisors(() => InSolveSystem(equations, variables, Sumf.Sum(equations), ledger)) is not { } res)
                    return null;
                foreach (var tuple in res)
                    if (tuple.Count != initVarCount)
                        throw new AngouriBugException("InSolveSystem incorrect output");
                if (res.Count == 0)
                {
                    none = true;
                    return null;
                }
                // Each row is put back into the system as the caller wrote it, as a root of one
                // equation is: `sqrt(y) = x` is solved for `y` as `x^2`, which is no solution
                // where `x` is negative, and `sqrt(y) - x`, `x + 1` was answered [[-1, 1]].
                // https://github.com/asc-community/AngouriMath/issues/2123
                if (RowsThatHold(written, variables, res) is not { } rows)
                    return null;
                if (rows.Count == 0)
                {
                    none = true;
                    return null;
                }
                var tb = new MatrixBuilder(rows, initVarCount);
                return tb.ToMatrix();
            }
            finally
            {
                if (opened)
                    parameters.Close();
                ledger.Report();
            }
        }

        /// <summary>The most systems a system is split into by its products.</summary>
        private const int MostBranches = 64;

        /// <summary>
        /// One system for each way of choosing a factor of each product in more than one of
        /// <paramref name="variables"/>, with the product replaced by the factor, or
        /// <see langword="null"/> where there is no such product or the choices are too many.
        /// </summary>
        /// <remarks>
        /// A product whose factors all mention the same unknowns is left alone: solving it for
        /// any of them reads every factor, as <c>x (x - 1)</c> is solved for <c>x</c> as
        /// <c>0</c> and <c>1</c>.
        /// </remarks>
        private static List<List<Entity>>? Branches(List<Entity> equations, Variable[] variables)
        {
            var branches = new List<List<Entity>> { new(equations) };
            var split = false;
            for (var i = 0; i < equations.Count; i++)
            {
                if (equations[i] is not Mulf)
                    continue;
                var factors = Mulf.LinearChildren(equations[i]).Where(factor => variables.Any(factor.ContainsNode)).ToList();
                if (factors.Count < 2)
                    continue;
                var first = variables.Where(factors[0].ContainsNode).ToList();
                if (factors.All(factor => variables.Where(factor.ContainsNode).SequenceEqual(first)))
                    continue;
                if (branches.Count * factors.Count > MostBranches)
                    return null;
                split = true;
                branches = branches.SelectMany(branch => factors.Select(factor =>
                {
                    var chosen = new List<Entity>(branch);
                    chosen[i] = factor;
                    return chosen;
                })).ToList();
            }
            return split ? branches : null;
        }

        /// <summary>
        /// The solutions of each of <paramref name="branches"/> together, each kept only where
        /// it satisfies the system as written: a factor can be zero where another is not
        /// defined, as <c>x ln(y)</c> is at <c>x = 0</c> and <c>y = 0</c>.
        /// </summary>
        /// <remarks>
        /// A branch shown to have no solutions adds none: <c>x e^y = 0</c> has none where
        /// <c>e^y</c> is zero. A branch that could not be solved declines the system, since the
        /// rows of the others would read as all of its solutions: <c>x y, x z, x + y + z - 1</c>
        /// for <c>x, y, z</c> declined its branch <c>x, x, x + y + z - 1</c>, which holds the line
        /// <c>x = 0, y + z = 1</c>, and was answered with three points.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2907">#2907</a>
        /// </remarks>
        private static Matrix? Together(List<List<Entity>> branches, List<Entity> written, ReadOnlySpan<Variable> vars, Variable[] variables, out bool none)
        {
            none = false;
            var rows = new List<List<Entity>>();
            foreach (var branch in branches)
            {
                if (AllRows(branch, vars, out var branchHasNone) is not { } solved)
                {
                    if (branchHasNone)
                        continue;
                    return null;
                }
                for (var row = 0; row < solved.RowCount; row++)
                {
                    var values = Enumerable.Range(0, solved.ColumnCount).Select(column => solved[row, column]).ToList();
                    if (!rows.Any(other => other.SequenceEqual(values)))
                        rows.Add(values);
                }
            }
            var kept = rows.Count == 0 ? rows : RowsThatHold(written, variables, rows);
            if (kept is null)
                return null;
            if (kept.Count == 0)
            {
                none = true;
                return null;
            }
            return new MatrixBuilder(kept, vars.Length).ToMatrix();
        }

        /// <summary>
        /// The rows of <paramref name="rows"/> that satisfy each of <paramref name="equations"/>,
        /// or <see langword="null"/> where a row is shown not to for some value of the symbols
        /// left in it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A row is dropped on the evidence a root of one equation is dropped on,
        /// <see cref="StatementSolver.IsEvidenceAgainstUnlessEnclosed"/>: an equation that, with the row put
        /// in, has no symbol left and is a number away from zero, or is no finite number at all, as
        /// <c>x ln(y)</c> is at <c>(0, 0)</c>. Such a row is no solution for any value of anything,
        /// so dropping it loses none.
        /// </para>
        /// <para>
        /// A row with symbols left in it is tried at one value of them, and one that fails there
        /// declines the system instead of being dropped. It may hold for other values, as
        /// <c>sqrt(t^2) = t</c> does for every positive <c>t</c>, and the rows left would read as
        /// all of the solutions. A symbol of the system's own is tried at a positive value that
        /// is not whole, and a parameter that a row brings with it, a <c>t_1</c> or an
        /// <c>n_1</c>, at a whole one, since an <c>n_1</c> stands for those only.
        /// </para>
        /// <para>
        /// Anything else is kept, as a root of one equation is: a residual that cannot be
        /// evaluated, or one too small next to its terms to be told from rounding.
        /// </para>
        /// <para>
        /// Except where the row is exact and an interval enclosing a residual leaves out zero,
        /// which declines the system. An exact row is a solution only where every residual is
        /// exactly zero, so such a row is none, however small the residual is next to its terms;
        /// and that the tolerance took it for one means rounding reached the elimination, which
        /// can have lost true rows as well as made this one. In
        /// <c>y^2 - 2, x^2 + (P - Q y) x - 3</c>, with <c>(1 + sqrt(2))^70 = P + Q sqrt(2)</c>,
        /// <c>P - Q sqrt(2)</c> is <c>1.6e-27</c>, and the zero tolerance of one equation's solve
        /// reads it, and terms of that size, as nothing: the row <c>[-2P, -sqrt(2)]</c> leaves
        /// <c>-2</c> against terms of <c>4e53</c>, under a tolerance relative to them, and all
        /// four solutions were gone. Rounding reaches an exact elimination through downcasting,
        /// which v3 removes; the decline is to be reconsidered then, and the check kept.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2446">#2446</a>,
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225">#1019</a>
        /// </para>
        /// </remarks>
        private static List<List<Entity>>? RowsThatHold(List<Entity> equations, Variable[] variables, List<List<Entity>> rows)
        {
            var own = new HashSet<Variable>(equations.SelectMany(equation => equation.Vars));
            var replacements = new Dictionary<Variable, Entity>();
            var kept = new List<List<Entity>>(rows.Count);
            foreach (var row in rows)
            {
                replacements.Clear();
                for (var index = 0; index < variables.Length; index++)
                    replacements[variables[index]] = row[index];
                var residuals = equations.Select(equation => equation.Substitute(replacements)).ToList();
                var weights = residuals.Select(residual => residual.Vars.Any() ? StatementSolver.ResidualWeight.None : StatementSolver.Weigh(residual)).ToList();
                // A residual rounding reached says nothing of the row either way, and the row may stand for a
                // solution that was lost: https://github.com/asc-community/AngouriMath/issues/2627
                if (weights.Contains(StatementSolver.ResidualWeight.CannotTell))
                    return null;
                if (residuals.Select((residual, index) => !residual.Vars.Any()
                        && (residual.Evaled is Complex { IsFinite: false } || weights[index] is StatementSolver.ResidualWeight.Against)).Any(dropped => dropped))
                    continue;
                // One residual at a time, so that the trees evaluated at the point, which keep their
                // values, are not all held at once.
                foreach (var residual in residuals)
                {
                    if (!residual.Vars.Any())
                        continue;
                    var at = AtASamplePoint(residual, own);
                    if (StatementSolver.IsEvidenceAgainst(at))
                        return null;
                    // A row that has no value at the sample point may be at a pole of it, but one that
                    // has none at three is no number for any value, and the elimination that made it
                    // went wrong and may have lost rows as well.
                    // https://github.com/asc-community/AngouriMath/issues/2825
                    if (HasNoValueWhereItHolds(at)
                        && Enumerable.Range(1, 2).All(shift => HasNoValueWhereItHolds(AtASamplePoint(residual, own, shift))))
                        return null;
                }
                if (IsExact(row) && residuals.Any(residual => !residual.Vars.Any() && StatementSolver.IsShownNotZero(residual)))
                    return null;
                kept.AddRange(AwayFromThePoles(WithoutConditionsItHoldsWithout(row, equations, variables, own), equations, variables));
            }
            return WithoutDecimalCopies(kept);
        }

        /// <summary>
        /// <paramref name="row"/>, a family of solutions, without the members at which one of <paramref name="equations"/>, or an
        /// entry of the row, has no value.
        /// </summary>
        /// <remarks>
        /// A step of the elimination leaves out the poles of the equation it solves, and an unknown that is still in it can bring
        /// one: <c>sin(x) ln(y)</c> is solved for <c>x</c> as <c>2 pi n</c>, and with <c>y = x</c> has no value at <c>n = 0</c>.
        /// So the parameter is met with the poles of the whole system, by <see cref="SolutionParameters.AwayFromPoles"/>, as the
        /// family of roots it is of itself. A row through more than one parameter is read by the equations that have one of them.
        /// https://github.com/asc-community/AngouriMath/issues/3109
        /// </remarks>
        private static List<List<Entity>> AwayFromThePoles(List<Entity> row, List<Entity> equations, Variable[] variables)
        {
            var rows = new List<List<Entity>> { row };
            if (SolutionParameters.Current is not { } scope)
                return rows;
            foreach (var parameter in row.SelectMany(entry => entry.Vars).Distinct().Where(name => scope.SetOf(name) is not null).ToList())
                rows = rows.SelectMany(one => AwayFromThePolesAlong(parameter, one, equations, variables, scope)).ToList();
            return rows;
        }

        /// <summary><see cref="AwayFromThePoles"/>, for the poles <paramref name="row"/> meets as <paramref name="parameter"/> alone runs.</summary>
        private static IEnumerable<List<Entity>> AwayFromThePolesAlong(Variable parameter, List<Entity> row, List<Entity> equations,
            Variable[] variables, SolutionParameters scope)
        {
            var unchanged = new[] { row };
            var bare = row.Select(entry => entry is Providedf(var value, _) ? value : entry).ToList();
            var replacements = new Dictionary<Variable, Entity>();
            for (var index = 0; index < variables.Length; index++)
                replacements[variables[index]] = bare[index];
            var parts = equations.Select(equation => equation.Substitute(replacements)).Concat(bare)
                .Where(part => part.ContainsNode(parameter) && !part.Vars.Any(name => name != parameter && scope.SetOf(name) is not null)).ToList();
            if (parts.Count == 0)
                return unchanged;
            // The parameter as an unknown, whose roots are all of its values.
            var system = Sumf.Sum(parts);
            var unknown = Variable.CreateUnique(system, "x");
            system = system.Substitute(parameter, unknown);
            if (!AnalyticalEquationSolver.PartsOfTheDomainCondition(system, unknown).Any())
                return unchanged;
            Entity? condition = null;
            foreach (var entry in row)
                if (entry is Providedf(_, var predicate) && predicate.ContainsNode(parameter))
                    condition = condition is null ? predicate : StatementSolver.Conjoined(condition, predicate);
            var root = condition is null ? parameter : parameter.Provided(condition);
            var pieces = SolutionParameters.AwayFromPoles(root, AnalyticalEquationSolver.PolesOf(system, unknown),
                member => system.Substitute(unknown, member is Providedf(var at, _) ? at : member).Evaled is Complex { IsFinite: false }
                    ? null : AnalyticalEquationSolver.WhereItHasAValue(system, unknown, member), system, unknown);
            if (pieces.Count == 1 && pieces[0] == root)
                return unchanged;
            var taken = Sumf.Sum(equations) + Sumf.Sum(bare);
            return pieces.Select(piece =>
            {
                // A parameter is named beside the family alone, and the system can have the name.
                foreach (var name in piece.Vars.Where(name => name != parameter && scope.SetOf(name) is not null && taken.ContainsNode(name)).ToList())
                    piece = piece.Substitute(name, SolutionParameters.Mint(taken + piece, name.SplitIndex() is var (prefix, _) ? prefix : name.Name, scope.SetOf(name)!));
                var (at, where) = piece is Providedf(var value, var predicate) ? (value, predicate) : (piece, null);
                return row.Select((entry, index) =>
                {
                    var written = bare[index].ContainsNode(parameter) && at != parameter ? bare[index].Substitute(parameter, at) : bare[index];
                    if (at is not Variable && !ReferenceEquals(written, bare[index]))
                        written = written.InnerSimplified;
                    if (entry is Providedf(_, var own) && !own.ContainsNode(parameter))
                        written = written.Provided(own);
                    return where is not null && bare[index].ContainsNode(parameter) ? written.Provided(where) : written;
                }).ToList();
            }).ToList();
        }

        /// <summary>
        /// <paramref name="row"/> without the conditions on the symbols that its entries carry,
        /// where without them it is a polynomial in the symbols that satisfies each of
        /// <paramref name="equations"/> for every value of them; otherwise <paramref name="row"/>.
        /// </summary>
        /// <remarks>
        /// A condition says where a row is a solution, and one that a root brought from a division
        /// says too little: <c>x^2 = a y</c> for <c>y</c> is <c>x^2/a</c>, which at <c>x = 0</c> is
        /// <c>0 provided not a = 0</c>. With <c>y^2 = b x</c> beside it, <c>(0, 0)</c> solves the
        /// system for every <c>a</c>, and at <c>a = 0</c> the answer had no rows.
        /// https://github.com/asc-community/AngouriMath/issues/3023
        /// </remarks>
        private static List<Entity> WithoutConditionsItHoldsWithout(List<Entity> row, List<Entity> equations, Variable[] variables, HashSet<Variable> own)
        {
            if (!row.Any(entry => entry is Providedf))
                return row;
            var bare = row.Select(entry => entry is Providedf(var value, var condition)
                && condition.Vars.All(own.Contains) && !condition.Vars.Any(variables.Contains) ? value : entry).ToList();
            if (bare.SequenceEqual(row) || !bare.All(HasAValueEverywhere))
                return row;
            var replacements = new Dictionary<Variable, Entity>();
            for (var index = 0; index < variables.Length; index++)
                replacements[variables[index]] = bare[index];
            foreach (var equation in equations)
            {
                var residual = equation.Substitute(replacements);
                if (!HasAValueEverywhere(residual))
                    return row;
                var zero = residual.Vars.Any()
                    ? NonSquareSystemSolver.ExactlyZero(residual) is true
                    : residual.Evaled is Rational { IsZero: true };
                if (!zero)
                    return row;
            }
            return bare;

            // A polynomial over the rationals, which has a value wherever its symbols do.
            static bool HasAValueEverywhere(Entity expression)
                => expression.Nodes.All(node => node is Rational or Variable or Sumf or Minusf or Mulf
                    || node is Powf(_, Integer { IsNegative: false })
                    || node is Divf(_, Rational { IsZero: false }));
        }

        /// <summary>Whether no entry of <paramref name="row"/> has a number in it that is not exact.</summary>
        private static bool IsExact(List<Entity> row)
            => row.All(StatementSolver.IsExact);

        /// <summary>
        /// <paramref name="rows"/> without a row that is a copy of another: one equal to an
        /// earlier row, and one with a number in it that is not exact, each of whose entries is
        /// within a part in a million of an exact row's.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Two branches of an elimination can reach one solution, and both were answered: the
        /// circles <c>(x - 3/2)^2 + (y - sqrt(3)/2)^2 = 1</c> and <c>(x - 1)^2 + y^2 = 1</c> met at
        /// <c>(1/2, sqrt(3)/2)</c> twice. Where one branch went through Newton's method the copy
        /// is a decimal: <c>(x - 1/2)^2 + (y - sqrt(3)/2)^2 = 1</c> with the same second circle
        /// met at <c>(3/2, sqrt(3)/2)</c> and again where <c>x</c> is <c>1.4999999999999997</c>.
        /// </para>
        /// <para>
        /// The tolerance is a part in a million, not the double's own precision: a root taken
        /// of the decimal multiplies its error, and that copy's <c>y</c> is out by about
        /// <c>2e-8</c>. A decimal row that no exact row agrees with is kept: it is the answer the
        /// search found, as a root of one equation is.
        /// https://github.com/asc-community/AngouriMath/issues/2138
        /// </para>
        /// </remarks>
        private static List<List<Entity>> WithoutDecimalCopies(List<List<Entity>> rows)
        {
            static bool HasADecimal(List<Entity> row)
                => row.Any(entry => entry.Nodes.Any(node => node is Number { IsExact: false }));
            static Complex? ValueOf(Entity entry)
                => entry.Vars.Any() ? null : entry.Evaled as Complex;
            static bool Agree(List<Entity> row, List<Entity> exact)
            {
                for (var index = 0; index < row.Count; index++)
                {
                    if (ValueOf(row[index]) is not { } value || ValueOf(exact[index]) is not { } other)
                        return false;
                    var difference = ((Complex)(value - other)).Abs().EDecimal;
                    var scale = PeterO.Numbers.EDecimal.Max(PeterO.Numbers.EDecimal.One, other.Abs().EDecimal);
                    if (difference.CompareTo(scale.Multiply(PeterO.Numbers.EDecimal.FromString("1e-6"))) > 0)
                        return false;
                }
                return true;
            }
            var distinct = new List<List<Entity>>(rows.Count);
            foreach (var row in rows)
                if (!distinct.Any(earlier => earlier.SequenceEqual(row)))
                    distinct.Add(row);
            var exactRows = distinct.Where(row => !HasADecimal(row)).ToList();
            if (exactRows.Count == distinct.Count)
                return distinct;
            return distinct.Where(row => !HasADecimal(row) || !exactRows.Any(exact => Agree(row, exact))).ToList();
        }

        /// <summary>
        /// Whether <paramref name="residual"/>, with every symbol at a value, is no number although
        /// each condition in it holds there. A row that says where it holds has no value where it
        /// does not, which is not a fault of the row.
        /// </summary>
        private static bool HasNoValueWhereItHolds(Entity residual)
        {
            if (residual.Evaled is Complex { IsFinite: true })
                return false;
            var conditions = residual.Nodes.OfType<Providedf>().Select(provided => provided.Predicate).ToList();
            if (conditions.Any(condition => condition.Evaled is not Entity.Boolean { Value: true }))
                return false;
            return conditions.Count == 0
                || residual.Replace(node => node is Providedf provided ? provided.Expression : node).Evaled is not Complex { IsFinite: true };
        }

        /// <summary>
        /// <paramref name="residual"/> with each symbol of <paramref name="own"/> at a positive
        /// value that is not whole, and every other symbol at a whole one, 2 at the first of the
        /// points that <paramref name="shift"/> picks.
        /// </summary>
        private static Entity AtASamplePoint(Entity residual, HashSet<Variable> own, int shift = 0)
        {
            var values = new[] { (137, 100), (61, 100), (223, 100), (191, 100), (83, 100), (113, 100) };
            var wholes = new[] { 2, 3, 5 };
            var index = shift;
            foreach (var symbol in residual.Vars.ToList())
            {
                Entity value = Integer.Create(wholes[shift % wholes.Length]);
                if (own.Contains(symbol))
                {
                    var (numerator, denominator) = values[index++ % values.Length];
                    value = Rational.Create(numerator, denominator);
                }
                residual = residual.Substitute(symbol, value);
            }
            return residual;
        }

        /// <summary>
        /// Whether a root in <paramref name="roots"/> of <paramref name="equations"/>[<paramref name="at"/>]
        /// in the last of <paramref name="vars"/> divided by a coefficient that is zero for every value,
        /// with the system solved again without that term in <paramref name="solved"/>.
        /// </summary>
        /// <remarks>
        /// A coefficient that cancels is not always written <c>0</c>: eliminating <c>y</c> from
        /// <c>a x + a y = 1</c> leaves <c>x + y = 2</c> as <c>x + (1 - a x)/a - 2</c>, whose term in
        /// <c>x</c> is <c>(1 - a/a) x</c>. Solving it for <c>x</c> divided by that, and the row was no
        /// number for any <c>a</c>. Such a root has no value at a point of the symbols, which is
        /// what is asked first, so that an equation with no such term is not expanded. Without the
        /// term the equation may be free of the unknown, and is a system the non-square solver
        /// takes, as one with a redundant equation is; a condition left on the symbols alone is
        /// taken as away from zero, as solving <c>a x = 1</c> takes <c>a</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2825
        /// </remarks>
        private static bool WithoutACancelledTerm(List<Entity> equations, int at, IReadOnlyList<Entity> roots,
            ReadOnlySpan<Variable> vars, Entity nameSource, BudgetLedger? ledger, out List<List<Entity>>? solved)
        {
            solved = null;
            if (ledger is null || !roots.Any(root => AtASamplePoint(root, new HashSet<Variable>(root.Vars)).Evaled is not Complex { IsFinite: true }))
                return false;
            // Gathering a quotient again need not give the same tree, so an equation once
            // rewritten is not rewritten again below itself.
            var seen = rewritten ??= new HashSet<Entity>();
            if (seen.Contains(equations[at]))
                return false;
            var without = NonSquareSystemSolver.WithoutVanishingTerms(equations[at], vars[^1]);
            if (ReferenceEquals(without, equations[at]) || !seen.Add(without))
                return false;
            try
            {
                solved = SolvedWithout(equations, at, without, vars, nameSource, ledger);
            }
            finally
            {
                seen.Remove(without);
            }
            return true;
        }

        [ThreadStatic] private static HashSet<Entity>? rewritten;

        private static List<List<Entity>>? SolvedWithout(List<Entity> equations, int at, Entity without,
            ReadOnlySpan<Variable> vars, Entity nameSource, BudgetLedger ledger)
        {
            var reduced = new List<Entity>(equations);
            reduced[at] = without;
            reduced = reduced.Where(equation => !NonSquareSystemSolver.Vanishes(equation, System.Array.Empty<Variable>())).ToList();
            var unknowns = vars.ToArray();
            return reduced.Count < unknowns.Length || unknowns.Any(unknown => !reduced.Any(equation => equation.ContainsNode(unknown)))
                ? NonSquareSystemSolver.SolveOrNone(reduced, unknowns, ledger, generic: true)
                : InSolveSystem(reduced, vars, nameSource, ledger);
        }

        /// <summary>
        /// Solves system of equations, or <see langword="null"/> where an equation is left
        /// unsolved on the way and the rows found would not be all of them
        /// </summary>
        /// <param name="equations"><see cref="List{T}"/> of <see cref="Entity"/></param>
        /// <param name="vars">
        /// <see cref="List{T}"/> of <see cref="Variable"/>s,
        /// where each of them must be mentioned in at least one entity from equations
        /// </param>
        /// <param name="nameSource">
        /// The system as a whole, so that a parameter standing for a free variable is given
        /// a name that none of the equations already uses
        /// </param>
        /// <param name="ledger">
        /// The caller's budget, drawn on once per candidate solution explored. Optional
        /// because the recursion passes it along and a caller may have none; where it is
        /// absent this is unbounded, which is what it always was.
        /// </param>
        internal static List<List<Entity>>? InSolveSystem(
            List<Entity> equations, ReadOnlySpan<Variable> vars, Entity nameSource,
            BudgetLedger? ledger = null)
        {
            // Charged before the branch rather than after it, so the ceiling bounds what is
            // done rather than what has been done. One unit per candidate solution explored is
            // the right grain: this eliminates one variable per level, and each elimination
            // turns the next level's coefficients into nested radicals, so the count of
            // branches explored is what compounds. https://github.com/asc-community/AngouriMath/issues/896
            if (ledger is not null && !ledger.Spend())
                throw new NotSufficientlySupportedException(
                    "this system of equations is not solvable within the budget: the "
                    + "triangularising path declined it and eliminating in radicals has not "
                    + "finished. Raise MathS.Settings.Budget to allow more, or pass a "
                    + "cancellation token with MathS.Multithreading.SetLocalCancellationToken");
            declinedAsUnsolved = false;
            // An equation that is zero for every value constrains nothing, and solving it for an
            // unknown it still mentions gives all of CC, which no candidate goes on from: with
            // z = 1 - x - y from x + y + z = 1, its copy 2x + 2y + 2z = 2 is 2x + 2y + 2(1 - x - y) - 2,
            // and the system was declined. Dropped, it can leave fewer equations than unknowns, or an
            // unknown none of them mentions, and that is the non-square solver's shape.
            // https://github.com/asc-community/AngouriMath/issues/2601
            var constraining = equations.Where(equation => !NonSquareSystemSolver.Vanishes(equation, System.Array.Empty<Variable>())).ToList();
            if (constraining.Count < equations.Count && ledger is not null)
            {
                var unknowns = vars.ToArray();
                if (constraining.Count < unknowns.Length || unknowns.Any(unknown => !constraining.Any(equation => equation.ContainsNode(unknown))))
                    // Its null is both "no solutions" and "could not tell", and is passed on as the
                    // second, which declines the system rather than dropping a branch's rows.
                    return NonSquareSystemSolver.Solve(constraining, unknowns, ledger);
                equations = constraining;
            }
            // An unknown that no equation mentions is free, and there is no equation to take it
            // from: the search below finds no candidate and answers no rows, which says the system
            // has no solutions. Eliminating z from x, x, x + y + z - 1 leaves x, x in x and y, and
            // the line x = 0, y + z = 1 was answered as none -- in that order of the unknowns only,
            // since eliminating x first leaves 0, y + z - 1. That is the non-square solver's shape,
            // as it is where SolveSystem is asked it directly.
            // https://github.com/asc-community/AngouriMath/issues/2907
            if (ledger is not null && equations.Count > 1)
            {
                var unknowns = vars.ToArray();
                if (unknowns.Any(unknown => !equations.Any(equation => equation.ContainsNode(unknown))))
                    return NonSquareSystemSolver.SolveOrNone(equations, unknowns, ledger);
            }
            // A factor free of the last unknown is solved apart from what is left of its equation,
            // as NonSquareSystemSolver does: x y - x, x + y - 3 solved for y as x/x left out (0, 3).
            // A branch can leave an unknown that no equation mentions, which is that solver's shape.
            // https://github.com/asc-community/AngouriMath/issues/2738
            if (ledger is not null && NonSquareSystemSolver.FactorFreeOfTheLast(equations, vars.ToArray(), vars.Length) is var (at, factor, remainder))
            {
                var all = new List<List<Entity>>();
                foreach (var part in new[] { factor, remainder })
                {
                    var branch = new List<Entity>(equations);
                    branch[at] = part;
                    var unknowns = vars.ToArray();
                    var rows = unknowns.Any(unknown => !branch.Any(equation => equation.ContainsNode(unknown)))
                        ? NonSquareSystemSolver.SolveOrNone(branch, unknowns, ledger)
                        : InSolveSystem(branch, vars, nameSource, ledger);
                    if (rows is null)
                        return null;
                    all.AddRange(rows);
                }
                return all;
            }
            var var = vars[^1];
            if (equations.Count == 1)
            {
                var solutions = SolveBound(equations[0].InnerSimplified, var).InnerSimplified;
                if (solutions is FiniteSet roots && WithoutACancelledTerm(equations, 0, roots.ToList(), vars, nameSource, ledger, out var withoutIt))
                    return withoutIt;
                // A family that comes as an indexed union is a row with a parameter for its index.
                if (SolutionParameters.Each(solutions, nameSource + equations[0]) is { } els)
                    return ledger is not null && NonSquareSystemSolver.HasOtherRootsAtAMember(equations[0], var, els) ? null : els.Select(sol => new List<Entity> { sol }).ToList();
                // Nothing is left to constrain `var`, so every value of it extends to a solution
                // of the system rather than none of them doing so. Reporting no solutions here is
                // what made a solvable system come back as null from SolveSystem --
                // https://github.com/asc-community/AngouriMath/issues/550. A free parameter says
                // what the answer is in the same way the trigonometric solvers say it with n_1.
                if (solutions == MathS.Sets.C)
                    return new() { new List<Entity> { SolutionParameters.Mint(nameSource + equations[0], "t", MathS.Sets.C) } };
                // An equation left unsolved has roots that were not found, and no rows here would
                // say it has none: the rows of the other branches would read as every solution.
                // y^2 - 2, x^2 + (P - Q y) x - 3, with (1 + sqrt(2))^70 = P + Q sqrt(2), declines
                // its equation in x at y = sqrt(2), and was answered with one row of four.
                // https://github.com/asc-community/AngouriMath/issues/2448
                // So is one whose roots come as any other set than a list: only an empty list says
                // there are none. https://github.com/asc-community/AngouriMath/issues/3022
                if (solutions is not FiniteSet)
                {
                    declinedAsUnsolved = solutions is not ConditionalSet;
                    return null;
                }
                return new();
            }
            var replacements = new Dictionary<Variable, Entity>();
            var remainingVars = vars.Slice(0, vars.Length - 1);
            // Which equation to eliminate `var` from is decided by whether it occurs in
            // one, and occurring is a syntactic question. Substituting an earlier variable
            // routinely leaves an occurrence that cancels: eliminating x_4 from a dense
            // 4x4 turns the next equation into x_1 + 2*x_2 + x_3 - (x_1 + x_2 + x_3 - 4) - 5,
            // where x_3 is written twice and worth nothing. Solving that for x_3 has no
            // answer, and committing to the first candidate meant the whole system was
            // then declared unsolvable -- https://github.com/asc-community/AngouriMath/issues/608.
            // So a candidate that yields nothing is passed over for the next one rather than ending the search.
            //
            // Nor is a candidate that leaves the rest undecided, or answers it only in decimals, the
            // end of it. Each candidate is an elimination of its own, and one that is told gives every
            // solution, so the next is tried and the first exact answer kept. Where none is exact, the
            // answer is the first candidate's, as it was: a decimal answer found after an undecided
            // candidate would be a root-finder's list standing for a system that may have more, where
            // the undecided one said it could not tell. Which equation came first
            // is how the caller wrote the system: from ln(x) + ln(y) = 1, y is e^(1 - ln(x)), and
            // x = e^(1 - ln(x)) is solved by Newton's method, where y = x from the other gives
            // 2 ln(x) = 1 and sqrt(e); and e^x e^y = 4 left x - ln(4 / e^x) = 0, which is not solved,
            // and declined the system. https://github.com/asc-community/AngouriMath/issues/2607
            // Only an exact system is owed an exact answer: one with a decimal in it answers in
            // decimals by any candidate, and trying each in turn at every level is exponential in
            // the unknowns, so it ends at its first candidate as it did.
            var exactSystem = !equations.Any(equation => equation.Nodes.Any(node => node is Number { IsExact: false }));
            List<List<Entity>>? inDecimals = null;
            var firstUndecided = false;
            var decided = false;
            // A candidate whose equation is left unsolved in `var` says nothing about the system,
            // and no rows after it would say the system has none: x, x + y + z - 3 and
            // ln(y) + x - z - ln(2) - 1 for x, y, z left ln(y) + 2x + y - ln(2) - 4 unsolved in y,
            // since x was not yet 0, and the branch x = 0 of x y z = 0 was answered as having no
            // solutions. https://github.com/asc-community/AngouriMath/issues/3022
            // A candidate whose rest is declined that way is passed over as well, rather than read as
            // undecided, which would leave no candidate after it to answer.
            var unsolved = false;
            var withoutARoot = new List<int>();
            var skippedUnsolved = false;
            var toldNone = false;
            // Where NonSquareSystemSolver.ReadsTheDivisors, the candidates whose roots divide by another unknown
            // are tried again after the others, with the places where a divisor is zero solved for: 1/x + 1/y = 5
            // has no solution at one, so its root is every root. A system with a decimal in it has its first
            // candidate alone, and is asked there. https://github.com/asc-community/AngouriMath/issues/3144
            var order = Enumerable.Range(0, equations.Count).ToList();
            for (int tried = 0; tried < order.Count; tried++)
                if (order[tried] is var i && equations[i].ContainsNode(var))
                {
                    var again = tried >= equations.Count;
                    var solved = SolveBound(equations[i], var).InnerSimplified;
                    if (SolutionParameters.Each(solved, nameSource + equations[i]) is not { Count: > 0 } sols)
                    {
                        // An empty list is a root in no value, which is passed over as above; all
                        // of CC is an equation `var` cancels from. A root in no value, whatever another unknown in
                        // the equation is, leaves out single values of that one, and where there are solutions at those says
                        // none as little as one left unsolved does: sqrt(x^2 + y^2) = abs(x) for x has none but at y = 0, where over the
                        // reals every x is one. https://github.com/asc-community/AngouriMath/issues/3144
                        if (solved is FiniteSet)
                        {
                            if (Contains(equations[i], remainingVars))
                                withoutARoot.Add(i);
                        }
                        else if (solved != MathS.Sets.C)
                            unsolved = true;
                        continue;
                    }
                    if (WithoutACancelledTerm(equations, i, sols, vars, nameSource, ledger, out var withoutIt))
                        return withoutIt;

                    var rest = new List<Entity>(equations);
                    rest.RemoveAt(i);

                    var result = new List<List<Entity>>();
                    var told = true;
                    var unsolvedBelow = false;
                    // The roots divide by the leading coefficient in `var`, and where it can be
                    // zero that case is solved apart, as NonSquareSystemSolver does; roots that
                    // cannot be told complete leave the candidate undecided.
                    // https://github.com/asc-community/AngouriMath/issues/2738
                    if (ledger is not null)
                    {
                        var unknowns = vars.ToArray();
                        if (!NonSquareSystemSolver.RootsAreComplete(equations[i], unknowns, unknowns.Length, sols, rest,
                                again || !exactSystem && NonSquareSystemSolver.ReadsTheDivisors, out var degenerate))
                        {
                            told = false;
                            if (!again && exactSystem && NonSquareSystemSolver.ReadsTheDivisors)
                                order.Add(i);
                        }
                        else
                            foreach (var system in degenerate)
                                if (NonSquareSystemSolver.SolveOrNone(system, unknowns, ledger, generic: true) is { } found)
                                    result.AddRange(found);
                                else
                                    told = false;
                    }
                    foreach (var sol in told ? sols : new List<Entity>())
                    {
                        var below = rest.Select(eq => eq.Substitute(var, sol)).ToList();
                        if (InSolveSystem(below, remainingVars, nameSource, ledger) is not { } rows)
                        {
                            told = false;
                            unsolvedBelow = declinedAsUnsolved;
                            declinedAsUnsolved = false;
                            break;
                        }
                        foreach (var j in rows)
                        {
                            replacements.Clear();
                            for (int varid = 0; varid < remainingVars.Length; varid++)
                                replacements.Add(remainingVars[varid], j[varid]);
                            j.Add(SolutionParameters.Apart(sol, j, below, nameSource).Substitute(replacements).InnerSimplified);
                            result.Add(j);
                        }
                    }

                    if (!told && unsolvedBelow)
                    {
                        skippedUnsolved = true;
                        continue;
                    }
                    if (!told)
                    {
                        if (!exactSystem)
                            return null;
                        if (!decided)
                            (firstUndecided, decided) = (true, true);
                        continue;
                    }
                    if (result.Count == 0)
                    {
                        toldNone = true;
                        continue;
                    }
                    if (!exactSystem || !result.Any(row => row.Any(value => value.Nodes.Any(node => node is Number { IsExact: false }))))
                        return result;
                    if (!decided)
                        (inDecimals, decided) = (result, true);
                }
            // No candidate gave a row, and an equation `var` is written in may not be in it: it
            // cancels, as y does from -2w + 2x - y + (w + x + 2y)/2 - 2, and solving for it has
            // nothing to say. No rows would claim the system has no solutions, where `var` is free
            // in it; written without it, the system is the shape for an unknown no equation mentions.
            // https://github.com/asc-community/AngouriMath/issues/2907
            if (!firstUndecided && inDecimals is null && ledger is not null)
            {
                var cancelled = equations.Select(equation => equation.ContainsNode(var)
                    && equation.Expand().InnerSimplified is var without && !without.ContainsNode(var) ? without : equation).ToList();
                if (!cancelled.SequenceEqual(equations))
                    return InSolveSystem(cancelled, vars, nameSource, ledger);
            }
            // Only a candidate that was told and left no rows says there are none. Where every
            // other one was left unsolved, another unknown may be told first, from an equation
            // `var` is not in, as x is 0 from x: then y + ln(y) = ln(2) + 4 has no other unknown
            // in it, and is solved.
            if (!firstUndecided && inDecimals is null && !toldNone && (unsolved || skippedUnsolved || HoldsAtASingleValue(vars)))
            {
                var reordered = ledger is null ? null : WithAnotherUnknownFirst(equations, vars, nameSource, ledger);
                declinedAsUnsolved = reordered is null;
                return reordered;
            }
            return firstUndecided ? null : inDecimals ?? new List<List<Entity>>();

            // Asked of two unknowns alone, where what is left at the single value is an equation or two in one: a longer system is taken to hold there.
            // So is a long equation in letters, where telling that it is zero at the value takes Simplify tens of seconds.
            bool HoldsAtASingleValue(ReadOnlySpan<Variable> unknowns)
            {
                foreach (var i in withoutARoot)
                    if (ledger is null || unknowns.Length > 2 || equations[i].Complexity > 40 || NonSquareSystemSolver.MayHoldAtASingleValue(equations, i, unknowns.ToArray(), ledger))
                        return true;
                return false;
            }
        }

        /// <summary>Whether one of <paramref name="names"/> is in <paramref name="expression"/>.</summary>
        private static bool Contains(Entity expression, ReadOnlySpan<Variable> names)
        {
            foreach (var name in names)
                if (expression.ContainsNode(name))
                    return true;
            return false;
        }

        [ThreadStatic] private static bool reordering;

        /// <summary>
        /// Whether the last <see langword="null"/> <see cref="InSolveSystem"/> answered was for an
        /// equation it left unsolved with no candidate told, which a caller passes over as a
        /// candidate that gave nothing, rather than as one that could not be told.
        /// </summary>
        [ThreadStatic] private static bool declinedAsUnsolved;

        /// <summary>
        /// <paramref name="equations"/> solved by <see cref="InSolveSystem"/> with each unknown but
        /// the last of <paramref name="vars"/> in turn eliminated first, the rows in the order of
        /// <paramref name="vars"/>; the first that is told, or <see langword="null"/> where none is.
        /// </summary>
        /// <remarks>
        /// Only an unknown that an equation is in alone is eliminated first, since that equation
        /// gives it without the others; and not within a reordering already, so that the unknowns
        /// are tried in at most <c>n - 1</c> orders rather than in every one. Trying every unknown
        /// first took 26 s to decline a system of three that is declined in a third of a second,
        /// and over the reals answered it with seven decimal rows near <c>(1/2, 2/3, -1)</c>, a
        /// root-finder's guesses at one multiple root, none of them that point.
        /// https://github.com/asc-community/AngouriMath/issues/3022
        /// </remarks>
        private static List<List<Entity>>? WithAnotherUnknownFirst(List<Entity> equations, ReadOnlySpan<Variable> vars, Entity nameSource, BudgetLedger ledger)
        {
            if (reordering || vars.Length < 2)
                return null;
            var order = vars.ToArray();
            reordering = true;
            try
            {
                for (var first = 0; first < order.Length - 1; first++)
                {
                    var unknown = order[first];
                    if (!equations.Any(equation => equation.ContainsNode(unknown)
                            && order.All(other => other == unknown || !equation.ContainsNode(other))))
                        continue;
                    var reordered = order.Where((_, index) => index != first).Append(order[first]).ToArray();
                    if (InSolveSystem(equations, reordered, nameSource, ledger) is not { } rows)
                        continue;
                    return rows.Select(row =>
                    {
                        var back = new Entity[order.Length];
                        for (var index = 0; index < reordered.Length; index++)
                            back[System.Array.IndexOf(order, reordered[index])] = row[index];
                        return back.ToList();
                    }).ToList();
                }
                return null;
            }
            finally
            {
                reordering = false;
            }
        }
        /// <summary>
        /// <paramref name="roots"/> where <paramref name="predicate"/> holds, as
        /// <see cref="Set.Filter(Entity, Variable)"/>, with the condition at an exact root decided
        /// exactly.
        /// </summary>
        /// <remarks>
        /// An equality of two numbers is decided under a tolerance of <c>1e-16</c>, which a major
        /// version is to change (https://github.com/asc-community/AngouriMath/issues/1019). A root is
        /// a claim, though, and an exact one is not to be filtered by a rounding: <c>x^0</c> is 1 where
        /// <c>x</c> is not 0, and <c>x - 10^-17 x^0 = 0</c> was <c>{ }</c>, its root <c>10^-17</c>
        /// read as 0. So an equality between two sides that are exact numbers, and whose difference
        /// evaluates to an exact rational, is decided by that rational being 0. A root in decimals,
        /// or a side whose value is not a rational, is left to the filter.
        /// </remarks>
        internal static Set FilterRoots(Set roots, Entity predicate, Variable x)
        {
            if (roots is not FiniteSet finite)
                return roots.Filter(predicate, x);
            var kept = new List<Entity>(finite.Count);
            foreach (var root in finite)
            {
                var condition = predicate.Substitute(x, root);
                if (!IsExactNumber(root))
                    kept.Add(root.Provided(condition));
                else if (EqualitiesDecidedExactly(condition).Evaled is Boolean decided)
                {
                    if (decided)
                        kept.Add(root);
                }
                else
                    kept.Add(root.Provided(condition));
            }
            return kept.ToSet();

            static bool IsExactNumber(Entity value)
                => value.Vars.Count == 0 && !value.Nodes.Any(node => node is Number.Real and not Number.Rational
                    || node is Number.Complex { RealPart: not Number.Rational } or Number.Complex { ImaginaryPart: not Number.Rational });

            static Entity EqualitiesDecidedExactly(Entity condition)
                => condition.Replace(node => node is Equalsf(var left, var right)
                    && IsExactNumber(left) && IsExactNumber(right)
                    && (left - right).Evaled is Number.Rational difference
                        ? (difference.IsZero ? Boolean.True : Boolean.False)
                        : node);
        }

        /// <summary>
        /// Where a case with <paramref name="predicate"/> is not taken: where it is false, and where it has no value, as
        /// <c>1/x &gt; 0</c> has none at 0. The cases after it are read there too, so 0 is a root of
        /// <c>piecewise(1 provided 1/x &gt; 0, x)</c>. With <paramref name="real"/>, a name that is real there, its being
        /// real is not asked.
        /// https://github.com/asc-community/AngouriMath/issues/3176
        /// </summary>
        private static Entity IsPassedOver(Entity predicate, Variable? real)
        {
            var decided = predicate.DomainCondition;
            if (real is not null && decided != Boolean.True)
                // A quotient of polynomials in a real name is real where it has a value, which is a condition of its own.
                decided = decided.Replace(node => node is Inf(var member, SpecialSet.Reals)
                    && member.Nodes.All(part => part is Number.Rational or Sumf or Minusf or Mulf or Divf or Powf(_, Number.Integer) || part == real)
                        ? Boolean.True : node).InnerSimplified;
            return decided == Boolean.True ? !predicate : !predicate | !decided;
        }

        /// <summary>
        /// The solutions of the case at <paramref name="index"/> that are values of the piecewise: where its condition holds
        /// and those before it are passed over.
        /// </summary>
        private static Set WhereTheCaseIsTaken(Set solutions, Piecewise piecewise, int index, Variable x)
        {
            var real = Functions.Boolean.Quantifiers.WithinReals(solutions) ? x : null;
            var taken = piecewise.Cases.Take(index).Aggregate((Entity)Boolean.True, (all, earlier) => all & IsPassedOver(earlier.Predicate, real));
            return FilterRoots(solutions, piecewise.Cases.ElementAt(index).Predicate & taken, x);
        }

        internal static Set SolvePiecewise(Piecewise piecewise, Variable x, Func<Entity, Variable, Set> solve)
        {
            var res = new List<Set>();
            foreach (var c in piecewise.Cases)
                res.Add(WhereTheCaseIsTaken(solve(c.Expression, x), piecewise, res.Count, x));
            return res.Unite();
        }

        /// <summary>
        /// <see cref="SolvePiecewise"/> for a solver that may decline a case, which declines the
        /// whole: <see langword="null"/> where it declines any case.
        /// </summary>
        internal static Set? SolvePiecewiseOrNull(Piecewise piecewise, Variable x, Func<Entity, Variable, Set?> solve)
        {
            var res = new List<Set>();
            foreach (var c in piecewise.Cases)
            {
                if (solve(c.Expression, x) is not { } solved)
                    return null;
                res.Add(WhereTheCaseIsTaken(solved, piecewise, res.Count, x));
            }
            return res.Unite();
        }
    }
}