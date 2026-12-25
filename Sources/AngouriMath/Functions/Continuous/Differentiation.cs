//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Transformations;
using PeterO.Numbers;

namespace AngouriMath
{
    // Adding function Derive to Entity
    partial record Entity
    {
        /// <summary>
        /// Finds the symbolical derivative of the given expression
        /// </summary>
        /// <param name="variable">
        /// Over which variable to find the derivative
        /// </param>
        /// <returns>
        /// The derived expression which might contain <see cref="Derivativef"/> nodes,
        /// or the initial one
        /// </returns>
        /// <example>
        /// <code>
        /// using System;
        /// using static AngouriMath.MathS;
        /// 
        /// var (x, y) = Var("x", "y");
        /// var expr1 = Sqr(x) + Sin(y * x);
        /// Console.WriteLine(expr1);
        /// Console.WriteLine(expr1.Differentiate(x));
        /// Console.WriteLine(expr1.Differentiate(y));
        /// Console.WriteLine(expr1.Differentiate(y).Differentiate(x));
        /// </code>
        /// Prints
        /// <code>
        /// x ^ 2 + sin(y * x)
        /// 2 * x + cos(y * x) * y
        /// cos(y * x) * x
        /// -sin(y * x) * y * x + cos(y * x) 
        /// </code>
        /// </example>
        public Entity Differentiate(Variable variable)
            // Nothing varies with respect to a name that cannot vary, so the answer is 0 --
            // and it is an answer, not a refusal, which is why it is given here rather than
            // left as an unresolved Derivativef for the nodes that build one.
            //
            // The test is whether the name evaluates to a number, not whether it is spelled
            // like a constant: a name a *binder* declares can vary even when it is spelled
            // `pi`, and it evaluates to itself. That is what keeps this compatible with
            // https://github.com/asc-community/AngouriMath/issues/984, whose answer to
            // `derivative(pi ^ 2, pi)` is over the variable the binder holds. This call has
            // no binder in it, and the constant arrives directly in the position that says
            // what varies.
            // https://github.com/asc-community/AngouriMath/issues/993
            => variable.Evaled is Number ? 0
                : Transformation.Differentiation(variable).ApplyOrKeep(this);

        /// <summary>
        /// What <see cref="Differentiate(Variable)"/> does, reachable by
        /// <see cref="Transformation.Differentiation(Variable)"/> without going back
        /// through the public method and round again.
        /// </summary>
        internal Entity DifferentiateOnce(Variable variable)
            => DerivativeOver(variable).InnerSimplified;

        /// <summary>
        /// The derivative over <paramref name="variable"/>, unsimplified: zero for a node that is
        /// a constant in it, and the node's own rule, <see cref="InnerDifferentiate(Variable)"/>,
        /// for any other. Every rule asks this of its parts rather than asking their rules.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A rule writes the chain rule, and its outer factor can have no value where the node
        /// has one: <c>sqrt(c)</c> gave <c>1/2 c^(-1/2) * 0</c>, and <c>arcsin(c)</c> a factor
        /// with no value at <c>c = 1</c>. Zero times a factor keeps the condition the factor is
        /// defined under, so <c>sqrt(c) x</c> differentiated to <c>sqrt(c) provided not c = 0</c>,
        /// with no value at <c>c = 0</c>, where the derivative is <c>sqrt(0) = 0</c>; an
        /// antiderivative carrying <c>sqrt(D)</c> had no value anywhere at a discriminant
        /// <c>D = 0</c>. Nothing varies with the variable here, so the answer is zero with no
        /// condition, as it already was for a node with no rule of its own, the modulus and the
        /// sign. That holds where the constant has no value too, <c>ln(c - c)</c>: a derivative is
        /// claimed only where the expression has a value.
        /// </para>
        /// <para>
        /// Not where a zero loses what the node says besides a value. A set or a matrix is
        /// differentiated elementwise, <c>{ 1, 2 }</c> to <c>{ 0 }</c>. A <c>provided</c> and a
        /// piecewise keep their own conditions, which their rules write onto the derivative. A
        /// written NaN stays NaN, as <see cref="Number"/>'s rule keeps it. Their rules reach the
        /// constants inside them through this method.
        /// </para>
        /// </remarks>
        internal Entity DerivativeOver(Variable variable)
        {
            if (IsConstantIn(variable) && !Nodes.Any(SaysMoreThanAValue))
                return Integer.Zero;
            if (beingDifferentiated is not null)
                return WhereItDoesNotJump(InnerDifferentiate(variable), variable);
            beingDifferentiated = this;
            // Kept, as a condition being written for another expression takes derivatives of its own.
            var outside = aConditionIsWritten;
            aConditionIsWritten = false;
            Entity derivative;
            bool conditioned;
            try
            {
                derivative = WhereItDoesNotJump(InnerDifferentiate(variable), variable);
            }
            finally
            {
                beingDifferentiated = null;
                conditioned = aConditionIsWritten;
                aConditionIsWritten = outside;
            }
            return conditioned ? WhereAFactorIsZero(derivative, variable) : derivative;
        }

        /// <summary>Set where the derivative being taken has a condition of <see cref="WhereItDoesNotJump(Entity, Variable)"/> in it.</summary>
        [System.ThreadStatic] private static bool aConditionIsWritten;

        /// <summary>
        /// <paramref name="derivative"/>, of this expression, with its value named where a polynomial factor of a
        /// function with a branch cut is 0 and the conditions of <see cref="WhereItDoesNotJump(Entity, Variable)"/> leave
        /// it none, though it has one.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The conditions say where the derivative the rules write holds. Where the argument touches its cut from the
        /// side the function does not take its value from, the function takes its other branch on both sides, and the
        /// expression is continuous there only where the two branches agree, as they do where the function is
        /// multiplied by 0: <c>x sqrt(-i x sin(x) - 2)</c> at 0 is 0, and its derivative is <c>-sqrt(2) i</c>, that of
        /// <c>-x sqrt(-i x sin(x) - 2)</c>. What holds there is another expression, for the whole and not for the function,
        /// so it is written as a case at the point. The zeros of the factors are the points where that can be
        /// asked in general, and <see cref="AtAPointOfACut"/> decides each, exactly.
        /// </para>
        /// <para>
        /// The case is the derivative as a function, not its value, for the reason
        /// <see cref="SineOverItsArgument"/> gives, and as there the integrator and a reader beside the point get the
        /// derivative without it.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </para>
        /// </remarks>
        private Entity WhereAFactorIsZero(Entity derivative, Variable variable)
        {
            if (Functions.Algebra.Integration.IsIntegrating || readingBesideThePoint > 0)
                return derivative;
            List<(Entity Argument, bool AlongTheReals)>? cuts = null;
            var known = casesWritten ??= new();
            if (!known.TryGetValue((this, variable), out var cases))
            {
                cases = new List<Providedf>();
                foreach (var zero in ZerosOfFactors(variable))
                    if (MayBeOnACut(zero) && derivative.Substitute(variable, zero).Evaled.IsNaN)
                    {
                        var holds = this;
                        if (AtAPointOfACut(this, variable, 1, zero, static () => MathS.NaN, new Derivativef(this, variable, 1), branch => holds = branch) is Complex { IsNaN: false })
                            cases.Add(new Providedf(WithTheRulesOnly(() => holds.DerivativeOver(variable)), ((Entity)variable).EqualTo(zero)));
                    }
                if (known.Count >= 256)
                    known.Clear();
                known[(this, variable)] = cases;
            }
            return cases.Count is 0 ? derivative : MathS.Piecewise(cases.Append(new Providedf(derivative, Boolean.True)));

            // Whether double intervals leave an argument on the line of its cut at the point: where they show each off
            // it, the conditions hold there, and the derivative is not evaluated to see it.
            bool MayBeOnACut(Entity point)
            {
                cuts ??= Nodes.Where(node => node.ContainsNode(variable)).Distinct()
                    .SelectMany(node => Functions.TreeAnalyzer.CutsOf(node, variable))
                    .Where(cut => cut.Argument.ContainsNode(variable)).Select(cut => (cut.Argument, cut.AlongTheReals)).ToList();
                return cuts.Any(cut => Numerics.IntervalEvaluation.Of(cut.Argument.Substitute(variable, point)) is not { } at
                    || !((cut.AlongTheReals ? at.Im : at.Re).Mignitude > 0));
            }
        }

        /// <summary>The cases <see cref="WhereAFactorIsZero"/> wrote, by expression and variable.</summary>
        [System.ThreadStatic] private static Dictionary<(Entity Whole, Variable Variable), List<Providedf>>? casesWritten;

        /// <summary>
        /// The real zeros, where they are written exactly, of the polynomials in <paramref name="variable"/> that
        /// multiply a function with a branch cut in this expression.
        /// </summary>
        private List<Entity> ZerosOfFactors(Variable variable)
        {
            var zeros = new List<Entity>();
            foreach (var node in Nodes)
                if (node is Mulf(var left, var right))
                {
                    if (HasACutInIt(right)) Gather(left);
                    if (HasACutInIt(left)) Gather(right);
                }
                else if (node is Divf(var dividend, var divisor) && HasACutInIt(divisor))
                    Gather(dividend);
            return zeros.Distinct().ToList();

            bool HasACutInIt(Entity part) => part.Nodes.Any(node => Functions.TreeAnalyzer.HasACut(node, variable));

            void Gather(Entity factor)
            {
                switch (factor)
                {
                    case var _ when !factor.ContainsNode(variable):
                        break;
                    case Variable:
                        zeros.Add(Integer.Zero);
                        break;
                    case Mulf(var left, var right):
                        Gather(left);
                        Gather(right);
                        break;
                    case Divf(var dividend, _):
                        Gather(dividend);
                        break;
                    case Powf(var @base, Integer { IsPositive: true }):
                        Gather(@base);
                        break;
                    case var _ when IsWrittenAsAPolynomial(factor, variable) && !factor.Vars.Any(name => name != variable)
                            && MathS.SolveEquation(factor, variable) is Set.FiniteSet roots:
                        zeros.AddRange(roots.Where(static root => root.Evaled is Real { IsFinite: true } && root.Complexity < 40));
                        break;
                }
            }
        }

        /// <summary>
        /// The expression whose derivative is being taken, outermost, which a rule asks where
        /// whether the derivative exists is a property of the whole expression and not of its
        /// node: <c>sin(2 arccot(x))</c> is <c>2 x / (1 + x^2)</c>, though arccot jumps at 0. See
        /// <see cref="Arccotanf"/>'s rule.
        /// </summary>
        [System.ThreadStatic] private static Entity? beingDifferentiated;

        /// <summary>
        /// Set while arccot's rule alone is wanted, without the condition it writes where its
        /// argument is 0: in the derivatives that condition compares, which would otherwise ask it
        /// again, and in <see cref="AtAPointOfACut"/>, which reads the cuts at the point itself.
        /// </summary>
        [System.ThreadStatic] private static bool ruleOnly;

        private static T WithTheRulesOnly<T>(System.Func<T> read)
        {
            var saved = ruleOnly;
            ruleOnly = true;
            try
            {
                return read();
            }
            finally
            {
                ruleOnly = saved;
            }
        }

        /// <summary>
        /// <paramref name="rule"/>, the derivative the rules write for this node, a function with a
        /// branch cut, claimed only where the expression being differentiated does not jump or
        /// have a corner as the argument crosses the cut.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The rules write the derivative of the branch the function takes at the point, and where
        /// its argument crosses the cut that is one side's: <c>sqrt(i x - 2)</c> jumps from
        /// <c>-1.4142 i</c> to <c>1.4142 i</c> at 0, and its derivative there was <c>0.3536</c>,
        /// the right side's. <see cref="AtAPointOfACut"/> answers a derivative node put in at a
        /// point; a derivative taken first and the point put in after no longer knows it was one,
        /// so the condition goes on the derivative: for each cut, the argument is off it, or keeps
        /// to the side the function takes its value from -- along it, or touching it from that
        /// side, which the first derivative of the coordinate normal to the cut that is not 0
        /// there, up to the fourth, says by being of even order and of that side's sign -- or the
        /// expression being differentiated, <c>F</c>, agrees in value and in derivative with
        /// <c>G</c>, <c>F</c> with this function on its far side. <c>cos(sqrt(i x - 2))</c> is
        /// <c>G</c> for every <c>x</c> and has no condition; <c>x sqrt(i x - 2)</c> has a corner at
        /// 0, where <c>F</c> and <c>G</c> agree in value only.
        /// </para>
        /// <para>
        /// Read along the real line through the point, as <see cref="AtAPointOfACut"/> reads it.
        /// Not where the argument is real for real <c>x</c>, where it can only move along a cut on
        /// the reals and never meets one on the imaginary axis but arccot's, whose own rule says
        /// where it jumps; and not where the argument has a name besides the variable in it, which
        /// would condition the derivative of nearly every <c>ln(a x + b)</c> on what the name is.
        /// A polynomial argument is read to the fourth derivative, a rational function of real
        /// expressions, polynomials and functions of those to the second, and one nested deeper,
        /// <c>ln(ln(x))</c> in <c>arctan(ln(ln(x)))</c> or <c>e^(i pi sqrt(x))</c> in ln, to the first where it may
        /// be on the cut's line throughout and to the second otherwise,
        /// and where the condition is long (<see cref="NestedConditionSize"/>), cut down to the parts that fit,
        /// down to the argument being off the cut alone. Built of <c>x</c>
        /// and real numbers alone, it is read where it can cross the cut:
        /// <c>ln(x)^2</c> and <c>arctan(ln(x))</c> at -1 can, <c>ln(ln(x))</c> cannot, and nor can <c>x sqrt(x + 1)</c>,
        /// real or imaginary (<see cref="CannotCrossItsCut"/>); and where it is
        /// real on intervals only and arrives at them from off the reals at a point where it has a
        /// value, there only: <c>x^(3/2) - 1</c> arrives at -1 from below at 0, so ln of it jumps there.
        /// A real root of a negative base, Ei, and li on (0, 1) take neither side's value, and a
        /// logarithm to a base that varies has two cuts: there the argument has to stay off the
        /// cut or move along it.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </para>
        /// </remarks>
        private Entity WhereItDoesNotJump(Entity rule, Variable variable)
        {
            if (ruleOnly || writingACondition || rule.IsNaN || this is not (Logf or Powf or Eif or Cif or Chif or Arcsinf or Arccosf
                    or Arcsecantf or Arccosecantf or Arctanf or Arccotanf or Lif or LambertWf))
                return rule;
            // Each cut is in an argument, a direct child, and one real for real x only moves along a cut.
            var children = DirectChildren;
            var anyComplex = false;
            for (var i = 0; i < children.Count && !anyComplex; i++)
                anyComplex = children[i].ContainsNode(variable) && !Functions.TreeAnalyzer.IsRealValued(children[i], variable);
            if (!anyComplex)
                return rule;
            // Simplify asks for the derivative of one node of one expression many times over.
            var key = (this, beingDifferentiated is { } outer && outer.ContainsNode(this) ? outer : this, variable, WantedOnAnOpenSet);
            var known = conditionsWritten ??= new();
            if (!known.TryGetValue(key, out var where))
            {
                writingACondition = true;
                try
                {
                    where = WhereItDoesNotJump(variable);
                    // A derivative the rules leave unevaluated, abs's of a complex argument, would be
                    // differentiated again each time the condition is simplified, and write it again.
                    if (where != Boolean.True && where.Nodes.Any(static node => node is Derivativef))
                        where = Boolean.True;
                }
                finally
                {
                    writingACondition = false;
                }
                if (known.Count >= 256)
                    known.Clear();
                known[key] = where;
            }
            if (where == Boolean.True)
                return rule;
            aConditionIsWritten = true;
            return rule.Provided(where);
        }

        /// <summary>
        /// Set while a condition is written: a derivative asked inside it, by a <see cref="Derivativef"/> it
        /// simplifies, is the rules' alone, rather than one that writes its own condition and asks again.
        /// </summary>
        [System.ThreadStatic] private static bool writingACondition;

        /// <summary>The conditions <see cref="WhereItDoesNotJump(Entity, Variable)"/> wrote, by node, expression and variable.</summary>
        [System.ThreadStatic] private static Dictionary<(Entity Node, Entity Whole, Variable Variable, bool OnAnOpenSet), Entity>? conditionsWritten;

        /// <summary>
        /// Whether the derivative is taken to be compared with an integrand, or for a limit, which reads it beside the point:
        /// there it is wanted on an open set, and a condition for a point of it is only carried along. With one on
        /// <c>arcsin(x)^pi</c>, <c>limit(ln(arcsin(x)^pi) / ln(x), x, 0)</c> took 51 s, and without 0.6 s.
        /// </summary>
        private static bool WantedOnAnOpenSet => Functions.Algebra.Integration.IsIntegrating || readingBesideThePoint > 0 || limitsBeingTaken > 0;

        /// <summary>The condition of <see cref="WhereItDoesNotJump(Entity, Variable)"/>: true where there is none.</summary>
        private Entity WhereItDoesNotJump(Variable variable)
        {
            Entity where = Boolean.True;
            var index = -1;
            foreach (var (argument, onTheCut, alongTheReals, fromAbove, fromBelow) in Functions.TreeAnalyzer.CutsOf(this, variable).ToList())
            {
                index++;
                if (!argument.ContainsNode(variable) || argument.Vars.Any(name => name != variable)
                    || Functions.TreeAnalyzer.IsRealValued(argument, variable))
                    continue;
                // One of x and real numbers leaves the reals through a root or a logarithm of a negative number. Where
                // it does so only on intervals, it meets a cut off their ends only along it, and at an end only where
                // the end is a point it arrives at from off the reals, the 0 of a root's base: there alone a condition
                // is written. Otherwise it is read as any other, but not where only roots take it off the reals and
                // the derivative is wanted on an open set: that made the integrator's check of sqrt(a x^13) / sqrt(1 + x^5)'s
                // hold for x >= 0 alone.
                if (!HasANumberOffTheRealLine(argument))
                {
                    List<Entity>? arrivals = alongTheReals && this is not Arccotanf ? new() : null;
                    var kind = arrivals is null ? LeavesTheReals.Unknown : HowItLeavesTheReals(argument, variable, arrivals);
                    if (this is not Arccotanf && MeetsItsCutOnlyWhereItHolds(index, argument, variable, alongTheReals, kind))
                        continue;
                    if (arrivals is not null && (kind & Arrives) == Arrives)
                    {
                        var (r, m) = (new Ref(argument), new Imf(argument));
                        var holds = Or(FromItsSide(kind, fromAbove, fromBelow, r, m), NowhereItArrives(arrivals, variable));
                        if (holds != Boolean.True)
                            holds = Or(holds, Heals(index, variable, argument, alongTheReals, null, false));
                        if (holds != Boolean.True)
                            where = And(where, Or(!onTheCut(r, m), holds));
                        continue;
                    }
                    if (!argument.Nodes.Any(static node => node is Logf)
                        && (WantedOnAnOpenSet || CannotCrossItsCut(argument, variable, alongTheReals)))
                        continue;
                }
                // Imaginary for every real x, i x sin(x) meets the reals at 0 alone, which is on no cut on them a
                // function has a value at.
                if (alongTheReals && Functions.TreeAnalyzer.WhereImaginary(argument, variable) == Boolean.True)
                    continue;
                var polynomial = IsWrittenAsAPolynomial(argument, variable);
                var nested = !polynomial && !IsRationalInSimpleParts(argument, variable);
                // A nested argument is read to the first derivative where it may be on the line throughout, which that
                // one says, and to the second, whose sign says from which side it touches the cut, where it is not.
                var orders = polynomial ? 4 : nested && OnItsLineAtThePoints(argument, alongTheReals, variable) ? 1 : 2;
                Entity? crossing = null;
                if (polynomial && NeverMeetsItsCut(argument, alongTheReals, onTheCut, variable, out crossing))
                    continue;
                var (re, im) = (new Ref(argument), new Imf(argument));
                // arccot takes the value from the left on (0, i) and from the right on [0, -i), so
                // an argument moving along the imaginary axis changes side at 0: arccot(i x).
                var flat = this is Arccotanf
                    ? Or(!im.EqualTo(Integer.Zero), KeepsToItsSide(argument, true, static (_, _) => Boolean.False, static (_, _) => Boolean.True, variable, Boolean.True, orders))
                    : Boolean.True;
                var keeps = KeepsToItsSide(argument, alongTheReals, fromAbove, fromBelow, variable, flat, orders);
                // Along the cut's line on an open set of the real line, where the shapes say so:
                // that reads by x alone, where the parts' derivatives are compared exactly, and a
                // part that is 0 but not written so would not be read as 0. arccot changes side along the
                // imaginary axis at 0 alone.
                Entity alongIt = Boolean.False;
                if ((alongTheReals ? Functions.TreeAnalyzer.WhereReal(argument, variable)
                        : Functions.TreeAnalyzer.WhereImaginary(argument, variable)) is var along && along != Boolean.False)
                    keeps = Or(keeps, alongIt = And(And(variable.In(Core.Domain.Real), along),
                        this is Arccotanf ? !im.EqualTo(Integer.Zero) : Boolean.True));
                if (keeps == Boolean.True)
                    continue;
                var heals = Heals(index, variable, argument, alongTheReals, crossing, polynomial);
                if (heals == Boolean.True)
                    continue;
                var off = !onTheCut(re, im);
                var condition = Or(off, Or(keeps, heals));
                // For a nested argument the condition is cut down to what fits, rather than left out: each
                // shorter one claims the rule on less, and the shortest, off the cut, still claims it only
                // where the function has a derivative.
                if (nested && condition.Complexity > NestedConditionSize)
                    condition = CutDown(new[] { Or(off, orders == 1 ? keeps : alongIt), Or(off, alongIt) }
                        .FirstOrDefault(static shorter => shorter.Complexity <= NestedConditionSize) ?? off, condition);
                where = And(where, condition);
            }
            return where;
        }

        /// <summary>
        /// <paramref name="condition"/>, or of any others, cut down to <see cref="NestedConditionSize"/>: the part
        /// <paramref name="chosen"/> first, and then each of the rest, the shortest first, that still fits. Each
        /// alone is enough for the derivative, so any of them claims it only where the whole does.
        /// </summary>
        private static Entity CutDown(Entity chosen, Entity condition)
        {
            foreach (var part in Alternatives(condition).Except(Alternatives(chosen)).OrderBy(static part => part.Complexity))
                if (chosen.Complexity + part.Complexity < NestedConditionSize)
                    chosen = Or(chosen, part);
            return chosen;

            // `z and (p or q)`, touching the cut from above on one part of it and from below on the other, is two.
            static IEnumerable<Entity> Alternatives(Entity either) => either switch
            {
                Orf(var left, var right) => Alternatives(left).Concat(Alternatives(right)),
                Andf(var both, Orf(var left, var right)) => new[] { both & left, both & right },
                _ => new[] { either }
            };
        }

        /// <summary>
        /// The most nodes a condition is written in for an argument nested deeper than <see cref="IsRationalInSimpleParts"/>
        /// reads. Without one, <c>arsinh(sinh(sqrt(i x sin(x))))</c>'s derivative goes from 466 characters to 3140, and
        /// <c>Simplify</c> of the derivative of <c>((x^2)^6)^(1/3)</c> minus it from 0.14 s to 1.6 s. Of 291 derivatives on a
        /// cut, 248 are kept at 384 nodes and 249 at 512, and no more at 768, where they are a tenth
        /// longer.
        /// </summary>
        /// <remarks>
        /// A longer condition is cut down rather than left out, which left the derivative one side's where the
        /// function jumps: <c>arcosh(2 e^(i pi x))^2</c> at 1 was <c>-22.7929 + 9.5548 i</c>. It keeps the argument
        /// off the cut, and moving along it where that fits, and then the shortest first what else fits: see
        /// <see cref="CutDown"/>. Each holds only where the whole condition does, so where the argument
        /// is on the cut the derivative is declined where the part left out would have kept it.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </remarks>
        private const int NestedConditionSize = 512;

        // Walks the cached children rather than Nodes, whose iterator allocates on every
        // derivative of an ordinary real function.
        private static bool HasANumberOffTheRealLine(Entity argument)
        {
            if (argument is Complex number)
                return number is not Real;
            var children = argument.DirectChildren;
            for (var i = 0; i < children.Count; i++)
                if (HasANumberOffTheRealLine(children[i]))
                    return true;
            return false;
        }

        /// <summary>
        /// Whether <paramref name="argument"/> is a rational function of parts each real, a polynomial, or a function of
        /// one of those: <c>ln(x)^2</c>, <c>x e^(i pi x)</c>, <c>u + sqrt(u + 1) sqrt(u - 1)</c> for a polynomial
        /// <c>u</c>. One nested deeper, as arsinh's of <c>sinh(sqrt(i x sin(x)))</c>, is read in fewer derivatives,
        /// and its condition cut down where it is long: read as these are, it wrote a condition many times the
        /// derivative's size, which <c>Simplify</c> took seconds over, on derivatives that were right.
        /// </summary>
        private static bool IsRationalInSimpleParts(Entity argument, Variable variable)
        {
            bool Simple(Entity e) => !e.ContainsNode(variable) || Functions.TreeAnalyzer.IsRealValued(e, variable) || IsWrittenAsAPolynomial(e, variable);
            switch (argument)
            {
                case var _ when Simple(argument):
                    return true;
                case Sumf(var a, var b):
                    return IsRationalInSimpleParts(a, variable) && IsRationalInSimpleParts(b, variable);
                case Minusf(var a, var b):
                    return IsRationalInSimpleParts(a, variable) && IsRationalInSimpleParts(b, variable);
                case Mulf(var a, var b):
                    return IsRationalInSimpleParts(a, variable) && IsRationalInSimpleParts(b, variable);
                case Divf(var a, var b):
                    return IsRationalInSimpleParts(a, variable) && IsRationalInSimpleParts(b, variable);
                case Powf(var @base, Integer):
                    return IsRationalInSimpleParts(@base, variable);
                default:
                    var children = argument.DirectChildren;
                    for (var i = 0; i < children.Count; i++)
                        if (!Simple(children[i]))
                            return false;
                    return true;
            }
        }

        /// <summary>
        /// Whether <paramref name="argument"/>, built of <paramref name="variable"/> and real numbers, meets this
        /// function's cut number <paramref name="cut"/> only where it moves along it, or from the side the function
        /// takes its value from, as <see cref="HowItLeavesTheReals"/> reads it. <c>ln(x)^2</c>, real at <c>x = -1</c>
        /// alone, crosses the negative reals there, and <c>ln(x)</c> crosses the imaginary axis there, where
        /// <c>arctan(ln(x))</c> jumps; <c>ln(x + sqrt(x^2 + 1))</c>, arsinh, never leaves the closed upper half-plane.
        /// </summary>
        private bool MeetsItsCutOnlyWhereItHolds(int cut, Entity argument, Variable variable, bool alongTheReals, LeavesTheReals kind)
        {
            if (!alongTheReals)
                return OnTheImaginaryAxisOnlyOnAnOpenSet(argument, variable);
            if ((kind & LeavesTheReals.OnlyAlongAnInterval) != 0 && (kind & LeavesTheReals.ArrivesWhereFinite) == 0)
                return true;
            // Above the cut, where ln, a root, Ci, Chi, li and LambertW take their value from.
            return (kind & LeavesTheReals.Upwards) != 0 && (this is Logf or Cif or Chif or LambertWf || this is Lif && cut == 0
                || this is Powf(_, var exponent) && (exponent.ContainsNode(variable) || Numerics.IntervalEvaluation.TheRealRootIsTaken(exponent.Evaled) is null));
        }

        /// <summary>
        /// Whether <paramref name="argument"/>, built of <paramref name="variable"/>, real numbers and roots, meets this
        /// function's cut only along it, by its shape: a product of powers of real expressions has one phase between the
        /// zeros of those, and is 0 at them, on no cut but arccot's; and <c>v + sqrt(v^2 + 1)</c>, arsinh's, is a negative
        /// real for no <c>v</c>.
        /// </summary>
        private bool CannotCrossItsCut(Entity argument, Variable variable, bool alongTheReals)
            // A root is 0 with no derivative: arccot(sqrt(x)).
            => (this is not Arccotanf || argument is Powf(_, var power) && power.Evaled is Real below && below < Integer.One)
                    && PhaseOf(argument, variable) is not PhaseKind.Unknown
                || alongTheReals && this is Logf or Powf && argument is Sumf(var left, var right)
                    && (IsTheRootOfOnePlusTheSquare(right, left) || IsTheRootOfOnePlusTheSquare(left, right));

        // sqrt(v^2 + 1).
        private static bool IsTheRootOfOnePlusTheSquare(Entity root, Entity v)
            => root is Powf(Sumf(var a, var b), Rational half) && half == Rational.Create(1, 2)
                && (b == Integer.One && a is Powf(var u, Integer(2)) && u == v || a == Integer.One && b is Powf(var w, Integer(2)) && w == v);

        /// <summary>What an expression of <c>x</c> and real numbers is a real number times, on each interval between its zeros.</summary>
        private enum PhaseKind
        {
            Unknown = 0,
            /// <summary>A number of modulus 1.</summary>
            Fixed,
            /// <summary>1 or i.</summary>
            RealOrImaginary,
            /// <summary>1.</summary>
            Real,
        }

        /// <summary>
        /// The phase of a product of powers of real expressions: <c>t^p</c> is <c>|t|^p e^(i pi p)</c> where <c>t</c> is
        /// negative, so <c>x sqrt(x + 1)</c> is real or imaginary, and <c>(x sqrt(x + 1))^2</c> real.
        /// </summary>
        private static PhaseKind PhaseOf(Entity product, Variable variable)
        {
            if (product is not (Mulf or Divf or Powf))
                return Functions.TreeAnalyzer.IsRealValued(product, variable) ? PhaseKind.Real : PhaseKind.Unknown;
            return PowersOf(product, variable, out _) is not { } powers ? PhaseKind.Unknown
                : powers.Keys.Any(@base => !IsRealOrARealRoot(@base, variable)) ? PhaseKind.Fixed
                : powers.Values.All(static power => power is Integer) ? PhaseKind.Real
                : powers.Values.All(static power => (2 * power) is Integer) ? PhaseKind.RealOrImaginary : PhaseKind.Fixed;
        }

        // A real root of a real expression is real too: (-8)^(1/3) is -2.
        private static bool IsRealOrARealRoot(Entity e, Variable variable)
            => Functions.TreeAnalyzer.IsRealValued(e, variable)
                || e is Powf(var @base, var exponent) && !exponent.ContainsNode(variable)
                    && Numerics.IntervalEvaluation.TheRealRootIsTaken(exponent.Evaled) is not null && Functions.TreeAnalyzer.IsRealValued(@base, variable);

        /// <summary>
        /// The real powers <paramref name="product"/> is a product of, each base real, a number or itself of one phase, and whether
        /// the number they are multiplied by is <paramref name="negative"/>; <see langword="null"/> where it is not one.
        /// </summary>
        private static Dictionary<Entity, Real>? PowersOf(Entity product, Variable variable, out bool negative)
        {
            var powers = new Dictionary<Entity, Real>();
            var isNegative = false;
            var read = Gather(product, Integer.One);
            negative = isNegative;
            return read ? powers : null;

            bool Add(Entity @base, Real power)
            {
                powers[@base] = powers.TryGetValue(@base, out var already) ? already + power : power;
                return true;
            }

            // The factors of part to a whole power.
            bool Gather(Entity part, Integer power)
            {
                if (!part.ContainsNode(variable))
                {
                    // sqrt(-2) turns the product, by as much for every x.
                    if (part.Evaled is not Real number)
                        return part.Evaled is Complex { IsNaN: false, IsZero: false } && Add(part, power);
                    if (number.IsZero || number.IsNaN)
                        return false;
                    isNegative ^= number.IsNegative && !power.EInteger.IsEven;
                    return true;
                }
                switch (part)
                {
                    case Variable:
                        return Add(part, power);
                    case Mulf(var a, var b):
                        return Gather(a, power) && Gather(b, power);
                    case Divf(var a, var b):
                        return Gather(a, power) && (-power).Evaled is Integer inverse && Gather(b, inverse);
                    case Powf(var @base, Integer whole):
                        return (power * whole).Evaled is Integer times && Gather(@base, times);
                    case Powf(var @base, var exponent) when !exponent.ContainsNode(variable) && exponent.Evaled is Real { IsNaN: false } root:
                        if (!Functions.TreeAnalyzer.IsRealValued(@base, variable) && PhaseOf(@base, variable) is PhaseKind.Unknown)
                            return false;
                        return Numerics.IntervalEvaluation.TheRealRootIsTaken(root) is null ? Add(@base, root * power) : Add(part, power);
                    default:
                        return Functions.TreeAnalyzer.IsRealValued(part, variable) && Add(part, power);
                }
            }
        }

        private const LeavesTheReals Arrives = LeavesTheReals.OnlyAlongAnInterval | LeavesTheReals.ArrivesWhereFinite;

        /// <summary>
        /// Where an argument real only on intervals, which arrives at the reals from off them where one of
        /// <paramref name="arrivals"/> is 0, does not: each is not 0 there, or is 0 without crossing 0, its
        /// derivative 0 too. <c>x^(3/2) - 1</c> arrives at the negative reals at 0 from below, where ln takes
        /// its value from above.
        /// </summary>
        private static Entity NowhereItArrives(List<Entity> arrivals, Variable variable)
        {
            Entity where = Boolean.True;
            foreach (var at in arrivals.Distinct())
                where = And(where, Or(!at.EqualTo(Integer.Zero),
                    Neat(WithTheRulesOnly(() => at.DerivativeOver(variable))).EqualTo(Integer.Zero)));
            return where;
        }

        /// <summary>
        /// Where an argument that leaves the reals on one side only, as <paramref name="kind"/> says, is on
        /// the side the function takes its value from there.
        /// </summary>
        private static Entity FromItsSide(LeavesTheReals kind, System.Func<Entity, Entity, Entity>? fromAbove,
            System.Func<Entity, Entity, Entity>? fromBelow, Entity re, Entity im)
            => (kind & LeavesTheReals.Upwards) != 0 && fromAbove is not null ? fromAbove(re, im)
            : (kind & LeavesTheReals.Downwards) != 0 && fromBelow is not null ? fromBelow(re, im)
            : Boolean.False;

        /// <summary>How an expression of <c>x</c> and real numbers is off the reals, for real <c>x</c>.</summary>
        [System.Flags]
        private enum LeavesTheReals
        {
            Unknown = 0,
            /// <summary>Its imaginary part is never negative.</summary>
            Upwards = 1,
            /// <summary>Its imaginary part is never positive.</summary>
            Downwards = 2,
            /// <summary>It is real only on intervals, and on no point where it crosses the reals.</summary>
            OnlyAlongAnInterval = 4,
            /// <summary>
            /// It may arrive at the reals from off them where it has a value: <c>x^(3/2) - 1</c> at 0, from below. Where
            /// this is not said, it is real only on intervals whose ends are where it has none, as <c>ln(x)</c>'s 0.
            /// </summary>
            ArrivesWhereFinite = 8,
            Never = Upwards | Downwards | OnlyAlongAnInterval,
        }

        /// <summary>
        /// How <paramref name="argument"/>, built of <paramref name="variable"/> and real numbers, leaves the reals:
        /// <c>ln(t)</c> of a real <c>t</c> is <c>ln|t| + i pi</c> below 0, above the reals; <c>t^p</c> is
        /// <c>|t|^p e^(i pi p)</c>; a logarithm and a power to at most 1 of one never real but on intervals is one too,
        /// <c>arcsin</c>, <c>arccos</c> and <c>arctan</c> are real only where their argument is, and a sum with a real
        /// expression or a multiple keeps the side. <c>sqrt(t + 1) sqrt(t - 1)</c>, in arcosh, is a product of two in
        /// the first quadrant, so above the reals. Where it arrives at the reals from off them at a point where it has a
        /// value and a derivative, the expressions 0 there are added to <paramref name="arrivals"/>: the real base of a
        /// power past 1.
        /// </summary>
        private static LeavesTheReals HowItLeavesTheReals(Entity argument, Variable variable, List<Entity> arrivals)
        {
            if (Functions.TreeAnalyzer.IsRealValued(argument, variable))
                return LeavesTheReals.Never;
            const LeavesTheReals none = LeavesTheReals.Unknown;
            if (argument is Mulf or Divf or Powf(_, Integer) && PowersOf(argument, variable, out var negative) is { } powers
                && powers.Keys.All(@base => IsRealOrARealRoot(@base, variable)))
            {
                var roots = powers.Where(static power => power.Value is not Integer).ToList();
                if (roots.Count is 0)
                    return LeavesTheReals.Never;
                if (roots.Count == powers.Count)
                {
                    // x sqrt(x) is x^(3/2).
                    if (roots.Count is 1)
                        return Scaled(negative ? Integer.MinusOne : Integer.One, HowItLeavesTheReals(roots[0].Key.Pow(roots[0].Value), variable, arrivals));
                    // Each turns by pi p at most, so together by no more than pi: sqrt(x) sqrt(x + 1).
                    if (roots.All(static root => root.Value.IsPositive)
                            && roots.Aggregate((Real)Integer.Zero, static (sum, root) => sum + root.Value) <= Integer.One)
                        return negative ? LeavesTheReals.Downwards : LeavesTheReals.Upwards;
                }
            }
            switch (argument)
            {
                case Logf(var @base, var antilogarithm) when !@base.ContainsNode(variable) && @base.Evaled is Real { IsPositive: true } b:
                {
                    var inner = HowItLeavesTheReals(antilogarithm, variable, arrivals);
                    if (b == Integer.One)
                        return none;
                    // ln|t| + i arg t: arg t is in (0, pi] above the reals and pi on the negative reals; a base
                    // below 1 divides by a negative ln b.
                    var up = b > Integer.One ? LeavesTheReals.Upwards : LeavesTheReals.Downwards;
                    return ((inner & LeavesTheReals.Upwards) != 0 ? up : none) | (inner & (LeavesTheReals.OnlyAlongAnInterval | LeavesTheReals.ArrivesWhereFinite));
                }
                // (t^p)^n is t^(p n) for a real t: |t|^(p n) e^(i pi p n) where t is negative.
                case Powf(Powf(var @base, var inner), Integer whole) when !inner.ContainsNode(variable) && inner.Evaled is Real { IsNaN: false } p
                        && Functions.TreeAnalyzer.IsRealValued(@base, variable):
                    return (p * whole).Evaled is Integer ? LeavesTheReals.Never : HowItLeavesTheReals(@base.Pow((p * whole).Evaled), variable, arrivals);
                case Powf(var @base, var exponent) when !exponent.ContainsNode(variable) && exponent.Evaled is Real { IsNaN: false } power:
                {
                    if (power is Integer { EInteger: var whole })
                        return whole.Equals(EInteger.FromInt32(-1)) ? Flipped(HowItLeavesTheReals(@base, variable, arrivals)) : none;
                    var inner = HowItLeavesTheReals(@base, variable, arrivals);
                    if (inner == LeavesTheReals.Never)
                    {
                        if (Numerics.IntervalEvaluation.TheRealRootIsTaken(power) is not null)
                            return LeavesTheReals.Never;
                        // e^(i pi p) is above the reals for p in (0, 1) mod 2.
                        var turn = power.EDecimal.Remainder(EDecimal.FromInt32(2), EContext.Unlimited);
                        if (turn.IsNegative) turn = turn.Add(EDecimal.FromInt32(2));
                        // A power past 1 is 0 where the base is, and arrives there from its side with a derivative, 0,
                        // where the base crosses 0. One below 1 arrives there with none, where the derivative is not
                        // claimed, or where the base only touches 0, which is not read: sqrt(x^3) - 2.
                        var arrives = power.EDecimal.CompareTo(EDecimal.One) > 0;
                        if (arrives)
                            arrivals.Add(@base);
                        return LeavesTheReals.OnlyAlongAnInterval | (turn.CompareTo(EDecimal.One) < 0 ? LeavesTheReals.Upwards : LeavesTheReals.Downwards)
                            | (arrives ? LeavesTheReals.ArrivesWhereFinite : none);
                    }
                    // p arg t, for arg t in (-pi, pi], is a multiple of pi only at arg t = 0 where |p| < 1.
                    if (power.EDecimal.Abs().CompareTo(EDecimal.One) >= 0)
                        return none;
                    var kept = inner & (LeavesTheReals.OnlyAlongAnInterval | LeavesTheReals.ArrivesWhereFinite);
                    return power.IsPositive ? kept | (inner & (LeavesTheReals.Upwards | LeavesTheReals.Downwards)) : kept | Flipped(inner & ~LeavesTheReals.OnlyAlongAnInterval);
                }
                // Of a real t, arcsin and arccos arrive at the reals where t passes 1 or -1, with no derivative
                // there unless t touches it, which is not read: arcsin(1 + x^3) at 0.
                case Arcsinf(var t):
                    return HowItLeavesTheReals(t, variable, arrivals) & Arrives;
                case Arccosf(var t):
                    return HowItLeavesTheReals(t, variable, arrivals) & Arrives;
                case Arctanf(var t):
                    return HowItLeavesTheReals(t, variable, arrivals) & Arrives;
                case Mulf(var a, var b) when IsANonZeroConstant(a, variable):
                    return Scaled(a, HowItLeavesTheReals(b, variable, arrivals));
                case Mulf(var a, var b) when IsANonZeroConstant(b, variable):
                    return Scaled(b, HowItLeavesTheReals(a, variable, arrivals));
                case Divf(var a, var b) when IsANonZeroConstant(b, variable):
                    return Scaled(b, HowItLeavesTheReals(a, variable, arrivals));
                // Real on the same intervals, and with no value where the real divisor is 0.
                case Divf(var a, var b) when Functions.TreeAnalyzer.IsRealValued(b, variable):
                    return HowItLeavesTheReals(a, variable, arrivals) & Arrives;
                // (a t + b) / (c t + d) with real numbers is real only where t is: (sqrt(x + 1) - 1) / (sqrt(x + 1) + 1).
                case Divf(var a, var b) when a.Nodes.FirstOrDefault(node => node is Powf(_, not Integer) && node.ContainsNode(variable)) is { } root
                        && IsLinearIn(a, root) && IsLinearIn(b, root):
                    return HowItLeavesTheReals(root, variable, arrivals) & Arrives;
                // The imaginary part of c / t is -c Im(t) / |t|^2.
                case Divf(var a, var b) when IsANonZeroConstant(a, variable):
                    return Flipped(Scaled(a, HowItLeavesTheReals(b, variable, arrivals)));
                case Sumf(var a, var b):
                    return Summed(HowItLeavesTheReals(a, variable, arrivals), HowItLeavesTheReals(b, variable, arrivals));
                case Minusf(var a, var b):
                    return Summed(HowItLeavesTheReals(a, variable, arrivals), Flipped(HowItLeavesTheReals(b, variable, arrivals)));
                default:
                    return none;
            }

            bool IsLinearIn(Entity e, Entity t) => e == t || (e switch
            {
                _ when !e.ContainsNode(variable) => e.Evaled is Real { IsNaN: false },
                Sumf(var a, var b) => IsLinearIn(a, t) && IsLinearIn(b, t),
                Minusf(var a, var b) => IsLinearIn(a, t) && IsLinearIn(b, t),
                Mulf(var a, var b) => (IsANonZeroConstant(a, variable) || IsANonZeroConstant(b, variable)) && IsLinearIn(a, t) && IsLinearIn(b, t),
                Divf(var a, var b) => IsANonZeroConstant(b, variable) && IsLinearIn(a, t),
                _ => false
            });
            static bool IsANonZeroConstant(Entity e, Variable x) => !e.ContainsNode(x) && e.Evaled is Real { IsZero: false, IsNaN: false };
            static LeavesTheReals Scaled(Entity constant, LeavesTheReals kind)
                => constant.Evaled is Real { IsNegative: true } ? Flipped(kind) : kind;
            static LeavesTheReals Flipped(LeavesTheReals kind)
                => (kind & (LeavesTheReals.OnlyAlongAnInterval | LeavesTheReals.ArrivesWhereFinite))
                    | ((kind & LeavesTheReals.Upwards) != 0 ? LeavesTheReals.Downwards : 0)
                    | ((kind & LeavesTheReals.Downwards) != 0 ? LeavesTheReals.Upwards : 0);
            // A real part keeps the other's side; two parts on one side stay on it.
            static LeavesTheReals Summed(LeavesTheReals a, LeavesTheReals b)
                => a == LeavesTheReals.Never ? b : b == LeavesTheReals.Never ? a
                    : a & b & (LeavesTheReals.Upwards | LeavesTheReals.Downwards);
        }

        /// <summary>
        /// Whether <paramref name="argument"/>, built of <paramref name="variable"/> and real numbers, is on the
        /// imaginary axis off 0 only on an open set: a power that is not whole, an inverse sine, cosine, secant or
        /// cosecant of a real expression, each off the axis or along it wherever it is not real, or a multiple or the
        /// reciprocal of one. <c>ln(x)</c> is on it at <c>x = -1</c> alone.
        /// </summary>
        private static bool OnTheImaginaryAxisOnlyOnAnOpenSet(Entity argument, Variable variable)
        {
            static bool Real(Entity e, Variable x) => Functions.TreeAnalyzer.IsRealValued(e, x);
            static bool NonZeroConstant(Entity e, Variable x) => !e.ContainsNode(x) && e.Evaled is Real { IsZero: false, IsNaN: false };
            return argument switch
            {
                _ when Real(argument, variable) => true,
                Powf(var @base, var exponent) => !exponent.ContainsNode(variable) && exponent.Evaled is Real { IsNaN: false } && Real(@base, variable),
                Arcsinf(var t) => Real(t, variable),
                Arccosf(var t) => Real(t, variable),
                Arcsecantf(var t) => Real(t, variable),
                Arccosecantf(var t) => Real(t, variable),
                Mulf(var a, var b) when NonZeroConstant(a, variable) => OnTheImaginaryAxisOnlyOnAnOpenSet(b, variable),
                Mulf(var a, var b) when NonZeroConstant(b, variable) => OnTheImaginaryAxisOnlyOnAnOpenSet(a, variable),
                Divf(var a, var b) when NonZeroConstant(b, variable) => OnTheImaginaryAxisOnlyOnAnOpenSet(a, variable),
                Divf(var a, var b) when NonZeroConstant(a, variable) => OnTheImaginaryAxisOnlyOnAnOpenSet(b, variable),
                // Off the axis wherever it is not real: sqrt(2) sqrt(tan(x)) - 1.
                Sumf(var a, var b) when NonZeroConstant(b, variable) => PhaseOf(a, variable) is PhaseKind.RealOrImaginary,
                Sumf(var a, var b) when NonZeroConstant(a, variable) => PhaseOf(b, variable) is PhaseKind.RealOrImaginary,
                Minusf(var a, var b) when NonZeroConstant(b, variable) => PhaseOf(a, variable) is PhaseKind.RealOrImaginary,
                Minusf(var a, var b) when NonZeroConstant(a, variable) => PhaseOf(b, variable) is PhaseKind.RealOrImaginary,
                _ => false,
            };
        }

        /// <summary>
        /// Whether <paramref name="node"/> is written as a polynomial in <paramref name="variable"/>: sums, products,
        /// quotients by constants and powers to 4 at most of the variable and of constants. Read before anything is
        /// differentiated.
        /// </summary>
        private static bool IsWrittenAsAPolynomial(Entity node, Variable variable) => node switch
        {
            _ when !node.ContainsNode(variable) => true,
            Variable => true,
            Sumf(var left, var right) => IsWrittenAsAPolynomial(left, variable) && IsWrittenAsAPolynomial(right, variable),
            Minusf(var left, var right) => IsWrittenAsAPolynomial(left, variable) && IsWrittenAsAPolynomial(right, variable),
            Mulf(var left, var right) => IsWrittenAsAPolynomial(left, variable) && IsWrittenAsAPolynomial(right, variable),
            Divf(var left, var right) => !right.ContainsNode(variable) && IsWrittenAsAPolynomial(left, variable),
            Powf(var @base, Integer { EInteger: var power }) => power.Sign >= 0 && power.CompareTo(4) <= 0 && IsWrittenAsAPolynomial(@base, variable),
            _ => false,
        };

        /// <summary>
        /// Whether <paramref name="argument"/>, a polynomial in <paramref name="variable"/> of degree at most
        /// four whose part normal to its cut's line has degree 0 or 1, is on that line at no real <c>x</c>, or
        /// at one only, off the cut there: <c>ln(x - 1/2 - sqrt(3)/2 i)</c> from a partial fraction, or
        /// <c>ln(x^2 + i)</c>, never meets the negative reals, and needs no condition. Not read for any other
        /// argument, nor where a coefficient's sign is not settled. Where it is on the line once and on the cut there,
        /// it crosses at that real <paramref name="crossing"/> and nowhere else.
        /// </summary>
        private static bool NeverMeetsItsCut(Entity argument, bool alongTheReals, System.Func<Entity, Entity, Entity> onTheCut, Variable variable,
            out Entity? crossing)
        {
            crossing = null;
            Entity Normal(Entity value) => alongTheReals ? new Imf(value) : new Ref(value);
            Entity Along(Entity value) => alongTheReals ? new Ref(value) : new Imf(value);
            int? SignOf(Entity value) => Functions.Algebra.AnalyticalSolving.StatementSolver.SignAsTheDigitsRise(value);
            // The coefficients from the derivatives at 0, the k-th divided by k!, until one is constant.
            var coefficients = new List<Entity> { argument.Substitute(variable, Integer.Zero).InnerSimplified };
            var derivative = argument;
            Entity factorial = Integer.One;
            for (var order = 1; ; order++)
            {
                if (order > 4)
                    return false;
                var previous = derivative;
                derivative = WithTheRulesOnly(() => previous.DerivativeOver(variable)).InnerSimplified;
                factorial *= order;
                coefficients.Add((derivative.Substitute(variable, Integer.Zero) / factorial).InnerSimplified);
                if (!derivative.ContainsNode(variable))
                    break;
            }
            if (coefficients.Any(coefficient => coefficient.ContainsNode(variable)))
                return false;
            for (var power = 2; power < coefficients.Count; power++)
                if (SignOf(Normal(coefficients[power])) is not 0)
                    return false;
            if (SignOf(Normal(coefficients[1])) is not { } moves)
                return false;
            if (moves == 0)
                return SignOf(Normal(coefficients[0])) is { } off && off != 0;
            // On the line once, where the normal part a x + b is 0, at x = -b / a.
            var point = (-Normal(coefficients[0]) / Normal(coefficients[1])).InnerSimplified;
            if (Along(argument.Substitute(variable, point)).InnerSimplified is not Real at)
                return false;
            var on = (alongTheReals ? onTheCut(at, Integer.Zero) : onTheCut(Integer.Zero, at)).Evaled;
            if (on == Boolean.True)
                crossing = point;
            return on == Boolean.False;

        }

        /// <summary>
        /// Where <paramref name="argument"/>, on a cut, keeps to the side the function takes its
        /// value from: the first derivative of the coordinate normal to the cut, its imaginary part
        /// where <paramref name="imaginary"/> and its real part otherwise, that is not 0, up to the
        /// <paramref name="orders"/>-th, is of even order and positive where <paramref name="above"/> holds or negative
        /// where <paramref name="below"/> does. Where every derivative is 0 up to one that is 0
        /// identically, the argument moves along the cut, and <paramref name="flat"/> says whether
        /// that keeps it on its side. Where all of those are 0 and the last still varies, it is
        /// claimed only where the argument may be on the cut's line for every real <c>x</c>, which
        /// double intervals at a few points do not rule out: <c>e^(i x) + e^(-i x)</c> moves along
        /// the reals, though its imaginary part is not written as 0, while <c>ln(1 + i x)^2</c>, whose
        /// imaginary part is <c>x^3</c> to the third order at 0, and its first two derivatives there 0, crosses
        /// them there. Where it is on the line on an open set only, the caller says so:
        /// <c>ln(u + sqrt(u + 1) sqrt(u - 1))</c> with <c>u = x^2 - 4</c> moves along the negative
        /// reals for <c>x^2 &lt; 3</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </summary>
        private static Entity KeepsToItsSide(Entity argument, bool imaginary, System.Func<Entity, Entity, Entity>? above,
            System.Func<Entity, Entity, Entity>? below, Variable variable, Entity flat, int orders)
        {
            var (re, im) = (new Ref(argument), new Imf(argument));
            Entity answer = Boolean.False, zeroSoFar = Boolean.True;
            var derivative = argument;
            for (var order = 1; order <= orders; order++)
            {
                var previous = derivative;
                derivative = Neat(WithTheRulesOnly(() => previous.DerivativeOver(variable)));
                Entity normal = imaginary ? new Imf(derivative) : new Ref(derivative);
                var sign = normal.ContainsNode(variable) ? null : Functions.Algebra.AnalyticalSolving.StatementSolver.SignAsTheDigitsRise(normal);
                if (order % 2 == 0 && above is not null && below is not null)
                    answer = Or(answer, And(zeroSoFar, Or(
                        And(Compared(normal, sign, 1), above(re, im)), And(Compared(normal, sign, -1), below(re, im)))));
                zeroSoFar = And(zeroSoFar, Compared(normal, sign, 0));
                if (zeroSoFar == Boolean.False)
                    return answer;
                if (!derivative.ContainsNode(variable))
                    return Or(answer, And(zeroSoFar, flat));
            }
            return OnItsLineAtThePoints(argument, imaginary, variable) ? Or(answer, And(zeroSoFar, flat)) : answer;

            // A part with no x in it is decided where its sign is settled exactly or by an enclosure,
            // and otherwise, as one with x in it, compared exactly: a bound on what evaluation leaves
            // of a 0 would make the derivative depend on the precision.
            static Entity Compared(Entity normal, int? known, int wanted)
                => known is { } settled ? (settled == wanted ? Boolean.True : Boolean.False)
                : wanted == 0 ? normal.EqualTo(Integer.Zero)
                : wanted > 0 ? new Greaterf(normal, Integer.Zero) : new Lessf(normal, Integer.Zero);
        }

        /// <summary>
        /// Whether <paramref name="argument"/> may be on its cut's line, the reals where
        /// <paramref name="imaginary"/> and the imaginary axis otherwise, at every real
        /// <paramref name="variable"/>: double intervals at none of a few points show it off the line.
        /// </summary>
        /// <remarks>
        /// The points can all be on one side of a corner. <c>-2 e^(i (abs(x + 2) - x - 2) (x + 3)^2)</c> is -2 at each of
        /// them, and touches the reals from below at -3, where ln of it is apart from both its sides. So a real part with a
        /// branch or a corner is given a real value of its own at each point, unrelated to the others', and what a logarithm
        /// or a root is taken of, where real, a positive one and a negative one in turn. Those a number apart go together,
        /// as in <c>ln(x + 2) - ln(-x - 2)</c>, which is <c>i pi</c> or <c>-i pi</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/3100">#3100</a>
        /// </remarks>
        private static bool OnItsLineAtThePoints(Entity argument, bool imaginary, Variable variable)
        {
            if (!OnTheLine(argument))
                return false;
            var parts = new List<Entity>();
            var turning = new List<(Entity Part, Entity Of, int Representative, Entity Ratio)>();
            var representatives = new List<Entity>();
            Gather(argument);
            if (parts.Count + turning.Count is 0)
                return true;
            // Past a few the signs are too many to read, and it is not claimed.
            if (representatives.Count > 4)
                return false;
            for (var signs = 0; signs < 1 << representatives.Count; signs++)
            {
                var written = argument;
                foreach (var (part, of, representative, ratio) in turning)
                {
                    var size = MathS.Sqr(Unrelated(representative)) + 1;
                    written = written.Substitute(part, part.Substitute(of, ratio * ((signs >> representative & 1) == 0 ? size : -size)));
                }
                for (var i = 0; i < parts.Count; i++)
                    written = written.Substitute(parts[i], Unrelated(representatives.Count + i));
                if (!OnTheLine(written))
                    return false;
            }
            return true;

            Entity Unrelated(int index)
                => variable * Rational.Create(2 * index + 3, 7) + Rational.Create((index + 1) * (index + 1) + 3, 11);

            bool OnTheLine(Entity e)
            {
                foreach (var point in linePoints)
                    if (Numerics.IntervalEvaluation.Over(e, variable, Numerics.Interval.Exactly(point)) is { } value
                        && (imaginary ? value.Im : value.Re).Mignitude > 0)
                        return false;
                return true;
            }

            void Gather(Entity e)
            {
                if (!e.ContainsNode(variable) || parts.Contains(e) || turning.Any(turn => turn.Part == e))
                    return;
                if (!HasNoBranchOfItsOwn(e, variable))
                {
                    if (Functions.TreeAnalyzer.IsRealValued(e, variable))
                    {
                        parts.Add(e);
                        return;
                    }
                    if ((e is Logf { Base: var @base, Antilogarithm: var antilogarithm } && !@base.ContainsNode(variable) ? antilogarithm
                            : e is Powf { Base: var root, Exponent: var exponent } && !exponent.ContainsNode(variable) ? root : null) is { } of
                        && Functions.TreeAnalyzer.IsRealValued(of, variable))
                    {
                        for (var i = 0; i < representatives.Count; i++)
                            if (RatioTo(representatives[i], of) is { } ratio)
                            {
                                turning.Add((e, of, i, ratio));
                                return;
                            }
                        turning.Add((e, of, representatives.Count, Integer.One));
                        representatives.Add(of);
                        return;
                    }
                }
                foreach (var child in e.DirectChildren)
                    Gather(child);
            }

            // The number the one is the other times, where it is one: read at a point, and then of the two as polynomials.
            Entity? RatioTo(Entity representative, Entity of)
            {
                if (representative == of)
                    return Integer.One;
                if (!IsWrittenAsAPolynomial(representative, variable) || !IsWrittenAsAPolynomial(of, variable))
                    return null;
                var point = Rational.Create(2, 7);
                var ratio = (of.Substitute(variable, point) / representative.Substitute(variable, point)).Evaled;
                return ratio is Real { IsFinite: true, IsZero: false } && (of - ratio * representative).Expand().InnerSimplified == Integer.Zero ? ratio : null;
            }
        }

        [ConstantField] private static readonly double[] linePoints = { 0.6180339887, -1.3247179572, 2.7182818284, -0.4142135623 };

        /// <summary>
        /// Where the expression being differentiated, <c>F</c>, agrees in value and in derivative
        /// with <c>G</c>, <c>F</c> with this function moved across its cut number
        /// <paramref name="cut"/>: true where <c>F</c> is <c>G</c> for every <c>x</c>, read by value
        /// at a few points as for arccot, and false where they differ by a number or the far side is
        /// not written.
        /// </summary>
        /// <remarks>
        /// Functions of one kind whose arguments are apart by a number on the cut's line meet the
        /// cut together where the one whose argument is nearer 0 does, and cross it together:
        /// <c>sqrt(u + 1) sqrt(u - 1)</c>, in arcosh, does not jump where <c>u + 1</c> crosses the
        /// negative reals, though neither root alone heals. So where such partners are on their
        /// cuts too, <c>G</c> is also written with them all moved across.
        /// </remarks>
        private Entity Heals(int cut, Variable variable, Entity argument, bool alongTheReals, Entity? crossing, bool polynomial)
        {
            var whole = beingDifferentiated is { } outer && outer.ContainsNode(this) ? outer : this;
            var saved = (beingDifferentiated, ruleOnly);
            (beingDifferentiated, ruleOnly) = (null, true);
            try
            {
                var alone = Moved(new[] { this });
                if (alone is null || alone == Boolean.True)
                    return alone ?? Boolean.False;
                var partners = whole.Nodes.Where(node => node != this && node.GetType() == GetType() && node.ContainsNode(variable)
                        && Functions.TreeAnalyzer.CutsOf(node, variable).ElementAtOrDefault(cut) is { Argument: { } other } && ApartOnTheLine(other))
                    .Distinct().ToList();
                if (partners.Count is 0 || partners.Count > 3)
                    return alone;
                var together = Moved(partners.Prepend(this).ToArray());
                if (together is null || together == Boolean.False)
                    return alone;
                var partnersOn = partners.Aggregate((Entity)Boolean.True, (on, node) =>
                    And(on, Functions.TreeAnalyzer.CutsOf(node, variable).ElementAt(cut) is var c
                        ? c.OnTheCut(new Ref(c.Argument), new Imf(c.Argument)) : Boolean.False));
                return Or(alone, And(partnersOn, together));
            }
            finally
            {
                (beingDifferentiated, ruleOnly) = saved;
            }

            // The argument of another apart from this one's by a number on the cut's line.
            bool ApartOnTheLine(Entity other)
                => Functions.TreeAnalyzer.MayBeConstant(other - argument)
                    && (other - argument).Simplify() is var simplified
                    && (simplified is Providedf(var unconditional, _) ? unconditional : simplified).Evaled is Complex { IsNaN: false } apart
                    && (alongTheReals ? apart.ImaginaryPart : apart.RealPart).IsZero;

            // Where F agrees with F with these moved across, in value and derivative: true where
            // it is the same for every x, false where it differs by a number or is not written,
            // null where a far side is not written.
            Entity? Moved(Entity[] nodes)
            {
                var (written, across) = (whole, whole);
                var signs = new List<(Variable Stand, Entity Sign)>();
                var moved = new List<(Entity Node, Entity Other)>();
                foreach (var node in nodes)
                {
                    var stand = Variable.CreateUnique(written, "s");
                    if (node.AcrossItsCut(cut, variable, stand, out var sign) is not { } other)
                        return null;
                    sign = sign?.InnerSimplified;
                    // The same for every x, 1 for arccos's of 2 + i sin(x).
                    if (sign is not null && !sign.ContainsNode(variable))
                        (other, sign) = (other.Substitute(stand, sign), null);
                    moved.Add((node, other));
                    written = written.Substitute(node, other);
                    across = across.Substitute(node, sign is null ? other : other.Substitute(stand, sign));
                    if (sign is not null)
                        signs.Add((stand, sign));
                }
                var difference = (across - whole).InnerSimplified;
                // Where the argument crosses at one point only, F heals where it does there, which is
                // decided by its values at the point; F with no value there has no derivative there.
                if (crossing is not null)
                {
                    var gap = IsZeroAt(difference);
                    if (gap is false || whole.Substitute(variable, crossing).Evaled is not Complex { IsFinite: true, IsNaN: false })
                        return Boolean.False;
                    if (gap is true)
                    {
                        var acrossSlope = signs.Aggregate(written.DerivativeOver(variable), (it, pair) => it.Substitute(pair.Stand, pair.Sign));
                        if (IsZeroAt(acrossSlope - WholeDerivative()) is { } slope)
                            return slope ? Boolean.True : Boolean.False;
                    }
                }
                // Read in double intervals first, then at fewer digits than the working ones: what is
                // compared is whether the values agree to 20, and evaluating F and G in decimals at
                // the points was nine tenths of the time a derivative through a cut took.
                Complex? sampled = null;
                if (!VariesAtTwoPoints(difference, variable))
                    using (MathS.Settings.DecimalPrecisionContext.Set(SampledDigits))
                        sampled = Sampled(difference, variable);
                // The points can all be on one part of the cut: re(1/2 - e^(i pi x)) is above 0 at each of them, where
                // cosh(arcsec) of it is the same on the far side, and below 0 at x = 2, where it jumps.
                Entity onParts = Boolean.False;
                if (signs.Count > 0)
                {
                    if (sampled is not null || !polynomial)
                        onParts = OnPartsOfTheCut();
                }
                else if (sampled is { IsZero: true })
                    onParts = IsTheSame(0) ? Boolean.True : Boolean.False;
                else if (IsANonZeroNumber(difference) || sampled is { IsZero: false })
                    return Boolean.False;
                if (onParts == Boolean.True)
                    return Boolean.True;
                // For any other argument the derivative of the difference is compared, where it is short, rather
                // than the two derivatives, which written out for an argument such as i x sin(x) made the
                // condition many times the derivative's size.
                if (!polynomial)
                {
                    var slope = signs.Aggregate((written - whole).InnerSimplified.DerivativeOver(variable),
                        (it, pair) => it.Substitute(pair.Stand, pair.Sign)).InnerSimplified;
                    return Or(onParts, And(difference.EqualTo(Integer.Zero), slope.EqualTo(Integer.Zero)));
                }
                var acrossDerivative = signs.Aggregate(written.DerivativeOver(variable), (it, pair) => it.Substitute(pair.Stand, pair.Sign));
                return Or(onParts, And(difference.EqualTo(Integer.Zero),
                    (acrossDerivative - WholeDerivative()).InnerSimplified.EqualTo(Integer.Zero)));

                // On one part of the cut F can be G for every x where on the other it is not: past 1 arccos is minus
                // itself on the far side, which its cosh and its square are even in, and before -1 it is 2 pi minus it.
                Entity OnPartsOfTheCut()
                {
                    if (signs is not [var (_, sign)])
                        return Enumerable.Range(0, 1 << signs.Count).All(IsTheSame) ? Boolean.True : Boolean.False;
                    return (IsTheSame(0), IsTheSame(1)) switch
                    {
                        (true, true) => Boolean.True,
                        (true, false) => sign.EqualTo(Integer.One),
                        (false, true) => sign.EqualTo(Integer.MinusOne),
                        _ => Boolean.False
                    };
                }

                // Whether F is G for every x, with the signs 1, or -1 where the bit of the sign is set.
                bool IsTheSame(int parts)
                    => AcrossAsOneFormula(whole, moved.Select(pair => (pair.Node, signs.Select((sign, bit) => (sign.Stand, Sign: (parts >> bit & 1) == 0 ? Integer.One : Integer.MinusOne))
                        .Aggregate(pair.Other, (it, sign) => it.Substitute(sign.Stand, sign.Sign)))).ToList(), signs.Count > 0, variable) is { IsZero: true };
            }

            Entity WholeDerivative()
            {
                if (wholeDerivative is not { } cached || !ReferenceEquals(cached.Whole, whole))
                    wholeDerivative = cached = (whole, whole.DerivativeOver(variable));
                return cached.Derivative;
            }

            // Whether the difference is 0 at the crossing: true where it simplifies to 0, false where
            // an enclosure of it, in doubles or in the working digits, leaves 0 out, and null where
            // neither settles it, for the points to be sampled as elsewhere.
            bool? IsZeroAt(Entity difference)
            {
                var value = difference.Substitute(variable, crossing!).InnerSimplified;
                if (value == Integer.Zero)
                    return true;
                if (Numerics.IntervalEvaluation.Of(value) is { } inDoubles)
                    return inDoubles.Re.Mignitude > 0 || inDoubles.Im.Mignitude > 0 ? false : null;
                return Numerics.PreciseEvaluation.Of(value, EnclosedDigits) is { IsFinite: true } enclosed
                    && (enclosed.Re.Mignitude.Sign > 0 || enclosed.Im.Mignitude.Sign > 0) ? false : null;
            }
        }

        /// <summary>
        /// The number by which <paramref name="part"/> changes, for every <paramref name="variable"/>, when each of
        /// <paramref name="moved"/> goes to its other branch: 0 where it is the same across the cut, and
        /// <see langword="null"/> where it is not one number or that is not shown.
        /// </summary>
        /// <remarks>
        /// The points it is read at speak for every <c>x</c> only of one formula, with no branch or corner: past
        /// <c>x = -2</c> alone, <c>w^2 + w (abs(x + 2) - x - 2)</c> is even in <c>w = arccos(u)</c>. So the functions moved, and
        /// each other with a branch or a corner, are given values of their own at each point, unrelated to the others', and
        /// one with a moved function in it is the same across where what it is taken of is. Where that is not the same, as
        /// arcosh's logarithm, minus itself with one of its roots moved across, which cosh is even in, that one and
        /// the moved are read as they are, and only the others given values of their own; and not on
        /// <paramref name="onOnePart"/> of a cut, where the points may be on the other.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </remarks>
        private static Complex? AcrossAsOneFormula(Entity part, IReadOnlyList<(Entity Node, Entity Other)> moved, bool onOnePart, Variable variable)
        {
            var apart = new List<Entity>();
            Gather(part);
            var changed = apart.Any(one => moved.All(pair => pair.Node != one) && moved.Any(pair => one.ContainsNode(pair.Node))
                && !one.DirectChildren.All(child => AcrossAsOneFormula(child, moved, onOnePart, variable) is { IsZero: true }));
            if (changed && onOnePart)
                return null;
            var (here, there) = (part, part);
            var count = 0;
            foreach (var one in apart.Distinct().OrderByDescending(static one => one.Complexity).ToList())
            {
                if (changed && moved.Any(pair => one.ContainsNode(pair.Node)))
                    continue;
                count++;
                var value = variable * Rational.Create(2 * count + 1, 7) + Rational.Create(count * count + 3, 11);
                var other = moved.FirstOrDefault(pair => pair.Node == one).Other is { } far ? far.Substitute(one, value) : value;
                (here, there) = (here.Substitute(one, value), there.Substitute(one, other));
            }
            if (changed)
                there = moved.Aggregate(there, static (it, pair) => it.Substitute(pair.Node, pair.Other));
            var gap = (there - here).InnerSimplified;
            if (gap == Integer.Zero)
                return Integer.Zero;
            if (VariesAtTwoPoints(gap, variable))
                return null;
            using (MathS.Settings.DecimalPrecisionContext.Set(SampledDigits))
                return Sampled(gap, variable);

            void Gather(Entity e)
            {
                if (!e.ContainsNode(variable))
                    return;
                if (moved.Any(pair => pair.Node == e) || !HasNoBranchOfItsOwn(e, variable))
                {
                    apart.Add(e);
                    return;
                }
                foreach (var child in e.DirectChildren)
                    Gather(child);
            }
        }

        // Sums, products, quotients, whole powers, exponentials and the trigonometric functions, which are one formula
        // in what they are taken of.
        private static bool HasNoBranchOfItsOwn(Entity e, Variable variable)
            => e is Variable or Sumf or Minusf or Mulf or Divf or Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Powf(_, Integer)
                || e is Powf(var @base, _) && !@base.ContainsNode(variable);

        // The value of the difference between F and G where it is the same at a few points, read
        // by value, the names besides the variable given values too: 0 where F is G for every
        // x, -pi for arccot(x) alone. Null where it varies or is not read. Where a value read so
        // is wrong, the rule is kept, as it was before the condition, or the condition is
        // claimed where F jumps by that constant, as it does.
        private static Complex? Sampled(Entity difference, Variable variable)
        {
            if (difference.Evaled is Complex { IsNaN: false, IsFinite: true } constant)
                return constant;
            var names = difference.Vars.ToList();
            if (!names.Contains(variable))
                return null;
            Complex? first = null;
            var agreed = 0;
            foreach (var sample in new[] { (Real)0.6180339887m, (Real)(-1.3247179572m), (Real)2.7182818284m, (Real)(-0.4142135623m) })
            {
                var at = names.Aggregate(difference, (e, name) => e.Substitute(name, name == variable ? sample : sample + Rational.Create(1, 7)));
                if (at.Evaled is not Complex { IsNaN: false, IsFinite: true } value)
                    continue;
                if (first is null)
                    first = value;
                else if (!(Complex.Abs(value - first) < Real.Create(EDecimal.FromString("1e-20"))))
                    return null;
                agreed++;
            }
            if (agreed < 2 || first is null)
                return null;
            return Complex.Abs(first) < Real.Create(EDecimal.FromString("1e-20")) ? Integer.Zero : first;
        }

        // Simplified where that is cheap, which keeps the condition short: (x^3)' is 3 x^2.
        private static Entity Neat(Entity derivative)
            => derivative.Complexity < 40 ? derivative.Simplify() : derivative.InnerSimplified;

        private static bool IsANonZeroNumber(Entity e)
            => !e.Vars.Any() && e.Evaled is Real { IsZero: false };

        private static Entity And(Entity a, Entity b)
            => a == Boolean.False || b == Boolean.False ? Boolean.False
            : a == Boolean.True ? b : b == Boolean.True ? a : a & b;

        private static Entity Or(Entity a, Entity b)
            => a == Boolean.True || b == Boolean.True ? Boolean.True
            : a == Boolean.False ? b : b == Boolean.False ? a : a | b;

        /// <summary>
        /// Whether <paramref name="difference"/> is shown, by double intervals, not 0 at two points and
        /// different there, so not a constant: where it is, <see cref="Sampled"/> has nothing to find.
        /// </summary>
        private static bool VariesAtTwoPoints(Entity difference, Variable variable)
        {
            if (!difference.ContainsNode(variable)
                || Numerics.IntervalEvaluation.Over(difference, variable, Numerics.Interval.Exactly(0.6180339887)) is not { } first
                || Numerics.IntervalEvaluation.Over(difference, variable, Numerics.Interval.Exactly(-1.3247179572)) is not { } second)
                return false;
            static bool Apart(Numerics.Interval a, Numerics.Interval b) => a.High < b.Low || b.High < a.Low;
            return Apart(first.Re, second.Re) || Apart(first.Im, second.Im);
        }

        private const int EnclosedDigits = 100;

        [AngouriMath.Core.ConstantField] private static readonly EContext SampledDigits = new(40, ERounding.HalfUp, -100000, 100000, false);

        /// <summary>The derivative of the last expression <see cref="Heals"/> compared, by rules alone.</summary>
        [System.ThreadStatic] private static (Entity Whole, Entity Derivative)? wholeDerivative;

        /// <summary>
        /// This function on the far side of its cut number <paramref name="cut"/>, written with
        /// itself, as <see cref="Functions.TreeAnalyzer.TheOtherBranch"/> writes it at a point,
        /// with <paramref name="stand"/> in place of the sign that picks the part of the cut,
        /// which is <paramref name="sign"/>, constant along each part: <c>s pi - arcsin(t)</c> with
        /// <c>s = sgn(re(t))</c>. <see langword="null"/> where no side's value is taken.
        /// </summary>
        private Entity? AcrossItsCut(int cut, Variable variable, Variable stand, out Entity? sign)
        {
            sign = null;
            var twoPiI = 2 * MathS.pi * MathS.i;
            switch (this)
            {
                case Logf(var @base, _) when cut == 0 && !@base.ContainsNode(variable):
                    return this - twoPiI / MathS.Ln(@base);
                case Powf(_, var exponent) when !exponent.ContainsNode(variable) && Numerics.IntervalEvaluation.TheRealRootIsTaken(exponent.Evaled) is not null:
                    return null;
                case Powf(_, var exponent):
                    return this * MathS.Pow(MathS.e, -twoPiI * exponent);
                case Cif or Chif:
                    return this - twoPiI;
                case Arcsinf(var t):
                    sign = MathS.Signum(new Ref(t));
                    return stand * MathS.pi - this;
                case Arccosecantf(var t):
                    sign = MathS.Signum(new Ref(t));
                    return stand * MathS.pi - this;
                case Arccosf(var t):
                    sign = MathS.Signum(new Ref(t));
                    return (1 - stand) * MathS.pi - this;
                case Arcsecantf(var t):
                    sign = MathS.Signum(new Ref(t));
                    return (1 - stand) * MathS.pi - this;
                case Arctanf(var t):
                    sign = MathS.Signum(new Imf(t));
                    return this - stand * MathS.pi;
                // pi above the real line, -pi at and below it: s + s^2 - 1 is 1 for s = 1, -1 for 0 and -1.
                case Arccotanf(var t):
                    sign = MathS.Signum(new Imf(t));
                    return this + (stand + stand.Pow(2) - 1) * MathS.pi;
                // li(t) is Ei(ln t), and below the negative reals ln t is 2 pi i less than its value.
                case Lif(var t) when cut == 0:
                    return MathS.Ei(MathS.Ln(t) - twoPiI);
                // W_1 is W_(-1) below (-1/e, 0) and W_0 below (-oo, -1/e): -(s + s^2) / 2.
                case LambertWf(Integer { EInteger: var k }, var t) when k.Equals(EInteger.One):
                    sign = MathS.Signum(new Ref(t) + 1 / MathS.e);
                    return MathS.LambertW(-(stand + stand.Pow(2)) / 2, t);
                case LambertWf(Integer { EInteger: var k }, var t):
                    return MathS.LambertW(Integer.Create(k - 1), t);
                default:
                    return null;
            }
        }

        /// <summary>Whether a zero in place of a derivative in which this node occurs would lose
        /// something: see <see cref="DerivativeOver(Variable)"/>.</summary>
        private static bool SaysMoreThanAValue(Entity node)
            => node is Set or Matrix or Providedf or Piecewise || node.IsNaN;

        /// <summary>
        /// The derivative of <paramref name="expression"/> in <paramref name="variable"/>, taken
        /// <paramref name="iterations"/> times, at <paramref name="point"/>, where a function with
        /// a branch cut in it has its argument on the cut there: <see langword="null"/> where none
        /// has, or where the rules' derivative, <paramref name="rules"/>' value, holds;
        /// <c>NaN</c> where there is none; and <paramref name="declined"/> where it is not decided.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The rules write the derivative of the branch a function takes at the point, and where its
        /// argument crosses its cut that is one side's: <c>exp(arctan(ln(x)))</c> at -1, where
        /// <c>ln(x) = i pi</c> crosses arctan's cut, jumps from <c>4.5513 + 1.5577 i</c> to
        /// <c>0.1967 + 0.0673 i</c>, and its derivative was <c>0.5131 + 0.1756 i</c>, the left
        /// side's. The symbolic derivative is a function, and right wherever the expression is
        /// one branch around the point; this is where it is asked at a point.
        /// </para>
        /// <para>
        /// The expression with the function replaced by its other branch is the expression on the
        /// other side: see <see cref="Functions.TreeAnalyzer.TheOtherBranch"/>. Where the argument
        /// crosses, the expression is continuous where the two agree at the point, and has a
        /// derivative where their derivatives agree too, the rules' one; it jumps, or has a corner,
        /// where they differ, and has no derivative. The expression can heal the jump:
        /// <c>cos(sqrt(i x - 2))</c> is even in the root, and has a derivative at 0. Where the
        /// argument touches the cut from the side the function does not take its value from, the
        /// other branch holds on both sides, and the derivative is its derivative where the two
        /// agree at the point. Where more than one function meets its cut, the expression is
        /// written on each side with each function on the branch it takes there, from the
        /// innermost out, and compared the same way. Where how a function meets its cut is not
        /// decided, or its far side is not written, it is declined, unless the expression does not
        /// depend on that function or is the same, in value and derivative, on every branch the
        /// functions can take, those that meet their cuts together taking theirs together.
        /// </para>
        /// <para>
        /// A name other than <paramref name="variable"/> is read for what it decides: nothing,
        /// where the argument on the cut has none in it or it is outside the argument -- <c>a +
        /// ln(i x - 2)</c> at 0, which jumps by <c>2 pi i</c> whatever <c>a</c> is -- and otherwise
        /// whether the argument crosses, which is not decided but where it is on the cut only where
        /// it moves along it: see <see cref="Functions.TreeAnalyzer.HowItMeetsItsCut"/>. The rules'
        /// <c>a / (a + i)</c> for <c>ln(a x + i)</c> at 1 is the left side's derivative at
        /// <c>a = -1 - i</c>, where <c>a + i = -1</c>, and the derivative is declined; their
        /// <c>-1</c> for <c>ln(a x)</c> at -1 holds for every <c>a</c>. Under a <c>provided</c>,
        /// what it says is known. A point off the real line is read along the real line
        /// through it: <c>sqrt(x^2 - 4)</c> at <c>i</c>, where <c>x^2 - 4 = -5</c>, moves across
        /// the cut as <c>x</c> moves along the reals, though its argument is real for real
        /// <c>x</c>. A point that is a name is where the derivative, a function, is taken, as
        /// <see cref="Differentiate(Variable)"/> writes it.
        /// </para>
        /// <para>
        /// Where the derivative is not the rules' but another branch's, <paramref name="onTheBranch"/> is given the
        /// expression on that branch.
        /// </para>
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </remarks>
        internal static Entity? AtAPointOfACut(Entity expression, Variable variable, int iterations, Entity point,
            System.Func<Entity> rules, Entity declined, System.Action<Entity>? onTheBranch = null)
        {
            if (point.Evaled is not Complex { IsNaN: false } at || !expression.ContainsNode(variable))
                return null;
            var named = expression.Vars.Any(name => name != variable);
            // Where the rules' value is NaN, they say there is no derivative, as they did. Not
            // where only the conditions a function with a cut writes say so, which are read again
            // here, at the point: see Arccotanf's rule and WhereItDoesNotJump. Its value is the
            // rules' alone then.
            var ruled = rules();
            var alone = false;
            if (ruled.IsNaN && expression.AnyNode(node => node is Arccotanf || Functions.TreeAnalyzer.HasACut(node, variable))
                && WithTheRulesOnly(() => expression.InnerDifferentiate(variable, iterations).Substitute(variable, point).Evaled) is Complex { IsNaN: false } ruledAlone)
                (ruled, alone) = (ruledAlone, true);
            if (ruled.IsNaN || ruled is not Complex && !named)
                return null;
            // Off the real line, along the real line through the point.
            if (!at.ImaginaryPart.IsZero)
                (expression, point) = (expression.Substitute(variable, variable + at), Integer.Zero);
            var read = WithTheRulesOnly(() => expression is Providedf(_, var predicate)
                ? Functions.TreeAnalyzer.Assuming(predicate, ReadAsWrittenThenSimplified)
                : ReadAsWrittenThenSimplified());
            return read is null && alone ? ruled : read;

            // What is not decided as written is asked again with the arguments simplified, which
            // costs a simplification only there: a value put in for a name in a declined
            // derivative leaves -i (x - 1) + i x - 2, which is real, and x - i put in at x + i is
            // x + i - i. Not with a name in it, which simplifying does not decide.
            Entity? ReadAsWrittenThenSimplified()
            {
                if (Read() is var read && ReferenceEquals(read, declined) && !named)
                {
                    expression = WithTheArgumentsSimplified(expression);
                    return Read();
                }
                return read;
            }

            // Each sum and each argument of a function with a cut simplified, from the innermost
            // out: the denominator of 2 / (-1 + i + (1 + i) (x - 1) - i x) - 1 is x - 2.
            Entity WithTheArgumentsSimplified(Entity written)
                => written.Replace(node => node is Sumf or Minusf && node.ContainsNode(variable) ? node.Simplify()
                    : Functions.TreeAnalyzer.HasACut(node, variable)
                    ? node.DirectChildren.Where(child => child.ContainsNode(variable) && child is not Variable).Distinct()
                        .Aggregate(node, (it, child) => it.Substitute(child, child.Simplify()))
                    : node);

            Entity? Read()
            {
                var met = new List<(Entity Node, Functions.TreeAnalyzer.MeetingACut How)>();
                var undecided = new List<Entity>();
                foreach (var node in expression.Nodes.Where(node => node.ContainsNode(variable)).Distinct().ToList())
                {
                    var meeting = Functions.TreeAnalyzer.HowItMeetsItsCut(node, variable, point, out _);
                    if (meeting is Functions.TreeAnalyzer.MeetingACut.Off)
                        continue;
                    if (meeting is Functions.TreeAnalyzer.MeetingACut.Undecided)
                    {
                        undecided.Add(node);
                        continue;
                    }
                    met.Add((node, meeting));
                }
                if (undecided.Count > 0)
                    return met.Count is 0 && iterations == 1 && TheSameOnEveryBranch(undecided)
                        ? null : Decline(met.Select(m => m.Node).Concat(undecided).ToArray());
                if (met.Count is 0)
                    return null;
                if (met.Count > 1)
                    return OnEachSide(met.Select(m => m.Node).ToList());
                var (single, how) = met[0];
                if (Functions.TreeAnalyzer.TheOtherBranch(single, variable, point) is not { } other)
                    return Decline(single);
                var across = expression.Substitute(single, other);
                switch (Compare(expression.Substitute(variable, point).Evaled, across.Substitute(variable, point).Evaled))
                {
                    case false:
                        return MathS.NaN;
                    case null:
                        return Decline(single);
                }
                if (iterations != 1)
                    return Decline(single);
                var acrossDerivative = across.DerivativeOver(variable).Substitute(variable, point).Evaled;
                if (how is Functions.TreeAnalyzer.MeetingACut.TouchesFromTheOtherSide)
                {
                    onTheBranch?.Invoke(across);
                    return acrossDerivative is Complex { IsNaN: false } ? acrossDerivative : Decline(single);
                }
                return Compare(ruled, acrossDerivative) switch
                {
                    true => null,
                    false => MathS.NaN,
                    null => Decline(single)
                };
            }

            // How they meet their cuts not decided, a name deciding it, the expression can still
            // be the same, in value and derivative, whichever branch each takes: exp(ln(a x - 2))
            // at 0. Functions that meet their cut together take their branches together:
            // exp(arcosh(a x - 2)), ln(u + sqrt(u + 1) sqrt(u - 1)), has both roots on their cut
            // at 0, crossing it for a that is not real, and their product and the exponential
            // of the logarithm are the same on every branch.
            bool TheSameOnEveryBranch(List<Entity> undecided)
            {
                var groups = new List<List<Entity>>();
                foreach (var node in undecided.OrderBy(node => node.Complexity))
                    if (groups.FirstOrDefault(group => Functions.TreeAnalyzer.MeetTheirCutTogether(group[0], node, variable, point)) is { } together)
                        together.Add(node);
                    else
                        groups.Add(new List<Entity> { node });
                if (groups.Count > 3)
                    return false;
                Entity? there = null;
                for (var chosen = 1; chosen < 1 << groups.Count; chosen++)
                {
                    var (written, otherwise) = (new List<(Entity From, Entity To)>(), expression);
                    foreach (var node in groups.Where((_, i) => (chosen >> i & 1) == 1).SelectMany(group => group).OrderBy(node => node.Complexity))
                    {
                        var current = written.Aggregate(node, (it, step) => it.Substitute(step.From, step.To));
                        if (Functions.TreeAnalyzer.TheOtherBranch(current, variable, point) is not { } beyond)
                            return false;
                        written.Add((current, beyond));
                        otherwise = otherwise.Substitute(current, beyond);
                    }
                    // The derivatives first, which are cheaper than the values for li and Ei.
                    if (!Agree(ruled, otherwise.DerivativeOver(variable).Substitute(variable, point).Evaled)
                        || !Agree(there ??= expression.Substitute(variable, point).Evaled, otherwise.Substitute(variable, point).Evaled))
                        return false;
                }
                return true;

                // A difference with a name in it is simplified only where it can be 0.
                static bool Agree(Entity a, Entity b)
                    => (a is Complex && b is Complex || Functions.TreeAnalyzer.MayVanish(a - b)) && Compare(a, b) is true;
            }

            // More than one function meets its cut: the expression on each side, with each
            // function on the branch it takes there, read from the innermost out, so that a
            // function whose argument has another in it is read on what that argument is on the
            // side. arcosh(-2 + i x), ln(u + sqrt(u + 1) sqrt(u - 1)), has all three on their cuts
            // at 0: the roots change sign together and their product does not, and the logarithm
            // jumps by 2 pi i, which exp(arcosh(-2 + i x)) heals.
            Entity? OnEachSide(List<Entity> met)
            {
                if (iterations != 1)
                    return Decline(met.ToArray());
                var withACut = expression.Nodes.Where(node => node.ContainsNode(variable) && Functions.TreeAnalyzer.HasACut(node, variable))
                    .Distinct().OrderBy(node => node.Complexity).ToList();
                if (OnOneSide(-1) is not { } left || OnOneSide(1) is not { } right)
                    return Decline(met.ToArray());
                var there = expression.Substitute(variable, point).Evaled;
                foreach (var side in new[] { left, right })
                    switch (Compare(there, side.Substitute(variable, point).Evaled))
                    {
                        case false:
                            return MathS.NaN;
                        case null:
                            return Decline(met.ToArray());
                    }
                var fromTheLeft = left.DerivativeOver(variable).Substitute(variable, point).Evaled;
                switch (Compare(fromTheLeft, right.DerivativeOver(variable).Substitute(variable, point).Evaled))
                {
                    case false:
                        return MathS.NaN;
                    case null:
                        return Decline(met.ToArray());
                }
                if (Compare(ruled, fromTheLeft) is not { } sameAsTheRules)
                    return Decline(met.ToArray());
                if (sameAsTheRules)
                    return null;
                onTheBranch?.Invoke(left);
                return fromTheLeft is Complex { IsNaN: false } ? fromTheLeft : Decline(met.ToArray());

                Entity? OnOneSide(int side)
                {
                    var (written, onTheSide) = (new List<(Entity From, Entity To)>(), expression);
                    foreach (var node in withACut)
                    {
                        var current = written.Aggregate(node, (it, step) => it.Substitute(step.From, step.To));
                        var other = Functions.TreeAnalyzer.HowItMeetsItsCut(current, variable, point, out var valueSide) switch
                        {
                            Functions.TreeAnalyzer.MeetingACut.Off => false,
                            Functions.TreeAnalyzer.MeetingACut.TouchesFromTheOtherSide => true,
                            Functions.TreeAnalyzer.MeetingACut.Crosses when valueSide is not 0 => valueSide != side,
                            _ => (bool?)null
                        };
                        if (other is null)
                            return null;
                        if (other is false)
                            continue;
                        if (Functions.TreeAnalyzer.TheOtherBranch(current, variable, point) is not { } branch)
                            return null;
                        written.Add((current, branch));
                        onTheSide = onTheSide.Substitute(current, branch);
                    }
                    return onTheSide;
                }
            }

            // An expression that does not depend on the functions on their cuts, 0 li(1/2 + i x),
            // has the rules' derivative whatever they do.
            Entity? Decline(params Entity[] onTheirCuts)
            {
                var stand = Variable.CreateUnique(expression, "cut");
                return onTheirCuts.All(node => !expression.Substitute(node, stand).InnerSimplified.ContainsNode(stand)) ? null : declined;
            }

            // With a name in either, the difference, where it simplifies to a number, is the
            // difference whatever the name is: evaluating alone does not cancel a - a. One whose
            // values at two choices of the names differ is not simplified.
            static bool? Compare(Entity a, Entity b)
            {
                if (a is not Complex { IsNaN: false } left || b is not Complex { IsNaN: false } right)
                {
                    if (a.IsNaN || b.IsNaN || !Functions.TreeAnalyzer.MayBeConstant(a - b))
                        return null;
                    var byAName = (a - b).InnerSimplified.Evaled is Complex { IsNaN: false } cancelled ? cancelled : (a - b).Simplify().Evaled;
                    if (byAName is not Complex { IsNaN: false } apartByAName)
                        return null;
                    var gap = Magnitude(apartByAName);
                    return gap <= 1e-40 ? true : gap > 1e-12 ? false : null;
                }
                var difference = (Complex)(left - right).Evaled;
                var size = 1 + System.Math.Max(Magnitude(left), Magnitude(right));
                var apart = Magnitude(difference);
                return apart <= 1e-40 * size ? true : apart > 1e-12 * size ? false : null;
            }

            static double Magnitude(Complex c)
                => System.Math.Max(System.Math.Abs(c.RealPart.EDecimal.ToDouble()), System.Math.Abs(c.ImaginaryPart.EDecimal.ToDouble()));
        }

        /// <summary>
        /// The chain rule's product <c>f'(u) u'</c> for <paramref name="node"/>, <c>f(u)</c>, or
        /// zero where <paramref name="inner"/>, the derivative <c>u'</c> of
        /// <paramref name="argument"/>, is zero identically: see
        /// <see cref="IdenticallyZero(Entity, Variable)"/>; and zero on the pieces where <c>u</c>
        /// is constant: see <see cref="FlatOnItsPieces"/>. The zero is claimed where <c>f(u)</c>
        /// has a value, and <c>(x - x)^(-1/2)</c> has none, so neither has its derivative.
        /// </summary>
        private static Entity ChainRule(Entity node, Entity outer, Entity argument, Entity inner, Variable variable)
            => MayBeConstantIn(argument, variable) && IdenticallyZero(inner, variable) is { } zero
            ? (node.DomainCondition is var defined && defined == Boolean.True ? zero : zero.Provided(defined))
            : FlatOnItsPieces(node, argument, variable, outer * inner);

        /// <summary>
        /// <paramref name="answer"/>, the rule's derivative of <paramref name="node"/>, <c>f(u)</c>,
        /// except on the pieces where <paramref name="argument"/> <c>u</c> is constant, where it is
        /// zero: off the jumps of the steps in <c>u</c>, and where <c>f(u)</c> has a value.
        /// </summary>
        /// <remarks>
        /// <para>
        /// A step in <c>u</c> is constant between its jumps, and with it in place <c>u</c> can be
        /// constant on some pieces and not on others: <c>x floor(x)</c> is 0 on (0, 1) and varies
        /// on every other piece. There <c>u'</c> is zero only on (0, 1), so
        /// <see cref="IdenticallyZero(Entity, Variable)"/> rightly declines, and the chain rule's
        /// <c>f'(u) u'</c> is <c>0 * 0^(-1/2)</c> for <c>sqrt</c>, NaN, where <c>sqrt(x floor(x))</c>
        /// is 0 throughout the piece and its derivative 0.
        /// https://github.com/asc-community/AngouriMath/issues/2734
        /// </para>
        /// <para>
        /// The pieces are found by writing each step as a constant <c>k</c>: <c>u</c> is then a
        /// function <c>g(x, k)</c> that is <c>u</c> on each piece, and where <c>g'</c>, its
        /// derivative in <c>x</c>, is zero for every <c>x</c>, <c>u</c> is constant on the whole
        /// piece. That is decided of <c>g'</c> as a condition on the <c>k</c> alone, which is
        /// sufficient and not necessary: a sum is zero where each term is, and a product where a
        /// factor free of the variable is. Nothing is said of a <c>u'</c> zero at a point inside a
        /// piece -- <c>sqrt(x^2)</c> has no derivative at 0 and <c>sqrt(x^4)</c> has one -- since
        /// such a point leaves a factor with the variable in it, and the condition is false.
        /// </para>
        /// </remarks>
        private static Entity FlatOnItsPieces(Entity node, Entity argument, Variable variable, Entity answer)
        {
            if (!argument.AnyNode(n => IsAStepIn(n, variable)) || WhereConstantOnItsPieces(argument, variable, out var steps) is not { } flat)
                return answer;
            // Off the jumps of each step, which its own derivative is conditioned on, and where
            // f(u) has a value: (x floor(x))^(-1/2) has none on (0, 1). Not where u' has one,
            // which the rule for the modulus conditions on u not being 0, as it is on the piece.
            // The zero is written as zero, so that a rule above reads it as one.
            // A step whose own derivative is left unevaluated is not known to be constant anywhere.
            var derivatives = steps.Select(step => step.DerivativeOver(variable)).ToList();
            if (derivatives.Any(derivative => derivative.AnyNode(n => n is Derivativef)))
                return answer;
            var defined = derivatives.Select(derivative => derivative.DomainCondition)
                .Prepend(node.DomainCondition)
                .Where(condition => condition != Boolean.True)
                .Aggregate((Entity)Boolean.True, (a, b) => a == Boolean.True ? b : a & b);
            var zero = defined == Boolean.True ? Integer.Zero : Integer.Zero.Provided(defined);
            return MathS.Piecewise((zero, flat), (answer, Boolean.True));
        }

        /// <summary>
        /// Where <c>|u|</c> of a real-valued <paramref name="argument"/> <c>u</c> has a derivative: off the zeros of <c>u</c>,
        /// and at one where <c>u'</c> is 0 too, since <c>u(x + h)</c> is then <c>o(h)</c>, and so is its modulus. The second is
        /// written only where <c>u</c> can be 0 on an interval, which a modulus, a maximum or a step in it does:
        /// <c>max(x, |x|)</c> is <c>x</c> for a positive <c>x</c>, where the difference of the two is 0 throughout.
        /// https://github.com/asc-community/AngouriMath/issues/3120
        /// A <c>u</c> that is 0 for every value of the variable has no corner: <c>max(2 x - x, x)</c> is <c>x</c>, and the
        /// condition that the two differ held nowhere.
        /// </summary>
        private static Entity OffACorner(Entity argument, Entity derivative, Variable variable)
            => MayBeConstantIn(argument, variable) && IdenticallyZero(argument, variable) is { } ? Boolean.True
            : Or(!argument.EqualTo(Integer.Zero),
                argument.AnyNode(node => IsPiecewiseIn(node, variable) || IsAStepIn(node, variable))
                && derivative.InnerSimplified is var inner && !inner.AnyNode(static node => node is Derivativef)
                    ? inner.EqualTo(Integer.Zero) : Boolean.False);

        private static bool IsPiecewiseIn(Entity node, Variable variable)
            => node is Absf or Minf or Maxf && node.ContainsNode(variable);

        /// <summary>
        /// Where a real-valued <paramref name="argument"/> is 0 on an open set, read off the pieces a modulus, a maximum or a
        /// minimum in it is taken from: <c>max(x, 0)</c> is where <c>x &lt; 0</c>, and <c>x - |x|</c> where <c>x &gt; 0</c>. A
        /// comparison is written only where its sides are continuous, so that the set is open. False where none is found.
        /// https://github.com/asc-community/AngouriMath/issues/3120
        /// </summary>
        private static Entity WhereZeroAround(Entity argument, Variable variable, int depth = 0)
        {
            if (argument.Nodes.FirstOrDefault(node => IsPiecewiseIn(node, variable)) is not { } piecewise)
                return depth > 0 && Functions.IdenticalZero.CancelsOverItsAtoms(argument) ? Boolean.True : Boolean.False;
            if (depth >= 3)
                return Boolean.False;
            var (difference, above, below) = piecewise switch
            {
                Absf(var inner) => (inner, inner, -inner),
                Maxf(var left, var right) => (left - right, left, right),
                Minf(var left, var right) => (left - right, right, left),
                _ => throw new Core.Exceptions.AngouriBugException("Not a modulus, a maximum or a minimum")
            };
            if (!TreeAnalyzer.IsRealValued(difference, variable))
                return Boolean.False;
            var continuous = TreeAnalyzer.WhereContinuous(difference, variable);
            return Or(On(above, new Greaterf(difference, Integer.Zero)), On(below, new Lessf(difference, Integer.Zero)));

            Entity On(Entity piece, Entity where)
                => And(WhereZeroAround(argument.Substitute(piecewise, piece), variable, depth + 1), And(where, continuous));
        }

        private static bool IsAStepIn(Entity node, Variable variable)
            => node is Floorf or Ceilf or Roundf || node is Signumf { Argument: var argument } && TreeAnalyzer.IsRealValued(argument, variable)
            ? node.ContainsNode(variable)
            : false;

        /// <summary>
        /// The condition, on the steps in <paramref name="argument"/>, under which it is constant
        /// on the whole piece between their jumps, or null where none was found: see
        /// <see cref="FlatOnItsPieces"/>.
        /// </summary>
        private static Entity? WhereConstantOnItsPieces(Entity argument, Variable variable, out IReadOnlyList<Entity> stepsIn)
        {
            stepsIn = System.Array.Empty<Entity>();
            var g = argument;
            var steps = new List<(Variable constant, Entity step)>();
            foreach (var node in argument.Nodes)
                if (IsAStepIn(node, variable) && g.ContainsNode(node))
                {
                    var constant = Variable.CreateUnique(g, "k");
                    g = g.Substitute(node, constant);
                    steps.Add((constant, node));
                }
            if (steps.Count == 0 || !g.ContainsNode(variable))
                return null;
            // A step of a real argument is real, and the rules for the modulus and the sign
            // answer only of a real argument.
            var real = steps.Where(s => TreeAnalyzer.IsRealValued(((IUnaryNode)s.step).NodeChild, variable))
                .Select(s => (Entity)s.constant.In(Core.Domain.Real))
                .Aggregate((Entity)Boolean.True, (a, b) => a == Boolean.True ? b : a & b);
            var derivative = real == Boolean.True ? g.DerivativeOver(variable).InnerSimplified
                : TreeAnalyzer.Assuming(real, () => g.DerivativeOver(variable).InnerSimplified);
            var flat = ZeroForEveryValue(derivative);
            if (flat == Boolean.False || flat == Boolean.True)
                return null;
            foreach (var (constant, step) in steps)
                flat = flat.Substitute(constant, step);
            stepsIn = steps.Select(s => s.step).ToList();
            return flat;

            Entity ZeroForEveryValue(Entity e)
                => !e.ContainsNode(variable)
                    ? e.Vars.Any() ? e.EqualTo(Integer.Zero) : e.Evaled is Complex { IsZero: true } ? Boolean.True : Boolean.False
                : e switch
                {
                    Sumf(var a, var b) => All(ZeroForEveryValue(a), ZeroForEveryValue(b)),
                    Minusf(var a, var b) => All(ZeroForEveryValue(a), ZeroForEveryValue(b)),
                    Mulf(var a, var b) => Any(ZeroForEveryValue(a), ZeroForEveryValue(b)),
                    Divf(var a, _) => ZeroForEveryValue(a),
                    Providedf(var a, _) => ZeroForEveryValue(a),
                    _ => Boolean.False,
                };

            static Entity All(Entity a, Entity b)
                => a == Boolean.False || b == Boolean.False ? Boolean.False
                : a == Boolean.True ? b : b == Boolean.True ? a : a & b;

            static Entity Any(Entity a, Entity b)
                => a == Boolean.True || b == Boolean.True ? Boolean.True
                : a == Boolean.False ? b : b == Boolean.False ? a : a | b;
        }

        /// <summary>
        /// Whether <paramref name="argument"/>, which mentions <paramref name="variable"/>, can be a
        /// constant in it: where it mentions it twice, as <c>x - x</c> does, or holds what can make
        /// one occurrence flat -- a zero, as in <c>x * 0</c>, a step, as <c>floor(x)</c> is, or a
        /// part. One occurrence through anything else varies, and asking is not paid for on the
        /// common path.
        /// </summary>
        private static bool MayBeConstantIn(Entity argument, Variable variable)
            => argument.CountNode(variable) > 1 || argument.AnyNode(MayBeFlat);

        private static bool MayBeFlat(Entity node)
            => node is Number.Complex { IsZero: true } or Floorf or Ceilf or Roundf or Signumf or Imf or Ref or Argf or Modf
            || SaysMoreThanAValue(node);

        /// <summary>
        /// Zero where the derivative <paramref name="derivative"/> of an argument <c>u</c> is
        /// proved zero for every value of the variable -- or zero <c>provided</c> its condition,
        /// where it is zero wherever it has a value -- and null otherwise.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Where <c>u</c> varies only by its spelling, <c>x - x</c>, <c>x / x</c>,
        /// <c>1 - sin(x)^2 - cos(x)^2</c>, its value can be the point where the outer function's
        /// derivative has none: <c>sqrt</c>'s at 0, <c>arccos</c>'s at 1, the modulus's at 0. The
        /// rule wrote <c>f'(u) * 0</c>, which keeps the factor's condition, false everywhere, so
        /// <c>sqrt(x - x) + x^2</c> differentiated to <c>2 x provided not x - x = 0</c>, NaN, where
        /// <c>f(u)</c> is a constant and the derivative is <c>2 x</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2734
        /// </para>
        /// <para>
        /// Only an identical zero is dropped. A <c>u'</c> zero at a point, or on an interval, is
        /// not: there <c>f'(u) u'</c> is a value to compute, or has none. So a value at sampled
        /// points only says no, and a yes needs <c>u'</c> to simplify to zero. The value is an
        /// interval in doubles, which is cheap and still a proof when it excludes zero; the decimal
        /// evaluation is asked only where the interval cannot read a node. Asked only by the rules
        /// whose outer derivative has no value at a point where the function has one.
        /// </para>
        /// </remarks>
        private static Entity? IdenticallyZero(Entity derivative, Variable variable)
        {
            var inner = derivative.InnerSimplified;
            if (ZeroWhereDefined(inner) is { } zero)
                return zero;
            // The condition a quotient in u' carries, x / x's that x is not 0, is not what is
            // asked of the values: sqrt(2 (x / x - 1)) was NaN where sqrt(x / x - 1) was not.
            var sampled = inner is Providedf { Expression: var expression } ? expression : inner;
            if (sampled is Number || sampled.AnyNode(SaysMoreThanAValue))
                return null;
            var vars = sampled.Vars.ToList();
            if (vars.Count == 0)
                return null;
            for (var point = 0; point < samplePins.Length; point++)
            {
                var pins = samplePins[point];
                var pinned = sampled;
                var index = 0;
                foreach (var symbol in vars)
                    if (symbol != variable)
                        pinned = pinned.Substitute(symbol, pins[++index % pins.Length]);
                var interval = Numerics.IntervalEvaluation.Over(pinned, variable,
                    Numerics.Interval.Exactly(variablePins[point]));
                if (interval is { } enclosure)
                {
                    if (enclosure.Re.Mignitude > 0 || enclosure.Im.Mignitude > 0)
                        return null;
                }
                else if (pinned.Substitute(variable, pins[0]).Evaled is Complex { IsNaN: false } value && !value.IsZero)
                    return null;
            }
            return ZeroWhereDefined(inner.Simplify());

            static Entity? ZeroWhereDefined(Entity e)
                => e == Integer.Zero ? Integer.Zero
                : IsZeroWhereDefined(e) ? e
                : null;

            // Zero wherever it has a value: built of zeros by sums, products with a zero, and
            // conditions -- the shape a derivative a step makes zero comes in, after the flat
            // pieces of FlatOnItsPieces are written as a piecewise of zeros.
            static bool IsZeroWhereDefined(Entity e)
                => e switch
                {
                    Number.Complex { IsZero: true } => true,
                    Providedf(var expression, _) => IsZeroWhereDefined(expression),
                    Piecewise piecewise => piecewise.Cases.All(c => IsZeroWhereDefined(c.Expression)),
                    Sumf(var a, var b) => IsZeroWhereDefined(a) && IsZeroWhereDefined(b),
                    Minusf(var a, var b) => IsZeroWhereDefined(a) && IsZeroWhereDefined(b),
                    Mulf(var a, var b) => IsZeroWhereDefined(a) || IsZeroWhereDefined(b),
                    Divf(var a, _) => IsZeroWhereDefined(a),
                    _ => false,
                };
        }

        // The first of each is the variable's, also as the double the interval is read at.
        [ConstantField] private static readonly Rational[][] samplePins =
        {
            new[] { Rational.Create(137, 100), Rational.Create(61, 100), Rational.Create(223, 100) },
            new[] { Rational.Create(-83, 100), Rational.Create(191, 100), Rational.Create(113, 100) },
        };
        [ConstantField] private static readonly double[] variablePins = { 1.37, -0.83 };

        /// <summary>
        /// This node's own rule of differentiation. Parts are differentiated by
        /// <see cref="DerivativeOver(Variable)"/>, which answers zero for a constant before a rule
        /// is asked.
        /// </summary>
        /// <param name="variable">To derive over</param>
        /// <returns>
        /// The differentiated expression, or the Derivative node -- and zero for a node with no
        /// rule of its own that does not mention the variable: it is a constant in it, and the
        /// derivative of a constant is not an open question. A set is not a constant, whatever
        /// it mentions: <c>{ 1, 2 } + sin(x)</c> is the set <c>{ 1 + sin(x), 2 + sin(x) }</c>, and
        /// its derivative is <c>{ cos(x) }</c>, which the derivative node reaches elementwise and
        /// a zero would flatten to the number <c>cos(x)</c>.
        /// </returns>
        protected virtual Entity InnerDifferentiate(Variable variable)
            => ContainsNode(variable) || this is Set ? new Derivativef(this, variable, 1) : Integer.Zero;

        /// <summary>
        /// Whether the node is a constant in <paramref name="variable"/>, which the modulus, the
        /// sign, the floor and their kin ask before their own rule: <c>|c|</c> is a constant in
        /// <c>x</c> whether or not <c>c</c> is known to be real, and <c>floor(c)</c> one with no
        /// condition on <c>c</c>. <c>|c| x</c> was differentiated to <c>derivative(|c|, x) x + |c|</c>,
        /// which every rule downstream read as a function of <c>x</c>.
        /// </summary>
        private bool IsConstantIn(Variable variable) => !ContainsNode(variable);

        partial record Variable
        {
            
            /// <inheritdoc/>
            /// <remarks>
            /// A name that cannot vary contributes nothing to any derivative, so
            /// <c>d(anything)/d(pi)</c> is <c>0</c> and not <c>1</c> even where the name
            /// matches, which is what
            /// <a href="https://github.com/asc-community/AngouriMath/issues/993">#993</a> is
            /// about. The test is whether the name evaluates to a number, not whether it is
            /// spelled like a constant: a name a binder declares can vary even when it is
            /// spelled <c>pi</c>, and it evaluates to itself.
            ///
            /// And where it does vary, the comparison is of the node, not its name. A
            /// <see cref="Constant"/> and a <see cref="Variable"/> can share a spelling — that
            /// is what a binder over <c>pi</c> produces — and comparing the spelling made
            /// <c>derivative(arccos(0) * pi, pi)</c> differentiate the <c>pi / 2</c> that
            /// <c>arccos(0)</c> simplifies to as though it were the index.
            /// <a href="https://github.com/asc-community/AngouriMath/issues/984">#984</a>
            /// </remarks>
            protected override Entity InnerDifferentiate(Variable variable) =>
                variable.Evaled is Number ? 0
                : this == variable ? 1 : 0;
        }

        // The transpose, the trace and an entry are linear in the matrix, so each is taken of its
        // derivative, entry by entry. The determinant is not linear and keeps its derivative node:
        // Jacobi's formula needs the adjugate, which has no node.
        // https://github.com/asc-community/AngouriMath/issues/2147
        partial record Transposef
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero : new Transposef(Argument.DerivativeOver(variable));
        }

        partial record Tracef
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero : new Tracef(Argument.DerivativeOver(variable));
        }

        partial record MatrixEntryf
        {
            // Only where the indices do not vary: an entry is not a function of a continuous index.
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero
                : Row.ContainsNode(variable) || Column.ContainsNode(variable) ? base.InnerDifferentiate(variable)
                : new MatrixEntryf(Argument.DerivativeOver(variable), Row, Column);
        }

        // Both products are linear in each operand, so the derivative is the product rule's sum, the operands kept in their
        // order, since the vector product is not commutative. An operand that does not vary contributes no term.
        // https://github.com/asc-community/AngouriMath/issues/105
        partial record DotProductf
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => ProductRule(Left, Right, variable, static (a, b) => new DotProductf(a, b));
        }

        partial record CrossProductf
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => ProductRule(Left, Right, variable, static (a, b) => new CrossProductf(a, b));
        }

        private static Entity ProductRule(Entity left, Entity right, Variable variable, System.Func<Entity, Entity, Entity> product)
            => (left.IsConstantIn(variable), right.IsConstantIn(variable)) switch
            {
                (true, true) => Integer.Zero,
                (false, true) => product(left.DerivativeOver(variable), right),
                (true, false) => product(left, right.DerivativeOver(variable)),
                _ => product(left.DerivativeOver(variable), right) + product(left, right.DerivativeOver(variable)),
            };

        partial record Matrix
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) => Elementwise(e => e.DerivativeOver(variable));
        }

        /// <summary>
        /// <paramref name="power"/> raw passes, with nothing simplified in between.
        /// <see cref="Derivativef"/>'s simplification needs exactly this and not the public
        /// overload: it asks for the derivative and keeps the node when what comes back is
        /// still a <see cref="Derivativef"/>, so a simplification anywhere inside would ask
        /// that same node to simplify, which asks for the derivative again, without end.
        /// </summary>
        internal Entity InnerDifferentiate(Variable x, int power)
        {
            var ent = this;
            // A negative power integrates, exactly as the public overload does -- dropping that
            // here turned derivative(apply(f, x), x, -1) into apply(f, x) rather than into the
            // integral, because a loop that never runs returns the input and the input is not a
            // Derivativef, so the caller took it for a resolved answer.
            if (power < 0)
                for (var _ = 0; _ < -power; _++)
                    ent = ent.Integrate(x);
            else
                for (var _ = 0; _ < power; _++)
                    ent = ent.DerivativeOver(x);
            return ent;
        }

        /// <summary>Derives over <paramref name="x"/> <paramref name="power"/> times</summary>
        public Entity Differentiate(Variable x, int power)
        {
            var ent = this;
            // As above -- and only for the differentiating direction, since a negative power
            // integrates and an antiderivative with respect to something that cannot vary has
            // no value to give at all.
            // https://github.com/asc-community/AngouriMath/issues/993
            if (power > 0 && x.Evaled is Number)
                return 0;
            if (power < 0)
                for (var _ = 0; _ < -power; _++)
                    ent = ent.Integrate(x);
            else
                for (var _ = 0; _ < power; _++)
                    // DifferentiateOnce, not DerivativeOver: the raw chain rule leaves
                    // every `0 *` and `* 1` it produces in place, and the next pass
                    // differentiates those too, so the expression compounds rather than
                    // reduces. Differentiate(Variable) reaches DifferentiateOnce through the
                    // transformation, which is why one pass of it answered and n passes of
                    // this did not.
                    // https://github.com/asc-community/AngouriMath/issues/1002
                    ent = ent.DifferentiateOnce(x);
            return ent;
        }

        partial record Number
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) => EvalNumerical().IsNaN ? this : 0;
        }

        // Each function and operator processing
        partial record Sumf
        {
            // (a + b)' = a' + b'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                WithStepsThatCancel(this, variable) ?? Augend.DerivativeOver(variable) + Addend.DerivativeOver(variable);

            /// <summary>
            /// The derivative of a sum in which floors, or ceils, of one argument shifted by whole
            /// numbers cancel, or null where none do. <c>floor(u + 1) - floor(u)</c> is 1, a
            /// constant, so it has a derivative 0 wherever it has a value -- including where each
            /// floor jumps, since they jump together. Differentiated term by term, each floor
            /// declined at its own jumps, and <c>floor(i x + 1) - floor(i x) + x</c> had no
            /// derivative at any integer <c>x</c>. A whole shift is one with whole real and
            /// imaginary parts, since this library takes floor and ceil on each part.
            /// Not round, which rounds a half to even, so that <c>round(u + 1) - round(u)</c> is
            /// 2 at <c>u = 1/2</c> and 0 at <c>u = 3/2</c>.
            /// https://github.com/asc-community/AngouriMath/issues/2785
            /// </summary>
            internal static Entity? WithStepsThatCancel(Entity sum, Variable variable)
            {
                var terms = LinearChildren(sum);
                var steps = new List<(int Index, Entity Coefficient, (System.Type Kind, Entity Unshifted) Key, Entity Argument)>();
                for (var index = 0; index < terms.Count; index++)
                    if (AsAStep(terms[index], variable) is var (coefficient, key, argument))
                        steps.Add((index, coefficient, key, argument));
                if (steps.Count < 2)
                    return null;
                var cancelled = new List<(int Index, Entity Coefficient, (System.Type Kind, Entity Unshifted) Key, Entity Argument)>();
                foreach (var group in steps.GroupBy(step => step.Key))
                    if (group.Skip(1).Any()
                        && group.Select(step => step.Coefficient).Aggregate((a, b) => a + b).Evaled is Complex { IsZero: true })
                        cancelled.AddRange(group);
                if (cancelled.Count is 0)
                    return null;
                var derivative = (Entity)Integer.Zero;
                for (var index = 0; index < terms.Count; index++)
                    if (!cancelled.Any(step => step.Index == index))
                        derivative = derivative == Integer.Zero ? terms[index].DerivativeOver(variable) : derivative + terms[index].DerivativeOver(variable);
                // Claimed only where the floors have a value.
                foreach (var condition in cancelled.Select(step => step.Argument.DomainCondition).Distinct())
                    if (condition != Boolean.True)
                        derivative = derivative.Provided(condition);
                return derivative;

                static (Entity Coefficient, (System.Type Kind, Entity Unshifted) Key, Entity Argument)? AsAStep(Entity term, Variable variable)
                {
                    // The step is found before a coefficient is built, which a sum without one
                    // does not pay for.
                    var step = term;
                    while (step is Mulf(var left, var right) && (!left.ContainsNode(variable) || !right.ContainsNode(variable)))
                        step = left.ContainsNode(variable) ? left : right;
                    if (step is not (Floorf or Ceilf) || !step.ContainsNode(variable))
                        return null;
                    var coefficient = (Entity)Integer.One;
                    for (; term != step && term is Mulf(var l, var r); term = l.ContainsNode(variable) ? l : r)
                        coefficient *= l.ContainsNode(variable) ? r : l;
                    var argument = term.DirectChildren[0];
                    var unshifted = LinearChildren(argument)
                        .Where(part => part.ContainsNode(variable) || part.Evaled is not Complex { RealPart: Integer, ImaginaryPart: Integer })
                        .Aggregate((Entity?)null, (a, b) => a is null ? b : a + b);
                    return unshifted is null ? null : (coefficient, (term.GetType(), unshifted), argument);
                }
            }
        }

        partial record Minusf
        {
            // (a - b)' = a' - b'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Sumf.WithStepsThatCancel(this, variable) ?? Minuend.DerivativeOver(variable) - Subtrahend.DerivativeOver(variable);
        }

        partial record Mulf
        {
            // (a * b)' = a' * b + b' * a
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Multiplier.DerivativeOver(variable) * Multiplicand + Multiplicand.DerivativeOver(variable) * Multiplier;
        }

        partial record Divf
        {
            // (a / b)' = (a' * b - b' * a) / b^2
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                (Dividend.DerivativeOver(variable) * Divisor - Divisor.DerivativeOver(variable) * Dividend) / Divisor.Pow(2);
        }

        partial record Modf
        {
            // a % b is a - b * floor(a / b), so away from the jumps its derivative is
            // a' - b' * floor(a / b) -- and where b is constant that is simply a'. At a
            // multiple of the divisor it is not differentiable at all, which is why the
            // general case is left alone rather than answered with the piecewise-constant
            // formula.
            //
            // Where b is constant the jumps are where a / b is an integer, and the derivative
            // is claimed off them: x mod 1 falls from 1 to 0 at each integer x, and its
            // derivative was 1 there.
            // https://github.com/asc-community/AngouriMath/issues/2785
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Divisor.ContainsNode(variable)
                    ? new Derivativef(this, variable, 1)
                    // A dividend that does not vary stays where it is, on a jump or off one: floor(x) mod 2 is 0
                    // throughout (2, 3), and (x - x) mod 2 everywhere.
                    : MayBeConstantIn(Dividend, variable) && IdenticallyZero(Dividend.DerivativeOver(variable), variable) is { } zero
                    ? DomainCondition is var defined && defined == Boolean.True ? zero : zero.Provided(defined)
                    : Dividend.DerivativeOver(variable).Provided(!(Dividend / Divisor).InnerSimplified.In(MathS.Sets.Z));
        }

        partial record Powf
        {
            // The exponent's value where it is exact, and the exponent as written where it is not:
            // pi, sqrt(2) and ln(2) evaluate to decimals, and x^pi differentiated to
            // 3.14159... * x^2.14159..., which nothing reads as pi again.
            //
            // Below a whole exponent the factor has no value where the base is zero, so a base
            // whose derivative is zero identically contributes zero rather than that factor. A
            // written NaN exponent stays NaN.
            // https://github.com/asc-community/AngouriMath/issues/2734
            private Entity ByThePowerRule(Entity exponent, Variable variable)
                => exponent is Integer || exponent.IsNaN
                ? exponent * Base.Pow((exponent - 1).InnerSimplified) * Base.DerivativeOver(variable)
                : ChainRule(this, exponent * Base.Pow((exponent - 1).InnerSimplified), Base, Base.DerivativeOver(variable), variable);

            // (a ^ b)' = e ^ (ln(a) * b) * (a' * b / a + ln(a) * b')
            // (a ^ const)' = const * a ^ (const - 1) * a'
            // (const ^ b)' = e^b * b'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Exponent == Integer.One
                ? Base.DerivativeOver(variable).Provided(Base.DomainCondition) // don't create x^0 which is undefined for x=0
                : Exponent.Evaled is Number evaled
                // Nor as the number only rounding made it: x^(1 - erf(20)) was differentiated as x^0.
                // https://github.com/asc-community/AngouriMath/issues/3102
                ? ByThePowerRule(evaled is Rational && !RestsOnARounding(Exponent) ? evaled : Exponent, variable)
                : Base is Number
                ? Base.Pow(Exponent) * MathS.Ln(Base) * Exponent.DerivativeOver(variable)
                : Base.Pow(Exponent) * (Base.DerivativeOver(variable) * Exponent / Base + MathS.Ln(Base) * Exponent.DerivativeOver(variable));
        }

        partial record Sinf
        {
            // sin(a)' = cos(a) * a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Argument.Cos() * Argument.DerivativeOver(variable);
        }

        partial record Erff
        {
            // erf(a)' = 2/sqrt(pi) e^(-a^2) a', from its definition as an integral.
            // https://github.com/asc-community/AngouriMath/issues/1501
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                2 / MathS.Sqrt(MathS.pi) * MathS.Pow(MathS.e, -MathS.Sqr(Argument)) * Argument.DerivativeOver(variable);
        }

        partial record Erfcf
        {
            // erfc(a)' = -2/sqrt(pi) e^(-a^2) a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                -2 / MathS.Sqrt(MathS.pi) * MathS.Pow(MathS.e, -MathS.Sqr(Argument)) * Argument.DerivativeOver(variable);
        }

        partial record Erfif
        {
            // erfi(a)' = 2/sqrt(pi) e^(a^2) a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                2 / MathS.Sqrt(MathS.pi) * MathS.Pow(MathS.e, MathS.Sqr(Argument)) * Argument.DerivativeOver(variable);
        }

        partial record Eif
        {
            // Ei(a)' = e^a/a a', the integrand of its definition.
            // https://github.com/asc-community/AngouriMath/issues/1501
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                MathS.Pow(MathS.e, Argument) / Argument * Argument.DerivativeOver(variable);
        }

        partial record Lif
        {
            // li(a)' = a'/ln(a)
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Argument.DerivativeOver(variable) / MathS.Ln(Argument);
        }

        partial record LambertWf
        {
            // W'(u) = e^(-W(u)) / (1 + W(u)) u', the same as W(u) / (u (1 + W(u))) u' and 1 at u = 0 on the
            // principal branch, where that one is 0/0. A branch that varies has no derivative in it.
            // https://github.com/asc-community/AngouriMath/issues/2182
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Branch.ContainsNode(variable)
                ? base.InnerDifferentiate(variable)
                : MathS.Pow(MathS.e, -this) / (1 + this) * Argument.DerivativeOver(variable);
        }

        partial record Zetaf
        {
            // d/da zeta(s, a) = -s zeta(s + 1, a) (DLMF 25.11.17). The derivative in s has no closed form, and is
            // left a derivative. https://github.com/asc-community/AngouriMath/issues/2182
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Argument.ContainsNode(variable) || !Parameter.ContainsNode(variable)
                ? base.InnerDifferentiate(variable)
                : -Argument * New(Argument + 1, Parameter) * Parameter.DerivativeOver(variable);
        }

        partial record Betaf
        {
            // dB/da = B(a, b) (psi(a) - psi(a + b)) and dB/db = B(a, b) (psi(b) - psi(a + b)), from
            // ln B(a, b) = ln Gamma(a) + ln Gamma(b) - ln Gamma(a + b) (DLMF 5.12.1, 5.2.2).
            // https://github.com/asc-community/AngouriMath/issues/2182
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
            {
                var sum = MathS.Digamma(First + Second);
                return this * ((MathS.Digamma(First) - sum) * First.DerivativeOver(variable)
                    + (MathS.Digamma(Second) - sum) * Second.DerivativeOver(variable));
            }
        }

        partial record Polygammaf
        {
            // psi^(n)(a)' = psi^(n + 1)(a) a'. The order is whole, so an order that varies has no derivative
            // in it, and this declines. https://github.com/asc-community/AngouriMath/issues/171
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Order.ContainsNode(variable)
                ? base.InnerDifferentiate(variable)
                : MathS.Polygamma(Order + 1, Argument) * Argument.DerivativeOver(variable);
        }

        partial record IncompleteGammaf
        {
            // Gamma(a, u)' = -u^(a - 1) e^(-u) u', the integrand at its lower limit. A parameter that varies wants
            // a Meijer G function, and this declines. https://github.com/asc-community/AngouriMath/issues/2075
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Parameter.ContainsNode(variable)
                ? base.InnerDifferentiate(variable)
                : -MathS.Pow(LowerLimit, Parameter - 1) * MathS.Pow(MathS.e, -LowerLimit) * LowerLimit.DerivativeOver(variable);
        }

        [System.ThreadStatic] private static int readingBesideThePoint;

        /// <summary>
        /// The derivative of this in <paramref name="variable"/>, for a reader that takes its
        /// values beside a point and never at it, as l'Hopital's rule does: the quotient of the
        /// derivatives is read on a punctured neighbourhood, and its value at the point itself
        /// is no part of the theorem.
        /// </summary>
        /// <remarks>
        /// Such a reader gets <c>Si(a)' = sin(a)/a</c> as the quotient, which is the derivative
        /// wherever <c>a</c> is not 0, and not the piecewise that also names its value where
        /// <c>a</c> is. The piecewise answers nothing there it needs, and the limit of the
        /// quotient reads both of its arms: <c>Shi(x) e^(-2x)</c> at +oo, a bound of
        /// <c>integral(Shi(x) e^(-2x), x, 0, +oo)</c>, was left unevaluated where it is 0, and
        /// <c>limit(floor(Si(sqrt(x)^(1/3))), x, 0)</c> reached the gammas of the second arm at
        /// <c>(1/x)^(1/6) / pi</c> as <c>x</c> goes to +oo and ran past 20 s and 4 GB.
        /// https://github.com/asc-community/AngouriMath/issues/2827
        /// </remarks>
        internal Entity DerivativeBesideThePoint(Variable variable)
        {
            readingBesideThePoint++;
            try { return Differentiate(variable); }
            finally { readingBesideThePoint--; }
        }

        /// <summary>
        /// <c>sin(pi z) / (pi z)</c>, written as <paramref name="quotient"/> where
        /// <paramref name="argument"/>, the denominator, is not 0, and as
        /// <c>1 / (Gamma(1 + z) Gamma(1 - z))</c> where it is: the two are equal wherever both have a
        /// value (DLMF 5.5.3), and only the second has one at <c>z = 0</c>, 1.
        /// </summary>
        /// <remarks>
        /// <c>Si(a)' = sin(a)/a</c> has no value at <c>a = 0</c>, where <c>Si</c> has the derivative 1,
        /// and the same holds for <c>Shi</c>. A constant 1 in that place would give the right value
        /// and a wrong derivative of it: the derivative of a piecewise is taken case by case, so
        /// <c>Si'''(0)</c> would be 0 where it is -1/3. The product of gammas is analytic at
        /// <c>z = 0</c>, and every derivative of it there is the quotient's.
        /// <para>
        /// The integrator gets the quotient alone. An antiderivative is read from a derivative
        /// almost everywhere, which one point does not change, and its rules read the quotient's
        /// shape: with the piecewise, <c>x Si(b x)</c> and 22 other integrands by parts and by
        /// substitution were declined.
        /// </para>
        /// <para>
        /// So does a reader of the derivative beside a point and not at it: see
        /// <see cref="DerivativeBesideThePoint"/>.
        /// </para>
        /// https://github.com/asc-community/AngouriMath/issues/2827
        /// </remarks>
        private static Entity SineOverItsArgument(Entity quotient, Entity argument, Entity z)
            => Functions.Algebra.Integration.IsIntegrating || readingBesideThePoint > 0 ? quotient : MathS.Piecewise(
                (quotient, !argument.EqualTo(Integer.Zero)),
                (1 / (MathS.Factorial(z) * MathS.Factorial(-z)), Boolean.True));

        partial record Sif
        {
            // Si(a)' = sin(a)/a a', the integrand of its definition, and so for the other three,
            // with its value at a = 0 written for Si and Shi: see SineOverItsArgument.
            // https://github.com/asc-community/AngouriMath/issues/1501
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                SineOverItsArgument(MathS.Sin(Argument) / Argument, Argument, Argument / MathS.pi) * Argument.DerivativeOver(variable);
        }

        partial record Cif
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                MathS.Cos(Argument) / Argument * Argument.DerivativeOver(variable);
        }

        partial record Shif
        {
            // sinh(a)/a is sin(pi z)/(pi z) at z = i a/pi.
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                SineOverItsArgument(MathS.Hyperbolic.Sinh(Argument) / Argument, Argument, MathS.i * Argument / MathS.pi)
                * Argument.DerivativeOver(variable);
        }

        partial record Chif
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                MathS.Hyperbolic.Cosh(Argument) / Argument * Argument.DerivativeOver(variable);
        }

        partial record Cosf
        {
            // cos(a)' = -sin(a) * a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                -Argument.Sin() * Argument.DerivativeOver(variable);
        }

        partial record Tanf
        {
            // tan(a)' = 1 / cos(a) ^ 2 * a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                1 / Argument.Cos().Pow(2) * Argument.DerivativeOver(variable);
        }

        partial record Secantf
        {
            // sec(a)' = sec(a) * tan(a) * a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                this * Argument.Tan() * Argument.Differentiate(variable);
        }

        partial record Cosecantf
        {
            // csc(a)' = -csc(a) * cotan(a) * a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                -this * Argument.Cotan() * Argument.Differentiate(variable);
        }

        partial record Arcsecantf
        {
            // asec(a) = 1 / (sqrt(1 - 1 / a2)a2) * a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => ChainRule(this, 1 / (MathS.Sqrt(1 - 1 / Argument.Pow(2)) * Argument.Pow(2)), Argument, Argument.Differentiate(variable), variable);
        }

        partial record Arccosecantf
        {
            // asec(a) = 1 / (sqrt(1 - 1 / a2)a2) * a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => ChainRule(this, -1 / (MathS.Sqrt(1 - 1 / Argument.Pow(2)) * Argument.Pow(2)), Argument, Argument.Differentiate(variable), variable);
        }

        partial record Cotanf
        {
            // cot(a)' = -1 / sin(a) ^ 2 * a'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                -1 / Argument.Sin().Pow(2) * Argument.DerivativeOver(variable);
        }

        partial record Logf
        {
            // log_b(a)' = (ln(a) / ln(b))' = (ln(a)' * ln(b) - ln(a) * ln(b)') / ln(b)^2 = (a' / a * ln(b) - ln(a) * b' / b) / ln(b)^2
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                (Antilogarithm.DerivativeOver(variable) / Antilogarithm * MathS.Ln(Base)
                - MathS.Ln(Antilogarithm) * Base.DerivativeOver(variable) / Base)
                / MathS.Ln(Base).Pow(2);
        }

        partial record Arcsinf
        {
            // arcsin(x)' = 1 / sqrt(1 - x^2) * x'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                ChainRule(this, 1 / MathS.Sqrt(1 - MathS.Sqr(Argument)), Argument, Argument.DerivativeOver(variable), variable);
        }

        partial record Arccosf
        {
            // arccos(x)' = -1 / sqrt(1 - x^2) * x'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                ChainRule(this, -1 / MathS.Sqrt(1 - MathS.Sqr(Argument)), Argument, Argument.DerivativeOver(variable), variable);
        }

        partial record Arctanf
        {
            // arctan(x)' = 1 / (1 + x^2) * x'
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                1 / (1 + MathS.Sqr(Argument)) * Argument.DerivativeOver(variable);
        }

        partial record Arccotanf
        {
            // arccotan(x)' = -1 / (1 + x^2) * x'
            //
            // This library's arccot has range (-pi/2, pi/2]: arccot(-10^-6) = -1.5707953,
            // arccot(0) = pi/2, arccot(10^-6) = 1.5707953. Beside a real argument at or above 0 it
            // is A(u) = pi/2 - arctan(u), and below 0 it is A(u) - pi, so it jumps by pi where the
            // argument crosses 0, on the real line. The rule, A's derivative, gave -1 for arccot(x)
            // at 0 and pi/2 for x arccot(x), whose sides have slopes -pi/2 and pi/2. So where a real
            // argument is 0 at a real point, the rule is claimed only where the expression being
            // differentiated, F, does not see the jump there:
            // - the argument stays at or above 0, which its first derivative that is not 0 there,
            //   up to the fourth, says by being of even order and positive: arccot(x^2);
            // - or G, F with this node moved to A - pi, agrees with F there in value and in
            //   derivative, which then is the rule's: x^2 arccot(x), arccot(x^3)^2, cos(arccot(x^3)).
            //   arccot(x)^2 has slopes pi and -pi at 0, and G's derivative differs.
            // Where all four derivatives of the argument are 0 the rule is claimed. Where F holds another
            // arccot of a real argument, whose jump can cancel this one's, G has it moved too where it is
            // 0 at the point and passes 0 to the same side: arccot(x) - arccot(2 x), arccot(x) - arccot(x^3).
            // Where F is G for every x (sin(2 arccot(x)), tan(arccot(x))), it
            // does not jump at all. Off the real line the argument is not real near the point, and
            // the rule is kept: at x = i arccot(x^2 + 1) stays at pi/2 on both sides along the real
            // line, with derivative -2 i.
            // https://github.com/asc-community/AngouriMath/issues/2819
            // https://github.com/asc-community/AngouriMath/issues/3103
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
            {
                var inner = Argument.DerivativeOver(variable);
                var rule = -1 / (1 + MathS.Sqr(Argument)) * inner;
                if (ruleOnly || !TreeAnalyzer.IsRealValued(Argument, variable))
                    return rule;
                var whole = beingDifferentiated is { } outer && outer.ContainsNode(this) ? outer : this;
                var others = whole.Nodes.Where(node => node is Arccotanf other && other != this && other.ContainsNode(variable)
                        && TreeAnalyzer.IsRealValued(other.Argument, variable)).Distinct().Cast<Arccotanf>().ToList();
                if (others.Count > 0 && WantedOnAnOpenSet)
                    return rule;
                var saved = (beingDifferentiated, ruleOnly);
                (beingDifferentiated, ruleOnly) = (null, true);
                try
                {
                    var unlessItIsZero = Or(!Argument.EqualTo(Integer.Zero), !variable.In(Core.Domain.Real));
                    // Those that jump with this one, to the same side; those that may, as the point says; and those whose
                    // jumps are not told apart from this one's, which one is in the argument of the other.
                    List<Entity> together = new() { this };
                    List<Arccotanf> perhaps = new();
                    Entity where = Boolean.True;
                    foreach (var other in others)
                        if (other.ContainsNode(this) || ContainsNode(other))
                            where = And(where, !other.Argument.EqualTo(Integer.Zero));
                        else
                            switch (SideOf(other, inner, variable))
                            {
                                case null:
                                    perhaps.Add(other);
                                    break;
                                case > 0:
                                    together.Add(other);
                                    break;
                            }
                    // Each choice of those that may, or, past two of them, none and all.
                    var choices = perhaps.Count > 2 ? new[] { 0, -1 } : Enumerable.Range(0, 1 << perhaps.Count).ToArray();
                    var agrees = choices.Select(chosen => AgreesAcross(whole,
                        together.Concat(perhaps.Where((_, index) => (chosen >> index & 1) != 0)).ToList(), variable)).ToList();
                    if (perhaps.Count <= 2 && where == Boolean.True && agrees.All(static here => here == Boolean.True))
                        return rule;
                    var above = StaysAboveZero(inner, variable, Boolean.True);
                    var condition = Condition(false);
                    if (others.Count > 0 && condition.Complexity > NestedConditionSize && (condition = Condition(true)).Complexity > NestedConditionSize)
                        condition = CutDown(unlessItIsZero, condition);
                    return rule.Provided(condition);

                    // Whether another passes 0 to the same side is read from the product of the arguments, to its fourth
                    // derivative, or, where that is long, from their first derivatives alone.
                    Entity Condition(bool isShort)
                    {
                        Entity any = Boolean.False;
                        for (var i = 0; i < choices.Length; i++)
                        {
                            var here = agrees[i];
                            for (var index = 0; index < perhaps.Count && here != Boolean.False; index++)
                            {
                                var other = perhaps[index].Argument;
                                here = And(here, (choices[i] >> index & 1) != 0
                                    ? And(other.EqualTo(Integer.Zero), IsPositiveBeside(other, true, isShort))
                                    : Or(!other.EqualTo(Integer.Zero), Or(IsPositiveBeside(other, false, isShort),
                                        IsWrittenAsAPolynomial(other, variable) ? StaysAboveZero(other.DerivativeOver(variable), variable, Boolean.False) : Boolean.False)));
                            }
                            any = Or(any, here);
                        }
                        return Or(Or(unlessItIsZero, above), And(where, any));
                    }

                    // Whether this argument times the other, both 0 at the point, or minus that, is positive on both sides of it.
                    Entity IsPositiveBeside(Entity other, bool toTheSameSide, bool isShort)
                    {
                        var (u, v) = (WithItsSign(Argument), WithItsSign(other));
                        if (!isShort)
                            return StaysAboveZero((toTheSameSide ? u * v : -(u * v)).DerivativeOver(variable), variable, Boolean.False);
                        var slopes = Neat(u.DerivativeOver(variable) * v.DerivativeOver(variable));
                        return toTheSameSide ? new Greaterf(slopes, Integer.Zero) : new Lessf(slopes, Integer.Zero);
                    }

                    // One of the same sign and zeros, without odd powers and positive factors: x + 3 for (x + 3)^3 e^x.
                    Entity WithItsSign(Entity e) => e switch
                    {
                        Powf(var @base, Integer { EInteger.IsEven: false } power) when power.IsPositive => WithItsSign(@base),
                        Mulf(var factor, Powf(var number, _)) when number.Evaled is Real { IsPositive: true } => WithItsSign(factor),
                        Mulf(Powf(var number, _), var factor) when number.Evaled is Real { IsPositive: true } => WithItsSign(factor),
                        _ => e
                    };
                }
                finally
                {
                    (beingDifferentiated, ruleOnly) = saved;
                }
            }

            // Where F, with each of these arccots moved to A - pi, agrees with F in value and in derivative: true where it
            // does for every x, and false where the two differ by a number.
            private static Entity AgreesAcross(Entity whole, IReadOnlyList<Entity> moved, Variable variable)
            {
                if (Weight(whole) is { } weight)
                    return weight.IsZero ? Boolean.True : Boolean.False;
                var across = moved.Aggregate(whole, static (it, one) => it.Substitute(one, one - MathS.pi));
                var difference = (across - whole).InnerSimplified;
                var gap = IsANonZeroNumber(difference) ? (Complex)difference.Evaled : Sampled(difference, variable);
                // The points it is read at can all be on one side of a corner F has elsewhere.
                if (gap is not null && !IsANonZeroNumber(difference)
                    && whole.Nodes.Any(node => !moved.Contains(node) && node.ContainsNode(variable) && !HasNoBranchOfItsOwn(node, variable)))
                    gap = AcrossAsOneFormula(whole, moved.Select(static one => (one, one - MathS.pi)).ToList(), false, variable);
                if (gap is not null)
                    return gap.IsZero ? Boolean.True : Boolean.False;
                return And(difference.EqualTo(Integer.Zero),
                    (across.DerivativeOver(variable) - whole.DerivativeOver(variable)).InnerSimplified.EqualTo(Integer.Zero));

                // The sum of the numbers the moved are multiplied by, where F is a sum of them times numbers and of what has
                // none of them in it: F changes by -pi times that.
                Real? Weight(Entity part)
                {
                    if (moved.Contains(part))
                        return Integer.One;
                    if (!moved.Any(part.ContainsNode))
                        return Integer.Zero;
                    return part switch
                    {
                        Sumf(var a, var b) => Weight(a) is { } left && Weight(b) is { } right ? left + right : null,
                        Minusf(var a, var b) => Weight(a) is { } left && Weight(b) is { } right ? left - right : null,
                        Mulf(Rational number, var a) => Weight(a) is { } one ? number * one : null,
                        Mulf(var a, Rational number) => Weight(a) is { } one ? number * one : null,
                        Divf(var a, Rational { IsZero: false } number) => Weight(a) is { } one ? (one / number) as Real : null,
                        _ => null
                    };
                }
            }

            // Whether the other arccot, where this one's argument passes 0, jumps with it, 1, or not, 0, as its argument is a
            // positive or a negative number times this one's, an even power, or never 0 with it; null where the point has to say. For two
            // polynomials u and v, u' v - v' u is 0 where both are, and everywhere where they are a number apart.
            private int? SideOf(Arccotanf other, Entity inner, Variable variable)
            {
                if (other.Argument is Powf(_, Integer { EInteger.IsEven: true }))
                    return 0;
                if (!IsWrittenAsAPolynomial(Argument, variable) || !IsWrittenAsAPolynomial(other.Argument, variable)
                    || Argument.Vars.Any(name => name != variable) || other.Argument.Vars.Any(name => name != variable))
                    return null;
                var wronskian = (inner * other.Argument - other.Argument.DerivativeOver(variable) * Argument).Expand().InnerSimplified;
                if (IsANonZeroNumber(wronskian))
                    return 0;
                var point = Rational.Create(2, 7);
                return wronskian == Integer.Zero && (other.Argument / Argument).Substitute(variable, point).Evaled is Real { IsFinite: true, IsZero: false } ratio
                    ? ratio.IsPositive ? 1 : 0 : null;
            }

            // Where the argument, 0 at the point, stays at or above 0 around it, read from its
            // derivatives there, the first of them being `first`: the first that is not 0 there, up
            // to the fourth, is of even order and positive. Where the first four are all 0 there it
            // is not decided, and the answer is `undecided`.
            private static Entity StaysAboveZero(Entity first, Variable variable, Entity undecided)
            {
                var derivatives = new List<Entity> { Neat(first) };
                while (derivatives.Count < 4 && !IsANonZeroNumber(derivatives[derivatives.Count - 1]))
                    derivatives.Add(Neat(derivatives[derivatives.Count - 1].DerivativeOver(variable)));
                Entity answer = Boolean.False;
                Entity zeroSoFar = Boolean.True;
                for (var order = 1; order <= derivatives.Count; order++)
                {
                    var derivative = derivatives[order - 1];
                    if (order % 2 == 0)
                        answer = Or(answer, And(zeroSoFar, IsANonZeroNumber(derivative)
                            ? (((Complex)derivative.Evaled).RealPart.IsPositive ? Boolean.True : Boolean.False)
                            : new Greaterf(derivative, Integer.Zero)));
                    zeroSoFar = And(zeroSoFar, IsANonZeroNumber(derivative) ? Boolean.False : derivative.EqualTo(Integer.Zero));
                }
                return derivatives.Count < 4 ? answer : Or(answer, And(zeroSoFar, undecided));
            }

        }

        partial record Factorialf
        {
            /// <summary>
            /// <c>(a!)' = a! psi(a + 1) a'</c>: <c>x!</c> is <c>Gamma(x + 1)</c>, and the digamma function is
            /// <c>Gamma'/Gamma</c>.
            /// </summary>
            /// <remarks>
            /// It declined while the library had no digamma function, and before that answered
            /// <see cref="Number.Real.NaN"/>, which says the derivative does not exist where it does
            /// (https://github.com/asc-community/AngouriMath/issues/958): <c>d/dx x!</c> at 3 is
            /// <c>Gamma'(4) = 6 psi(4)</c>, about <c>7.5367</c>.
            /// https://github.com/asc-community/AngouriMath/issues/171
            /// </remarks>
            protected override Entity InnerDifferentiate(Variable variable)
                => this * MathS.Digamma(Argument + 1) * Argument.DerivativeOver(variable);
        }

#pragma warning disable IDE0054 // Use compound assignment
        partial record Derivativef
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Var == variable
                ? this with { Iterations = Iterations + 1 }
                : base.InnerDifferentiate(variable);
        }

        partial record PartialDerivativef
        {
            // Over a variable it is the derivative, so once more over the same variable is one
            // more iteration, as for Derivativef.
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Var == variable
                ? this with { Iterations = Iterations + 1 }
                : base.InnerDifferentiate(variable);
        }

        partial record Integralf
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Var == variable
                ? Range is var (from, to)
                  // https://math.stackexchange.com/a/139191/627798
                  ? to.DerivativeOver(variable) * Expression.Substitute(variable, to) -
                    from.DerivativeOver(variable) * Expression.Substitute(variable, from)
                  : Expression
                : base.InnerDifferentiate(variable);
        }
#pragma warning restore IDE0054 // Use compound assignment

        partial record SumOverSetf
        {
            /// <inheritdoc/>
            /// <remarks>
            /// Term by term, where the set does not depend on the variable: the derivative of a
            /// sum of finitely many terms is the sum of their derivatives, and a sum over a set
            /// that is not finite is not evaluated in the first place. The name the sum binds is
            /// not a free variable of it, so nothing varies with it.
            /// https://github.com/asc-community/AngouriMath/issues/1285
            /// </remarks>
            protected override Entity InnerDifferentiate(Variable variable) =>
                Var == variable ? Integer.Zero
                : Over.ContainsNode(variable) ? base.InnerDifferentiate(variable)
                : New(Expression.DerivativeOver(variable), Var, Over);
        }

        partial record ProductOverSetf
        {
            /// <inheritdoc/>
            /// <remarks>
            /// The product rule over finitely many factors, where the set does not depend on the
            /// variable: each factor differentiated in turn, times the product of the others,
            /// <c>sum(f'(m) product(f(n), n in S \ { m }), m in S)</c>. It holds where a factor is
            /// zero, which <c>product(f) sum(f'/f)</c> does not. Zero in the bound name.
            /// https://github.com/asc-community/AngouriMath/issues/2449
            /// </remarks>
            protected override Entity InnerDifferentiate(Variable variable)
            {
                if (Var == variable)
                    return Integer.Zero;
                if (Over.ContainsNode(variable) || Var is not Variable member)
                    return base.InnerDifferentiate(variable);
                var other = Variable.CreateUnique(this + variable, member.Name);
                var others = new ProductOverSetf(Expression.Substitute(member, other), other,
                    new Set.SetMinusf(Over, new Set.FiniteSet(member)));
                return new SumOverSetf(Expression.DerivativeOver(variable) * others, member, Over);
            }
        }

        partial record Limitf
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable) =>
                // TODO: What is a derivative of a limit?

                // See https://math.stackexchange.com/a/1048570/627798:
                // The derivative itself is a limit, so we can exchange limits if possible. -- Happypig375
                base.InnerDifferentiate(variable);
        }

        partial record Ref
        {
            // Along the real line of the variable, as the conjugate's: re is real-linear, so the
            // derivative of re(f) is re(f').
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero : new Ref(Argument.DerivativeOver(variable));
        }

        partial record Imf
        {
            // Along the real line of the variable: the derivative of im(f) is im(f').
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero : new Imf(Argument.DerivativeOver(variable));
        }

        partial record Conjugatef
        {
            // Along the real line of the variable, as the modulus's derivative is read below: the
            // difference quotient's step is real, so it commutes with the conjugate, and the
            // derivative of conjugate(f) is conjugate(f'). There is no complex derivative: the
            // conjugate is nowhere holomorphic.
            // https://github.com/asc-community/AngouriMath/issues/2145
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero : new Conjugatef(Argument.DerivativeOver(variable));
        }

        partial record Signumf
        {
            // sgn is flat either side of zero and has no derivative at zero, so the
            // derivative is 0 wherever it exists. Saying so with a condition is the same
            // stance Absf takes just below, whose derivative is likewise undefined at zero.
            //
            // Flat only for a real-valued argument. Off the real line sgn(z) is z / |z|, which
            // turns with z: sgn(2 + i * x) is (2 + i * x) / sqrt(4 + x^2), and nothing about
            // it is flat. Where the argument is not shown to be real the derivative is left
            // unevaluated rather than answered with the real-line formula.
            //
            // An argument real only where the bases of its roots are positive is flat there and
            // left unevaluated elsewhere, as a piecewise: sgn(sqrt(1 + x) + 1/2) is 0 where
            // 1 + x > 0. An antiderivative carrying such a sign could not be checked anywhere.
            // https://github.com/asc-community/AngouriMath/issues/1186
            //
            // Off 0, and only where the argument is continuous: sgn(floor(x) + x/2 - 1) goes from
            // -1 to 1 at 1, where its argument jumps from -1/2 to 1/2 and is not 0.
            // https://github.com/asc-community/AngouriMath/issues/2812
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero
                    : TreeAnalyzer.IsRealValued(Argument, variable)
                    ? Floorf.OrWhereItStaysPut(this, Argument, variable,
                        MayBeConstantIn(Argument, variable) && IdenticallyZero(Argument.DerivativeOver(variable), variable) is { } flat ? flat
                        : FlatOnItsPieces(this, Argument, variable, Flat(variable)))
                    : MayBeConstantIn(Argument, variable) && IdenticallyZero(Argument.DerivativeOver(variable), variable) is { } zero ? zero
                    : TreeAnalyzer.WhereRealValued(Argument, variable) is { } real
                    ? MathS.Piecewise(
                        (Flat(variable), real),
                        (MathS.Derivative(this, variable), Boolean.True))
                    : MathS.Derivative(this, variable);

            private Entity Flat(Variable variable)
                => Floorf.WhereContinuous(this, Argument, variable, Integer.Zero.Provided(Or(!Argument.EqualTo(Integer.Zero), WhereZeroAround(Argument, variable))));
        }

        partial record Absf
        {
            // |f|' = sgn(f) * f' is a fact about a real-valued f. For a complex one |f| is
            // sqrt(Re(f)^2 + Im(f)^2), which this library has no node to differentiate with:
            // |i / x| is 1 / |x|, whose derivative is -sgn(x) / x^2, where the formula gives
            // sgn(i / x) * (-i / x^2) = sgn(x) / x^2, the wrong sign -- and through l'Hopital's
            // rule the limit of (i / x) / |i / x| at +oo read as 1 where it is i.
            //
            // A numeric factor off the real line is taken out first, exactly, since |c * g| is
            // |c| * |g| on the whole plane: the derivative of |i * x| is that of |x|. Where the
            // argument is then not shown to be real the derivative is left unevaluated, and
            // where it is real only while the bases of its roots are positive, it is the
            // real-line rule there and unevaluated elsewhere, as the sign's is.
            // https://github.com/asc-community/AngouriMath/issues/1186
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
            {
                if (IsConstantIn(variable))
                    return Integer.Zero;
                var inner = Argument.DerivativeOver(variable);
                return MayBeConstantIn(Argument, variable) && IdenticallyZero(inner, variable) is { } zero ? zero
                    : TreeAnalyzer.TryTakeNumericModulusOut(Argument, out var withoutThePhase)
                    ? withoutThePhase.DerivativeOver(variable)
                    : TreeAnalyzer.IsRealValued(Argument, variable)
                    ? FlatOnItsPieces(this, Argument, variable, MathS.Signum(Argument).Provided(OffACorner(Argument, inner, variable)) * inner)
                    : TreeAnalyzer.WhereRealValued(Argument, variable) is { } real
                    ? MathS.Piecewise(
                        (MathS.Signum(Argument).Provided(!Argument.EqualTo(Integer.Zero))
                            * TreeAnalyzer.Assuming(real, () => Argument.DerivativeOver(variable)), real),
                        (MathS.Derivative(this, variable), Boolean.True))
                    : MathS.Derivative(this, variable);
            }
        }

        partial record Maxf
        {
            // Where both are real, max(u, v) is (u + v + |u - v|)/2, so its derivative is
            // (u' + v' + sgn(u - v)(u' - v'))/2 wherever the two differ, and there is none where
            // they cross: the corner |t| has at 0. A comparison says nothing off the real line, so
            // arguments not shown to be real are left unevaluated, as |f|' is. Without this the
            // derivative was always left as written, and Newton's method, which compiles it, could
            // not run on `max(x, 1) = 2 x`. https://github.com/asc-community/AngouriMath/issues/1603
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero
                    : TreeAnalyzer.IsRealValued(Left - Right, variable)
                    ? ((Left.DerivativeOver(variable) + Right.DerivativeOver(variable)
                        + MathS.Signum(Left - Right) * (Left.DerivativeOver(variable) - Right.DerivativeOver(variable))) / 2)
                        .Provided(OffACorner(Left - Right, Left.DerivativeOver(variable) - Right.DerivativeOver(variable), variable))
                    : MathS.Derivative(this, variable);
        }

        partial record Minf
        {
            // As max, with the sign of the difference the other way: min(u, v) is
            // (u + v - |u - v|)/2 where both are real.
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero
                    : TreeAnalyzer.IsRealValued(Left - Right, variable)
                    ? ((Left.DerivativeOver(variable) + Right.DerivativeOver(variable)
                        - MathS.Signum(Left - Right) * (Left.DerivativeOver(variable) - Right.DerivativeOver(variable))) / 2)
                        .Provided(OffACorner(Left - Right, Left.DerivativeOver(variable) - Right.DerivativeOver(variable), variable))
                    : MathS.Derivative(this, variable);
        }

        partial record Floorf
        {
            // Flat between consecutive integers and discontinuous at each of them, so the
            // derivative is 0 wherever it exists and nowhere at an integer argument. Saying
            // that with a condition is the stance Signumf and Absf take above; SymPy
            // instead leaves the derivative unevaluated, which says less, and this library
            // has Providedf to say more with.
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero
                    : OrWhereItStaysPut(this, Argument, variable, (MayBeConstantIn(Argument, variable) ? IdenticallyZero(Argument.DerivativeOver(variable), variable) : null) ?? FlatOnItsPieces(this, Argument, variable, WhereContinuous(this, Argument, variable, ZeroOffTheJumps(Argument, variable, AtAWhole, side: 1))));

            internal static Entity AtAWhole(Entity part) => part.In(MathS.Sets.Z);

            // `flat`, the derivative of a step or a sign off its own jumps, claimed only where its
            // argument is continuous: floor(x) + x/2 is 3/2 at 1, not on a jump, and 1/2 just below,
            // so floor(floor(x) + x/2) goes from 0 to 1 there. Left unevaluated where the argument
            // is not known to be continuous anywhere: iverson(x > 0) jumps at 0.
            // https://github.com/asc-community/AngouriMath/issues/2812
            internal static Entity WhereContinuous(Entity node, Entity argument, Variable variable, Entity flat)
            {
                var continuous = TreeAnalyzer.WhereContinuous(argument, variable);
                if (continuous == Boolean.True)
                    return flat;
                if (continuous == Boolean.False)
                    return MathS.Derivative(node, variable);
                return flat is Providedf(var zero, var offTheJumps) ? zero.Provided(continuous & offTheJumps) : flat.Provided(continuous);
            }

            // `zero`, the derivative of `node`, a step or the sign of a real argument, where it has
            // one; and where its argument jumps, the answer of its one-sided limits. A step takes
            // whole values, so where it has a limit on a side it is constant on that side, and it
            // is constant around the point, with derivative 0, where both limits are its value
            // there; where they differ it jumps and has none. floor(floor(x) / 3) stays 0 across 1,
            // where its argument jumps from 0 to 1/3, and sgn(floor(x)) stays 1 across 3. Where a
            // limit is not found the derivative is left unevaluated there. Not asked where the
            // argument is continuous, where `zero` says.
            // https://github.com/asc-community/AngouriMath/issues/2812
            internal static Entity OrWhereItStaysPut(Entity node, Entity argument, Variable variable, Entity zero)
            {
                if (zero == Integer.Zero || TreeAnalyzer.WhereContinuous(argument, variable) is var continuous && continuous == Boolean.True)
                    return zero;
                var near = Variable.CreateUnique(node, "t");
                var beside = node.Substitute(variable, near);
                var staysPut = Integer.Zero.Provided(new Limitf(beside, near, variable, ApproachFrom.Left).EqualTo(node)
                    & node.EqualTo(new Limitf(beside, near, variable, ApproachFrom.Right)));
                return continuous == Boolean.False || zero.AnyNode(n => n is Derivativef) ? staysPut
                    : MathS.Piecewise((zero, continuous), (staysPut, !continuous));
            }

            // Where floor, ceil or round of the argument has a derivative along the real line of
            // the variable: off the jumps, which `onAJump` says of a real part. This library takes
            // the three on each part of a complex number -- floor(0.99 + i) is i and floor(1 + i)
            // is 1 + i -- so they jump where either part crosses a jump, and asking whether the
            // whole argument is an integer excluded nothing off the real line: the derivative of
            // floor(x + i) was 0 at every real x. A part constant near the point never crosses
            // one there, even where it sits on one, and is not asked. Nor does floor jump where a
            // part is a whole number it stays at or above on both sides, nor ceil where it stays at
            // or below: `side` is +1 for floor, -1 for ceil and 0 for round, whose jumps are at the
            // halves. That is read of an imaginary part at 0, which is where arccos(x) and
            // sqrt(x) leave the real line: floor(x arccos(x)) is -4 on both sides of -1.
            // https://github.com/asc-community/AngouriMath/issues/2785
            internal static Entity ZeroOffTheJumps(Entity argument, Variable variable, System.Func<Entity, Entity> onAJump, int side)
            {
                if (TreeAnalyzer.IsRealValued(argument, variable))
                    return Integer.Zero.Provided(!onAJump(argument));
                if (TreeAnalyzer.TrySplitIntoParts(argument, variable, out var real, out var imaginary))
                {
                    // x Im(a) moves with x and stays 0 where a is real, so a symbol asks where each part stays put.
                    // https://github.com/asc-community/AngouriMath/issues/3136
                    var jumps = new[] { real, imaginary }.Select(part => Crossing(part, WhereItsCoefficientsAreZero(part), Boolean.False))
                        .Where(crossing => crossing != Boolean.False).ToList();
                    return jumps.Count is 0 ? Integer.Zero : Integer.Zero.Provided(!jumps.Aggregate((a, b) => a | b));
                }
                // Where the parts are not read, re and im are asked, except where a part is
                // constant: arccos(x) is real where x^2 < 1, and its imaginary part 0 is on a jump
                // there without crossing one. Which parts are constant is read off the argument and
                // off its simplified form, which reads sqrt(x + i)^2 as x + i, without the condition
                // it is provided on; the condition is written on the argument, so it has no value
                // where the argument has none.
                var simplified = argument.Simplify();
                if (simplified is Providedf { Expression: var definedPart })
                    simplified = definedPart;
                if (simplified.ContainsNode(variable) && TreeAnalyzer.IsRealValued(simplified, variable))
                    return Integer.Zero.Provided(!onAJump(argument));
                var (realConstant, imaginaryConstant) = TreeAnalyzer.WherePartsAreConstant(argument, variable);
                imaginaryConstant = Or(imaginaryConstant, TreeAnalyzer.WhereRealForRealSymbols(argument, variable));
                var imaginaryKeepsSide = side is 0 ? Boolean.False : TreeAnalyzer.WhereImaginaryPartKeepsSign(argument, variable, side);
                if (simplified != argument && simplified.ContainsNode(variable))
                {
                    var (r, i) = TreeAnalyzer.WherePartsAreConstant(simplified, variable);
                    (realConstant, imaginaryConstant) = (Or(realConstant, r), Or(imaginaryConstant, i));
                    if (side is not 0)
                        imaginaryKeepsSide = Or(imaginaryKeepsSide, TreeAnalyzer.WhereImaginaryPartKeepsSign(simplified, variable, side));
                }
                var crossings = new[] { Crossing(new Ref(argument), realConstant, Boolean.False), Crossing(new Imf(argument), imaginaryConstant, imaginaryKeepsSide) }
                    .Where(crossing => crossing != Boolean.False).ToList();
                return crossings.Count is 0 ? Integer.Zero : Integer.Zero.Provided(!crossings.Aggregate((a, b) => a | b));

                // The part on a jump, asked first so that the bound is not read off the line; at 0
                // a part that keeps to the side the step is flat on does not cross it.
                Entity Crossing(Entity part, Entity constant, Entity keepsSide)
                {
                    if (constant == Boolean.True)
                        return Boolean.False;
                    var crossing = constant == Boolean.False ? onAJump(part) : onAJump(part) & !constant;
                    return keepsSide == Boolean.False ? crossing
                        : crossing & !(keepsSide == Boolean.True ? part.EqualTo(Integer.Zero) : part.EqualTo(Integer.Zero) & keepsSide);
                }

                // c f(x) + d is constant where c = 0, which is asked of a c that is not a number.
                Entity WhereItsCoefficientsAreZero(Entity part)
                    => !part.ContainsNode(variable) ? Boolean.True : part switch
                    {
                        Sumf(var a, var b) => And(WhereItsCoefficientsAreZero(a), WhereItsCoefficientsAreZero(b)),
                        Minusf(var a, var b) => And(WhereItsCoefficientsAreZero(a), WhereItsCoefficientsAreZero(b)),
                        Mulf(var a, var b) => Or(IsZero(a), IsZero(b)),
                        Divf(var a, _) => IsZero(a),
                        _ => Boolean.False
                    };

                Entity IsZero(Entity factor)
                    => factor.ContainsNode(variable) ? (factor is Mulf or Divf ? WhereItsCoefficientsAreZero(factor) : Boolean.False)
                    : factor.Evaled is Number ? Boolean.False : factor.EqualTo(Integer.Zero);

                static Entity And(Entity a, Entity b)
                    => a == Boolean.False || b == Boolean.False ? Boolean.False
                    : a == Boolean.True || a == b ? b : b == Boolean.True ? a : a & b;

                static Entity Or(Entity a, Entity b)
                    => a == Boolean.True || b == Boolean.True ? Boolean.True
                    : a == Boolean.False ? b : b == Boolean.False || a == b ? a : a | b;
            }
        }

        partial record Ceilf
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero
                    : Floorf.OrWhereItStaysPut(this, Argument, variable, (MayBeConstantIn(Argument, variable) ? IdenticallyZero(Argument.DerivativeOver(variable), variable) : null) ?? FlatOnItsPieces(this, Argument, variable, Floorf.WhereContinuous(this, Argument, variable, Floorf.ZeroOffTheJumps(Argument, variable, Floorf.AtAWhole, side: -1))));
        }

        partial record Roundf
        {
            // Flat between the half-integers and discontinuous at each of them -- round
            // jumps where the argument is exactly a half, not where it is an integer.
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => IsConstantIn(variable) ? Integer.Zero
                    : Floorf.OrWhereItStaysPut(this, Argument, variable, (MayBeConstantIn(Argument, variable) ? IdenticallyZero(Argument.DerivativeOver(variable), variable) : null) ?? FlatOnItsPieces(this, Argument, variable, Floorf.WhereContinuous(this, Argument, variable, Floorf.ZeroOffTheJumps(Argument, variable, static part => (part - Rational.Create(1, 2)).In(MathS.Sets.Z), side: 0))));
        }

        partial record Providedf
        {
            // Differentiated with its condition known to hold, since the derivative is claimed
            // only there: under `x > 0`, sgn(x^(1/3) + 2) is flat, where for x < 0 the cube
            // root is complex and nothing about it is.
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => TreeAnalyzer.Assuming(Predicate, () => Expression.DerivativeOver(variable)).Provided(Predicate);
        }

        partial record Application
        {
            /// <inheritdoc/>
            protected override Entity InnerDifferentiate(Variable variable)
                => (Expression, Arguments) switch
                {
                    (Variable v, var args) when args.All(arg => arg.Nodes.Contains(variable) is false)
                        => 0,
                    // An argument that *is* the variable has nothing for the chain rule to do:
                    // its own derivative is one, so the term below would be
                    // MathS.Derivative(this, variable) -- this very node, inside its own
                    // expansion. A raw Derivativef is returned instead, which the caller reads
                    // as "no progress" and leaves alone.
                    //
                    // This used to ask whether the *only* argument is the variable
                    // (`Tail: LEmpty<Entity>`), and with two arguments the expansion below ran:
                    // d/dx apply(f, x, y) came back as derivative(apply(f, x, y), x) * 1 + ...,
                    // which is not a Derivativef but contains one, so InnerSimplify's
                    // "not Derivativef" test read it as progress and simplified its way back
                    // here. `apply(f, x, y).Differentiate("x")` overflowed the stack.
                    (Variable v, var args) when args.Any(arg => arg == variable)
                        => MathS.Derivative(this, variable),

                    // d/dx_i f(g_1(x_1, x_2, ..., x_n), g_2(x_1, x_2, ..., x_n), ..., g_n(x_1, x_2, ..., x_n))
                    // becomes
                    // df/d[g_1] * d[g_1] / dx_i + df/d[g_2] * d[g_2] / dx_i + ...
                    // where
                    // f is a short name for f(g_1(...), ...)
                    // g_1 is a short name for g_1(x_1, ...)
                    // etc.
                    //
                    (Variable v, var args) when args.Any(arg => arg.Nodes.Contains(variable))
                        => args.Select(
                            arg =>
                                MathS.Derivative(this, arg) * arg.Differentiate(variable)
                            ).Aggregate((Entity)0, (a, b) => a + b),
                    _ => base.InnerDifferentiate(variable)
                };
        }
    }
}