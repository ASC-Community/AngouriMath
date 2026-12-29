//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using PeterO.Numbers;
using AngouriMath.Core.Sets;
using AngouriMath.Functions;
using static AngouriMath.Entity.Boolean;
using static AngouriMath.Entity.Set;

namespace AngouriMath
{
    partial record Entity
    {
        partial record Boolean
        {
            // Boolean values are always defined
            private protected override Entity IntrinsicCondition => True;
            
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact) => this;
        }

        partial record Notf
        {
            // Logical NOT is always defined for any input
            private protected override Entity IntrinsicCondition => True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Boolean(var b) => !b,
                        // A negation passes through a quantifier by flipping it: not every
                        // member satisfies P exactly when some member fails it, and the set
                        // never changes. Inward, since the flipped statement is one the
                        // quantifier may decide where the negation of an undecided one is not.
                        // https://github.com/asc-community/AngouriMath/issues/1409
                        Forallf(var v, var over, var body) => new Existsf(v, over, !body).InnerSimplified(isExact),
                        Existsf(var v, var over, var body) => new Forallf(v, over, !body).InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a) => ((Notf)@this).New(a), isExact);
        }

        /// <summary>
        /// Whether either operand of a logical connective is a number, which is not a truth value:
        /// <c>0</c> is not <see langword="false"/> and <c>1</c> is not <see langword="true"/>. A
        /// connective declines such a pair rather than answering, and declines it even where its
        /// table could answer without looking -- <c>false and 0</c> is not a proposition to be
        /// false about.
        /// </summary>
        /// <remarks>
        /// <c>NaN</c> is excluded deliberately, and the distinction is the point. <c>NaN</c> is how
        /// this library spells <em>no truth value</em>, which is what an order comparison over the
        /// complex plane produces, and what a connective does with one is settled by the
        /// three-valued table: <c>false and NaN</c> is <see langword="false"/>
        /// (https://github.com/asc-community/AngouriMath/issues/880). A number is the other thing
        /// entirely -- a value of the wrong sort, where the question rather than the answer is at
        /// fault. https://github.com/asc-community/AngouriMath/issues/897
        /// </remarks>
        private static bool MixesANumberWithATruthValue(Entity left, Entity right)
            => IsNotATruthValue(left) || IsNotATruthValue(right);

        /// <summary>
        /// What a connective reads <paramref name="operand"/> as: its value, or <paramref name="operand"/> itself where the
        /// truth value it evaluates to is read off a rounding. <c>not x (1 - erf(20)) = 0 and x &gt; 0</c> was <c>False</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3102
        /// </summary>
        private static Entity TruthValueOf(Entity operand)
            => operand is not Boolean && operand.Evaled is Boolean && RestsOnARounding(operand) ? operand : operand.Evaled;

        private static bool IsNotATruthValue(Entity operand)
            => operand.Evaled is Number && !operand.Evaled.IsNaN;

        /// <summary>
        /// The most nodes in a condition <see cref="WithTheConditionsOfTheSides"/> writes. It has a copy of a side in it, so
        /// one written at each level of a nested statement doubles with each: the condition of the derivative of
        /// <c>x arcosh(ln(x)^2)</c> did not end. A longer one is left as both sides' conditions together, which
        /// asks for more than is needed and is never longer than the two.
        /// </summary>
        private const int MostNodesInAConditionOfTheSides = 60;

        /// <summary>
        /// The <c>or</c> of the two, or the <c>and</c>, with the conditions of its sides put on the whole, or
        /// <see langword="null"/> where no side has one, or where the condition would be too long.
        /// </summary>
        /// <remarks>
        /// One side can settle it whatever the other is, and then the condition of the other is not needed:
        /// <c>a or (b provided p)</c> is <c>a or b provided p or a</c>, and <c>a and (b provided p)</c> is
        /// <c>a and b provided p or not a</c>. What <c>a</c> asks for already is left out of <c>p</c> there, but for having a
        /// value: <c>x &gt; 0 and (b provided x &gt; 0)</c> is <c>x &gt; 0 and b provided x in RR</c>. Where both have a
        /// condition, one of the two has to hold, as neither side settles it without a value.
        /// https://github.com/asc-community/AngouriMath/issues/3135
        /// </remarks>
        private static Entity? WithTheConditionsOfTheSides(Entity one, Entity other, bool isOr, bool isExact)
        {
            var (first, firstCondition) = Apart(one.InnerSimplified(isExact));
            var (second, secondCondition) = Apart(other.InnerSimplified(isExact));
            if (firstCondition == Boolean.True && secondCondition == Boolean.True)
                return null;
            var needed = firstCondition == secondCondition ? firstCondition
                : firstCondition == Boolean.True ? NeededBeside(first, secondCondition)
                : secondCondition == Boolean.True ? NeededBeside(second, firstCondition)
                : firstCondition & secondCondition | firstCondition & Settling(first) | secondCondition & Settling(second);
            if (firstCondition != secondCondition && needed.Complexity > MostNodesInAConditionOfTheSides)
                return null;
            var joined = (isOr ? first | second : first & second).InnerSimplified(isExact);
            return joined.Provided(needed).InnerSimplified(isExact);

            static (Entity Value, Entity Condition) Apart(Entity side)
                => side is Providedf(var value, var condition) ? (value, condition) : (side, Boolean.True);

            Entity Settling(Entity side) => isOr ? side : !side;

            Entity NeededBeside(Entity side, Entity condition)
            {
                if (isOr)
                    return condition | side;
                var established = Andf.LinearChildren(side).ToList();
                // A comparison the side makes as well has only to have a value, and where the side is nothing more, it has none without.
                var rest = Andf.LinearChildren(condition).Select(conjunct => !established.Contains(conjunct) ? conjunct : conjunct is ComparisonSign ? conjunct.DomainCondition : Boolean.True)
                    .Where(static conjunct => conjunct != Boolean.True).ToList();
                if (rest.Count == 0)
                    return Boolean.True;
                var together = rest.Aggregate(static (left, right) => left & right);
                return established.All(Andf.LinearChildren(condition).Contains) && rest.TrueForAll(conjunct => established.Any(one => one.DomainCondition == conjunct))
                    ? together : together | !side;
            }
        }

        partial record Andf
        {
            // Logical AND is always defined for any inputs
            private protected override Entity IntrinsicCondition => True;
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => WithTheConditionsOfTheSides(Left, Right, isOr: false, isExact) ?? ExpandOnTwoArguments(Left, Right,
                    (left, right) => MixesANumberWithATruthValue(left, right) ? null
                        : left == right ? left
                        : (TruthValueOf(left), TruthValueOf(right)) switch
                    {
                        (Boolean(false), _) or (_, Boolean(false)) => False,
                        (Boolean(true), _) => right,
                        (_, Boolean(true)) => left,
                        _ => WithoutRepeatedOrContradictoryConjuncts(left, right)
                    },
                    (@this, a, b) => ((Andf)@this).New(a, b), isExact, settlesNaN: true);

            // A predicate joined to a predicate repeats what the two share and pairs the three
            // signs of one quantity -- `q = 0 and q > 0` -- that no value satisfies. A piecewise
            // combined with a piecewise joins every case's predicate to every other's, so with
            // the repeats and the contradictions left as written the cases multiply instead of
            // staying three: 3, 9, 27, ... 3^12 of them and 8 GB inside integration by parts on
            // (c - c/(a^2 x^2))^(9/2) / e^(3 acoth(a x)). A conjunct already on the left is not
            // written again, and one that contradicts a conjunct on the left makes the whole
            // conjunction False, which is what lets the piecewise drop the case.
            // https://github.com/asc-community/AngouriMath/issues/1414
            private static Entity? WithoutRepeatedOrContradictoryConjuncts(Entity left, Entity right)
                => Survey(left, right) switch
                {
                    Verdict.Contradiction => False,
                    Verdict.Repeats => Rebuilt(left, left, right),
                    _ => null
                };

            private enum Verdict { Unchanged, Repeats, Contradiction }

            // Walks the conjuncts of `right` against those of `left` without building a list:
            // this runs on every conjunction the evaluator meets, most of which have nothing to
            // drop, and a list per call was 8.7% of SimplifyHard's allocation. Both operands are
            // already simplified, so a repeat or a contradiction inside `right` alone is gone
            // before it arrives here; only pairs across the two sides are asked about.
            private static Verdict Survey(Entity left, Entity right)
            {
                if (right is Andf(var first, var second))
                {
                    var one = Survey(left, first);
                    if (one == Verdict.Contradiction)
                        return one;
                    var other = Survey(left, second);
                    if (other == Verdict.Contradiction)
                        return other;
                    return one == Verdict.Repeats || other == Verdict.Repeats ? Verdict.Repeats : Verdict.Unchanged;
                }
                if (IsAmong(left, right))
                    return Verdict.Repeats;
                if (ContradictsAny(left, right))
                    return Verdict.Contradiction;
                return Verdict.Unchanged;
            }

            // `left` with the conjuncts of `right` that are not already in it, folded on the
            // left as the parser folds a chain.
            private static Entity Rebuilt(Entity conjunction, Entity left, Entity right)
                => right is Andf(var first, var second)
                    ? Rebuilt(Rebuilt(conjunction, left, first), left, second)
                    : IsAmong(left, right) ? conjunction : new Andf(conjunction, right);

            private static bool IsAmong(Entity conjunction, Entity atom)
                => conjunction is Andf(var first, var second)
                    ? IsAmong(first, atom) || IsAmong(second, atom)
                    : conjunction == atom;

            private static bool ContradictsAny(Entity conjunction, Entity atom)
                => conjunction is Andf(var first, var second)
                    ? ContradictsAny(first, atom) || ContradictsAny(second, atom)
                    : Contradict(conjunction, atom);

            // The two contradict when no value satisfies both. Only pairs with a truth value
            // everywhere are decided here: an equality is True or False whatever its operands,
            // while an order comparison is NaN off the real line, so `x < 0 and x >= 0` is NaN
            // at x = i and reducing it to False is Simplify's business, under `x in RR`
            // (https://github.com/asc-community/AngouriMath/issues/876). `q = 0 and q > 0` is
            // False everywhere: where q is not real the equality is False, and False and
            // anything is False (https://github.com/asc-community/AngouriMath/issues/880).
            private static bool Contradict(Entity one, Entity other)
                => (one is Notf(var negated) && negated == other && HasATruthValueEverywhere(other))
                || (other is Notf(var negatedOther) && negatedOther == one && HasATruthValueEverywhere(one))
                || (one is ComparisonSign and IBinaryNode { NodeFirstChild: var a, NodeSecondChild: var b } && other is ComparisonSign and IBinaryNode { NodeFirstChild: var c, NodeSecondChild: var d }
                    && a == c && b == d
                    && (one, other) is (Equalsf, Greaterf) or (Greaterf, Equalsf)
                        or (Equalsf, Lessf) or (Lessf, Equalsf));

            private static bool HasATruthValueEverywhere(Entity statement)
                => statement is Equalsf;
        }

        partial record Orf
        {
            // Logical OR is always defined for any inputs
            private protected override Entity IntrinsicCondition => True;
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => WithTheConditionsOfTheSides(Left, Right, isOr: true, isExact) ?? ExpandOnTwoArguments(Left, Right,
                    (left, right) => MixesANumberWithATruthValue(left, right) ? null
                        : (TruthValueOf(left), TruthValueOf(right)) switch
                    {
                        (Boolean(true), _) or (_, Boolean(true)) => True,
                        (Boolean(false), _) => right,
                        (_, Boolean(false)) => left,
                        _ => null
                    },
                    (@this, a, b) => ((Orf)@this).New(a, b), isExact, settlesNaN: true);
        }

        partial record Xorf
        {
            // Logical XOR is always defined for any inputs
            private protected override Entity IntrinsicCondition => True;
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (left, right) => MixesANumberWithATruthValue(left, right) ? null
                        : (TruthValueOf(left), TruthValueOf(right)) switch
                    {
                        (Boolean(var leftBool), Boolean(var rightBool)) => leftBool ^ rightBool,
                        (Boolean(true), _) => !right,
                        (Boolean(false), _) => right,
                        (_, Boolean(true)) => !left,
                        (_, Boolean(false)) => left,
                        _ => null
                    },
                    (@this, a, b) => ((Xorf)@this).New(a, b), isExact, settlesNaN: true);
        }

        partial record Impliesf
        {
            // Logical implication is always defined for any inputs
            private protected override Entity IntrinsicCondition => True;
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
            {
                // A conclusion defined only under a condition needs it only where the assumption
                // holds, since where the assumption fails the implication holds whatever the
                // conclusion is: a implies (b provided c) is (a implies b) provided (a implies c),
                // and a condition among the assumption's conjuncts is no condition. Lifted over the
                // whole implication, as other nodes lift one, `not x = 0 implies x/x = 1` was
                // `True provided not x = 0`, undefined at 0 where the implication holds.
                // https://github.com/asc-community/AngouriMath/issues/1409
                if (Conclusion.InnerSimplified(isExact) is Providedf(var claim, var condition))
                {
                    var assumption = Assumption.InnerSimplified(isExact);
                    var established = Andf.LinearChildren(assumption);
                    var needed = Andf.LinearChildren(condition).Where(conjunct => !established.Contains(conjunct)).ToList();
                    var implication = new Impliesf(assumption, claim).InnerSimplified(isExact);
                    return needed.Count == 0 ? implication
                        : implication.Provided(assumption.Implies(needed.Aggregate((left, right) => left & right))).InnerSimplified(isExact);
                }
                return ExpandOnTwoArguments(Assumption, Conclusion,
                    (left, right) => MixesANumberWithATruthValue(left, right) ? null
                        : (TruthValueOf(left), TruthValueOf(right)) switch
                    {
                        (Boolean(var leftBool), Boolean(var rightBool)) => !leftBool || rightBool,
                        (Boolean(false), _) => True,
                        (Boolean(true), _) => right,
                        (_, Boolean(true)) => True,
                        (_, Boolean(false)) => !left,
                        _ => null
                    },
                    (@this, a, b) => ((Impliesf)@this).New(a, b), isExact, settlesNaN: true);
            }
        }

        partial record Equalsf
        {
            // Equality comparison is always defined for any inputs
            private protected override Entity IntrinsicCondition => True;

            /// <summary>
            /// Decides equality of two constants.
            /// </summary>
            /// <remarks>
            /// Comparing the separately evaluated values for exact digit equality is not
            /// enough. sqrt(i) and (1 + i) / sqrt(2) are the same number, but evaluating
            /// each of them rounds independently, so the results disagree in the last few
            /// digits and the comparison used to answer False. Their difference, on the
            /// other hand, cancels, and <see cref="Number.Real"/>'s factory maps a residual of
            /// that cancellation -- below half the working digits of the two sides -- onto an
            /// exact zero, so the difference is tested for being zero.
            /// <para>
            /// It was tested against <see cref="MathS.Settings.PrecisionErrorZeroRange"/>, an
            /// absolute 1e-16, so <c>10^(-20) = 2 * 10^(-20)</c> was True: two exact numbers
            /// differing by 10^(-20). https://github.com/asc-community/AngouriMath/issues/1944
            /// </para>
            /// </remarks>
            private static bool ConstantsAreEqual(Entity left, Entity right)
                => left.Evaled == right.Evaled
                    || (left - right).Evaled is Number.Complex { IsZero: true };

            /// <summary>
            /// Whether a size that is not a number is inside a constant, which is then not compared
            /// as a number: the difference of the two sides of <c>sin(aleph(0)) = 0</c> is no
            /// number to test for zero, and reading it as a nonzero one would answer False.
            /// </summary>
            private static bool HasAnUnreadSize(Entity side)
            {
                foreach (var node in side.Nodes)
                    if (node is Cardf or Alephf)
                        return true;
                return false;
            }

            /// <summary>
            /// Two sets are equal exactly when each is a subset of the other -- the double
            /// containment that defines set equality -- so a pair of sets that are not the same
            /// node is put to <see cref="Set.Subsetf"/> both ways: <c>{ x in ZZ : x >= 1 } = ZZ+</c>
            /// is <c>True</c>, <c>[0; 1] = [0; 2]</c> is <c>False</c>, and a pair the subset
            /// decision leaves open stays written.
            /// https://github.com/asc-community/AngouriMath/issues/1409
            /// </summary>
            private static Entity? SetsAreEqual(Set left, Set right, bool isExact)
                => (SetOperators.Subset(left, right, isExact), SetOperators.Subset(right, left, isExact)) switch
                {
                    (Boolean a, Boolean b) when a == True && b == True => True,
                    (Boolean a, _) when a == False => False,
                    (_, Boolean b) when b == False => False,
                    _ => null,
                };

            /// <summary>
            /// Two matrices are equal when they have one shape and are equal entry by entry, so
            /// their equality is one statement, the conjunction of the entries' equalities. Left to
            /// the elementwise branch every operation shares, <c>[1, 2] = [1, 3]</c> was the vector
            /// <c>[True, False]</c>, while <c>[1, 2] = [1, 2]</c> was <c>True</c>.
            /// https://github.com/asc-community/AngouriMath/issues/2141
            /// </summary>
            private static Entity MatricesAreEqual(Matrix left, Matrix right, bool isExact)
            {
                if (left.RowCount != right.RowCount || left.ColumnCount != right.ColumnCount)
                    return False;
                Entity all = True;
                for (var row = 0; row < left.RowCount; row++)
                    for (var column = 0; column < left.ColumnCount; column++)
                        all &= left[row, column].Equalizes(right[row, column]);
                return all.InnerSimplified(isExact);
            }

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
            {
                var (one, another) = !isExact && Left is Set && Right is Set ? SetOperators.WithOneSpelling(Left, Right) : (Left, Right);
                return ExpandOnTwoArguments(one, another,
                    (left, right) => EqualityIsUndecided(Left, Right, left, right) ? null
                    : left == right ? true
                    : left is Matrix matrixLeft && right is Matrix matrixRight ? MatricesAreEqual(matrixLeft, matrixRight, isExact)
                    // A size that is not a number is compared as a size, never by the difference
                    // of two expressions: card(ZZ) - card(QQ) is not zero, and the two are equal.
                    : AngouriMath.Core.Sets.Cardinality.IsSize(left) || AngouriMath.Core.Sets.Cardinality.IsSize(right) ? AngouriMath.Core.Sets.Cardinality.Compare(left, right, static sign => sign == 0, isExact)
                    // An exact power too large to build is not a constant, its value being left written, and is
                    // told apart from a number or another such power where its sign, exponent or magnitude decides it.
                    // https://github.com/asc-community/AngouriMath/issues/1448
                    : OrderOfUnbuiltPowers(left, right) is { } order ? order == 0
                    // Nor is a side whose value the decimals' exponent range made: e^(-400000) = 0 was True, the
                    // left side flushed to 0. https://github.com/asc-community/AngouriMath/issues/2753
                    : left.IsConstant && right.IsConstant ? (HasAnUnreadSize(left) || HasAnUnreadSize(right) ? null
                        // A side that only rounding made the value it evaluates to is told from the other by enclosures,
                        // or not at all: 1 - e^(-200) = 1 was True. https://github.com/asc-community/AngouriMath/issues/2775
                        : RestsOnARounding(left) || RestsOnARounding(right) ? (IsShownNotToBe(left, right) ? false : null)
                        : ConstantsAreEqual(left, right))
                    : left is Set setLeft && right is Set setRight ? SetsAreEqual(setLeft, setRight, isExact)
                    : null,
                    (@this, a, b) => ((Equalsf)@this).New(a, b), isExact,
                    // An equality of two sets is one statement about the two, and stays one when
                    // it is not decided: { 1, x } = { 1, 2 } was { True, False, x = 1, x = 2 },
                    // the comparison distributed over the members of each side. So does one of a set and
                    // anything else, which may be a set as well: x = { x } was { True }.
                    // https://github.com/asc-community/AngouriMath/issues/3131
                    propagateSet: !(Left.InnerSimplified(isExact) is Set || Right.InnerSimplified(isExact) is Set));
            }
        }

        /// <summary>
        /// The sign of <paramref name="left"/> less <paramref name="right"/>, the values of
        /// <paramref name="leftWritten"/> and <paramref name="rightWritten"/>, where it is decided; or
        /// <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// Two rationals are ordered exactly. Through their hundred-digit decimals, <c>10^(-200) &lt; 2 * 10^(-200)</c>
        /// was <c>False</c>, both being below the decimals' least exponent, and so were <c>-10^(400) &gt; -10^(400) - 1</c> and
        /// <c>1000! * 2 &lt; 1001!</c>, the two sides rounding to one decimal. A decimal decides an order only where the two
        /// sides differ by more than the downcasting tolerance relative to the larger, the digits below that being
        /// rounding: <c>sqrt(2) &lt; sqrt(2) + 10^(-150)</c> was <c>False</c>. A side written as a product or a power of
        /// nonzero finite constants that evaluates to 0 or to an infinity was flushed below the decimals' range or
        /// saturated above it, and says nothing of the order: <c>exp(-1000.5) &gt; exp(-3002.5)</c> was <c>False</c> and
        /// <c>exp(6000) &gt;= exp(6100)</c> <c>True</c>. Left undecided, the comparison stays written. A temporary reading
        /// before v3, which decides an exact comparison exactly and an approximate one to a requested accuracy:
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// https://github.com/asc-community/AngouriMath/issues/2664
        /// <para>
        /// <paramref name="tolerance"/>, where given, is the relative difference at or below which two decimals decide
        /// nothing, in place of the downcasting tolerance: see <see cref="Functions.PredicateEntailment"/>.
        /// </para>
        /// </remarks>
        internal static int? Ordered(Entity leftWritten, Entity rightWritten, Number.Real left, Number.Real right, EDecimal? tolerance = null)
        {
            if (leftWritten == rightWritten)
                return 0;
            // First, since a flushed value comes back as the exact 0.
            if (IsFlushedOrSaturated(leftWritten, left) || IsFlushedOrSaturated(rightWritten, right))
                return null;
            // A side whose value only rounding made is ordered by enclosures, or not at all: cos(1/10^30) < 1 was False,
            // the cosine evaluating to 1. https://github.com/asc-community/AngouriMath/issues/2775
            if (RestsOnARounding(leftWritten) || RestsOnARounding(rightWritten))
                return OrderByEnclosures(leftWritten, rightWritten);
            if (left is Number.Rational { ERational: var exactLeft } && right is Number.Rational { ERational: var exactRight })
                return exactLeft.CompareTo(exactRight);
            var (a, b) = (left.EDecimal, right.EDecimal);
            if (a.IsNaN() || b.IsNaN())
                return null;
            if (!a.IsFinite || !b.IsFinite)
                return a.CompareTo(b);
            var difference = a.Subtract(b);
            var larger = a.Abs().CompareTo(b.Abs()) >= 0 ? a.Abs() : b.Abs();
            if (difference.Abs().CompareTo((tolerance ?? MathS.Settings.DowncastingTolerance).Multiply(larger)) <= 0)
                return null;
            return difference.Sign;
        }

        /// <summary>
        /// Whether an equality of two evaluated numbers is not decided by them: a side flushed or saturated (see
        /// <see cref="Ordered"/>), or two decimals that differ by no more than the downcasting tolerance relative to the
        /// larger, which is rounding. <c>exp(-2000) = exp(-2000.5)</c> was <c>True</c>, both flushed to 0, and
        /// <c>sqrt(5)^1000 = 5^500</c> <c>False</c>, the decimal differing from the exact integer in its last digits.
        /// Two decimals that agree are equal as before: that a residual and a difference look alike is #1376.
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// https://github.com/asc-community/AngouriMath/issues/2664
        /// </summary>
        private static bool EqualityIsUndecided(Entity leftWritten, Entity rightWritten, Entity left, Entity right)
        {
            if (left is not Number.Real l || right is not Number.Real r || leftWritten == rightWritten)
                return false;
            if (IsFlushedOrSaturated(leftWritten, l) || IsFlushedOrSaturated(rightWritten, r))
                return true;
            if (l is Number.Rational && r is Number.Rational)
                return false;
            var (a, b) = (l.EDecimal, r.EDecimal);
            if (!a.IsFinite || !b.IsFinite || a.CompareTo(b) == 0)
                return false;
            var larger = a.Abs().CompareTo(b.Abs()) >= 0 ? a.Abs() : b.Abs();
            return a.Subtract(b).Abs().CompareTo(MathS.Settings.DowncastingTolerance.Multiply(larger)) <= 0;
        }

        /// <summary>
        /// Whether <paramref name="value"/>, 0 or an infinity, is what the decimals made of <paramref name="written"/>, a
        /// product, a quotient or a power of nonzero finite constants, which is neither.
        /// </summary>
        private static bool IsFlushedOrSaturated(Entity written, Number.Real value)
        {
            // A rational is read by its exact value: through its decimal, 10^(-200) is 0 and 10^2400 an infinity. An exact
            // 0 is what a flushed value is downcast to.
            var madeByTheDecimals = value is Number.Rational { ERational: var exact }
                ? exact.IsZero
                : value.EDecimal.IsZero || !value.EDecimal.IsFinite;
            return madeByTheDecimals && IsNonzeroAndFinite(written);

            // A product, a quotient or a power of nonzero finite constants: never 0, never infinite.
            static bool IsNonzeroAndFinite(Entity expr) => expr switch
            {
                Number.Complex number => !number.IsZero && Number.PartsAreFinite(number),
                Variable { IsConstant: true } constant => constant.Evaled is Number.Complex { IsZero: false } value && Number.PartsAreFinite(value),
                Mulf(var a, var b) => IsNonzeroAndFinite(a) && IsNonzeroAndFinite(b),
                Divf(var a, var b) => IsNonzeroAndFinite(a) && IsNonzeroAndFinite(b),
                Powf(var @base, var exponent) => IsNonzeroAndFinite(@base) && !exponent.Vars.Any()
                    && exponent.Evaled is Number.Real { EDecimal.IsFinite: true },
                _ => false,
            };
        }

        /// <summary>
        /// <paramref name="number"/> as the real it is, or <see langword="null"/> where it has an
        /// imaginary part. With downcasting off a value such as <c>cos(3)</c> evaluates to a
        /// <see cref="Number.Complex"/> whose imaginary part is zero, and comparing it is as defined
        /// as comparing the real it equals: <c>cos(3) &gt;= 0</c> is false, not <c>NaN</c>.
        /// </summary>
        private static Number.Real? AsAReal(Number number) => number switch
        {
            Number.Real real => real,
            Number.Complex complex when complex.ImaginaryPart.EDecimal.IsZero => complex.RealPart,
            _ => null,
        };

        /// <summary>
        /// An exact power too large to build, which evaluation leaves written: an exact base that is not zero to a
        /// rational exponent. <see langword="null"/> for anything else.
        /// https://github.com/asc-community/AngouriMath/issues/1448
        /// </summary>
        private static (Number.Rational Base, Number.Rational Exponent)? AsAnUnbuiltPower(Entity expr)
            => expr is Powf(Number.Rational { IsZero: false } @base, Number.Rational exponent) && Powf.IsTooLargeToBuild(@base, exponent)
               ? (@base, exponent) : null;

        /// <summary>
        /// The sign of a real power of an exact real base that is not zero, where its exponent decides it: positive
        /// for a positive base, and for a negative one by the parity of a whole exponent.
        /// </summary>
        private static int? SignOfAnUnbuiltPower((Number.Rational Base, Number.Rational Exponent) power)
            => power.Base.ERational.Sign > 0 ? 1
               : power.Exponent is Number.Integer { EInteger: var whole } ? (whole.IsEven ? 1 : -1)
               : null;

        /// <summary>
        /// The sign of <c>left - right</c> where either side is an exact power too large to build and the other is a
        /// real number or another such power, decided without building either: two powers of one positive base by
        /// their exponents, exactly, and otherwise by the signs and then by the logarithms of the magnitudes, where
        /// those differ by more than the error of computing them. <see langword="null"/> where nothing decides it,
        /// which leaves the comparison written; in particular, two magnitudes that may be equal are never told
        /// apart. As the decimals, these powers were <c>+oo</c> and <c>0</c>, and <c>2^(10^9) &gt; 2^(10^9 - 1)</c>
        /// was False. https://github.com/asc-community/AngouriMath/issues/1448
        /// </summary>
        private static int? OrderOfUnbuiltPowers(Entity left, Entity right)
        {
            var (powerLeft, powerRight) = (AsAnUnbuiltPower(left), AsAnUnbuiltPower(right));
            if (powerLeft is null && powerRight is null)
                return null;
            if (powerLeft is { } l && powerRight is { } r && l.Base.ERational.Equals(r.Base.ERational) && l.Base.ERational.Sign > 0)
            {
                var byExponent = l.Exponent.ERational.CompareTo(r.Exponent.ERational);
                return l.Base.ERational.CompareTo(ERational.One) > 0 ? byExponent : -byExponent;
            }
            if (SignAndLogarithm(left, powerLeft) is not var (signLeft, logLeft) || SignAndLogarithm(right, powerRight) is not var (signRight, logRight))
                return null;
            // A power is not zero, so a side of the other sign, or zero, is decided by the signs alone.
            if (signLeft != signRight || logLeft is null || logRight is null)
                return signLeft.CompareTo(signRight);
            // Each logarithm is within a relative 1e-99 of its value: a decimal side is rounded to a hundred digits,
            // and the rest is computed to OrderContext's. So a difference past 1e-90 of their size is not rounding.
            var difference = logLeft.Subtract(logRight, OrderContext);
            var bound = logLeft.Abs().Add(logRight.Abs()).Add(EDecimal.One).Multiply(OrderTolerance);
            if (difference.Abs().CompareTo(bound) <= 0)
                return null;
            return signLeft * difference.Sign;
        }

        /// <summary>
        /// The sign of an exact power too large to build, or of a finite real number, and the natural logarithm of
        /// its magnitude, <see langword="null"/> for zero. <see langword="null"/> for anything else, and for a power
        /// whose sign its exponent does not settle.
        /// </summary>
        private static (int Sign, EDecimal? Logarithm)? SignAndLogarithm(Entity side, (Number.Rational Base, Number.Rational Exponent)? power)
        {
            if (power is { } p)
                return SignOfAnUnbuiltPower(p) is { } sign
                    ? (sign, p.Exponent.ERational.ToEDecimal(OrderContext)
                        .Multiply(p.Base.ERational.Abs().ToEDecimal(OrderContext).Log(OrderContext), OrderContext))
                    : null;
            if (side is Number number && AsAReal(number) is { EDecimal: { IsFinite: true } real })
                return real.IsZero ? (0, null) : (real.Sign, real.Abs().Log(OrderContext));
            return null;
        }

        /// <summary>The working precision of <see cref="SignAndLogarithm"/>: twenty digits past the decimals'.</summary>
        [Core.ConstantField] private static readonly EContext OrderContext = EContext.ForPrecision(120);

        /// <summary>The relative difference of two logarithms below which <see cref="OrderOfUnbuiltPowers"/> leaves them undecided.</summary>
        [Core.ConstantField] private static readonly EDecimal OrderTolerance = EDecimal.FromString("1e-90");

        partial record Greaterf
        {
            // Inequality comparisons are only defined for real numbers.
            // For non-real complex numbers, they evaluate to NaN.
            private protected override Entity IntrinsicCondition => 
                Left.In(MathS.Sets.R) & Right.In(MathS.Sets.R);
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (a, b) => (a, b) switch
                    {
                        (Number numLeft, Number numRight) when AsAReal(numLeft) is { } reLeft && AsAReal(numRight) is { } reRight
                            => Ordered(Left, Right, reLeft, reRight) is { } sign ? (Entity)(sign > 0) : null,
                        (Number numLeft, Number numRight) => MathS.NaN,
                        _ when AngouriMath.Core.Sets.Cardinality.IsSize(a) || AngouriMath.Core.Sets.Cardinality.IsSize(b) => AngouriMath.Core.Sets.Cardinality.Compare(a, b, static sign => sign > 0, isExact),
                        _ when OrderOfUnbuiltPowers(a, b) is { } sign => sign > 0,
                        // See Ordered: a side only rounding made a number stays written. https://github.com/asc-community/AngouriMath/issues/2775
                        _ when a.IsConstant && b.IsConstant && (RestsOnARounding(a) || RestsOnARounding(b)) && OrderByEnclosures(a, b) is { } sign => sign > 0,
                        _ => null
                    },
                    (@this, a, b) => ((Greaterf)@this).New(a, b), isExact);
        }

        partial record GreaterOrEqualf
        {
            // Inequality comparisons are only defined for real numbers.
            // For non-real complex numbers, they evaluate to NaN.
            private protected override Entity IntrinsicCondition => 
                Left.In(MathS.Sets.R) & Right.In(MathS.Sets.R);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (a, b) => (a, b) switch
                    {
                        (Number numLeft, Number numRight) when AsAReal(numLeft) is { } reLeft && AsAReal(numRight) is { } reRight
                            => Ordered(Left, Right, reLeft, reRight) is { } sign ? (Entity)(sign >= 0) : null,
                        (Number numLeft, Number numRight) => MathS.NaN,
                        _ when AngouriMath.Core.Sets.Cardinality.IsSize(a) || AngouriMath.Core.Sets.Cardinality.IsSize(b) => AngouriMath.Core.Sets.Cardinality.Compare(a, b, static sign => sign >= 0, isExact),
                        _ when OrderOfUnbuiltPowers(a, b) is { } sign => sign >= 0,
                        // See Ordered: a side only rounding made a number stays written. https://github.com/asc-community/AngouriMath/issues/2775
                        _ when a.IsConstant && b.IsConstant && (RestsOnARounding(a) || RestsOnARounding(b)) && OrderByEnclosures(a, b) is { } sign => sign >= 0,
                        _ => null
                    },
                    (@this, a, b) => ((GreaterOrEqualf)@this).New(a, b), isExact);
        }

        partial record Lessf
        {
            // Inequality comparisons are only defined for real numbers.
            // For non-real complex numbers, they evaluate to NaN.
            private protected override Entity IntrinsicCondition => 
                Left.In(MathS.Sets.R) & Right.In(MathS.Sets.R);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (a, b) => (a, b) switch
                    {
                        (Number numLeft, Number numRight) when AsAReal(numLeft) is { } reLeft && AsAReal(numRight) is { } reRight
                            => Ordered(Left, Right, reLeft, reRight) is { } sign ? (Entity)(sign < 0) : null,
                        (Number numLeft, Number numRight) => MathS.NaN,
                        _ when AngouriMath.Core.Sets.Cardinality.IsSize(a) || AngouriMath.Core.Sets.Cardinality.IsSize(b) => AngouriMath.Core.Sets.Cardinality.Compare(a, b, static sign => sign < 0, isExact),
                        _ when OrderOfUnbuiltPowers(a, b) is { } sign => sign < 0,
                        // See Ordered: a side only rounding made a number stays written. https://github.com/asc-community/AngouriMath/issues/2775
                        _ when a.IsConstant && b.IsConstant && (RestsOnARounding(a) || RestsOnARounding(b)) && OrderByEnclosures(a, b) is { } sign => sign < 0,
                        _ => null
                    },
                    (@this, a, b) => ((Lessf)@this).New(a, b), isExact);
        }

        partial record LessOrEqualf
        {
            // Inequality comparisons are only defined for real numbers.
            // For non-real complex numbers, they evaluate to NaN.
            private protected override Entity IntrinsicCondition => 
                Left.In(MathS.Sets.R) & Right.In(MathS.Sets.R);
            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Left, Right,
                    (a, b) => (a, b) switch
                    {
                        (Number numLeft, Number numRight) when AsAReal(numLeft) is { } reLeft && AsAReal(numRight) is { } reRight
                            => Ordered(Left, Right, reLeft, reRight) is { } sign ? (Entity)(sign <= 0) : null,
                        (Number numLeft, Number numRight) => MathS.NaN,
                        _ when AngouriMath.Core.Sets.Cardinality.IsSize(a) || AngouriMath.Core.Sets.Cardinality.IsSize(b) => AngouriMath.Core.Sets.Cardinality.Compare(a, b, static sign => sign <= 0, isExact),
                        _ when OrderOfUnbuiltPowers(a, b) is { } sign => sign <= 0,
                        // See Ordered: a side only rounding made a number stays written. https://github.com/asc-community/AngouriMath/issues/2775
                        _ when a.IsConstant && b.IsConstant && (RestsOnARounding(a) || RestsOnARounding(b)) && OrderByEnclosures(a, b) is { } sign => sign <= 0,
                        _ => null
                    },
                    (@this, a, b) => ((LessOrEqualf)@this).New(a, b), isExact);
        }

        partial record Set
        {
            partial record Inf
            {
                // Set membership is always defined for any element and set
                private protected override Entity IntrinsicCondition => True;
                /// <inheritdoc/>
                protected override Entity InnerSimplify(bool isExact)
                {
                    var (element, set) = isExact ? (Element, SupSet) : SetOperators.WithOneSpelling(Element, SupSet);
                    // A constant in an interval is decided as written, before its parts are evaluated:
                    // two spellings of an end evaluate to decimals that can differ in the last digit.
                    // https://github.com/asc-community/AngouriMath/issues/2732
                    return SupSet is Interval interval && !Element.Vars.Any() && interval.TryContains(Element, out var inside)
                        ? (inside ? True : False)
                        : ExpandOnTwoArguments(element, set,
                        (a, b) => (a, b) switch
                        {
                            // Evaluated, a member written otherwise than the element is a decimal
                            // apart from the element's in the last digits, and is not decided by it:
                            // the written set is asked instead.
                            (Number or FiniteSet, FiniteSet listed) when !isExact && !listed.TryContains(a, out _) && ContainsAsWritten() is { } written => written,
                            (var el, Set within) when !(isExact && IsAMemberByRounding(el, within)) && within.TryContains(el, out var contains) => contains,
                            // A whole number, by what the quantifiers around it establish, is in
                            // ZZ* where it is not negative. https://github.com/asc-community/AngouriMath/issues/1409
                            (var el, Set within) when Functions.Boolean.QuantifierFacts.MembershipAsComparison(el, within) is { } comparison
                                => comparison.InnerSimplified(isExact),
                            _ => null
                        },
                        (@this, a, b) => ((Inf)@this).New(a, b), isExact, propagateSet: false);
                }

                /// <summary>
                /// Whether a constant element is in a finite set, decided on what they
                /// are written as rather than on their evaluations, which round each member on its
                /// own: <c>sqrt(8) in { 2 sqrt(2) }</c> evaluated to <c>False</c>.
                /// https://github.com/asc-community/AngouriMath/issues/2755
                /// </summary>
                private Entity? ContainsAsWritten()
                {
                    if (Element.Vars.Count != 0)
                        return null;
                    return (SupSet as FiniteSet ?? SupSet.InnerSimplified as FiniteSet) is { } written
                        && written.TryContains(Element, out var contains) ? contains : null;
                }
            }

            partial record Subsetf
            {
                // A statement about two sets: a number or a truth value on either side is not
                // one, the way an inequality is NaN off the real line.
                private protected override Entity IntrinsicCondition => True;
                /// <inheritdoc/>
                protected override Entity InnerSimplify(bool isExact)
                {
                    var (sub, super) = isExact ? (Sub, Super) : SetOperators.WithOneSpelling(Sub, Super);
                    return ExpandOnTwoArguments(sub, super,
                        (a, b) => (a, b) switch
                        {
                            (Number or Boolean, _) or (_, Number or Boolean) => MathS.NaN,
                            _ => SetOperators.Subset(a, b, isExact),
                        },
                        (@this, a, b) => ((Subsetf)@this).New(a, b), isExact, propagateSet: false);
                }
            }
        }

        partial record Dividesf
        {
            // Divisibility is a statement about integers; over anything else it is NaN, the way
            // an inequality is over a non-real number.
            private protected override Entity IntrinsicCondition
                => Divisor.In(MathS.Sets.Z) & Dividend.In(MathS.Sets.Z);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Divisor, Dividend,
                    (a, b) => (a, b) switch
                    {
                        // 0 divides b exactly when b is 0: b = k * 0 has a solution only then.
                        (Integer divisor, Integer dividend) when divisor.EInteger.IsZero
                            => dividend.EInteger.IsZero ? True : False,
                        (Integer divisor, Integer dividend)
                            => dividend.EInteger.Remainder(divisor.EInteger).IsZero ? True : False,
                        // A prime p divides binomial(p, k) for a whole k with 0 < k < p, where the
                        // quantifiers around establish those facts. Sullivan and Mackey's Prob 8.9.24.
                        // https://github.com/asc-community/AngouriMath/issues/1409
                        (_, Binomialf(var upper, var lower)) when a == upper
                            && Functions.Boolean.QuantifierFacts.PrimeDividesItsBinomial(a, lower) => True,
                        // And the binomial theorem modulo that prime: p divides (a + 1)^p - a^p - 1.
                        // Sullivan and Mackey's Prob 8.9.25.
                        (not Number, _) when Functions.Boolean.QuantifierFacts.PrimeDividesByTheBinomialTheorem(a, b) => True,
                        (Number, Number) => MathS.NaN,
                        _ => null
                    },
                    (@this, a, b) => ((Dividesf)@this).New(a, b), isExact);
        }

        partial record Congruentf
        {
            // A congruence is a statement about integers, like divisibility; over anything else
            // it is NaN.
            private protected override Entity IntrinsicCondition
                => Left.In(MathS.Sets.Z) & Right.In(MathS.Sets.Z) & Modulus.In(MathS.Sets.Z);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
            {
                var left = Left.InnerSimplified(isExact);
                var right = Right.InnerSimplified(isExact);
                var modulus = Modulus.InnerSimplified(isExact);
                if (left.IsNaN || right.IsNaN || modulus.IsNaN)
                    return MathS.NaN;
                return Decide(left, right, modulus) ?? New(left, right, modulus);
            }

            // Decided where n | a - b is: for numbers outright, and for symbols where a - b is a
            // polynomial every term of which the modulus divides -- (n - a)^2 = a^2 (mod n) has
            // the difference n^2 - 2 a n, and (x + y)^5 = x^5 + y^5 (mod 5) a difference whose
            // every coefficient is a multiple of 5. Where the coefficients are not all multiples
            // the congruence may still hold for particular values, so nothing is said.
            private static Entity? Decide(Entity left, Entity right, Entity modulus)
            {
                switch (left, right, modulus)
                {
                    case (Integer a, Integer b, Integer n):
                        return n.EInteger.IsZero
                            ? a.EInteger.Equals(b.EInteger) ? Boolean.True : Boolean.False
                            : a.EInteger.Subtract(b.EInteger).Remainder(n.EInteger).IsZero ? Boolean.True : Boolean.False;
                    case (Number, Number, Number):
                        return MathS.NaN;
                }
                // (a + b)^p = a^p + b^p (mod p) for a prime p the quantifiers around establish,
                // by the binomial theorem. Sullivan and Mackey's Prob 8.9.25.
                // https://github.com/asc-community/AngouriMath/issues/1409
                if (modulus is not Number && Functions.Boolean.QuantifierFacts.PrimeDividesByTheBinomialTheorem(modulus, left - right))
                    return Boolean.True;
                var difference = (left - right).InnerSimplified;
                if (difference is Integer whole && modulus is Integer m)
                    return m.EInteger.IsZero
                        ? whole.EInteger.IsZero ? Boolean.True : Boolean.False
                        : whole.EInteger.Remainder(m.EInteger).IsZero ? Boolean.True : Boolean.False;
                if (difference.Complexity > LargestDifferenceRead)
                    return null;
                var variables = difference.Vars.Concat(modulus.Vars).Distinct()
                    .OrderBy(v => v.Name, System.StringComparer.Ordinal).ToArray();
                if (variables.Length == 0 || variables.Length > MultivariatePolynomial.MaxVariables)
                    return null;
                var indices = new Dictionary<Variable, int>();
                for (var i = 0; i < variables.Length; i++)
                    indices[variables[i]] = i;
                if (MultivariatePolynomial.TryParse(difference, indices) is not { } polynomial)
                    return null;
                if (polynomial.IsZero)
                    return Boolean.True;
                if (modulus is Integer integerModulus && !integerModulus.EInteger.IsZero)
                    return polynomial.Terms.All(term => term.Value.IsInteger() && term.Value.Numerator.Remainder(integerModulus.EInteger).IsZero)
                        ? Boolean.True : null;
                if (MultivariatePolynomial.TryParse(modulus, indices) is { IsZero: false, IsConstant: false } divisor)
                    return polynomial.DivideExact(divisor, out _) is not null ? Boolean.True : null;
                return null;
            }

            // The polynomial route expands the difference, which is worth doing for the sizes a
            // congruence is written at and not for an expression that arrives as a byproduct.
            private const int LargestDifferenceRead = 2048;
        }

        partial record Quantifier
        {
            // A quantified statement has a truth value wherever its body does at every member;
            // it is decided or left as written, never NaN on its own account.
            private protected override Entity IntrinsicCondition => True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
            {
                var over = Over.InnerSimplified(isExact);
                // A body in which a rule reads what the quantifiers establish, that p is prime
                // or that 0 < k < p, is decided with those facts in scope.
                // https://github.com/asc-community/AngouriMath/issues/1409
                if (Functions.Boolean.QuantifierFacts.Decide(Kind, Var, over, Body, isExact) is var (verdict, decided))
                    return IsOfItsBody(verdict) ? verdict ?? New(Var, over, decided) : OfTheBodyAsWritten();
                var body = Body.InnerSimplified(isExact);
                return Functions.Boolean.Quantifiers.Decide(Kind, Var, over, body, isExact) is var found && IsOfItsBody(found)
                    ? found ?? New(Var, over, body) : OfTheBodyAsWritten();

                // A limit or an integral with the name in it is simplified to its general form, and can be another number at
                // some members: the limit of x t at +oo is x oo, and 0 at 0. A member that the general form has as a witness,
                // or as a counterexample, is one of the body, and a verdict on every member is not read off it.
                // https://github.com/asc-community/AngouriMath/issues/3220
                bool IsOfItsBody(Entity? verdict)
                    => verdict == (Kind == Functions.Boolean.Quantifiers.Kind.Some ? True : Kind == Functions.Boolean.Quantifiers.Kind.All ? False : null) && verdict is { }
                       || Var is not Variable x || !Functions.Algebra.AnalyticalSolving.InfiniteTerms.HoldsALimitThatIsInfiniteInGeneral(Body, x)
                       || Functions.Algebra.AnalyticalSolving.InfiniteTerms.AreTheirGeneralFormOver(Body, x, over, isExact);

                Entity OfTheBodyAsWritten() => Functions.Boolean.Quantifiers.Decide(Kind, Var, over, Body, isExact) ?? New(Var, over, Body);
            }

            private Functions.Boolean.Quantifiers.Kind Kind => this switch
            {
                Forallf => Functions.Boolean.Quantifiers.Kind.All,
                Existsf => Functions.Boolean.Quantifiers.Kind.Some,
                _ => Functions.Boolean.Quantifiers.Kind.Unique,
            };
        }

        partial record Cardf
        {
            // A cardinality is defined for every set; what it is not is always a number here.
            private protected override Entity IntrinsicCondition => True;

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        // {x, 1} has two elements unless x is 1, so a set is counted once its
                        // elements are numbers, which are distinct exactly when unequal -- or
                        // listed sets of such, which are compared by their members: { 1, {} }
                        // has two members and { {} } has one (Sullivan and Mackey's §3.3.7).
                        FiniteSet finite when finite.All(Countable)
                            => Integer.Create(finite.Count),
                        // A power set of a counted set has 2^n members.
                        Powersetf(var of) when MathS.Sets.Card(of).InnerSimplified(isExact) is Integer { EInteger: var counted }
                            && counted.Sign >= 0 && counted.CanFitInInt32()
                            => Integer.Create(EInteger.One.ShiftLeft(counted.ToInt32Checked())),
                        // An infinite set's size is an aleph, or a power of 2 of one: card(ZZ) is
                        // aleph(0) and card(RR) is 2^aleph(0), Sullivan and Mackey's §7.6.
                        // https://github.com/asc-community/AngouriMath/issues/1409
                        _ when AngouriMath.Core.Sets.Cardinality.Of(a, isExact) is { } size => size,
                        // An interval with numeric ends: one point, or none; a proper interval is
                        // the size of the reals, above.
                        Interval { Left: Real left, Right: Real right } interval => left.EDecimal.CompareTo(right.EDecimal) switch
                        {
                            > 0 => Integer.Zero,
                            0 => interval.LeftClosed && interval.RightClosed ? Integer.One : Integer.Zero,
                            _ => null
                        },
                        _ => null
                    },
                    // Not propagated into the set: card({1, 2}) is a count of the set, not a
                    // set of counts.
                    (@this, a) => ((Cardf)@this).New(a), isExact, propagateSet: false);

            private static bool Countable(Entity element)
                => element is Number || element is FiniteSet listed && listed.All(Countable);
        }

        partial record Valuationf
        {
            // Defined for a whole n and a prime p; the sign of n does not enter.
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.Z) & Prime.In(MathS.Sets.Primes);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Argument, Prime,
                    (n, p) => (n, p) switch
                    {
                        (Integer whole, Integer prime) when Functions.Primes.IsPrime(prime.EInteger) is { } isPrime
                            => !isPrime ? MathS.NaN
                            : whole.EInteger.IsZero ? Real.PositiveInfinity
                            : Integer.Create(Multiplicity(whole.EInteger.Abs(), prime.EInteger)),
                        (Number, Number) => MathS.NaN,
                        _ => null
                    },
                    (@this, n, p) => ((Valuationf)@this).New(n, p), isExact);

            private static EInteger Multiplicity(EInteger n, EInteger p)
            {
                var count = EInteger.Zero;
                while (n.Remainder(p).IsZero)
                {
                    n = n.Divide(p);
                    count += 1;
                }
                return count;
            }
        }

        partial record Primef
        {
            // The n-th prime is defined for a positive whole n; nothing else indexes the primes.
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.PositiveIntegers);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        // The table of primes is built as far as it is asked for, and a very
                        // large index is left as written rather than built towards.
                        Integer { EInteger.Sign: > 0 } index when index.EInteger.CompareTo(EInteger.FromInt32(LargestIndex)) <= 0
                            => Functions.Primes.GetPrime(index.EInteger.ToInt32Checked() - 1),
                        Integer { EInteger.Sign: > 0 } => null,
                        Number => MathS.NaN,
                        _ => null
                    },
                    (@this, a) => ((Primef)@this).New(a), isExact);

            /// <summary>How far the table of primes is built for an index.</summary>
            private const int LargestIndex = 1000000;
        }

        partial record Mobiusf
        {
            // Defined on the positive integers, as are the other functions of a factorisation.
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.PositiveIntegers);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => OfAFactorization(a, factors => factors.Any(factor => factor.Power > 1) ? Integer.Zero
                        : factors.Count % 2 == 0 ? Integer.One : Integer.MinusOne),
                    (@this, a) => ((Mobiusf)@this).New(a), isExact);
        }

        partial record PrimeFactorizationf
        {
            // Defined on the positive integers, as are the other functions of a factorisation.
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.PositiveIntegers);

            /// <inheritdoc/>
            // The node is its own value: at a positive integer it stays, holding the map, and it is
            // not a number at any other.
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Integer { EInteger.Sign: > 0 } => null,
                        Number => MathS.NaN,
                        _ => null
                    },
                    (@this, a) => ((PrimeFactorizationf)@this).New(a), isExact);
        }

        partial record Set
        {
            partial record PrimeFactorsf
            {
                private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.PositiveIntegers);

                /// <inheritdoc/>
                // Listed for a positive integer that factorises, and left as written for one that does not.
                protected override Entity InnerSimplify(bool isExact)
                    => ExpandOnOneArgument(Argument,
                        a => a switch
                        {
                            Integer { EInteger.Sign: > 0 } positive => positive.EInteger.TryFactorize() is { } factors
                                ? new FiniteSet(factors.Select(factor => (Entity)Integer.Create(factor.Prime)))
                                : null,
                            Number => MathS.NaN,
                            _ => null
                        },
                        (@this, a) => ((PrimeFactorsf)@this).New(a), isExact);
            }
        }

        partial record PrimeNuf
        {
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.PositiveIntegers);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => OfAFactorization(a, factors => Integer.Create(factors.Count)),
                    (@this, a) => ((PrimeNuf)@this).New(a), isExact);
        }

        partial record PrimeOmegaf
        {
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.PositiveIntegers);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => OfAFactorization(a, factors => Integer.Create(factors.Sum(factor => factor.Power))),
                    (@this, a) => ((PrimeOmegaf)@this).New(a), isExact);
        }

        partial record DivisorSigmaf
        {
            // Any complex order; the divisors are those of a positive integer.
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.PositiveIntegers);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnTwoArguments(Order, Argument,
                    (k, n) => k is Number ? OfAFactorization(n, factors => Multiplicatively(k, factors).InnerSimplified(isExact)) : null,
                    (@this, k, n) => ((DivisorSigmaf)@this).New(k, n), isExact);

            // The function is multiplicative: the product over the prime powers p^a dividing n of
            // 1 + p^k + p^(2k) + ... + p^(ak).
            private static Entity Multiplicatively(Entity order, List<(EInteger Prime, int Power)> factors)
                => factors.Select(factor => (Entity)Enumerable.Range(0, factor.Power + 1)
                        .Select(j => (Entity)Integer.Create(factor.Prime.Pow(j)).Pow(order))
                        .Aggregate((sum, term) => sum + term))
                    .Aggregate(Integer.One as Entity, (product, sum) => product * sum);
        }

        partial record PrimePif
        {
            // A count of the primes up to any real number.
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.R);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        Real { IsFinite: true } x when Functions.Primes.CountUpTo(x.EDecimal.RoundToExponent(EInteger.Zero, ERounding.Floor).ToEInteger()) is { } count
                            => Integer.Create(count),
                        Real => null,
                        Number => MathS.NaN,
                        _ => null
                    },
                    (@this, a) => ((PrimePif)@this).New(a), isExact);
        }

        /// <summary>
        /// A function of the factorisation of a positive integer; not a number for any other
        /// number, and left as written for an expression or an integer too large to factorise.
        /// </summary>
        private static Entity? OfAFactorization(Entity argument, System.Func<List<(EInteger Prime, int Power)>, Entity> function)
            => argument switch
            {
                Integer { EInteger.Sign: > 0 } positive => Functions.Primes.Factorization(positive.EInteger) is { } factors ? function(factors) : null,
                Number => MathS.NaN,
                _ => null
            };

        partial record Phif
        {
            // Euler's totient function is defined for all integers in this library.
            // For positive integers, it returns the standard φ(n) value.
            // For non-positive integers, this implementation extends the definition by returning 0.
            private protected override Entity IntrinsicCondition => Argument.In(MathS.Sets.Z);

            /// <inheritdoc/>
            protected override Entity InnerSimplify(bool isExact)
                => ExpandOnOneArgument(Argument,
                    a => a switch
                    {
                        // Left as written where the argument cannot be factorised, rather than throwing out of a
                        // simplification. https://github.com/asc-community/AngouriMath/issues/2342
                        Integer integer => integer.EInteger.TryPhi() is { } totient ? Integer.Create(totient) : null,
                        Number n => MathS.NaN,
                        // Under a quantifier that says that the exponent is whole and from 1 on, and only there: the
                        // facts are in scope while the body is evaluated, and not where it is simplified before.
                        // https://github.com/asc-community/AngouriMath/issues/3179
                        Powf(Integer, not Number) when Functions.Patterns.PhiFunctionRules(new Phif(a)) is var totient and not Phif => totient.InnerSimplified(isExact),
                        _ => null
                    },
                    (@this, a) => ((Phif)@this).New(a), isExact);
        }
    }
}
