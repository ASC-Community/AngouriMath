//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using AngouriMath.Core.Sets;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    /// <summary>
    /// The parameters a solve brings into its answer -- <c>n_1</c> for a whole number of periods,
    /// <c>t_1</c> for an unknown nothing constrains, <c>r_1</c> for an argument -- each minted here
    /// with the set it ranges over, so that the set is said where the parameter is made and not
    /// read back from its name.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/212">#212</a>
    /// </summary>
    /// <remarks>
    /// <para>
    /// While a system is being solved a scope is open, and within it one name stands for one
    /// set: a name already minted for another set is passed over for the next free one, so a
    /// <c>t</c> from <c>floor(x) = 1</c>, which ranges over <c>[0, 1)</c>, and the <c>t</c> of
    /// an unknown left free are never both <c>t_1</c> in one answer.
    /// </para>
    /// <para>
    /// Outside a scope, as in the solve of one equation, minting is
    /// <see cref="Variable.CreateUnique"/> and nothing more. A scope is a thread-static pointer
    /// read once per parameter minted; the solve it covers is synchronous.
    /// </para>
    /// </remarks>
    internal sealed class SolutionParameters
    {
        [ThreadStatic] private static SolutionParameters? current;

        // Made at the first parameter minted, since most solves mint none and a scope is opened
        // for every one.
        private Dictionary<Variable, Set>? sets;

        /// <summary>The parameters minted in this scope, in the order they were.</summary>
        private List<Variable>? minted;

        /// <summary>
        /// How many of <see cref="minted"/> were there when the equation being solved now was
        /// begun: the ones after are its own, and no other root of a system mentions them.
        /// </summary>
        private int ownFrom;

        /// <summary>Whether <see cref="Bound"/> opened this scope for one equation, rather than a system's solve for its steps.</summary>
        private bool ofOneEquation;

        /// <summary>
        /// Whether the scope open is one equation's. A step of a system, whose names can be other unknowns that a later step
        /// gives a value, is solved in the system's, and with none open a parameter cannot be told from a name.
        /// </summary>
        internal static bool IsForOneEquation => current is { ofOneEquation: true };

        private SolutionParameters() { }

        /// <summary>
        /// The scope open on this thread, opening one where none is; <paramref name="opened"/>
        /// says whether this call opened it and so is the one to <see cref="Close"/> it.
        /// </summary>
        internal static SolutionParameters Open(out bool opened)
        {
            opened = current is null;
            return current ??= new SolutionParameters();
        }

        /// <summary>
        /// Whether what is being solved was asked over the reals, which a step of it that is solved over
        /// the complex numbers, as a replacement for ln(x) is, does not change.
        /// </summary>
        internal static bool AskedOverTheReals
            => MathS.Settings.Codomain.Value == Core.Domain.Real || current is { overTheReals: true };

        private readonly bool overTheReals = MathS.Settings.Codomain.Value == Core.Domain.Real;

        /// <summary>The scope open on this thread, or <see langword="null"/>.</summary>
        internal static SolutionParameters? Current => current;

        /// <summary>Closes the scope this thread has open.</summary>
        internal void Close() => current = null;

        /// <summary>
        /// The set <paramref name="parameter"/> was minted for in this scope, or
        /// <see langword="null"/> where it was not minted here.
        /// </summary>
        internal Set? SetOf(Variable parameter) => sets is not null && sets.TryGetValue(parameter, out var set) ? set : null;

        /// <summary>
        /// The set an unknown that nothing constrains ranges over: the reals where the solve
        /// is over the reals, and the complex numbers otherwise.
        /// </summary>
        internal static Set Free => MathS.Settings.Codomain.Value == Core.Domain.Real ? MathS.Sets.R : MathS.Sets.C;

        /// <summary>
        /// A parameter named <paramref name="prefix"/> with an index, not used in
        /// <paramref name="taken"/>, ranging over <paramref name="over"/>.
        /// </summary>
        internal static Variable Mint(Entity taken, string prefix, Set over)
        {
            var parameter = Variable.CreateUnique(taken, prefix);
            if (current is not { } scope)
                return parameter;
            var sets = scope.sets ??= new();
            while (sets.TryGetValue(parameter, out var other) && other != over)
            {
                taken += parameter;
                parameter = Variable.CreateUnique(taken, prefix);
            }
            if (!sets.ContainsKey(parameter))
                (scope.minted ??= new()).Add(parameter);
            sets[parameter] = over;
            return parameter;
        }

        /// <summary>
        /// The answer <paramref name="solve"/> gives to one equation, with each parameter it brings
        /// for a whole number bound by an indexed union, where no scope is open; as it is given
        /// inside a scope, where it is a step of a system's solve.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A family of roots is every value of its expression over the whole numbers, which is the
        /// indexed union <c>union({ pi/6 + 2 pi n, 5 pi/6 + 2 pi n }, n in ZZ)</c>. Written with a
        /// free <c>n_1</c> it was a finite set, which claims to be every root and lists an
        /// expression that is none of them, and nothing said what <c>n_1</c> ranges over: the
        /// union binds its name and decides membership, <c>4 pi in union({ 2 pi n }, n in ZZ)</c>
        /// being True. A system's rows are a matrix, whose entries cannot bind a name, so inside a
        /// system's scope the parameters stay free and are named with their sets there.
        /// https://github.com/asc-community/AngouriMath/issues/2319
        /// </para>
        /// <para>
        /// A parameter over a continuum, the <c>r_1</c> of <c>abs(x) = 2</c> or the <c>t_1</c> of
        /// <c>floor(x) = 1</c>, carries the set it ranges over as a condition on the root already,
        /// and is left as it is.
        /// </para>
        /// </remarks>
        internal static Set Bound<TQuestion>(TQuestion question, Func<TQuestion, Set> solve)
        {
            var scope = Open(out var opened);
            scope.ofOneEquation |= opened;
            var outer = scope.ownFrom;
            scope.ownFrom = scope.minted?.Count ?? 0;
            try
            {
                var answer = solve(question);
                return opened && scope.minted is { Count: > 0 } ? scope.BindWholeParameters(answer) : answer;
            }
            finally
            {
                scope.ownFrom = outer;
                if (opened)
                    scope.Close();
            }
        }

        /// <summary>
        /// Whether <paramref name="parameter"/> is a whole parameter the equation being solved now
        /// minted, so that its root may be cut to some of its members without another root of a
        /// system, which shares the parameters before it, losing the rows they were in.
        /// </summary>
        internal bool IsOwnWholeParameter(Variable parameter)
            => IsOwnParameter(parameter) && IsWhole(sets![parameter]);

        /// <summary>Whether <paramref name="parameter"/> is one the equation being solved now minted.</summary>
        private bool IsOwnParameter(Variable parameter)
            => minted is not null && minted.IndexOf(parameter) >= ownFrom;

        /// <summary>Whether <paramref name="parameter"/> is one over the reals or an interval of them that the equation being solved now minted.</summary>
        internal bool IsOwnRealParameter(Variable parameter)
            => IsOwnParameter(parameter) && IsOfTheReals(sets![parameter]);

        /// <summary>Whether <paramref name="name"/> is not a parameter minted in the scope open on this thread, and so the caller's.</summary>
        internal static bool IsNoParameter(Variable name) => current?.SetOf(name) is null;

        /// <summary>Whether <paramref name="set"/> is the whole numbers or a part of them this class writes.</summary>
        private static bool IsWhole(Set set)
            => set == MathS.Sets.Z || set is SetMinusf(var from, _) && from == MathS.Sets.Z || set is Intersectionf(var of, _) && of == MathS.Sets.Z;

        /// <summary>
        /// The rows of <paramref name="solved"/>, each entry with a parameter that is not every whole number provided what says
        /// so: <c>sin(x) ln(x) = 0</c>, <c>y = x</c> has the row <c>2 pi n</c> provided <c>not n = 0</c>. A row binds no name, so
        /// with nothing said it was read as one for every whole number.
        /// https://github.com/asc-community/AngouriMath/issues/3109
        /// </summary>
        internal Matrix WithWhatIsLeftOut(Matrix solved)
        {
            if (minted is null || !minted.Any(parameter => IsWhole(sets![parameter])))
                return solved;
            var changed = false;
            var rows = Enumerable.Range(0, solved.RowCount).Select(row =>
            {
                var entries = Enumerable.Range(0, solved.ColumnCount).Select(column => solved[row, column]).ToList();
                // The entries are one solution, so a whole number at which one of them has no value is left out of each.
                var ranges = new Dictionary<Variable, Set>();
                var apart = new List<Entity>();
                foreach (var entry in entries)
                {
                    var parameters = WholeParametersOf(entry);
                    apart.AddRange(WithoutTheMembersWithNoValue(entry, parameters, DivisorsIn(entry, parameters), ranges));
                }
                return entries.Select(entry =>
                {
                    var (value, condition) = entry is Providedf(var expression, var predicate) ? (expression, predicate) : (entry, null);
                    var parameters = WholeParametersOf(value);
                    foreach (var part in parameters.SelectMany(parameter => WhatIsLeftOut(parameter, ranges[parameter]))
                                                   .Concat(apart.Where(part => part.Vars.Any(parameters.Contains))))
                        condition = condition is null ? part : StatementSolver.Conjoined(condition, part);
                    if (condition is null || entry is Providedf(_, var already) && already == condition)
                        return entry;
                    changed = true;
                    return value.Provided(condition);
                }).ToList();
            }).ToList();
            return changed ? new MatrixBuilder(rows, solved.ColumnCount).ToMatrix() ?? solved : solved;

            static IEnumerable<Entity> WhatIsLeftOut(Variable parameter, Set over)
            {
                switch (over)
                {
                    case SetMinusf(_, FiniteSet points):
                        foreach (var point in points)
                            yield return !parameter.EqualTo(point);
                        break;
                    case Intersectionf(_, Interval(var low, var lowClosed, var high, var highClosed)):
                        if (low is Real { IsFinite: true })
                            yield return lowClosed ? MathS.GreaterOrEqualThan(parameter, low) : MathS.GreaterThan(parameter, low);
                        if (high is Real { IsFinite: true })
                            yield return highClosed ? MathS.LessOrEqualThan(parameter, high) : MathS.LessThan(parameter, high);
                        break;
                }
            }
        }

        /// <summary>
        /// The whole-number parameters minted in this scope, in the order they were, that
        /// <paramref name="root"/> mentions.
        /// </summary>
        private List<Variable> WholeParametersOf(Entity root)
        {
            var vars = root.Vars;
            return minted is null ? new() : minted.Where(parameter => IsWhole(sets![parameter]) && vars.Contains(parameter)).ToList();
        }

        /// <summary>
        /// <paramref name="answer"/> with each listed root that has whole parameters in it bound, and
        /// an intersection a family is now in simplified, where it meets a set of reals in its real
        /// members: <c>e ^ x = 2 and x in RR</c> is <c>{ ln(2) }</c>. The solve met
        /// <c>{ ln(2) + 2 pi i n_1 }</c> with the reals, which a root with a free parameter could not.
        /// </summary>
        private Set BindWholeParameters(Set answer)
            => (Set)answer.Replace(node => node switch
            {
                FiniteSet listed when listed.Any(root => WholeParametersOf(root).Count > 0) => Bind(listed),
                // sin(x + a sin(x)) = 1 is x + a sin(x) = pi/2 + 2 pi n for a whole n, which is left unsolved.
                ConditionalSet unsolved when WholeParametersOf(unsolved) is { Count: > 0 } parameters
                    && Renamed(unsolved, parameters) is var (named, indices) => Indexed((Set)named, indices),
                Intersectionf(Set left, Set right) when SetOperators.HasAFamily(left) || SetOperators.HasAFamily(right) => node.InnerSimplified,
                // Two pieces the intersection above made finite are one set.
                Unionf(FiniteSet, FiniteSet) => node.InnerSimplified,
                _ => node,
            });

        /// <summary>
        /// The numbers <c>k</c> other than 0 and <c>c</c> where <paramref name="value"/> is written
        /// <c>k n + c</c> in <paramref name="n"/>, read off its terms and their factors; otherwise
        /// <see langword="null"/>. Not by gathering a polynomial, which expands: the value of a power
        /// inverted inside a large equation is a large expression, and expanding it was most of what
        /// solving such an equation cost.
        /// </summary>
        internal static (Complex Slope, Complex Constant)? NumericLine(Entity value, Variable n)
        {
            Entity slope = Integer.Zero, constant = Integer.Zero;
            foreach (var term in Sumf.LinearChildren(value))
            {
                if (!term.ContainsNode(n))
                {
                    constant += term;
                    continue;
                }
                Entity coefficient = Integer.One;
                var occurrences = 0;
                foreach (var factor in Mulf.LinearChildren(term))
                    if (factor == n)
                        occurrences++;
                    else if (factor.ContainsNode(n))
                        return null;
                    else
                        coefficient *= factor;
                if (occurrences != 1)
                    return null;
                slope += coefficient;
            }
            return slope.Evaled is Complex { IsZero: false } k && constant.Evaled is Complex c ? (k, c) : null;
        }

        /// <summary><paramref name="expression"/> with each of its whole parameters under the first name for an index it has no other use for.</summary>
        private (Entity Named, List<(Variable Name, Set Over)> Indices) Renamed(Entity expression, List<Variable> parameters)
        {
            // A set binds a name, which its own list of names leaves out. A root can be thousands of nodes, and its list is kept.
            var names = expression is Set ? expression.Nodes.OfType<Variable>() : expression.Vars;
            var others = new HashSet<Variable>(names.Where(name => !parameters.Contains(name)));
            var indices = new List<(Variable Name, Set Over)>();
            // All at once: a root can be thousands of nodes, and each substitution copies it.
            var renaming = new Dictionary<Variable, Entity>();
            foreach (var parameter in parameters)
            {
                var name = IndexNames.Select(MathS.Var).FirstOrDefault(candidate => !others.Contains(candidate)) ?? parameter;
                others.Add(name);
                renaming[parameter] = name;
                indices.Add((name, sets![parameter]));
            }
            return (expression.Substitute(renaming), indices);
        }

        private static Set Indexed(Set family, List<(Variable Name, Set Over)> indices)
        {
            for (var level = indices.Count - 1; level >= 0; level--)
                family = new IndexedUnionf(indices[level].Name, indices[level].Over, family);
            return family;
        }

        /// <summary>
        /// <paramref name="listed"/> as the roots with no whole parameter, united with one indexed
        /// union for the roots that bind the same names over the same sets: one level for each
        /// parameter, the first minted outermost, since the ones after it were minted for a value
        /// that it is already in. Each parameter is renamed to the first of <c>n</c>, <c>m</c>,
        /// <c>k</c>, <c>j</c> that the root has no other use for.
        /// </summary>
        private Set Bind(FiniteSet listed)
        {
            var plain = new List<Entity>();
            var families = new List<(List<(Variable Name, Set Over)> Indices, List<Entity> Roots)>();
            foreach (var root in listed)
            {
                var parameters = WholeParametersOf(root);
                if (parameters.Count == 0)
                {
                    plain.Add(root);
                    continue;
                }
                var kept = root;
                Dictionary<Variable, Set>? ranges = null;
                if (DivisorsIn(root, parameters) is { } divisors)
                {
                    ranges = new();
                    foreach (var apart in WithoutTheMembersWithNoValue(root, parameters, divisors, ranges))
                        kept = kept is Providedf(var value, var condition)
                            ? value.Provided(StatementSolver.Conjoined(condition, apart)) : kept.Provided(apart);
                }
                var (named, indices) = Renamed(kept, parameters);
                if (ranges is not null)
                    indices = indices.Select((index, at) => (index.Name, ranges[parameters[at]])).ToList();
                if (families.FindIndex(family => family.Indices.SequenceEqual(indices)) is var at and >= 0)
                    families[at].Roots.Add(named);
                else
                    families.Add((indices, new List<Entity> { named }));
            }
            Set? answer = plain.Count > 0 ? new FiniteSet(plain) : null;
            foreach (var (indices, roots) in families)
            {
                var family = Indexed(new FiniteSet(roots), indices);
                answer = answer is null ? family : new Unionf(answer, family);
            }
            return answer ?? listed;
        }

        /// <summary>
        /// Puts in <paramref name="ranges"/> what each of <paramref name="parameters"/> ranges over without the whole numbers
        /// at which <paramref name="root"/> has no finite value, and gives the conditions, each that a divisor is not 0, for
        /// the members without one that no range of a single parameter leaves out.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A root is a number, so a family has no member where a divisor in it, or what a logarithm in it is of, is 0 and the
        /// value is infinite or none: <c>cos(x / x^2) = 1</c> is <c>1/x = 2 pi n</c>, which has the root <c>1 / (2 pi n)</c> for
        /// every whole <c>n</c> but 0. That <c>x = 0</c> is a pole of the equation does not show it, since the member at 0 is
        /// no pole met but no number. An inner divisor can be 0 at a member that has a value, as in
        /// <c>1 / (1 / (2 pi n) + 1)</c>, so the whole root is read at each whole number found.
        /// </para>
        /// <para>
        /// What is left out is what has no value whatever a name of the caller's is, as <c>a / (2 pi n)</c> has none at 0, and the
        /// name is put at a positive number, as in <see cref="AwayFromPoles"/>, to read it. Where the name decides, as in
        /// <c>1 / (a + 2 pi n)</c>, the single values of it are not written.
        /// </para>
        /// <para>
        /// A divisor that is a line in a parameter is 0 at one number, which is read off it, and one that holds the parameter
        /// once is inverted. Any other is asked at the whole numbers nearest 0 only.
        /// </para>
        /// </remarks>
        private List<Entity> WithoutTheMembersWithNoValue(Entity root, List<Variable> parameters, List<Entity>? divisors, Dictionary<Variable, Set> ranges)
        {
            foreach (var parameter in parameters)
                if (!ranges.ContainsKey(parameter))
                    ranges[parameter] = sets![parameter];
            var apart = new List<Entity>();
            if (divisors is null)
                return apart;
            var value = root is Providedf(var expression, _) ? expression : root;

            var names = new Dictionary<Variable, Entity>();
            foreach (var name in value.Vars)
                if (!parameters.Contains(name))
                    names[name] = ForAName(names.Count);
            static bool IsZero(Entity of) => of.Evaled is Complex { IsFinite: true } number && IsTiny(number.RealPart.EDecimal) && IsTiny(number.ImaginaryPart.EDecimal);
            static bool HasNoValue(Entity at) => at.Evaled is Complex { IsFinite: false };

            var read = names.Count == 0 ? value : value.Substitute(names);
            foreach (var parameter in parameters)
            {
                var others = parameters.Where(other => other != parameter).ToDictionary(static other => other, static _ => (Entity)Integer.One);
                foreach (var divisor in divisors)
                {
                    if (!divisor.ContainsNode(parameter) || others.Keys.Any(divisor.ContainsNode))
                        continue;
                    IEnumerable<Integer> candidates = Nearest;
                    if (NumericLine(divisor, parameter) is var (slope, constant))
                    {
                        if (WholeNear(Divide(Subtract((EDecimal.Zero, EDecimal.Zero), Parts(constant)), Parts(slope))) is not { } only)
                            continue;
                        candidates = new[] { Integer.Create(only) };
                    }
                    // 1 / (pi + 2 pi n) - 1/7, which holds the parameter once, is undone step by step.
                    else if (divisor.Nodes.Count(node => node == parameter) == 1)
                        candidates = Nearest.Concat((divisor.Invert(Integer.Zero, parameter) ?? Enumerable.Empty<Entity>())
                            .Select(at => at.Evaled is Complex { IsFinite: true } number && WholeNear(Parts(number)) is { } whole ? Integer.Create(whole) : null)
                            .OfType<Integer>()).Distinct();
                    foreach (var candidate in candidates)
                        if (ranges[parameter].TryContains(candidate, out var contains) && contains
                            && IsZero(divisor.Substitute(parameter, candidate))
                            && HasNoValue((others.Count == 0 ? read : read.Substitute(others)).Substitute(parameter, candidate)))
                            ranges[parameter] = ranges[parameter] is SetMinusf(var whole, FiniteSet points)
                                ? new SetMinusf(whole, new FiniteSet(points.Append(candidate)))
                                : new SetMinusf(ranges[parameter], new FiniteSet(new Entity[] { candidate }));
                }
            }
            if (parameters.Count == 1)
                return apart;
            // 1 / (ln(m) + 2 pi i n) has no value at m = 1, n = 0 alone, which is no range of m or of n.
            foreach (var divisor in divisors)
                if (parameters.Where(divisor.ContainsNode).ToList() is { Count: > 1 } together && MembersNear(together, ranges).Any(member =>
                        IsZero(divisor.Substitute(member)) && HasNoValue(read.Substitute(member) is var there && parameters.Except(together).ToList() is { Count: > 0 } rest
                            ? there.Substitute(rest.ToDictionary(static other => other, static _ => (Entity)Integer.One)) : there)))
                    apart.Add(!divisor.EqualTo(Integer.Zero));
            return apart;
        }

        /// <summary>
        /// The divisors in <paramref name="root"/>, and what the logarithms in it are of, that one of <paramref name="parameters"/> is in and no other name,
        /// taken apart into factors. <see langword="null"/> where there are none, as in most families: <c>arcsin(a) + 2 pi n</c> leaves nothing out.
        /// </summary>
        private static List<Entity>? DivisorsIn(Entity root, List<Variable> parameters)
        {
            List<Entity>? divisors = null;
            if (parameters.Count > 0)
                AddDivisors(root is Providedf(var value, _) ? value : root, parameters, ref divisors);
            return divisors;

            // A root can be thousands of nodes beside its parameter, so only what holds one is read.
            static void AddDivisors(Entity node, List<Variable> parameters, ref List<Entity>? divisors)
            {
                if (node is Variable || !HoldsAParameter(node, parameters))
                    return;
                if ((node switch
                    {
                        Divf(_, var divisor) => divisor,
                        Powf(var @base, Real { IsNegative: true }) => @base,
                        Logf(_, var antilogarithm) => antilogarithm,
                        _ => null,
                    }) is { } zero)
                    AddFactors(zero, parameters, ref divisors);
                var children = node.DirectChildren;
                for (var i = 0; i < children.Count; i++)
                    AddDivisors(children[i], parameters, ref divisors);
            }

            static bool HoldsAParameter(Entity node, List<Variable> parameters)
            {
                foreach (var parameter in parameters)
                    if (node.ContainsNode(parameter))
                        return true;
                return false;
            }

            // The factors a divisor is 0 with, those without a name of the caller's: a (pi n) is 0 at n = 0 whatever a is, and where
            // a + 2 pi n is 0 is for a to say. A name can stand beside constants of thousands of nodes, which are not evaluated for it.
            static void AddFactors(Entity divisor, List<Variable> parameters, ref List<Entity>? divisors)
            {
                if (!HoldsAParameter(divisor, parameters))
                    return;
                switch (divisor)
                {
                    case Mulf(var one, var other):
                        AddFactors(one, parameters, ref divisors);
                        AddFactors(other, parameters, ref divisors);
                        break;
                    case Divf(var dividend, _):
                        AddFactors(dividend, parameters, ref divisors);
                        break;
                    case Powf(var @base, Real { IsPositive: true }):
                        AddFactors(@base, parameters, ref divisors);
                        break;
                    default:
                        foreach (var name in divisor.Vars)
                            if (!parameters.Contains(name))
                                return;
                        if ((divisors ??= new()).IndexOf(divisor) < 0)
                            divisors.Add(divisor);
                        break;
                }
            }
        }

        /// <summary>The members of <paramref name="parameters"/> at the whole numbers nearest 0 in their <paramref name="ranges"/>, each with each.</summary>
        private static IEnumerable<Dictionary<Variable, Entity>> MembersNear(List<Variable> parameters, Dictionary<Variable, Set> ranges)
        {
            IEnumerable<Dictionary<Variable, Entity>> members = new[] { new Dictionary<Variable, Entity>() };
            foreach (var parameter in parameters.Take(2))
            {
                var within = Nearest.Where(candidate => ranges[parameter].TryContains(candidate, out var contains) && contains).ToList();
                members = members.SelectMany(member => within.Select(candidate => new Dictionary<Variable, Entity>(member) { [parameter] = candidate })).ToList();
            }
            return members;
        }

        [ConstantField] private static readonly string[] IndexNames = { "n", "m", "k", "j" };

        /// <summary>
        /// <paramref name="root"/> at one member of its family: each symbol in it a whole
        /// parameter minted in the scope open, put at the whole number nearest 0 in its set, and each
        /// other name, which is the caller's, left; or <see langword="null"/> where one is a parameter
        /// over anything else, or no scope is open to tell. With
        /// <paramref name="angle"/>, a real parameter, the angle a modulus is inverted with, is
        /// put at <paramref name="angle"/>. With <paramref name="passing"/>, that many of the whole
        /// numbers nearest 0 are passed over first.
        /// </summary>
        internal static Entity? AtAMember(Entity root, Entity? angle = null, int passing = 0)
        {
            if (current is not { } scope)
                return null;
            foreach (var parameter in root.Vars.Distinct().ToList())
            {
                if (scope.SetOf(parameter) is not { } set)
                    continue;
                if (angle is not null && set == MathS.Sets.R)
                {
                    root = root.Substitute(parameter, angle);
                    continue;
                }
                if (!IsWhole(set))
                    return null;
                Entity? value = null;
                var passed = 0;
                foreach (var candidate in Nearest)
                    if (set.TryContains(candidate, out var contains) && contains && passed++ == passing)
                    {
                        value = candidate;
                        break;
                    }
                if (value is null)
                    return null;
                root = root.Substitute(parameter, value);
            }
            return root;
        }

        [ConstantField] private static readonly Integer[] Nearest = { 0, 1, -1, 2, -2 };

        /// <summary>
        /// The family <paramref name="root"/> without its members that are among
        /// <paramref name="poles"/>, as families whose members are all kept; <paramref name="root"/>
        /// alone where which members are poles is not decided.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The root is <c>a n + b</c> in a whole parameter <c>n</c> the equation being solved
        /// minted, over the whole numbers. A pole <c>p</c> is a member at <c>n = (p - b)/a</c> where
        /// that is a whole number. A family of poles <c>c k + d</c> meets it where
        /// <c>(a/c) n + (b - d)/c</c> is a whole number: with <c>a/c = p/q</c> in lowest terms that is
        /// one class of <c>n</c> modulo <c>q</c>, or none, and with <c>a/c</c> not rational it is one
        /// <c>n</c> at most, since two would make <c>a/c</c> a ratio of whole numbers. So
        /// <c>tan(x) cos(x) = 0</c> loses <c>pi/2 + 2 pi n</c>, every member of which is a pole of the
        /// tangent, <c>ln(x) sin(x) = 0</c> loses <c>2 pi n</c> at <c>n = 0</c> alone, and so does
        /// <c>cot(x) sin(pi x) = 0</c> lose <c>n</c>, whose members meet <c>pi k</c> at 0 only.
        /// </para>
        /// <para>
        /// A family of poles can run one way only: <c>gamma(u)</c> has no value at
        /// <c>u = -k</c> for <c>k &gt;= 0</c>. Where it meets a class of <c>n</c>, the members of the
        /// class from one of them on are poles, so <c>sin(pi x) gamma(x) = 0</c> keeps the whole numbers
        /// from 1 on.
        /// </para>
        /// <para>
        /// What is left is written over the classes modulo the least common multiple of the
        /// <c>q</c>s that are kept, each with a new parameter, over the whole numbers other than the
        /// single members dropped from it, or over the whole numbers on one side of the first pole.
        /// </para>
        /// <para>
        /// <c>a</c>, <c>b</c>, <c>c</c> and <c>d</c> can have the equation's own names in them:
        /// <c>sin(a x) ln(x) = 0</c> loses <c>2 pi n / a</c> at <c>n = 0</c>, which is 0 whatever
        /// <c>a</c> is. Each name is put at one number to read the ratios off, and
        /// <paramref name="whereItHasAValue"/> is asked of the member as it is written, so what is
        /// dropped is no root at any value of the names. A member that is a pole at single values of a
        /// name, as <c>2 pi / a</c> is one of <c>ln(x - 1)</c> at <c>a = 2 pi</c>, is kept.
        /// https://github.com/asc-community/AngouriMath/issues/3096
        /// </para>
        /// <para>
        /// The ratios are read off values to a hundred digits, a <c>q</c> up to
        /// <see cref="MostPoleClasses"/>, and the one meeting of a ratio that is not rational is
        /// looked for among <c>|n| &lt;=</c> <see cref="MostMeetingSearched"/>; a member is dropped only
        /// where <paramref name="whereItHasAValue"/> gives null for it, and a class or a run of one only where it
        /// does for two of its members, so a coincidence in the digits keeps a member rather than dropping
        /// one. A member it gives with a condition is taken out of the family and written beside it with that
        /// condition: <c>sin(x) x^b = 0</c> has the root 0 provided <c>Re(b) &gt; 0</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2852
        /// </para>
        /// <para>
        /// A root that is a power of a line, <c>s (a n + b)^r + t</c> with a rational <c>r</c>, is read the same way, a pole
        /// <c>p</c> being at <c>a n + b = ((p - t)/s)^(1/r)</c>, or at that times a root of unity: the root
        /// <c>sqrt(2 pi n)</c> of <c>sin(x^2)/x = 0</c> is met by the pole 0 at <c>n = 0</c>. A family of poles that is the same
        /// power of a line is one of lines there, and another is read off its members, by
        /// <see cref="MeetingsAlong"/>.
        /// </para>
        /// <para>
        /// A family that is of neither shape, or that the poles meet at members which are no class, run or few single ones, is
        /// provided the domain condition of <paramref name="equation"/> at it, where a member near 0 is a pole and
        /// another is not: judged by that one member it would be dropped whole.
        /// <c>sin(pi x^2) cot(pi x) = 0</c> is <c>sqrt(n)</c> provided the sine of <c>pi sqrt(n)</c> is not 0, that is, where
        /// <c>n</c> is no square.
        /// https://github.com/asc-community/AngouriMath/issues/3101
        /// </para>
        /// <para>
        /// A family of finitely many values is its values that are no poles; see <see cref="TheFewValuesOf"/>.
        /// </para>
        /// <para>
        /// A parameter over the reals or a part of them, the <c>t_1</c> of <c>floor(x) = 0</c>, is a name to the above, and
        /// what is left of the family is provided it is at none of the poles it passes through; see <see cref="WhereItIsAtNoPole"/>.
        /// </para>
        /// </remarks>
        internal static IReadOnlyList<Entity> AwayFromPoles(Entity root, IReadOnlyList<Entity> poles,
            Func<Entity, Entity?> whereItHasAValue, Entity equation, Variable x)
            => HasAParameter(root) ? TheFamilyAwayFromPoles(root, poles, whereItHasAValue, equation, x) : new[] { root };

        /// <summary>
        /// Whether a name in <paramref name="root"/> is a parameter minted in the scope open on this thread. A root through the
        /// equation's own names is no family, and is told from one before anything is allocated to read it as one.
        /// </summary>
        private static bool HasAParameter(Entity root)
        {
            if (current is not { sets.Count: > 0 } scope)
                return false;
            foreach (var name in root.Vars)
                if (scope.SetOf(name) is not null)
                    return true;
            return false;
        }

        /// <summary><see cref="AwayFromPoles"/>, of a root with a parameter in it.</summary>
        private static IReadOnlyList<Entity> TheFamilyAwayFromPoles(Entity root, IReadOnlyList<Entity> poles,
            Func<Entity, Entity?> whereItHasAValue, Entity equation, Variable x)
        {
            if (TheFewValuesOf(root)?.Select(whereItHasAValue).OfType<Entity>().ToList() is { } listed)
                return listed;
            var families = WithoutTheMembersAt(root, poles, whereItHasAValue)
                ?? new[] { WhereTheMembersAreNoPoles(root, whereItHasAValue, member => AnalyticalEquationSolver.ConditionAt(equation, x, member)) };
            return current is { } scope && root.Vars.Any(scope.IsOwnRealParameter)
                ? families.Select(family => WhereItIsAtNoPole(scope, family, whereItHasAValue, equation, x)).OfType<Entity>().ToList()
                : families;
        }

        /// <summary>
        /// Whether <paramref name="condition"/> is shown to fail with <paramref name="at"/> written for <paramref name="parameter"/>.
        /// </summary>
        private static bool LeavesOut(Entity condition, Variable parameter, Entity at)
        {
            return condition.Substitute(parameter, at).Evaled == Entity.Boolean.False || Fails(condition);

            bool Fails(Entity statement)
                => statement switch
                {
                    Andf(var left, var right) => Fails(left) || Fails(right),
                    Notf(Equalsf(var left, var right)) => IdenticalZero.Of((left - right).Substitute(parameter, at)) == IdenticalZero.Verdict.Yes,
                    _ => false,
                };
        }

        /// <summary>
        /// <paramref name="root"/>, a family through a parameter over the reals or a part of them, provided it is at none of the
        /// points where <paramref name="equation"/> has no value; <see langword="null"/> where it is one such point.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>floor(x) ln(x) = 0</c> has the family <c>t</c> for <c>0 &lt;= t &lt; 1</c>, and <c>ln(0)</c> has no value, so it is
        /// provided <c>not t = 0</c>. Each part of the equation's domain condition is asked for its poles, and one of them is
        /// added where the family passes through a pole:
        /// </para>
        /// <list type="bullet">
        /// <item>a line in <c>t</c> does at <c>t = (p - b)/a</c>, where that is in the set <c>t</c> ranges over, which is what is
        /// written: <c>not t = 1/2</c> for <c>floor(x) tan(pi x) = 0</c>. A <c>t</c> with a name in it is, unless it is shown
        /// outside that set.</item>
        /// <item>a circle <c>b + q e^(i t)</c>, a modulus inverted, does where <c>|p - b| = |q|</c>;</item>
        /// <item>another is inverted at the pole, and the <c>t</c> put back.</item>
        /// </list>
        /// <para>
        /// For the last two, and for a family with a whole parameter as well or a pole that is met many times over, the part itself is
        /// written at the family, as it is for a divisor: <c>not e^(i r) - 1 = 0</c>. There each of the equation's names is put
        /// at a few numbers of either sign, and each whole parameter at a few, so a family that passes through a pole at single
        /// values of a name is left as it is, as one over the whole numbers is, and so is one that does further out.
        /// https://github.com/asc-community/AngouriMath/issues/3109
        /// </para>
        /// </remarks>
        private static Entity? WhereItIsAtNoPole(SolutionParameters scope, Entity root, Func<Entity, Entity?> whereItHasAValue, Entity equation, Variable x)
        {
            var (value, condition) = root is Providedf(var expression, var predicate) ? (expression, predicate) : (root, (Entity?)null);
            var parameters = value.Vars.Where(name => scope.SetOf(name) is not null).Distinct().ToList();
            // The parameter is in the condition alone: abs(x) = 0 is 0 provided r_1 in RR.
            if (parameters.Count == 0)
                return whereItHasAValue(value) switch
                {
                    null => null,
                    Providedf(_, var where) when value is not Providedf => value.Provided(condition is null ? where : StatementSolver.Conjoined(condition, where)),
                    _ => root,
                };
            var reals = parameters.Where(scope.IsOwnRealParameter).ToList();
            var wholes = parameters.Where(scope.IsOwnWholeParameter).ToList();
            if (reals.Count is 0 or > 2 || wholes.Count > MostParametersTried || reals.Count + wholes.Count != parameters.Count)
                return root;
            var t = reals[0];
            var over = scope.SetOf(t)!;
            // The value as slope t + constant.
            var slope = reals.Count == 1 && wholes.Count == 0 && value.Differentiate(t).InnerSimplified is var derivative && !derivative.ContainsNode(t) ? derivative : null;
            var constant = value.Substitute(t, Integer.Zero).InnerSimplified;
            var added = condition;
            // Whether the part being read is written at the family, and not the t.
            var isWritten = false;
            foreach (var part in AnalyticalEquationSolver.PartsOfTheDomainCondition(equation, x))
            {
                var there = part.Substitute(x, value).InnerSimplified;
                if (there == Entity.Boolean.True || added is not null && StatementSolver.HasTheConjunct(added, there))
                    continue;
                var points = new List<Entity>();
                isWritten = false;
                foreach (var pole in AnalyticalEquationSolver.PolesOf(equation, part, x))
                {
                    if (pole.Vars.Any(name => scope.SetOf(name) is { } set && !IsWhole(set)))
                        isWritten = FailsSomewhere(there);
                    else if (slope is not null && PointsOnTheLine(pole) is { } met)
                        points.AddRange(met.Where(point => !points.Contains(point)));
                    else
                        isWritten |= PassesThrough(pole);
                    if (isWritten)
                        break;
                }
                if (isWritten || points.Count > MostPointsWritten)
                    added = added is null ? there : StatementSolver.Conjoined(added, there);
                else
                    foreach (var point in points)
                        if (added is null || !LeavesOut(added, t, point))
                        {
                            var apart = !t.EqualTo(point);
                            added = added is null ? apart : added & apart;
                        }
            }
            return ReferenceEquals(added, condition) ? root : value.Provided(added!);

            // The t at which the line is at the pole, none where the part is to be written, or null where that is not decided.
            IReadOnlyList<Entity>? PointsOnTheLine(Entity pole)
            {
                var own = pole.Vars.Where(name => scope.SetOf(name) is not null).Distinct().ToList();
                // Inverted where that is one division, since a slope of 1 / a is divided by with a condition on a.
                var at = value.Nodes.Count(node => node == t) == 1 && value.Invert(pole, t)?.ToList() is { Count: 1 } preimages
                    ? preimages[0].InnerSimplified : ((pole - constant) / slope!).InnerSimplified;
                if (at is Providedf(var unconditioned, _))
                    at = unconditioned;
                if (own.Count == 0)
                    return AtOne(pole, at);
                // For a pole that moves along the reals with a name, the t are in the set for a range of it.
                if (own.Count == 1 && at.Vars.Any(name => name != own[0]) && Line(at, own[0]) is null)
                {
                    isWritten = true;
                    return Array.Empty<Entity>();
                }
                if (own.Count != 1 || !scope.IsOwnWholeParameter(own[0]) || at.Vars.Any(name => name != own[0]) || WholeRange(scope.SetOf(own[0])!) is not var (low, high)
                    || Line(at, own[0]) is not var (step, start))
                    return null;
                EDecimal first, last;
                if (!IsTiny(Parts(step).Im))
                    first = last = Parts(start).Im.Negate().Divide(Parts(step).Im, Context);
                else if (!IsTiny(Parts(start).Im))
                    return Array.Empty<Entity>();
                else if (over is Interval { Left: var left, Right: var right } && left.Evaled is Real { IsFinite: true } lowest && right.Evaled is Real { IsFinite: true } highest)
                {
                    first = lowest.EDecimal.Subtract(Parts(start).Re, Context).Divide(Parts(step).Re, Context);
                    last = highest.EDecimal.Subtract(Parts(start).Re, Context).Divide(Parts(step).Re, Context);
                    if (first.CompareTo(last) > 0)
                        (first, last) = (last, first);
                }
                else
                    return null;
                if (last.Subtract(first, Context).CompareTo(EDecimal.FromInt32(MostPointsWritten + 2)) > 0 || first.Abs().CompareTo(EDecimal.FromInt32(int.MaxValue / 2)) > 0)
                    return null;
                var found = new List<Entity>();
                for (var index = first.ToEInteger().Subtract(EInteger.One); index.CompareTo(last.ToEInteger().Add(EInteger.One)) <= 0; index = index.Add(EInteger.One))
                    if ((low is null || index.CompareTo(low) >= 0) && (high is null || index.CompareTo(high) <= 0))
                    {
                        var one = Integer.Create(index);
                        if (AtOne(pole.Substitute(own[0], one).InnerSimplified, at.Substitute(own[0], one).InnerSimplified) is not { } met)
                            return null;
                        found.AddRange(met);
                    }
                return found;
            }

            IReadOnlyList<Entity>? AtOne(Entity pole, Entity at)
            {
                if (at is not Rational && at.Simplify() is var shorter and not Providedf)
                    at = shorter;
                if (at.Vars.Any() ? over is Interval { Left: var left, Right: var right }
                        && (left is Real { IsFinite: true } && SignAgainst(at, left) is Sign.Negative || right is Real { IsFinite: true } && SignAgainst(at, right) is Sign.Positive)
                    : at.Evaled is not Complex { IsFinite: true } || IsShownNotReal(at) || IsIn(at, over) is false)
                    return Array.Empty<Entity>();
                return whereItHasAValue(pole) switch
                {
                    null when pole is not Providedf => new[] { at },
                    null or Providedf => WrittenOut(),
                    _ => Array.Empty<Entity>(),
                };

                // The pole is one under a condition, which the part of the domain condition says and t = at does not.
                IReadOnlyList<Entity> WrittenOut()
                {
                    isWritten = true;
                    return Array.Empty<Entity>();
                }
            }

            // Whether a statement about the family is false at one of a few members, for poles that are a family through a real
            // parameter themselves, and so are met along a part of this one: abs(x) = 1 beside ln(floor(x)).
            bool FailsSomewhere(Entity statement)
                => MembersTried.Any(at => AtWholeNumbers(reals.Aggregate(statement, (written, name) => written.Substitute(name, WithinItsSet(at, scope.SetOf(name)!))), Nearest.Length)
                    .Any(member => member.Evaled == Entity.Boolean.False));

            static Entity WithinItsSet(Rational at, Set set)
                => set is not Interval { Left: var left, Right: var right } ? 8 * at - 4
                   : right.Evaled is Real { IsFinite: true } ? left + at * (right - left) : left + 8 * at;

            bool PassesThrough(Entity pole)
            {
                var bare = pole is Providedf(var unconditioned, _) ? unconditioned : pole;
                var names = value.Vars.Concat(bare.Vars).Where(name => scope.SetOf(name) is null).Distinct().ToList();
                foreach (var scale in names.Count == 0 ? new[] { Integer.One } : ScalesTried)
                {
                    Entity AtNumbers(Entity expression)
                        => names.Aggregate(expression, (written, name) => written.Substitute(name, scale * ForAName(names.IndexOf(name))));
                    var points = AtWholeNumbers(AtNumbers(bare), MostPolesTried).Select(point => point.Evaled).OfType<Complex>().Where(point => point.IsFinite).ToList();
                    foreach (var family in AtWholeNumbers(AtNumbers(value), Nearest.Length))
                        if (points.Any(point => IsMetBy(family, point)))
                            return true;
                }
                return false;
            }

            // The expression with each whole parameter in it at the few numbers of its set nearest 0; none where another is in it.
            IEnumerable<Entity> AtWholeNumbers(Entity expression, int most)
            {
                var members = new List<Entity> { expression };
                foreach (var parameter in expression.Vars.Distinct().ToList())
                {
                    if (reals.Contains(parameter))
                        continue;
                    if (scope.SetOf(parameter) is not { } set || !IsWhole(set))
                        return Array.Empty<Entity>();
                    var tried = Enumerable.Range(0, most).Select(place => (Integer)(place % 2 == 0 ? -place / 2 : (place + 1) / 2))
                        .Where(index => set.TryContains(index, out var contains) && contains).ToList();
                    members = members.SelectMany(member => tried.Select(index => member.Substitute(parameter, index))).ToList();
                }
                return members;
            }

            bool IsMetBy(Entity family, Complex point)
            {
                // Both parameters of a square: t + i s is at one point for one t and one s.
                if (reals.Count == 2)
                {
                    var origin = family.Substitute(reals[0], Integer.Zero).Substitute(reals[1], Integer.Zero).Evaled;
                    if (family.Differentiate(reals[0]).Evaled is not Complex { IsFinite: true } u || family.Differentiate(reals[1]).Evaled is not Complex { IsFinite: true } v
                        || origin is not Complex { IsFinite: true } from)
                        return false;
                    var (to, one, two) = (Subtract(Parts(point), Parts(from)), Parts(u), Parts(v));
                    EDecimal Cross((EDecimal Re, EDecimal Im) p, (EDecimal Re, EDecimal Im) q) => p.Re.Multiply(q.Im, Context).Subtract(p.Im.Multiply(q.Re, Context), Context);
                    var area = Cross(one, two);
                    return !IsTiny(area) && IsNear(Cross(to, two).Divide(area, Context), scope.SetOf(reals[0])!) && IsNear(Cross(one, to).Divide(area, Context), scope.SetOf(reals[1])!);
                }
                // At one of the whole parameters it can be a point: 2 pi n e^(i r) is 0 at n = 0.
                if (family.InnerSimplified is var simplified && !simplified.ContainsNode(t))
                    return simplified.Evaled is Complex { IsFinite: true } only && Subtract(Parts(only), Parts(point)) is var (dx, dy) && IsTiny(dx) && IsTiny(dy);
                var turn = MathS.e.Pow(MathS.i * t);
                if (over == MathS.Sets.R && family.Nodes.Contains(turn))
                {
                    var w = Variable.CreateUnique(family, "w");
                    var line = family.Replace(node => node == turn ? w : node);
                    if (!line.ContainsNode(t) && Line(line, w) is var (radius, centre))
                        return (MathS.Abs(point - centre) - MathS.Abs(radius)).Evaled is Real gap && IsTiny(gap.EDecimal);
                }
                if (family.Nodes.Count(node => node == t) != 1 || family.Invert(point, t) is not { } preimages)
                    return false;
                foreach (var preimage in preimages)
                    foreach (var at in AtWholeNumbers(preimage is Providedf(var bare, _) ? bare : preimage, Nearest.Length))
                        if (!at.Vars.Any() && at.Evaled is Complex { IsFinite: true } number && IsTiny(Parts(number).Im) && IsNear(Parts(number).Re, over)
                            && family.Substitute(t, at).Evaled is Complex { IsFinite: true } back && Subtract(Parts(back), Parts(point)) is var (re, im) && IsTiny(re) && IsTiny(im))
                            return true;
                return false;
            }

            // Whether a number read to a hundred digits is in the set, one within its rounding of an end being the end.
            static bool IsNear(EDecimal at, Set set)
            {
                if (set is not Interval { Left: var left, LeftClosed: var leftClosed, Right: var right, RightClosed: var rightClosed })
                    return true;
                return IsPast(left, leftClosed, 1) && IsPast(right, rightClosed, -1);

                bool IsPast(Entity end, bool closed, int side)
                    => end.Evaled is not Real { IsFinite: true, EDecimal: var bound }
                       || (IsTiny(at.Subtract(bound, Context)) ? closed : at.CompareTo(bound) * side > 0);
            }
        }

        /// <summary>How far through its set a real parameter is put, to ask whether a member there is a pole.</summary>
        [ConstantField] private static readonly Rational[] MembersTried = new[] { 1, 3, 5, 7, 9, 11, 13, 15 }.Select(place => Rational.Create(place, 16)).ToArray();

        /// <summary>What the number that stands for a name is multiplied by, to ask whether a family is at a pole for a range of the name.</summary>
        [ConstantField] private static readonly Rational[] ScalesTried = { 1, -1, 8, -8, Rational.Create(1, 8), Rational.Create(-1, 8) };

        /// <summary>The most members of a family through a real parameter that are each left out by name.</summary>
        private const int MostPointsWritten = 2;

        /// <summary>The members of a family of poles nearest 0 that a family through a real parameter is compared with.</summary>
        private const int MostPolesTried = 9;


        /// <summary>
        /// The values of <paramref name="root"/>, a family through one whole parameter <c>n</c> that takes at most
        /// <see cref="MostValues"/>, or <see langword="null"/> where it is not shown to be one.
        /// </summary>
        /// <remarks>
        /// <c>n</c> is only in exponentials <c>b^(s n + c)</c> of a positive number <c>b</c> with <c>s ln(b) = 2 pi i r</c> for a
        /// rational <c>r</c>, each of which repeats after the denominator of <c>r</c>, and so does what is written of them:
        /// <c>e^(2 pi i n)</c> is 1, and <c>e^(2 pi i n / 2)</c> is 1 and -1. Left a family, the first was a root of
        /// <c>(e^(ln(x)) - 1) ln(x - 1) = 0</c>, which has no value at 1. The family's own condition can be on <c>n</c> and not
        /// repeat, as <c>-pi &lt; Im(2 pi i n) / 3 &lt;= pi</c>: then the values at the <c>n</c> it leaves are listed, where it bounds
        /// them. Where it does not, each value is listed for an <c>n</c> near 0 the condition is shown to hold at, and where one
        /// has none the family is left as it is.
        /// https://github.com/asc-community/AngouriMath/issues/3104
        /// </remarks>
        private static IReadOnlyList<Entity>? TheFewValuesOf(Entity root)
        {
            var (value, condition) = root is Providedf(var expression, var predicate) ? (expression, predicate) : (root, null);
            if (current is not { } scope
                || root.Vars.Where(name => scope.SetOf(name) is not null).Distinct().ToList() is not { Count: 1 } parameters
                || parameters[0] is not Variable n || !scope.IsOwnWholeParameter(n) || !value.ContainsNode(n))
                return null;
            var period = 1;
            if (!Repeats(value))
                return null;
            var over = scope.SetOf(n)!;
            var values = new Entity?[period];
            var onN = condition is not null && condition.ContainsNode(n) ? condition : null;
            // The n the condition leaves are listed where it bounds them, and otherwise one near 0 for each value.
            var bounded = onN is null ? null : WholeNumbersBetweenItsLines(onN, n);
            foreach (var index in bounded ?? Enumerable.Range(0, period).SelectMany(residue => Nearest.Select(turn => residue + period * turn.EInteger.ToInt32Checked())))
            {
                var residue = Mod(EInteger.FromInt32(index), period);
                if (values[residue] is not null || !over.TryContains(index, out var isIn) || !isIn)
                    continue;
                if (onN is not null)
                    switch (Holds(onN.Substitute(n, index)))
                    {
                        case false:
                            continue;
                        case null when bounded is null:
                            continue;
                        case null:
                            return null;
                    }
                var member = value.Substitute(n, index).InnerSimplified;
                values[residue] = condition is null || onN is not null ? member : member.Provided(condition);
            }
            return bounded is null && values.Any(static listed => listed is null) ? null : values.OfType<Entity>().ToList();

            // The end of -pi < u <= pi at which u is pi is not told from its other side by a value.
            static bool? Holds(Entity statement)
                => statement switch
                {
                    Andf(var left, var right) => (Holds(left), Holds(right)) switch
                    {
                        (false, _) or (_, false) => false,
                        (true, true) => true,
                        _ => null,
                    },
                    Lessf(var left, var right) when IsZero(left - right) => false,
                    LessOrEqualf(var left, var right) when IsZero(left - right) => true,
                    _ => statement.Evaled is Entity.Boolean decided ? (bool)decided : null,
                };

            static bool IsZero(Entity difference) => difference.InnerSimplified is Integer { IsZero: true };

            bool Repeats(Entity node)
            {
                if (!node.ContainsNode(n))
                    return true;
                if (node is not Powf(var @base, var exponent) || @base.ContainsNode(n))
                    return node != n && node.DirectChildren.All(Repeats);
                if (@base.Vars.Any() || @base.Evaled is not Real { IsFinite: true, IsPositive: true })
                    return false;
                var slope = exponent.Differentiate(n).InnerSimplified;
                if (slope.Vars.Any())
                    return false;
                var turns = slope * MathS.Ln(@base) / (2 * MathS.pi * MathS.i);
                if (turns.Evaled is not Rational { IsZero: false, ERational: var ratio } || RestsOnARounding(turns)
                    || ratio.ToLowestTerms().Denominator.CompareTo(MostValues) > 0)
                    return false;
                var q = ratio.ToLowestTerms().Denominator.ToInt32Checked();
                return (period = period / Gcd(period, q) * q) <= MostValues;
            }
        }

        /// <summary>
        /// The whole numbers <paramref name="n"/> can be under <paramref name="condition"/>, and one more on either side, where
        /// two of the orders it is made of hold a line in <paramref name="n"/> above one number and below another, as
        /// <c>-pi &lt; Im(2 pi i n) / 3</c> and <c>Im(2 pi i n) / 3 &lt;= pi</c> do; otherwise <see langword="null"/>.
        /// </summary>
        private static IEnumerable<int>? WholeNumbersBetweenItsLines(Entity condition, Variable n)
        {
            EDecimal? low = null, high = null;
            foreach (var conjunct in Conjuncts(condition))
                if (conjunct is Lessf or LessOrEqualf && conjunct.DirectChildren is var sides && sides.All(IsALine)
                    && (sides[1] - sides[0]) is var above
                    && above.Substitute(n, Integer.Zero).Evaled is Real { IsFinite: true, EDecimal: var at0 }
                    && above.Substitute(n, Integer.One).Evaled is Real { IsFinite: true, EDecimal: var at1 }
                    && at1.Subtract(at0, Context) is var slope && !IsTiny(slope))
                {
                    var bound = at0.Negate().Divide(slope, Context);
                    if (slope.Sign > 0)
                        low = low is null ? bound : EDecimal.Max(low, bound);
                    else
                        high = high is null ? bound : EDecimal.Min(high, bound);
                }
            if (low is null || high is null || low.Abs().CompareTo(EDecimal.FromInt32(MostBetween)) > 0 || high.Abs().CompareTo(EDecimal.FromInt32(MostBetween)) > 0)
                return null;
            var (first, last) = ((int)Math.Floor(low.ToDouble()) - 1, (int)Math.Ceiling(high.ToDouble()) + 1);
            return first > last ? Enumerable.Empty<int>() : Enumerable.Range(first, last - first + 1).OrderBy(Math.Abs);

            static IEnumerable<Entity> Conjuncts(Entity statement)
                => statement is Andf(var left, var right) ? Conjuncts(left).Concat(Conjuncts(right)) : new[] { statement };

            bool IsALine(Entity node)
                => !node.ContainsNode(n) || node switch
                {
                    Variable => true,
                    Sumf or Minusf or Ref or Imf => node.DirectChildren.All(IsALine),
                    Mulf(var left, var right) => IsALine(left) && IsALine(right) && !(left.ContainsNode(n) && right.ContainsNode(n)),
                    Divf(var dividend, var divisor) => IsALine(dividend) && !divisor.ContainsNode(n),
                    _ => false,
                };
        }

        /// <summary>How far from 0 <see cref="WholeNumbersBetweenItsLines"/> lists.</summary>
        private const int MostBetween = 24;

        /// <summary>The most values <see cref="TheFewValuesOf"/> lists.</summary>
        private const int MostValues = 12;

        /// <summary>
        /// <paramref name="root"/>, a family, provided the condition <paramref name="conditionAt"/> gives for it, where
        /// <paramref name="whereItHasAValue"/> says of a member with each parameter among the few whole numbers nearest 0 that it is
        /// a pole and of another that it is not; otherwise <paramref name="root"/>.
        /// https://github.com/asc-community/AngouriMath/issues/3101
        /// </summary>
        private static Entity WhereTheMembersAreNoPoles(Entity root, Func<Entity, Entity?> whereItHasAValue, Func<Entity, Entity?> conditionAt)
        {
            if (current is not { } scope)
                return root;
            var (value, condition) = root is Providedf(var expression, var predicate) ? (expression, predicate) : (root, null);
            var parameters = root.Vars.Where(name => scope.SetOf(name) is not null).Distinct().ToList();
            if (parameters.Count is 0 or > MostParametersTried || !parameters.All(scope.IsOwnWholeParameter) || conditionAt(value) is not { } there)
                return root;
            var members = new List<(Entity Value, Entity? Condition)> { (value, condition) };
            foreach (var parameter in parameters)
            {
                var over = scope.SetOf(parameter)!;
                var tried = Nearest.Where(index => over.TryContains(index, out var contains) && contains).ToList();
                members = members.SelectMany(member => tried.Select(index
                    => (member.Value.Substitute(parameter, index), member.Condition?.Substitute(parameter, index)))).ToList();
            }
            var (anyPole, anyRoot) = (false, false);
            foreach (var (member, leftOut) in members)
            {
                // One the family's condition leaves out, or that has no value itself, ln(2 pi n) at 0, says nothing.
                if (leftOut is not null && leftOut.Evaled == Entity.Boolean.False || member.Evaled is Complex { IsFinite: false })
                    continue;
                if (whereItHasAValue(member.Vars.Any() ? member.InnerSimplified : member) is null)
                    anyPole = true;
                else
                    anyRoot = true;
                if (anyPole && anyRoot)
                    return value.Provided(condition is null ? there : StatementSolver.Conjoined(condition, there));
            }
            return root;
        }

        private const int MostParametersTried = 2;

        /// <summary>
        /// What <see cref="AwayFromPoles"/> says of a family it reads, or <see langword="null"/> where it does not read it
        /// or cannot tell which of its members are poles.
        /// </summary>
        private static IReadOnlyList<Entity>? WithoutTheMembersAt(Entity root, IReadOnlyList<Entity> poles, Func<Entity, Entity?> whereItHasAValue)
        {
            var unchanged = new[] { root };
            // A root with a condition is read by its value; a member its condition leaves out is no
            // member, and not taken for a pole: sin(x)/x = 0 is 2 pi n provided not 2 pi n = 0.
            var (value, condition) = root is Providedf(var expression, var predicate) ? (expression, predicate) : (root, null);
            if (poles.Count == 0
                || current is not { } scope
                || root.Vars.Where(name => scope.SetOf(name) is not null && !scope.IsOwnRealParameter(name)).Distinct().ToList() is not { Count: 1 } parameters
                || parameters[0] is not Variable n
                || !scope.IsOwnWholeParameter(n)
                || scope.SetOf(n) != MathS.Sets.Z)
                return null;
            var names = new List<Variable>();
            // The root as a line in n, or as a power of one: a n + b is that line either way.
            var power = Line(AtANumber(value, n), n) is { } itself ? new PowerOfALine(Integer.One, Integer.Zero, ERational.One, value, itself) : PowerOf(value, n);
            if (power is null)
                return null;
            var (a, b) = power.Line;
            var isALine = power.IsALine;
            // Whether there are poles whose shape is not read.
            var unread = false;
            var classes = new List<(int Modulus, int Residue)>();
            // The members n = Residue modulo Modulus from From on, upwards or downwards, are poles.
            var runs = new List<(int Modulus, int Residue, EInteger From, bool Upwards)>();
            var points = new List<EInteger>();
            // The members with a value under a condition on the names alone, with that condition.
            var conditioned = new Dictionary<EInteger, Entity>();
            Entity MemberAt(EInteger index)
                => value.Substitute(n, Integer.Create(index)) is var member && member.Vars.Any() ? member.InnerSimplified : member;
            // Whether the root's condition leaves the member out: sin(a x)/x = 0 is 2 pi n / a provided not 2 pi n / a = 0.
            bool IsLeftOutAt(EInteger index)
                => condition is not null
                   && LeavesOut(condition, n, Integer.Create(index));
            bool IsPoleAt(EInteger index) => !IsLeftOutAt(index) && whereItHasAValue(MemberAt(index)) is null;
            bool IsPoleOrConditionedAt(EInteger index)
            {
                if (IsLeftOutAt(index))
                    return false;
                var member = MemberAt(index);
                switch (whereItHasAValue(member))
                {
                    case null:
                        return true;
                    case Providedf(var there, var where) when !(member is Providedf(_, var already) && already == where):
                        conditioned[index] = there.Provided(condition is null ? where : condition.Substitute(n, Integer.Create(index)) & where);
                        return true;
                    default:
                        return false;
                }
            }
            // An expression with each of the equation's names in it put at the number that stands for it.
            PowerOfALine? PowerOf(Entity expression, Variable parameter)
                => PowerIn(expression, parameter) is var (factor, shift, exponent, of) && Line(AtANumber(of, parameter), parameter) is { } line
                   ? new PowerOfALine(AtANumber(factor, parameter), AtANumber(shift, parameter), exponent, of, line) : null;
            Entity AtANumber(Entity expression, Variable parameter)
            {
                foreach (var name in expression.Vars.Distinct().ToList())
                    if (name != parameter && (scope.SetOf(name) is null || scope.IsOwnRealParameter(name)))
                    {
                        if (!names.Contains(name))
                            names.Add(name);
                        expression = expression.Substitute(name, ForAName(names.IndexOf(name)));
                    }
                return expression;
            }
            foreach (var pole in poles)
            {
                var poleVars = pole.Vars.Where(name => scope.SetOf(name) is not null).Distinct().ToList();
                if (poleVars.Count == 0)
                {
                    if (AtANumber(pole, n).Evaled is not Complex point)
                        continue;
                    foreach (var under in power.Under(point))
                        if (WholeNear(Divide(Subtract(Parts(under), Parts(b)), Parts(a))) is { } index && !points.Contains(index) && IsPoleOrConditionedAt(index))
                            points.Add(index);
                    continue;
                }
                if (poleVars.Count != 1 || poleVars[0] is not Variable k || scope.SetOf(k) is not { } over
                    || WholeRange(over) is not var (low, high))
                {
                    unread = true;
                    continue;
                }
                var poleValue = pole is Providedf(var bare, _) ? bare : pole;
                var poleLine = Line(AtANumber(poleValue, k), k);
                if (isALine && poleLine is { } sameShape)
                {
                    if (!Meet(sameShape, low, high))
                        return null;
                    continue;
                }
                var polePower = poleLine is { } straight ? new PowerOfALine(Integer.One, Integer.Zero, ERational.One, poleValue, straight) : PowerOf(poleValue, k);
                if (polePower is null)
                {
                    unread = true;
                    continue;
                }
                if (power.AlongTheSamePower(polePower) is { } lines)
                {
                    foreach (var line in lines)
                        if (!Meet(line, low, high))
                            return null;
                    continue;
                }
                if (MeetingsAlong(power, polePower, low, high, IsPoleAt) is not { } meetings)
                    return null;
                points.AddRange(meetings.Where(index => !points.Contains(index)));
            }
            // Takes the members that a family of poles c k + d meets, for the k from low to high, and says whether it could.
            bool Meet((Complex Slope, Complex Constant) line, EInteger? low, EInteger? high)
            {
                var (c, d) = line;
                bool Within(EInteger at) => (low is null || at.CompareTo(low) >= 0) && (high is null || at.CompareTo(high) <= 0);
                var ratio = Divide(Parts(a), Parts(c));
                var offset = Divide(Subtract(Parts(b), Parts(d)), Parts(c));
                if (!IsTiny(ratio.Im))
                {
                    // a n - c k = d - b in the real and the imaginary parts, two equations in n and k.
                    var (ar, ai) = Parts(a);
                    var (cr, ci) = Parts(c);
                    var (er, ei) = Subtract(Parts(d), Parts(b));
                    var determinant = cr.Multiply(ai, Context).Subtract(ar.Multiply(ci, Context), Context);
                    var atN = cr.Multiply(ei, Context).Subtract(ci.Multiply(er, Context), Context).Divide(determinant, Context);
                    var atK = ar.Multiply(ei, Context).Subtract(ai.Multiply(er, Context), Context).Divide(determinant, Context);
                    if (WholeNear((atN, EDecimal.Zero)) is { } index && WholeNear((atK, EDecimal.Zero)) is { } at && Within(at) && IsPoleAt(index))
                        points.Add(index);
                    return true;
                }
                // The k at n is (a/c) n + offset, which has to be whole, and real.
                if (!IsTiny(offset.Im))
                    return true;
                if (Fraction(ratio.Re) is not var (p, q))
                {
                    if (MeetingOnce(ratio.Re, offset.Re, Within, IsPoleAt, out var once) is not true)
                        return false;
                    if (once is { } index)
                        points.Add(index);
                    return true;
                }
                // (p/q) n + offset is whole only where offset q is.
                if (WholeNear((offset.Re.Multiply(EDecimal.FromInt32(q), Context), EDecimal.Zero)) is not { } scaled)
                    return true;
                // p n = -scaled modulo q, and p is a unit modulo q.
                var residue = Mod(scaled.Negate().Multiply(EInteger.FromInt32(Inverse(Mod(EInteger.FromInt32(p), q), q))), q);
                if (low is null && high is null)
                {
                    // The same power of the same number is one of two branches, by the sign of the line, so a power of one is
                    // asked on either side of 0: sqrt(u) is not at -sqrt(u), and the two are the same under the square.
                    var met = (isALine ? new[] { 0, 1 } : new[] { 0, 1, -1, -2 }).Count(turn => IsPoleAt(EInteger.FromInt32(residue + turn * q)));
                    if (met == 0 && !isALine)
                        return true;
                    if (met < (isALine ? 2 : 4))
                        return false;
                    classes.Add((q, residue));
                    return true;
                }
                if (low is not null && high is not null)
                    return false;
                // Along the class, n = residue + q t, k is p t + k0: at least low, or at most high, from
                // one t on, upwards where that bound and p have the same sense.
                if (WholeNear((ratio.Re.Multiply(EDecimal.FromInt32(residue), Context).Add(offset.Re, Context), EDecimal.Zero)) is not { } k0)
                    return false;
                var upwards = low is not null == p > 0;
                var span = (low ?? high)!.Subtract(k0);
                var from = EInteger.FromInt32(residue).Add(EInteger.FromInt32(q).Multiply(upwards ? CeilingOf(span, p) : FloorOf(span, p)));
                var step = EInteger.FromInt32(upwards ? q : -q);
                if (!IsPoleAt(from) || !IsPoleAt(from.Add(step)) || IsPoleAt(from.Subtract(step)) && !points.Contains(from.Subtract(step)))
                    return false;
                runs.Add((q, residue, from, upwards));
                return true;
            }
            if (classes.Count == 0 && runs.Count == 0 && points.Count == 0)
                return unread ? null : unchanged;
            var modulus = 1;
            foreach (var m in classes.Select(@class => @class.Modulus).Concat(runs.Select(run => run.Modulus)))
                if ((modulus = modulus / Gcd(modulus, m) * m) > MostPoleClasses)
                    return null;
            bool IsKept(int residue) => !classes.Any(@class => residue % @class.Modulus == @class.Residue);
            // The classes kept modulo the least modulus that tells them apart: n = 0 and 2 modulo 3
            // rather than 0, 2, 3 and 5 modulo 6, where two families of poles are pi + 2 pi k and 2 pi k.
            // A run splits its class from the others at its own modulus.
            var period = runs.Count > 0 ? modulus : Enumerable.Range(1, modulus).First(d => modulus % d == 0
                && Enumerable.Range(0, modulus).All(residue => IsKept(residue) == IsKept(residue % d)));
            var step0 = power.Of.Differentiate(n).InnerSimplified;
            var kept = new List<Entity>(conditioned.Where(member => !classes.Any(@class => Mod(member.Key, @class.Modulus) == @class.Residue)).Select(member => member.Value));
            for (var residue = 0; residue < period; residue++)
            {
                if (!IsKept(residue))
                    continue;
                // n = period m + residue; the runs of poles bound m from above or below.
                EInteger? lowest = null, highest = null;
                foreach (var run in runs.Where(run => residue % run.Modulus == run.Residue))
                {
                    var at = run.From.Subtract(EInteger.FromInt32(residue));
                    if (run.Upwards)
                        highest = Least(highest, CeilingOf(at, period).Subtract(EInteger.One));
                    else
                        lowest = Greatest(lowest, FloorOf(at, period).Add(EInteger.One));
                }
                var excluded = points
                    .Where(point => Mod(point, period) == residue)
                    .Select(point => point.Subtract(EInteger.FromInt32(residue)).Divide(EInteger.FromInt32(period)))
                    .Distinct()
                    .ToList();
                // A point at the end of what a run leaves moves the end.
                while (lowest is { } low && excluded.Contains(low))
                    lowest = low.Add(EInteger.One);
                while (highest is { } high && excluded.Contains(high))
                    highest = high.Subtract(EInteger.One);
                excluded.RemoveAll(point => lowest is { } low && point.CompareTo(low) < 0 || highest is { } high && point.CompareTo(high) > 0);
                if (lowest is { } bottom && highest is { } top && bottom.CompareTo(top) > 0)
                    continue;
                if (period == 1 && excluded.Count == 0 && lowest is null && highest is null)
                    return unchanged;
                Set over;
                if (lowest is null && highest is null)
                    over = excluded.Count == 0 ? MathS.Sets.Z : MathS.SetSubtraction(MathS.Sets.Z, new FiniteSet(excluded.Select(point => (Entity)Integer.Create(point))));
                else if (excluded.Count == 0)
                    over = MathS.Intersection(MathS.Sets.Z, MathS.Sets.Interval(
                        lowest is { } start ? Integer.Create(start) : Real.NegativeInfinity, lowest is not null,
                        highest is { } end ? Integer.Create(end) : Real.PositiveInfinity, highest is not null));
                else
                    return null;
                var parameter = Mint(root, n.SplitIndex() is var (prefix, _) ? prefix : n.Name, over);
                if (period == 1)
                {
                    kept.Add(root.Substitute(n, parameter));
                    continue;
                }
                // a (period m + residue) + b, written as the member at the residue and a step of period a.
                // Of a power of a line, that is the line.
                var line = power.Of.Substitute(n, Integer.Create(residue)).Simplify() + (period * step0).Simplify() * parameter;
                var member = isALine ? line : value.Substitute(power.Of, line);
                kept.Add(condition is null ? member : member.Provided(condition.Substitute(n, period * parameter + residue)));
            }
            return kept;
        }

        /// <summary>
        /// <c>Factor Of^Exponent + Shift</c>, where <c>Of</c> is the line <see cref="Line"/> in a whole parameter, each name in it
        /// at a number. https://github.com/asc-community/AngouriMath/issues/3101
        /// </summary>
        private sealed record PowerOfALine(Entity Factor, Entity Shift, ERational Exponent, Entity Of, (Complex Slope, Complex Constant) Line)
        {
            internal bool IsALine => Exponent.CompareTo(ERational.One) == 0;

            /// <summary>
            /// The numbers <c>u</c>, one of which <c>Of</c> is where the power is at <paramref name="point"/>: with
            /// <c>w = (point - Shift)/Factor</c> and the exponent <c>p/q</c>, <c>u^p = w^q</c>, so <c>u</c> is
            /// <c>w^(q/p)</c> times one of the <c>p</c> numbers <c>e^(2 pi i j q/p)</c>.
            /// </summary>
            internal IEnumerable<Complex> Under(Entity point)
            {
                if (IsALine)
                    return point.Evaled is Complex itself ? new[] { itself } : Array.Empty<Complex>();
                var inverse = Rational.Create(Exponent.Denominator, Exponent.Numerator);
                var power = MathS.Pow((point - Shift) / Factor, inverse);
                return Enumerable.Range(0, Exponent.Numerator.Abs().ToInt32Checked())
                    .Select(turn => (turn == 0 ? power : power * MathS.Pow(MathS.e, 2 * MathS.pi * MathS.i * turn * inverse)).Evaled)
                    .OfType<Complex>().Where(value => value.IsFinite);
            }

            /// <summary>
            /// The lines <paramref name="other"/>, the same power of a line and as far from 0, is under this power, or
            /// <see langword="null"/> where it is another power: <c>-sqrt(pi + 2 pi k)</c> is <c>pi + 2 pi k</c> under <c>sqrt</c>.
            /// </summary>
            internal IReadOnlyList<(Complex Slope, Complex Constant)>? AlongTheSamePower(PowerOfALine other)
            {
                if (IsALine || Exponent.CompareTo(other.Exponent) != 0 || (Shift - other.Shift).Evaled is not Complex { IsZero: true })
                    return null;
                return Under(Shift + other.Factor)
                    .Select(scale => ((other.Line.Slope * scale).Evaled, (other.Line.Constant * scale).Evaled) is (Complex slope, Complex constant)
                        ? (slope, constant) : ((Complex, Complex)?)null)
                    .OfType<(Complex, Complex)>().ToList();
            }

            /// <summary>The value at <paramref name="index"/>, and what a value is under the power, in doubles.</summary>
            internal System.Numerics.Complex At(int index)
                => InDouble(Factor) * System.Numerics.Complex.Pow(InDouble(Line.Slope) * index + InDouble(Line.Constant), Exponent.ToDouble()) + InDouble(Shift);

            internal IEnumerable<System.Numerics.Complex> Under(System.Numerics.Complex value)
            {
                var inverse = 1 / Exponent.ToDouble();
                var power = System.Numerics.Complex.Pow((value - InDouble(Shift)) / InDouble(Factor), inverse);
                return Enumerable.Range(0, Exponent.Numerator.Abs().ToInt32Checked())
                    .Select(turn => power * System.Numerics.Complex.Exp(new System.Numerics.Complex(0, 2 * Math.PI * turn * inverse)));
            }

            private static System.Numerics.Complex InDouble(Entity value)
                => value.Evaled is Complex number ? number.ToNumerics() : new(double.NaN, double.NaN);
        }

        /// <summary>
        /// <paramref name="value"/> as <c>factor of^exponent + shift</c> with the parameter <paramref name="n"/> in
        /// <c>of</c> alone, read through sums, products and quotients to the one power, or divisor, with it; otherwise
        /// <see langword="null"/>.
        /// </summary>
        private static (Entity Factor, Entity Shift, ERational Exponent, Entity Of)? PowerIn(Entity value, Variable n)
        {
            switch (value)
            {
                case Powf(var of, Rational { ERational: { IsZero: false } exponent }) when exponent.Numerator.Abs().CompareTo(MostPower) <= 0 && exponent.Denominator.CompareTo(MostPower) <= 0:
                    return (Integer.One, Integer.Zero, exponent, of);
                case Sumf(var left, var right) when !right.ContainsNode(n):
                    return PowerIn(left, n) is var (f, s, e, of1) ? (f, s + right, e, of1) : null;
                case Sumf(var left, var right) when !left.ContainsNode(n):
                    return PowerIn(right, n) is var (f2, s2, e2, of2) ? (f2, left + s2, e2, of2) : null;
                case Minusf(var left, var right) when !right.ContainsNode(n):
                    return PowerIn(left, n) is var (f3, s3, e3, of3) ? (f3, s3 - right, e3, of3) : null;
                case Minusf(var left, var right) when !left.ContainsNode(n):
                    return PowerIn(right, n) is var (f4, s4, e4, of4) ? (-f4, left - s4, e4, of4) : null;
                case Mulf(var left, var right) when !right.ContainsNode(n):
                    return PowerIn(left, n) is var (f5, s5, e5, of5) ? (f5 * right, s5 * right, e5, of5) : null;
                case Mulf(var left, var right) when !left.ContainsNode(n):
                    return PowerIn(right, n) is var (f6, s6, e6, of6) ? (left * f6, left * s6, e6, of6) : null;
                case Divf(var left, var right) when !right.ContainsNode(n):
                    return PowerIn(left, n) is var (f7, s7, e7, of7) ? (f7 / right, s7 / right, e7, of7) : null;
                case Divf(var left, var right) when !left.ContainsNode(n):
                    return (left, Integer.Zero, ERational.One.Negate(), right);
                default:
                    return null;
            }
        }

        [ConstantField] private static readonly EInteger MostPower = EInteger.FromInt32(12);

        /// <summary>
        /// The whole <c>n</c> at which <paramref name="root"/> is a member of <paramref name="poles"/>, another power of a
        /// line in <c>k</c>, from <paramref name="low"/> to <paramref name="high"/>, that <paramref name="isPoleAt"/>
        /// confirms; <see langword="null"/> where there may be more than are found.
        /// </summary>
        /// <remarks>
        /// With <c>root</c> a <c>q</c>-th root of a line and the poles a line, <c>n</c> is a polynomial in <c>k</c> of degree
        /// <c>q</c>. One that is whole at more than <c>q</c> whole <c>k</c> has rational coefficients, by interpolation, so
        /// where those are not rational there are <c>q</c> such <c>k</c> at most: <c>sqrt(2 pi n) = pi k</c> is
        /// <c>n = pi k^2 / 2</c>, at 0 only. Where they are, there is one for a class of <c>k</c> or there is none, but where the
        /// poles pass through the point the root starts from: <c>sqrt(n) = -k</c> for <c>k &gt;= 0</c> is at 0 only, though
        /// <c>n = k^2</c> is whole at each. As in <see cref="MeetingOnce"/>, the <c>k</c> are looked for among
        /// <c>|k| &lt;=</c> <see cref="MostMeetingSearched"/>.
        /// https://github.com/asc-community/AngouriMath/issues/3101
        /// </remarks>
        private static IReadOnlyList<EInteger>? MeetingsAlong(PowerOfALine root, PowerOfALine poles, EInteger? low, EInteger? high, Func<EInteger, bool> isPoleAt)
        {
            var (a, b) = (root.Line.Slope.ToNumerics(), root.Line.Constant.ToNumerics());
            IEnumerable<System.Numerics.Complex> IndicesAt(int k) => root.Under(poles.At(k)).Select(under => (under - b) / a);
            var degree = poles.IsALine && root.Exponent.Numerator.Abs().Equals(EInteger.One) && root.Exponent.Sign > 0 ? root.Exponent.Denominator.ToInt32Checked() : (int?)null;
            var isRational = degree is { } most && Enumerable.Range(0, most + 1).All(k => IndicesAt(k).All(IsNearAFraction));
            var found = new List<EInteger>();
            var (passed, refuted) = (0, 0);
            foreach (var k in Enumerable.Range(0, 2 * MostMeetingSearched + 1).Select(place => place % 2 == 0 ? place / 2 : -(place + 1) / 2))
            {
                if (low is not null && low.CompareTo(k) > 0 || high is not null && high.CompareTo(k) < 0)
                    continue;
                foreach (var index in IndicesAt(k))
                {
                    if (!(Math.Abs(index.Real) < 1e9 && Math.Abs(index.Imaginary) < 1e-6 && Math.Abs(index.Real - Math.Round(index.Real)) < 1e-6))
                        continue;
                    var whole = EInteger.FromInt64((long)Math.Round(index.Real));
                    if (found.Contains(whole))
                        continue;
                    if (isPoleAt(whole))
                        found.Add(whole);
                    else
                        refuted++;
                }
                if (found.Count > (isRational ? 1 : degree ?? 1))
                    return null;
                if (isRational && found.Count + refuted >= MostRefuted)
                    break;
            }
            return !isRational || found.Count == 0 || refuted >= MostRefuted - 1 ? found : null;

            static bool IsNearAFraction(System.Numerics.Complex value)
                => Math.Abs(value.Imaginary) < 1e-9
                   && Enumerable.Range(1, MostDenominator).Any(q => Math.Abs(value.Real * q - Math.Round(value.Real * q)) < 1e-9 * Math.Max(1, Math.Abs(value.Real * q)));
        }

        /// <summary>The members <see cref="MeetingsAlong"/> asks of a family whose indices are whole at a class.</summary>
        private const int MostRefuted = 6;

        private const int MostDenominator = 200;

        /// <summary>
        /// The one whole <c>n</c>, if any, with <c>|n| &lt;=</c> <see cref="MostMeetingSearched"/> at
        /// which <c>ratio n + offset</c> is a whole number <paramref name="within"/> takes and
        /// <paramref name="isPoleAt"/> confirms, for a ratio that is not a fraction
        /// <see cref="Fraction"/> reads; <see langword="false"/> where there are two, which makes the
        /// ratio a fraction after all, and one that meets the family again further on.
        /// </summary>
        private static bool? MeetingOnce(EDecimal ratio, EDecimal offset, Func<EInteger, bool> within, Func<EInteger, bool> isPoleAt, out EInteger? once)
        {
            once = null;
            // Screened in doubles, then read to the hundred digits.
            var (r, s) = (ratio.ToDouble(), offset.ToDouble());
            if (double.IsNaN(r) || double.IsInfinity(r) || double.IsNaN(s) || double.IsInfinity(s))
                return false;
            for (var i = -MostMeetingSearched; i <= MostMeetingSearched; i++)
            {
                var near = r * i + s;
                if (Math.Abs(near - Math.Round(near)) > 1e-6)
                    continue;
                var index = EInteger.FromInt32(i);
                if (WholeNear((ratio.Multiply(EDecimal.FromInt32(i), Context).Add(offset, Context), EDecimal.Zero)) is not { } at
                    || !within(at) || !isPoleAt(index))
                    continue;
                if (once is not null)
                    return false;
                once = index;
            }
            return true;
        }

        /// <summary>The widest <c>|n|</c> <see cref="MeetingOnce"/> looks at.</summary>
        private const int MostMeetingSearched = 256;

        /// <summary>
        /// The least and the greatest member of <paramref name="set"/>, the whole numbers or the whole
        /// numbers in an interval, <see langword="null"/> for an end that is not there; or
        /// <see langword="null"/> for a set of another kind.
        /// </summary>
        private static (EInteger? Low, EInteger? High)? WholeRange(Set set)
        {
            if (set == MathS.Sets.Z)
                return (null, null);
            if (set is not Intersectionf(var whole, Interval { Left: var left, LeftClosed: var leftClosed, Right: var right, RightClosed: var rightClosed })
                || whole != MathS.Sets.Z
                || End(left, leftClosed, EInteger.One) is not var (hasLow, low)
                || End(right, rightClosed, EInteger.One.Negate()) is not var (hasHigh, high))
                return null;
            return (hasLow ? low : null, hasHigh ? high : null);
        }

        /// <summary>
        /// An interval's end as the whole number nearest inside it, moved by <paramref name="inwards"/> where it is
        /// open; no end where it is infinite; <see langword="null"/> where it is not a whole number.
        /// </summary>
        private static (bool Is, EInteger At)? End(Entity end, bool closed, EInteger inwards)
            => end switch
            {
                Integer { EInteger: var at } => (true, closed ? at : at.Add(inwards)),
                Real { IsFinite: false } => (false, EInteger.Zero),
                _ => null,
            };

        private static EInteger FloorOf(EInteger numerator, int denominator)
        {
            if (denominator < 0)
                (numerator, denominator) = (numerator.Negate(), -denominator);
            var divisor = EInteger.FromInt32(denominator);
            return numerator.Subtract(numerator.Mod(divisor)).Divide(divisor);
        }

        private static EInteger CeilingOf(EInteger numerator, int denominator) => FloorOf(numerator.Negate(), denominator).Negate();

        private static EInteger Least(EInteger? u, EInteger v) => u is { } value && value.CompareTo(v) < 0 ? value : v;

        private static EInteger Greatest(EInteger? u, EInteger v) => u is { } value && value.CompareTo(v) > 0 ? value : v;

        /// <summary>
        /// <paramref name="value"/> as <c>a n + b</c> with numbers <c>a</c>, not 0, and <c>b</c>, read
        /// off its derivative in <paramref name="n"/> and its value at 0, so that a line written
        /// over a quotient, <c>(pi n - pi) / 3</c>, is read as one; otherwise <see langword="null"/>.
        /// </summary>
        private static (Complex Slope, Complex Constant)? Line(Entity value, Variable n)
        {
            var slope = value.Differentiate(n).InnerSimplified;
            return !slope.Vars.Any() && slope.Evaled is Complex { IsZero: false, IsFinite: true } a
                && value.Substitute(n, Integer.Zero).Evaled is Complex { IsFinite: true } b
                ? (a, b) : null;
        }

        /// <summary>
        /// The number <see cref="AwayFromPoles"/> puts the name at <paramref name="index"/> at: positive, and a
        /// multiple by a logarithm of a prime of the number that is its own cosine, so that no ratio of the names, or of
        /// one and pi, is a fraction it reads.
        /// </summary>
        private static Real ForAName(int index)
        {
            var prime = 2;
            for (; index > 0; index--)
                do
                    prime++;
                while (Enumerable.Range(2, prime - 2).Any(divisor => prime % divisor == 0));
            return Real.Create(EDecimal.FromString(ItsOwnCosine).Multiply(EDecimal.FromInt32(prime).Log(Context), Context));
        }

        private const string ItsOwnCosine = "0.7390851332151606416553120876738734040134117589007574649656806357732846548835475945993761069317665318";

        /// <summary>The largest modulus <see cref="AwayFromPoles"/> splits a family over.</summary>
        private const int MostPoleClasses = 24;

        private static EContext Context => MathS.Settings.DecimalPrecisionContext.Value;

        private static (EDecimal Re, EDecimal Im) Parts(Complex value) => (value.RealPart.EDecimal, value.ImaginaryPart.EDecimal);

        private static (EDecimal Re, EDecimal Im) Subtract((EDecimal Re, EDecimal Im) u, (EDecimal Re, EDecimal Im) v)
            => (u.Re.Subtract(v.Re, Context), u.Im.Subtract(v.Im, Context));

        private static (EDecimal Re, EDecimal Im) Divide((EDecimal Re, EDecimal Im) u, (EDecimal Re, EDecimal Im) v)
        {
            var norm = v.Re.Multiply(v.Re, Context).Add(v.Im.Multiply(v.Im, Context), Context);
            return (u.Re.Multiply(v.Re, Context).Add(u.Im.Multiply(v.Im, Context), Context).Divide(norm, Context),
                    u.Im.Multiply(v.Re, Context).Subtract(u.Re.Multiply(v.Im, Context), Context).Divide(norm, Context));
        }

        /// <summary>Whether a value read to a hundred digits is 0 within its rounding.</summary>
        private static bool IsTiny(EDecimal value) => value.IsFinite && value.Abs().CompareTo(EDecimal.Create(1, -40)) < 0;

        /// <summary>The whole number <paramref name="value"/> is within its rounding, or <see langword="null"/>.</summary>
        private static EInteger? WholeNear((EDecimal Re, EDecimal Im) value)
        {
            if (!value.Re.IsFinite || !IsTiny(value.Im))
                return null;
            var whole = value.Re.RoundToIntegerNoRoundedFlag(EContext.Unlimited.WithRounding(ERounding.HalfEven));
            return IsTiny(value.Re.Subtract(whole, Context)) ? whole.ToEInteger() : null;
        }

        /// <summary><paramref name="value"/> as <c>p/q</c> in lowest terms with <c>0 &lt; q &lt;=</c> <see cref="MostPoleClasses"/>, or <see langword="null"/>.</summary>
        private static (int P, int Q)? Fraction(EDecimal value)
        {
            for (var q = 1; q <= MostPoleClasses; q++)
                if (WholeNear((value.Multiply(EDecimal.FromInt32(q), Context), EDecimal.Zero)) is { } p)
                    return p.CanFitInInt32() && p.ToInt32Checked() != 0 ? (p.ToInt32Checked(), q) : null;
            return null;
        }

        private static int Mod(EInteger value, int modulus) => value.Mod(EInteger.FromInt32(modulus)).ToInt32Checked();

        private static int Gcd(int u, int v) => v == 0 ? Math.Abs(u) : Gcd(v, u % v);

        /// <summary>The inverse of <paramref name="unit"/> modulo <paramref name="modulus"/>, which it is coprime to.</summary>
        private static int Inverse(int unit, int modulus)
        {
            for (var candidate = 0; candidate < modulus; candidate++)
                if (unit * candidate % modulus == 1 % modulus)
                    return candidate;
            return 0;
        }

        /// <summary>
        /// Over the reals, <paramref name="roots"/> of <paramref name="equation"/> in <paramref name="x"/>
        /// without each root that <see cref="IsRealNowhere"/> shows is not real at any real value of the
        /// equation's other symbols and of the parameters of this scope, and with each root that can be
        /// real at finitely many values of one of the equation's symbols only, as its values there.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The codomain decided a root with no symbol in it, and a family in one parameter, so
        /// <c>x^2 + a^2 + 1 = 0</c> was answered <c>{ sqrt(-(a^2 + 1)), -sqrt(-(a^2 + 1)) }</c> and
        /// <c>e^x = -(a^2 + 1)</c> <c>{ ln(-(a^2 + 1)) }</c>, neither real at any real <c>a</c>. Over
        /// the reals the symbols of the equation are real, as a system's are; a root real at some
        /// value of them, such as <c>sqrt(a)</c>, is kept.
        /// https://github.com/asc-community/AngouriMath/issues/2921
        /// </para>
        /// <para>
        /// A root real only where a polynomial <c>m</c> in one symbol <c>a</c> is 0
        /// (<see cref="WhereItCanBeReal"/>) was kept with no condition: <c>x^3 = a^2 + 1/2 + i a</c> was
        /// answered <c>{ (a^2 + 1/2 + i a)^(1/3) }</c>, which is <c>0.9475 + 0.1881i</c> at <c>a = 1/2</c>.
        /// It is answered at each real zero <c>p</c> of <c>m</c>, as its value there provided <c>a = p</c>,
        /// <c>{ (1/2)^(1/3) provided a = 0 }</c>, as <see cref="WhereReal"/> answers a family at the one
        /// value of its parameter where it is real; a value shown not real is left out. Where the zeros
        /// are not found and <c>m</c> has rational coefficients, it is provided <c>m = 0</c>, which takes no real
        /// member away.
        /// https://github.com/asc-community/AngouriMath/issues/3008
        /// </para>
        /// </remarks>
        internal static Set WithoutRootsRealNowhere(Set roots, Entity equation, Variable x)
        {
            if (MathS.Settings.Codomain.Value != Core.Domain.Real || roots is not FiniteSet finite || !finite.Any(root => root.Vars.Any()))
                return roots;
            var symbols = equation.Vars.Where(symbol => symbol != x).Distinct().ToList();
            var kept = new List<Entity>();
            var changed = false;
            foreach (var root in finite)
            {
                var body = root;
                while (body is Providedf(var expression, _))
                    body = expression;
                if (body.Vars.Any() && IsRealNowhere(WithoutWholeTurns(body), symbols))
                    changed = true;
                else if (body.Vars.Any() && AtTheOnlyValuesItCanBeReal(root, body, symbols) is { } members)
                {
                    changed = true;
                    kept.AddRange(members);
                }
                else
                    kept.Add(root);
            }
            return changed ? new FiniteSet(kept) : roots;
        }

        /// <summary>
        /// <paramref name="root"/>, with the body <paramref name="body"/> in one of the equation's own
        /// <paramref name="symbols"/>, as its members at the only values of that symbol where it can be
        /// real, each provided the symbol is that value; or provided the imaginary part
        /// <see cref="WhereItCanBeReal"/> reads is 0 where those values are not found.
        /// <see langword="null"/> where <paramref name="body"/> is not of that shape.
        /// </summary>
        private static List<Entity>? AtTheOnlyValuesItCanBeReal(Entity root, Entity body, IReadOnlyCollection<Variable> symbols)
        {
            if (WhereItCanBeReal(body, symbols) is not var (t, imaginaryPart) || !symbols.Contains(t))
                return null;
            // A zero written through a number off the real line, as Cardano's formula writes the three of
            // a^3 - 3a + 1, would be a condition no one could read: the polynomial is said to be 0 instead.
            if (RealZerosOf(imaginaryPart, t) is not { } points || points.Any(IsWrittenOffTheRealLine))
            {
                if (!IsAPolynomialWithRationalCoefficients(imaginaryPart, t))
                    return null;
                // One condition, the root's own and this, as a root that has some keeps them.
                Entity where = imaginaryPart.EqualTo(Integer.Zero);
                for (var conditioned = root; conditioned is Providedf(var expression, var predicate); conditioned = expression)
                    where = StatementSolver.Conjoined(predicate, where);
                return new List<Entity> { body.Provided(where) };
            }
            var members = new List<Entity>();
            foreach (var point in points)
            {
                var at = body.Substitute(t, point);
                var member = PartsOf(at) is (var re, var im) && im.InnerSimplified is Integer { IsZero: true } ? re.InnerSimplified : at.InnerSimplified;
                // Not real there, or with no value there, as e^x = a^3 - 2a + i a's ln(0) at a = 0.
                if (IsShownNotReal(member) || member.Evaled is not Complex { IsFinite: true })
                    continue;
                Entity condition = t.EqualTo(point);
                var holds = true;
                for (var conditioned = root; conditioned is Providedf(var expression, var predicate); conditioned = expression)
                    switch (predicate.Substitute(t, point).InnerSimplified)
                    {
                        case Entity.Boolean { Value: false }:
                            holds = false;
                            break;
                        case Entity.Boolean { Value: true }:
                            break;
                        case var there:
                            condition &= there;
                            break;
                    }
                if (holds)
                    members.Add(member.Provided(condition));
            }
            return members;

            static bool IsAPolynomialWithRationalCoefficients(Entity node, Variable t)
                => TreeAnalyzer.TryGetPolynomial(node, t, out var monomials)
                    && monomials.All(monomial => monomial.Key.Sign >= 0 && monomial.Value.InnerSimplified is Rational);

        }

        /// <summary>Whether it is written through i, or an even root of a negative number.</summary>
        private static bool IsWrittenOffTheRealLine(Entity point)
            => point.Nodes.Any(node => node is Complex and not Real
                || node is Powf(Real { IsNegative: true }, Rational { ERational.Denominator: var denominator }) && denominator.IsEven);

        /// <summary>
        /// A row of a system with an entry that can be real at finitely many values of one of the system's own
        /// <paramref name="symbols"/> only, as the rows at those values, each entry provided the symbol is that value; else
        /// with each entry <c>u + i v</c>, for real <c>u</c> and <c>v</c>, as <c>u</c> provided <c>v = 0</c>; or
        /// <see langword="null"/> where it has no such entry.
        /// https://github.com/asc-community/AngouriMath/issues/2908
        /// </summary>
        internal static List<List<Entity>>? RowsWhereTheyCanBeReal(IReadOnlyList<Entity> row, IReadOnlyCollection<Variable> symbols)
        {
            foreach (var entry in row)
            {
                var body = entry;
                while (body is Providedf(var expression, _))
                    body = expression;
                if (!body.Vars.Any() || WhereItCanBeReal(body, symbols) is not var (t, imaginaryPart) || !symbols.Contains(t)
                    || RealZerosOf(imaginaryPart, t) is not { } points || points.Any(IsWrittenOffTheRealLine))
                    continue;
                var rows = new List<List<Entity>>();
                foreach (var point in points)
                    if (row.Select(one => At(one, t, point)).ToList() is var there && there.TrueForAll(one => one is not null))
                        rows.Add(there.ConvertAll(one => one!));
                return rows;
            }
            var read = row.Select(entry => AsItsRealPart(entry)).ToList();
            return read.SequenceEqual(row) ? null : new() { read };

            Entity AsItsRealPart(Entity entry)
            {
                var body = entry;
                Entity? condition = null;
                if (entry is Providedf(var expression, var predicate))
                    (body, condition) = (expression, predicate);
                if (!body.Vars.Any() || RealAndImaginaryParts(body, symbols) is not var (re, im) || !im.Vars.Any())
                    return entry;
                // v = 0 and not -2 v = 0, so that two rows that are each other's conjugate become one.
                while (im is Mulf(var number, var rest) && IsANonzeroRealNumber(number))
                    im = rest;
                var isReal = im.EqualTo(Integer.Zero).Simplify();
                return re.Simplify().Provided(condition is null ? isReal : condition & isReal);
            }

            // The entry where the symbol is that value, or null where it has no real value or its condition fails.
            static Entity? At(Entity entry, Variable t, Entity point)
            {
                Entity condition = t.EqualTo(point);
                for (; entry is Providedf(var expression, var predicate); entry = expression)
                    if (predicate.Substitute(t, point).InnerSimplified is not Entity.Boolean { Value: true } and var there)
                    {
                        if (there is Entity.Boolean)
                            return null;
                        condition &= there;
                    }
                var at = entry.Substitute(t, point);
                var member = PartsOf(at) is (var re, var im) && im.InnerSimplified is Integer { IsZero: true } ? re.InnerSimplified : at.InnerSimplified;
                return IsShownNotReal(member) || member.IsConstant && member.Evaled is not Complex { IsFinite: true } ? null : member.Provided(condition);
            }
        }

        /// <summary>
        /// Whether no member of the family <paramref name="root"/> is real: each symbol in it is a
        /// whole parameter minted in the scope open, the root is <c>c + k n</c> in each with
        /// <c>k</c> real and not 0, and <c>c</c> is shown not real.
        /// </summary>
        /// <remarks>
        /// With <c>k</c> real, every member has the imaginary part of <c>c</c>, so <c>c</c> decides
        /// the family: <c>sin(x) = 2</c> is <c>arcsin(2) + 2 pi n</c>, and <c>arcsin(2)</c> is not
        /// real, so over the reals it has no root. Linear is read as the derivative in the
        /// parameter having no symbol in it, and real and not real are decided on enclosures, so
        /// a family this cannot decide is kept.
        /// https://github.com/asc-community/AngouriMath/issues/2792
        /// </remarks>
        internal static bool IsNeverReal(Entity root)
        {
            if (current is not { } scope)
                return false;
            // A condition only takes members away.
            while (root is Providedf(var expression, _))
                root = expression;
            var parameters = root.Vars.Distinct().ToList();
            if (parameters.Count == 0)
                return false;
            var @base = root;
            foreach (var parameter in parameters)
            {
                if (scope.SetOf(parameter) is not { } set || !IsWhole(set))
                    return false;
                var step = root.Differentiate(parameter).InnerSimplified;
                if (step.Vars.Any()
                    || Numerics.PreciseEvaluation.Of(step, NeverRealDigits) is not { IsFinite: true } slope
                    || !slope.IsReal || slope.Re.Mignitude.Sign <= 0)
                    return false;
                // Every real n gives the same imaginary part, so 0 serves whether or not it is in the set.
                @base = @base.Substitute(parameter, Integer.Zero);
            }
            return IsShownNotReal(@base);
        }

        /// <summary>
        /// Whether <paramref name="constant"/>, with no symbol in it, is enclosed off the real line
        /// in each of its <see cref="Branches"/>.
        /// </summary>
        internal static bool IsShownNotReal(Entity constant)
            => Branches(constant) is { } branches && branches.All(branch =>
                Numerics.PreciseEvaluation.Of(WrittenOut(branch), NeverRealDigits) is { IsFinite: true } value
                && value.Im.Mignitude.Sign > 0);

        /// <summary>Whether <paramref name="constant"/>, with no symbol in it, is enclosed on the real line.</summary>
        private static bool IsShownReal(Entity constant)
            => Numerics.PreciseEvaluation.Of(constant, NeverRealDigits) is { IsFinite: true, IsReal: true };

        /// <summary>
        /// <paramref name="constant"/> as the expressions one of which is its value, each with every
        /// <c>sqrt(v)</c> whose <c>v</c> is enclosed left of 0 but not off the real line or on it
        /// written as <c>i sqrt(-v)</c> or <c>-i sqrt(-v)</c>; or <see langword="null"/> where there
        /// are too many such roots. The enclosure of <c>sqrt(v)</c> itself is undefined there, as
        /// <c>v</c> may be on either side of the cut, and the principal root is <c>i sqrt(-v)</c>
        /// where <c>v</c> is on the cut or above it, and <c>-i sqrt(-v)</c> below it.
        /// <c>cos(2x) + 2 sin(x) = -2</c> has the root
        /// <c>ln(i/2 + (sqrt(-7) + sqrt(-(4 + 14i / sqrt(-7)))) / 2) / i</c>, whose second root is
        /// of <c>-(4 + 2 sqrt(7))</c> computed through <c>sqrt(-7)</c>.
        /// </summary>
        private static List<Entity>? Branches(Entity constant)
        {
            var evaluation = Numerics.PreciseEvaluation.In(NeverRealDigits);
            var onTheCut = new List<Entity>();
            foreach (var node in constant.Nodes)
                if (node is Powf(var v, Rational { ERational: var exponent }) && exponent.Numerator.Equals(1) && exponent.Denominator.Equals(2)
                    && !onTheCut.Contains(node)
                    && evaluation.ValueOf(v) is { } value && value.Re.High.Sign < 0 && value.Im.ContainsZero && !value.Im.IsZero)
                    onTheCut.Add(node);
            if (onTheCut.Count > MostRootsOnTheCut)
                return null;
            var branches = new List<Entity> { constant };
            foreach (var node in onTheCut)
            {
                var root = MathS.Sqrt(-((Powf)node).Base);
                branches = branches.SelectMany(branch => new[] { +1, -1 }.Select(sign =>
                    branch.Replace(child => child == node ? sign * MathS.i * root : child))).ToList();
            }
            return branches;
        }

        private const int MostRootsOnTheCut = 3;

        /// <summary>
        /// Over the reals, whether <paramref name="node"/> is <see cref="IsRealWhereItHasAValue"/> at a real
        /// <paramref name="x"/> and <paramref name="value"/> is real at no real value of its names, those
        /// known real and the whole and real parameters of this scope: then <c>node = value</c> has no
        /// real root.
        /// </summary>
        /// <remarks>
        /// A value with no name in it asked of a node in <paramref name="x"/> alone is left to the numbers'
        /// own reading, the codomain's, as it was.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </remarks>
        internal static bool TakesNoRealValueAt(Entity node, Entity value, Variable x)
        {
            if (!value.Vars.Any() && node.Vars.All(name => name == x))
                return false;
            if (!IsRealWhereItHasAValue(node, x))
                return false;
            var symbols = value.Vars.Where(TreeAnalyzer.IsKnownToBeReal).Distinct().ToList();
            return IsRealNowhere(WithoutWholeTurns(value), symbols);
        }

        /// <summary>
        /// Whether <paramref name="node"/> is real wherever it has a value over the reals, at real
        /// <paramref name="x"/>: built of <paramref name="x"/>, names known real, real numbers, sums,
        /// differences, products, quotients and whole powers, and of rational powers, natural
        /// logarithms, inverse trigonometric functions, moduli and powers of a positive number, of what
        /// is so in turn.
        /// </summary>
        /// <remarks>
        /// Over the reals a root leaves every node of the equation a value
        /// (https://github.com/asc-community/AngouriMath/issues/2886): an even root a radicand of at
        /// least 0, a logarithm a positive argument, an arcsine an argument in [-1, 1]
        /// (https://github.com/asc-community/AngouriMath/issues/3010), and an odd root below the tenth
        /// any radicand, whose root of a negative number is real here. So where such a node has a value it is real,
        /// though <c>sqrt(x)</c> is not real at every real <c>x</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3003
        /// </remarks>
        internal static bool IsRealWhereItHasAValue(Entity node, Variable x)
        {
            if (!node.ContainsNode(x))
                return !node.Vars.Any() ? node.Evaled is Real : node.Vars.All(TreeAnalyzer.IsKnownToBeReal) && IsRealWhereItHasAValue(node, node.Vars.First());
            return node switch
            {
                Variable name => name == x || TreeAnalyzer.IsKnownToBeReal(name),
                Sumf or Minusf or Mulf or Divf => node.DirectChildren.All(child => IsRealWhereItHasAValue(child, x)),
                Powf(var @base, Rational) => IsRealWhereItHasAValue(@base, x),
                Powf(var @base, var exponent) => !@base.ContainsNode(x) && @base.Evaled is Real { IsPositive: true } && IsRealWhereItHasAValue(exponent, x),
                Logf(var logBase, var antilogarithm) => !logBase.Vars.Any() && logBase.Evaled is Real { IsPositive: true } && IsRealWhereItHasAValue(antilogarithm, x),
                Absf(var argument) => IsRealWhereItHasAValue(argument, x),
                Arcsinf or Arccosf or Arctanf or Arccotanf or Arcsecantf or Arccosecantf => IsRealWhereItHasAValue(node.DirectChildren[0], x),
                _ => false,
            };
        }

        /// <summary>
        /// Over the reals, the real <c>x</c> with <paramref name="subtree"/> equal to
        /// <paramref name="solution"/>, a line <c>L + c n</c> in a whole parameter <c>n</c> of this
        /// scope with <c>c</c> off the real line; <see langword="null"/> where the question is not of
        /// that shape, and also where <paramref name="undecided"/>, the shape being right but the
        /// real roots not decided.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>e^(x + 1 - sqrt(x)) = e^(5/3)</c> is <c>x + 1 - sqrt(x) = 5/3 + 2 pi i n</c>, and was
        /// answered with a member for every whole <c>n</c>, of which only the one at <c>n = 0</c> is
        /// real.
        /// </para>
        /// <para>
        /// The subtree is read where it has a value over the reals. Built by arithmetic of numbers and
        /// of parts <see cref="IsRealWhereItHasAValue"/>, it has its real and imaginary parts there,
        /// those parts being real: over the reals a root leaves every node a value, an
        /// even root a radicand of at least 0 (https://github.com/asc-community/AngouriMath/issues/2886),
        /// so <c>sqrt(x) = 2 i</c> has no root, and neither has <c>e^(x - sqrt(x)) = e^(-4 pi^2)</c> at
        /// <c>-4 pi^2</c>, where <c>sqrt(x)</c> would be <c>2 pi i</c>. The subtree is <c>L + c n</c>
        /// for a real <c>n</c> exactly where <c>(Re - Re L) Im c = (Im - Im L) Re c</c>, an equation in
        /// <c>x</c> alone, at <c>n = (Im - Im L) / Im c</c>; a root of it is a root of the question
        /// where the subtree has a value over the reals and that <c>n</c> is whole. Where that equation
        /// is not solved, the real roots are not decided; where it holds at every <c>x</c>, the roots
        /// are a family in <c>n</c>, and the question is left to the inversion.
        /// https://github.com/asc-community/AngouriMath/issues/3003
        /// </para>
        /// </remarks>
        internal static Set? RealRootsAlongALine(Entity subtree, Entity solution, Variable x, out bool undecided)
        {
            undecided = false;
            if (current is not { } scope
                || solution.Vars.Distinct().ToList() is not { Count: 1 } names
                || scope.SetOf(names[0]) != MathS.Sets.Z
                || subtree.Vars.Any(name => name != x))
                return null;
            var n = names[0];
            var step = solution.Differentiate(n).InnerSimplified;
            if (step.Vars.Any() || PartsOf(step) is not (var stepRe, var stepIm)
                || Numerics.PreciseEvaluation.Of(stepIm, NeverRealDigits) is not { IsFinite: true, IsReal: true } turn
                || turn.Re.Mignitude.Sign <= 0
                || PartsOf(solution.Substitute(n, Integer.Zero).InnerSimplified) is not (var startRe, var startIm))
                return null;
            if (PartsAlong(subtree, x) is not (var re, var im))
                return null;
            var domain = subtree.DomainConditionIn(Core.Domain.Real);
            var equation = ((re - startRe) * stepIm - (im - startIm) * stepRe).InnerSimplified;
            var whole = (im - startIm) / stepIm;
            // Where it holds at every x, n runs with x, and the roots are a family of their own:
            // e^(i x) = -1 is pi + 2 pi n, which is left to the inversion as it was.
            if (!equation.ContainsNode(x))
                return Numerics.PreciseEvaluation.Of(equation, NeverRealDigits) is { IsFinite: true } constant
                    && (constant.Re.Mignitude.Sign > 0 || constant.Im.Mignitude.Sign > 0)
                    ? Set.Empty : null;
            if (EquationSolver.SolveInTheCodomain(equation, x) is not FiniteSet candidates)
            {
                undecided = true;
                return null;
            }
            var roots = new List<Entity>();
            foreach (var candidate in candidates)
            {
                var root = candidate;
                var holds = true;
                while (root is Providedf(var expression, var predicate))
                {
                    if (predicate.Evaled is not Entity.Boolean decided)
                    {
                        undecided = true;
                        return null;
                    }
                    holds &= decided == Entity.Boolean.True;
                    root = expression;
                }
                if (!holds)
                    continue;
                if (root.Vars.Any() || Numerics.PreciseEvaluation.Of(root, NeverRealDigits) is not { } value)
                {
                    undecided = true;
                    return null;
                }
                // Not a number, or shown off the real line: no real root.
                if (!value.IsFinite || value.Im.Mignitude.Sign > 0)
                    continue;
                switch (IsARoot(root))
                {
                    case null:
                        undecided = true;
                        return null;
                    case true when !roots.Contains(root.InnerSimplified):
                        roots.Add(root.InnerSimplified);
                        break;
                }
            }
            return new FiniteSet(roots);

            // Where the subtree is not shown to have no value over the reals, the equation is not shown
            // other than 0, and the enclosure of n holds one whole number; false where one of those is
            // shown otherwise.
            bool? IsARoot(Entity root)
            {
                if (domain.Substitute(x, root).Evaled == Entity.Boolean.False)
                    return false;
                if (Numerics.PreciseEvaluation.Of(equation.Substitute(x, root), NeverRealDigits) is not { IsFinite: true } residual
                    || Numerics.PreciseEvaluation.Of(whole.Substitute(x, root), NeverRealDigits) is not { IsFinite: true } parameter)
                    return null;
                if (residual.Re.Mignitude.Sign > 0 || residual.Im.Mignitude.Sign > 0 || parameter.Im.Mignitude.Sign > 0)
                    return false;
                var count = parameter.Re.High.RoundToExponent(0, ERounding.Floor)
                    .Subtract(parameter.Re.Low.RoundToExponent(0, ERounding.Ceiling)).Sign;
                return count < 0 ? false : count == 0 ? true : null;
            }
        }

        /// <summary>
        /// The real and imaginary parts of <paramref name="node"/> where it has a value over the reals,
        /// at a real <paramref name="x"/>: a part <see cref="IsRealWhereItHasAValue"/> is its own real
        /// part, and numbers, sums, differences, products, quotients and whole powers up to the ninth
        /// are written out; <see langword="null"/> where it is written otherwise.
        /// </summary>
        private static (Entity Re, Entity Im)? PartsAlong(Entity node, Variable x)
        {
            if (!node.ContainsNode(x))
                return PartsOf(node);
            if (IsRealWhereItHasAValue(node, x))
                return (node, Integer.Zero);
            switch (node)
            {
                case Sumf or Minusf or Mulf or Divf:
                    if (PartsAlong(node.DirectChildren[0], x) is not (var ar, var ai)
                        || PartsAlong(node.DirectChildren[1], x) is not (var br, var bi))
                        return null;
                    return node switch
                    {
                        Sumf => (ar + br, ai + bi),
                        Minusf => (ar - br, ai - bi),
                        Mulf => (ar * br - ai * bi, ar * bi + ai * br),
                        _ => ((ar * br + ai * bi) / (br.Pow(2) + bi.Pow(2)), (ai * br - ar * bi) / (br.Pow(2) + bi.Pow(2))),
                    };
                case Powf(var factor, Integer { EInteger: var power }) when !power.IsZero && power.Abs().CompareTo(9) <= 0:
                    if (PartsAlong(factor, x) is not (var fr, var fi))
                        return null;
                    (Entity Re, Entity Im) product = (Integer.One, Integer.Zero);
                    for (var k = 0; k < power.Abs().ToInt32Checked(); k++)
                        product = ((product.Re * fr - product.Im * fi).InnerSimplified, (product.Re * fi + product.Im * fr).InnerSimplified);
                    if (power.Sign > 0)
                        return product;
                    var size = product.Re.Pow(2) + product.Im.Pow(2);
                    return (product.Re / size, -product.Im / size);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Over the reals, <paramref name="root"/>, a family in one parameter, as its real members:
        /// for a whole parameter, the family with the parameter ranging only where its members are
        /// real, or none; for one over a part of the reals, <see cref="WhereRealOnAContinuum"/>; and
        /// <paramref name="root"/> itself where that is every member or it cannot be told.
        /// </summary>
        /// <remarks>
        /// <c>sin(x^2) = 3/2</c> is <c>x^2 = arcsin(3/2) + 2 pi n</c>, answered
        /// <c>sqrt(arcsin(3/2) + 2 pi n)</c>: a root of a number off the real line, at every
        /// <c>n</c>. <c>cos(x^2) = -1/2</c> is answered <c>sqrt(-2 pi/3 + 2 pi n)</c> as well, a
        /// root of a real number that is negative for <c>n &lt; 1</c>, so the family is the members
        /// with <c>n &gt;= 1</c>. Read through sums, products and quotients by real numbers that
        /// are not 0, and square roots of a line in <c>n</c>, which <see cref="RealityOf"/> follows;
        /// anything else is not decided, and the root is kept as it is. The parameter is replaced
        /// by one minted for its part of the whole numbers, as the inversion of a power
        /// <c>WhereAPowerCanBe</c> does, and only where the equation being solved minted it, so
        /// that no other root of a system shares it.
        /// https://github.com/asc-community/AngouriMath/issues/2811
        /// </remarks>
        internal static IReadOnlyList<Entity> WhereReal(Entity root)
        {
            if (current is not { } scope)
                return new[] { root };
            var body = root;
            while (body is Providedf(var expression, _))
                body = expression;
            // A parameter in the conditions alone: abs(x + i) = 0 is answered -i provided r_1 in RR.
            if (!body.Vars.Any())
                return IsShownNotReal(body) ? Array.Empty<Entity>() : new[] { root };
            if (body.Vars.Distinct().ToList() is not { Count: 1 } vars
                || vars[0] is not { } n
                || scope.SetOf(n) is not { } set)
                return new[] { root };
            if (!IsWhole(set))
                return IsOfTheReals(set) ? WhereRealOnAContinuum(root, body, n, set, scope.IsOwnParameter(n)) : new[] { root };
            switch (RealityOf(body, n))
            {
                case { Never: true }:
                    return Array.Empty<Entity>();
                case { From: var from, To: var to } when (from is not null || to is not null) && WithoutPoints(set) is { } leftOut && scope.IsOwnWholeParameter(n):
                    // A member taken out at an end moves the end: sqrt(2 pi n) but at n = 0 is over n >= 1.
                    // https://github.com/asc-community/AngouriMath/issues/3101
                    while (from is not null && leftOut.Contains(from))
                        from = from.Add(EInteger.One);
                    while (to is not null && leftOut.Contains(to))
                        to = to.Subtract(EInteger.One);
                    if (from is { } low && to is { } high && low.CompareTo(high) > 0)
                        return Array.Empty<Entity>();
                    var where = MathS.Intersection(MathS.Sets.Z, MathS.Sets.Interval(
                        from is { } start ? Integer.Create(start) : Real.NegativeInfinity, from is not null,
                        to is { } end ? Integer.Create(end) : Real.PositiveInfinity, to is not null));
                    var inside = leftOut.Where(point => (from is null || point.CompareTo(from) > 0) && (to is null || point.CompareTo(to) < 0)).ToList();
                    if (inside.Count > 0)
                        where = MathS.SetSubtraction(where, new FiniteSet(inside.Select(point => (Entity)Integer.Create(point))));
                    return new[] { root.Substitute(n, Mint(root, n.SplitIndex() is var (prefix, _) ? prefix : n.Name, where)) };
                case null:
                    // Read as over a continuum, and then at the whole numbers: e^(x + i) = 2 is
                    // ln(2) + 2 pi i n - i, real at n = 1 / (2 pi) alone.
                    // https://github.com/asc-community/AngouriMath/issues/2843
                    return WhereRealOnAContinuum(root, body, n, set, scope.IsOwnWholeParameter(n));
                default:
                    return new[] { root };
            }
        }

        /// <summary>Whether <paramref name="set"/> is the whole numbers, or the whole numbers without a few.</summary>
        internal static bool IsAllButAFew(Set set) => WithoutPoints(set) is not null;

        /// <summary>
        /// The whole numbers left out of <paramref name="set"/> where it is the whole numbers without a few, none where it
        /// is the whole numbers, and <see langword="null"/> where it is another set.
        /// </summary>
        private static List<EInteger>? WithoutPoints(Set set)
            => set == MathS.Sets.Z ? new List<EInteger>()
               : set is SetMinusf(var whole, FiniteSet points) && whole == MathS.Sets.Z && points.All(point => point is Integer)
                   ? points.Select(point => ((Integer)point).EInteger).ToList() : null;

        /// <summary>
        /// Over the reals, a row of a system's answer as its real members: <see langword="null"/>
        /// where none is real, the row at the one value of a parameter where an entry is real, and
        /// <paramref name="row"/> itself where each member is real or that is not decided. False
        /// where an entry is real on a part of its parameter's range only, which a row cannot say.
        /// </summary>
        /// <remarks>
        /// Decided entry by entry as <see cref="WhereReal"/> decides a root: an entry with no
        /// symbol in it is enclosed, one in a single parameter of this scope read as a function of
        /// it, and one in a symbol of the system's own, or in two parameters, is not decided.
        /// <c>x^2 + y^2 = 0</c>, <c>x^3 + x y^2 = 0</c> has the rows <c>[t_1, i t_1]</c> and
        /// <c>[t_1, -i t_1]</c>, whose second entries are real at <c>t_1 = 0</c> alone, so each is
        /// the row <c>[0, 0]</c>.
        /// An entry not real at any real value of its symbols, <paramref name="symbols"/> and the
        /// parameters of this scope, as <see cref="IsRealNowhere"/> shows it, leaves the row none.
        /// https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        internal static bool TryRealMembers(IReadOnlyList<Entity> row, IReadOnlyCollection<Variable> symbols, out IReadOnlyList<Entity>? real)
        {
            real = row;
            // Each value put in takes a parameter out of the row, so there are at most as many as entries.
            for (var put = 0; put <= row.Count; put++)
            {
                Variable? parameter = null;
                Entity? at = null;
                foreach (var entry in real)
                {
                    var body = entry;
                    while (body is Providedf(var expression, _))
                        body = expression;
                    if (body.Vars.Any() && IsRealNowhere(WithoutWholeTurns(body), symbols))
                    {
                        real = null;
                        return true;
                    }
                    if (!body.Vars.Any())
                    {
                        if (IsShownNotReal(body))
                        {
                            real = null;
                            return true;
                        }
                        continue;
                    }
                    if (current is not { } scope || body.Vars.Distinct().ToList() is not { Count: 1 } vars
                        || scope.SetOf(vars[0]) is not { } set)
                        continue;
                    var t = vars[0];
                    if (IsWhole(set))
                    {
                        if (RealityOf(body, t) is { Never: true })
                        {
                            real = null;
                            return true;
                        }
                        continue;
                    }
                    if (!IsOfTheReals(set))
                        continue;
                    switch (OnAContinuum(body, t))
                    {
                        case { Never: true }:
                            real = null;
                            return true;
                        case { At: { } point }:
                            if (IsIn(point, set) is not { } contains)
                                return false;
                            if (!contains)
                            {
                                real = null;
                                return true;
                            }
                            (parameter, at) = (t, point);
                            break;
                        case { From: not null } or { To: not null }:
                            return false;
                    }
                    if (parameter is not null)
                        break;
                }
                if (parameter is null || at is null)
                    return true;
                real = real.Select(entry => entry.Substitute(parameter, at).InnerSimplified).ToList();
            }
            return true;
        }

        /// <summary>
        /// Whether <paramref name="node"/> is shown not real at every real value of its symbols:
        /// each of them one of <paramref name="symbols"/>, which are taken to be real, or a
        /// parameter of this scope ranging over the reals or the whole numbers.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Three readings, each sound alone. A node linear in its symbols, <c>c + k_1 s_1 + ...</c>,
        /// has the imaginary part <c>Im(c) + Im(k_1) s_1 + ...</c>: with every <c>k</c> real that is
        /// <c>Im(c)</c>, and with one whole <c>n</c> whose <c>k</c> is not, it is 0 only at
        /// <c>n = -Im(c) / Im(k)</c>, so that <c>x + y = z</c>, <c>e^z = -1</c> has no real row:
        /// <c>z = pi i + 2 pi i n</c> would need <c>n = -1/2</c>.
        /// </para>
        /// <para>
        /// A node that is a number times a positive real function, <see cref="PhaseOf"/>, is real
        /// where that number is: <c>sqrt(u)</c> of a <c>u</c> negative everywhere is <c>i</c> times
        /// one, and <c>u^(1/4)</c> is <c>e^(i pi / 4)</c> times one. <c>x^2 + y^2 = -1</c> is
        /// <c>[t_1, &#177;sqrt(-(t_1^2 + 1))]</c>, with no real member.
        /// </para>
        /// <para>
        /// And a sum of such a node and a real one, a product of one and a real number that is
        /// not 0, and the logarithm of a number times a positive function, where that number is
        /// not positive: <c>e^x = -(a^2 + 1)</c> is <c>ln(-(a^2 + 1))</c>, whose imaginary part is pi.
        /// </para>
        /// https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        private static bool IsRealNowhere(Entity node, IReadOnlyCollection<Variable> symbols)
        {
            while (node is Providedf(var expression, _))
                node = expression;
            if (!node.Vars.Any())
                return IsShownNotReal(node);
            if (!node.Vars.All(symbol => IsARealSymbol(symbol, symbols)))
                return false;
            if (IsLinearAndRealNowhere(node) is { } linear)
                return linear;
            if (PhaseOf(node, symbols) is { } phase && IsShownNotReal(phase))
                return true;
            // An imaginary part of a sign: x^3 + 1 = (a^2 + 1/2 + i)^2 is answered (-(1 - (a^2 + 1/2 + i)^2))^(1/3),
            // whose radicand's imaginary part is 2 a^2 + 1.
            if (node is Sumf or Minusf or Mulf or Divf && RealAndImaginaryParts(node, symbols) is { } parts
                && SignOf(parts.Im, symbols) is Sign.Positive or Sign.Negative)
                return true;
            if (AtTheOnlyPointsItCanBeReal(node, symbols) is { } values && values.All(IsShownNotReal))
                return true;
            switch (node)
            {
                case Sumf(var left, var right):
                    return IsRealNowhere(left, symbols) && IsRealEverywhere(right, symbols)
                        || IsRealEverywhere(left, symbols) && IsRealNowhere(right, symbols);
                case Minusf(var left, var right):
                    return IsRealNowhere(left, symbols) && IsRealEverywhere(right, symbols)
                        || IsRealEverywhere(left, symbols) && IsRealNowhere(right, symbols);
                case Mulf(var left, var right):
                    return IsANonzeroRealNumber(left) && IsRealNowhere(right, symbols)
                        || IsANonzeroRealNumber(right) && IsRealNowhere(left, symbols)
                        || IsARootTurnedOffTheRealLine(left, right, symbols)
                        || IsARootTurnedOffTheRealLine(right, left, symbols)
                        // A factor real and not 0 everywhere leaves the other one's imaginary part a part of the
                        // product's.
                        || left.Vars.Any() && IsRealEverywhere(left, symbols) && IsNowhereZero(left, symbols) && IsRealNowhere(right, symbols)
                        || right.Vars.Any() && IsRealEverywhere(right, symbols) && IsNowhereZero(right, symbols) && IsRealNowhere(left, symbols);
                // A quotient is defined where its divisor is not 0, so a divisor real wherever it has a value
                // leaves it real exactly where the dividend is: sin(x y) = 3 is answered (arcsin(3) + 2 pi n) / y,
                // real at no real y and whole n. https://github.com/asc-community/AngouriMath/issues/3010
                case Divf(var left, var right):
                    return (IsANonzeroRealNumber(right) || right.Vars.Any() && IsRealEverywhere(right, symbols)) && IsRealNowhere(left, symbols);
                case Logf(var logBase, var antilogarithm) when logBase == MathS.e:
                    // ln(w p) = ln(p) + ln(w) for a positive p, whose imaginary part is arg(w).
                    return PhaseOf(antilogarithm, symbols) is { } of && IsShownNotReal(MathS.Ln(of))
                        || IsNeverPositive(antilogarithm, symbols)
                        || IsNotPositiveWhereRealOrImaginary(antilogarithm, symbols)
                        // Re + i Im is real only as Re, where Im is 0: e^x = i a is answered ln(i a), with no
                        // value at a = 0 and not real elsewhere.
                        || RealAndImaginaryParts(antilogarithm, symbols) is { } antilogarithmParts
                            && (antilogarithmParts.Re is Integer { IsZero: true } || SignOf(antilogarithmParts.Re, symbols) is Sign.Negative or Sign.NotPositive);
                // log(b, u) = ln(u) / ln(b), with ln(b) real and not 0 for a positive b other than 1.
                case Logf(var logBase, var antilogarithm) when IsAPositiveNumberOtherThanOne(logBase):
                    return IsRealNowhere(MathS.Ln(antilogarithm), symbols);
                // Each of these is real only at a real argument, arcsin and arccos only at one in [-1, 1]:
                // sin(x) = a^2 + 2 is answered arcsin(a^2 + 2) + 2 pi n, real at no real a.
                case Arcsinf(var argument):
                    return IsRealNowhere(argument, symbols) || IsOutsideTheUnitInterval(argument, symbols);
                case Arccosf(var argument):
                    return IsRealNowhere(argument, symbols) || IsOutsideTheUnitInterval(argument, symbols);
                case Arctanf(var argument):
                    return IsRealNowhere(argument, symbols);
                case Arccotanf(var argument):
                    return IsRealNowhere(argument, symbols);
                // An even root is real only at a radicand that is a real number and not negative:
                // x^4 + x^2 + e^a = 0 is answered sqrt((-1 + sqrt(1 - 4 e^a)) / 2), whose radicand is
                // negative where 1 - 4 e^a is not and not real elsewhere.
                case Powf(var radicand, Rational { ERational: var exponent })
                    when exponent.Numerator.Equals(1) && exponent.Denominator.IsEven:
                    // A radicand real everywhere has been read by PhaseOf above, its sign being all that counts.
                    return !IsRealEverywhere(radicand, symbols) && IsNeverPositive(radicand, symbols);
                // An odd root of a radicand that is never real has an angle a third of its radicand's or
                // less, and not 0: x^3 = a + i is answered (a + i)^(1/3), real at no real a.
                case Powf(var radicand, Rational { ERational: var exponent })
                    when exponent.Numerator.Equals(1) && exponent.Denominator.CompareTo(1) > 0:
                    return IsRealNowhere(radicand, symbols);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether <paramref name="number"/> <c>u^(1/q)</c>, for <paramref name="number"/> with no
        /// symbol in it and <paramref name="root"/> <c>u^(1/q)</c> with <c>u</c> shown not 0, is real
        /// at no real value of the symbols. The root's angle is in <c>(-pi/q, pi/q)</c> where <c>u</c>
        /// is not a negative real, and where it is, is <c>pi</c> for a <c>q</c> the evaluator takes the
        /// real root for (<see cref="Core.Compilation.RealProducts.TakesTheRealRootOfANegative"/>), and
        /// <c>pi/q</c> for any other. <c>c e^(i t)</c> is real where <c>Im(c e^(i t)) = 0</c>, which
        /// for <c>t</c> in an interval shorter than <c>pi</c> holds inside it only where it has
        /// opposite signs at the ends.
        /// </summary>
        /// <remarks>
        /// <c>x^6 + x^3 + a^2 + 2 a + 5/4 = 0</c> is answered with
        /// <c>(-1/2 &#177; i sqrt(3)/2) (-1/2 &#8723; i (a + 1))^(1/3)</c>. A cube root of unity other
        /// than 1 turns an angle in <c>(-pi/3, pi/3)</c> to one in <c>(pi/3, pi)</c> or
        /// <c>(-pi, -pi/3)</c>, and at <c>a = -1</c>, where the radicand is <c>-1/2</c>, the cube root
        /// is the real <c>-(1/2)^(1/3)</c> and the product is not real either. The principal cube root,
        /// <c>e^(i pi/3) (1/2)^(1/3)</c>, would have made it real there.
        /// https://github.com/asc-community/AngouriMath/issues/2921
        /// </remarks>
        private static bool IsARootTurnedOffTheRealLine(Entity number, Entity root, IReadOnlyCollection<Variable> symbols)
        {
            if (number.Vars.Any() || root is not Powf(var radicand, Rational { ERational: var exponent })
                || !exponent.Numerator.Equals(1) || exponent.Denominator.CompareTo(1) <= 0 || exponent.Denominator.CompareTo(MostTurnedRootDegree) > 0
                || !IsShownNotReal(number) || !IsNowhereZero(radicand, symbols))
                return false;
            var q = Integer.Create(exponent.Denominator);
            var below = ImaginarySign(number * MathS.Pow(MathS.e, -MathS.i * MathS.pi / q));
            var above = ImaginarySign(number * MathS.Pow(MathS.e, MathS.i * MathS.pi / q));
            if (below is null || above is null || below * above < 0 || below == 0 && above == 0)
                return false;
            // The point the arc's open ends leave out: pi, where the number is not real, or pi/q.
            return Core.Compilation.RealProducts.TakesTheRealRootOfANegative(exponent) || above != 0;

            // 1 or -1 where the imaginary part is shown positive or negative, 0 where it is enclosed
            // closer to 0 than the evaluation can be off by, null where it is neither.
            static int? ImaginarySign(Entity value)
            {
                if (Numerics.PreciseEvaluation.Of(value, NeverRealDigits) is not { IsFinite: true } enclosed)
                    return null;
                if (enclosed.Im.Low.Sign > 0)
                    return 1;
                if (enclosed.Im.High.Sign < 0)
                    return -1;
                return enclosed.Im.Magnitude.CompareTo(OffTheRealLineByNoMore) < 0 ? 0 : null;
            }
        }

        private const int MostTurnedRootDegree = 9;

        [ConstantField] private static readonly EDecimal OffTheRealLineByNoMore = EDecimal.FromString("1e-" + (NeverRealDigits - 10));

        /// <summary>
        /// Whether <paramref name="node"/> is shown not 0 at any real value of its symbols: of a sign or a
        /// phase, real nowhere, with a real or an imaginary part of a sign, or with real and imaginary
        /// parts that are polynomials in one symbol with no real zero in common.
        /// </summary>
        private static bool IsNowhereZero(Entity node, IReadOnlyCollection<Variable> symbols)
            => SignOf(node, symbols) is Sign.Positive or Sign.Negative
                || PhaseOf(node, symbols) is not null
                || IsRealNowhere(node, symbols)
                || RealAndImaginaryParts(node, symbols) is { } parts
                    && (SignOf(parts.Re, symbols) is Sign.Positive or Sign.Negative || SignOf(parts.Im, symbols) is Sign.Positive or Sign.Negative
                        || HaveNoRealZeroInCommon(parts.Re, parts.Im, symbols))
                // 0 is real, so a node real at a few points only is 0 at most there.
                || AtTheOnlyPointsItCanBeReal(node, symbols) is { } values && values.All(IsShownNotZero)
                // A quotient is 0 only where its dividend is.
                || node is Divf(var dividend, _) && IsNowhereZero(dividend, symbols);

        private static bool IsShownNotZero(Entity constant)
            => Numerics.PreciseEvaluation.Of(WrittenOut(constant), NeverRealDigits) is { IsFinite: true } value
                && (value.Re.Mignitude.Sign > 0 || value.Im.Mignitude.Sign > 0);

        /// <summary>
        /// <paramref name="node"/>, in one symbol, at each of the finitely many real values of it where it
        /// can be real, or <see langword="null"/> where they are not found. A node <c>Re + i Im</c>
        /// (<see cref="RealAndImaginaryParts"/>) with <c>Im</c> a polynomial that is not 0 is real only
        /// at <c>Im</c>'s real zeros. Any root of a node and the logarithm of one are real only where
        /// that node is, its power being real; and so are its sums with, and products with and quotients
        /// by, a real number or a node real everywhere.
        /// </summary>
        /// <remarks>
        /// <c>x^6 + x^3 = a^2 - 9/4 + i a</c> is answered with
        /// <c>((-1 &#177; sqrt(1 - 4 (-a^2 + 2 - i a + 1/4))) / 2)^(1/3)</c>, each also times a cube root of 1.
        /// The square root is real only at <c>a = 0</c>, where it is <c>sqrt(-8)</c>, so no root is real
        /// at any <c>a</c>. <c>x^6 + x^3 = a^2 + 1/4 + i a</c> has the real roots
        /// <c>((-1 &#177; sqrt(2)) / 2)^(1/3)</c> at <c>a = 0</c>, and its radicands are 0 nowhere, being
        /// real at <c>a = 0</c> alone: <see cref="IsARootTurnedOffTheRealLine"/> drops the four roots a
        /// cube root of 1 turns off the real line, and keeps those two.
        /// https://github.com/asc-community/AngouriMath/issues/2921
        /// </remarks>
        private static List<Entity>? AtTheOnlyPointsItCanBeReal(Entity node, IReadOnlyCollection<Variable> symbols)
            => WhereItCanBeReal(node, symbols) is var (t, imaginaryPart) && RealZerosOf(imaginaryPart, t) is { } points
                ? points.Select(point => node.Substitute(t, point).InnerSimplified).ToList()
                : null;

        /// <summary>
        /// For <paramref name="node"/> in one real symbol <c>t</c>, a polynomial in <c>t</c> that is not 0
        /// and that is 0 wherever <paramref name="node"/> is real, as <see cref="AtTheOnlyPointsItCanBeReal"/>
        /// reads it: the imaginary part of the <c>Re + i Im</c> that <paramref name="node"/> is a root, a
        /// logarithm, a real multiple or a sum with a real function of, or whose root it is a number
        /// <c>c</c> times, <c>c^q</c> being real. <see langword="null"/> where it is not of that shape.
        /// </summary>
        private static (Variable T, Entity ImaginaryPart)? WhereItCanBeReal(Entity node, IReadOnlyCollection<Variable> symbols)
        {
            if (node.Vars.Distinct().ToList() is not { Count: 1 } vars || !IsARealSymbol(vars[0], symbols))
                return null;
            var t = vars[0];
            return ImaginaryPartOf(node) is { } imaginaryPart ? (t, imaginaryPart) : null;

            Entity? ImaginaryPartOf(Entity form)
            {
                if (!form.ContainsNode(t))
                    return null;
                if (RealAndImaginaryParts(form, symbols) is { } parts && parts.Im.ContainsNode(t))
                    return parts.Im;
                switch (form)
                {
                    case Sumf(var left, var right):
                        return OtherSide(left, right);
                    case Minusf(var left, var right):
                        return OtherSide(left, right);
                    case Mulf(var left, var right) when IsANonzeroRealNumber(left) || IsANonzeroRealNumber(right):
                        return ImaginaryPartOf(IsANonzeroRealNumber(left) ? right : left);
                    case Divf(var left, var right) when IsANonzeroRealNumber(right):
                        return ImaginaryPartOf(left);
                    case Powf(var radicand, Rational { ERational: var exponent })
                        when exponent.Numerator.Equals(1) && exponent.Denominator.CompareTo(1) > 0:
                        return ImaginaryPartOf(radicand);
                    // c u^(1/q), with c^q a real number other than 0, is real only where its q-th power c^q u is,
                    // so where u is: x^3 = a + i a is answered (a + i a)^(1/3) times each cube root of 1.
                    case Mulf(var left, var right) when (RadicandOfARootTimesAUnit(left, right) ?? RadicandOfARootTimesAUnit(right, left)) is { } radicand:
                        return ImaginaryPartOf(radicand);
                    case Logf(var logBase, var antilogarithm) when logBase == MathS.e:
                        return ImaginaryPartOf(antilogarithm);
                    default:
                        return null;
                }
            }

            static Entity? RadicandOfARootTimesAUnit(Entity number, Entity root)
                => !number.Vars.Any() && root is Powf(var radicand, Rational { ERational: var exponent })
                    && exponent.Numerator.Equals(1) && exponent.Denominator.CompareTo(1) > 0 && exponent.Denominator.CompareTo(MostTurnedRootDegree) <= 0
                    && MathS.Pow(number, Integer.Create(exponent.Denominator)).Simplify() is Real { IsZero: false }
                    ? radicand : null;

            Entity? OtherSide(Entity left, Entity right)
                => IsRealEverywhere(left, symbols) ? ImaginaryPartOf(right)
                    : IsRealEverywhere(right, symbols) ? ImaginaryPartOf(left)
                    : null;
        }

        private const int MostSolvedZeroDegree = 4;

        /// <summary>
        /// The real zeros of <paramref name="polynomial"/>, one with rational coefficients in
        /// <paramref name="t"/>, or <see langword="null"/> where they are not all found. Sturm's count
        /// says how many there are; up to degree <see cref="MostSolvedZeroDegree"/> they are solved
        /// for, and taken only where exactly that many of the roots found are not shown off the real line.
        /// Above it, so are those of each irreducible factor over the rationals, where every factor with a
        /// real zero is of degree <see cref="MostSolvedZeroDegree"/> or less.
        /// </summary>
        private static List<Entity>? RealZerosOf(Entity polynomial, Variable t)
        {
            if (!TreeAnalyzer.TryGetPolynomial(polynomial, t, out var monomials))
                return null;
            var degree = 0;
            foreach (var power in monomials.Keys)
            {
                if (power.Sign < 0 || power.CompareTo(IntegerPolynomial.MaxDegree) > 0)
                    return null;
                degree = Math.Max(degree, power.ToInt32Checked());
            }
            if (degree == 0)
                return null;
            var coefficients = new ERational[degree + 1];
            for (var i = 0; i <= degree; i++)
                coefficients[i] = ERational.Zero;
            // .Key/.Value rather than deconstruction, which netstandard2.0 does not have.
            foreach (var monomial in monomials)
            {
                if (monomial.Value.InnerSimplified is not Rational coefficient)
                    return null;
                coefficients[monomial.Key.ToInt32Checked()] = coefficient.ERational;
            }
            if (RationalPolynomial.Create(coefficients).DistinctRealRootCount() is not { } count)
                return null;
            if (count == 0)
                return new List<Entity>();
            if (degree <= MostSolvedZeroDegree)
                return RealZerosSolvedFor(polynomial, count);
            // Above it, each irreducible factor over the rationals with a real zero is solved for in turn:
            // x^3 = (a^2 - 2)(a^2 - 2 + i (a^3 + a)) has the imaginary part a^5 - a^3 - 2a, a (a^2 - 2) (a^2 + 1).
            // Irreducible factors have no zero in common, so the zeros found are distinct.
            if (Functions.PolynomialFactorization.FactorComplete(polynomial, t) is not { } factorization)
                return null;
            var zeros = new List<Entity>();
            foreach (var part in factorization.Parts)
            {
                if (part.Factor.Degree > MostSolvedZeroDegree)
                {
                    if (RationalPolynomial.FromInteger(part.Factor).DistinctRealRootCount() is not 0)
                        return null;
                    continue;
                }
                if (RealZerosOf(part.Factor.ToEntity(t), t) is not { } ofTheFactor)
                    return null;
                zeros.AddRange(ofTheFactor);
            }
            return zeros.Count == count ? zeros : null;

            List<Entity>? RealZerosSolvedFor(Entity solvedFor, int howMany)
            {
                Set solved;
                using (MathS.Settings.Codomain.Set(Domain.Complex))
                    solved = EquationSolver.SolveBound(solvedFor, t);
                if (solved is not FiniteSet roots || roots.Any(root => root.Vars.Any()))
                    return null;
                var real = roots.Where(root => !IsShownNotReal(root)).ToList();
                return real.Count == howMany ? real : null;
            }
        }

        /// <summary>
        /// Whether <paramref name="re"/> and <paramref name="im"/>, polynomials in one symbol, are 0
        /// together at no real value of it. Every common zero is a zero of their greatest common
        /// divisor, so a divisor that is a number other than 0, or of a sign, leaves none.
        /// </summary>
        /// <remarks>
        /// <c>x^3 + 1 = (a^2 + 1/2 + i a)^2</c> is answered with a cube root of unity times
        /// <c>((a^2 + 1/2 + i a)^2 - 1)^(1/3)</c>, whose radicand is <c>a^4 - 3/4 + i (2 a^3 + a)</c>.
        /// Neither part has a sign, but the imaginary part is 0 at <c>a = 0</c> alone, where the real part
        /// is <c>-3/4</c>, and the two are coprime.
        /// https://github.com/asc-community/AngouriMath/issues/2921
        /// </remarks>
        private static bool HaveNoRealZeroInCommon(Entity re, Entity im, IReadOnlyCollection<Variable> symbols)
        {
            if (re.Vars.Concat(im.Vars).Distinct().Count() != 1 || MathS.Polynomials.Gcd(re, im) is not { } divisor)
                return false;
            if (!divisor.Vars.Any())
                return divisor.Evaled is Real { IsZero: false };
            return SignOf(divisor, symbols) is Sign.Positive or Sign.Negative;
        }

        /// <summary>
        /// Whether <paramref name="node"/> is shown not a positive real number at any real value of its
        /// symbols, where its logarithm is not real: a number that is not positive times a positive
        /// function, a node real nowhere, and <c>v &#177; sqrt(w)</c> with <c>v</c> negative and
        /// <c>v^2 - w</c> positive everywhere. That last is <c>v</c> and an imaginary number where
        /// <c>w</c> is negative and has the sign of <c>v</c> where it is not, <c>sqrt(w)</c> being smaller
        /// than <c>|v|</c>: <c>e^x + e^(-x) = -(a^2 + 3)</c> is answered
        /// <c>ln((-(a^2 + 3) &#177; sqrt((a^2 + 3)^2 - 4)) / 2)</c>, real at no real <c>a</c>.
        /// </summary>
        private static bool IsNeverPositive(Entity node, IReadOnlyCollection<Variable> symbols)
        {
            if (PhaseOf(node, symbols) is { } phase && IsShownNotReal(MathS.Ln(phase)) || IsRealNowhere(node, symbols))
                return true;
            switch (node)
            {
                case Divf(var left, var right) when IsAPositiveNumber(right):
                    return IsNeverPositive(left, symbols);
                case Mulf(var left, var right) when IsAPositiveNumber(left):
                    return IsNeverPositive(right, symbols);
                case Mulf(var left, var right) when IsAPositiveNumber(right):
                    return IsNeverPositive(left, symbols);
                case Sumf(var v, var root) when SquareRoot(root) is { } of:
                    return IsBelowARoot(v, of.K, of.W, subtracted: false);
                case Sumf(var root, var v) when SquareRoot(root) is { } of:
                    return IsBelowARoot(v, of.K, of.W, subtracted: false);
                case Minusf(var v, var root) when SquareRoot(root) is { } of:
                    return IsBelowARoot(v, of.K, of.W, subtracted: true);
                // v + c m, with v real and negative and c m an imaginary number times a real, is real only
                // as v: x^8 + x^4 + a^2 + 2 a + 5/4 = 0 is answered (-1/2 - i (a + 1))^(1/4), real nowhere.
                case Sumf or Minusf or Mulf or Divf when RealAndImaginaryParts(node, symbols) is { } parts && SignOf(parts.Re, symbols) is Sign.Negative:
                    return true;
                // log(b, w) for b above 1 is negative where w is in (0, 1) and not real where w is not
                // positive: 2^(x^2) = 1/2 - 1/(a^2 + 1) is answered sqrt(log(2, 1/2 - 1/(a^2 + 1))).
                case Logf(var logBase, var antilogarithm) when logBase == MathS.e || IsAPositiveNumber(logBase - 1):
                    return IsRealEverywhere(antilogarithm, symbols) && SignOf(antilogarithm - 1, symbols) is Sign.Negative;
                default:
                    return false;
            }

            // v + k sqrt(w), with v and w real, is not real where w is negative. Where it is not, the sum is
            // negative: when |k sqrt(w)| < |v| and v is negative; when v and k are both negative, as in
            // e^(2 x) + e^x + c = 0's ln((-1 - sqrt(1 - 4 c)) / 2); and when k is negative and
            // k sqrt(w) is above |v| in size, as in sinh(x) = a's ln((2 a - sqrt(4 a^2 + 4)) / 2).
            bool IsBelowARoot(Entity v, Entity k, Entity w, bool subtracted)
            {
                if (!IsRealEverywhere(v, symbols) || !IsRealEverywhere(w, symbols))
                    return false;
                var negative = SignOf(v, symbols) is Sign.Negative;
                return negative && SignOf(v * v - k * k * w, symbols) is Sign.Positive
                    || IsAPositiveNumber(subtracted ? k : -k) && (negative || SignOf(k * k * w - v * v, symbols) is Sign.Positive);
            }
        }

        /// <summary>
        /// <paramref name="node"/> as <c>Re + i Im</c>, each real at every real value of the symbols: a sum
        /// of terms each real everywhere or a number times one, and real multiples of such sums,
        /// read as written or once expanded; <see langword="null"/> where it is not shown to be that. The
        /// node is real only where <c>Im</c> is 0, and is <c>Re</c> there.
        /// </summary>
        private static (Entity Re, Entity Im)? RealAndImaginaryParts(Entity node, IReadOnlyCollection<Variable> symbols)
        {
            if (Read(node) is { } parts)
                return (parts.Re.InnerSimplified, parts.Im.InnerSimplified);
            if (node.Complexity > MostNodesToExpand)
                return null;
            var expanded = node.Expand().InnerSimplified;
            return expanded != node && Read(expanded) is { } expandedParts
                ? (expandedParts.Re.InnerSimplified, expandedParts.Im.InnerSimplified) : null;

            (Entity Re, Entity Im)? Read(Entity form)
            {
                if (IsRealEverywhere(form, symbols))
                    return (form, Integer.Zero);
                if (!form.Vars.Any())
                    return PartsOf(form);
                switch (form)
                {
                    case Sumf(var left, var right):
                        return Read(left) is { } l && Read(right) is { } r ? (l.Re + r.Re, l.Im + r.Im) : null;
                    case Minusf(var left, var right):
                        return Read(left) is { } l2 && Read(right) is { } r2 ? (l2.Re - r2.Re, l2.Im - r2.Im) : null;
                    // A number times a real, as Expand leaves (1 + 2i) a^2.
                    case Mulf(var c, var m) when !c.Vars.Any() && IsRealEverywhere(m, symbols):
                        return PartsOf(c) is var (cr, ci) ? (cr * m, ci * m) : null;
                    case Mulf(var m, var c) when !c.Vars.Any() && IsRealEverywhere(m, symbols):
                        return PartsOf(c) is var (cr2, ci2) ? (cr2 * m, ci2 * m) : null;
                    case Mulf(var k, var rest) when IsANonzeroRealNumber(k):
                        return Read(rest) is { } p ? (k * p.Re, k * p.Im) : null;
                    case Mulf(var rest, var k) when IsANonzeroRealNumber(k):
                        return Read(rest) is { } p2 ? (k * p2.Re, k * p2.Im) : null;
                    case Divf(var rest, var k) when IsANonzeroRealNumber(k):
                        return Read(rest) is { } p3 ? (p3.Re / k, p3.Im / k) : null;
                    // And a number off the real line: a system's row has a / (1 - i).
                    case Mulf(var c3, var rest) when !c3.Vars.Any():
                        return Times(PartsOf(c3), Read(rest));
                    case Mulf(var rest, var c4) when !c4.Vars.Any():
                        return Times(PartsOf(c4), Read(rest));
                    case Divf(var rest, var c5) when !c5.Vars.Any() && c5.Evaled is Complex { IsFinite: true, IsZero: false }:
                        return PartsOf(c5) is var (cr5, ci5) && cr5 * cr5 + ci5 * ci5 is var size ? Times((cr5 / size, -ci5 / size), Read(rest)) : null;
                    default:
                        return null;
                }
            }

            static (Entity Re, Entity Im)? Times((Entity Re, Entity Im)? number, (Entity Re, Entity Im)? parts)
                => number is var (a, b) && parts is var (re, im) ? (a * re - b * im, a * im + b * re) : null;
        }

        /// <summary><paramref name="node"/> as <c>k sqrt(w)</c>, for a real number <c>k</c> that is not 0.</summary>
        private static (Entity K, Entity W)? SquareRoot(Entity node)
            => node switch
            {
                Powf(var w, Rational { ERational: var exponent }) when exponent.Equals(ERational.FromInt32(1).Divide(2)) => (Integer.One, w),
                Mulf(var k, Powf(var w, Rational { ERational: var exponent })) when exponent.Equals(ERational.FromInt32(1).Divide(2)) && IsANonzeroRealNumber(k) => (k, w),
                Mulf(Powf(var w, Rational { ERational: var exponent }), var k) when exponent.Equals(ERational.FromInt32(1).Divide(2)) && IsANonzeroRealNumber(k) => (k, w),
                _ => null,
            };

        /// <summary>
        /// Whether <paramref name="node"/> is shown not a positive real number at any real value of its
        /// symbols, though it may be 0, where its logarithm has no value: a positive number times
        /// <c>u + v</c>, where each term is real or imaginary at every real value of the symbols, so
        /// that the sum is positive only where both are real, and where both are the sum is shown not
        /// positive. A term is one of
        /// <list type="bullet">
        /// <item>real everywhere;</item>
        /// <item><c>k sqrt(r)</c> with <c>r</c> real everywhere, real where <c>r</c> is not negative and
        /// imaginary, never 0, where it is;</item>
        /// <item><c>c m</c> with <c>c</c> an imaginary number and <c>m</c> real everywhere, real only as 0.</item>
        /// </list>
        /// </summary>
        /// <remarks>
        /// <c>sinh(x)^2 = s</c> is answered <c>ln((&#177;sqrt(4 s) &#8723; sqrt((&#8723;sqrt(4 s))^2 + 4)) / 2)</c>,
        /// two of which are real at no real <c>s</c>: where <c>s</c> is negative the first root is
        /// imaginary and the second real or imaginary, and where it is not, <c>sqrt(4 s) - sqrt(4 s + 4)</c>
        /// is negative. So <c>sinh(x)^2 = -(a^2 + 1)</c> has no real root, and <c>sinh(x)^2 = a</c> two.
        /// Not <see cref="IsNeverPositive"/>, which an even root also reads, as <c>sqrt(0)</c> is real.
        /// https://github.com/asc-community/AngouriMath/issues/2921
        /// </remarks>
        private static bool IsNotPositiveWhereRealOrImaginary(Entity node, IReadOnlyCollection<Variable> symbols)
        {
            switch (node)
            {
                case Divf(var left, var right) when IsAPositiveNumber(right):
                    return IsNotPositiveWhereRealOrImaginary(left, symbols);
                case Mulf(var left, var right) when IsAPositiveNumber(left):
                    return IsNotPositiveWhereRealOrImaginary(right, symbols);
                case Mulf(var left, var right) when IsAPositiveNumber(right):
                    return IsNotPositiveWhereRealOrImaginary(left, symbols);
                case Sumf(var left, var right):
                    return Term(left, negated: false) is { } u && Term(right, negated: false) is { } v && (NotPositive(u, v) || NotPositive(v, u));
                case Minusf(var left, var right):
                    return Term(left, negated: false) is { } p && Term(right, negated: true) is { } q && (NotPositive(p, q) || NotPositive(q, p));
                default:
                    return false;
            }

            // Kind 0: real, Of the term. Kind 1: K sqrt(Of). Kind 2: an imaginary number times a real Of.
            (int Kind, Entity K, Entity Of)? Term(Entity term, bool negated)
            {
                // A root first, whose k gives its sign where it is real.
                if (SquareRoot(term) is { } root && IsRealEverywhere(root.W, symbols))
                    return (1, negated ? -root.K : root.K, root.W);
                if (IsRealEverywhere(term, symbols))
                    return (0, Integer.One, negated ? -term : term);
                if (IsImaginaryTimesReal(term, symbols))
                    return (2, Integer.One, term);
                return null;
            }

            // Whether u + v is not positive wherever both are real.
            bool NotPositive((int Kind, Entity K, Entity Of) u, (int Kind, Entity K, Entity Of) v)
            {
                var vNotPositive = v.Kind switch
                {
                    0 => SignOf(v.Of, symbols) is Sign.Negative or Sign.NotPositive || RangeOf(v.Of, symbols, 0) is (_, { Sign: <= 0 }),
                    1 => IsAPositiveNumber(-v.K),
                    _ => true,
                };
                switch (u.Kind)
                {
                    // Imaginary and not 0 everywhere: never real.
                    case 1 when SignOf(u.Of, symbols) is Sign.Negative:
                        return true;
                    // Real only as 0, where the sum is v.
                    case 2:
                        return vNotPositive;
                    // k sqrt(r) with k negative, and v not positive.
                    case 1 when IsAPositiveNumber(-u.K) && vNotPositive:
                        return true;
                    // k sqrt(r) with k positive, and v = k' sqrt(w) with k' negative and k'^2 w at least k^2 r.
                    case 1 when IsAPositiveNumber(u.K) && v.Kind == 1 && IsAPositiveNumber(-v.K):
                        return IsNotNegative(v.K * v.K * v.Of - u.K * u.K * u.Of);
                    // k sqrt(r) with k positive, and v not positive with v^2 at least k^2 r.
                    case 1 when IsAPositiveNumber(u.K) && v.Kind == 0 && vNotPositive:
                        return IsNotNegative(v.Of * v.Of - u.K * u.K * u.Of);
                    default:
                        return false;
                }
            }

            // Expanded before SignOf expands it again, as one expansion leaves -(1 - a^2) / (1/4) whole, where
            // sinh(x)^2 = a^2 - 1 compares 4 (a^2 - 1) + 4 with it. A bound with an end at 0 is read here too,
            // which SignOf leaves to the expansion: 1 - sqrt(a^2 + 1) is in [-oo, 0].
            bool IsNotNegative(Entity difference)
            {
                if (difference.Complexity > 2 * MostNodesToExpand)
                    return false;
                var expanded = difference.Expand().InnerSimplified;
                return SignOf(expanded, symbols) is Sign.Positive or Sign.NotNegative
                    || RangeOf(difference, symbols, 0) is ({ Sign: >= 0 }, _) || RangeOf(expanded, symbols, 0) is ({ Sign: >= 0 }, _);
            }
        }

        /// <summary>
        /// Whether <paramref name="node"/> is <c>c m</c>, with <c>c</c> an imaginary number that is not 0
        /// and <c>m</c> real everywhere, so imaginary or 0 at every real value of its symbols.
        /// </summary>
        private static bool IsImaginaryTimesReal(Entity node, IReadOnlyCollection<Variable> symbols)
            => node is Mulf(var left, var right)
                && (IsAnImaginaryNumber(left) && IsRealEverywhere(right, symbols) || IsAnImaginaryNumber(right) && IsRealEverywhere(left, symbols)
                    || IsANonzeroRealNumber(left) && IsImaginaryTimesReal(right, symbols) || IsANonzeroRealNumber(right) && IsImaginaryTimesReal(left, symbols));

        private static bool IsAnImaginaryNumber(Entity node)
            => !node.Vars.Any() && Numerics.PreciseEvaluation.Of(node, NeverRealDigits) is { IsFinite: true } value
                && value.Re.IsZero && value.Im.Mignitude.Sign > 0;

        /// <summary>
        /// Whether <paramref name="node"/> is real at every real value of its symbols and shown above 1
        /// everywhere or below -1 everywhere, where neither arcsin nor arccos of it is real.
        /// </summary>
        private static bool IsOutsideTheUnitInterval(Entity node, IReadOnlyCollection<Variable> symbols)
            => IsRealEverywhere(node, symbols)
                && (SignOf(node - 1, symbols) is Sign.Positive || SignOf(node + 1, symbols) is Sign.Negative);

        private static bool IsAPositiveNumber(Entity node)
            => !node.Vars.Any() && Numerics.PreciseEvaluation.Of(node, NeverRealDigits) is { IsFinite: true, IsReal: true } value
                && value.Re.Low.Sign > 0;

        internal static bool IsAPositiveNumberOtherThanOne(Entity node)
            => IsAPositiveNumber(node) && Numerics.PreciseEvaluation.Of(node - 1, NeverRealDigits) is { IsFinite: true } distance
                && distance.Re.Mignitude.Sign > 0;

        /// <summary>
        /// <paramref name="node"/> with each whole parameter <c>n</c> of this scope put to 0 in an
        /// exponent of <c>e</c> that moves by a whole multiple of <c>2 pi i</c> with it, which leaves
        /// the power as it was: <c>e^(1 + 2 pi i n_1)</c> is <c>e</c> at every whole <c>n_1</c>.
        /// </summary>
        private static Entity WithoutWholeTurns(Entity node)
            => current is not { } scope ? node : node.Replace(child =>
            {
                if (child is not Powf(var @base, var exponent) || @base != MathS.e)
                    return child;
                var turned = exponent;
                foreach (var n in exponent.Vars.Distinct().ToList())
                    if (scope.SetOf(n) is { } set && IsWhole(set)
                        && (turned.Differentiate(n) / (2 * MathS.pi * MathS.i)).InnerSimplified is Integer)
                        turned = turned.Substitute(n, Integer.Zero);
                return ReferenceEquals(turned, exponent) ? child : MathS.Pow(MathS.e, turned.InnerSimplified);
            });

        /// <summary>
        /// Whether each name in <paramref name="node"/> is real: one of <paramref name="symbols"/>, or a
        /// parameter of this scope ranging over the reals or the whole numbers.
        /// </summary>
        internal static bool HasOnlyRealNames(Entity node, IReadOnlyCollection<Variable> symbols)
            => node.Vars.All(symbol => IsARealSymbol(symbol, symbols));

        /// <summary>
        /// Whether <paramref name="node"/> is real wherever it is defined at a real <paramref name="x"/>, as
        /// <see cref="TreeAnalyzer.IsRealValued"/> says, with each parameter of this scope in it that ranges
        /// over the reals or the whole numbers known real: <c>abs(pi/6 + 2 pi n_1 - 2 y)</c> is, for a real y.
        /// </summary>
        internal static bool IsRealWithItsParameters(Entity node, Variable x)
        {
            if (current is not { } scope)
                return TreeAnalyzer.IsRealValued(node, x);
            var real = node.Vars.Distinct().Where(name => name != x && scope.SetOf(name) is { } set && (IsWhole(set) || IsOfTheReals(set)))
                .Select(name => name.In(Core.Domain.Real)).ToList();
            return real.Count == 0 ? TreeAnalyzer.IsRealValued(node, x)
                : TreeAnalyzer.Assuming(real.Aggregate((all, one) => all & one), () => TreeAnalyzer.IsRealValued(node, x));
        }

        /// <summary>
        /// <paramref name="solve"/> run, over the reals, with <paramref name="x"/> and each name in
        /// <paramref name="statement"/> known real, other than a parameter of this scope that ranges off
        /// the real line; as it is otherwise.
        /// </summary>
        /// <remarks>
        /// Over the reals a statement's names are real: <c>x^2 + y^2 + 1 = 0</c> has no root and
        /// <c>x = i y</c> only <c>0</c>, at <c>y = 0</c>. A system has its unknowns and its symbols known
        /// real while it is solved, and one statement did not, so a modulus or a power of a positive
        /// number whose argument has another name in it was inverted over the complex numbers:
        /// <c>abs(x - y) = 2</c> was <c>{ 2 e^(i r_1) + y }</c>, real at two <c>r_1</c> only, where it is
        /// <c>{ y + 2, y - 2 }</c>, and <c>e^(x + y) = e^2</c> was <c>2 + 2 pi i n - y</c> for every
        /// whole <c>n</c>, where it is <c>2 - y</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        internal static T WithItsNamesReal<T>(Entity statement, Variable x, Func<T> solve)
        {
            if (MathS.Settings.Codomain.Value != Core.Domain.Real)
                return solve();
            var real = statement.Vars.Append(x).Distinct()
                .Where(name => current?.SetOf(name) is not { } set || IsWhole(set) || IsOfTheReals(set))
                .Select(name => name.In(Core.Domain.Real)).ToList();
            return TreeAnalyzer.Assuming(real.Aggregate((all, one) => all & one), solve);
        }

        /// <summary>
        /// Whether <paramref name="symbol"/> ranges over the reals or a part of them: one of
        /// <paramref name="symbols"/>, or a parameter of this scope over the reals or the whole numbers.
        /// </summary>
        private static bool IsARealSymbol(Variable symbol, IReadOnlyCollection<Variable> symbols)
            => symbols.Contains(symbol)
                || current is { } scope && scope.SetOf(symbol) is { } set && (IsWhole(set) || IsOfTheReals(set));

        private static bool IsANonzeroRealNumber(Entity node)
            => !node.Vars.Any() && Numerics.PreciseEvaluation.Of(node, NeverRealDigits) is { IsFinite: true, IsReal: true } value
                && value.Re.Mignitude.Sign > 0;

        /// <summary>
        /// For <paramref name="node"/> linear in each of its symbols, with numbers for slopes,
        /// whether it is real nowhere; <see langword="null"/> where it is not such a line.
        /// </summary>
        private static bool? IsLinearAndRealNowhere(Entity node)
        {
            // Arithmetic only: the derivative of a step such as sgn or floor is 0 where it has one,
            // and i + i sgn(t) is not the line i, being 0 at every negative t.
            if (node.Nodes.Any(child => child.Vars.Any() && child is not (Variable or Sumf or Minusf or Mulf or Divf or Powf(_, Integer))))
                return null;
            var constant = node;
            Entity? wholeSlope = null;
            foreach (var symbol in node.Vars.Distinct().ToList())
            {
                var step = node.Differentiate(symbol).InnerSimplified;
                if (step.Vars.Any())
                    return null;
                constant = constant.Substitute(symbol, Integer.Zero);
                if (IsShownReal(step))
                    continue;
                // A slope off the real line in a real symbol makes the line real at one point of it.
                if (current?.SetOf(symbol) is not { } set || !IsWhole(set) || wholeSlope is not null)
                    return false;
                wholeSlope = step;
            }
            constant = constant.InnerSimplified;
            if (wholeSlope is null)
                return IsShownNotReal(constant);
            if (Numerics.PreciseEvaluation.Of(constant, NeverRealDigits) is not { IsFinite: true } c
                || Numerics.PreciseEvaluation.Of(wholeSlope, NeverRealDigits) is not { IsFinite: true } k
                || k.Im.Mignitude.Sign <= 0)
                return false;
            // The imaginary part is 0 at n = -Im(c) / Im(k) alone, enclosed here by its four corners, each
            // carried to more digits than the enclosures have; real at no whole n where that is strictly
            // between two whole numbers, by more than the enclosures are wide.
            var digits = EContext.ForPrecision(2 * NeverRealDigits);
            var corners = new[] { c.Im.Low, c.Im.High }.SelectMany(im => new[] { k.Im.Low, k.Im.High }.Select(slope => im.Negate().Divide(slope, digits))).ToList();
            var (low, high) = (corners.Min()!, corners.Max()!);
            var below = Floor(low);
            var margin = EDecimal.FromString("1e-" + (NeverRealDigits / 2));
            return Floor(high).Equals(below)
                && low.Subtract(EDecimal.FromEInteger(below)).CompareTo(margin) > 0
                && EDecimal.FromEInteger(below.Add(1)).Subtract(high).CompareTo(margin) > 0;

            static EInteger Floor(EDecimal value) => value.ToEInteger().Subtract(value.Sign < 0 && !value.IsInteger() ? 1 : 0);
        }

        /// <summary>
        /// A number <c>w</c>, with no symbol in it and not 0, such that <paramref name="node"/> is
        /// <c>w</c> times a positive real function at every real value of its symbols where it has a
        /// value; or <see langword="null"/> where that is not shown. A root <c>u^(1/q)</c> of a
        /// <c>u</c> negative everywhere is principal for an even <c>q</c>, <c>e^(i pi / q)</c> times
        /// a positive function, and real for an odd <c>q</c> up to 9, as the evaluator has it.
        /// </summary>
        private static Entity? PhaseOf(Entity node, IReadOnlyCollection<Variable> symbols)
        {
            if (!node.Vars.Any())
                return Numerics.PreciseEvaluation.Of(node, NeverRealDigits) is { IsFinite: true } value
                    && (value.Re.Mignitude.Sign > 0 || value.Im.Mignitude.Sign > 0) ? node : null;
            switch (SignOf(node, symbols))
            {
                case Sign.Positive:
                    return Integer.One;
                case Sign.Negative:
                    return Integer.MinusOne;
            }
            switch (node)
            {
                case Providedf(var expression, _):
                    return PhaseOf(expression, symbols);
                case Mulf(var left, var right):
                    return PhaseOf(left, symbols) is { } l && PhaseOf(right, symbols) is { } r ? l * r : null;
                case Divf(var left, var right):
                    return PhaseOf(left, symbols) is { } dividend && PhaseOf(right, symbols) is { } divisor ? dividend / divisor : null;
                case Powf(var @base, Integer { EInteger: var power }) when power.Abs().CompareTo(9) <= 0:
                    return PhaseOf(@base, symbols) is { } b ? MathS.Pow(b, Integer.Create(power)) : null;
                case Powf(var radicand, Rational { ERational: var exponent })
                    when exponent.Numerator.Equals(1) && exponent.Denominator.CompareTo(1) > 0 && exponent.Denominator.CompareTo(9) <= 0:
                    return SignOf(radicand, symbols) switch
                    {
                        Sign.Negative when exponent.Denominator.IsEven => MathS.Pow(MathS.e, MathS.i * MathS.pi / Integer.Create(exponent.Denominator)),
                        Sign.Negative => Integer.MinusOne,
                        Sign.Positive => Integer.One,
                        _ => null,
                    };
                default:
                    return null;
            }
        }

        /// <summary>
        /// Whether <paramref name="node"/> is real at every real value of its symbols where it has
        /// a value: built from real numbers and those symbols by arithmetic, whole powers, odd
        /// roots, square roots of what is not negative, powers of <c>e</c> and moduli.
        /// </summary>
        private static bool IsRealEverywhere(Entity node, IReadOnlyCollection<Variable> symbols)
        {
            if (!node.Vars.Any())
                return IsShownReal(node);
            switch (node)
            {
                case Variable symbol:
                    return IsARealSymbol(symbol, symbols);
                case Providedf(var expression, _):
                    return IsRealEverywhere(expression, symbols);
                case Sumf or Minusf or Mulf or Divf:
                    return IsRealEverywhere(node.DirectChildren[0], symbols) && IsRealEverywhere(node.DirectChildren[1], symbols);
                // (k sqrt(r))^(2 j) is k^(2 j) r^j, real whatever the sign of r, and (c m)^(2 j) for an imaginary c
                // is real too: sinh(x)^2 = -(a^2 + 1) is answered through sqrt((-sqrt(-4 (a^2 + 1)))^2 + 4).
                case Powf(var @base, Integer { EInteger: var power })
                    when power.IsEven && (SquareRoot(@base) is { } root && IsRealEverywhere(root.W, symbols) || IsImaginaryTimesReal(@base, symbols)):
                    return true;
                case Powf(var @base, Integer):
                    return IsRealEverywhere(@base, symbols);
                case Powf(var @base, var exponent) when @base == MathS.e || IsAPositiveNumber(@base):
                    return IsRealEverywhere(exponent, symbols);
                case Powf(var radicand, Rational { ERational: var exponent })
                    when exponent.Numerator.Equals(1) && exponent.Denominator.CompareTo(1) > 0 && exponent.Denominator.CompareTo(9) <= 0:
                    return exponent.Denominator.IsEven
                        ? SignOf(radicand, symbols) is Sign.Positive or Sign.NotNegative
                        : IsRealEverywhere(radicand, symbols);
                case Absf:
                    return true;
                // Real at a real argument where they have a value.
                case Sinf(var argument):
                    return IsRealEverywhere(argument, symbols);
                case Cosf(var argument):
                    return IsRealEverywhere(argument, symbols);
                case Tanf(var argument):
                    return IsRealEverywhere(argument, symbols);
                case Cotanf(var argument):
                    return IsRealEverywhere(argument, symbols);
                case Arctanf(var argument):
                    return IsRealEverywhere(argument, symbols);
                case Arccotanf(var argument):
                    return IsRealEverywhere(argument, symbols);
                default:
                    return false;
            }
        }

        internal enum Sign { Positive, NotNegative, Negative, NotPositive }

        /// <summary>
        /// The sign of <paramref name="value"/> minus <paramref name="end"/>, a number, wherever
        /// <paramref name="value"/> has one, every symbol taken as complex but the whole
        /// parameters of the solve being run; or <see langword="null"/> where it is not shown. The
        /// numbers in the difference are gathered into one first, so that <c>abs(a) + 2</c> is
        /// shown above <c>pi / 2</c>, <c>2 - pi / 2</c> being positive, and <c>-(abs(a) + 2)</c>,
        /// expanded, below <c>-pi / 2</c>. A sign is shown for a real difference only, so a value
        /// with one is real.
        /// </summary>
        internal static Sign? SignAgainst(Entity value, Entity end)
        {
            var difference = new Minusf(value, end);
            if (SignWithTheNumbersGathered(difference) is { } sign)
                return sign;
            return difference.Complexity <= MostNodesToExpand ? SignWithTheNumbersGathered(difference.Expand()) : null;

            static Sign? SignWithTheNumbersGathered(Entity sum)
            {
                Entity? symbolic = null, numeric = null;
                foreach (var term in Sumf.LinearChildren(sum))
                    if (term.Vars.Any())
                        symbolic = symbolic is null ? term : new Sumf(symbolic, term);
                    else
                        numeric = numeric is null ? term : new Sumf(numeric, term);
                return symbolic is null ? null
                    : SignOf(numeric is null ? symbolic : new Sumf(symbolic, numeric), Array.Empty<Variable>());
            }
        }

        /// <summary>
        /// <paramref name="expression"/> with each logarithm of <c>c b^r</c> to its own base <c>b</c>, for positive numbers
        /// <c>b</c> and <c>c</c> and an <c>r</c> real at every real value of its names, written <c>log(b, c) + r</c>, the same
        /// number: over the reals a root <c>e^(a^2)</c> makes <c>ln(x) &gt;= 0</c> into <c>a^2 &gt;= 0</c>, which holds everywhere.
        /// https://github.com/asc-community/AngouriMath/issues/3107
        /// </summary>
        internal static Entity WithLogarithmsOfPowers(Entity expression)
            => expression.Nodes.Any(node => node is Logf)
                ? expression.Replace(static node => node is Logf(var @base, var antilogarithm) && IsAPositiveNumberOtherThanOne(@base)
                    ? LogarithmOf(antilogarithm, @base) ?? LogarithmOf(antilogarithm.Expand().InnerSimplified, @base)
                        ?? LogarithmOf(WithOppositesCancelled(antilogarithm), @base) ?? node : node)
                : expression;

        /// <summary>
        /// <paramref name="node"/> without the terms and the factors with a name in them that it both has and takes away, the
        /// same number wherever <paramref name="node"/> has a value: <c>e^5 + a - a</c> is <c>e^5</c>, and <c>a * e^2 / a</c>,
        /// which has none at <c>a = 0</c>, is <c>e^2</c>. A root put into the equation it solves leaves such pairs.
        /// </summary>
        internal static Entity WithOppositesCancelled(Entity node)
        {
            List<Entity> plus = new(), minus = new();
            Terms(node, true);
            Entity sum = Integer.Zero;
            foreach (var term in plus)
                sum = sum is Integer { IsZero: true } ? term : sum + term;
            foreach (var term in minus)
                sum -= term;
            return sum.InnerSimplified;

            void Terms(Entity part, bool added)
            {
                if (part is Sumf(var left, var right))
                {
                    Terms(left, added);
                    Terms(right, added);
                }
                else if (part is Minusf(var first, var second))
                {
                    Terms(first, added);
                    Terms(second, !added);
                }
                else
                    AddOrCancel(OverCommonFactors(part), added ? plus : minus, added ? minus : plus);
            }

            static Entity OverCommonFactors(Entity term)
            {
                if (term is not (Mulf or Divf))
                    return term;
                List<Entity> above = new(), below = new();
                Factors(term, true);
                var numerator = above.Aggregate((Entity)Integer.One, (product, factor) => product == Integer.One ? factor : product * factor);
                return below.Aggregate(numerator, (quotient, factor) => quotient / factor);

                void Factors(Entity part, bool multiplied)
                {
                    if (part is Mulf(var left, var right))
                    {
                        Factors(left, multiplied);
                        Factors(right, multiplied);
                    }
                    else if (part is Divf(var dividend, var divisor))
                    {
                        Factors(dividend, multiplied);
                        Factors(divisor, !multiplied);
                    }
                    else
                        AddOrCancel(part, multiplied ? above : below, multiplied ? below : above);
                }
            }

            static void AddOrCancel(Entity part, List<Entity> to, List<Entity> opposite)
            {
                if (!part.Vars.Any() || !opposite.Remove(part))
                    to.Add(part);
            }
        }

        private static Entity? LogarithmOf(Entity antilogarithm, Entity @base)
        {
            if (Factors(antilogarithm) is not var (multiple, exponent)
                || !IsRealEverywhere(exponent, exponent.Vars.ToList()))
                return null;
            multiple = multiple.InnerSimplified;
            return multiple == Integer.One ? exponent : IsAPositiveNumber(multiple) ? new Logf(@base, multiple) + exponent : null;

            // The number and the exponent of the base in a product or a quotient of numbers and powers of the base.
            (Entity Multiple, Entity Exponent)? Factors(Entity node)
                => node switch
                {
                    Powf(var powerBase, var exponent) when powerBase == @base => (Integer.One, exponent),
                    Mulf(var left, var right) when Factors(left) is var (c, r) && Factors(right) is var (d, s) => (c * d, r + s),
                    Divf(var left, var right) when Factors(left) is var (c, r) && Factors(right) is var (d, s) => (c / d, r - s),
                    _ when !node.Vars.Any() => (node, Integer.Zero),
                    _ => null,
                };
        }

        /// <summary>
        /// Whether <paramref name="order"/>, a comparison, is shown to hold at every real value of its names where
        /// both sides have a value, by the sign of their difference: <c>y^2 &gt;= 0</c> and <c>4 + y - y &gt;= 0</c> do.
        /// </summary>
        internal static bool IsShownToHoldWhereDefined(Entity order)
        {
            var (difference, strictly) = order switch
            {
                GreaterOrEqualf(var left, var right) => (new Minusf(left, right), false),
                Greaterf(var left, var right) => (new Minusf(left, right), true),
                LessOrEqualf(var left, var right) => (new Minusf(right, left), false),
                Lessf(var left, var right) => (new Minusf(right, left), true),
                _ => ((Entity?)null, false),
            };
            if (difference is null)
                return false;
            var names = difference.Vars.ToList();
            var sign = SignOf(difference, names);
            // An end of 0 is a sign when the order is not strict: 1 - abs(sin(y)) is in [0, 1].
            return sign is Sign.Positive || !strictly && (sign is Sign.NotNegative
                || RangeOf(difference, names, 0) is ({ } low, _) && low.Sign >= 0);
        }

        /// <summary>
        /// Whether <paramref name="node"/> is shown real and within <c>[-1, 1]</c> at every real value of its names,
        /// a parameter of the scope open within its interval.
        /// </summary>
        internal static bool IsShownWithinOne(Entity node)
            => RangeOf(node, node.Vars.ToList(), 0) is ({ } low, { } high)
                && low.CompareTo(EDecimal.FromInt32(-1)) >= 0 && high.CompareTo(EDecimal.One) <= 0;

        /// <summary>
        /// The sign of <paramref name="node"/> at every real value of its symbols where it has a
        /// value, or <see langword="null"/> where it is not shown: from the signs of numbers, even
        /// powers and moduli of real nodes and powers of <c>e</c>, through sums, products and
        /// quotients. Where that does not decide a polynomial, its expansion is read the same way,
        /// so that <c>t^2 - 4 (t^2 + 1)</c> is <c>-3 t^2 - 4</c>, negative.
        /// </summary>
        private static Sign? SignOf(Entity node, IReadOnlyCollection<Variable> symbols, int squaresCompleted = 0)
        {
            if (ReadSign(node) is { } sign)
                return sign;
            if (node.Complexity > MostNodesToExpand || !node.Vars.Any())
                return null;
            var expanded = node.Expand().InnerSimplified;
            if (expanded.Complexity > 4 * MostNodesToExpand)
                return null;
            if (expanded != node && ReadSign(expanded) is { } expandedSign)
                return expandedSign;
            // Expanding leaves a^4 - a^4 standing, which gathering by powers cancels.
            if (Gathered(expanded, 0) is { } gathered && gathered != expanded)
            {
                if (ReadSign(gathered) is { } gatheredSign)
                    return gatheredSign;
                expanded = gathered;
            }
            return squaresCompleted < MostSquaresCompleted ? CompletedSquareSign(expanded, symbols, squaresCompleted) : null;

            // The structure's sign, and where it has none a bound's: 2 + sin(a) is at least 1, and
            // (2 a)^2 - 4 (a^2 + 2 + sin(a)), expanded, at most -4.
            Sign? ReadSign(Entity form) => StructuralSignOf(form, symbols) ?? RangeSign(form, symbols);
        }

        /// <summary>
        /// <paramref name="node"/>, a polynomial in its symbols, gathered by the powers of each in
        /// turn, with each coefficient that comes to 0 left out; <see langword="null"/> where it is not
        /// a polynomial with whole powers that are not negative.
        /// </summary>
        private static Entity? Gathered(Entity node, int depth)
        {
            if (node.Vars.FirstOrDefault() is not { } symbol)
                return node.InnerSimplified;
            if (depth > MostSquaresCompleted || !TreeAnalyzer.TryGetPolynomial(node, symbol, out var monomials)
                || monomials.Keys.Any(power => power.Sign < 0 || power.CompareTo(MostGatheredPower) > 0))
                return null;
            Entity sum = Integer.Zero;
            // .Key/.Value rather than deconstruction, which netstandard2.0 does not have.
            foreach (var monomial in monomials.OrderByDescending(monomial => monomial.Key))
            {
                if (Gathered(monomial.Value, depth + 1) is not { } coefficient)
                    return null;
                if (coefficient is Integer { IsZero: true })
                    continue;
                var term = monomial.Key.IsZero ? coefficient : coefficient * MathS.Pow(symbol, Integer.Create(monomial.Key));
                sum = sum is Integer { IsZero: true } ? term : sum + term;
            }
            return sum.InnerSimplified;
        }

        private const int MostGatheredPower = 16;

        private const int MostNodesToExpand = 60;

        private const int MostSquaresCompleted = 3;

        /// <summary>
        /// The sign of <paramref name="node"/>, a quadratic <c>c_2 s^2 + c_1 s + c_0</c> in one of its
        /// symbols or in a power of one, with a number for <c>c_2</c>, where <c>4 c_2 c_0 - c_1^2</c> is positive at every real
        /// value of the others: it is <c>c_2 (s + c_1 / (2 c_2))^2 + (4 c_2 c_0 - c_1^2) / (4 c_2)</c>,
        /// which has the sign of <c>c_2</c>. <c>a^2 + a + 1</c> is positive, <c>4 - 1</c> being 3, and
        /// <c>a^2 - 2 a b + b^2 + 3</c> is, <c>4 (b^2 + 3) - 4 b^2</c> being 12.
        /// </summary>
        private static Sign? CompletedSquareSign(Entity node, IReadOnlyCollection<Variable> symbols, int squaresCompleted)
        {
            if (!IsRealEverywhere(node, symbols))
                return null;
            foreach (var symbol in node.Vars.Distinct().ToList())
            {
                // In s^k where the powers are 0, k and 2k: s^k is real too, so a^2 - 4 (a^4 + 2) is negative.
                if (!TreeAnalyzer.TryGetPolynomial(node, symbol, out var monomials)
                    || monomials.Keys.Where(power => !power.IsZero).DefaultIfEmpty(EInteger.Zero).Min() is not { Sign: > 0 } k
                    || monomials.Keys.Any(power => !power.IsZero && !power.Equals(k) && !power.Equals(k.Multiply(2)))
                    || !monomials.TryGetValue(k.Multiply(2), out var square)
                    || square.Vars.Any()
                    || Numerics.PreciseEvaluation.Of(square, NeverRealDigits) is not { IsFinite: true, IsReal: true } leading
                    || leading.Re.Mignitude.Sign <= 0)
                    continue;
                var linear = monomials.TryGetValue(k, out var c1) ? c1 : Integer.Zero;
                var constant = monomials.TryGetValue(EInteger.Zero, out var c0) ? c0 : Integer.Zero;
                if (!IsRealEverywhere(linear, symbols) || !IsRealEverywhere(constant, symbols))
                    continue;
                if (SignOf((4 * square * constant - linear * linear).InnerSimplified, symbols, squaresCompleted + 1) is Sign.Positive)
                    return leading.Re.Low.Sign > 0 ? Sign.Positive : Sign.Negative;
            }
            return null;
        }

        private static Sign? StructuralSignOf(Entity node, IReadOnlyCollection<Variable> symbols)
        {
            if (!node.Vars.Any())
                return Numerics.PreciseEvaluation.Of(node, NeverRealDigits) is { IsFinite: true, IsReal: true } value
                    ? value.Re.Low.Sign > 0 ? Sign.Positive : value.Re.High.Sign < 0 ? Sign.Negative
                    : value.Re.Low.Sign >= 0 ? Sign.NotNegative : value.Re.High.Sign <= 0 ? Sign.NotPositive : null
                    : null;
            switch (node)
            {
                case Providedf(var expression, _):
                    return StructuralSignOf(expression, symbols);
                case Sumf(var left, var right):
                    return SumSign(StructuralSignOf(left, symbols), StructuralSignOf(right, symbols));
                case Minusf(var left, var right):
                    return SumSign(StructuralSignOf(left, symbols), Negated(StructuralSignOf(right, symbols)));
                case Mulf(var left, var right):
                    return ProductSign(StructuralSignOf(left, symbols), StructuralSignOf(right, symbols));
                // A divisor is not 0 where the quotient has a value.
                case Divf(var left, var right):
                    return ProductSign(StructuralSignOf(left, symbols), StructuralSignOf(right, symbols) switch
                    {
                        Sign.NotNegative => Sign.Positive,
                        Sign.NotPositive => Sign.Negative,
                        var other => other,
                    });
                case Powf(var @base, Integer { EInteger: var power }):
                    if (power.IsEven)
                        return !IsRealEverywhere(@base, symbols) ? null : power.Sign < 0 ? Sign.Positive : Sign.NotNegative;
                    return power.Sign > 0 ? StructuralSignOf(@base, symbols)
                        : StructuralSignOf(@base, symbols) switch { Sign.NotNegative => Sign.Positive, Sign.NotPositive => Sign.Negative, var other => other };
                case Powf(var @base, var exponent) when @base == MathS.e || IsAPositiveNumber(@base):
                    return IsRealEverywhere(exponent, symbols) ? Sign.Positive : null;
                case Powf(var radicand, Rational { ERational: var exponent })
                    when exponent.Numerator.Equals(1) && exponent.Denominator.CompareTo(1) > 0 && exponent.Denominator.CompareTo(9) <= 0:
                    // An even root of what is not negative is not negative; an odd root keeps the sign, as the evaluator has it.
                    return (StructuralSignOf(radicand, symbols), exponent.Denominator.IsEven) switch
                    {
                        (Sign.Positive, _) => Sign.Positive,
                        (Sign.NotNegative, _) => Sign.NotNegative,
                        (var odd, false) when IsRealEverywhere(radicand, symbols) => odd,
                        _ => null,
                    };
                case Absf:
                    return Sign.NotNegative;
                // A parameter by the interval it ranges over: the r of sgn(x) = 1 is positive.
                case Variable parameter when current?.SetOf(parameter) is Interval { Left: Real { IsNegative: false } low, LeftClosed: var closed }:
                    return low.IsZero && closed ? Sign.NotNegative : Sign.Positive;
                default:
                    return null;
            }

            static Sign? Negated(Sign? sign) => sign switch
            {
                Sign.Positive => Sign.Negative,
                Sign.NotNegative => Sign.NotPositive,
                Sign.Negative => Sign.Positive,
                Sign.NotPositive => Sign.NotNegative,
                _ => null,
            };

            static Sign? SumSign(Sign? a, Sign? b) => (a, b) switch
            {
                (Sign.Positive, Sign.Positive or Sign.NotNegative) or (Sign.NotNegative, Sign.Positive) => Sign.Positive,
                (Sign.NotNegative, Sign.NotNegative) => Sign.NotNegative,
                (Sign.Negative, Sign.Negative or Sign.NotPositive) or (Sign.NotPositive, Sign.Negative) => Sign.Negative,
                (Sign.NotPositive, Sign.NotPositive) => Sign.NotPositive,
                _ => null,
            };

            static Sign? ProductSign(Sign? a, Sign? b)
            {
                if (a is not { } x || b is not { } y)
                    return null;
                var strict = x is Sign.Positive or Sign.Negative && y is Sign.Positive or Sign.Negative;
                var positive = (x is Sign.Positive or Sign.NotNegative) == (y is Sign.Positive or Sign.NotNegative);
                return (strict, positive) switch
                {
                    (true, true) => Sign.Positive,
                    (true, false) => Sign.Negative,
                    (false, true) => Sign.NotNegative,
                    (false, false) => Sign.NotPositive,
                };
            }
        }

        /// <summary>
        /// The sign of <paramref name="node"/> read off <see cref="RangeOf"/>, an interval holding every
        /// value it takes at the real values of its symbols, where that interval leaves 0 out;
        /// <see langword="null"/> otherwise. An end of 0 is not read as a sign, the interval having
        /// closed ends: <c>e^a</c> is in <c>[0, oo]</c>, and <c>e^a + 1 - 1</c> read so would be
        /// not negative where expanding it shows it positive.
        /// </summary>
        private static Sign? RangeSign(Entity node, IReadOnlyCollection<Variable> symbols)
            => RangeOf(node, symbols, 0) is not ({ } low, { } high) ? null
                : low.Sign > 0 ? Sign.Positive
                : high.Sign < 0 ? Sign.Negative
                : null;

        /// <summary>
        /// An interval, its ends possibly infinite, that holds every value <paramref name="node"/>
        /// takes at a real value of its symbols where it has one: a real number is enclosed, a real
        /// symbol is the whole line, a parameter its interval, a sine or cosine of a real argument is in <c>[-1, 1]</c>, an
        /// arctangent in <c>[-2, 2]</c>, a power of a positive number and a square root in
        /// <c>[0, oo]</c>, and sums, products, quotients by what is not 0, whole powers and moduli
        /// follow interval arithmetic, rounded outwards. <see langword="null"/> where a part is not
        /// real everywhere or a bound is not found.
        /// </summary>
        /// <remarks>
        /// The sign of <c>2 + sin(a)</c> is not that of its terms, and over the reals
        /// <c>x^2 + 2 + sin(a) = 0</c> kept <c>-+sqrt(-(2 + sin(a)))</c>, real at no real <c>a</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2921
        /// </remarks>
        private static (EDecimal Low, EDecimal High)? RangeOf(Entity node, IReadOnlyCollection<Variable> symbols, int depth)
        {
            if (depth > MostRangeDepth)
                return null;
            var everything = (EDecimal.NegativeInfinity, EDecimal.PositiveInfinity);
            if (!node.Vars.Any())
                return Numerics.PreciseEvaluation.Of(node, NeverRealDigits) is { IsFinite: true, IsReal: true } value
                    ? (value.Re.Low, value.Re.High) : null;
            switch (node)
            {
                // A parameter over an interval is within its ends.
                case Variable parameter when current?.SetOf(parameter) is Interval interval && IsOfTheReals(interval):
                    return Ends(interval);
                case Variable symbol:
                    return IsARealSymbol(symbol, symbols) ? everything : null;
                case Providedf(var expression, _):
                    return RangeOf(expression, symbols, depth + 1);
                case Sumf(var left, var right):
                    return Add(RangeOf(left, symbols, depth + 1), RangeOf(right, symbols, depth + 1));
                case Minusf(var left, var right):
                    return Add(RangeOf(left, symbols, depth + 1), Negate(RangeOf(right, symbols, depth + 1)));
                case Mulf(var left, var right):
                    return Multiply(RangeOf(left, symbols, depth + 1), RangeOf(right, symbols, depth + 1));
                case Divf(var left, var right):
                    return RangeOf(right, symbols, depth + 1) is ({ } dl, { } dh) && (dl.Sign > 0 || dh.Sign < 0)
                        ? Multiply(RangeOf(left, symbols, depth + 1), (EDecimal.One.Divide(dh, RoundingDown), EDecimal.One.Divide(dl, RoundingUp)))
                        : null;
                case Powf(var @base, Integer { EInteger: var power }) when power.Sign > 0 && power.CompareTo(9) <= 0:
                {
                    if (RangeOf(@base, symbols, depth + 1) is not ({ } bl, { } bh))
                        return null;
                    (EDecimal, EDecimal)? product = (EDecimal.One, EDecimal.One);
                    for (var i = 0; i < power.ToInt32Checked(); i++)
                        product = Multiply(product, (bl, bh));
                    // An even power is not negative, which multiplying the interval by itself does not see.
                    return power.IsEven && product is ({ } pl, { } ph) ? (EDecimal.Max(pl, EDecimal.Zero), ph) : product;
                }
                case Powf(var @base, var exponent) when (@base == MathS.e || IsAPositiveNumber(@base)) && IsRealEverywhere(exponent, symbols):
                    return (EDecimal.Zero, EDecimal.PositiveInfinity);
                // The square root of a radicand in [l, h] with l not negative is in [sqrt(l), sqrt(h)], each end
                // checked by squaring it and moved outwards where rounding put it inside: sqrt(a^2 + 1) is at least 1, so
                // 2^(x^2) = 1/2 - 1/sqrt(a^2 + 1) has a right side below 1/2.
                case Powf(var radicand, Rational { ERational: var exponent })
                    when exponent.Equals(ERational.FromInt32(1).Divide(2)) && RangeOf(radicand, symbols, depth + 1) is ({ Sign: >= 0 } rl, { } rh):
                    return (SquareRootBelow(rl), rh.IsInfinity() ? rh : SquareRootAbove(rh));
                case Powf(var radicand, Rational { ERational: var exponent })
                    when exponent.Equals(ERational.FromInt32(1).Divide(2)) && StructuralSignOf(radicand, symbols) is Sign.Positive or Sign.NotNegative:
                    return (EDecimal.Zero, EDecimal.PositiveInfinity);
                case Absf(var argument):
                    return RangeOf(argument, symbols, depth + 1) is ({ } al, { } ah)
                        ? al.Sign >= 0 ? (al, ah)
                        : ah.Sign <= 0 ? (ah.Negate(), al.Negate())
                        : (EDecimal.Zero, EDecimal.Max(al.Negate(), ah))
                        : (EDecimal.Zero, EDecimal.PositiveInfinity);
                case Sinf(var argument) when IsRealEverywhere(argument, symbols):
                    return (EDecimal.FromInt32(-1), EDecimal.One);
                case Cosf(var argument) when IsRealEverywhere(argument, symbols):
                    return (EDecimal.FromInt32(-1), EDecimal.One);
                case Arctanf(var argument) when IsRealEverywhere(argument, symbols):
                    return (EDecimal.FromInt32(-2), EDecimal.FromInt32(2));
                case Arccotanf(var argument) when IsRealEverywhere(argument, symbols):
                    return (EDecimal.FromInt32(-2), EDecimal.FromInt32(2));
                default:
                    return null;
            }

            // Squares are exact, so each end is shown on its side of the root.
            static EDecimal SquareRootBelow(EDecimal low)
            {
                var root = low.Sqrt(RoundingDown);
                return root.Multiply(root).CompareTo(low) <= 0 ? root : root.Multiply(OneBelow, RoundingDown);
            }

            static EDecimal SquareRootAbove(EDecimal high)
            {
                var root = high.Sqrt(RoundingUp);
                return root.Multiply(root).CompareTo(high) >= 0 ? root : root.Multiply(OneAbove, RoundingUp);
            }

            static (EDecimal, EDecimal)? Negate((EDecimal Low, EDecimal High)? range)
                => range is ({ } low, { } high) ? (high.Negate(), low.Negate()) : null;

            static (EDecimal, EDecimal)? Add((EDecimal Low, EDecimal High)? u, (EDecimal Low, EDecimal High)? v)
            {
                if (u is not ({ } ul, { } uh) || v is not ({ } vl, { } vh))
                    return null;
                var (low, high) = (ul.Add(vl, RoundingDown), uh.Add(vh, RoundingUp));
                return low.IsNaN() || high.IsNaN() ? null : (low, high);
            }

            static (EDecimal, EDecimal)? Multiply((EDecimal Low, EDecimal High)? u, (EDecimal Low, EDecimal High)? v)
            {
                if (u is not ({ } ul, { } uh) || v is not ({ } vl, { } vh))
                    return null;
                var lows = new[] { Times(ul, vl, RoundingDown), Times(ul, vh, RoundingDown), Times(uh, vl, RoundingDown), Times(uh, vh, RoundingDown) };
                var highs = new[] { Times(ul, vl, RoundingUp), Times(ul, vh, RoundingUp), Times(uh, vl, RoundingUp), Times(uh, vh, RoundingUp) };
                return (lows.Min()!, highs.Max()!);

                // Every value is finite, so an end of 0 times an infinite one is 0.
                static EDecimal Times(EDecimal a, EDecimal b, EContext rounding) => a.IsZero || b.IsZero ? EDecimal.Zero : a.Multiply(b, rounding);
            }

            static (EDecimal Low, EDecimal High) Ends(Interval interval)
            {
                var (low, high) = (EDecimal.NegativeInfinity, EDecimal.PositiveInfinity);
                if (interval.Left != Real.NegativeInfinity && Numerics.PreciseEvaluation.Of(interval.Left, NeverRealDigits) is { IsFinite: true, IsReal: true } left)
                    low = left.Re.Low;
                if (interval.Right != Real.PositiveInfinity && Numerics.PreciseEvaluation.Of(interval.Right, NeverRealDigits) is { IsFinite: true, IsReal: true } right)
                    high = right.Re.High;
                return (low, high);
            }
        }

        private const int MostRangeDepth = 40;

        [ConstantField] private static readonly EDecimal OneBelow = EDecimal.One.Subtract(EDecimal.FromString("1e-" + (NeverRealDigits - 10)));

        [ConstantField] private static readonly EDecimal OneAbove = EDecimal.One.Add(EDecimal.FromString("1e-" + (NeverRealDigits - 10)));

        [ConstantField] private static readonly EContext RoundingDown = EContext.ForPrecisionAndRounding(NeverRealDigits, ERounding.Floor);

        [ConstantField] private static readonly EContext RoundingUp = EContext.ForPrecisionAndRounding(NeverRealDigits, ERounding.Ceiling);

        /// <summary>Whether <paramref name="set"/> is the reals or an interval of them with numbers for its ends.</summary>
        internal static bool IsOfTheReals(Set set)
            => set == MathS.Sets.R
                || set is Interval { Left: var left, Right: var right } && IsARealEnd(left) && IsARealEnd(right);

        private static bool IsARealEnd(Entity end) => end is Real || !end.Vars.Any() && IsShownReal(end);

        /// <summary>
        /// Over the reals, <paramref name="root"/>, a family in one parameter <paramref name="t"/>
        /// ranging over <paramref name="set"/>, a part of the reals or of the whole numbers, as its
        /// real members: none, the members at the one or two <paramref name="t"/> where it is real,
        /// the family where its <paramref name="t"/> is on a half-line, or <paramref name="root"/>
        /// itself where that is every member or it cannot be told.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>sgn(x) = i</c> is <c>x = i r</c> for <c>r &gt; 0</c>, none of which is real; the
        /// right-hand side does not decide it, since <c>sgn(i x) = i</c> is <c>x = r</c>, every one
        /// of which is. Read by <see cref="OnAContinuum"/>: a line <c>c + k t</c> with <c>k</c> not
        /// real is real at the one <c>t</c> where its imaginary part is 0, and the family is the
        /// member there where <paramref name="set"/> has that <c>t</c> and empty where it does not:
        /// <c>sgn(x + i) = i</c> is <c>i r - i</c>, real at <c>r = 1</c>, the root 0, and
        /// <c>e^(x + i) = 2</c> is <c>ln(2) + 2 pi i n - i</c>, real at <c>n = 1 / (2 pi)</c>, which
        /// is not whole. A product of a number off the real line and a real function of
        /// <c>t</c> is real where that function is 0: <c>sgn(x^3) = 1</c> has the root
        /// <c>(-1/2 + i sqrt(3)/2) r^(1/3)</c>, which is 0 at <c>r = 0</c> alone. A square root of a
        /// real line is real on a half-line, and the family is empty where <paramref name="set"/>
        /// misses it, <c>sgn(x^2) = -1</c> being <c>sqrt(-r)</c>, and provided <c>t</c> is on it
        /// where <paramref name="set"/> meets it in part.
        /// </para>
        /// <para>
        /// The inverse of a modulus, <c>p + q e^(i t)</c> for every real <c>t</c>, is a circle,
        /// which meets the real line at <c>Re(p) &#177; sqrt(|q|^2 - Im(p)^2)</c>:
        /// <c>abs(x + i) = 2</c> is <c>2 e^(i r) - i</c>, and its real members are
        /// <c>&#177;sqrt(3)</c>.
        /// </para>
        /// <para>
        /// A member is put for the family only where <paramref name="own"/>, so that no other
        /// root of a system shares <paramref name="t"/>. Whether a member is real, and a root, is
        /// decided after, as any number's is.
        /// https://github.com/asc-community/AngouriMath/issues/2843
        /// </para>
        /// </remarks>
        private static IReadOnlyList<Entity> WhereRealOnAContinuum(Entity root, Entity body, Variable t, Set set, bool own)
        {
            if (set == MathS.Sets.R && OnACircle(body, t) is { } points)
                return own ? points.Select(point => WithItsConditions(root, point.Member, t, point.Angle)).ToArray() : new[] { root };
            switch (OnAContinuum(body, t))
            {
                case { Never: true }:
                    return Array.Empty<Entity>();
                case { At: { } at }:
                    if (IsIn(at, set) is not { } contains)
                        return new[] { root };
                    if (!contains)
                        return Array.Empty<Entity>();
                    if (!own)
                        return new[] { root };
                    var member = body.Substitute(t, at);
                    return new[] { WithItsConditions(root, PartsOf(member) is (var re, var im) && im.InnerSimplified is Integer { IsZero: true } ? re.InnerSimplified : member.InnerSimplified, t, at) };
                case { From: { } from }:
                    if (set is Interval { Right: var right, RightClosed: var rightClosed } && Below(right, rightClosed, from))
                        return Array.Empty<Entity>();
                    return new[] { set is Interval { Left: var low } && AtLeast(low, from) ? root : root.Provided(new GreaterOrEqualf(t, from)) };
                case { To: { } to }:
                    if (set is Interval { Left: var left, LeftClosed: var leftClosed } && Below(to, leftClosed, left))
                        return Array.Empty<Entity>();
                    return new[] { set is Interval { Right: var high } && AtLeast(to, high) ? root : root.Provided(new LessOrEqualf(t, to)) };
                default:
                    return new[] { root };
            }
        }

        /// <summary>
        /// Whether <paramref name="end"/> is below <paramref name="bound"/>, or at it and left out
        /// where not <paramref name="closed"/>, or <see langword="false"/> where that is not shown.
        /// </summary>
        private static bool Below(Entity end, bool closed, Entity bound)
        {
            if (end == Real.NegativeInfinity || bound == Real.PositiveInfinity)
                return true;
            if (end == Real.PositiveInfinity || bound == Real.NegativeInfinity)
                return false;
            var gap = (bound - end).InnerSimplified;
            if (gap is Integer { IsZero: true })
                return !closed;
            return !gap.Vars.Any() && Numerics.PreciseEvaluation.Of(gap, NeverRealDigits) is { IsFinite: true, IsReal: true } value
                && value.Re.Low.Sign > 0;
        }

        /// <summary>Whether <paramref name="a"/> is shown to be at least <paramref name="b"/>.</summary>
        private static bool AtLeast(Entity a, Entity b)
            => Below(b, true, a) || (a - b).InnerSimplified is Integer { IsZero: true };

        /// <summary>
        /// Whether the real number <paramref name="at"/> is in <paramref name="set"/>, or
        /// <see langword="null"/> where that is not decided.
        /// </summary>
        private static bool? IsIn(Entity at, Set set)
        {
            if (set is Interval { Left: var left, LeftClosed: var leftClosed, Right: var right, RightClosed: var rightClosed })
            {
                // Outside where shown below the left end or above the right one, inside where shown above and below them.
                if (Below(at, leftClosed, left) || Below(right, rightClosed, at))
                    return false;
                if (Below(left, true, at) || (at - left).InnerSimplified is Integer { IsZero: true } && leftClosed)
                    if (Below(at, true, right) || (right - at).InnerSimplified is Integer { IsZero: true } && rightClosed)
                        return true;
                return null;
            }
            if (set == MathS.Sets.R)
                return true;
            return set.TryContains(at, out var contains) ? contains : null;
        }

        /// <summary><paramref name="root"/> with its body <paramref name="member"/> and its conditions at <paramref name="t"/> = <paramref name="at"/>.</summary>
        private static Entity WithItsConditions(Entity root, Entity member, Variable t, Entity at)
            => root is Providedf(var expression, var predicate)
                ? WithItsConditions(expression, member, t, at).Provided(predicate.Substitute(t, at))
                : member;

        /// <summary>
        /// Where a function of a real <c>t</c> is real: at no <c>t</c>, at every <c>t</c>, at
        /// <see cref="At"/> alone, or from <see cref="From"/> up or to <see cref="To"/> down. A line
        /// <c>k t + c</c> real at every <c>t</c> carries its <see cref="Slope"/> and
        /// <see cref="Constant"/>, and a function real at every <c>t</c> whose one 0 is known, that
        /// <see cref="Zero"/>.
        /// </summary>
        private sealed record OnTheReals(bool Never, Entity? At = null, Entity? From = null, Entity? To = null, Entity? Slope = null, Entity? Constant = null, Entity? Zero = null)
        {
            [ConstantField] internal static readonly OnTheReals Nowhere = new(true);
            [ConstantField] internal static readonly OnTheReals Everywhere = new(false);
            internal OnTheReals WithoutTheLine => this with { Slope = null, Constant = null };
            internal bool IsEverywhere => !Never && At is null && From is null && To is null;
        }

        /// <summary>
        /// Where <paramref name="node"/> is real as a function of a real <paramref name="t"/>, or
        /// <see langword="null"/> where that is not decided. A line <c>k t + c</c> with <c>k</c> real
        /// is real everywhere or nowhere as <c>c</c> is; with <c>k</c> not real, at
        /// <c>t = -Im(c) / Im(k)</c> alone. A sum with, a product with or a quotient by a real number,
        /// and a real number that is not 0 over it, are real where the other side is; a product with
        /// a number off the real line where the other side is real and 0. <c>sqrt(u)</c> is real only
        /// where <c>u</c> is: nowhere, at the one point, or where a real line <c>u</c> is not
        /// negative; and an odd root <c>u^(1/q)</c>, <c>q</c> from 3 to 9, where <c>u</c> is, these
        /// roots of a negative number being real here: <c>(-2)^(1/3)</c> is <c>-1.2599</c>, and
        /// <c>(-2)^(1/11)</c> is <c>1.0219 + 0.3001i</c>.
        /// </summary>
        private static OnTheReals? OnAContinuum(Entity node, Variable t)
        {
            if (!node.ContainsNode(t))
                return IsShownNotReal(node) ? OnTheReals.Nowhere : IsShownReal(node) ? OnTheReals.Everywhere : null;
            var step = node.Differentiate(t).InnerSimplified;
            if (!step.Vars.Any())
            {
                if (Numerics.PreciseEvaluation.Of(step, NeverRealDigits) is not { IsFinite: true } slope)
                    return null;
                var constant = node.Substitute(t, Integer.Zero).InnerSimplified;
                // A slope written through numbers off the real line, as 2 pi i / sqrt(-2), is enclosed with an
                // imaginary part that holds 0 without being 0; its parts say exactly whether it is real.
                // https://github.com/asc-community/AngouriMath/issues/3010
                if (slope.IsReal || slope.Im.Mignitude.Sign <= 0 && PartsOf(step) is (_, var stepImaginary) && stepImaginary.InnerSimplified is Integer { IsZero: true })
                    return slope.Re.Mignitude.Sign <= 0 ? null
                        : IsShownNotReal(constant) ? OnTheReals.Nowhere
                        : IsShownReal(constant) ? OnTheReals.Everywhere with { Slope = step, Constant = constant, Zero = (-constant / step).InnerSimplified }
                        : null;
                if (slope.Im.Mignitude.Sign <= 0)
                    return null;
                // Where the parts are not written out, the line is read by its shape below.
                if (PartsOf(constant) is (var _, var constantIm) && PartsOf(step) is (var _, var stepIm)
                    && (-constantIm / stepIm).InnerSimplified is var at && !at.Vars.Any() && IsShownReal(at))
                    return new OnTheReals(false, At: at);
            }
            switch (node)
            {
                case Providedf(var expression, _):
                    return OnAContinuum(expression, t);
                case Sumf(var left, var right):
                    return BesideANumber(left, right, t) is { } sum ? sum with { Zero = null } : null;
                case Minusf(var left, var right):
                    return BesideANumber(left, right, t) is { } difference ? difference with { Zero = null } : null;
                case Mulf(var left, var right):
                    return BesideANumber(left, right, t, nonzero: true) ?? OffTheRealLine(left, right, t);
                case Divf(var left, var right) when !right.ContainsNode(t):
                    return BesideANumber(left, right, t, nonzero: true) ?? OffTheRealLine(left, 1 / right, t);
                case Divf(var left, var right):
                    return BesideANumber(left, right, t, nonzero: true) is { } quotient ? quotient with { Zero = null } : null;
                case Powf(var radicand, Rational { ERational: var exponent }) when exponent.Numerator.Equals(1) && exponent.Denominator.Equals(2):
                    switch (OnAContinuum(radicand, t))
                    {
                        case { Never: true } nowhere:
                            return nowhere;
                        case { At: { } at }:
                            return new OnTheReals(false, At: at);
                        case { From: null, To: null, Slope: { } k, Constant: { } c }:
                            // k t + c >= 0 from -c / k up, for a positive k, and down to it for a negative one.
                            var zero = (-c / k).InnerSimplified;
                            return Numerics.PreciseEvaluation.Of(k, NeverRealDigits) is { Re.Low.Sign: > 0 }
                                ? new OnTheReals(false, From: zero) : new OnTheReals(false, To: zero);
                        default:
                            return null;
                    }
                case Powf(var radicand, Rational { ERational: var exponent }) when exponent.Numerator.Equals(1) && exponent.Denominator.CompareTo(9) <= 0 && !exponent.Denominator.IsEven:
                    return OnAContinuum(radicand, t) is { } inside && (inside.Never || inside.At is not null || inside.IsEverywhere) ? inside.WithoutTheLine : null;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Where the product of <paramref name="left"/> and <paramref name="right"/>, one of them a
        /// number shown off the real line, is real: where the other is real and 0, which is known
        /// for a line and passed through products with real numbers and odd roots; or, the other
        /// being a root <c>u^(1/q)</c>, at most where <c>number^q u</c> is.
        /// </summary>
        private static OnTheReals? OffTheRealLine(Entity left, Entity right, Variable t)
        {
            var (number, other) = left.ContainsNode(t) ? (right, left) : (left, right);
            if (number.ContainsNode(t) || !IsShownNotReal(number))
                return null;
            if (OnAContinuum(other, t) is { IsEverywhere: true, Zero: { } zero })
                return new OnTheReals(false, At: zero);
            // A real product's q-th power is real, and the q-th power of number u^(1/q) is number^q u:
            // where that is real nowhere, or at one t, so is the product, the one member then to be checked.
            // sgn(x^3) = i has the root (-1/2 + i sqrt(3)/2) (i r)^(1/3), whose cube is i r.
            if (other is Powf(var radicand, Rational { ERational: var exponent }) && exponent.Numerator.Equals(1)
                && exponent.Denominator.CompareTo(1) > 0 && exponent.Denominator.CompareTo(9) <= 0)
                return OnAContinuum((MathS.Pow(number, Integer.Create(exponent.Denominator)) * radicand).InnerSimplified, t) switch
                {
                    { Never: true } nowhere => nowhere,
                    { At: { } at } => new OnTheReals(false, At: at),
                    _ => null,
                };
            return null;
        }

        /// <summary>
        /// Where <paramref name="left"/> and <paramref name="right"/>, one of them a real number with no
        /// <paramref name="t"/> in it, and with <paramref name="nonzero"/> not 0, combined by an
        /// arithmetic operation are real: where the other is.
        /// </summary>
        private static OnTheReals? BesideANumber(Entity left, Entity right, Variable t, bool nonzero = false)
        {
            var (number, other) = left.ContainsNode(t) ? (right, left) : (left, right);
            if (number.ContainsNode(t)
                || Numerics.PreciseEvaluation.Of(number, NeverRealDigits) is not { IsFinite: true, IsReal: true } value
                || nonzero && value.Re.Mignitude.Sign <= 0)
                return null;
            return OnAContinuum(other, t)?.WithoutTheLine;
        }

        /// <summary>
        /// The real members of <paramref name="body"/>, a circle <c>p + q e^(i t)</c> with
        /// <c>q</c> not 0, at <c>Re(p) &#177; sqrt(|q|^2 - Im(p)^2)</c>, each with the angle
        /// <c>t = arg((member - p) / q)</c> it is at; or <see langword="null"/> where
        /// <paramref name="body"/> is not one or that is not decided.
        /// </summary>
        private static List<(Entity Member, Entity Angle)>? OnACircle(Entity body, Variable t)
        {
            var turn = MathS.e.Pow(MathS.i * t);
            if (!body.Nodes.Contains(turn))
                return null;
            var w = Variable.CreateUnique(body, "w");
            var line = body.Replace(node => node == turn ? w : node);
            if (line.ContainsNode(t))
                return null;
            var q = line.Differentiate(w).InnerSimplified;
            if (q.Vars.Any() || PartsOf(q) is not (var qRe, var qIm) || PartsOf(line.Substitute(w, Integer.Zero)) is not (var pRe, var pIm))
                return null;
            if (q is Integer { IsZero: true })
                return null;
            var p = line.Substitute(w, Integer.Zero).InnerSimplified;
            var radicand = (qRe.Pow(2) + qIm.Pow(2) - pIm.Pow(2)).InnerSimplified;
            List<Entity> members;
            if (radicand is Integer { IsZero: true })
                members = new() { pRe.InnerSimplified };
            else
                switch (Numerics.PreciseEvaluation.Of(radicand, NeverRealDigits))
                {
                    case { IsFinite: true, IsReal: true, Re.High.Sign: < 0 }:
                        members = new();
                        break;
                    case { IsFinite: true, IsReal: true, Re.Low.Sign: > 0 }:
                        members = new() { (pRe - MathS.Sqrt(radicand)).InnerSimplified, (pRe + MathS.Sqrt(radicand)).InnerSimplified };
                        break;
                    default:
                        return null;
                }
            return members.Select(member => (member, MathS.Arg((member - p) / q))).ToList();
        }

        /// <summary>
        /// The real and imaginary parts of <paramref name="constant"/>, with no symbol in it, written
        /// exactly through sums, differences, products, quotients, square roots, whole powers up to
        /// the ninth, powers of <c>e</c> and natural logarithms, <c>ln(z) = ln|z| + i arg(z)</c>, of
        /// complex numbers and of real constants; or <see langword="null"/> where it is
        /// written otherwise or a sign it needs is not decided; <see cref="PartsOf"/> after
        /// <see cref="WrittenOut"/>, so that <c>arccos(2)</c> is <c>i ln(2 + sqrt(3))</c>. The square root is principal:
        /// <c>sqrt(a + b i) = sqrt((|z| + a)/2) + sgn(b) i sqrt((|z| - a)/2)</c>.
        /// </summary>
        private static (Entity Re, Entity Im)? PartsOf(Entity constant) => Parts(WrittenOut(constant));

        /// <summary>
        /// The argument of <c>re + i im</c>, both real, through the arctangent, which is enclosed where an argument is
        /// not: <c>ln((1 + sqrt(-3)) / 2)</c> has the imaginary part <c>arctan(sqrt(3))</c>, which is <c>pi/3</c>. Or
        /// <see langword="null"/> where the signs it needs are not shown.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </summary>
        private static Entity? ArgumentOf(Entity re, Entity im)
        {
            if (Numerics.PreciseEvaluation.Of(re, NeverRealDigits) is not { IsFinite: true, IsReal: true } real)
                return null;
            var imaginary = im.InnerSimplified is Integer { IsZero: true } ? 0
                : Numerics.PreciseEvaluation.Of(im, NeverRealDigits) is { IsFinite: true, IsReal: true } value && value.Re.Mignitude.Sign > 0 ? value.Re.Low.Sign
                : (int?)null;
            if (real.Re.Mignitude.Sign > 0)
                return real.Re.Low.Sign > 0 ? MathS.Arctan(im / re)
                    : imaginary is { } sign ? MathS.Arctan(im / re) + (sign < 0 ? -MathS.pi : MathS.pi) : null;
            return re.InnerSimplified is Integer { IsZero: true } && imaginary is { } side and not 0 ? side * MathS.pi / 2 : null;
        }

        private static (Entity Re, Entity Im)? Parts(Entity constant)
        {
            if (constant.Vars.Any())
                return null;
            if (constant is Complex number)
                return (number.RealPart, number.ImaginaryPart);
            if (!constant.Nodes.Any(node => node is Complex { ImaginaryPart.IsZero: false }) && IsShownReal(constant))
                return (constant, Integer.Zero);
            if (constant is Sumf or Minusf or Mulf or Divf)
            {
                if (Parts(constant.DirectChildren[0]) is not (var ar, var ai) || Parts(constant.DirectChildren[1]) is not (var br, var bi))
                    return null;
                switch (constant)
                {
                    case Sumf:
                        return (ar + br, ai + bi);
                    case Minusf:
                        return (ar - br, ai - bi);
                    case Mulf:
                        return (ar * br - ai * bi, ar * bi + ai * br);
                    default:
                        var size = br.Pow(2) + bi.Pow(2);
                        return ((ar * br + ai * bi) / size, (ai * br - ar * bi) / size);
                }
            }
            if (constant is Powf(var factor, Integer { EInteger: var power }) && power.Sign > 0 && power.CompareTo(9) <= 0
                && Parts(factor) is (var fr, var fi))
            {
                (Entity re, Entity im) product = (Integer.One, Integer.Zero);
                for (var k = 0; k < power.ToInt32Checked(); k++)
                    product = (product.re * fr - product.im * fi, product.re * fi + product.im * fr);
                return product;
            }
            if (constant is Logf(var logBase, var antilogarithm) && logBase == MathS.e && Parts(antilogarithm) is (var lr, var li))
                return (MathS.Ln(MathS.Sqrt(lr.Pow(2) + li.Pow(2))), ArgumentOf(lr, li) ?? MathS.Arg(antilogarithm));
            if (constant is Powf(var @base, var exponent) && @base == MathS.e)
                return Parts(exponent) is (var er, var ei) ? (MathS.Pow(MathS.e, er) * MathS.Cos(ei), MathS.Pow(MathS.e, er) * MathS.Sin(ei)) : null;
            if (constant is Powf(var radicand, Rational { ERational: var half }) && half.Numerator.Equals(1) && half.Denominator.Equals(2)
                && Parts(radicand) is (var a, var b)
                && Numerics.PreciseEvaluation.Of(b, NeverRealDigits) is { IsFinite: true, IsReal: true } sign && sign.Re.Mignitude.Sign > 0)
            {
                var modulus = MathS.Sqrt(a.Pow(2) + b.Pow(2));
                var im = MathS.Sqrt((modulus - a) / 2);
                return (MathS.Sqrt((modulus + a) / 2), sign.Re.Low.Sign > 0 ? im : -im);
            }
            // A radicand that is exactly real has a real root where it is positive, and is on the cut where it is
            // negative, the principal root there being i sqrt(-a): e^(x sqrt(-2)) = 2 is answered
            // (ln(2) + 2 pi i n) / sqrt(-2), a line of slope sqrt(2) pi and imaginary part -ln(2) / sqrt(2), and the
            // parts are what show that no member is real; arcsin(i), written out, is -i ln(i^2 + sqrt(1 - i^2)).
            // https://github.com/asc-community/AngouriMath/issues/3010
            if (constant is Powf(var onTheLine, Rational { ERational: var exponentOnTheLine })
                && exponentOnTheLine.Numerator.Equals(1) && exponentOnTheLine.Denominator.Equals(2)
                && Parts(onTheLine) is (var real, var zero) && zero.InnerSimplified is Integer { IsZero: true }
                && Numerics.PreciseEvaluation.Of(real, NeverRealDigits) is { IsFinite: true, IsReal: true } value && value.Re.Mignitude.Sign > 0)
                return value.Re.Low.Sign > 0 ? (MathS.Sqrt(real), Integer.Zero) : (Integer.Zero, MathS.Sqrt(-real));
            return null;
        }

        /// <summary>
        /// Where a function of a real <c>n</c> is real: at no <c>n</c>, or at each from
        /// <see cref="From"/> to <see cref="To"/>, a missing end being none. A line <c>k n + c</c>
        /// real at every <c>n</c> carries its <see cref="Slope"/> and <see cref="Constant"/>.
        /// </summary>
        private sealed record Reality(bool Never, EInteger? From = null, EInteger? To = null, Entity? Slope = null, Entity? Constant = null)
        {
            [ConstantField] internal static readonly Reality Nowhere = new(true);
            [ConstantField] internal static readonly Reality Everywhere = new(false);
            internal Reality WithoutTheLine => Slope is null ? this : new(Never, From, To);
        }

        /// <summary>
        /// Where <paramref name="node"/> is real as a function of a real <paramref name="n"/>, or
        /// <see langword="null"/> where that is not decided. A number off the real line is real
        /// nowhere; a sum with, a product with or a quotient by a real number, and a real number
        /// that is not 0 over it, are real where the other side is; <c>sqrt(u)</c> is real nowhere
        /// where <c>u</c> is, and where a line <c>u</c> real everywhere is not negative.
        /// </summary>
        private static Reality? RealityOf(Entity node, Variable n)
        {
            if (!node.ContainsNode(n))
                return IsShownNotReal(node) ? Reality.Nowhere : IsShownReal(node) ? Reality.Everywhere : null;
            var step = node.Differentiate(n).InnerSimplified;
            if (!step.Vars.Any())
            {
                if (Numerics.PreciseEvaluation.Of(step, NeverRealDigits) is not { IsFinite: true, IsReal: true } slope || slope.Re.Mignitude.Sign <= 0)
                    return null;
                var constant = node.Substitute(n, Integer.Zero);
                return IsShownNotReal(constant) ? Reality.Nowhere
                    : IsShownReal(constant) ? Reality.Everywhere with { Slope = step, Constant = constant }
                    : null;
            }
            switch (node)
            {
                case Providedf(var expression, _):
                    return RealityOf(expression, n);
                case Sumf(var left, var right):
                    return AlongsideANumber(left, right, n);
                case Minusf(var left, var right):
                    return AlongsideANumber(left, right, n);
                case Mulf(var left, var right):
                    return AlongsideANumber(left, right, n, nonzero: true);
                case Divf(var left, var right):
                    return AlongsideANumber(left, right, n, nonzero: true);
                case Powf(var radicand, Rational { ERational: var exponent }) when exponent.Numerator.Equals(1) && exponent.Denominator.Equals(2):
                    switch (RealityOf(radicand, n))
                    {
                        case { Never: true }:
                            return Reality.Nowhere;
                        case { From: null, To: null, Slope: { } k, Constant: { } c }:
                            // k n + c >= 0 from -c / k up, for a positive k, and down to it for a negative one.
                            var rising = Numerics.PreciseEvaluation.Of(k, NeverRealDigits) is { Re.Low.Sign: > 0 };
                            EInteger bound;
                            if ((-c / k).InnerSimplified is Integer exactly)
                                bound = exactly.EInteger;
                            else if (Numerics.PreciseEvaluation.Of(-c / k, NeverRealDigits) is { IsFinite: true, IsReal: true } zero
                                && Floor(zero.Re.Low) is var below && below.Equals(Floor(zero.Re.High)))
                                bound = rising ? below.Add(1) : below;
                            else
                                return null;
                            return rising ? new Reality(false, From: bound) : new Reality(false, To: bound);
                        default:
                            return null;
                    }
                default:
                    return null;
            }

            static EInteger Floor(EDecimal value) => value.ToEInteger().Subtract(value.Sign < 0 && !value.IsInteger() ? 1 : 0);
        }

        /// <summary>
        /// Where <paramref name="left"/> and <paramref name="right"/>, one of them a real number with no
        /// <paramref name="n"/> in it, and with <paramref name="nonzero"/> not 0, combined by an
        /// arithmetic operation are real: where the other is.
        /// </summary>
        private static Reality? AlongsideANumber(Entity left, Entity right, Variable n, bool nonzero = false)
        {
            var (number, other) = left.ContainsNode(n) ? (right, left) : (left, right);
            if (number.ContainsNode(n)
                || Numerics.PreciseEvaluation.Of(number, NeverRealDigits) is not { IsFinite: true, IsReal: true } value
                || nonzero && value.Re.Mignitude.Sign <= 0)
                return null;
            return RealityOf(other, n)?.WithoutTheLine;
        }

        private const int NeverRealDigits = 40;

        /// <summary>
        /// <paramref name="expression"/> with each <c>arcsin(v)</c> and <c>arccos(v)</c> of a
        /// <c>v</c> shown outside <c>[-1; 1]</c> written as the complex number it evaluates to,
        /// which the enclosures do not reach; <c>arcsec(v)</c>, <c>arccosec(v)</c> as
        /// <c>arccos(1/v)</c>, <c>arcsin(1/v)</c>; and the arctangents as <see cref="Arctangent"/>. With <c>a = ln(|v| + sqrt(v^2 - 1))</c>,
        /// <c>arcosh(|v|)</c>, the library's values are <c>arcsin(v) = pi/2 - i a</c> for
        /// <c>v &gt; 1</c> and <c>-pi/2 - i a</c> for <c>v &lt; -1</c>, <c>arccos(v) = i a</c> for
        /// <c>v &gt; 1</c> and <c>pi + i a</c> for <c>v &lt; -1</c>, measured: <c>arcsin(2)</c> is
        /// <c>1.5708 - 1.3170i</c>, <c>arcsin(-2)</c> <c>-1.5708 - 1.3170i</c>, <c>arccos(3)</c>
        /// <c>1.7627i</c> and <c>arccos(-3)</c> <c>3.1416 + 1.7627i</c>. Off the real line, where
        /// no convention is needed, <c>arcsin(v) = -i ln(i v + sqrt(1 - v^2))</c> and
        /// <c>arccos(v) = pi/2 - arcsin(v)</c>, whose logarithm and root are never on their cuts
        /// there; the library's values agree at <c>sqrt(-5)</c>, <c>2 + i</c>, <c>-2 - 3i</c>,
        /// <c>1/2 - i</c>, <c>-3 + i/10</c> and <c>i/10</c>.
        /// </summary>
        private static Entity WrittenOut(Entity expression)
            => expression.Replace(static node => node switch
            {
                Arcsinf(var v) => Rewritten(v, sine: true) ?? node,
                Arccosf(var v) => Rewritten(v, sine: false) ?? node,
                Arccosecantf(var v) => Rewritten(1 / v, sine: true) ?? node,
                Arcsecantf(var v) => Rewritten(1 / v, sine: false) ?? node,
                Arctanf(var v) => Arctangent(v) ?? node,
                Arccotanf(var v) => Arctangent(1 / v) ?? node,
                _ => node,
            });

        /// <summary>
        /// <c>arctan(v)</c> for a <c>v</c> shown not real, as logarithms. Where the real part of
        /// <c>v</c> is shown not 0, <c>(i/2) (ln(1 - i v) - ln(1 + i v))</c>, neither logarithm on
        /// its cut. On the imaginary axis, <c>v = i t</c>, it is <c>(i/2) ln((1 + t) / (1 - t))</c>
        /// for <c>|t| &lt; 1</c>, and on the cut, <c>|t| &gt; 1</c>, the library's value is
        /// <c>sgn(t) pi/2 + (i/2) ln((t + 1) / (t - 1))</c>, measured: <c>arctan(2i)</c> is
        /// <c>1.5708 + 0.5493i</c> and <c>arctan(-2i)</c> <c>-1.5708 - 0.5493i</c>.
        /// <c>arccotan(v)</c> is <c>arctan(1/v)</c>.
        /// </summary>
        private static Entity? Arctangent(Entity v)
        {
            if (v.Vars.Any() || Numerics.PreciseEvaluation.Of(v, NeverRealDigits) is not { IsFinite: true } value
                || value.Im.Mignitude.Sign <= 0)
                return null;
            if (value.Re.Mignitude.Sign > 0)
                return MathS.i / 2 * (MathS.Ln(1 - MathS.i * v) - MathS.Ln(1 + MathS.i * v));
            if (!value.Re.IsZero)
                return null;
            var t = v / MathS.i;
            if (value.Im.Magnitude.CompareTo(EDecimal.One) < 0)
                return MathS.i / 2 * MathS.Ln((1 + t) / (1 - t));
            if (value.Im.Mignitude.CompareTo(EDecimal.One) > 0)
                return (value.Im.Low.Sign > 0 ? MathS.pi / 2 : -MathS.pi / 2) + MathS.i / 2 * MathS.Ln((t + 1) / (t - 1));
            return null;
        }

        private static Entity? Rewritten(Entity v, bool sine)
        {
            if (v.Vars.Any() || Numerics.PreciseEvaluation.Of(v, NeverRealDigits) is not { IsFinite: true } value)
                return null;
            if (value.Im.Mignitude.Sign > 0)
            {
                var arcsin = -MathS.i * MathS.Ln(MathS.i * v + MathS.Sqrt(1 - MathS.Pow(v, 2)));
                return sine ? arcsin : MathS.pi / 2 - arcsin;
            }
            if (!value.IsReal)
                return null;
            int sign;
            if (value.Re.Low.CompareTo(EDecimal.One) > 0)
                sign = 1;
            else if (value.Re.High.CompareTo(EDecimal.FromInt32(-1)) < 0)
                sign = -1;
            else
                return null;
            var a = MathS.Ln(sign * v + MathS.Sqrt(MathS.Pow(v, 2) - 1));
            return sine ? sign * MathS.pi / 2 - MathS.i * a
                : sign > 0 ? MathS.i * a : MathS.pi + MathS.i * a;
        }

        /// <summary>Whether a parameter of <paramref name="root"/> is real, an angle a modulus is inverted with.</summary>
        internal static bool HasAnAngle(Entity root) =>
            current is { } scope && root.Vars.Any(parameter => scope.SetOf(parameter) is { } set && set == MathS.Sets.R);

        /// <summary>
        /// Each root in <paramref name="roots"/>, with an index of an indexed union in it minted as
        /// a parameter over the union's index set, or <see langword="null"/> where
        /// <paramref name="roots"/> is not a finite set of roots or such unions of them. This is how
        /// a system takes apart the answer of one of its equations, whose rows cannot bind a name.
        /// </summary>
        internal static List<Entity>? Each(Entity roots, Entity taken)
        {
            switch (roots)
            {
                case FiniteSet listed:
                    return listed.ToList();
                case Unionf(var left, var right):
                    return Each(left, taken) is { } first && Each(right, taken) is { } second ? first.Concat(second).ToList() : null;
                case IndexedUnionf { Var: Variable index, Over: Set over, Body: var body }:
                    var parameter = Mint(taken + roots, index.SplitIndex() is var (prefix, _) ? prefix : index.Name, over);
                    return Each(body.Substitute(index, parameter), taken + parameter);
                default:
                    return null;
            }
        }

        /// <summary>
        /// <paramref name="root"/>, the value one unknown was solved for, with each parameter it
        /// brings renamed where <paramref name="family"/>, the values solved for after it from
        /// <paramref name="below"/>, has a parameter of the same name that it minted itself. A
        /// new name avoids <paramref name="taken"/> as well as all of those.
        /// </summary>
        /// <remarks>
        /// A parameter of the root that reaches the equations below is the same parameter in the
        /// family, as <c>y = x</c> takes the <c>n_1</c> of <c>x = pi/4 + pi n_1</c>. One that does
        /// not reach them is independent of anything the family says, and a parameter the
        /// family minted with its name is a second one: <c>sin(x) = 1/2</c> and
        /// <c>sin(y) = 1/2</c> each mint an <c>n_1</c>, and the row
        /// <c>(pi/6 + 2 pi n_1, pi/6 + 2 pi n_1)</c> left out every solution with
        /// <c>x != y</c>.
        /// </remarks>
        internal static Entity Apart(Entity root, IReadOnlyList<Entity> family, IEnumerable<Entity> below, Entity taken)
        {
            HashSet<Variable>? fresh = null;
            foreach (var parameter in root.Vars)
            {
                if (fresh is null)
                {
                    var shared = new HashSet<Variable>(below.SelectMany(equation => equation.Vars));
                    fresh = new HashSet<Variable>(family.SelectMany(value => value.Vars).Where(name => !shared.Contains(name)));
                    if (fresh.Count == 0)
                        return root;
                }
                if (!fresh.Contains(parameter))
                    continue;
                taken += root;
                foreach (var value in family)
                    taken += value;
                foreach (var equation in below)
                    taken += equation;
                var renamed = Mint(taken, parameter.SplitIndex() is var (prefix, _) ? prefix : parameter.Name,
                    current?.SetOf(parameter) ?? Free);
                root = root.Substitute(parameter, renamed);
                fresh.Add(renamed);
            }
            return root;
        }
    }
}
