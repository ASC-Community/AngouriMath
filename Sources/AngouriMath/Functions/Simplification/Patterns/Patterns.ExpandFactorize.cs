//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using AngouriMath.Core.Budgets;
using AngouriMath.Core.Multithreading;
using AngouriMath.Core.Transformations;
using PeterO.Numbers;
using static AngouriMath.Entity;

namespace AngouriMath.Functions
{
    internal static partial class Patterns
    {
        [AddressableRules]
        internal static Entity ExpandRules(Entity x) => x switch
        {
            Sinf(Sumf(var any1, var any2)) => new Sinf(any1) * new Cosf(any2) + new Sinf(any2) * new Cosf(any1),
            Sinf(Minusf(var any1, var any2)) => new Sinf(any1) * new Cosf(any2) - new Sinf(any2) * new Cosf(any1),
            // The cosine's, which were missing: cos(pi - x) + cos(x) did not reduce to 0 where
            // sin(pi - x) - sin(x) did. https://github.com/asc-community/AngouriMath/issues/2135
            Cosf(Sumf(var any1, var any2)) => new Cosf(any1) * new Cosf(any2) - new Sinf(any1) * new Sinf(any2),
            Cosf(Minusf(var any1, var any2)) => new Cosf(any1) * new Cosf(any2) + new Sinf(any1) * new Sinf(any2),

            _ => x
        };

        [AddressableRules]
        internal static Entity FactorizeRules(Entity x) => x switch
        {
            // {1}^2n - {2}^2m = ({1}^n - {2}^m) * ({1}^n + {2}^m).
            // Both exponents have to be even, or halving them introduces radicals and the
            // rule fires again on the factors it has just produced: x^2 - y^2 came back as
            // (sqrt(x) - sqrt(y)) * (sqrt(x) + sqrt(y)) * (x^1 + y^1). The halves are built
            // as integers rather than as const/2, which left an unevaluated 2/2 behind.
            //
            // And both bases have to commute, which two matrices need not: A^2 - B^2 is
            // (A - B)(A + B) only where A B = B A, and a number beside a matrix is added to
            // every entry. https://github.com/asc-community/AngouriMath/issues/2952
            Minusf(Powf(var any1, Integer const1), Powf(var any2, Integer const2))
                when const1.EInteger.IsEven && const2.EInteger.IsEven && PowersFactorAsNumbers(any1, any2) =>
                (new Powf(any1, Integer.Create(const1.EInteger / 2)) - new Powf(any2, Integer.Create(const2.EInteger / 2))) *
                (new Powf(any1, Integer.Create(const1.EInteger / 2)) + new Powf(any2, Integer.Create(const2.EInteger / 2))),

            Minusf(Powf(var any1, Integer(2)), Number const1) when !ProductsOfMatrices.MayBeAMatrix(any1) =>
                (any1 - new Powf(const1, Rational.Create(1, 2))) *
                (any1 + new Powf(const1, Rational.Create(1, 2))),

            // {1} * {2} + {1} * {3} = {1} * ({2} + {3})
            //
            // Out of either side of either product where the factor commutes with what it is
            // taken from, and otherwise out of the same side of both, to that side, where what
            // it is taken from is alike: A B + C A is not A (B + C), and B A + C A is (B + C) A.
            // https://github.com/asc-community/AngouriMath/issues/2952
            Sumf(Mulf(var any1, var any2), Mulf(var any1a, var any3)) when any1 == any1a
                && (FactorCommutes(any1, any2, any3) || AreAlike(any2, any3)) => any1 * (any2 + any3),
            Sumf(Mulf(var any1, var any2), Mulf(var any3, var any1a)) when any1 == any1a && FactorCommutes(any1, any2, any3) => any1 * (any2 + any3),
            Sumf(Mulf(var any2, var any1), Mulf(var any1a, var any3)) when any1 == any1a && FactorCommutes(any1, any2, any3) => any1 * (any2 + any3),
            Sumf(Mulf(var any2, var any1), Mulf(var any3, var any1a)) when any1 == any1a && FactorCommutes(any1, any2, any3) => any1 * (any2 + any3),
            Sumf(Mulf(var any2, var any1), Mulf(var any3, var any1a)) when any1 == any1a && AreAlike(any2, any3) => (any2 + any3) * any1,
            // The 1 is a number, and a number added to a matrix is added to every entry: A + A B
            // is not A (1 + B).
            Sumf(var any1, Mulf(var any1a, var any2)) when any1 == any1a && FactorCommutes(any1, 1, any2) => any1 * (1 + any2),
            Sumf(var any1, Mulf(var any2, var any1a)) when any1 == any1a && FactorCommutes(any1, 1, any2) => any1 * (1 + any2),
            Sumf(Mulf(var any1, var any2), var any1a) when any1 == any1a && FactorCommutes(any1, 1, any2) => any1 * (1 + any2),
            Sumf(Mulf(var any2, var any1), var any1a) when any1 == any1a && FactorCommutes(any1, 1, any2) => any1 * (1 + any2),
            Sumf(var any1, var any1a) when any1 == any1a => 2 * any1,

            Minusf(Mulf(var any1, var any2), Mulf(var any1a, var any3)) when any1 == any1a
                && (FactorCommutes(any1, any2, any3) || AreAlike(any2, any3)) => any1 * (any2 - any3),
            Minusf(Mulf(var any2, var any1), Mulf(var any1a, var any3)) when any1 == any1a && FactorCommutes(any1, any2, any3) => any1 * (any2 - any3),
            Minusf(Mulf(var any1, var any2), Mulf(var any3, var any1a)) when any1 == any1a && FactorCommutes(any1, any2, any3) => any1 * (any2 - any3),
            Minusf(Mulf(var any2, var any1), Mulf(var any3, var any1a)) when any1 == any1a && FactorCommutes(any1, any2, any3) => any1 * (any2 - any3),
            Minusf(Mulf(var any2, var any1), Mulf(var any3, var any1a)) when any1 == any1a && AreAlike(any2, any3) => (any2 - any3) * any1,
            Minusf(var any1, Mulf(var any1a, var any2)) when any1 == any1a && FactorCommutes(any1, 1, any2) => any1 * (1 - any2),
            Minusf(var any1, Mulf(var any2, var any1a)) when any1 == any1a && FactorCommutes(any1, 1, any2) => any1 * (1 - any2),
            Minusf(Mulf(var any1, var any2), var any1a) when any1 == any1a && FactorCommutes(any1, 1, any2) => any1 * (any2 - 1),
            Minusf(Mulf(var any2, var any1), var any1a) when any1 == any1a && FactorCommutes(any1, 1, any2) => any1 * (any2 - 1),
            Minusf(var any1, var any1a) when any1 == any1a => ProductsOfMatrices.MinusItself(any1),

            // a ^ b * c ^ b = (a * c) ^ b
            //
            // Guarded like its twin in PowerRules, which is where this identity is written
            // out and explained: true for a whole b whatever the signs, and for positive
            // real bases whatever the exponent, and false outside those two --
            // sqrt(x) * sqrt(y) became sqrt(x * y), which at x = y = -1 is 1 where the
            // product is -1. https://github.com/asc-community/AngouriMath/issues/801
            //
            // Nor for two matrices, which need not commute: A^2 B^2 is not (A B)^2.
            // https://github.com/asc-community/AngouriMath/issues/2952
            Mulf(Powf(var any1, var any2), Powf(var any3, var any2a))
                when any2 == any2a
                     && (any2 is Integer
                         || (any1.Evaled is Real { IsPositive: true }
                             && any3.Evaled is Real { IsPositive: true }))
                     && PowersFactorAsNumbers(any1, any3, aNumberCommutes: true)
                => new Powf(any1 * any3, any2),

            Sumf or Minusf when CollectCommonFactors(x) is { } collected => collected,

            _ => x
        };


        /// <summary>
        /// Whether <paramref name="factor"/> may be taken out of a product with <paramref name="one"/> and one with
        /// <paramref name="other"/> whichever side of each it is on, as it may where none of the three may be a matrix.
        /// Where one may be (<see cref="ProductsOfMatrices.MayBeAMatrix"/>), a name beside it may stand for a matrix too,
        /// as <c>Simplify</c> reads it (https://github.com/asc-community/AngouriMath/issues/1237), and the answer has to
        /// hold either way: the factor is a number, or both of what it is taken from are. A matrix taken from two
        /// matrices is not, since <c>A B + C A</c> is not <c>A (B + C)</c>; nor from a number and a matrix together,
        /// since the number left beside the matrix in the sum is added to every entry of it, so <c>A x + A B</c> is not
        /// <c>A (x + B)</c>. Internal so the data form of this set asks the same question.
        /// https://github.com/asc-community/AngouriMath/issues/2952
        /// </summary>
        internal static bool FactorCommutes(Entity factor, Entity one, Entity other)
            => !(ProductsOfMatrices.MayBeAMatrix(factor) || ProductsOfMatrices.MayBeAMatrix(one)
                 || ProductsOfMatrices.MayBeAMatrix(other))
               || IsANumberBesideAMatrix(factor)
               || IsANumberBesideAMatrix(one) && IsANumberBesideAMatrix(other);

        /// <summary>
        /// Whether <paramref name="one"/> and <paramref name="other"/> are of one kind, so that a factor on the same side
        /// of both comes out to that side: both matrices, both numbers, or both with names in them, which are read
        /// alike. <c>A B + A C</c> is <c>A (B + C)</c> and <c>B A + C A</c> is <c>(B + C) A</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2952
        /// </summary>
        internal static bool AreAlike(Entity one, Entity other)
            => ProductsOfMatrices.MayBeAMatrix(one)
                ? ProductsOfMatrices.MayBeAMatrix(other)
                : !ProductsOfMatrices.MayBeAMatrix(other) && IsANumberBesideAMatrix(one) == IsANumberBesideAMatrix(other);

        /// <summary>
        /// <paramref name="factor"/> taken out of the sum or difference <paramref name="node"/> of a product with
        /// <paramref name="one"/> and one with <paramref name="other"/>: to the left wherever it commutes with them
        /// (<see cref="FactorCommutes"/>), as it always was, and otherwise to the side it is on in both products, or
        /// <paramref name="node"/> unchanged where it is on different sides. The data form of the rules above, whose
        /// commutative pattern matches the factor on either side and so cannot say which.
        /// https://github.com/asc-community/AngouriMath/issues/2952
        /// </summary>
        internal static Entity CommonFactorOut(Entity node, Entity factor, Entity one, Entity other)
        {
            var inside = node is Minusf ? one - other : one + other;
            if (FactorCommutes(factor, one, other))
                return factor * inside;
            var (first, second) = node switch
            {
                Sumf(var a, var b) => (a, b),
                Minusf(var a, var b) => (a, b),
                _ => (node, node),
            };
            if (first is Mulf(var left1, var right1) && second is Mulf(var left2, var right2))
            {
                if (left1 == factor && left2 == factor)
                    return factor * inside;
                if (right1 == factor && right2 == factor)
                    return inside * factor;
            }
            return node;
        }

        /// <summary>
        /// Whether powers of <paramref name="one"/> and of <paramref name="other"/> may be factored as numbers': they
        /// are the same, and powers of one matrix commute, or neither may be a matrix. With
        /// <paramref name="aNumberCommutes"/>, as in <c>a^n b^n = (a b)^n</c>, they need only commute
        /// (<see cref="FactorCommutes"/>); the difference of squares needs both to be numbers, since a number beside a
        /// matrix in <c>(x - A)(x + A)</c> is added to every entry. https://github.com/asc-community/AngouriMath/issues/2952
        /// </summary>
        internal static bool PowersFactorAsNumbers(Entity one, Entity other, bool aNumberCommutes = false)
            => one == other
               || (aNumberCommutes
                   ? FactorCommutes(one, other, other)
                   : !ProductsOfMatrices.MayBeAMatrix(one) && !ProductsOfMatrices.MayBeAMatrix(other));

        // A number, whatever its names stand for: not a matrix, and no name in it.
        private static bool IsANumberBesideAMatrix(Entity expr)
            => expr is Number || !ProductsOfMatrices.MayBeAMatrix(expr) && expr.Vars.Count == 0;

        /// <summary>
        /// A three-term sum that is a perfect square with a radical in it.
        /// </summary>
        /// <remarks>
        /// Its own pass, run before <see cref="FactorizeRules"/> rather than as an arm of
        /// it. <c>Replace</c> walks bottom-up, so the common-factor rule reaches the inner
        /// <c>4 + 4*sqrt(x)</c> of <c>4 + 4*sqrt(x) + x</c> first and rewrites it to
        /// <c>4 * (1 + sqrt(x))</c> -- by the time the outer sum is looked at, the three
        /// terms this needs are no longer there. Ordering the arms within the switch does
        /// not help, because the two rules are looking at different nodes.
        /// https://github.com/asc-community/AngouriMath/issues/176
        /// </remarks>
        [AddressableRules]
        internal static Entity PerfectSquareRules(Entity x)
            => x is Sumf or Minusf && CollapseToPerfectSquare(x) is { } square ? square : x;

        /// <summary>
        /// <c>u + 2*sqrt(u)*sqrt(v) + v</c> collapses to <c>(sqrt(u) + sqrt(v))^2</c>, which
        /// is what <c>1 + sqrt(2x) + x/2</c> is.
        /// https://github.com/asc-community/AngouriMath/issues/176
        /// </summary>
        /// <remarks>
        /// <para>
        /// The identity itself is unconditional: <c>(sqrt(u) + sqrt(v))^2</c> expands to
        /// <c>u + 2*sqrt(u)*sqrt(v) + v</c> because <c>sqrt(u)^2</c> is <c>u</c> for every
        /// complex <c>u</c>. It is the *square of a principal root*, not the root of a
        /// square -- <c>sqrt(u^2) = u</c> is the false one, and holds only for a
        /// non-negative <c>u</c>. https://github.com/asc-community/AngouriMath/issues/752
        /// </para>
        /// <para>
        /// What cannot be trusted is the test for whether the cross term matches. Deciding
        /// it needs <see cref="Entity.Simplify"/>, and the simplifier equates
        /// <c>sqrt(x)*sqrt(y)</c> with <c>sqrt(x*y)</c>, which is false on the branch cuts:
        /// at <c>x = y = -1</c>, <c>x + 2*sqrt(x*y) + y</c> is 0 while
        /// <c>(sqrt(x) + sqrt(y))^2</c> is -4. Asked symbolically, this rule fired on that
        /// sum and produced a wrong answer.
        /// </para>
        /// <para>
        /// So the symbolic match only proposes, and a numeric check at sample points
        /// disposes. The points include negative values, which is where a branch-cut error
        /// shows and nowhere else, and every free variable is given a different one so that
        /// <c>x</c> and <c>y</c> cannot coincide into a case that happens to hold. The rule
        /// withdraws unless every sampled point agrees, so a variable it cannot evaluate at
        /// simply means no collapse.
        /// </para>
        /// <para>
        /// Restricted to sums that contain a radical, both because that is where the gap is
        /// -- a polynomial trinomial is collapsed by the rules above -- and to keep the cost
        /// of that <c>Simplify</c> off every three-term sum in every tree.
        /// </para>
        /// <para>Internal so that the data form of this set calls it rather than repeating it.</para>
        /// </remarks>
        /// <returns><see langword="null"/> when the sum is not a square, so the rule does not fire.</returns>
        internal static Entity? CollapseToPerfectSquare(Entity expr)
        {
            if (!expr.Nodes.Any(node => node is Powf(_, Rational and not Integer)))
                return null;
            var terms = Sumf.LinearChildren(expr).ToList();
            if (terms.Count != 3)
                return null;
            // A collapse has to survive AgreesNumerically, which needs a Complex at every sample
            // point. So a sum with free variables that does not evaluate to one -- a set inside a
            // radical, say -- can never fire this rule, and asking symbolically first only pays
            // for the refusal. Not a special case for sets: it is the same necessary condition
            // the rule already ends on, asked before the cost instead of after it.
            if (!EvaluableAtSamplePoints(expr))
                return null;

            for (var cross = 0; cross < 3; cross++)
            {
                var w = terms[cross];
                var p = new Powf(terms[(cross + 1) % 3], Rational.Create(1, 2));
                var q = new Powf(terms[(cross + 2) % 3], Rational.Create(1, 2));
                // Reject at sample points before paying for the symbolic test, which is the
                // whole cost of this rule. A term of the sum may be negative -- `-sqrt(2)` in
                // `a + b - sqrt(2)` -- and taking its square root builds `sqrt(-sqrt(2))`, a
                // nested radical over a negative number, which Simplify is very slow on. Twelve
                // of those per entry is eight seconds to answer "no".
                // https://github.com/asc-community/AngouriMath/issues/972
                var crossTerm = 2 * p * q;
                if (DiffersNumerically(crossTerm, w) && DiffersNumerically(crossTerm, -w))
                    continue;
                // The rewrite graph first, at the ceiling of rules that never enlarge: it proves
                // 2 * sqrt(2) * sqrt(3) and 2 * sqrt(6) equal in a millisecond where the symbolic
                // test below runs Simplify three times over radicals. A false from it is "not
                // proved", never "unequal", so the symbolic test still runs where the graph does
                // not reach, and the numeric check at the end disposes of both the same way.
                // The graph's first production caller -- #746 tier 2's item 5, measured here.
                var sign = Saturation.ProvesEqual(crossTerm, w, Saturation.SafeRules, PerfectSquareProofBudget) ? 1
                         : Saturation.ProvesEqual(crossTerm, -w, Saturation.SafeRules, PerfectSquareProofBudget) ? -1
                         : 0;
                if (sign == 0)
                {
                    var product = crossTerm.Simplify();
                    sign = (product - w).Simplify() == 0 ? 1
                         : (product + w).Simplify() == 0 ? -1
                         : 0;
                }
                var candidate = sign switch
                {
                    1 => new Powf((p + q).Simplify(), 2),
                    -1 => new Powf((p - q).Simplify(), 2),
                    _ => null,
                };
                if (candidate is { } square && AgreesNumerically(expr, square))
                    return square;
            }
            return null;
        }

        /// <summary>
        /// What the rewrite graph may spend proving a cross term equal to its candidate: two
        /// thousand steps and fifty milliseconds. On the corpus the safe ceiling saturates a
        /// term of this size in under a millisecond and a few dozen e-nodes, so this is a lid
        /// against the stall family rather than a working allowance, and is declared as one: a set
        /// <see cref="MathS.Settings.Budget"/> can only tighten it.
        /// https://github.com/asc-community/AngouriMath/issues/1200
        /// https://github.com/asc-community/AngouriMath/issues/2454
        /// </summary>
        [ConstantField] private static readonly WorkBudget PerfectSquareProofBudget
            = new() { Steps = 2_000, Time = TimeSpan.FromMilliseconds(50) };

        /// <summary>Sample points, negative first: a branch-cut error shows nowhere else.</summary>
        [ConstantField] private static readonly EDecimal[] PerfectSquareSamplePoints =
            { EDecimal.FromString("-1.7"), EDecimal.FromString("-0.6"),
              EDecimal.FromString("0.8"), EDecimal.FromString("2.3") };

        /// <summary>
        /// Whether the sum evaluates to a number at the sample points at all, which
        /// <see cref="AgreesNumerically"/> requires of any collapse this proposes.
        /// </summary>
        /// <remarks>
        /// A sum with no free variables is exempt, because <see cref="AgreesNumerically"/>
        /// exempts it too — it returns true without evaluating anything, so a rule that fires
        /// on a constant sum must not be stopped here.
        /// </remarks>
        private static bool EvaluableAtSamplePoints(Entity expr)
        {
            var variables = expr.Vars.ToList();
            if (variables.Count == 0)
                return true;
            Entity at = expr;
            for (var v = 0; v < variables.Count; v++)
                at = at.Substitute(variables[v], Real.Create(PerfectSquareSamplePoints[v % PerfectSquareSamplePoints.Length]));
            MultithreadingFunctional.ExitIfCancelled();
            return at.Evaled is Complex;
        }

        /// <summary>
        /// Whether two expressions are <i>demonstrably</i> different at
        /// <see cref="PerfectSquareSamplePoints"/>, used to drop a cross term before the
        /// symbolic test costs anything.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The asymmetry with <see cref="AgreesNumerically"/> is deliberate and is what makes
        /// this safe to put in front of the symbolic test: that one answers "may I keep this",
        /// so it refuses whatever it cannot evaluate; this one answers "may I drop this", so it
        /// refuses to drop whatever it cannot evaluate. A point it cannot reach is not evidence
        /// of difference, and a rule may not decline on evidence it does not have.
        /// </para>
        /// <para>
        /// Each evaluation checks for cancellation before it starts, as the other steps that can
        /// run long do. An evaluation is exact, and over coefficients like <c>b^335</c> one point
        /// is seconds of rational arithmetic: Rubi's <c>x^(7/2)/((a + b x^2)^2 (c + d x^2)^3)</c>
        /// spent a minute here after its budget had cancelled it.
        /// https://github.com/asc-community/AngouriMath/issues/718
        /// </para>
        /// </remarks>
        private static bool DiffersNumerically(Entity left, Entity right)
        {
            var variables = (left + right).Vars.ToList();
            for (var i = 0; i < PerfectSquareSamplePoints.Length; i++)
            {
                Entity a = left, b = right;
                for (var v = 0; v < variables.Count; v++)
                {
                    var point = PerfectSquareSamplePoints[(i + v) % PerfectSquareSamplePoints.Length];
                    a = a.Substitute(variables[v], Real.Create(point));
                    b = b.Substitute(variables[v], Real.Create(point));
                }
                MultithreadingFunctional.ExitIfCancelled();
                if (a.Evaled is not Complex left1)
                    return false;
                MultithreadingFunctional.ExitIfCancelled();
                if (b.Evaled is not Complex right1)
                    return false;
                var difference = (left1 - right1).Abs();
                if (difference is Real real && real.EDecimal.Abs()
                        .CompareTo(EDecimal.FromString("1e-12")) > 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Whether a proposed collapse is the same number as what it replaces, checked at
        /// <see cref="PerfectSquareSamplePoints"/> with each free variable offset from the
        /// last so that two of them never take the same value.
        /// </summary>
        private static bool AgreesNumerically(Entity original, Entity candidate)
        {
            var variables = original.Vars.ToList();
            if (variables.Count == 0)
                return true;
            for (var i = 0; i < PerfectSquareSamplePoints.Length; i++)
            {
                Entity before = original, after = candidate;
                for (var v = 0; v < variables.Count; v++)
                {
                    var point = PerfectSquareSamplePoints[(i + v) % PerfectSquareSamplePoints.Length];
                    before = before.Substitute(variables[v], Real.Create(point));
                    after = after.Substitute(variables[v], Real.Create(point));
                }
                // Checked before each evaluation, as in DiffersNumerically.
                MultithreadingFunctional.ExitIfCancelled();
                if (before.Evaled is not Complex left)
                    return false;
                MultithreadingFunctional.ExitIfCancelled();
                if (after.Evaled is not Complex right)
                    return false;
                var difference = (left - right).Abs();
                if (difference is not Real real || real.EDecimal.Abs()
                        .CompareTo(EDecimal.FromString("1e-12")) > 0)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Pulls a shared factor out of the terms of a sum: <c>a*c + a*d + b*c + b*d</c>
        /// becomes <c>a*(c + d) + b*(c + d)</c>, which the pairwise rules above close to
        /// <c>(a + b) * (c + d)</c> on the next pass.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The pairwise rules only ever see two adjacent terms of the sum tree, so a sum of
        /// four was left half-factored at <c>a*(c + d) + b*c + b*d</c> -- that is
        /// https://github.com/asc-community/AngouriMath/issues/531. Sums
        /// of two are left to those rules, which are older and better tested.
        /// </para>
        /// <para>Internal so the data form of this set calls it rather than repeating it.</para>
        /// </remarks>
        /// <returns><see langword="null"/> when no factor is shared, so the rule does not fire.</returns>
        internal static Entity? CollectCommonFactors(Entity expr)
        {
            var terms = Sumf.LinearChildren(expr).ToList();
            return terms.Count > 2 ? CollectOver(terms) : null;
        }

        private static Entity? CollectOver(IReadOnlyList<Entity> terms)
        {
            var factorsOf = terms.Select(term => Mulf.LinearChildren(term).ToList()).ToList();

            // The factor shared by the most terms, so the largest group comes out first.
            // Numbers are left alone: pulling a coefficient out only moves it about, and
            // the rules that gather coefficients are elsewhere.
            Entity? shared = null;
            var sharedBy = 1;
            foreach (var candidate in factorsOf.SelectMany(factors => factors).Distinct())
                if (candidate is not Number
                    && factorsOf.Count(factors => factors.Contains(candidate)) is var count
                    && count > sharedBy)
                    (shared, sharedBy) = (candidate, count);
            if (shared is null)
                return null;

            // Where a matrix is among them, a name may stand for one, as FactorCommutes says of two terms: a factor
            // that is not a number comes out of the same side of every term, past numbers only, and out of terms that
            // leave things of one kind behind. A B + A C + C A is not A (B + C + C), and A x + A y + A B is not
            // A (x + y + B). https://github.com/asc-community/AngouriMath/issues/2952
            var amongMatrices = ProductsOfMatrices.MayBeAMatrix(shared);
            for (var i = 0; !amongMatrices && i < factorsOf.Count; i++)
                if (factorsOf[i].Contains(shared))
                    foreach (var factor in factorsOf[i])
                        amongMatrices |= ProductsOfMatrices.MayBeAMatrix(factor);
            amongMatrices &= !IsANumberBesideAMatrix(shared);
            bool fromTheLeft = true, fromTheRight = true;

            var grouped = new List<Entity>();
            var rest = new List<Entity>();
            for (var i = 0; i < terms.Count; i++)
            {
                var factors = factorsOf[i];
                var at = factors.IndexOf(shared);
                if (at < 0)
                {
                    rest.Add(terms[i]);
                    continue;
                }
                factors.RemoveAt(at); // one occurrence only, so a^2 keeps an a behind
                for (var j = 0; amongMatrices && j < factors.Count; j++)
                    if (!IsANumberBesideAMatrix(factors[j]))
                    {
                        if (j < at) fromTheLeft = false;
                        else fromTheRight = false;
                    }
                grouped.Add(factors.Count == 0 ? 1 : factors.Aggregate((left, right) => left * right));
            }
            if (amongMatrices && !fromTheLeft && !fromTheRight)
                return null;
            for (var i = 1; amongMatrices && i < grouped.Count; i++)
                if (!AreAlike(grouped[i], grouped[0]))
                    return null;

            var collected = fromTheLeft ? shared * Sumf.Sum(grouped) : Sumf.Sum(grouped) * shared;
            // Every recursion drops at least the two terms just grouped, so this ends.
            return rest.Count == 0 ? collected : collected + (CollectOver(rest) ?? Sumf.Sum(rest));
        }
    }
}
