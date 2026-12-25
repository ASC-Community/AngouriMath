//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Transformations;
using HonkSharp.Laziness;
using PeterO.Numbers;

namespace AngouriMath
{
    internal static class EntityEvaluationExtension {
        /// <summary>Returns either <see cref="Entity.Evaled"/> or <see cref="Entity.InnerSimplified"/> based on <paramref name="isExact"/></summary>
        internal static Entity InnerSimplified(this Entity @this, bool isExact) => isExact ? @this.InnerSimplified : @this.Evaled;
    }

    partial record Entity
    {
        /// <summary>
        /// Returns the complete condition under which this expression is defined (has a valid value).
        /// This represents the mathematical "domain of definition" as a logical predicate.
        /// 
        /// For example:
        /// - For x/y: returns "y ≠ 0"
        /// - For sqrt(x) (over reals): returns "x ≥ 0"
        /// - For tan(x): returns "cos(x) ≠ 0" (or equivalently "x ≠ π/2 + πn")
        /// - For x + y: returns "true" (always defined)
        /// - For x/y + log(z): returns "y ≠ 0 and z > 0"
        /// 
        /// This combines the node's own definition condition (<see cref="IntrinsicCondition"/>) with all 
        /// its children's conditions using logical AND, propagating domain restrictions throughout the expression tree.
        /// 
        /// This is used by simplification patterns to preserve mathematical correctness by adding
        /// "provided" clauses when simplifications might hide singularities or undefined regions.
        /// For instance: (x-1)/(x-1) simplifies to "1 provided x ≠ 1", not just "1".
        /// </summary>
        /// <remarks>
        /// Mathematical concepts:
        /// - Domain of definition (the set where a function is defined)
        /// - Singularities and poles (points where a function is undefined)
        /// - Piecewise continuity (tracking where discontinuities occur)
        /// </remarks>
        public Entity DomainCondition => domainCondition.GetValue(static @this => (@this is Piecewise piecewise ? WhereTheCaseItTakesIsDefined(piecewise)
            : WhereTheConnectiveIsDecided(@this, static entity => entity.DomainCondition) is { } decided ? decided
            : ScopedToItsBinder(@this, @this.DirectChildren.Aggregate(@this.IntrinsicCondition, (accum, curr) =>
            (accum, curr.DomainCondition) switch {
                (Boolean(true), Boolean(true)) => Boolean.True,
                (var l, Boolean(true)) => l,
                (Boolean(true), var r) => r,
                (var l, var r) => l & r,
            }))), this).InnerSimplified;
        // What a condition simplifies to depends on the settings, as any evaluation does.
        // https://github.com/asc-community/AngouriMath/issues/2479
        private Convenience.SettingsDependent<Entity> domainCondition;

        /// <summary>
        /// Where a piecewise is defined: where some case's predicate holds, no earlier one does,
        /// and that case's expression is defined. An earlier predicate that has no value -- <c>i &lt; 0</c>,
        /// the complex numbers not being ordered -- is passed over, as
        /// <see cref="Piecewise"/>'s simplification passes over it.
        /// </summary>
        /// <remarks>
        /// The domain condition of every child, conjoined, asked each predicate to be defined, and
        /// <c>c &lt; 0</c> is defined only where <c>c</c> is real: <c>piecewise(1 provided not i in RR, 2 provided i &lt; 0)</c>
        /// is 1 and its domain condition was false, and an antiderivative with an arm for each sign of
        /// a discriminant and one for its not being real held nowhere when the discriminant was not.
        /// https://github.com/asc-community/AngouriMath/issues/1817
        /// </remarks>
        private static Entity WhereTheCaseItTakesIsDefined(Piecewise piecewise)
            => WhereTheCaseItTakesIsDefined(piecewise, static entity => entity.DomainCondition);

        /// <summary>
        /// As above, with <paramref name="conditionOf"/> for where a predicate and a case's expression are defined:
        /// <see cref="DomainCondition"/>, or <see cref="DomainConditionIn(Domain)"/> under a reading.
        /// </summary>
        private static Entity WhereTheCaseItTakesIsDefined(Piecewise piecewise, System.Func<Entity, Entity> conditionOf)
        {
            Entity defined = Boolean.False;
            Entity noEarlierCase = Boolean.True;
            foreach (var @case in piecewise.Cases)
            {
                // Never taken, and passed over by the cases after it.
                if (@case.Predicate.Evaled is var decided && (decided.IsNaN || decided == Boolean.False))
                    continue;
                var predicateDomain = conditionOf(@case.Predicate);
                defined |= @case.Predicate & conditionOf(@case.Expression) & noEarlierCase;
                noEarlierCase &= predicateDomain == Boolean.True ? !@case.Predicate : !@case.Predicate | !predicateDomain;
            }
            return defined;
        }

        /// <summary>
        /// Where a connective of two statements has a truth value, with <paramref name="conditionOf"/>
        /// for where each operand has one, or <see langword="null"/> where <paramref name="expr"/> is
        /// not <c>and</c>, <c>or</c> or <c>implies</c>.
        /// </summary>
        /// <remarks>
        /// Each is decided by one operand where that operand settles it, as the evaluator decides it:
        /// <c>true or a</c> is true, <c>false and a</c> false and <c>false implies a</c> true where
        /// <c>a</c> has no value. Conjoined, the operands' conditions asked both to have one, so
        /// <c>y = 0 or arg(y) &lt;= 1</c>, which is true at <c>y = 0</c>, read as having no value
        /// there, <c>arg(0)</c> having none. That is the condition the inversion of a square root
        /// writes, <c>x = t^2</c> where <c>t = 0</c> or <c>arg(t)</c> is in <c>(-pi/2; pi/2]</c>, and
        /// over the reals a root at <c>t = 0</c> was dropped as outside the equation's domain:
        /// <c>sqrt(x) + y = 2</c>, <c>2^(x + y) = 4</c> lost <c>(0, 2)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3002
        /// </remarks>
        private static Entity? WhereTheConnectiveIsDecided(Entity expr, System.Func<Entity, Entity> conditionOf)
        {
            // Each operand, and the statement whose holding of it settles the connective.
            Entity left, right, leftSettles, rightSettles;
            switch (expr)
            {
                case Orf(var l, var r): (left, right, leftSettles, rightSettles) = (l, r, l, r); break;
                case Andf(var l, var r): (left, right, leftSettles, rightSettles) = (l, r, Not(l), Not(r)); break;
                case Impliesf(var l, var r): (left, right, leftSettles, rightSettles) = (l, r, Not(l), r); break;
                default: return null;
            }
            var (leftDefined, rightDefined) = (conditionOf(left), conditionOf(right));
            if (leftDefined is Boolean(true) && rightDefined is Boolean(true))
                return Boolean.True;
            // (dL and dR) or (dL and sL) or (dR and sR), written as a conjunction, one conjunct
            // for each of dL's and dR's: (dL or dR and sR) and (dR or dL and sL), each distributed.
            // So a requirement that one side settles nothing about is still a conjunct of its own,
            // which is what a binder's scoping reads.
            Entity result = Boolean.True;
            foreach (var (defined, otherDefined, otherSettles) in new[] { (leftDefined, rightDefined, rightSettles), (rightDefined, leftDefined, leftSettles) })
            {
                var orSettled = otherDefined is Boolean(true) ? otherSettles : otherDefined & otherSettles;
                foreach (var conjunct in Conjuncts(defined))
                    // Not where the conjunct is the other side's settling denied, as arg(y)'s not y = 0
                    // is in y = 0 or arg(y) <= 1: one of the two holds wherever both have a value.
                    if (conjunct is not Boolean(true) && conjunct != Not(orSettled) && Not(conjunct) != orSettled)
                    {
                        var either = conjunct == orSettled ? conjunct : conjunct | orSettled;
                        result = result is Boolean(true) ? either : result & either;
                    }
            }
            return result.InnerSimplified;

            static Entity Not(Entity statement) => statement is Notf(var denied) ? denied : !statement;
        }

        /// <summary>
        /// <paramref name="condition"/> with each conjunct that mentions a name
        /// <paramref name="binder"/> binds read the way the binder reads it: required at every
        /// value the name ranges over. What a sum's body says about its index is a condition
        /// inside the sum, and outside the sum that name is free, or another expression's.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>0 * f</c> keeps the condition <c>f</c> is defined under, so the product rule carried
        /// <c>not x - w = 0</c> out of <c>sum(ln(x - w), w in { w : w^3 + w + 1 = 0 })</c> with
        /// <c>w</c> free in it, and the derivative could not be evaluated. Leaving the conjunct out
        /// would have made <c>0 * sum(1/(k - x), k, 1, n)</c> a plain 0 at <c>x = 1</c>, where the
        /// sum has no value.
        /// </para>
        /// <para>
        /// Over the roots of a polynomial <c>p</c> with rational coefficients, "<c>q(w) != 0</c> at
        /// every root" is <c>Res_w(p, q) != 0</c>, which mentions the other names alone -- here
        /// <c>not x^3 + x + 1 = 0</c>, where the logarithms are singular -- since <c>p</c>'s leading
        /// coefficient is a number that is not zero. A finite range of numbers is the conjunction
        /// over it. Anything else is kept as <c>forall</c> over the range: the set, the whole
        /// numbers from the lower bound to the upper, the interval between a definite integral's
        /// limits, the index set of an indexed union or intersection. A set builder admits the
        /// members its predicate is defined at, so its own condition on its name is part of whom it
        /// admits rather than of where the set is defined; a lambda's condition on its parameter is
        /// where the function it denotes is defined, and both are dropped. A limit does not need its
        /// body defined throughout anything, and its condition on its name is dropped too.
        /// https://github.com/asc-community/AngouriMath/issues/1632
        /// https://github.com/asc-community/AngouriMath/issues/2458
        /// </para>
        /// <para>
        /// For a definite integral this is sufficient for a value and not necessary: an integral
        /// whose integrand is undefined only at a point it still converges past, <c>ln(t)</c> over
        /// <c>[0; 1]</c>, is read as undefined here. That is the direction in which nothing is given
        /// a value it does not have, and a pointwise condition cannot tell a convergent improper
        /// integral from a divergent one. The integral itself, where it is worked out, is not
        /// affected: the derivative of <c>2 integral(x ln(t), t, 0, 1)</c> is -2.
        /// </para>
        /// </remarks>
        private static Entity ScopedToItsBinder(Entity binder, Entity condition)
        {
            if (condition is Boolean)
                return condition;
            (Entity Name, Entity? Range)? scope = binder switch
            {
                SumOverSetf(_, var name, var over) => (name, over),
                ProductOverSetf(_, var name, var over) => (name, over),
                Maximumf(_, var name, var over) => (name, over),
                Minimumf(_, var name, var over) => (name, over),
                Argmaxf(_, var name, var over) => (name, over),
                Argminf(_, var name, var over) => (name, over),
                Quantifier quantifier => (quantifier.Var, quantifier.Over),
                Set.IndexedSetOperation indexed => (indexed.Var, indexed.Over),
                Summationf(_, var index, var from, var to) => (index, WholeNumbersBetween(index, from, to)),
                Productf(_, var index, var from, var to) => (index, WholeNumbersBetween(index, from, to)),
                Integralf { Range: { } limits } integral => (integral.Var, Between(integral.Var, limits.from, limits.to)),
                // The condition is of the child the set builder publishes, in which its name is
                // renamed: that placeholder is the name the conjuncts mention.
                Set.ConditionalSet set => (set.Placeholder, null),
                // A lambda, like a set builder, binds its parameter over no range: a condition on
                // the parameter is where the function is defined, not where the lambda is.
                Lambda(var parameter, _) => (parameter, null),
                // Nor does a limit need its body defined anywhere in particular, and a condition
                // on the name it binds means nothing outside it.
                // https://github.com/asc-community/AngouriMath/issues/2812
                Limitf { Var: var name } => (name, null),
                _ => null
            };
            if (scope is not var (bound, range))
                return condition;
            var names = bound.VarsAndConsts;
            Entity kept = Boolean.True;
            foreach (var conjunct in Conjuncts(condition))
            {
                var scoped = !conjunct.FreeVariables.Any(names.Contains) ? conjunct
                    : range is null ? WithoutTheName(conjunct, names)
                    : OverTheRange(conjunct, bound, range);
                if (scoped is not null)
                    kept = kept is Boolean(true) ? scoped : kept & scoped;
            }
            return kept;
        }

        /// <summary>
        /// Of a disjunction, its disjuncts that do not mention <paramref name="names"/>, which hold
        /// it whatever the bound name is; <see langword="null"/> where there are none.
        /// </summary>
        /// <remarks>
        /// <c>{ w in ZZ : 1/w > a }</c> is defined where <c>a in RR or not w in ZZ</c>, since its
        /// predicate is false, and so has a value, where <c>w</c> is not whole: that is a condition on
        /// <c>a</c> at every whole <c>w</c>, and <c>a in RR</c> is what says so.
        /// https://github.com/asc-community/AngouriMath/issues/3002
        /// </remarks>
        private static Entity? WithoutTheName(Entity conjunct, IReadOnlyCollection<Variable> names)
        {
            if (conjunct is not Orf)
                return null;
            static IEnumerable<Entity> Disjuncts(Entity condition)
                => condition is Orf(var left, var right) ? Disjuncts(left).Concat(Disjuncts(right)) : new[] { condition };
            return Disjuncts(conjunct).Where(disjunct => !disjunct.FreeVariables.Any(names.Contains))
                .Aggregate((Entity?)null, (all, one) => all is null ? one : all | one);
        }

        /// <summary>
        /// The segment between <paramref name="from"/> and <paramref name="to"/> in either order:
        /// an integral from 1 to 0 ranges over [0; 1], where <c>[1; 0]</c> is empty and would make
        /// any condition over it true. Two numbers are put in order; otherwise it is written as the
        /// set of values between the two, since <c>[a; b] \/ [b; a]</c> simplifies to <c>{ b }</c>.
        /// </summary>
        private static Entity Between(Entity name, Entity from, Entity to)
        {
            if (from is Number.Real low && to is Number.Real high)
                return low <= high ? MathS.Interval(low, high) : MathS.Interval(high, low);
            return new Set.ConditionalSet(name, (from <= name) & (name <= to) | (to <= name) & (name <= from));
        }

        /// <summary>The whole numbers from <paramref name="from"/> to <paramref name="to"/>, listed where there are a few of them.</summary>
        private static Entity WholeNumbersBetween(Entity index, Entity from, Entity to)
        {
            if (from is Number.Integer low && to is Number.Integer high
                && high.EInteger.Subtract(low.EInteger).CompareTo(16) < 0)
            {
                var members = new List<Entity>();
                for (var k = low.EInteger; k.CompareTo(high.EInteger) <= 0; k = k.Add(1))
                    members.Add(Number.Integer.Create(k));
                return new Set.FiniteSet(members);
            }
            return new Set.ConditionalSet(index, index.In(MathS.Sets.Z) & (from <= index) & (index <= to));
        }

        /// <summary><paramref name="conjunct"/> required at every value <paramref name="bound"/> takes in <paramref name="range"/>.</summary>
        private static Entity OverTheRange(Entity conjunct, Entity bound, Entity range)
        {
            if (bound is Variable name)
            {
                if (range is Set.ConditionalSet { Var: Variable root, Predicate: Equalsf(var left, var right) }
                    && AtEveryRoot(conjunct, name, (left - right).Substitute(root, name)) is { } exact)
                    return exact;
                if (range is Set.FiniteSet finite)
                {
                    Entity each = Boolean.True;
                    foreach (var member in finite.Elements)
                    {
                        var at = conjunct.Substitute(name, member);
                        each = each is Boolean(true) ? at : each & at;
                    }
                    return each;
                }
            }
            return new Forallf(bound, range, conjunct);
        }

        /// <summary>
        /// <c>not Res_w(p, q) = 0</c> for a conjunct <c>not g = h</c> whose <c>q = g - h</c> is a
        /// polynomial in <paramref name="name"/>: true exactly where <c>q</c> is not zero at any
        /// root of <paramref name="polynomial"/>, whose coefficients must be rational. Null for any
        /// other conjunct or polynomial.
        /// </summary>
        private static Entity? AtEveryRoot(Entity conjunct, Variable name, Entity polynomial)
        {
            if (conjunct is not Notf(Equalsf(var g, var h))
                || Functions.SumOverSet.SquareFreeParts(polynomial, name) is not { } parts
                || !Functions.TreeAnalyzer.TryGetPolynomial(g - h, name, out var terms))
                return null;
            // The roots once each: the product of the square-free parts.
            var p = Functions.IntegerPolynomial.Create(new[] { EInteger.One });
            foreach (var part in parts)
                if (p.Multiply(part.Factor) is { } product)
                    p = product;
                else
                    return null;
            var n = p.Degree;
            var m = 0;
            foreach (var power in terms.Keys)
            {
                if (power.Sign < 0 || !power.CanFitInInt32())
                    return null;
                m = System.Math.Max(m, power.ToInt32Unchecked());
            }
            if (m == 0 || n < 1)
                return null;
            Entity Q(int power) => terms.TryGetValue(EInteger.FromInt32(power), out var c) ? c : Number.Integer.Zero;
            Entity P(int power) => Number.Integer.Create(p[power]);
            Entity resultant;
            if (m == 1)
            {
                // a^n p(-b/a), written without dividing by a: sum of p_k (-b)^k a^(n - k). The
                // zeroth and first powers are written as themselves, since a power 0 of a base
                // that might be zero is 1 only where it is not, and that condition is not this one.
                var (a, b) = (Q(1), Q(0));
                static Entity Power(Entity @base, int exponent)
                    => exponent == 0 ? Number.Integer.One : exponent == 1 ? @base : MathS.Pow(@base, exponent);
                resultant = Number.Integer.Zero;
                for (var k = 0; k <= n; k++)
                    resultant += P(k) * Power(-b, k) * Power(a, n - k);
            }
            else
            {
                // Past a linear, only with rational coefficients, where the resultant is a number
                // and only whether it is zero matters: the Sylvester matrix in whole numbers, its
                // determinant by Bareiss's elimination. A symbolic q of higher degree is left to
                // forall. The determinant of a matrix of entities would reach GenericTensor, whose
                // operations native AOT cannot compile, from a property every node has.
                var denominators = EInteger.One;
                var rational = new ERational[m + 1];
                for (var power = 0; power <= m; power++)
                {
                    if (Q(power).Evaled is not Number.Rational coefficient)
                        return null;
                    rational[power] = coefficient.ERational;
                    denominators = denominators.Divide(denominators.GreatestCommonDivisor(rational[power].Denominator)).Multiply(rational[power].Denominator);
                }
                var size = n + m;
                var sylvester = new EInteger[size, size];
                for (var row = 0; row < size; row++)
                    for (var column = 0; column < size; column++)
                    {
                        sylvester[row, column] = EInteger.Zero;
                        if (row < m && column - row >= 0 && column - row <= n)
                            sylvester[row, column] = p[n - (column - row)];
                        else if (row >= m && column - (row - m) >= 0 && column - (row - m) <= m)
                        {
                            var q = rational[m - (column - (row - m))];
                            sylvester[row, column] = q.Numerator.Multiply(denominators.Divide(q.Denominator));
                        }
                    }
                return WholeNumberDeterminant(sylvester).IsZero ? Boolean.False : Boolean.True;
            }
            return !resultant.Equalizes(Number.Integer.Zero);
        }

        /// <summary>The determinant of a square matrix of whole numbers, by Bareiss's fraction-free elimination.</summary>
        private static EInteger WholeNumberDeterminant(EInteger[,] matrix)
        {
            var size = matrix.GetLength(0);
            var a = (EInteger[,])matrix.Clone();
            var negated = false;
            var previous = EInteger.One;
            for (var k = 0; k < size - 1; k++)
            {
                if (a[k, k].IsZero)
                {
                    var swap = -1;
                    for (var i = k + 1; i < size && swap < 0; i++)
                        if (!a[i, k].IsZero)
                            swap = i;
                    if (swap < 0)
                        return EInteger.Zero;
                    for (var j = 0; j < size; j++)
                        (a[k, j], a[swap, j]) = (a[swap, j], a[k, j]);
                    negated = !negated;
                }
                for (var i = k + 1; i < size; i++)
                    for (var j = k + 1; j < size; j++)
                        a[i, j] = a[i, j].Multiply(a[k, k]).Subtract(a[i, k].Multiply(a[k, j])).Divide(previous);
                previous = a[k, k];
            }
            return negated ? a[size - 1, size - 1].Negate() : a[size - 1, size - 1];
        }

        private static IEnumerable<Entity> Conjuncts(Entity condition)
        {
            if (condition is Andf(var left, var right))
            {
                foreach (var conjunct in Conjuncts(left))
                    yield return conjunct;
                foreach (var conjunct in Conjuncts(right))
                    yield return conjunct;
            }
            else
                yield return condition;
        }
        
        /// <summary>
        /// Returns the intrinsic condition under which this specific operation is defined, 
        /// not including conditions from child expressions.
        /// 
        /// This represents the inherent domain restrictions of the operation itself.
        /// For example:
        /// - For division (x/y): returns "y ≠ 0" (the divisor must be non-zero)
        /// - For power (x^y): returns conditions for 0^0, 0^negative, etc.
        /// - For logarithm log(b, x): returns "b > 0 and b ≠ 1 and x > 0"
        /// - For addition (x + y): returns Boolean.True (no restrictions)
        /// - For tan(x): returns "cos(x) ≠ 0"
        /// 
        /// Child expression conditions are handled separately by the <see cref="DomainCondition"/> property.
        /// </summary>
        /// <remarks>
        /// This corresponds to the mathematical concept of a function's "natural domain" -
        /// the largest set of inputs for which the function's formula makes sense,
        /// independent of any restrictions on the input variables themselves.
        /// </remarks>
        private protected abstract Entity IntrinsicCondition { get; }

        /// <summary>
        /// The same as <see cref="DomainCondition"/>, but read in <paramref name="reading"/>
        /// rather than in whatever codomain each node happens to carry.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>The reading is a parameter of the question, not a property of the expression</b> —
        /// which is what <c>continuous_domain(f, x, S.Reals)</c> and
        /// <c>FunctionDomain[f, x, dom]</c> are in the two systems this was measured against, and
        /// what <a href="https://github.com/asc-community/AngouriMath/issues/721">#721</a> asks
        /// for. <c>arcsin</c> is defined on <c>|x| &lt;= 1</c> over the reals and everywhere over
        /// the complex plane; neither is *the* domain of <c>arcsin</c>, and an expression that
        /// answers only one of them cannot be asked the other.
        /// </para>
        /// <para>
        /// The per-node <see cref="Codomain"/> already selects between the two, and every node
        /// that has two answers already writes them both. What it could not do is answer for a
        /// <i>tree</i>: <c>WithCodomain</c> replaces the root's reading and leaves every child on
        /// its own, so <c>(arcsin(x) + arcsin(y)).WithCodomain(Real).DomainCondition</c> is
        /// <c>True</c> — the sum has no condition of its own and the two arcsines were never
        /// asked. Asking for the real reading and being given the complex one underneath is
        /// exactly the drift that issue is about.
        /// </para>
        /// <para>
        /// The reading is applied where a node's codomain is <b>wider</b> than it and nowhere
        /// else, so a variable declared over <c>ZZ</c> is not widened to <c>RR</c> by being asked
        /// a question about the reals.
        /// </para>
        /// </remarks>
        public Entity DomainConditionIn(Domain reading) => DomainConditionWithoutLogarithms(reading, null);

        /// <summary>
        /// <see cref="DomainConditionIn"/>, without what each logarithm with <paramref name="logarithmsOf"/> in it, if that is
        /// given, requires of its own base and antilogarithm. What the nodes inside and around the logarithm require is
        /// kept, with the logarithm as written: of <c>sqrt(5 - ln(sqrt(x)))</c>, <c>x &gt;= 0</c> and <c>5 - ln(sqrt(x)) &gt;= 0</c>.
        /// </summary>
        internal Entity DomainConditionWithoutLogarithms(Domain reading, Variable? logarithmsOf)
        {
            // A piecewise is defined where the case it takes is, as DomainCondition reads it, and not where every case
            // is: tan(piecewise(pi / x provided x > 0, x / 2)) is 0 at 0, and its condition over the reals asked the
            // first case to be defined there. https://github.com/asc-community/AngouriMath/issues/2256
            if (this is Piecewise piecewise)
                return WhereTheCaseItTakesIsDefined(piecewise, entity => entity.DomainConditionWithoutLogarithms(reading, logarithmsOf)).InnerSimplified;
            if (WhereTheConnectiveIsDecided(this, entity => entity.DomainConditionWithoutLogarithms(reading, logarithmsOf)) is { } decided)
                return decided;
            var read = Codomain > reading ? WithCodomain(reading) : this;
            var condition = logarithmsOf is not null && this is Logf && ContainsNode(logarithmsOf)
                ? Boolean.True : read.IntrinsicCondition;
            foreach (var child in DirectChildren)
                condition = (condition, child.DomainConditionWithoutLogarithms(reading, logarithmsOf)) switch
                {
                    (Boolean(true), Boolean(true)) => Boolean.True,
                    (var left, Boolean(true)) => left,
                    (Boolean(true), var right) => right,
                    (var left, var right) => left & right,
                };
            return condition.InnerSimplified;
        }

        /// <summary>
        /// This should NOT be called inside itself
        /// </summary>
        protected abstract Entity InnerSimplify(bool isExact);

        private Entity InnerSimplifyWithCheck(bool isExact)
        {
            // The values past the decimals' range are counted for this node alone: a child's are its own, and the
            // child answered for them already. https://github.com/asc-community/AngouriMath/issues/2851
            var (outer, outerSize) = (Number.Real.ValuesPastTheRange, Number.Real.SizePastTheRange);
            Number.Real.ValuesPastTheRange = 0;
            Entity innerSimplified;
            int pastTheRange;
            double size;
            try
            {
                innerSimplified = (isExact ? null : ValueAtItsArgumentsUnrounded()) ?? InnerSimplify(isExact);
                (pastTheRange, size) = (Number.Real.ValuesPastTheRange, Number.Real.SizePastTheRange);
            }
            finally
            {
                (Number.Real.ValuesPastTheRange, Number.Real.SizePastTheRange) = (outer, outerSize);
            }
            if (!isExact)
                innerSimplified = ReadPastTheRange(innerSimplified, pastTheRange, size);
            // A piecewise has the value of the case it takes and of no other, so a NaN in a case it may not take
            // says nothing of it: piecewise(NaN provided y > 0, y) is y wherever y <= 0. Piecewise.InnerSimplify
            // answers NaN where the case taken is NaN, or every case is.
            // https://github.com/asc-community/AngouriMath/issues/2828
            if (innerSimplified is not Piecewise && innerSimplified.DirectChildren.Any(c => c == MathS.NaN))
                return MathS.NaN;
            if (DomainsFunctional.FitsDomainOrNonNumeric(innerSimplified, Codomain))
                return innerSimplified;
            else
                return MathS.NaN;
        }

        /// <summary>
        /// This node's value, <paramref name="evaluated"/>, as read where the decimals' exponent range, ten to the plus or
        /// minus a hundred thousand by default, was left. A nonzero value past it is flushed to a zero and a finite one
        /// saturated onto an infinity, and a function of one read it as the zero or the infinity:
        /// <c>arccotan(-exp(-3*10^5))</c> was <c>pi/2</c>, the arccotangent of 0, where it is <c>-pi/2</c>, and
        /// <c>ln(exp(e^20))</c> was <c>+oo</c> where it is <c>e^20</c>. Such a value is marked here: a zero, with the
        /// direction the flush kept where it kept one, an infinity, or a value with a part past the range, as
        /// <c>1 + exp(-10^6) i</c> is <c>1</c> but for an imaginary part. The marked value is still this node's value, as
        /// it was; what reads it is asked at the numbers it stands for (<see cref="ReadNearTheMarkedValues"/>), or left as
        /// written, which is no answer and not a wrong one. An infinity is marked where the node is infinite at arguments
        /// a little away from its own too, as <c>exp(e^20)</c> is; where it is finite there, as <c>ln</c> is at <c>10^-30</c>,
        /// the infinity is a pole's and is kept.
        /// https://github.com/asc-community/AngouriMath/issues/2851
        /// To be removed with the decimals' range for v3:
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        private Entity ReadPastTheRange(Entity evaluated, int rangeLeft, double size)
        {
            if (askingForAPole || limitsBeingTaken > 0 || evaluated is not (Number.Complex or Boolean) && this is not Statement)
                return evaluated;
            // Nothing to read where nothing was marked, no value left the range and the value is not infinite: the
            // children are not even listed, which allocates for a fresh node.
            if (!anyMarked && rangeLeft == 0 && !(evaluated is Number.Complex number && HasAnInfinitePart(number)))
                return evaluated;
            var children = DirectChildren;
            // Only the values this node read: a child it did not evaluate, the body of a binder, is not evaluated for this.
            // But an infinite value of an arithmetic node is asked of its operands, which a difference of two powers of e
            // takes without evaluating (https://github.com/asc-community/AngouriMath/issues/2074): e^230261 - 1 is +oo
            // because e^230261 is past the range.
            var operandsAsked = this is Sumf or Minusf or Mulf or Divf && evaluated is Number.Complex infinite && HasAnInfinitePart(infinite);
            List<int>? marked = null;
            // (Evaluated first: the operand's evaluation is what marks a value.)
            if (operandsAsked || anyMarked)
                for (var i = 0; i < children.Count; i++)
                    if ((operandsAsked ? children[i].Evaled : ValueRead(children[i])) is Number.Complex read && MarkOf(read) is not null)
                        (marked ??= new()).Add(i);
            // A sum or a difference of powers of e is evaluated from their exponents, which the powers are not evaluated
            // for: in sinh(-exp(-345388)), (e^x - e^(-x)) / 2, the marked value is x, and sinh was 0 where it is negative.
            // Where it is a zero or an infinity, the marked values below it that were read are moved instead.
            if (marked is null && anyMarked && this is Sumf or Minusf && evaluated is Number.Complex extreme && IsZeroOrInfinite(extreme))
            {
                var below = new List<Entity>();
                foreach (var node in Nodes)
                    if (!ReferenceEquals(node, this) && ValueRead(node) is Number.Complex read && MarkOf(read) is not null
                        && !below.Any(other => other.Nodes.Any(n => ReferenceEquals(n, node))))
                        below.Add(node);
                if (below.Count > 0)
                {
                    children = below;
                    marked = Enumerable.Range(0, below.Count).ToList();
                }
            }
            // An operand that is an infinity as written decides the value as it did: a limit's sides are taken at +oo, and
            // ln(1 - 1/+oo - 1) / ln(ln(1 - 1/+oo)), read beside a marked denominator, was +oo where it is NaN, and the
            // limit of ln(x - 1) / ln(ln(x)) at 1 was +oo.
            if (marked is not null && OfAnInfinity(children))
                return evaluated;
            if (marked is not null)
                return evaluated switch
                {
                    Number.Complex value when ReadNearTheMarkedValues(children, marked, value) is { } nearValue => nearValue,
                    Boolean or Statement when this is Statement && StatementNearTheMarkedValues(children, marked) is { } truth => truth,
                    _ => AsWrittenOrMonotone()
                };
            if (evaluated is not Number.Complex result)
                return evaluated;
            // A zero or an infinity made where the range was left, by an underflow or by a power of e decided past it.
            // Its size is known where it is a power of e, which decided it from the exponent; and its sign where the flush
            // kept one, but not for a sum or a difference, which may take the sign of a flushed power of e as it is:
            // e^(-2*10^6) - e^(-10^6) is e^(-10^6) (e^(-10^6) - 1), and its sign was the power's, positive.
            // But not of an infinity that is one: 1 / +oo is 0, which PeterO writes at the least exponent as it writes a
            // flushed value, and a limit read it as such, so that 0^0 at it was no NaN and limit(x^x, x, 0) was NaN.
            if (rangeLeft != 0 && IsZeroOrInfinite(result) && !result.IsNaN && !OfAnInfinity(children))
                return MarkedPastTheRange(result, result is Number.Real && !HasAnInfinitePart(result) && this is not (Sumf or Minusf)
                    ? (rangeLeft & (Number.Real.FlushedPositive | Number.Real.FlushedNegative)) switch
                    {
                        Number.Real.FlushedPositive => Number.Integer.One,
                        Number.Real.FlushedNegative => Number.Integer.MinusOne,
                        _ => null
                    }
                    : null,
                    this is Powf && result is Number.Real && (rangeLeft & Number.Real.SizeRecorded) != 0 && !double.IsNaN(size) ? size : null);
            if (HasAnInfinitePart(result) && IsInfiniteAwayFromItsArguments(children))
                return MarkedPastTheRange(result);
            return evaluated;
        }

        /// <summary>
        /// The marked children's values replaced by the numbers they stand for, one set at a time: a marked zero, or a
        /// value with a part past the range, moved by <c>10^-200</c>, <c>10^-250</c> and <c>10^-300</c> in the direction
        /// the mark kept, or in each of four where one of them kept none; a marked real infinity by <c>10^200</c>,
        /// <c>10^250</c> and <c>10^300</c> with its sign. Three moves to a direction, one after another. The moves are
        /// smaller than any other operand this node read, by those factors, or larger: <c>10^-200</c> beside
        /// <c>exp(-100000.5)</c> is no number near 0, and <c>exp(-100000.5) &gt; exp(-300002.5)</c> was false. Returned
        /// with the decimal logarithm of that scale. Null where a mark is not of these, or the moves would leave the range.
        /// </summary>
        private (Entity[] Nodes, double Offset)? NearTheMarkedValues(IReadOnlyList<Entity> children, List<int> marked)
        {
            var directionsKnown = true;
            foreach (var i in marked)
                if (ValueRead(children[i]) is not Number.Complex value || MarkOf(value) is not { } mark)
                    return null;
                else if (mark.Unit is null && !HasAnInfinitePart(value))
                    directionsKnown = false;
            var count = moves * (directionsKnown ? 1 : directions.Length);
            // The scale: the least part of another operand below 1 for marks toward 0, the greatest above 1 for infinities.
            var towardZeroMarks = ValueRead(children[marked[0]]) is Number.Complex firstMark && !HasAnInfinitePart(firstMark);
            var offset = 0.0;
            foreach (var other in DirectChildren)
            {
                if (marked.Exists(i => ReferenceEquals(children[i], other)) || ValueRead(other) is not Number.Complex number
                    || MarkOf(number) is not null || !Number.PartsAreFinite(number))
                    continue;
                foreach (var part in new[] { number.RealPart.EDecimal, number.ImaginaryPart.EDecimal })
                    if (!part.IsZero && Log10Of(part.Abs()) is var size && (towardZeroMarks ? size < offset : size > offset))
                        offset = size;
            }
            offset = towardZeroMarks ? System.Math.Floor(offset) : System.Math.Ceiling(offset);
            if (System.Math.Abs(offset) + 300 > beyondTheRange)
                return null;
            var shift = EDecimal.FromInt32(1).ScaleByPowerOfTen((int)offset);
            var lists = new Number.Complex[marked.Count][];
            for (var m = 0; m < marked.Count; m++)
            {
                var value = (Number.Complex)ValueRead(children[marked[m]])!;
                var mark = MarkOf(value)!;
                var points = new Number.Complex[count];
                if (HasAnInfinitePart(value))
                {
                    if (value is not Number.Real { EDecimal: var infinity })
                        return null;
                    for (var k = 0; k < count; k++)
                    {
                        var point = (Number.Complex)(awayFromZero[k % moves] * Number.Real.CreateWithoutDowncasting(shift));
                        points[k] = infinity.IsNegative ? -point : point;
                    }
                }
                else
                    for (var k = 0; k < count; k++)
                        points[k] = (Number.Complex)(value + (mark.Unit ?? directions[k / moves]) * towardZero[k % moves] * Number.Real.CreateWithoutDowncasting(shift));
                lists[m] = points;
            }
            var nodes = new Entity[count];
            for (var k = 0; k < count; k++)
            {
                var at = k;
                nodes[k] = WithNodesReplaced(marked.ConvertAll(i => children[i]), m => lists[m][at]);
            }
            return (nodes, offset);
        }

        /// <summary>
        /// This node with each of <paramref name="replaced"/>, nodes of it, replaced by the number <paramref name="by"/> gives
        /// for its place among them; the largest first, and one after another. A node may be in another of them too, as the
        /// <c>e</c> of <c>ln(0^ln(5))</c> is, the logarithm's base and a node of its antilogarithm: replaced together,
        /// from the leaves up, the <c>e</c> below was replaced first, the antilogarithm that held it was made anew and was
        /// not found any more, and it stayed 0 where it was to be moved from it. So the logarithm was infinite beside 0 too,
        /// its pole was taken for a finite value past the range, and <c>0 * ln(0^ln(5))</c> was 0.
        /// https://github.com/asc-community/AngouriMath/issues/3213
        /// </summary>
        private Entity WithNodesReplaced(IReadOnlyList<Entity> replaced, System.Func<int, Entity> by)
        {
            var result = this;
            foreach (var i in Enumerable.Range(0, replaced.Count).OrderByDescending(i => replaced[i].Complexity))
                result = result.Replace(node => ReferenceEquals(node, replaced[i]) ? by(i) : node);
            return result;
        }
        private const int moves = 3;
        [ConstantField] private static readonly Number.Real[] towardZero =
        {
            Number.Real.CreateWithoutDowncasting(EDecimal.FromString("1E-200")),
            Number.Real.CreateWithoutDowncasting(EDecimal.FromString("1E-250")),
            Number.Real.CreateWithoutDowncasting(EDecimal.FromString("1E-300"))
        };
        [ConstantField] private static readonly Number.Real[] awayFromZero =
        {
            Number.Real.CreateWithoutDowncasting(EDecimal.FromString("1E+200")),
            Number.Real.CreateWithoutDowncasting(EDecimal.FromString("1E+250")),
            Number.Real.CreateWithoutDowncasting(EDecimal.FromString("1E+300"))
        };
        [ConstantField] private static readonly Number.Complex[] directions =
            { Number.Integer.One, Number.Integer.MinusOne, Number.Complex.ImaginaryOne, Number.Complex.MinusImaginaryOne };

        /// <summary>
        /// This node's value where children of it have marked values, read where it is one at every set of numbers they
        /// stand for (<see cref="NearTheMarkedValues"/>), to ninety digits of each part: <c>cos(exp(-10^6))</c> is 1,
        /// <c>1 + exp(-10^6)</c> is 1, <c>arctan(exp(10^6))</c> is <c>pi/2</c> and <c>arccotan(-exp(-3*10^5))</c>, the zero
        /// having kept its sign, is <c>-pi/2</c>, where at 0 it is <c>pi/2</c>. A size at the marks is taken from its sizes
        /// at the three moves, as the power of the move it grows as (<see cref="AtTheMarks"/>). A part that is past the range
        /// below there is past it itself: the value without it is marked, with the direction the part leaves 0 in, as
        /// <c>1 + exp(-10^6) i</c> is. A value that is past it below is a marked zero, as <c>-exp(-3*10^5)</c> and
        /// <c>sin(exp(-10^6))</c> are, and one past it above a marked infinity, as <c>1 / exp(-3*10^5)</c> is; while
        /// <c>sqrt(exp(-3*10^5))</c>, about <c>10^-65144</c>, is within the range, has no value as a decimal, and is left
        /// as written. Where two of the marked values are zeros or infinities, their sizes are not known against each
        /// other, and only a zero or an infinity is read: <c>exp(10^6) * exp(-10^6)</c> is left as written, and tanh's
        /// spelling, rewritten as one quotient that is within the range, keeps its value.
        /// (The least and the greatest decimals of the range are not the moves: a sum aligns its terms' exponents, and <c>5 - 10^-99999</c> took ten seconds.)
        /// https://github.com/asc-community/AngouriMath/issues/2851
        /// </summary>
        private Entity? ReadNearTheMarkedValues(IReadOnlyList<Entity> children, List<int> marked, Number.Complex value)
        {
            var (dominant, infinite) = (0, 0);
            foreach (var i in marked)
                if (ValueRead(children[i]) is Number.Complex v && IsZeroOrInfinite(v))
                {
                    dominant++;
                    if (HasAnInfinitePart(v))
                        infinite++;
                }
            // Marks toward 0 and toward an infinity at once have no one size to be read at; but a sum or a difference
            // that is infinite is so by its infinite terms, as cosh(10^6), (e^(10^6) + e^(-10^6)) / 2, is.
            if (infinite > 0 && infinite < marked.Count)
                return this is Sumf or Minusf && HasAnInfinitePart(value) && !value.IsNaN ? MarkedPastTheRange(value) : null;
            var towardZeroMarks = infinite == 0;
            // The size the marks stand for: a mark's own, where it is the only one and its size is known, and otherwise the
            // nearest past the range, ten to the minus or the plus 100100.
            var at = towardZeroMarks ? -nearestPastTheRange : nearestPastTheRange;
            if (marked.Count == 1 && ValueRead(children[marked[0]]) is Number.Complex markedValue
                && MarkOf(markedValue)?.Log10Size is double known && (towardZeroMarks ? known < -beyondTheRange : known > beyondTheRange))
                at = known;
            // Two marks or more are moved by the same amounts, which their values are not: only what that cannot change is
            // read. A product of them is as far past the range as its factors; a sum or a difference of zeros is past it
            // below; and one of infinities that do not cancel, the terms having one sign, is past it above. But at the
            // moves -e^u + sqrt(e^(2u) + 1) is 0 where it is 1/(2e^u), and arsinh(-exp(345388)) was -oo.
            var (belowRead, aboveRead) = (true, true);
            if (dominant > 1 && this is not Mulf)
            {
                if (this is not (Sumf or Minusf))
                    return TanhSpelling(value);
                if (towardZeroMarks)
                    aboveRead = false;
                else
                {
                    belowRead = false;
                    var signs = 0;
                    for (var m = 0; m < marked.Count; m++)
                        if (ValueRead(children[marked[m]]) is Number.Real { EDecimal: var infinity })
                            signs |= infinity.IsNegative == (this is Minusf minus && ReferenceEquals(children[marked[m]], minus.Subtrahend)) ? 1 : 2;
                        else
                            signs = 3;
                    if (signs == 3)
                        return null;
                }
            }
            if (NearTheMarkedValues(children, marked) is not var (nodes, offset))
                return null;
            var values = new Number.Complex[nodes.Length];
            askingForAPole = true;
            try
            {
                for (var k = 0; k < nodes.Length; k++)
                {
                    if (nodes[k].Evaled is not Number.Complex there || there.IsNaN)
                        return null;
                    values[k] = there;
                }
            }
            finally
            {
                askingForAPole = false;
            }
            // Past the range below, or above, at the size the marks stand for, extrapolated from the three moves in each
            // direction: a value growing as a power of the move is that power at it.
            var (below, above) = (true, true);
            var size = double.NaN;
            for (var k = 0; k < values.Length; k += moves)
            {
                var there = AtTheMarks(Log10Of(values[k]), Log10Of(values[k + 1]), Log10Of(values[k + 2]), towardZeroMarks, at, offset);
                below &= there < -beyondTheRange;
                above &= there > beyondTheRange;
                // The size nearest the range of the directions', which is the one it is least sure to be past.
                size = double.IsNaN(size) || System.Math.Abs(there) < System.Math.Abs(size) ? there : size;
            }
            // The size is carried where the marks' was known.
            double? sizeThere = at == (towardZeroMarks ? -nearestPastTheRange : nearestPastTheRange) || double.IsInfinity(size) ? null : size;
            if (below && belowRead)
                return MarkedPastTheRange(Number.Integer.Zero, OneDirection(values, Number.Integer.Zero), sizeThere);
            if (above && aboveRead)
            {
                // An infinity in the direction of each near value, where they all have one.
                if (values[0] is not Number.Real { EDecimal: var direction })
                    return null;
                for (var k = 1; k < values.Length; k++)
                    if (values[k] is not Number.Real { EDecimal: var other } || other.Sign != direction.Sign)
                        return null;
                return MarkedPastTheRange(direction.IsNegative ? Number.Real.NegativeInfinity : Number.Real.PositiveInfinity, null, sizeThere);
            }
            if (dominant > 1)
                return null;
            // Each part one value at every set, or past the range at every set.
            var last = values[values.Length - 1];
            if (!Number.PartsAreFinite(last))
                return null;
            var (realFixed, realPast) = ReadPart(values, towardZeroMarks, at, offset, static v => v.RealPart);
            var (imaginaryFixed, imaginaryPast) = ReadPart(values, towardZeroMarks, at, offset, static v => v.ImaginaryPart);
            if (!(realFixed || realPast) || !(imaginaryFixed || imaginaryPast))
                return null;
            if (realFixed && imaginaryFixed)
                // The value at the mark where it is that value too, which carries none of the move; the last otherwise.
                return Agree(value, last) ? value : last;
            var kept = Number.Complex.CreateAtScales(realFixed ? last.RealPart.EDecimal : EDecimal.Zero, imaginaryFixed ? last.ImaginaryPart.EDecimal : EDecimal.Zero,
                EDecimal.Zero, EDecimal.Zero);
            return MarkedPastTheRange(kept, OneDirection(values, kept));
        }

        /// <summary>
        /// tanh's spelling, a quotient of two powers past the range rewritten as one that is not, which has its value:
        /// <c>tanh(10^6)</c> is 1. Null for anything else. https://github.com/asc-community/AngouriMath/issues/2254
        /// </summary>
        private Entity? TanhSpelling(Number.Complex value)
            => this is Divf(var dividend, var divisor) && Number.PartsAreFinite(value)
               && Functions.ExponentialQuotients.Rescaled(dividend, divisor) is not null ? value : null;

        /// <summary>
        /// Whether a part of the values is one value at every set, to ninety digits of its own, and whether it is past the
        /// range below at the size the marks stand for (<see cref="AtTheMarks"/>), and not one value.
        /// </summary>
        private static (bool Fixed, bool Past) ReadPart(Number.Complex[] values, bool towardZeroMarks, double at, double offset, System.Func<Number.Complex, Number.Real> part)
        {
            var last = part(values[values.Length - 1]);
            var isFixed = true;
            var past = true;
            for (var k = 0; k < values.Length; k++)
                isFixed &= PartsAgree(part(values[k]), last);
            for (var k = 0; k < values.Length; k += moves)
                past &= AtTheMarks(Log10Of(part(values[k]).EDecimal.Abs()), Log10Of(part(values[k + 1]).EDecimal.Abs()),
                    Log10Of(part(values[k + 2]).EDecimal.Abs()), towardZeroMarks, at, offset) < -beyondTheRange;
            return (isFixed, past && !isFixed);
        }

        /// <summary>
        /// The decimal logarithm of a size at the marks, from its logarithms at the three moves, <c>10^-200</c>,
        /// <c>10^-250</c> and <c>10^-300</c>, or <c>10^200</c> to <c>10^300</c>: where it grows as one power of the move
        /// over both steps, that power taken to the size the marks stand for, ten to the <paramref name="at"/>. NaN where
        /// it does not, as a logarithm does not, whose growth slows: a power read off two moves alone took
        /// <c>ln(exp(e^20))</c> past the range.
        /// </summary>
        private static double AtTheMarks(double atNear, double atNearer, double atNearest, bool towardZeroMarks, double at, double offset)
        {
            if (double.IsNegativeInfinity(atNear) && double.IsNegativeInfinity(atNearer) && double.IsNegativeInfinity(atNearest))
                return double.NegativeInfinity;
            if (double.IsPositiveInfinity(atNear) && double.IsPositiveInfinity(atNearer) && double.IsPositiveInfinity(atNearest))
                return double.PositiveInfinity;
            if (double.IsInfinity(atNear) || double.IsInfinity(atNearer) || double.IsInfinity(atNearest))
                return double.NaN;
            var first = (towardZeroMarks ? -200.0 : 200.0) + offset;
            var step = towardZeroMarks ? -50.0 : 50.0;
            var (power, nextPower) = ((atNearer - atNear) / step, (atNearest - atNearer) / step);
            if (System.Math.Abs(power - nextPower) > onePower * System.Math.Abs(power) + 1E-9)
                return double.NaN;
            return atNear + power * (at - first);
        }
        /// <summary>
        /// How far apart the two steps' powers may be, as a part of the power: <c>li</c>, which is <c>x / ln x</c> to
        /// within a part in <c>ln x</c>, is past the range with <c>exp(345388)</c>, and <c>ln</c>, whose power falls
        /// by a fifth from one step to the next, is not.
        /// </summary>
        private const double onePower = 1E-2;

        /// <summary>The decimal logarithm of <paramref name="size"/>, and an infinity for 0 or an infinity.</summary>
        private static double Log10Of(EDecimal size)
        {
            if (size.IsZero)
                return double.NegativeInfinity;
            if (!size.IsFinite)
                return double.PositiveInfinity;
            var digits = size.Precision().Subtract(EInteger.One);
            // The leading digits, as a number from 1 to 10, and the power of ten they stand at.
            var leading = EDecimal.Create(size.Mantissa.Abs(), digits.Negate()).ToDouble();
            return (double)size.Exponent.Add(digits).ToInt64Checked() + System.Math.Log10(leading);
        }
        private static double Log10Of(Number.Complex value) => Log10Of(value.Abs().EDecimal);
        private const double beyondTheRange = 100000, nearestPastTheRange = 100100;

        /// <summary>The direction, of modulus 1, the values leave <paramref name="from"/> in, where they all leave it in one.</summary>
        private static Number.Complex? OneDirection(Number.Complex[] values, Number.Complex from)
        {
            Number.Complex? direction = null;
            foreach (var value in values)
            {
                var away = (Number.Complex)(value - from);
                if (away.IsZero)
                    return null;
                var unit = (Number.Complex)(away / away.Abs());
                if (direction is null)
                    direction = unit;
                else if ((unit - direction).Abs().EDecimal.CompareTo(sameDirection) > 0)
                    return null;
            }
            return direction;
        }

        /// <summary>
        /// Whether this node, a statement, is true or false at every set of numbers its marked children stand for, and
        /// which: <c>cosh(10^6) &gt; 0</c> is true, and <c>abs(-exp(-10^6)) = 0</c>, true at 0, is false. Null where they
        /// do not agree. https://github.com/asc-community/AngouriMath/issues/2851
        /// </summary>
        private Boolean? StatementNearTheMarkedValues(IReadOnlyList<Entity> children, List<int> marked)
        {
            // Two marks are moved by the same amounts, which their values are not: exp(600000) >= exp(610000) was true.
            if (marked.Count > 1 || NearTheMarkedValues(children, marked) is not var (nodes, _))
                return null;
            Boolean? agreed = null;
            askingForAPole = true;
            try
            {
                foreach (var node in nodes)
                {
                    if (node.Evaled is not Boolean there || agreed is not null && there != agreed)
                        return null;
                    agreed = there;
                }
                return agreed;
            }
            finally
            {
                askingForAPole = false;
            }
        }

        [ConstantField] private static readonly EDecimal sameDirection = EDecimal.FromString("1E-50");
        [ConstantField] private static readonly EDecimal agreement = EDecimal.FromString("1E-90");

        /// <summary>Whether each part of <paramref name="one"/> is that of <paramref name="other"/> to ninety digits of its own.</summary>
        private static bool Agree(Number.Complex one, Number.Complex other)
            => Number.PartsAreFinite(one) && Number.PartsAreFinite(other)
               && PartsAgree(one.RealPart, other.RealPart) && PartsAgree(one.ImaginaryPart, other.ImaginaryPart);

        private static bool PartsAgree(Number.Real one, Number.Real other)
        {
            var (a, b) = (one.EDecimal, other.EDecimal);
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            return a.Subtract(b, context).Abs().CompareTo(EDecimal.Max(a.Abs(), b.Abs()).Multiply(agreement, context)) <= 0;
        }

        /// <summary>
        /// Left as written, but for a logarithm of a power of its own base to a real exponent, which is the exponent:
        /// <c>ln(exp(e^20))</c> is <c>e^20</c> however far past the range <c>exp(e^20)</c> is.
        /// </summary>
        private Entity AsWrittenOrMonotone()
            => this is Logf(var @base, Powf(var powerBase, var exponent)) && @base == powerBase
               && @base.Evaled is Number.Real { IsPositive: true } b && !b.EDecimal.Equals(EDecimal.One) && b.IsFinite
               && exponent.Evaled is Number.Real { IsFinite: true } real && MarkOf(real) is null
                ? real
                : this;

        /// <summary>
        /// Whether this node is infinite at its arguments moved a little, by one part in 10^30, or by 10^-30 from 0: a
        /// pole's infinity is a finite value there, and a saturation's is not.
        /// </summary>
        private bool IsInfiniteAwayFromItsArguments(IReadOnlyList<Entity> children)
        {
            if (children.Count == 0)
                return false;
            // An infinity written in it is one, and what is made of it is no saturation: ln(ln(1 - 1/+oo)) is -oo.
            foreach (var node in Nodes)
                if (node is Number.Complex written && HasAnInfinitePart(written))
                    return false;
            var nudged = new Entity[children.Count];
            for (var i = 0; i < children.Count; i++)
            {
                // An argument that is itself infinite, or no number, makes the infinity no saturation of this node's.
                if (ValueRead(children[i]) is not Number.Complex argument || !Number.PartsAreFinite(argument))
                    return false;
                nudged[i] = argument.IsZero ? nudge : (Number.Complex)(argument * (Number.Integer.One + nudge));
            }
            var moved = WithNodesReplaced(children, i => nudged[i]);
            askingForAPole = true;
            try
            {
                return moved.Evaled is not Number.Complex near || HasAnInfinitePart(near);
            }
            finally
            {
                askingForAPole = false;
            }
        }

        /// <summary>Whether one of <paramref name="children"/> is an infinity that is not marked, an infinity as written.</summary>
        private static bool OfAnInfinity(IReadOnlyList<Entity> children)
        {
            foreach (var child in children)
                if (ValueRead(child) is Number.Complex value && HasAnInfinitePart(value) && MarkOf(value) is null)
                    return true;
            return false;
        }

        /// <summary>The value of <paramref name="child"/> where it is a number or was evaluated already, and null otherwise.</summary>
        private static Entity? ValueRead(Entity child)
            => child is Number ? child : child.evaled.TryGetValue(out var value) ? value : null;

        private static bool IsInfinite(Number.Real part) => part is not Number.Rational && part.EDecimal.IsInfinity();
        private static bool HasAnInfinitePart(Number.Complex value) => IsInfinite(value.RealPart) || IsInfinite(value.ImaginaryPart);
        private static bool IsZeroOrInfinite(Number.Complex value)
            => HasAnInfinitePart(value) || IsExactlyZero(value.RealPart) && IsExactlyZero(value.ImaginaryPart);
        private static bool IsExactlyZero(Number.Real part) => part is Number.Rational r ? r.ERational.IsZero : part.EDecimal.IsZero;

        /// <summary>
        /// The mark of a value past the decimals' range, with the direction, of modulus 1, of what it stands for from it
        /// where that is known; null for a value that is not marked.
        /// </summary>
        private static Mark? MarkOf(Number.Complex value)
            => markedPastTheRange.TryGetValue(value, out var mark) ? (Mark)mark : null;
        private sealed class Mark
        {
            /// <summary>The direction, of modulus 1, of what the value stands for from it; null where not known.</summary>
            internal readonly Number.Complex? Unit;
            /// <summary>The decimal logarithm of the size of what it stands for; null where not known.</summary>
            internal readonly double? Log10Size;
            internal Mark(Number.Complex? unit, double? log10Size) => (Unit, Log10Size) = (unit, log10Size);
        }

        /// <summary>A copy of <paramref name="value"/> marked as past the range; a copy, since a zero may be a shared one.</summary>
        private static Number.Complex MarkedPastTheRange(Number.Complex value, Number.Complex? direction = null, double? log10Size = null)
        {
            if (markedPastTheRange.TryGetValue(value, out _))
                return value;
            var copy = value with { };
            markedPastTheRange.Add(copy, direction is null && log10Size is null ? unknownDirection : new Mark(direction, log10Size));
            anyMarked = true;
            return copy;
        }
        [ConstantField] private static readonly Mark unknownDirection = new(null, null);
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Number.Complex, object> markedPastTheRange = new();
        /// <summary>Whether any value was marked in this process, so that a process that never left the range looks nothing up.</summary>
        [ConcurrentField] private static volatile bool anyMarked;
        [System.ThreadStatic] private static bool askingForAPole;

        /// <summary>
        /// How many limits are being taken on this thread. A limit reads a value past the range as the 0 or the infinity it
        /// rounds to, which is where its sample points are going, and is not read near it: limit(Ci(ln(-gamma(x^x))), x,
        /// +oo) is 0, and read near its saturated samples it took a minute and was not found.
        /// https://github.com/asc-community/AngouriMath/issues/2851
        /// </summary>
        [System.ThreadStatic] internal static int limitsBeingTaken;
        [ConstantField] private static readonly Number.Real nudge = Number.Real.CreateWithoutDowncasting(EDecimal.FromString("1E-30"));

        /// <summary>
        /// Represents the evaluated value of the given expression, allowing imprecise <see cref="Real"/> values unlike <see cref="InnerSimplified"/>.
        /// Unlike the result of <see cref="EvalNumerical"/> and
        /// <see cref="EvalBoolean"/>
        /// this is not constrained by any type.
        /// 
        /// It only performs an active operation in the first call,
        /// next time it is free to call it in terms of CPU usage. For
        /// consistency's sake, consider the call of this property
        /// as free as the addressing of a field.
        /// </summary>
        /// <example>
        /// <code>
        /// using System;
        /// using static AngouriMath.MathS;
        /// 
        /// var (x, y) = Var("x", "y");
        /// var expr1 = x + y;
        /// Console.WriteLine(expr1);
        /// Console.WriteLine(expr1.Evaled);
        /// Console.WriteLine(expr1.Evaled.GetType());
        /// Console.WriteLine("-----------------------------");
        /// var expr2 = 5 + x * i;
        /// Console.WriteLine(expr2);
        /// Console.WriteLine(expr2.Evaled);
        /// Console.WriteLine(expr2.Substitute(x, 3).Evaled);
        /// Console.WriteLine(expr2.Substitute(x, 3).Evaled.GetType());
        /// Console.WriteLine("-----------------------------");
        /// var expr3 = GreaterThan(5, 3);
        /// Console.WriteLine(expr3);
        /// Console.WriteLine(expr3.Evaled);
        /// Console.WriteLine(expr3.Evaled.GetType());
        /// </code>
        /// Prints
        /// <code>
        /// x + y
        /// x + y
        /// AngouriMath.Entity+Sumf
        /// -----------------------------
        /// 5 + x * i
        /// 5 + x * i
        /// 5 + 3i
        /// AngouriMath.Entity+Number+Complex
        /// -----------------------------
        /// 5 > 3
        /// True
        /// AngouriMath.Entity+Boolean
        /// </code>
        /// </example>
        public Entity Evaled
        {
            get
            {
                // A number is its own value at every precision: InnerSimplify answers the number, it has no
                // children, and the codomain it was made with -- its own type's, or Any -- contains it, since the
                // set of each is a test of the type alone (SpecialSet.MayContain). So the cache below, an object of
                // 40 bytes on the first read, held only the number itself. A number given another codomain by
                // WithCodomain may evaluate to NaN, and still goes through it.
                if (this is Number && (Codomain == DefaultCodomain || Codomain == Domain.Any))
                    return this;
                // Cached with the settings it was computed under, and read back only under those: a
                // hundred digits of pi are the wrong answer at five hundred
                // (https://github.com/asc-community/AngouriMath/issues/1505), and 1/3 -
                // 0.33333333333333333333 is 0 with the zero range at 1e-10 and 3.3E-21 at the
                // default (https://github.com/asc-community/AngouriMath/issues/2479). The state is
                // taken before the computation, so a scope opened and closed inside it leaves the
                // value stamped with the state it was asked in
                // (https://github.com/asc-community/AngouriMath/issues/1367); a `with` copy does not
                // carry it, which the copy constructor sees to.
                return evaled.TryGetValue(out var value) ? value : evaled.Computed(static @this => @this.InnerSimplifyWithCheck(false), this);
            }
        }
        private Convenience.SettingsDependent<Entity> evaled;

        /// <summary>
        /// This is the result of naive simplifications, but not creating imprecise <see cref="Real"/> values unlike <see cref="Evaled"/>. In other 
        /// symbolic algebra systems it is called "Automatic simplification".
        /// It only performs an active operation in the first call,
        /// next time it is free to call it in terms of CPU usage. For
        /// consistency's sake, consider the call of this property
        /// as free as the addressing of a field.
        /// </summary>
        /// <example>
        /// <code>
        /// using System;
        /// using static AngouriMath.MathS;
        /// 
        /// var x = Var("x");
        /// var expr = Sqr(Sin(x + 0)) + Sqr(Cos(x / 1));
        /// Console.WriteLine(expr);
        /// Console.WriteLine(expr.InnerSimplified);
        /// Console.WriteLine(expr.Simplify());
        /// </code>
        /// Prints
        /// <code>
        /// sin(x + 0) ^ 2 + cos(x / 1) ^ 2
        /// sin(x) ^ 2 + cos(x) ^ 2
        /// 1
        /// </code>
        /// </example>
        public Entity InnerSimplified => innerSimplified.GetValue(static @this => @this.InnerSimplifyWithCheck(true), this);
        // Numbers are rounded as they are combined, by the settings in force: see Evaled.
        // https://github.com/asc-community/AngouriMath/issues/2479
        private Convenience.SettingsDependent<Entity> innerSimplified;

        /// <summary>
        /// Expands an equation trying to eliminate all the parentheses ( e. g. 2 * (x + 3) = 2 * x + 2 * 3 )
        /// </summary>
        /// <param name="level">
        /// The number of iterations (increase this argument in case if some parentheses remain)
        /// </param>
        /// <returns>
        /// An expanded Entity if it wasn't too complicated,
        /// current entity otherwise
        /// To change the limit use <see cref="MathS.Settings.MaxExpansionTermCount"/>
        /// </returns>
        /// <example>
        /// <code>
        /// using System;
        /// using static AngouriMath.MathS;
        /// 
        /// var (x, y) = Var("x", "y");
        /// 
        /// var expr = (x + 3) * (Sin(y) + 5);
        /// Console.WriteLine(expr);
        /// Console.WriteLine(expr.Expand());
        /// Console.WriteLine("-----------------------------------");
        /// var expr2 = Pow(x + y, 8);
        /// Console.WriteLine(expr2);
        /// Console.WriteLine(expr2.Expand());
        /// </code>
        /// Prints
        /// <code>
        /// (x + 3) * (sin(y) + 5)
        /// x * sin(y) + x * 5 + 3 * sin(y) + 15
        /// -----------------------------------
        /// (x + y) ^ 8
        /// y ^ 8 + 8 * x * y ^ 7 + 28 * x ^ 2 * y ^ 6 + 56 * x ^ 3 * y ^ 5 + 70 * x ^ 4 * y ^ 4 + 56 * x ^ 5 * y ^ 3 + 28 * x ^ 6 * y ^ 2 + 8 * x ^ 7 * y + x ^ 8
        /// </code>
        /// </example> 

        public Entity Expand(int level = 2)
            => Transformation.ExpansionAtLevel(level).ApplyOrKeep(this);

        /// <summary>
        /// What <see cref="Expand(int)"/> does, reachable by
        /// <see cref="Transformation.ExpansionAtLevel(int)"/> without going back through
        /// the public method and round again.
        /// </summary>
        internal Entity ExpandOverSum(int level)
        {
            // A matrix is expanded entry by entry. What follows reads the expression as a sum, and
            // a matrix is not one, so it left through the escape at the bottom and came back as it
            // arrived: [[(x+1)^2, 1]] was not expanded while (x+1)^2 was. Factorize and
            // Differentiate both descend into a matrix, being built out of rewrite rules, and a
            // rule walks the tree -- so this was Expand being the odd one out rather than matrices
            // being held back on purpose.
            // https://github.com/asc-community/AngouriMath/issues/882
            if (this is Matrix matrix)
                return matrix.With((_, _, entry) => entry.Expand(level));
            // And an expression that is a matrix is evaluated to one, where it can be, and expanded entry by entry.
            // Multiplied out as a sum, ([[1, 2], [3, 4]] + a) * ([[0, 1], [1, 0]] + b) read the a and the b as
            // numbers to distribute, where a number added to a matrix is added to every entry; evaluating it is what
            // reads them as evaluation does. Where it cannot be, the products of matrices are kept whole below.
            // https://github.com/asc-community/AngouriMath/issues/2947
            if (Functions.ProductsOfMatrices.MayBeAMatrix(this) && InnerSimplified is Matrix evaluated)
                return evaluated.Expand(level);

            static Entity Expand_(Entity e, int level) =>
                level <= 1
                ? e.Rewrite(RewriteRules.Expansion)
                : Expand_(e.Rewrite(RewriteRules.Expansion), level - 1);
            var expChildren = new List<Entity>();
            foreach (var linChild in Sumf.LinearChildren(this))
                if (TreeAnalyzer.SmartExpandOver(linChild, entity => true) is { } exp)
                    expChildren.AddRange(exp);
                else
                    return this; // if one is too complicated, return the current one
            return CollectLikeTerms(
                Expand_(TreeAnalyzer.MultiHangBinary(expChildren, (a, b) => new Sumf(a, b)), level).InnerSimplified);
        }

        /// <summary>
        /// Whether every node of the expression is one that monomial collection describes:
        /// numbers, variables, and the operations that build a polynomial out of them.
        /// </summary>
        /// <remarks>
        /// Opening a product to reach its numeric factor is what lets like terms meet, and
        /// it is also what stops a product cancelling as a whole -- lifting the 1/2 out of
        /// <c>(1/2 * sin(2t))^2 * csc(t)^2</c> costs the cancellation to <c>cos(t)^2</c>.
        /// Collection is a statement about polynomials, so it opens polynomials and leaves
        /// anything carrying a function intact for the rules that do know it.
        /// https://github.com/asc-community/AngouriMath/issues/855
        /// </remarks>
        private static bool IsPolynomialShaped(Entity expression)
            => expression.Nodes.All(node =>
                node is Number or Variable or Mulf or Powf or Sumf or Minusf or Divf);

        /// <summary>
        /// Adds up the terms of an expanded sum that differ only by a numeric factor, so
        /// that expanding actually finishes: <c>(x+1)^2 * (x+1)^2</c> multiplied out gives
        /// sixteen terms, of which only five are distinct.
        /// </summary>
        /// <remarks>
        /// Deliberately not <see cref="Simplify(int)"/>, which is far too expensive to run
        /// inside <see cref="Expand(int)"/>. Each term is reduced to a coefficient and a
        /// product of powers, and terms whose products agree are added together --
        /// enough to collect like terms and nothing more.
        /// </remarks>
        private static Entity CollectLikeTerms(Entity expanded)
        {
            if (expanded is not Sumf and not Minusf)
                return expanded;

            // A term carrying a domain condition must not be folded into another: the
            // conditions are what say where the answer holds, and adding coefficients
            // together loses them. (4a - 2)/(2x) + (1 - 2a)/x is 0 only where x is not 0,
            // and collecting it to a plain 0 would drop exactly that.
            if (expanded.Nodes.Any(node => node is Providedf))
                return expanded;

            var coefficients = new Dictionary<string, Entity>();
            var monomials = new Dictionary<string, Entity>();
            var order = new List<string>();

            foreach (var term in Sumf.LinearChildren(expanded))
            {
                // A term that may be a matrix is a monomial of its own: its factors are put back in the order of
                // their keys, and a product of matrices does not commute.
                // https://github.com/asc-community/AngouriMath/issues/2947
                if (Functions.ProductsOfMatrices.MayBeAMatrix(term))
                {
                    var wholeKey = "\u0001" + term.StringizeAscii();
                    if (coefficients.TryGetValue(wholeKey, out var counted))
                        coefficients[wholeKey] = (counted + 1).InnerSimplified;
                    else
                    {
                        order.Add(wholeKey);
                        coefficients[wholeKey] = 1;
                        monomials[wholeKey] = term;
                    }
                    continue;
                }
                Entity coefficient = 1;
                var exponents = new Dictionary<string, Entity>();
                var bases = new Dictionary<string, Entity>();

                var pending = new Stack<Entity>(Mulf.LinearChildren(term));
                while (pending.Count > 0)
                {
                    // PowerRules folds (x^2)^2 into x^4, without which the two would be
                    // counted as different monomials.
                    var reduced = pending.Pop().Rewrite(RewriteRules.Power).InnerSimplified;
                    if (reduced is Number)
                    {
                        coefficient = (coefficient * reduced).InnerSimplified;
                        continue;
                    }
                    // Reducing a factor can turn it into a product -- (2 * x)^2 becomes
                    // 4 * x^2 -- and taken whole that is a monomial of its own, keyed on
                    // "4 * x ^ 2" and unable to meet the plain x^2 terms it belongs with.
                    // Split it again so the 4 reaches the coefficient. Each child is
                    // smaller than the product it came from, so this terminates.
                    // https://github.com/asc-community/AngouriMath/issues/855
                    if (reduced is Mulf && IsPolynomialShaped(reduced))
                    {
                        foreach (var inner in Mulf.LinearChildren(reduced))
                            pending.Push(inner);
                        continue;
                    }
                    // The same one shape out: (2 * x * y)^2 is a power of a product that
                    // the rules above do not distribute. Only for an integer exponent,
                    // where (a * b)^n = a^n * b^n holds for every a and b; for any other
                    // exponent it is a statement about branches.
                    if (reduced is Powf(Mulf product, Integer wholePower) && IsPolynomialShaped(product))
                    {
                        foreach (var inner in Mulf.LinearChildren(product))
                            pending.Push(inner.Pow(wholePower));
                        continue;
                    }
                    var (@base, exponent) = reduced is Powf(var b, var e) ? (b, e) : (reduced, (Entity)1);
                    var key = @base.StringizeAscii();
                    // Adding exponents is u^a * u^b = u^(a + b), which a real odd root beside a
                    // principal power does not satisfy: x^(1/3) * x^(1/2) is not x^(5/6) at a
                    // negative x. Such a factor is kept whole, as a monomial of its own.
                    // https://github.com/asc-community/AngouriMath/issues/2735
                    if (exponents.TryGetValue(key, out var earlier)
                        && !Functions.Patterns.PowersOfOneBaseCombine(@base, earlier, exponent, subtract: false))
                    {
                        (@base, exponent) = (reduced, 1);
                        key = reduced.StringizeAscii();
                    }
                    bases[key] = @base;
                    exponents[key] = exponents.TryGetValue(key, out var already)
                        ? (already + exponent).InnerSimplified
                        : exponent;
                }

                var monomialKey = string.Join(" ", (IEnumerable<string>)exponents.Keys.OrderBy(k => k, System.StringComparer.Ordinal)
                    .Select(k => k + "^" + exponents[k].StringizeAscii()));

                if (coefficients.TryGetValue(monomialKey, out var running))
                    coefficients[monomialKey] = (running + coefficient).InnerSimplified;
                else
                {
                    order.Add(monomialKey);
                    coefficients[monomialKey] = coefficient;
                    Entity monomial = 1;
                    foreach (var key in exponents.Keys.OrderBy(k => k, System.StringComparer.Ordinal))
                    {
                        // A factor that appeared once goes back as itself, not as base^1.
                        // Raising to the first power is an identity only where the power is
                        // defined at all: RR^1, ZZ^1 and true^1 are all NaN, so writing the
                        // factor that way turns an expression that had a value into one that
                        // does not. https://github.com/asc-community/AngouriMath/issues/851
                        var factor = exponents[key] == Integer.Create(1)
                            ? bases[key]
                            : bases[key].Pow(exponents[key]);
                        monomial = (monomial * factor).InnerSimplified;
                    }
                    monomials[monomialKey] = monomial;
                }
            }

            Entity result = 0;
            foreach (var key in order)
            {
                // A term whose coefficients cancelled is still written out rather than
                // dropped. Where the monomial is defined everywhere it simplifies to 0 and
                // costs nothing; where it is not -- x^-1, say -- InnerSimplified turns
                // 0 * x^-1 into `0 provided not x = 0`, and dropping the term would have
                // thrown that condition away. (4a - 2)/(2x) + (1 - 2a)/x is the case.
                var term = (coefficients[key] * monomials[key]).InnerSimplified;
                result = result == Integer.Create(0) ? term : result + term;
            }
            var collected = result.InnerSimplified;

            // Collecting is an improvement, never a requirement, so a collection that
            // introduced NaN is discarded rather than returned. The decomposition into
            // coefficient and monomial only describes a node that multiplies and takes
            // powers; a factor of any other kind -- a set raised above the first power,
            // say -- reassembles into something undefined. Keeping the expanded form is
            // always sound. https://github.com/asc-community/AngouriMath/issues/851
            if (collected.Nodes.Any(node => node == MathS.NaN)
                && !expanded.Nodes.Any(node => node == MathS.NaN))
                return expanded;

            return collected;
        }

        /// <summary>
        /// Factorizes an equation trying to eliminate as many power-uses as possible ( e.g. x * 3 + x * y = x * (3 + y) )
        /// </summary>
        /// <param name="level">
        /// The number of iterations (increase this argument if some factor operations are still available)
        /// </param>
        /// <example>
        /// <code>
        /// using System;
        /// using static AngouriMath.MathS;
        /// 
        /// var (x, y) = Var("x", "y");
        /// 
        /// var expr1 = x * y + y + x + 1;
        /// Console.WriteLine(expr1);
        /// Console.WriteLine(expr1.Factorize());
        /// Console.WriteLine("-----------------------------------");
        /// var expr2 = x * y + y + (1 + x);
        /// Console.WriteLine(expr2);
        /// Console.WriteLine(expr2.Factorize());
        /// </code>
        /// Prints
        /// <code>
        /// x * y + y + x + 1
        /// y * (1 + x) + x + 1
        /// -----------------------------------
        /// x * y + y + 1 + x
        /// (1 + x) * (1 + y)
        /// </code>
        /// </example>
        /// <remarks>
        /// One pass is the perfect-square rules, then the factorisation rules, then
        /// <see cref="InnerSimplified"/> -- so that the factors come back finished, since
        /// the rules leave <c>x ^ 1</c> where they mean <c>x</c> and <c>sqrt(4)</c> where
        /// they mean <c>2</c> -- and <paramref name="level"/> is how many times that runs.
        /// Built out of <see cref="RewriteRules"/> by
        /// <see cref="Transformation.FactorizationAtLevel(int)"/>.
        /// </remarks>
        public Entity Factorize(int level = 2)
            => Transformation.FactorizationAtLevel(level).ApplyOrKeep(this);

        /// <summary>
        /// This expression written as a single fraction: one numerator over one denominator, with
        /// nothing divided inside either, as <c>a + b/c</c> is written <c>(a c + b)/c</c>. Any
        /// expression, functions included, and nothing cancelled or multiplied out, so the factors
        /// of the denominator stay as they were: <c>1/(t^2 + 1) + 1/(t + 1)</c> is
        /// <c>(2 + t + t^2) / ((t^2 + 1)(t + 1))</c>, and <c>x/x</c> stays <c>x/x</c>. The common
        /// denominator is the least common multiple of the denominators as they are written, so
        /// <c>1/x + 1/x^2</c> is <c>(x + 1)/x^2</c>; nothing is factorised to find it. A rational number
        /// counts as the fraction it is written as, so <c>2/3 + x/2</c> is <c>(4 + 3x)/6</c>. An
        /// expression with no division in it comes back as it was. Dividing by a fraction moves
        /// its denominator into the numerator, and the expression has no value where that
        /// denominator is zero, so the answer says so: <c>1/(1/x)</c> is <c>x provided not x = 0</c>.
        /// </summary>
        /// <remarks>
        /// <see cref="Simplify(int)"/> never does this, since one fraction is not always the
        /// simpler form: <c>1/x + 1/y</c> reads more easily than <c>(x + y)/(x y)</c>. For a
        /// rational function in lowest terms, the denominator multiplied out and monic, use
        /// <see cref="Transformation.RationalCanonicalization"/>, which is a canonical form and
        /// declines anything with a function in it.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1239">#1239</a>
        /// </remarks>
        /// <example>
        /// <code>
        /// Console.WriteLine("sin(x) + 1/cos(x)".ToEntity().AsSingleFraction());
        /// </code>
        /// Prints
        /// <code>
        /// (1 + cos(x) * sin(x)) / cos(x)
        /// </code>
        /// </example>
        public Entity AsSingleFraction()
            => Transformation.AsSingleFraction.ApplyOrKeep(this);

        /// <summary>
        /// Simplifies an equation ( e.g. (x - y) * (x + y) -> x^2 - y^2, but 3 * x + y * x = (3 + y) * x )
        /// </summary>
        /// <param name="level">
        /// Increase this argument if you think the equation should be simplified better
        /// </param>
        /// <example>
        /// <code>
        /// using System;
        /// using static AngouriMath.MathS;
        /// 
        /// var (x, y, a) = Var("x", "y", "a");
        /// var expr = Sin(x) + y + a;
        /// Console.WriteLine(expr);
        /// Console.WriteLine(expr.Simplify());
        /// Console.WriteLine("---------------------");
        /// var expr1 = Sin(x - 3) / Tan(x - 3) + Sec(Sqrt(y)) * Cosec(Sqrt(y));
        /// Console.WriteLine(expr1);
        /// Console.WriteLine(expr1.Simplify());
        /// Console.WriteLine("---------------------");
        /// var expr2 = Sin(pi / 3) * 2;
        /// Console.WriteLine(expr2);
        /// Console.WriteLine(expr2.Simplify());
        /// Console.WriteLine("---------------------");
        /// var expr3 = (Pow(x, 3) + 3 * Sqr(x) * y + 3 * x * Sqr(y) + Pow(y, 3)) / (x + y);
        /// Console.WriteLine(expr3);
        /// Console.WriteLine(expr3.Simplify());
        /// Console.WriteLine("---------------------");
        /// var expr4 = Derivative(Sin(Sqr(x * y) + y * x), x);
        /// Console.WriteLine(expr4);
        /// Console.WriteLine(expr4.Simplify());
        /// </code>
        /// Prints
        /// <code>
        /// sin(x) + y + a
        /// sin(x) + a + y
        /// ---------------------
        /// sin(x - 3) / tan(x - 3) + sec(sqrt(y)) * csc(sqrt(y))
        /// 2 * csc(2 * sqrt(y)) + cos(x - 3)
        /// ---------------------
        /// sin(pi / 3) * 2
        /// sqrt(3)
        /// ---------------------
        /// (x ^ 3 + 3 * x ^ 2 * y + 3 * x * y ^ 2 + y ^ 3) / (x + y)
        /// x ^ 2 + 2 * x * y + y ^ 2
        /// ---------------------
        /// derivative(sin((x * y) ^ 2 + y * x), x)
        /// cos((x * y) ^ 2 + x * y) * (2 * x * y ^ 2 + y)
        /// </code>
        /// </example>
        public Entity Simplify(int level = 2)
            => Transformation.SimplificationAtLevel(level).ApplyOrKeep(this);

        /// <summary>
        /// A canonical form for the commutative structure: two expressions differing only in
        /// how their sums, products, conjunctions, disjunctions and set operations are
        /// arranged or nested come out as the <b>identical tree</b>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// This is not <see cref="Simplify(int)"/> and is not trying to be. It makes an
        /// expression <i>comparable</i>, not shorter, and it may well make it longer. What it
        /// buys is that <c>a.Canonicalize() == b.Canonicalize()</c> is a real test of whether
        /// the two are the same expression, where comparing simplified forms is not.
        /// </para>
        /// <para>
        /// <b>Equal trees mean the expressions are equal; different trees mean nothing at
        /// all.</b> There is no canonical form for the whole language — deciding whether an
        /// expression is zero is undecidable once <c>pi</c>, the exponential, the trigonometric
        /// functions and <c>abs</c> are in play — so this canonicalises the part that can be:
        /// the arrangement of commutative operators. For rational functions over <c>Q</c>, where
        /// a complete canonical form does exist, use
        /// <see cref="CanonicalizeAsRationalFunction"/>.
        /// <c>Docs/Contributing/CanonicalForm.md</c> states the boundary and how far off the
        /// library is from it.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// using AngouriMath;
        /// using static System.Console;
        ///
        /// WriteLine("x + y".ToEntity().Canonicalize() == "y + x".ToEntity().Canonicalize());
        /// WriteLine("(x + y) + a".ToEntity().Canonicalize() == "x + (y + a)".ToEntity().Canonicalize());
        /// </code>
        /// Prints
        /// <code>
        /// True
        /// True
        /// </code>
        /// </example>
        public Entity Canonicalize()
            => Transformation.Canonicalization.ApplyOrKeep(this);

        /// <summary>
        /// A canonical form for rational functions over <c>Q</c>, or <see langword="null"/>
        /// where this is not one.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Two rational functions are equal <b>exactly when</b> this form is identical, so on
        /// that sublanguage equality is decided by comparing nodes rather than by searching —
        /// which is what <c>(a - b).Simplify()</c> against zero can never be.
        /// </para>
        /// <para>
        /// <b>It answers only where it can, and says so by answering nothing.</b> Anything that
        /// is not a rational function over <c>Q</c> in its free variables gets
        /// <see langword="null"/>, because a form whose whole value is that equal trees mean
        /// equal expressions must not hand back a normalisation that merely resembles one.
        /// </para>
        /// <para>
        /// Cancelling a common factor widens the domain, so where one comes out the answer
        /// carries the condition that it is nonzero: <c>x/x</c> is <c>1 provided not x = 0</c>
        /// and not <c>1</c>, and <c>(x^2 - 1)/(x + 1)</c> is not the same function as
        /// <c>x - 1</c>.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// using AngouriMath;
        /// using static System.Console;
        ///
        /// WriteLine("1/x + 1/y".ToEntity().CanonicalizeAsRationalFunction());
        /// WriteLine("(x + y) / (x * y)".ToEntity().CanonicalizeAsRationalFunction());
        /// WriteLine("sin(x) / x".ToEntity().CanonicalizeAsRationalFunction() is null);
        /// </code>
        /// Prints
        /// <code>
        /// (x + y) / (x * y)
        /// (x + y) / (x * y)
        /// True
        /// </code>
        /// </example>
        public Entity? CanonicalizeAsRationalFunction()
            => Transformation.RationalCanonicalization.Apply(this).Output;

        /// <summary>Finds all alternative forms of an expression sorted by their complexity</summary>
        /// <example>
        /// <code>
        /// using System;
        /// using static AngouriMath.MathS;
        /// 
        /// var (x, y, a) = Var("x", "y", "a");
        /// var expr = x * y + y + x + x / y + a * (x + y);
        /// foreach (var alt in expr.Alternate(level: 3))
        ///     Console.WriteLine(alt);
        /// </code>
        /// <code>
        /// a * y + (1 + a + 1 / y + y) * x + y
        /// a * (x + y) + x + x * (y + 1 / y) + y
        /// a * (x + y) + x + x * (1 / y + y) + y
        /// x * y + y + x + x / y + a * (x + y)
        /// a * (x + y) + x + x * y + x / y + y
        /// (x + y) * a + x + x * y + x / y + y
        /// a * (x + y) + x + x * 1 / y + x * y + y
        /// </code>
        /// </example>
        public IEnumerable<Entity> Alternate(int level) => Simplificator.Alternate(this, level);

        /// <summary>
        /// Determines whether a given element can be unambiguously used as a number or boolean
        /// </summary>
        /// <example>
        /// <code>
        /// using System;
        /// using static AngouriMath.MathS;
        /// 
        /// var (x, y) = Var("x", "y");
        /// var expr1 = x + y;
        /// Console.WriteLine(expr1.IsConstant);
        /// Console.WriteLine(expr1.Evaled.IsConstant);
        /// Console.WriteLine("-----------------------------");
        /// var expr2 = 5 + x * i;
        /// Console.WriteLine(expr2.IsConstant);
        /// Console.WriteLine(expr2.Substitute(x, 3).IsConstant);
        /// Console.WriteLine("-----------------------------");
        /// var expr3 = GreaterThan(5, 3);
        /// Console.WriteLine(expr3.IsConstant);
        /// Console.WriteLine("-----------------------------");
        /// var expr4 = pi + 0 * e;
        /// Console.WriteLine(expr4.IsConstant);
        /// </code>
        /// Prints
        /// <code>
        /// False
        /// False
        /// -----------------------------
        /// False
        /// True
        /// -----------------------------
        /// True
        /// -----------------------------
        /// True
        /// </code>
        /// </example>
        public bool IsConstant => Evaled is Number.Complex or Boolean or Constant;
    }
}
