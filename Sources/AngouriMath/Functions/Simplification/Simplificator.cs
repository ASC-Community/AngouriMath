//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using AngouriMath.Core;
using AngouriMath.Core.Multithreading;
using AngouriMath.Core.Transformations;
using PeterO.Numbers;

namespace AngouriMath.Functions
{
    using static AngouriMath.Entity.Set;
    using static Entity;
    using static Entity.Number;
    internal static class Simplificator
    {
        /// <summary>
        /// The level a candidate offered after the loop -- the expansion, the factorisation,
        /// the opened multiple angles -- is re-simplified at before the metric is asked: the
        /// default, whatever level the run itself was asked for.
        /// </summary>
        /// <remarks>
        /// Each re-simplification is a nested <see cref="Alternate"/>, and at the caller's own
        /// level the three cost three nested searches of that depth: 566 MB of
        /// <c>SimplifyHard</c>'s 735 at level 4, 77% of the run, for candidates the metric then
        /// ranked. Measured level by level, the third and fourth levels of a nested run
        /// register almost nothing new -- one or two trees where the first two register
        /// dozens -- and cost the same passes. So a candidate is simplified the way every
        /// default call simplifies, and ranked by the same metric against an outer run that
        /// still ran at the level asked for. A caller at the default level sees no difference;
        /// no pinned answer moved above it. https://github.com/asc-community/AngouriMath/issues/746
        /// </remarks>
        private static int CandidateLevel(int level) => Math.Min(Math.Abs(level), 2);

        /// <summary>
        /// How many times the best candidate's rate an expansion may rate and still be simplified
        /// as a candidate after the loop.
        /// </summary>
        /// <remarks>
        /// Simplifying an expansion is a nested search over it, and a long sum of quotients is
        /// the costliest thing that search meets: the common-denominator pass gathers it a pair of
        /// fractions at a time, simplifying each growing numerator in full. A letter stays one
        /// atom when a power of a sum is multiplied out, a quotient does not:
        /// <c>tanh(-2)</c> is <c>(1/e^4 - 1)/(1/e^4 + 1)</c>, and <c>((x + tanh(-2) - 2y)^2)^3</c>
        /// expanded rates 12488 against the input's 61, where <c>((x + c - 2y)^2)^3</c> rates 708.
        /// Simplifying it took 10 s of the 10.1 s the call took, 98% of that in the
        /// common-denominator pass, and it lost.
        /// Over the unit suite, CasBench, SimpSweep and CanonCheck, 15,000 expansions won and
        /// none of them rated more than 3.6 times the best candidate before it was simplified; the
        /// 45 that rated above eight times it all lost, and cost 26 s of the suite's 737 s of
        /// expansions. https://github.com/asc-community/AngouriMath/issues/2722
        /// </remarks>
        private const int MostAnExpansionOutgrowsTheBest = 8;

        internal static Entity PickSimplest(Entity one, Entity another)
            => one.SimplifiedRate < another.SimplifiedRate ? one : another;

        /// <summary>See more details in <see cref="Entity.Simplify(int)"/></summary>
        internal static Entity Simplify(Entity expr, int level)
        {
            if (ProductsOfMatrices.Frozen(expr) is var (frozen, products))
                return ProductsOfMatrices.SimplifiedSetAside(frozen, products, level);
            // Every rule reads the two sets of [1; 2] - [1; 2] as one number, whose difference is 0.
            // https://github.com/asc-community/AngouriMath/issues/3184
            if (ArithmeticOfSets.HasASetTwice(expr))
                return expr.InnerSimplified;
            simplifying++;
            try
            {
                // A nested run is looked up in what the runs before it answered; the outermost
                // one has no runs before it. See simplifications. Not while a limit reads an
                // approach, on which logarithms gather that do not gather on their own account:
                // the same tree simplified on two approaches, or on one and on none, is two answers.
                // Nor under a product of matrices set aside, whose name %1 is a matrix in one run and
                // an entry in another.
                if (simplifying == 1 || RewriteRecording.Current is not null || !expr.AllNodes(IsElementary)
                    || Algebra.LimitFunctional.IsReadingAnApproach || ProductsOfMatrices.AnySetAside)
                    return SimplifyAtDepth(expr, level);
                var kept = simplifications ??= new();
                if (kept.TryGetValue((expr, level), out var known) && Convenience.SettingsState.StillHolds(known.Under))
                    return known.Simplified;
                var under = Convenience.SettingsState.Snapshot();
                var simplified = SimplifyAtDepth(expr, level);
                if (kept.Count >= MostKept)
                    kept.Clear();
                kept[(expr, level)] = (simplified, under);
                return simplified;
            }
            finally
            {
                if (--simplifying == 0)
                    (expansions, simplifications) = (null, null);
            }
        }

        /// <summary>
        /// How many <see cref="Simplify(Entity, int)"/> calls this thread is inside: what the
        /// nested runs kept is dropped when the outermost one returns.
        /// </summary>
        [ThreadStatic] private static int simplifying;

        /// <summary>
        /// What the nested runs of the outermost <see cref="Simplify(Entity, int)"/> on this
        /// thread answered, by the tree and the level asked, each with the settings it was
        /// answered under.
        /// </summary>
        /// <remarks>
        /// A sum of two fractions simplifies its numerator and the product of its denominators,
        /// and a candidate's expansion and factorisation are simplified again, each a nested run
        /// of its own; the passes of every run meet the same sums, so the same trees are asked
        /// over and over. Under <c>u = sqrt((a x + 1)/(a x - 1))</c> Rubi's 7.4.2
        /// <c>e^(arcoth(a x)) (c - c/(a^2 x^2))^4</c> leaves a rational function whose
        /// simplification ran 1232 nested ones, of 214 trees. Kept on the terms
        /// <see cref="expansions"/> states: elementary trees only, used only under the settings
        /// they were answered under, and nothing where a derivation is being recorded.
        /// https://github.com/asc-community/AngouriMath/issues/746
        /// </remarks>
        [ThreadStatic] private static Dictionary<(Entity, int), (Entity Simplified, object?[] Under)>? simplifications;

        /// <summary>
        /// The expansions the polynomial passes made inside the outermost
        /// <see cref="Simplify(Entity, int)"/> on this thread, by the tree expanded, each with the
        /// settings it was made under.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="Alternate"/> expands each candidate and reads the expansion as a polynomial
        /// in every variable in turn, and then factors it in every variable, which expands it
        /// again; and nested simplifications meet the same candidate again, since a sum of
        /// fractions simplifies the product of its denominators afresh at each pass that meets
        /// it. <c>t^4/((b t^2 + a + a t^2)^2 (1 + t^2))</c>, the tangent's integrand for Rubi's
        /// 4.1.7 <c>sin(c + d x)^4/(a + b sin(c + d x)^2)^2</c>, expanded one product of 342
        /// terms 72 times, 24 trees of it three variables each, at 145 MB a time: 11 GB of
        /// the 12 GB its simplification cost. Under <c>u = sqrt((a x + 1)/(a x - 1))</c> Rubi's
        /// 7.4.2 <c>e^(arcoth(a x)) (c - c/(a^2 x^2))^4</c> asked to factor 200 polynomials in
        /// <c>1 - u^2</c> 2145 times, most of them past the degree the factoring takes and
        /// expanded to be told so: 5.4 GB.
        /// </para>
        /// <para>
        /// The expansion of a tree of numbers, variables, arithmetic and the elementary functions
        /// is a function of the tree and the settings, so one kept is the one the pass would make
        /// again: a tree is looked up by its value, and an expansion is used only while every
        /// setting reads as it did when it was made. Nothing else is kept -- a piecewise, a
        /// calculus operator or a statement simplifies through scopes of its own, an integral by
        /// integrating -- and nothing at all where a derivation is being recorded, whose steps the
        /// expansion writes down each time it runs.
        /// https://github.com/asc-community/AngouriMath/issues/746
        /// </para>
        /// </remarks>
        [ThreadStatic] private static Dictionary<Entity, (Entity Expanded, object?[] Under)>? expansions;

        /// <summary>
        /// The most entries <see cref="expansions"/> or <see cref="simplifications"/> holds before
        /// it is emptied.
        /// </summary>
        private const int MostKept = 1024;

        /// <summary>
        /// <paramref name="expr"/> expanded, as <see cref="Entity.Expand(int)"/> expands it, from
        /// <see cref="expansions"/> where it is there: inside a simplification the polynomial
        /// readers it asks expand through this.
        /// </summary>
        internal static Entity Expanded(Entity expr)
        {
            // Not kept under a product of matrices set aside, as simplifications are not.
            if (simplifying == 0 || RewriteRecording.Current is not null || !expr.AllNodes(IsElementary)
                || ProductsOfMatrices.AnySetAside)
                return expr.Expand();
            var kept = expansions ??= new();
            if (kept.TryGetValue(expr, out var known) && Convenience.SettingsState.StillHolds(known.Under))
                return known.Expanded;
            var under = Convenience.SettingsState.Snapshot();
            var expanded = expr.Expand();
            if (kept.Count >= MostKept)
                kept.Clear();
            kept[expr] = (expanded, under);
            return expanded;
        }

        /// <summary>A node whose simplification reads nothing but its children and the settings, outside a limit's approach.</summary>
        private static bool IsElementary(Entity node)
            => node is Number or Variable or Sumf or Minusf or Mulf or Divf or Powf or Logf
                or TrigonometricFunction or Absf or Signumf;

        private static Entity SimplifyAtDepth(Entity expr, int level)
        {
            var recording = RewriteRecording.Current;
            var simplified = Simplified(recording, Alternate(expr, level).First());
            // A condition the answer states on its own -- `not x = 0` on a quotient by x --
            // is taken off the answer, and only the answer: inside the search a `provided`
            // is what several rules read as "this candidate needs a condition", and taking it
            // off there let the substitution search accept candidates it had declined and
            // run `x/sin(x)` for a minute where it declined in half a second.
            // https://github.com/asc-community/AngouriMath/issues/1394
            var mark = recording?.Mark() ?? 0;
            var stated = Noted(recording, simplified, WithoutTheConditionsItStates(simplified), "ConditionsTheExpressionStates", mark);
            mark = recording?.Mark() ?? 0;
            return Noted(recording, stated, InPrintOrder(stated), "ProductsInPrintOrder", mark);
        }

        /// <summary>
        /// The answer with each product's factors in the order a product is written by hand: the
        /// number, then the letters and their powers, then the rest -- a function, an exponential,
        /// a sum -- each kind in the order it had. So <c>2 y sin(x)</c> and <c>x e^x</c>, not
        /// <c>2 sin(x) y</c> and <c>e^x x</c>: the references write it so (DLMF 5.5.1 is
        /// <c>Γ(z + 1) = z Γ(z)</c>), and ISO 80000-2 lets a function's argument go without
        /// parentheses, <c>sin nπ</c>, so a letter written after a function reads as part of its
        /// argument. https://github.com/asc-community/AngouriMath/issues/1628
        /// </summary>
        /// <remarks>
        /// Only the answer is put in this order. The canonical order the search sorts by puts a
        /// sine before every letter, and the rules that combine factors are binary: they meet
        /// <c>2 cos(x) sin(x)</c> as neighbours only because nothing sorts between them. Sorting
        /// letters first inside the search put <c>x</c> there, so <c>2 x sin(x) cos(x)</c> no
        /// longer became <c>x sin(2x)</c>, l'Hopital's rule saw its quotients grow a step sooner
        /// and <c>lim 1/x^2 - 1/sin(x)^2</c> at 0 was <c>NaN</c> where it is <c>-1/3</c>. Reordering a
        /// product changes no node count, so nothing that ranks candidates sees it, and a caller
        /// simplifying the answer again has it sorted back before any rule reads it.
        /// </remarks>
        internal static Entity InPrintOrder(Entity expression)
            => expression.Replace(static node => node is Entity.Mulf product ? FactorsInPrintOrder(product) : node);

        private static Entity FactorsInPrintOrder(Entity.Mulf product)
        {
            // Read before anything is built: this runs on every answer, and most products are
            // in order already, with one number at most and no quotient by a number's worth.
            var highest = 0;
            var numbers = 0;
            if (InOrder(product, ref highest, ref numbers))
                return product;
            var factors = new System.Collections.Generic.List<Entity>();
            Gather(product, factors);
            // A product with a transpose or a vector product in it, or a factor built from one, is a product of
            // matrices, which do not commute. https://github.com/asc-community/AngouriMath/issues/2147
            if (factors.Exists(static factor => IsAMatrixFactor(factor)
                    || factor is Entity.Divf(var dividend, var divisor) && (IsAMatrixFactor(dividend) || IsAMatrixFactor(divisor))))
                return product;
            // The numbers multiplied together, and a factor over something taken as a division by
            // it: 2 * y * 2 is 4 y, and 3 * (1 / s) is 3 / s. Both are the same value with the
            // same domain in fewer nodes, which is what the search would have preferred had it met
            // that shape; it met the factors apart, or a quotient beside them, and only this pass
            // brings them together. Left as they were, Simplify asked again of its own answer
            // gave a different one. https://github.com/asc-community/AngouriMath/issues/2725
            Entity? coefficient = null;
            var divisors = new System.Collections.Generic.List<Entity>();
            var rest = new System.Collections.Generic.List<Entity>(factors.Count);
            foreach (var factor in factors)
            {
                var numerator = factor;
                if (factor is Entity.Divf(var dividend, var divisor) && dividend is Entity.Number)
                {
                    divisors.Add(divisor);
                    numerator = dividend;
                }
                if (numerator is Entity.Number number)
                    coefficient = coefficient is null ? number : (coefficient * number).InnerSimplified;
                else
                    rest.Add(numerator);
            }
            var ordered = new System.Collections.Generic.List<Entity>(rest.Count + 1);
            if (coefficient is not null && (coefficient != Entity.Number.Integer.One || rest.Count == 0))
                ordered.Add(coefficient);
            for (var rank = 0; rank <= 2; rank++)
                foreach (var factor in rest)
                    if (FactorRank(factor) == rank)
                        ordered.Add(factor);
            Entity rebuilt = ordered[0];
            for (var j = 1; j < ordered.Count; j++)
                rebuilt = new Entity.Mulf(rebuilt, ordered[j]);
            foreach (var divisor in divisors)
                rebuilt = new Entity.Divf(rebuilt, divisor);
            return rebuilt;

            static bool IsAMatrixFactor(Entity factor)
                => factor is Entity.Transposef or Entity.Powf(Entity.Transposef, _) || ProductsOfMatrices.IsAMatrixNotWrittenOut(factor);

            static bool InOrder(Entity node, ref int highest, ref int numbers)
            {
                if (node is Entity.Mulf(var left, var right))
                    return InOrder(left, ref highest, ref numbers) && InOrder(right, ref highest, ref numbers);
                if (node is Entity.Divf(Entity.Number, _) || node is Entity.Number && ++numbers > 1)
                    return false;
                var rank = FactorRank(node);
                if (rank < highest)
                    return false;
                highest = rank;
                return true;
            }

            static void Gather(Entity node, System.Collections.Generic.List<Entity> into)
            {
                if (node is Entity.Mulf(var left, var right))
                {
                    Gather(left, into);
                    Gather(right, into);
                }
                else
                    into.Add(node);
            }
        }

        /// <summary>0 for a number, 1 for a letter or a power of one, 2 for anything else.</summary>
        /// <remarks>
        /// A power with a number for its exponent ranks as its base, so <c>x^2</c> and
        /// <c>sqrt(x)</c> are letters and <c>sqrt(2)</c> is a number. A letter raised to a letter
        /// is still a power of that letter, as in <c>a x^n</c>; but <c>e</c> raised to anything
        /// but a number is the exponential function, and so is a number raised to a letter:
        /// <c>x e^x</c>, <c>n 2^n</c>.
        /// </remarks>
        private static int FactorRank(Entity factor) => factor switch
        {
            Entity.Number => 0,
            Entity.Variable => 1,
            Entity.Powf(var @base, Entity.Number) => FactorRank(@base),
            Entity.Powf(Entity.Variable @base, _) when @base != Entity.Variable.e => 1,
            _ => 2
        };

        /// <summary>
        /// <paramref name="expression"/> with every conjunct of its condition that the
        /// expression states on its own taken off. At the top only: a case of a piecewise is
        /// taken where its predicate holds and falls through to the next where it does not,
        /// so a predicate there is not redundant even where the case's expression is
        /// undefined without it.
        /// </summary>
        private static Entity WithoutTheConditionsItStates(Entity expression)
            => expression is Providedf(var inner, var predicate)
                ? PredicateEntailment.WithoutWhatTheExpressionImplies(inner, predicate) switch
                {
                    Entity.Boolean { Value: true } => inner,
                    var kept when kept == predicate => expression,
                    var kept => new Providedf(inner, kept),
                }
                : expression;

        /// <summary>
        /// <see cref="Entity.InnerSimplified"/>, and the whole-expression step it takes written
        /// down where somebody is recording.
        /// </summary>
        /// <remarks>
        /// A derivation is a chain of whole expressions, and a rewrite pass only ever records the
        /// subexpressions it changed -- so the passes below have to say what they turned into or
        /// the chain has a hole in it wherever the simplifier tidied up. Free when nobody is
        /// listening: one ambient read per stage, against a tree walk per stage.
        /// See <see cref="RewriteRecording.PathFrom(Entity, Entity)"/>.
        /// </remarks>
        private static Entity Simplified(RewriteRecording? recording, Entity expression)
        {
            if (recording is null)
                return expression.InnerSimplified;
            var mark = recording.Mark();
            var simplified = expression.InnerSimplified;
            if (simplified != expression)
                recording.Note(expression, simplified, null, nameof(Entity.InnerSimplified), mark);
            return simplified;
        }

        /// <summary>
        /// An expression the simplifier produced by something that is not a rewrite pass, written
        /// down for the same reason as <see cref="Simplified(RewriteRecording, Entity)"/>. The
        /// mark is taken with <see cref="RewriteRecording.Mark"/> before the work started.
        /// </summary>
        private static Entity Noted(RewriteRecording? recording, Entity before, Entity after, string name, int mark)
        {
            if (recording is not null && after != before)
                recording.Note(before, after, null, name, mark);
            return after;
        }

        /// <summary>
        /// The tidying pass every stage of <see cref="Alternate(Entity, int)"/> runs: get
        /// the quotients and the signs into their usual shape, put the operands in order,
        /// then collect like terms.
        /// </summary>
        /// <remarks>
        /// Composed once, statically, out of <see cref="RewriteRules"/> rather than written
        /// out as a chain of <c>Replace</c> calls -- so the sequence is a value that can be
        /// named, printed and tested, and so each stage of it is a registry entry other
        /// code can reach on its own. The passes and their order are unchanged.
        /// </remarks>
        [ConstantField]
        private static readonly Transformation simplifyChildren =
            Transformation.Rewriting(RewriteRules.InvertNegativePowers)
                .Then(Transformation.Rewriting(RewriteRules.InvertNegativeMultipliers))
                .Then(Transformation.Rewriting(RewriteRules.CanonicalOrder))
                .Then(Transformation.InnerSimplification)
                .Then(Transformation.Rewriting(RewriteRules.Common))
                .Then(Transformation.InnerSimplification);

        internal static Entity SimplifyChildren(Entity expr)
        {
            var recording = RewriteRecording.Current;
            if (recording is null)
                return simplifyChildren.ApplyOrKeep(expr);
            var mark = recording.Mark();
            var simplified = simplifyChildren.ApplyOrKeep(expr);
            // The chain above is six stages, two of which are inner simplifications that record
            // nothing of their own, so the composition is the smallest step a reader can be
            // handed here without the chain coming apart in the middle.
            return Noted(recording, expr, simplified, nameof(SimplifyChildren), mark);
        }

        /// <summary>Finds all alternative forms of an expression</summary>
        internal static IEnumerable<Entity> Alternate(Entity src, int level)
        {
            var recording = RewriteRecording.Current;
            if (src is FiniteSet ss)
            {
                var setMark = recording?.Mark() ?? 0;
                return new[] { Noted(recording, src, ss.Apply(ent => ent.Simplify()).InnerSimplified, "Elementwise", setMark) };
            }
            if (src is Number or Variable or Entity.Boolean)
                return new[] { src };
            var stage1 = Simplified(recording, src);

#if DEBUG
            if (MathS.Diagnostic.CatchOnSimplify.Value(stage1))
                throw new MathS.Diagnostic.DiagnosticCatchException();
#endif

            if (stage1 is Number or Variable or Entity.Boolean)
                return new[] { stage1 };

            // List of criteria for expr's complexity
            var history = new SortedDictionary<double, HashSet<Entity>>();
            // What has been registered, so that a pass which changed nothing does not register
            // the same tree again. Registering is a CanonicalOrder rewrite, an inner
            // simplification and two ratings before the history set declines the repeat, and on
            // SimplifyHard 298 of a level-4 run's 363 registrations were repeats: 874 MB of
            // sorting and 718 MB of simplifying to add nothing. Same tree, same registration,
            // so the set of candidates is what it was.
            var registered = new HashSet<Entity>();
            void AddHistory(Entity expr)
            {
                if (!registered.Add(expr))
                    return;
#if DEBUG
                if (MathS.Diagnostic.CatchOnSimplify.Value(expr)) throw new MathS.Diagnostic.DiagnosticCatchException();
#endif
                void __IterAddHistory(Entity expr)
                {
                    var refexpr = Simplified(recording, expr.Rewrite(RewriteRules.CanonicalOrder));
                    var compl1 = refexpr.SimplifiedRate;
                    var compl2 = expr.SimplifiedRate;
                    var n = compl1 > compl2 ? expr : refexpr;
                    var ncompl = Math.Min(compl2, compl1);
                    if (history.TryGetValue(ncompl, out var ncomplList))
                        ncomplList.Add(n);
                    else
                        history[ncompl] = new HashSet<Entity> { n };
                }
                __IterAddHistory(expr);
                // Only where inverting the negative powers produced a different tree: on the
                // same tree the second registration re-sorts it, inner-simplifies it and rates it
                // again to add an entity the set already holds. Measured on SimplifyHard, the
                // registrations were 862 MB of a level's 976 MB, and this input never has a
                // negative power to invert.
                var inverted = expr.Rewrite(RewriteRules.InvertNegativePowers);
                if (!inverted.Equals(expr))
                    __IterAddHistory(inverted);

                MultithreadingFunctional.ExitIfCancelled();
            }

            AddHistory(stage1);
            var res = stage1;

            // A boolean expression minimised properly, offered as one more candidate rather
            // than taken. The rewrite rules reach absorption and stop there, so
            // `a and b or a and not b` factored to `a and (b or not b)` and had no rule to
            // finish it. Quine-McCluskey covers that, excluded middle, non-contradiction and
            // every larger cover in one procedure.
            //
            // A candidate can only be returned where it is the shortest on offer, so this
            // cannot make any expression's answer longer -- which is also what settles
            // https://github.com/asc-community/AngouriMath/issues/769, where an `implies`
            // rewrite won at 12 nodes against the 16-node input because the 4-node minimal
            // form was never generated for it to lose to.
            // https://github.com/asc-community/AngouriMath/issues/768
            var minimiserMark = recording?.Mark() ?? 0;
            if (Functions.Boolean.Minimiser.Minimise(stage1) is { } minimised)
                AddHistory(Noted(recording, stage1, minimised, "Minimise", minimiserMark));

            for (int i = 0; i < Math.Abs(level); i++)
            {
                var sortLevel = i switch
                {
                    1 => TreeAnalyzer.SortLevel.MIDDLE_LEVEL,
                    2 => TreeAnalyzer.SortLevel.LOW_LEVEL,
                    _ => TreeAnalyzer.SortLevel.HIGH_LEVEL
                };
                // Clearing a surd out of a two-term denominator, before anything else has
                // rearranged the quotient. Taken rather than offered as a candidate: the
                // complexity metric ties on it -- 1/(sqrt(3)+5) and (sqrt(3)-5)/(-22) rate
                // the same -- and a tie is settled by whichever candidate came first, which
                // is an accident rather than a preference.
                // https://github.com/asc-community/AngouriMath/issues/205
                if (res.AnyNode(child => child is Divf))
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.RationalizeDenominator)));

                res = Simplified(recording, res.Rewrite(RewriteRules.CanonicalOrderAt(sortLevel)));
                if (res.AnyNode(child => child is Powf))
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.Power)));

                AddHistory(res = SimplifyChildren(res));

                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.InvertNegativePowers).Rewrite(RewriteRules.DivisionPreparing)));

                // Lowest terms, offered as one more candidate rather than taken. Cancelling
                // means multiplying out, and a quotient that cancels down to a polynomial
                // was often better off in the form it was already written in:
                // 3x^2 (u + 2)^2 / (3x^2) is (u + 2)^2, which the rules below reach as it
                // stands, and u^2 + 4u + 4 only once this has expanded it. The complexity
                // metric is what should decide between them.
                if (res.AnyNode(child => child is Divf))
                    AddHistory(Simplified(recording, res.Rewrite(RewriteRules.PolynomialGcdCancellation)));

                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.PolynomialLongDivision)));


                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.NormalTrigonometricForm)));
                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.CollapseMultipleFractions)));
                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.CommonDenominatorAt(sortLevel))));
                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.InvertNegativePowers).Rewrite(RewriteRules.DivisionPreparing)));
                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.Power)));
                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.Trigonometric)));
                AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.CollapseTrigonometricFunctions)));

                if (res.AnyNode(child => child is TrigonometricFunction))
                {
                    // The Pythagorean pair found anywhere in a sum -- the binary rule above sees
                    // it only where the sort has made it a node. Inside this block, since the
                    // gathered matcher visits every sum and an expression without a
                    // trigonometric function has nothing for it to find: on the unconditional
                    // line above it cost SimplifyEasy 5% of its allocation for no answer.
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.PythagoreanIdentity)));
                    var res1 = Simplified(recording, res.Rewrite(RewriteRules.ExpandTrigonometric));
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.Trigonometric).Rewrite(RewriteRules.Common)));
                    AddHistory(res1);
                    res = PickSimplest(res, res1);
                    AddHistory(res = res.Rewrite(RewriteRules.CollapseTrigonometricFunctions).Rewrite(RewriteRules.Trigonometric));

                    // Multiple angles opened up, then gathered again by the ordinary rules.
                    // Offered as a candidate rather than taken: written out, sin(4x) is far
                    // longer than it started, and only worth it where the pieces cancel --
                    // which is what the complexity metric is for.
                    var expandedAngles = Simplified(recording, res
                        .Rewrite(RewriteRules.ExpandMultipleAngle)
                        .Rewrite(RewriteRules.NormalTrigonometricForm));
                    if (expandedAngles != res)
                    {
                        AddHistory(expandedAngles);
                        AddHistory(Simplified(recording, SimplifyChildren(expandedAngles)
                            .Rewrite(RewriteRules.Trigonometric)
                            .Rewrite(RewriteRules.Common)));
                    }
                }


                if (res.AnyNode(child => child is Statement))
                {
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.Boolean)));
                }


                if (res.AnyNode(child => child is ComparisonSign))
                {
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.InequalityEquality)));
                }

                // A binomial coefficient is three factorials, and its identities live in the
                // gathering set. https://github.com/asc-community/AngouriMath/issues/1409
                if (res.AnyNode(child => child is Factorialf or Binomialf))
                {
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.ExpandFactorialDivisions)));
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.FactorizeFactorialMultiplications)));
                }


                if (res.AnyNode(child => child is Powf or Logf))
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.Power)));

                if (res.AnyNode(child => child is Set))
                {
                    var replaced = res.Rewrite(RewriteRules.SetOperator);

                    AddHistory(res = Simplified(recording, replaced));
                }


                if (res.AnyNode(child => child is Phif))
                    AddHistory(res = Simplified(recording, res.Rewrite(RewriteRules.PhiFunction)));

                Entity? possiblePoly = null;
                // Expanded once for every variable rather than once a variable: the expansion
                // does not depend on which one it is then read in.
                Entity? expanded = null;
                foreach (var var in res.Vars)
                {
                    // A name a product of matrices is set aside under is not the variable of a polynomial: read
                    // as one, AᵀB to the power 0 was the polynomial 1. https://github.com/asc-community/AngouriMath/issues/2936
                    if (ProductsOfMatrices.IsAMatrixNotWrittenOut(var))
                        continue;
                    var polyMark = recording?.Mark() ?? 0;
                    if ((recording is null
                            ? TryPolynomialOfExpanded(expanded ??= Expanded(res), var, out var resPoly)
                            : TryPolynomial(res, var, out resPoly))
                        && (possiblePoly is null || resPoly.Complexity < possiblePoly.Complexity))
                        AddHistory(possiblePoly = Noted(recording, res, resPoly, "AsPolynomial", polyMark));
                }
                if (possiblePoly is { } && possiblePoly.Complexity < res.Complexity)
                    res = possiblePoly;

                // The factored form is offered as one more candidate rather than taken:
                // (x + 1)^2 is worth having over x^2 + 2x + 1, but x^100 - 1 factors into
                // something far longer than it started, and the complexity metric is what
                // should decide between them.
                foreach (var var in res.Vars)
                {
                    if (ProductsOfMatrices.IsAMatrixNotWrittenOut(var))
                        continue;
                    var factorMark = recording?.Mark() ?? 0;
                    if (PolynomialFactoring.TryFactor(res, var, out var factoredPoly))
                        AddHistory(Noted(recording, res, factoredPoly, "Factorize", factorMark));
                }


                AddHistory(res = res.Rewrite(RewriteRules.Common));


                AddHistory(res = res.Rewrite(RewriteRules.NumericNeat));

                /*
                This was intended to simplify expressions as polynomials over nodes, some kind of
                greatest common node and simplifying over it. However, the current algorithm does
                not solve this issue completely and yet too slow to be accepted.

                AddHistory(res = TreeAnalyzer.Factorize(res));
                */

                res = history[history.Keys.Min()].First();
            }
            if (level > 0) // if level < 0 we don't check whether expanded version is better
            {
                var expandMark = recording?.Mark() ?? 0;
                // Simplified only where it might win: see MostAnExpansionOutgrowsTheBest.
                // https://github.com/asc-community/AngouriMath/issues/2722
                var expansion = Expanded(res);
                if (expansion.SimplifiedRate <= MostAnExpansionOutgrowsTheBest * history.Keys.Min())
                    AddHistory(Noted(recording, res, expansion, nameof(Entity.Expand), expandMark).Simplify(-CandidateLevel(level)));
                var factorizeMark = recording?.Mark() ?? 0;
                // The **rule-based** factorisation, not `Entity.Factorize` -- which now also asks
                // the polynomial layer, and whose answers must not become candidates here. The
                // cost model prefers the expanded form (`x ^ 6 - 1` rates 12 expanded against 58
                // factored), so a factored candidate wins only where the metric is closest, and
                // those are exactly the places a factored answer is least wanted: `x^3/3 + x^2/2`
                // becomes `(3 + 2 * x) * x ^ 2 / 6`, an antiderivative in a form no one writes.
                // Offering the layer here is #746 tier 2's pluggable cost model, not this.
                // https://github.com/asc-community/AngouriMath/issues/1018
                AddHistory(Noted(recording, res,
                    Transformation.RuleBasedFactorizationAtLevel(2).ApplyOrKeep(res),
                    nameof(Entity.Factorize), factorizeMark).Simplify(-CandidateLevel(level)));

                // A multiple angle written out is worth having only where the pieces then
                // cancel, so it has to be simplified in full before the metric can be
                // asked -- the same reason Expand and Factorize are re-simplified above,
                // and for the same reason it is a candidate rather than a step. The pass
                // inside the loop offers the opened form to the trigonometric rules only,
                // which settles an expression that is already one term; it cannot settle
                // one whose cancellation needs a common denominator, because the passes
                // that build one ran earlier in the loop, while the angles were still shut.
                // That is https://github.com/asc-community/AngouriMath/issues/557: the
                // reporter's second expression is 0, and reaches 0 through
                // 2 sin(t) cos(t) and not through sin(2t).
                var openedAngles = Simplified(recording, res
                    .Rewrite(RewriteRules.ExpandMultipleAngle)
                    .Rewrite(RewriteRules.NormalTrigonometricForm));
                if (openedAngles != res)
                {
                    // Expanded, and for the same reason res is expanded above: the
                    // cancellation only shows up once the products are multiplied out.
                    var openedMark = recording?.Mark() ?? 0;
                    AddHistory(Noted(recording, openedAngles, Expanded(openedAngles), nameof(Entity.Expand), openedMark).Simplify(-CandidateLevel(level)));
                }
            }

            // A rational function's canonical form, offered as one more candidate. The passes
            // above gather fractions a pair or a sort level at a time, which reaches most sums of
            // fractions and not all: x/(x + y) + y/(x + y) stayed as it was, and so did
            // 1/(1 - (b/a)^2) - a^2/(a^2 - b^2), whose canonical forms are 1 and 0 with their
            // conditions. RationalCanonicalization decides every such identity, and the complexity
            // metric decides whether its quotient is the better answer, which as an expanded
            // quotient it often is not. Last, so that a tie goes to the form the rules reached;
            // with whole coefficients, so that it reads 2/(4x^2 + 1) and not (1/2)/(x^2 + 1/4);
            // and only where there is a quotient to gather, since a polynomial's canonical form is
            // its expansion, which is offered above. That is asked by a walk that allocates
            // nothing: SimplifyEasy, which has a logarithm in it and is never a rational function,
            // allocated 3.4% more when it was asked through Nodes. Only up to a complexity of 64,
            // well above the 11 to 39 of the identities this is for, so that a large quotient is
            // not gathered for a form that will mostly lose. And not while the integrator is
            // running: its rules read the shape of what Simplify hands back, and a gathered
            // quotient that rated shorter sent 1/(b cosh x + c sinh x + sqrt(b^2 - c^2))^4 down a
            // route that took 4.8 s to an answer of 737 characters, where master's took 1.1 s to
            // one of 427.
            // https://github.com/asc-community/AngouriMath/issues/2137
            var canonicalMark = recording?.Mark() ?? 0;
            if (!Algebra.Integration.IsIntegrating && stage1.Complexity <= 64 && IsARationalFunctionWithAQuotient(stage1)
                && RationalFunction.TryCanonicalize(stage1, out var canonical, wholeCoefficients: true))
                AddHistory(Noted(recording, stage1, canonical, "RationalCanonicalization", canonicalMark));

            // The constant a rational function of sines and cosines is, where it is one. The rules
            // above open an angle sum, double an angle and take the Pythagorean pair a step at a
            // time, and an identity that needs all three in one order was not reached:
            // sin(a/2)^2 - (1 - cos(a))/2, the Weierstrass forms and sum-to-product, and the tangent
            // addition formula. TrigonometricIdentity decides every such identity. It is the value
            // wherever the expression has one, so the condition is the expression's own domain, as
            // for a - a. Under the same complexity bound as the quotient above, and asked by a walk
            // that allocates nothing. Not where the rules already reached the same answer, so that
            // what a derivation records is their steps and not one step that names no identity.
            // https://github.com/asc-community/AngouriMath/issues/2142
            var identityMark = recording?.Mark() ?? 0;
            if (stage1.Complexity <= 64 && IsARationalFunctionOfTrigonometricFunctions(stage1)
                && TrigonometricIdentity.TryConstant(stage1, out var identity)
                && identity.Provided(stage1.DomainCondition) is var proved && !registered.Contains(proved))
                AddHistory(Noted(recording, stage1, proved, "TrigonometricIdentity", identityMark));

            return history.Values.SelectMany(x => x);
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is made of numbers, variables, sums, differences,
        /// products, quotients and whole powers alone, with a quotient or a negative power among
        /// them: the expressions <see cref="RationalFunction.TryCanonicalize"/> may gather into
        /// one quotient.
        /// </summary>
        private static bool IsARationalFunctionWithAQuotient(Entity expr)
        {
            var quotient = false;
            return IsARationalFunction(expr, ref quotient) && quotient;
        }

        private static bool IsARationalFunction(Entity node, ref bool quotient)
        {
            switch (node)
            {
                case Number or Variable:
                    return true;
                case Divf(var dividend, var divisor):
                    quotient = true;
                    return IsARationalFunction(dividend, ref quotient) && IsARationalFunction(divisor, ref quotient);
                case Powf(var @base, Integer exponent):
                    quotient |= exponent.EInteger.Sign < 0;
                    return IsARationalFunction(@base, ref quotient);
                case Sumf(var left, var right):
                    return IsARationalFunction(left, ref quotient) && IsARationalFunction(right, ref quotient);
                case Minusf(var left, var right):
                    return IsARationalFunction(left, ref quotient) && IsARationalFunction(right, ref quotient);
                case Mulf(var left, var right):
                    return IsARationalFunction(left, ref quotient) && IsARationalFunction(right, ref quotient);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is made of numbers, variables, the four operations, whole
        /// powers and sines, cosines, tangents, cotangents, secants and cosecants, with at least one
        /// of those: the expressions <see cref="TrigonometricIdentity.TryConstant"/> may decide.
        /// What the functions are applied to is its own question.
        /// </summary>
        private static bool IsARationalFunctionOfTrigonometricFunctions(Entity expr)
        {
            var trigonometric = false;
            return IsARationalFunctionOfTrigonometricFunctions(expr, ref trigonometric) && trigonometric;
        }

        private static bool IsARationalFunctionOfTrigonometricFunctions(Entity node, ref bool trigonometric)
        {
            switch (node)
            {
                case Number or Variable:
                    return true;
                case Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf:
                    trigonometric = true;
                    return true;
                case Divf(var dividend, var divisor):
                    return IsARationalFunctionOfTrigonometricFunctions(dividend, ref trigonometric)
                        && IsARationalFunctionOfTrigonometricFunctions(divisor, ref trigonometric);
                case Powf(var @base, Integer):
                    return IsARationalFunctionOfTrigonometricFunctions(@base, ref trigonometric);
                case Sumf(var left, var right):
                    return IsARationalFunctionOfTrigonometricFunctions(left, ref trigonometric)
                        && IsARationalFunctionOfTrigonometricFunctions(right, ref trigonometric);
                case Minusf(var left, var right):
                    return IsARationalFunctionOfTrigonometricFunctions(left, ref trigonometric)
                        && IsARationalFunctionOfTrigonometricFunctions(right, ref trigonometric);
                case Mulf(var left, var right):
                    return IsARationalFunctionOfTrigonometricFunctions(left, ref trigonometric)
                        && IsARationalFunctionOfTrigonometricFunctions(right, ref trigonometric);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Sorts an expression into a polynomial.
        /// See more at <see cref="MathS.TryPolynomial"/>
        /// </summary>
        internal static bool TryPolynomial(Entity expr, Variable variable,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)]
            out Entity? dst)
            => TryPolynomialOfExpanded(expr.Expand(), variable, out dst);

        /// <summary><see cref="TryPolynomial"/> of an expression already expanded.</summary>
        private static bool TryPolynomialOfExpanded(Entity expanded, Variable variable,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)]
            out Entity? dst)
        {
            dst = null;
            var children = Sumf.LinearChildren(expanded);
            var monomialsByPower = Algebra.AnalyticalSolving.PolynomialSolver.GatherMonomialInformation
                <EInteger, TreeAnalyzer.PrimitiveInteger>(children, variable);
            if (monomialsByPower == null)
                return false;
            var res = BuildPoly(monomialsByPower, variable);
            if (res is null)
                return false;
            dst = res;
            return true;
        }
        internal static Entity? BuildPoly(Dictionary<EInteger, Entity> monomialsByPower, Variable x)
        {
            var terms = new List<Entity>();
            foreach (var index in monomialsByPower.Keys.OrderByDescending(x => x))
            {
                var pair = new KeyValuePair<EInteger, Entity>(index, monomialsByPower[index]);
                if (pair.Key.IsZero)
                {
                    terms.Add(pair.Value.InnerSimplified);
                    continue;
                }

                var px = pair.Key.Equals(EInteger.One) ? x : MathS.Pow(x, pair.Key);
                terms.Add(pair.Value == 1 ? px : pair.Value.InnerSimplified * px);
            }

            if (terms.Count == 0)
                return null;
            var dst = terms[0];
            for (int i = 1; i < terms.Count; i++)
                if (terms[i] is Mulf(Real { IsNegative: true } r, var m))
                    dst -= -r * m;
                else
                    dst += terms[i];
            return dst.InnerSimplified;
        }

        internal static Entity ParaphraseInterval(Entity entity, Entity left, bool leftClosed, Entity right, bool rightClosed)
        {
            var leftCon = ConditionallyGreater(entity, left);
            if (leftClosed)
                leftCon |= entity.EqualTo(left);
            var rightCon = ConditionallyGreater(right, entity);
            if (rightClosed)
                rightCon |= entity.EqualTo(right);
            return leftCon & rightCon;
        }

        /// <summary>
        /// <paramref name="left"/> exceeds <paramref name="right"/>, stated as a comparison of
        /// their difference against zero — which is the form the inequality rules can decide.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="SimplifyChildren"/> alone is not enough to reach that form. It simplifies
        /// the operands and leaves the sum standing, so <c>a - a / 3</c> comes back as
        /// <c>a + -a / 3</c> — two terms in one variable, which no rule about a sign can read.
        /// <see cref="Transformation.RationalCanonicalization"/> collects them into
        /// <c>2/3 * a</c>, and a rational multiple of something is positive exactly when that
        /// something is, so <c>a in (a / 3; 3 * a)</c> is <c>a &gt; 0</c>.
        /// </para>
        /// <para>
        /// It was <c>a in (a / 2; 2 * a)</c> alone that answered before, and by coincidence
        /// rather than by this route: nothing collected the terms, and the answer came out of
        /// <see cref="Entity.Simplify(int)"/>'s candidate search happening to reach it for that
        /// one denominator. Three, four, five and six were all left as written.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1056">#1056</a>
        /// </para>
        /// <para>
        /// Then the comparison itself is normalised, and that is what makes the answer reachable
        /// rather than merely correct. <c>Simplify</c> prunes a candidate by
        /// <c>SimplifiedRate</c> at each step, and <c>2/3 * a &gt; 0 and 2 * a &gt; 0</c> rates 26
        /// where the membership it came from rates 25 — one point worse, so it was discarded
        /// before anything could reduce it to <c>a &gt; 0</c>, which rates 8. The <c>n = 2</c> case
        /// answered only because <c>1/2 * a &gt; 0 and a &gt; 0</c> happens to rate 24. Dividing
        /// out the positive factor here, with the rule set that already knows how, means the
        /// candidate is born at its best rate instead of having to survive on the way there.
        /// </para>
        /// <para>
        /// Two named transformations rather than a call back into <see cref="Entity.Simplify(int)"/>,
        /// deliberately: this runs inside a rewrite rule that <c>Simplify</c> itself applies, and
        /// the full simplifier here would be a cycle through the interval rule rather than a
        /// deeper answer.
        /// </para>
        /// </remarks>
        internal static Entity ConditionallyGreater(Entity left, Entity right)
            => decideSign.ApplyOrKeep(
                Transformation.RationalCanonicalization.ApplyOrKeep(SimplifyChildren(left - right)) > 0);

        /// <summary>
        /// Divides a decidably-signed numeric factor out of a comparison with zero, which is what
        /// takes <c>2/3 * a &gt; 0</c> to <c>a &gt; 0</c>. Held as a field so the chain is built
        /// once rather than per interval end.
        /// </summary>
        [ConstantField]
        private static readonly Transformation decideSign =
            Transformation.Rewriting(RewriteRules.InequalityEquality);

        /// <summary>
        /// Divides the given expression by the divisor.
        /// Requires a given node to exactly match the divisor,
        /// so no "smart" division can be applied.
        /// (e. g. pi / 2 divide by pi would work, but
        /// (2 a) / 2 won't be divided by 4a)
        /// </summary>
        /// <returns>The result if valid, null otherwise</returns>
        internal static Entity? DivideByEntityStrict(Entity expr, Entity divisor)
            => expr switch
            {
                var same when same == divisor => 1,
                Sumf(var left, var right) => 
                    DivideByEntityStrict(left, divisor) is { } l && 
                    DivideByEntityStrict(right, divisor) is { } r
                    ? l + r
                    : null,
                Minusf(var left, var right) => 
                    DivideByEntityStrict(left, divisor) is { } l && 
                    DivideByEntityStrict(right, divisor) is { } r
                    ? l - r
                    : null,
                Mulf(var left, var right) =>
                    DivideByEntityStrict(left, divisor) is { } l
                    ? l * right 
                    : DivideByEntityStrict(right, divisor) is { } r
                        ? left * r
                        : null,
                Divf(var left, var right) =>
                    DivideByEntityStrict(left, divisor) is { } l
                    ? l / right
                    : DivideByEntityStrict(right, divisor is Powf(var newDiv, Integer(-1)) ? newDiv : divisor.Pow(-1)) is { } r
                        ? left / r
                        : null,
                _ => null
            };

        /// <summary>
        /// If it can, it will find coefficients 
        /// [a_1, a_2, ..., a_n] such that for
        /// given rational forms [p_1, p_2, ..., p_n]
        /// it is true that 
        /// q = a_1 * p_1 + a_2 * p_2 + ... + a_n * p_n
        /// </summary>
        /// <returns>
        /// The sequence of pairs coef-form or
        /// null if it cannot find them
        /// </returns>
        internal static IEnumerable<(Integer coef, Rational form)>? RepresentRational(Rational q, IEnumerable<Rational> forms)
        {
            if (q.Denominator > 600)
                return null;
            var res = new List<(Integer coef, Rational form)>();
            foreach (var form in forms.OrderBy(c => -c.AsDouble()))
            {
                if (form > q)
                    continue;
                //if (q.Denominator % form.Denominator != 0)
                //    continue;
                /*
                 * a/b = k * c/d + e/f
                 * 
                 * We need to find such k (the result of "integer" division of rationals)
                 * and e, f such that e/f is the remainder of that division.
                 * 
                 * 1. Get the common denominator:
                 * (ad, cb) <- (a/b * bd, c/d * bd)
                 * 
                 * 2. Perform normal integer division
                 * We get ad = k * cb + e
                 * 
                 * 3. f = e / bd
                 * 
                 */

                var bd = q.Denominator * form.Denominator;
                var (ad, cb) = ((Integer)(q * bd), (Integer)(form * bd));
                var (k, e) = (ad.IntegerDiv(cb), ad % cb);
                var newQ = (Rational)(e / bd);

                if (q.Denominator % newQ.Denominator == 0)
                {
                    q = newQ;
                    res.Add((k, form));
                }
            }
            if (q.IsZero)
                return res;
            return null;
        }
    }
}