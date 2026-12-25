//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Multithreading;
using PeterO.Numbers;
using System;
using System.Collections.Generic;
using System.Linq;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra
{
    partial class LimitFunctional
    {
        /// <summary>
        /// A vanishing function written as the vanishing argument it is equivalent to, where
        /// that argument is what vanishes. <c>sin(u) / u</c>, <c>tan(u) / u</c>,
        /// <c>arcsin(u) / u</c> and <c>arctan(u) / u</c> all tend to 1 as u tends to 0, so one
        /// may be written for the other in a product or a quotient without changing its limit.
        /// </summary>
        /// <remarks>
        /// The argument's own limit is what the equivalence needs, not the function's. sin(x)
        /// vanishes at pi as surely as at 0 and is not equivalent to x there -- it is equivalent
        /// to pi - x -- so rewriting it as x turned <c>lim x-&gt;pi sin(x) / (x - pi)</c>, which
        /// is -1, into pi / 0.
        /// </remarks>
        private static Entity EquivalenceRules(Entity expr, Variable x, Entity dest, ApproachFrom side)
            => expr is (Sinf or Tanf or Arcsinf or Arctanf)
               && EvalAssumingContinuous(expr.DirectChildren[0].Limit(x, dest, side)) == 0
                ? expr.DirectChildren[0]
                // ln(u) is equivalent to u - 1 where u tends to 1, as sin(f) is to f where f tends to 0: ln(1 + v) / x
                // at 0 from the right with v = ln(sin(x) / x) / ln(x) is v / x, which is 0, and was left unevaluated,
                // its quotient 0/0 and l'Hopital's derivatives too large to take. A 1 written as a term is taken off
                // rather than left as 1 + v - 1, which the descent reads as a sum. Not the logarithm of a power, which is
                // read as a product, and cos(x)^ln(x) - 1 over x^2 ln(x) at 0 is not answered where
                // ln(x) ln(cos(x)) over it is -1/2.
                : expr is Logf(var @base, var antilogarithm) && @base == MathS.e && antilogarithm is not Powf && antilogarithm.ContainsNode(x)
                  && EvalAssumingContinuous(antilogarithm.Limit(x, dest, side)) == 1
                ? antilogarithm switch
                {
                    Sumf(var one, var rest) when one == Integer.One => rest,
                    Sumf(var rest, var one) when one == Integer.One => rest,
                    Minusf(var one, var rest) when one == Integer.One => -rest,
                    _ => antilogarithm - 1
                }
                : expr;
        /// <summary>
        /// What <paramref name="expr"/>, a limit or a part of one, evaluates to, without the condition it holds under, which
        /// <see cref="WhereItIsTheLimit"/> gives back to the limit asked for where that depends on it.
        /// </summary>
        internal static Entity EvalAssumingContinuous(Entity expr) =>
            expr.Evaled switch
            {
                Providedf(var inner, var condition) => WithoutTheCondition(inner, condition),
                // Nor does the evaluation cancel symbols: ln(a / a) is 0 for every a it has a value for.
                // https://github.com/asc-community/AngouriMath/issues/3067
                var x => x is not Number && WhereItVanishes(x) is Vanishes.Always ? Integer.Zero : x
            };
        /// <summary>
        /// How close in the approach is sampled when asking whether a function stays real on
        /// the way to its destination. Powers of ten rather than a fixed step, because what
        /// matters is near and not evenly spaced: <c>sqrt(x - 1)</c> is real just to the left
        /// of 2 and not just to the left of 1, and only the nearer samples tell those apart.
        /// </summary>
        /// <remarks>
        /// It stops at a thousandth, and the reason is cost rather than principle. The sample
        /// point goes into the expression, and an expression may put it in an exponent:
        /// <c>(1 + x)^(1/x)</c> at 1e-9 is <c>1.000000001</c> raised to a billion, evaluated
        /// at a hundred digits, and asking that six times on every limit the machinery takes
        /// turned a 20 ms limit into a timeout.
        /// <para/>
        /// Sampling less far in only ever *misses* a function that leaves the reals nearer the
        /// destination than this reaches, and a miss leaves the limit answered exactly as it
        /// was before. The guard withdraws on evidence and never on the absence of it, so the
        /// cheap end of that trade is the safe one.
        /// </remarks>
        [ConstantField] private static readonly int[] ApproachScales = { 1, 2, 3 };

        /// <summary>
        /// Whether the expression takes values outside the reals on the way in. Under a real
        /// codomain such a limit has no value, rather than the value its complex continuation
        /// approaches.
        /// </summary>
        /// <remarks>
        /// <c>lim x-&gt;0- ln(x)</c> is the plain case: the logarithm of a negative real is
        /// <c>ln|x| + i*pi</c>, and answering <c>-oo</c> reports the magnitude of something
        /// that is not a real number at any point of the approach.
        /// <para/>
        /// Decided by sampling rather than symbolically, and deliberately: what is being asked
        /// is whether the function *takes* non-real values near a point, which no property of
        /// the tree answers. The direction of error is chosen too. A sample that cannot be
        /// evaluated, or that comes back non-finite, is passed over rather than counted, and an
        /// expression carrying a second variable is not judged at all -- so the answer is only
        /// ever "yes, demonstrably" or "not shown", and a limit is withdrawn on evidence.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/719">#719</a>
        /// </remarks>
        private static bool LeavesTheRealsOnTheApproach(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (expr.Vars.Count() != 1)
                return false;
            var towardsNegative = side is ApproachFrom.Left;
            if (!dest.IsFinite)
                towardsNegative = dest.Evaled is Real { IsNegative: true };
            foreach (var scale in ApproachScales)
            {
                var ten = EInteger.FromInt32(10).Pow(scale);
                Entity point;
                if (dest.IsFinite)
                {
                    var step = (Entity)Rational.Create(EInteger.One, ten);
                    point = towardsNegative ? dest - step : dest + step;
                }
                else
                {
                    var far = (Entity)Integer.Create(ten);
                    point = towardsNegative ? -far : far;
                }
                if (expr.Substitute(x, point).Evaled is not Complex value || !value.IsFinite)
                    continue;
                var imaginary = value.ImaginaryPart.EDecimal.Abs();
                var real = value.RealPart.EDecimal.Abs();
                // Relative, since the point may be evaluated at a scale where an absolute
                // threshold means nothing, and a rounding artefact must not withdraw a limit.
                if (imaginary.GreaterThan(EDecimal.Create(1, -6).Multiply(EDecimal.Max(real, EDecimal.One, null))))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Whether the reading in force is of real-valued functions, in which case a limit
        /// reached only through the complex plane is not one.
        /// </summary>
        internal static bool RealCodomainWithdraws(Entity expr, Variable x, Entity dest, ApproachFrom side)
            => MathS.Settings.Codomain.Value is AngouriMath.Core.Domain.Real
               && LeavesTheRealsOnTheApproach(expr, x, dest, side);

        /// <remarks>
        /// Each part is asked from the side of the limit. The equivalence of a sine and its argument holds on one side
        /// of the point as much as on both, so a one-sided limit needs its parts to vanish on its side alone; asked
        /// from both, (e^((x - 1)^ln(x)) - e^(-(x - 1)^ln(x))) / 2 at 1 from the right spent eight seconds on the left
        /// of its dividend, where (x - 1)^ln(x) is not real. The simpler part is asked first, since a part that does
        /// not vanish settles the question and a simple one is the cheaper to ask: the divisor of that quotient, a
        /// constant, but the dividend of (-1 - x) / (ln(2) / ln(x))^(x - 1) at 1 from the left, whose divisor takes
        /// seconds and is asked again by the descent.
        /// </remarks>
        private static Entity ApplyFirstRemarkable(Entity expr, Variable x, Entity dest, ApproachFrom side)
            => expr switch
            {
                Divf(var a, var b) div
                    when BothVanish(a.Complexity <= b.Complexity ? (a, b) : (b, a), x, dest, side)
                        => div.New(EquivalenceRules(a, x, dest, side), EquivalenceRules(b, x, dest, side)),

                // A product takes the substitution as much as a quotient does -- it is the ratio
                // of the two forms tending to 1 that licenses it, and that says nothing about
                // which of them the rest of the expression is written over. Only the quotient
                // had it, so lim x->0+ tan(x) * ln(x) went the long way round through l'Hopital's
                // rule and came back NaN, where the same limit written sin(x) * ln(x) is 0.
                Mulf(var a, var b)
                    when EquivalenceRules(a, x, dest, side) is var equivalentA
                      && EquivalenceRules(b, x, dest, side) is var equivalentB
                      && (!ReferenceEquals(equivalentA, a) || !ReferenceEquals(equivalentB, b))
                        => equivalentA * equivalentB,

                _ => expr
            };

        private static bool BothVanish((Entity First, Entity Second) parts, Variable x, Entity dest, ApproachFrom side)
            => EvalAssumingContinuous(parts.First.Limit(x, dest, side)) == 0
               && EvalAssumingContinuous(parts.Second.Limit(x, dest, side)) == 0;

        /// <summary>
        /// <see cref="ApplyFirstRemarkable"/> applied down the product-and-quotient spine
        /// rather than at the root alone.
        /// </summary>
        /// <remarks>
        /// The rule matches a product or a quotient whose own child is a vanishing sine, so a
        /// constant factor written to the left pushes that sine one level down and out of
        /// reach: <c>2 * sin(1/x) * x</c> parses as <c>(2 * sin(1/x)) * x</c>, whose children
        /// are a product and a variable. The descent then reads it as <c>0 * (+oo)</c> and is
        /// definite about it, while the same product written <c>sin(1/x) * x * 2</c> answers 2.
        /// Which side a caller writes a constant on is not a mathematical difference, and
        /// simplification produces either.
        /// <para/>
        /// **Not a plain <c>Replace</c>, and that is the whole of what keeps it sound.** The
        /// equivalence holds for a *factor* of the expression as a whole -- if <c>f/g -> 1</c>
        /// then <c>f*h</c> and <c>g*h</c> go to the same place -- and not for a term of a sum,
        /// where the difference between <c>f</c> and <c>g</c> is the entire answer. Rewriting
        /// the sine inside <c>(sin(x)/x - 1)/x^2</c> would answer 0 where the limit is -1/6.
        /// Stopping at anything that is not a product or a quotient keeps every rewrite to a
        /// factor of the whole.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/749">#749</a>
        /// </remarks>
        private static Entity ApplyFirstRemarkableOverFactors(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            var applied = ApplyFirstRemarkable(expr, x, dest, side);
            if (applied is not (Mulf or Divf))
                return applied;
            var left = ApplyFirstRemarkableOverFactors(applied.DirectChildren[0], x, dest, side);
            var right = ApplyFirstRemarkableOverFactors(applied.DirectChildren[1], x, dest, side);
            // Rebuilt only where a factor actually changed, so an expression the rule has
            // nothing to say about comes back as the very node it went in as, keeping whatever
            // the rest of the machinery has already cached against it.
            if (ReferenceEquals(left, applied.DirectChildren[0])
                && ReferenceEquals(right, applied.DirectChildren[1]))
                return applied;
            return applied is Mulf ? left * right : left / right;
        }

        private static Entity ApplySecondRemarkable(Entity expr, Variable x, Entity dest)
            => expr switch
            {
                // f(x)^g(x) for f(x) -> 1, g(x) -> +oo
                // => (1 + (f(x) - 1)) ^ g(x) = ((1 - (f(x) - 1)) ^ (1 / (f(x) - 1))) ^ (g(x) (f(x) - 1))
                // e ^ (g(x) * (f(x) - 1))
                Powf(var xPlusOne, var xPower) when
                xPlusOne.ContainsNode(x) && xPower.ContainsNode(x) &&
                EvalAssumingContinuous((xPlusOne - 1).Limit(x, dest)) == 0 && DivergesInMagnitude(xPower, x, dest) =>
                // The exponent as the quotient (f - 1) / (1/g), not the product g (f - 1): a 0/0 the descent hands to the
                // whole limit, where it read 0 * oo as NaN, and (cos(x))^(1/x^2) at 0, e^(-1/2), was NaN.
                MathS.e.Pow((xPlusOne - 1) / (1 / xPower)),

                // a(x)^n / b(x)^n, the same limit written as a quotient. The simplifier used
                // to gather this into (a/b)^n for us, which is how the shape reached the rule
                // above at all -- and that gathering is false across the branch cuts, since
                // sqrt(2)/sqrt(-3) is -0.8165i where (2/-3)^(1/2) is +0.8165i.
                // https://github.com/asc-community/AngouriMath/issues/802
                //
                // Read here instead, it is sound: a limit only needs the identity to hold in a
                // neighbourhood of the destination, and both bases are required to be
                // eventually positive on the way there -- where their arguments are both zero
                // and there is no turn of the argument to lose. That is checkable, which is
                // exactly what it is not in the simplifier, where the expression has no
                // destination to be near.
                Divf(Powf(var numeratorBase, var power), Powf(var denominatorBase, var powerAgain)) when
                power == powerAgain && numeratorBase.ContainsNode(x) && denominatorBase.ContainsNode(x)
                && power.ContainsNode(x)
                && IsEventuallyPositive(numeratorBase, x, dest) && IsEventuallyPositive(denominatorBase, x, dest)
                && EvalAssumingContinuous((numeratorBase / denominatorBase - 1).Limit(x, dest)) == 0
                && DivergesInMagnitude(power, x, dest) =>
                MathS.e.Pow((numeratorBase / denominatorBase - 1) / (1 / power)),

                _ => expr
            };

        /// <summary>
        /// Whether a base stays positive on the approach to <paramref name="dest"/>, which is
        /// what makes gathering a quotient of two powers into one power sound *here* when it
        /// is not sound in general: two positive bases have argument zero apiece, so their
        /// quotient's argument cannot leave the principal branch.
        /// </summary>
        internal static bool IsEventuallyPositive(Entity expr, Variable x, Entity dest)
        {
            var limit = EvalAssumingContinuous(expr.Limit(x, dest));
            return limit == Real.PositiveInfinity || limit is Real { IsPositive: true };
        }

        /// <summary>
        /// The sign an expression settles on approaching <paramref name="dest"/>: <c>1</c> where
        /// it stays positive, <c>-1</c> where it stays negative, <c>0</c> where neither can be
        /// read -- a limit of zero, a non-real one, or none at all.
        /// </summary>
        private static int SignOnTheApproach(Entity expr, Variable x, Entity dest)
        {
            var limit = EvalAssumingContinuous(expr.Limit(x, dest));
            if (limit == Real.PositiveInfinity) return 1;
            if (limit == Real.NegativeInfinity) return -1;
            return limit switch
            {
                Real { IsPositive: true } => 1,
                Real { IsNegative: true } => -1,
                _ => 0
            };
        }

        /// <summary>
        /// <see cref="SignOnTheApproach"/>, asked once per expression per approach. An
        /// <see cref="Entity"/> hashes structurally, so the same operand written the same way is
        /// the same key.
        /// </summary>
        private static int MemoisedSign(Entity expr, Approach approach)
        {
            var key = (approach.Dest, expr);
            if (signMemo is { } memo && memo.TryGetValue(key, out var known))
                return known;
            var sign = SignOnTheApproach(expr, approach.X, approach.Dest);
            if (signMemo is { } store)
                store[key] = sign;
            return sign;
        }

        /// <summary>
        /// How deep <see cref="MayGatherLogarithmsHere"/> may re-enter itself. It asks for a
        /// limit per operand, and those limits run the machinery the question was asked from.
        /// </summary>
        private const int MaxGatherLogarithmsDepth = 1;

        [System.ThreadStatic] private static int gatherLogarithmsDepth;

        /// <summary>
        /// The approach the limit machinery is currently reading an expression on, or
        /// <see langword="null"/> where an expression is being simplified on its own account.
        /// </summary>
        /// <remarks>
        /// This is the one thing a simplification rule cannot work out for itself and the limit
        /// machinery can: *where the expression is going*. <c>ln(a) + ln(b) = ln(a*b)</c> is
        /// false off the positive reals, so <c>Simplify</c> may not apply it to a symbol -- but
        /// on a stated approach the sign of each operand is decidable, and where the two signs
        /// agree the identity is exact. Without this the rule would have to be either unsound
        /// (as it was) or absent, and absent costs termination rather than coverage: the limit
        /// machinery's own expansion creates logarithm pairs that only this can put back
        /// together. https://github.com/asc-community/AngouriMath/issues/721
        /// <para/>
        /// Thread-static because the limit machinery is synchronous and every other setting here
        /// is; it is swapped rather than set, so a nested reading restores the outer one.
        /// </remarks>
        [System.ThreadStatic] private static Approach? currentApproach;

        /// <summary>
        /// A destination being approached, and the signs already established against it.
        /// </summary>
        /// <remarks>
        /// The memo is not an optimisation to be taken or left. The rule is asked once per match
        /// per candidate the simplifier generates, and it is asked about the *same* operands over
        /// and over: <c>lim x-&gt;-oo (x-5)^x / x^x</c> put the same pair to it 192 times. Each
        /// answer costs two limits, which run this whole machinery, so without the memo the
        /// #596 limit stops finishing inside the minute its own test allows it.
        /// </remarks>
        internal readonly record struct Approach(Variable X, Entity Dest);

        /// <summary>
        /// The signs already established, keyed by the destination they were established against
        /// as well as by the expression, and shared by every approach inside the outermost one.
        /// </summary>
        /// <remarks>
        /// A memo per approach is very nearly no memo at all: the limit machinery re-enters
        /// itself constantly and asks about the same operands each time -- one computation put
        /// the same pair to the rule 192 times, and each answer costs two limits, which run this
        /// whole machinery. It is dropped when the outermost approach is left, so nothing
        /// survives a call.
        /// </remarks>
        [System.ThreadStatic] private static Dictionary<(Entity Dest, Entity Expr), int>? signMemo;

        [System.ThreadStatic] private static int approachDepth;

        /// <summary>
        /// Whether an approach is being read, and so whether a simplification can answer
        /// otherwise than it would on its own account: <see cref="MayGatherLogarithmsHere"/> and
        /// <see cref="MayTakeLogOfPowerHere"/> fire only then.
        /// </summary>
        internal static bool IsReadingAnApproach => currentApproach is not null;

        /// <summary>
        /// States that <paramref name="x"/> is being read on its way to <paramref name="dest"/>,
        /// and returns the previous approach for <see cref="LeaveApproach"/> to put back.
        /// </summary>
        internal static Approach? EnterApproach(Variable x, Entity dest)
        {
            var previous = currentApproach;
            approachDepth++;
            signMemo ??= new();
            limitMemo ??= new();
            currentApproach = new Approach(x, dest);
            return previous;
        }

        /// <summary>
        /// Puts back what <see cref="EnterApproach"/> returned, and drops the memo once the
        /// outermost approach is left.
        /// </summary>
        internal static void LeaveApproach(Approach? previous)
        {
            currentApproach = previous;
            if (--approachDepth == 0)
                (signMemo, limitMemo, undecidedSteps) = (null, null, null);
        }

        /// <summary>
        /// Installs <paramref name="approach"/> as the current one and returns the previous, for
        /// the caller to put back.
        /// </summary>
        internal static Approach? SwapApproach(Approach? approach)
        {
            var previous = currentApproach;
            currentApproach = approach;
            return previous;
        }

        /// <summary>
        /// Whether the simplifier's logarithm gathering may fire here, which it may only while
        /// an approach is being read and only where the operands hold their sign on it.
        /// </summary>
        /// <remarks>
        /// The approach is withdrawn for the duration of the check, so that the limits it asks
        /// for cannot come back through this same door -- conservative, and it terminates.
        /// </remarks>
        internal static bool MayGatherLogarithmsHere(Entity left, Entity right, bool isDifference)
        {
            if (currentApproach is not { } approach || gatherLogarithmsDepth >= MaxGatherLogarithmsDepth)
                return false;
            gatherLogarithmsDepth++;
            var previous = SwapApproach(null);
            try
            {
                var leftSign = MemoisedSign(left, approach);
                if (leftSign == 0)
                    return false;
                var rightSign = MemoisedSign(right, approach);
                return isDifference ? leftSign == rightSign : leftSign == 1 && rightSign == 1;
            }
            finally { SwapApproach(previous); gatherLogarithmsDepth--; }
        }

        /// <summary>
        /// Whether <c>log_b(a^c) = c * log_b(a)</c> may be applied here, which it may only while
        /// an approach is being read, and only where <paramref name="base"/> holds a positive
        /// sign on it and <paramref name="exponent"/> is real along it.
        /// </summary>
        /// <remarks>
        /// The identity needs <c>Im(c * ln a)</c> inside the strip <c>(-pi, pi]</c>. A base that
        /// is positive on the approach makes <c>ln a</c> real, and a real <c>c</c> then leaves the
        /// product real, so there is nothing for the principal branch to discard. Both halves are
        /// answerable here and neither is answerable to a simplifier reading the expression on its
        /// own account, which is why the rule declines there.
        /// <para/>
        /// The approach is withdrawn for the duration of the sign check, as in
        /// <see cref="MayGatherLogarithmsHere"/>, so the limits it asks for cannot come back
        /// through this same door.
        /// https://github.com/asc-community/AngouriMath/issues/902
        /// </remarks>
        internal static bool MayTakeLogOfPowerHere(Entity @base, Entity exponent)
        {
            if (currentApproach is not { } approach || logOfPowerDepth >= MaxLogOfPowerDepth)
                return false;
            // A destination off the real line is not an approach along it, and then nothing below
            // can be said about the variable.
            if (approach.Dest.Evaled is not Real)
                return false;
            // The sign check below reads the base's limit, and a limit being positive does not
            // make the base real on the way to it -- x + i*sin(x) tends to +oo off the real line.
            if (!IsRealAlong(@base, approach.X) || !IsRealAlong(exponent, approach.X))
                return false;
            logOfPowerDepth++;
            var previous = SwapApproach(null);
            try
            {
                return MemoisedSign(@base, approach) == 1;
            }
            finally { SwapApproach(previous); logOfPowerDepth--; }
        }

        /// <summary>
        /// How deep <see cref="MayTakeLogOfPowerHere"/> may re-enter itself, for the reason
        /// <see cref="MaxGatherLogarithmsDepth"/> gives: it asks for a limit, and that limit runs
        /// the machinery the question was asked from.
        /// </summary>
        private const int MaxLogOfPowerDepth = 1;

        [System.ThreadStatic] private static int logOfPowerDepth;

        /// <summary>
        /// Whether <paramref name="expr"/> is real wherever <paramref name="x"/> is, decided
        /// structurally. On an approach to a real destination the variable runs along the real
        /// line, which is the one thing that makes this answerable for a symbol at all.
        /// </summary>
        /// <remarks>
        /// A power is admitted only with a whole exponent or a decidably positive base, because a
        /// real raised to a real leaves the real line as soon as the base goes negative:
        /// <c>(-2)^(1/2)</c> is imaginary. Any other symbol answers <see langword="false"/>, since
        /// a second variable carries no approach and may be complex. Anything unlisted answers
        /// <see langword="false"/> as well, which costs coverage and never correctness.
        /// </remarks>
        private static bool IsRealAlong(Entity expr, Variable x)
        {
            // Anything closed that evaluates to a finite real is one, which is how pi and e get
            // in: both are Variable here, and neither is the approach variable.
            if (expr.Evaled is Real { EDecimal.IsFinite: true })
                return true;
            return expr switch
            {
                Variable v => v == x,
                Sumf(var a, var b) => IsRealAlong(a, x) && IsRealAlong(b, x),
                Minusf(var a, var b) => IsRealAlong(a, x) && IsRealAlong(b, x),
                Mulf(var a, var b) => IsRealAlong(a, x) && IsRealAlong(b, x),
                Divf(var a, var b) => IsRealAlong(a, x) && IsRealAlong(b, x),
                Absf => true,
                Powf(var b, Integer) => IsRealAlong(b, x),
                Powf(var b, var e) => IsRealAlong(e, x) && b.Evaled is Real { IsPositive: true },
                _ => false
            };
        }

        /// <summary>
        /// How many times over <see cref="ApplySecondRemarkable"/> may be re-read into an
        /// expression that <see cref="SimplifyAndComputeLimitToInfinity"/>'s simplification
        /// has just created.
        /// </summary>
        /// <remarks>
        /// The rewrite puts the base under an <c>e</c>, which the rule's own pattern requires
        /// to contain the variable and so does not match, meaning it cannot feed itself
        /// directly. This guards the indirect route -- a simplification that reads
        /// <c>e^(g * (f - 1))</c> back as a power whose exponent moves -- and the cost, since
        /// every level of it asks for limits of its own.
        /// </remarks>
        private const int MaxSecondRemarkableRereads = 3;

        [ThreadStatic] private static int secondRemarkableRereads;

        /// <summary>
        /// Whether a re-reading of the second remarkable limit may still be attempted.
        /// </summary>
        private static bool MaySecondRemarkableBeReread => secondRemarkableRereads < MaxSecondRemarkableRereads;

        /// <summary>
        /// The limit of f(x)^g(x) where the pair is indeterminate and the second remarkable
        /// limit does not already cover it -- that is, 0^0 and oo^0 -- or <see langword="null"/>
        /// where that is not the shape or the exponent settles nothing.
        /// </summary>
        /// <remarks>
        /// The descent substitutes each part's own limit, so both of these arrive as 0^0, which
        /// is NaN. Written over as e^(g * ln f), the same question is the limit of a product of
        /// something vanishing with something diverging, which the rules below can take apart.
        /// <para/>
        /// The exponent is asked as a limit of its own rather than rewritten in place, because a
        /// rewrite would only hand the descent a product it reads no better than the power: the
        /// descent substitutes the parts' limits and does not apply l'Hopital's rule to a part.
        /// Asking outright is what puts the whole machinery behind the exponent.
        /// <para/>
        /// 1^oo is left to <see cref="ApplySecondRemarkable"/>, which answers it more directly,
        /// and 0^oo and oo^oo are not indeterminate at all.
        /// </remarks>
        internal static Entity? SolveAsIndeterminatePower(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (expr is not Powf(var @base, var power)
                || !@base.ContainsNode(x) || !power.ContainsNode(x)
                || indeterminatePowerDepth >= MaxIndeterminatePowerDepth)
                return null;
            var powerLimit = power.Limit(x, dest, side);
            if (EvalAssumingContinuous(powerLimit) != 0)
                return null;

            // f^g is e^(g * ln f), and this rule computes the limit of the exponent. Where the
            // base holds a diverging factorial, that logarithm is what Stirling's expansion is
            // stated for -- so the expansion is applied here, to the exponent, rather than to
            // the base, where it would have to reproduce the factorial itself and its merely
            // *relative* error. https://github.com/asc-community/AngouriMath/issues/754
            var byStirling = StirlingExponent(@base, power, x, dest);

            if (byStirling is null)
            {
                var baseLimitAsItIs = @base.Limit(x, dest, side);
                var baseLimit = EvalAssumingContinuous(baseLimitAsItIs);
                // A base tending to a number other than 0 is not an indeterminate form, and
                // its limit is the limit's power: g * ln(f) tends to 0 whatever the branch of
                // ln(f), which stays bounded on the cut too, so f^g tends to 1. Answered here
                // rather than left to the descent, which asks the base's limit by its own
                // reading and can decline what this one has just taken:
                // lim x->0+ log(x, tanh(x))^(x^(pi + x)) is 1, and was answered only while
                // an undecided base was taken for an infinite one. Where either tends there under a condition on the
                // symbols, so does the power: (1 + x^a)^(1/x^b) at 0 from the right, for a > 0 and b < 0.
                // https://github.com/asc-community/AngouriMath/issues/3203
                if (IsFiniteNode(baseLimit) && baseLimit.Evaled is Complex { IsZero: false } finite && finite.IsFinite)
                    return Conditioned(Conditioned(Integer.One, powerLimit), baseLimitAsItIs).InnerSimplified;
                if (baseLimit != 0 && !IsInfiniteNode(baseLimit))
                    return null;
                // Every route out of ln(f) runs through differentiating f, so a base this
                // library cannot differentiate is one the rewrite cannot finish on: it would
                // only hand the rules an expression with a hole in it and let them work at it.
                // A factorial is the case that matters -- its derivative wants the digamma
                // function, which is not here, and comes back as NaN. That is why the expansion
                // above is tried first: where it applies there is no factorial left to
                // differentiate, and this guard is asking about an expression the rule is no
                // longer going to use.
                var derivative = @base.Differentiate(x).InnerSimplified;
                if (derivative.Nodes.Any(node => node is Derivativef || node == MathS.NaN))
                    return null;
            }

            indeterminatePowerDepth++;
            try
            {
                var exponentExpr = byStirling ?? (power * MathS.Ln(@base)).InnerSimplified;
                if (ComputeLimit(exponentExpr, x, dest, side) is not { } exponent
                    || exponent.Evaled == MathS.NaN)
                    return null;
                return MathS.e.Pow(exponent).InnerSimplified;
            }
            finally { indeterminatePowerDepth--; }

            static Entity Conditioned(Entity value, Entity limit)
                => limit.Evaled is Providedf(_, var condition) ? value.Provided(condition) : value;
        }

        /// <summary>
        /// <c>power * ln(base)</c> with the logarithm of every diverging factorial in it
        /// replaced by Stirling's expansion, or <see langword="null"/> where there is no such
        /// factorial or the expansion would not be sound here.
        /// </summary>
        /// <remarks>
        /// <c>ln(f!)</c> is <c>f*ln(f) - f + ln(2*pi*f)/2 + 1/(12f) + O(1/f^3)</c>, and what is
        /// dropped **vanishes** -- where the asymptotic for <c>f!</c> itself has an error that
        /// is merely relative. That is why the expansion is written for the logarithm and
        /// applied to this exponent rather than substituted for the factorial in the base.
        /// <para/>
        /// Vanishing is still not sufficient, because the dropped term is multiplied by the
        /// exponent the rewrite sits under: the answer is <c>e^(power * ln(base))</c>, so an
        /// error of <c>1/(12f)</c> in the logarithm contributes <c>power/(12f)</c> to the
        /// exponent. Requiring <c>power / f -> 0</c> is what makes it disappear. For
        /// <c>((x!) / x^x)^(1/x)</c> that ratio is <c>1/x^2</c>.
        /// <para/>
        /// The logarithm has to be taken apart before the factorial's own is visible:
        /// <c>ln(x!/x^x)</c> is one node, and nothing here simplifies it. Splitting it over
        /// products, quotients and powers assumes the parts are positive on the approach, which
        /// is the same assumption the simplifier's <c>ln(a) + ln(b) = ln(a*b)</c> already
        /// makes; it is confined to logarithms that actually hold a diverging factorial, so it
        /// is reached only by expressions that have no answer at all without it.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/754">#754</a>
        /// </remarks>
        private static Entity? StirlingExponent(Entity @base, Entity power, Variable x, Entity dest)
        {
            var factorials = @base.Nodes.OfType<Factorialf>()
                .Where(f => f.Argument.ContainsNode(x)
                            && EvalAssumingContinuous(f.Argument.Limit(x, dest)) == Real.PositiveInfinity)
                .ToList();
            if (factorials.Count == 0)
                return null;
            // The dropped 1/(12f) is multiplied by the exponent this sits under, so it only
            // disappears where power/f does.
            foreach (var factorial in factorials)
                if (EvalAssumingContinuous((power / factorial.Argument).Limit(x, dest)) != 0)
                    return null;
            return (power * LogarithmExpanded(@base, x, dest)).InnerSimplified;
        }

        /// <summary>
        /// Stirling's expansion of <c>ln(f!)</c>, whose error is the vanishing
        /// <c>1/(12f) + O(1/f^3)</c>.
        /// </summary>
        private static Entity StirlingSeries(Entity argument)
            => argument * MathS.Ln(argument) - argument + MathS.Ln(2 * MathS.pi * argument) / 2;

        /// <summary>
        /// The expression with the logarithm of every diverging factorial in it replaced by
        /// Stirling's expansion, or <see langword="null"/> where there is none or the error the
        /// expansion drops would not vanish out of the answer.
        /// </summary>
        /// <remarks>
        /// <see cref="StirlingExponent"/> can state its guard as <c>power / f -> 0</c> because
        /// it knows the shape it is working in: the answer there is
        /// <c>e^(power * ln(base))</c>, so <c>power</c> *is* the coefficient the dropped
        /// <c>1/(12f)</c> gets multiplied by. Anywhere else that coefficient has to be found
        /// rather than read off, and it is found by putting a variable where the logarithm is
        /// and differentiating with respect to it.
        /// <para/>
        /// This is not a rewrite that may be applied wherever a factorial's logarithm appears.
        /// <c>x * (ln(x!) - (x*ln(x) - x + ln(2*pi*x)/2))</c> is <c>1/12</c> -- an expression
        /// built out of the dropped term itself -- and a rewrite that did not ask would answer
        /// it <c>0</c>. There the coefficient is <c>x</c> and <c>x / x</c> does not vanish, so
        /// it is refused. For <c>ln(x!) / x</c> the coefficient is <c>1/x</c> and the ratio is
        /// <c>1/x^2</c>, so it is allowed.
        /// <para/>
        /// The coefficient is put back in terms of the logarithm before it is judged, since an
        /// expression need not be linear in it: for <c>ln(x!)^2</c> the derivative is
        /// <c>2*ln(x!)</c>, which grows like <c>2*x*ln(x)</c> and is refused -- correctly, as
        /// the difference of the squares is <c>ln(x)/6</c> and diverges.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/765">#765</a>
        /// </remarks>
        private static Entity? StirlingRewritten(Entity expr, Variable x, Entity dest)
        {
            var logarithms = expr.Nodes
                .OfType<Logf>()
                .Where(logarithm => logarithm.Base == MathS.e
                                    && DivergingFactorials(logarithm.Antilogarithm, x, dest).Count > 0)
                .Distinct()
                .ToList();
            if (logarithms.Count == 0)
                return null;
            var rewritten = expr;
            foreach (var logarithm in logarithms)
            {
                var probe = Variable.CreateTemp(expr.Vars);
                var coefficient = expr.Substitute(logarithm, probe)
                    .Differentiate(probe).InnerSimplified.Substitute(probe, logarithm);
                if (coefficient.Nodes.Any(node => node is Derivativef || node == MathS.NaN))
                    return null;
                // The logarithm may hold several factorials, and what the expansion drops from
                // it is the sum of their 1/(12f). Each has to vanish against the coefficient.
                foreach (var factorial in DivergingFactorials(logarithm.Antilogarithm, x, dest))
                    if (EvalAssumingContinuous((coefficient / factorial.Argument).Limit(x, dest)) != 0)
                        return null;
                rewritten = rewritten.Substitute(logarithm,
                    LogarithmExpanded(logarithm.Antilogarithm, x, dest));
            }
            return rewritten;
        }

        /// <summary>
        /// Whether an expression is already being read through its own logarithm further up,
        /// in which case doing it again buys nothing and costs a great deal.
        /// </summary>
        [ThreadStatic] private static bool substitutingFactorial;

        /// <summary>
        /// The fixed power of <paramref name="target"/> that <paramref name="expr"/> depends
        /// on, or <see langword="null"/> where there is no such power.
        /// </summary>
        /// <remarks>
        /// Once the expression is read through its logarithm, <c>ln(expr)</c> holds
        /// <c>ln(target)</c> multiplied by exactly this power -- so it is the coefficient the
        /// dropped <c>1/(12f)</c> arrives with, and the same guard as everywhere else applies
        /// to it. Only multiplication, division and a constant power keep a factor a factor; a
        /// sum does not (<c>x! + x</c> is not a fixed power of the factorial at all), and
        /// neither does an exponent that moves -- for <c>(x!)^x</c> the power is <c>x</c>,
        /// <c>x/(12x)</c> does not vanish, and it is refused.
        /// <para/>
        /// Read off the shape rather than by differentiating and simplifying. That is the same
        /// answer at a fraction of the cost: the symbolic route needs a full
        /// <see cref="Entity.Simplify"/> to cancel the target back out -- <c>InnerSimplified</c>
        /// leaves <c>p * (1/x^x) / (p/x^x)</c> standing -- and it is asked on every expression
        /// holding a factorial.
        /// </remarks>
        private static int? PowerItAppearsTo(Entity expr, Entity target, Variable x)
        {
            if (expr == target)
                return 1;
            if (!expr.ContainsNode(target))
                return 0;
            switch (expr)
            {
                case Mulf(var multiplier, var multiplicand):
                    return PowerItAppearsTo(multiplier, target, x)
                         + PowerItAppearsTo(multiplicand, target, x);
                case Divf(var dividend, var divisor):
                    return PowerItAppearsTo(dividend, target, x)
                         - PowerItAppearsTo(divisor, target, x);
                case Powf(var @base, var exponent)
                    when !exponent.ContainsNode(x) && !exponent.ContainsNode(target)
                         && exponent.Evaled is Integer power:
                    return PowerItAppearsTo(@base, target, x) * (int)power;
                default:
                    return null;
            }
        }

        /// <summary>
        /// The distinct factorials in an expression whose argument runs off to infinity, which
        /// are the ones Stirling's expansion is stated for.
        /// </summary>
        private static List<Factorialf> DivergingFactorials(Entity expr, Variable x, Entity dest)
            => expr.Nodes
                .OfType<Factorialf>()
                .Where(factorial => factorial.Argument.ContainsNode(x)
                                    && EvalAssumingContinuous(factorial.Argument.Limit(x, dest))
                                       == Real.PositiveInfinity)
                .Distinct()
                .ToList();

        /// <summary>
        /// The logarithm of an expression holding a diverging factorial, with Stirling's
        /// expansion written into it -- so that the limit is <c>e</c> to the limit of this --
        /// or <see langword="null"/> where there is no such factorial or the expansion would
        /// not be sound.
        /// </summary>
        /// <remarks>
        /// <see cref="StirlingRewritten"/> reaches a factorial only where a logarithm is
        /// already written down, and <c>x! / x^x</c> has none, so that shape had no limit at
        /// all. It is read here by supplying the logarithm: for a positive expression
        /// <c>lim H</c> is <c>e^(lim ln H)</c>, and <c>ln H</c> is where the expansion applies.
        /// <para/>
        /// **Not by substituting <c>e^(Stirling(f))</c> for the factorial**, which is the
        /// obvious move and was measured to be much worse. It puts an <c>e</c> to a large
        /// exponent into the expression, the machinery evaluates that constant to a
        /// hundred-digit decimal, and everything downstream carries it:
        /// <c>lim x-&gt;+oo (x!/e^x)^(1/x)</c> went from half a second to over a minute, on an
        /// expression <see cref="StirlingExponent"/> already answers. Going through the
        /// logarithm keeps the only <c>e</c> in the final answer.
        /// <para/>
        /// The guard is <see cref="PowerItAppearsTo"/>: it is the power of the factorial the
        /// expression depends on, which is exactly the coefficient <c>ln(f!)</c> carries in
        /// <c>ln H</c>, so the dropped <c>1/(12f)</c> has to vanish against it as everywhere
        /// else. <c>(x!)^x</c> gives <c>x</c>, and <c>x/(12x)</c> does not vanish.
        /// </remarks>
        private static Entity? StirlingByItsOwnLogarithm(Entity expr, Variable x, Entity dest)
        {
            var factorials = DivergingFactorials(expr, x, dest);
            if (factorials.Count == 0)
                return null;
            foreach (var factorial in factorials)
            {
                // The power the expression depends on the factorial through is the coefficient
                // the dropped 1/(12f) arrives with, once the whole thing is read through its
                // logarithm -- so it is the same guard as everywhere else, and it is refused
                // where it does not vanish.
                if (PowerItAppearsTo(expr, factorial, x) is not { } power || power == 0)
                    return null;
                if (EvalAssumingContinuous(((Entity)power / factorial.Argument).Limit(x, dest)) != 0)
                    return null;
            }
            return LogarithmExpanded(expr, x, dest);
        }

        /// <summary>
        /// <c>ln(antilogarithm)</c> taken apart over products, quotients and powers, with
        /// Stirling's expansion written for the logarithm of a diverging factorial.
        /// </summary>
        private static Entity LogarithmExpanded(Entity antilogarithm, Variable x, Entity dest)
            => antilogarithm switch
            {
                Factorialf(var argument)
                    when EvalAssumingContinuous(argument.Limit(x, dest)) == Real.PositiveInfinity
                        => StirlingSeries(argument),
                Mulf(var a, var b) => LogarithmExpanded(a, x, dest) + LogarithmExpanded(b, x, dest),
                Divf(var a, var b) => LogarithmExpanded(a, x, dest) - LogarithmExpanded(b, x, dest),
                Powf(var b, var e) when !e.ContainsNode(x) || b.ContainsNode(x)
                    => e * LogarithmExpanded(b, x, dest),
                _ => MathS.Ln(antilogarithm)
            };

        /// <summary>
        /// How deep the rewriting of one power into another may go. The exponent it asks about
        /// is a limit in its own right and may hold a power of the same shape, so without a
        /// bound the work would multiply.
        /// </summary>
        private const int MaxIndeterminatePowerDepth = 3;

        [ThreadStatic] private static int indeterminatePowerDepth;

        /// <summary>
        /// Whether a limit's value is infinite: a real infinity anywhere inside it, or a complex
        /// number with an infinite part, which is what <c>i * abs(x)</c> tends to and which
        /// used to count as finite for being neither <c>+oo</c> nor <c>-oo</c> -- so
        /// <c>i * abs(x) / x</c> was never read as oo/oo and l'Hopital's rule never saw it.
        /// https://github.com/asc-community/AngouriMath/issues/1186
        /// </summary>
        private static bool IsInfiniteNode(Entity expr)
            => expr.ContainsNode("+oo") || expr.ContainsNode("-oo")
               || expr.Nodes.Any(node => node is Complex { IsFinite: false, IsNaN: false });

        /// <summary>
        /// Whether a limit's value is infinite and was decided to be: <see cref="IsInfiniteNode"/>,
        /// but never for a value still holding a limit nobody could take.
        /// </summary>
        /// <remarks>
        /// That limit is a question rather than a value, and the destination it carries is not
        /// what it tends to: <c>limit(sin(u), x, +oo)</c> holds a <c>+oo</c> and says nothing
        /// about diverging. l'Hopital's rule read sin(u) / cos(u) with both limits undecided as
        /// oo/oo, differentiated it, and answered lim x->0- tan(x^2 + x - 1) with
        /// -cos(-1) / sin(-1), 0.642, where it is tan(-1), -1.557. The rule is only true of the
        /// forms it names, so it asks this.
        /// <para/>
        /// <see cref="IsInfiniteNode"/> is kept as it was for the rewrites that ask it whether
        /// they are worth trying, which are equalities wherever they apply: f^g as e^(g ln f)
        /// holds whatever f tends to, and an undecided base is exactly where it is worth asking.
        /// </remarks>
        private static bool DivergesDecidedly(Entity expr)
            => !HoldsAnUndecidedLimit(expr) && IsInfiniteNode(expr);

        private static bool HoldsAnUndecidedLimit(Entity expr)
            => expr.Nodes.Any(node => node is Limitf);

        /// <summary>
        /// Whether <paramref name="part"/>, whose limit <paramref name="limit"/> is undecided, still grows without bound
        /// in modulus, as a term tending to infinity off the axes does: (3 + 4i) x at <c>+oo</c> has no infinity the
        /// library writes, and is still the numerator of an oo/oo form in (3 + 4i) x / abs((3 + 4i) x), whose limit is
        /// 3/5 + 4/5 i. Asked only beside a part that diverges decidedly.
        /// https://github.com/asc-community/AngouriMath/issues/2707
        /// </summary>
        private static bool GrowsWithoutADirectionOnTheAxes(Entity part, Entity limit, Variable x, Entity dest, ApproachFrom side)
            => HoldsAnUndecidedLimit(limit)
               && DivergesDecidedly(EvalAssumingContinuous(MathS.Abs(part).Limit(x, dest, side)));

        /// <summary>
        /// Whether what the machinery handed back is an indeterminate form rather than a value:
        /// <c>0 / abs(0)</c>, <c>(+oo * 0)^2</c> -- a shape assembled out of the parts' limits
        /// that evaluates to NaN without any part of it being NaN. NaN is the claim that there
        /// is no limit, and a form the descent could not read is not that claim; it is the
        /// descent saying nothing. A NaN that was decided -- <c>sin(x)</c> at <c>+oo</c>, and
        /// <c>2 * sin(x)</c> with it -- carries the NaN node itself and is kept.
        /// </summary>
        /// <remarks>
        /// Asked where the answer is made and nowhere inside: internally the form's NaN is
        /// what stops every caller from searching further, and withholding it there let
        /// <c>(sin(x) - x) / x^3</c> at 0 run for minutes.
        /// https://github.com/asc-community/AngouriMath/issues/1186
        /// </remarks>
        internal static bool IsAnIndeterminateForm(Entity expr)
            => expr.Evaled == MathS.NaN && !expr.Nodes.Any(node => node == MathS.NaN);

        /// <summary>
        /// Whether a limit is being taken on behalf of another: the machinery asks for the
        /// limits of its own parts through the same public entry point a caller uses, and an
        /// answer withheld from those is a stop signal withheld from the search.
        /// </summary>
        internal static bool ReadingAnApproach => approachDepth > 0;

        /// <summary>
        /// Whether a power assembled out of the limits of its base and its exponent is an
        /// indeterminate <em>form</em> that this library's arithmetic nonetheless answers with
        /// a value, so that reading the value off would answer the limit wrongly.
        /// </summary>
        /// <remarks>
        /// Substituting each part's own limit into a node and reading the result off is right
        /// wherever the arithmetic is continuous there, and an indeterminate form is exactly
        /// where it is not. Nearly all of them are already declined without any of this,
        /// because they evaluate to NaN and every caller treats NaN as "no limit":
        /// <c>0 * oo</c>, <c>oo - oo</c>, <c>oo / oo</c> and -- the one that matters here --
        /// <c>0^0</c>. That last is **not** listed here: its NaN is what sends a two-sided
        /// limit on to ask each side whole, which is how <c>lim x-&gt;0 x^x</c> is left
        /// undecided, 1 from each side, rather than NaN.
        /// <para/>
        /// The gap is the two forms whose arithmetic gives 1 rather than NaN. <c>oo^0</c> and
        /// <c>1^oo</c> are each the shape of limits with different values -- <c>(1 + 1/x)^x</c>
        /// is <c>e</c> and <c>1^x</c> is 1, both of them <c>1^oo</c> -- and a limit that
        /// assembled one of them read that 1 off as its answer:
        /// <c>lim x-&gt;+oo (x!)^(1/x)</c> came back 1 where it is +oo.
        /// <para/>
        /// This says nothing about what the expression <c>(+oo)^0</c> evaluates to on its own.
        /// That is a question of convention, on which this library agrees with SymPy and with
        /// IEEE 754's <c>pow</c> in answering 1, and it is left exactly as it was.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/754">#754</a>
        /// </remarks>
        internal static bool IsIndeterminatePowerForm(Entity @base, Entity exponent)
        {
            var baseValue = EvalAssumingContinuous(@base);
            var exponentValue = EvalAssumingContinuous(exponent);
            if (exponentValue == 0)
                return IsInfiniteNode(baseValue);
            return baseValue == 1 && IsInfiniteNode(exponentValue);
        }

        /// <summary>
        /// Whether an expression that a destination has already been substituted into holds an
        /// indeterminate power form anywhere in it, in which case its value is not the limit.
        /// </summary>
        internal static bool HoldsAnIndeterminatePowerForm(Entity expr)
            => expr.Nodes.Any(node => node is Powf(var @base, var exponent)
                                      && IsIndeterminatePowerForm(@base, exponent));

        /// <summary>
        /// Whether <paramref name="argument"/>, a logarithm's or the base of a power, tends to
        /// <paramref name="limit"/> on the negative real line, where the logarithm has its cut, and
        /// is not known to arrive there along the real line.
        /// </summary>
        /// <remarks>
        /// The principal logarithm is continuous on its cut from above only. Its value there,
        /// <c>ln(-1) = i pi</c>, is the limit along the line and from above, and from below the limit
        /// is <c>-i pi</c>. So a limit read off a logarithm of an argument's limit is that limit only
        /// where the argument does not come from below: <c>x^x</c> tends to -1 from below as x comes
        /// down to -1, and <c>limitright(ln(x^x), x, -1)</c> answered <c>i pi</c>. A power to an
        /// exponent that is not whole is <c>e^(exponent * ln(base))</c> and has the same cut. Which
        /// side an argument off the real line comes from is not decided here, so a limit there is
        /// declined, including one from above, whose answer was right.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2266">#2266</a>
        /// <para/>
        /// With <paramref name="orAtItsEnd"/>, also at the cut's end, <c>-oo</c>, which an argument off the real line
        /// reaches as the infinity in that direction, and where a power to an exponent that is not whole still takes its
        /// direction from the side: <c>(-x)^(x - 1)</c> at 0 from the right tends to <c>-oo</c> from below the cut, as
        /// <c>-1.0E+20 - 3.1i</c> at <c>x = 1e-20</c>, by mpmath, and its square root to <c>-ooi</c>, where the root
        /// of <c>-oo</c> is <c>+ooi</c>. A logarithm there tends to <c>+oo</c> from either side, and is not asked.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2697">#2697</a>
        /// </remarks>
        internal static bool ArrivesOnTheCutOffTheRealLine(Entity argument, Entity? limit, Variable x, Entity dest, bool orAtItsEnd = false)
            => argument.ContainsNode(x)
               && limit?.Evaled is Real { IsNegative: true, IsNaN: false } negative
               && (negative.IsFinite || orAtItsEnd)
               && !IsRealOnTheApproach(argument, x, dest);

        /// <summary>
        /// Whether a node of an expression that is about to be read at <paramref name="dest"/> is a
        /// logarithm or a power whose argument arrives on the cut off the real line, by
        /// <see cref="ArrivesOnTheCutOffTheRealLine"/>, with the argument's value at the destination
        /// as its limit. A power to an exponent whose value there is whole is continuous across the
        /// cut, where each of its values is reached from both sides.
        /// </summary>
        internal static bool TakesItsValueOnACut(Entity node, Variable x, Entity dest)
        {
            return node switch
            {
                Logf(var @base, var antilogarithm) => OnTheCut(@base) || OnTheCut(antilogarithm),
                Powf(var @base, var exponent) => exponent.Substitute(x, dest).Evaled is not Integer && OnTheCut(@base),
                // The arctangent's cut is the imaginary axis past i and -i, which no argument real on
                // the approach reaches, and its value there is the limit from one side only:
                // arctan(log(2, x)) at -1+ has its argument arriving at i pi / ln(2) from the left
                // half-plane, and tends to -pi/2 + 0.224i, where the value there is pi/2 + 0.224i.
                // The other inverse trigonometric functions' cuts, which an argument real on the approach arrives along
                // and takes the value on. https://github.com/asc-community/AngouriMath/issues/2709
                Arcsinf or Arccosf or Arcsecantf or Arccosecantf or Arccotanf
                    => node.DirectChildren[0] is var argument && argument.ContainsNode(x)
                       && argument.Substitute(x, dest).Evaled is Complex { IsNaN: false } at
                       && OnTheInverseTrigonometricCut(node, at) && !IsRealOnTheApproach(argument, x, dest)
                       && !IsRealWithoutComplexConstants(argument, x, dest, ApproachFrom.BothSides)
                       && TakesTheValuesSide(node, argument, at, x, dest, ApproachFrom.BothSides) is not true,
                Arctanf(var argument) => argument.ContainsNode(x)
                    && argument.Substitute(x, dest).Evaled is Complex { RealPart.IsZero: true, ImaginaryPart: var imaginary }
                    && imaginary.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.One) > 0,
                // Ei, Ci, Chi and li have the logarithm's cut along the negative numbers and its end, -oo. Ei takes neither
                // side's value there: Ei(-1 + i x) at 0 from the right tends to Ei(-1) + i pi, and twice it was 2 Ei(-1); and
                // Ei(u) tends to i pi sgn(Im u) as u tends to -oo off the real line, where Ei(-oo) is 0, so Ei(ln(x))^2 at 0
                // from the left, which tends to -pi^2, was 0. The other three take the value from above, Ci(-1) = Ci(1) + i pi
                // as the logarithm does, and are read off it only for an argument arriving from above: 2 Ci(ln(x)) at 0 from
                // the left is 2 pi i. https://github.com/asc-community/AngouriMath/issues/2805
                Eif => OnTheCutOrAtItsEnd(node.DirectChildren[0]),
                Cif or Chif => OnTheCutOrAtItsEnd(node.DirectChildren[0]) && !FromAbove(node.DirectChildren[0]),
                // And li(u) = Ei(ln u) is not continuous at 0 either: its value there, 0, is the limit along the positive
                // numbers only, and from anywhere else the limit is i pi sgn(arg u). li(x)^2 at 0 from the left tends to
                // -pi^2, and was 0. https://github.com/asc-community/AngouriMath/issues/2805
                Lif(var argument) => OnTheCutOrAtItsEnd(argument) && !FromAbove(argument)
                    || argument.ContainsNode(x) && argument.Substitute(x, dest).Evaled is Complex { IsZero: true }
                       && SignOnEachSide(argument, x, dest, ApproachFrom.BothSides) is not 1,
                _ => false
            };
            bool OnTheCut(Entity argument) => ArrivesOnTheCutOffTheRealLine(argument, argument.Substitute(x, dest), x, dest);
            bool OnTheCutOrAtItsEnd(Entity argument)
                => ArrivesOnTheCutOffTheRealLine(argument, argument.Substitute(x, dest), x, dest, orAtItsEnd: true);
            bool FromAbove(Entity argument) => Entity.ImaginarySignBeside(argument, x, dest, ApproachFrom.BothSides) is 1;
        }

        /// <summary>
        /// Whether <paramref name="expr"/> is real as <paramref name="x"/> runs along the real line to
        /// <paramref name="dest"/>, decided structurally, as <see cref="IsRealAlong"/> is. A power's
        /// base and a logarithm's argument count as positive where their values at the destination
        /// are, which they then are near it. Anything else is
        /// <see cref="TreeAnalyzer.IsRealValued"/>'s, and unlisted is not real, which costs
        /// coverage and never correctness.
        /// </summary>
        internal static bool IsRealOnTheApproach(Entity expr, Variable x, Entity dest)
        {
            if (dest.Evaled is not Real)
                return false;
            if (!expr.ContainsNode(x))
                return expr.Evaled is Real { IsFinite: true };
            return expr switch
            {
                Variable variable => variable == x,
                Sumf(var augend, var addend) => Along(augend) && Along(addend),
                Minusf(var minuend, var subtrahend) => Along(minuend) && Along(subtrahend),
                Mulf(var multiplier, var multiplicand) => Along(multiplier) && Along(multiplicand),
                Divf(var dividend, var divisor) => Along(dividend) && Along(divisor),
                Powf(var @base, Integer) => Along(@base),
                // A power to a fraction of odd denominator below 10 is the real root of a negative base, as it evaluates:
                // (-8)^(1/3) = -2.
                Powf(var @base, var exponent) when Numerics.IntervalEvaluation.TheRealRootIsTaken(exponent) is not null => Along(@base),
                Powf(var @base, var exponent) => Along(@base) && Along(exponent) && PositiveThere(@base),
                Logf(var @base, var antilogarithm) => Along(@base) && Along(antilogarithm)
                                                      && PositiveThere(@base) && PositiveThere(antilogarithm),
                // The gamma function is real on the real line between its poles, so a factorial is wherever its
                // argument is. https://github.com/asc-community/AngouriMath/issues/2709
                Factorialf(var argument) => Along(argument),
                _ => TreeAnalyzer.IsRealValued(expr, x)
            };
            bool Along(Entity part) => IsRealOnTheApproach(part, x, dest);
            bool PositiveThere(Entity part) => part.Substitute(x, dest).Evaled is Real { IsPositive: true };
        }

        /// <summary>
        /// Whether the exponent grows without bound, which is all the second remarkable
        /// limit needs.
        /// </summary>
        /// <remarks>
        /// Asking only for the two-sided limit is not enough: at <c>x -> 0</c> the
        /// exponent <c>1/x</c> tends to -oo on the left and +oo on the right, so the
        /// two-sided limit does not exist even though the magnitude diverges. That made
        /// <c>lim x-&gt;0 (1 + x)^(1/x)</c> answer 1 rather than e. Both one-sided
        /// limits diverging is enough, because the rewrite below only uses the product
        /// <c>g(x) * (f(x) - 1)</c>, which is well defined from either side.
        /// </remarks>
        private static bool DivergesInMagnitude(Entity power, Variable x, Entity dest)
        {
            if (IsInfiniteNode(power.Limit(x, dest)))
                return true;
            // Only worth asking one side at a time where there are two sides to ask about.
            // Approaching an infinite destination there is only one, so the two further
            // limits would be wasted work and would not mean anything either.
            if (IsInfiniteNode(dest))
                return false;
            return IsInfiniteNode(power.Limit(x, dest, ApproachFrom.Left))
                && IsInfiniteNode(power.Limit(x, dest, ApproachFrom.Right));
        }

        private static bool IsFiniteNode(Entity expr)
            => !HoldsAnUndecidedLimit(expr) && !IsInfiniteNode(expr) && expr != MathS.NaN;

        /// <summary>
        /// What an inverse trigonometric function tends to where its argument grows without
        /// bound, or <see langword="null"/> where the argument does not diverge or the function
        /// is not one this has a reading for.
        /// </summary>
        /// <remarks>
        /// Neither arcsine nor arccosine is real past 1, and this library reads both
        /// counter-clockwise continuous, as SymPy and mpmath do: from below past 1 and from above
        /// below -1. arcsin(t) is pi/2 - i*arcosh(t) for real t greater than 1 and
        /// -pi/2 + i*arcosh(-t) for t less than -1, with arccos being pi/2 - arcsin throughout.
        /// arcosh grows without bound, so what is left in the limit is that real part with an
        /// infinite imaginary one -- https://github.com/asc-community/AngouriMath/issues/333,
        /// https://github.com/asc-community/AngouriMath/issues/2781.
        /// <para/>
        /// CompiledArcsinBranchTest pins the side this library takes, and a limit that disagreed
        /// with the function it is a limit of would be worse than either convention.
        /// <para/>
        /// An arcsecant is an arccosine of the reciprocal, so a diverging argument takes it to
        /// arccos(0), which is a right angle and is real. Substituting the infinity does settle
        /// that one, but it settles it as arcsec(+oo) -- the right angle written as a function of
        /// an infinity rather than as the right angle.
        /// </remarks>
        internal static Entity? InverseTrigonometryAtInfinity(Entity function, Entity? argumentLimit)
        {
            if (argumentLimit?.Evaled is not Real { IsFinite: false, IsNaN: false } diverging)
                return null;
            var downwards = MathS.i * Real.PositiveInfinity;
            return function switch
            {
                Arcsinf => diverging.IsNegative ? -MathS.pi / 2 + downwards : MathS.pi / 2 - downwards,
                Arccosf => diverging.IsNegative ? MathS.pi - downwards : downwards,
                Arcsecantf => MathS.pi / 2,
                // The arctangent tends to a right angle with the argument's sign. The arccotangent
                // here is arctan(1/t), with range (-pi/2, pi/2] -- arccot(1000) = 0.000999...,
                // arccot(-1000) = -0.000999..., arccot(0) = pi/2 -- so it tends to 0 either way, and
                // so does the arccosecant, arcsin(1/t): arccsc(1000) = 0.001000..., arccsc(-1000) =
                // -0.001000.... https://github.com/asc-community/AngouriMath/issues/1508
                Arctanf => diverging.IsNegative ? -MathS.pi / 2 : MathS.pi / 2,
                Arccotanf or Arccosecantf => Integer.Zero,
                _ => null
            };
        }

        /// <summary>
        /// Whether <paramref name="at"/>, an argument's limit, lies on the cut of the inverse trigonometric
        /// <paramref name="function"/>: past 1 or -1 on the real line, or at its end, an infinity, for the arcsine and the
        /// arccosine; between -1 and 1, but for 0, for the arcsecant and the arccosecant, which are those two of the
        /// reciprocal; and on the imaginary axis between -i and i, but for 0, for the arccotangent, the arctangent of the
        /// reciprocal.
        /// </summary>
        private static bool OnTheInverseTrigonometricCut(Entity function, Complex at)
            => function switch
            {
                // Not an infinity beside an imaginary part that is not 0, which is off the cut and evaluates to the side
                // it is on: arcsin(+oo + i pi) is pi/2 + ooi, and arcsin(+oo - i pi) is pi/2 - ooi.
                Arcsinf or Arccosf => at is Real real && (real > 1 || real < -1)
                                      || !at.RealPart.IsFinite && !at.RealPart.IsNaN && at.ImaginaryPart.IsZero,
                Arcsecantf or Arccosecantf => at is Real { IsFinite: true, IsZero: false } real && real < 1 && real > -1,
                Arccotanf => at is not Real && at.IsFinite && at.RealPart.IsZero
                             && at.ImaginaryPart < 1 && at.ImaginaryPart > -1,
                _ => false
            };

        /// <summary>
        /// The limit of an inverse trigonometric function whose argument arrives on its cut off the real line, read from
        /// the side the argument arrives from. <c>OnTheCut</c> is false where the argument does not do that, and the limit
        /// is <see langword="null"/> where the side cannot be read.
        /// </summary>
        /// <remarks>
        /// The function is continuous on its cut from one side only, and its value there is the limit from that side.
        /// This library takes the arcsine and the arccosine counter-clockwise continuous, as mpmath and SymPy do: past 1
        /// from below and below -1 from above -- arcsin(2) = pi/2 - 1.317i and arcsin(-2) = -pi/2 + 1.317i, arccos(2) =
        /// 1.317i and arccos(-2) = pi - 1.317i -- and so the arcsecant and the arccosecant, whose reciprocal arguments
        /// cross the real line the other way, from above between 0 and 1 and from below between -1 and 0: arcsec(1/2) =
        /// 1.317i, arcsec(-1/2) = pi - 1.317i, arccsc(1/2) = pi/2 - 1.317i, arccsc(-1/2) = -pi/2 + 1.317i. The arccotangent of
        /// i/2 is -pi/2 - 0.549i, the limit from the left, and of -i/2 is pi/2 + 0.549i, the limit from the right. From
        /// the other side the value is the one across the jump, which is the complex conjugate for the first four and the
        /// value less or plus pi for the arccotangent: arcsin(2 + i/x) at +oo tends to pi/2 + 1.317i, where reading off the
        /// value at 2 answered pi/2 - 1.317i. Each value was checked against mpmath at 10^-30 off the cut.
        /// <para/>
        /// The side is the sign of the argument's imaginary part, or for the arccotangent of its real part, near the
        /// destination, read where the argument is a sum, product or quotient by a real part of parts real on the approach
        /// and constants; anything else is declined, as the logarithm declines an argument arriving on its cut off the real
        /// line. An argument real on the approach arrives along the cut and takes the value there, and is not read here.
        /// https://github.com/asc-community/AngouriMath/issues/2709
        /// </remarks>
        internal static (bool OnTheCut, Entity? Limit) InverseTrigonometryOnTheCut(Entity function, Entity argument, Entity? argumentLimit,
            Variable x, Entity dest, ApproachFrom side)
        {
            if (function is not (Arcsinf or Arccosf or Arcsecantf or Arccosecantf or Arccotanf)
                || !argument.ContainsNode(x) || argumentLimit is null || argumentLimit.ContainsNode(x)
                || argumentLimit.Evaled is not Complex { IsNaN: false } at
                || !OnTheInverseTrigonometricCut(function, at)
                || IsRealOnTheApproach(argument, x, dest) || IsRealWithoutComplexConstants(argument, x, dest, side))
                return (false, null);
            if (TakesTheValuesSide(function, argument, at, x, dest, side) is not { } fromItsSide)
                return (true, null);
            // At the cut's end, an infinity, the imaginary part grows without bound with the sign of the side: from its
            // value's side, below at +oo and above at -oo for the arcsine, arcsin(+oo) = pi/2 - ooi and arcsin(-oo) =
            // -pi/2 + ooi, and the other way round for the arccosine, pi/2 less it.
            if (!at.IsFinite)
            {
                if (function is not (Arcsinf or Arccosf))
                    return (true, null);
                var negative = at.RealPart.IsNegative;
                var downwards = (function is Arcsinf) != negative;
                if (!fromItsSide)
                    downwards = !downwards;
                var imaginaryInfinity = MathS.i * Real.PositiveInfinity;
                Entity realPart = function is Arcsinf ? (negative ? -MathS.pi / 2 : MathS.pi / 2) : (negative ? MathS.pi : Integer.Zero);
                return (true, downwards ? realPart - imaginaryInfinity : realPart + imaginaryInfinity);
            }
            Entity value = function switch
            {
                Arcsinf => MathS.Arcsin(argumentLimit),
                Arccosf => MathS.Arccos(argumentLimit),
                Arcsecantf => MathS.Arcsec(argumentLimit),
                Arccosecantf => MathS.Arccosec(argumentLimit),
                _ => MathS.Arccotan(argumentLimit)
            };
            if (fromItsSide)
                return (true, value);
            var positive = at is Real real ? real.IsPositive : !at.ImaginaryPart.IsNegative;
            return (true, function switch
            {
                Arcsinf or Arccosecantf => (positive ? MathS.pi : -MathS.pi) - value,
                Arccosf or Arcsecantf => positive ? -value : 2 * MathS.pi - value,
                _ => positive ? value + MathS.pi : value - MathS.pi
            });
        }

        // Real near the destination by the readings of IsRealOnEachSide, which count a complex constant as real since it is
        // the same on each side; an argument holding one is not real for that.
        private static bool IsRealWithoutComplexConstants(Entity argument, Variable x, Entity dest, ApproachFrom side)
            => !argument.Nodes.Any(static node => node is Complex and not Real) && IsRealOnEachSide(argument, x, dest, side);

        /// <summary>
        /// Whether an argument arriving at <paramref name="at"/> on the cut of <paramref name="function"/> off the real line
        /// comes from the side the function takes its value there from, by the sign of its imaginary part, or for the
        /// arccotangent of its real part, near the destination; <see langword="null"/> where that sign cannot be read.
        /// </summary>
        private static bool? TakesTheValuesSide(Entity function, Entity argument, Complex at, Variable x, Entity dest, ApproachFrom side)
        {
            // A reading that is 0 all the way in is an argument along the cut, which takes the value there.
            if ((function is Arccotanf ? RealPartsSignNear(argument, x, dest, side) : ImaginaryPartsSignNear(argument, x, dest, side))
                is not { } sign)
                return null;
            // The arcsine and the arccosine take their value from below past 1 and from above below -1, and the arcsecant
            // and the arccosecant, of the reciprocal, from above between 0 and 1 and from below between -1 and 0.
            return sign == 0 || function switch
            {
                Arcsinf or Arccosf => at.RealPart.IsNegative ? sign > 0 : sign < 0,
                Arcsecantf or Arccosecantf => at.RealPart.IsNegative ? sign < 0 : sign > 0,
                _ => sign == (at.ImaginaryPart.IsNegative ? 1 : -1)
            };
        }

        // The sign of the real part of an argument near the destination, or null.
        private static int? RealPartsSignNear(Entity argument, Variable x, Entity dest, ApproachFrom side)
            => RealAndImaginaryParts(argument, x, dest, side) is var (realPart, _) ? SignOf(realPart, x, dest, side) : null;

        /// <summary>
        /// The sign of the imaginary part of <paramref name="argument"/> near the destination, or <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// The sine maps the half-strip of real part between -pi/2 and pi/2 and positive imaginary part onto the upper
        /// half-plane, so an arcsine of an argument off the real line is on the argument's side of it, and an arccosine,
        /// pi/2 less the arcsine, on the other side. Along its own cut on the real line this library reads an arcsine from
        /// below past 1 and from above below -1, and an arccosine the other way, which is the sign of -arcosh(t) past 1
        /// and of arcosh(-t) below -1 for the arcsine, read here without asking for it: arcsin(arcsin(x^2)) at 1 from the
        /// right took a second to read that -arcosh(x^2) is negative. Anything else is read off its imaginary part, by <see cref="RealAndImaginaryParts"/>.
        /// </remarks>
        private static int? ImaginaryPartsSignNear(Entity argument, Variable x, Entity dest, ApproachFrom side)
        {
            if (argument is Arcsinf or Arccosf && argument.DirectChildren[0] is var inner && inner.ContainsNode(x))
            {
                if (PastTheCutsEnd(argument, x, dest, side) is { } past)
                    return argument is Arcsinf ? -past : past;
                if (!IsRealOnTheApproach(inner, x, dest) && !IsRealWithoutComplexConstants(inner, x, dest, side)
                    && ImaginaryPartsSignNear(inner, x, dest, side) is { } innerSign && innerSign != 0)
                    return argument is Arcsinf ? innerSign : -innerSign;
            }
            return RealAndImaginaryParts(argument, x, dest, side) is var (_, imaginaryPart) ? SignOf(imaginaryPart, x, dest, side) : null;
        }

        private static int? SignOf(Entity part, Variable x, Entity dest, ApproachFrom side)
            => part.ContainsNode(x)
                ? SignOnEachSide(part, x, dest, side)
                : part.Evaled is Real { IsNaN: false } constant ? (constant.IsZero ? 0 : constant.IsNegative ? -1 : 1) : null;

        /// <summary>
        /// 1 where <paramref name="node"/> is an arcsine or an arccosine of an argument real near the destination and past
        /// 1 there, -1 where past -1, and <see langword="null"/> otherwise.
        /// </summary>
        private static int? PastTheCutsEnd(Entity node, Variable x, Entity dest, ApproachFrom side)
            => node is Arcsinf or Arccosf && node.DirectChildren[0] is var argument && argument.ContainsNode(x)
               && IsRealWithoutComplexConstants(argument, x, dest, side)
               ? SignOnEachSide(argument - 1, x, dest, side) is 1 ? 1 : SignOnEachSide(argument + 1, x, dest, side) is -1 ? -1 : null
               : null;

        /// <summary>
        /// <paramref name="expr"/> as a real part and an imaginary part, each real as <paramref name="x"/> runs along the
        /// real line to <paramref name="dest"/>, read through sums, differences, products, and quotients by a real
        /// divisor, of parts real on the approach and of numbers; <see langword="null"/> for anything else.
        /// </summary>
        private static (Entity Real, Entity Imaginary)? RealAndImaginaryParts(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled is Complex { IsFinite: true, IsNaN: false } number ? (number.RealPart, number.ImaginaryPart) : null;
            if (IsRealOnTheApproach(expr, x, dest) || IsRealWithoutComplexConstants(expr, x, dest, side))
                return (expr, Integer.Zero);
            switch (expr)
            {
                // An arcsine or an arccosine of an argument real near the destination, past 1 or -1 there, is the value on
                // the cut, taken from below past 1 and from above below -1: arcsin(t) = pi/2 - i arcosh(t) for t > 1 and
                // -pi/2 + i arcosh(-t) for t < -1, and arccos(t) = i arcosh(t) and pi - i arcosh(-t).
                case Arcsinf or Arccosf when PastTheCutsEnd(expr, x, dest, side) is { } past:
                {
                    var argument = expr.DirectChildren[0];
                    var arcosh = MathS.Hyperbolic.Arcosh(past > 0 ? argument : (-argument).InnerSimplified);
                    return expr is Arcsinf
                        ? (past > 0 ? (MathS.pi / 2, -arcosh) : (-MathS.pi / 2, arcosh))
                        : (past > 0 ? (Integer.Zero, arcosh) : (MathS.pi, -arcosh));
                }
                case Sumf(var augend, var addend)
                    when RealAndImaginaryParts(augend, x, dest, side) is var (ar, ai) && RealAndImaginaryParts(addend, x, dest, side) is var (br, bi):
                    return ((ar + br).InnerSimplified, (ai + bi).InnerSimplified);
                case Minusf(var minuend, var subtrahend)
                    when RealAndImaginaryParts(minuend, x, dest, side) is var (ar, ai) && RealAndImaginaryParts(subtrahend, x, dest, side) is var (br, bi):
                    return ((ar - br).InnerSimplified, (ai - bi).InnerSimplified);
                case Mulf(var multiplier, var multiplicand)
                    when RealAndImaginaryParts(multiplier, x, dest, side) is var (ar, ai) && RealAndImaginaryParts(multiplicand, x, dest, side) is var (br, bi):
                    return ((Times(ar, br) - Times(ai, bi)).InnerSimplified, (Times(ar, bi) + Times(ai, br)).InnerSimplified);
                case Divf(var dividend, var divisor)
                    when IsRealOnTheApproach(divisor, x, dest) && RealAndImaginaryParts(dividend, x, dest, side) is var (ar, ai):
                    return (Over(ar, divisor).InnerSimplified, Over(ai, divisor).InnerSimplified);
                // By a divisor off the real line, as the product with its conjugate over its squared modulus, which is real:
                // (a + b i) / (c + d i) is ((a c + b d) + (b c - a d) i) / (c^2 + d^2).
                // https://github.com/asc-community/AngouriMath/issues/2841
                case Divf(var dividend, var divisor)
                    when RealAndImaginaryParts(dividend, x, dest, side) is var (ar, ai) && RealAndImaginaryParts(divisor, x, dest, side) is var (br, bi):
                {
                    var squaredModulus = (Times(br, br) + Times(bi, bi)).InnerSimplified;
                    return (Over((Times(ar, br) + Times(ai, bi)).InnerSimplified, squaredModulus).InnerSimplified,
                            Over((Times(ai, br) - Times(ar, bi)).InnerSimplified, squaredModulus).InnerSimplified);
                }
                // A small whole power, as the product it is.
                case Powf(var @base, Integer { EInteger: var power }) when power.CompareTo(2) >= 0 && power.CompareTo(4) <= 0
                    && RealAndImaginaryParts(@base, x, dest, side) is var (br, bi):
                {
                    var (pr, pi) = (br, bi);
                    for (var k = power.ToInt32Checked(); k > 1; k--)
                        (pr, pi) = ((Times(pr, br) - Times(pi, bi)).InnerSimplified, (Times(pr, bi) + Times(pi, br)).InnerSimplified);
                    return (pr, pi);
                }
                // A square root of an argument real and negative near the destination is i times the root of its negation:
                // sqrt(-x) at +oo.
                case Powf(var radicand, Rational half)
                    when half.ERational.Equals(PeterO.Numbers.ERational.Create(PeterO.Numbers.EInteger.One, PeterO.Numbers.EInteger.FromInt32(2)))
                         && IsRealOnEachSide(radicand, x, dest, side) && SignOnEachSide(radicand, x, dest, side) is -1:
                    return (Integer.Zero, MathS.Sqrt((-radicand).InnerSimplified));
                // A logarithm of an argument real and negative near the destination is the logarithm of its modulus plus
                // i pi, over the logarithm of the base: ln(1 + x) at -oo, ln(ln(x)) at 0 from the right.
                case Logf(var @base, var antilogarithm)
                    when !@base.ContainsNode(x) && @base.Evaled is Real { IsPositive: true, IsFinite: true, IsNaN: false } baseValue
                         && baseValue != Integer.One
                         && IsRealOnEachSide(antilogarithm, x, dest, side) && SignOnEachSide(antilogarithm, x, dest, side) is { } sign
                         && sign != 0:
                    return sign > 0 ? (expr, Integer.Zero)
                        : (MathS.Log(@base, (-antilogarithm).InnerSimplified), (MathS.pi / MathS.Ln(@base)).InnerSimplified);
                default:
                    return null;
            }
            // A part that is 0 stays 0, where 0 / x is not simplified to it, x possibly being 0.
            static Entity Times(Entity a, Entity b) => a is Integer { IsZero: true } || b is Integer { IsZero: true } ? Integer.Zero : a * b;
            static Entity Over(Entity a, Entity b) => a is Integer { IsZero: true } ? Integer.Zero : a / b;
        }

        /// <summary>
        /// The limit of <paramref name="expr"/>, holding an arcsine or an arccosine on its cut, as the limits of its real
        /// part and of its imaginary part, where <see cref="RealAndImaginaryParts"/> reads them and at most one of them is
        /// infinite; <see langword="null"/> otherwise.
        /// </summary>
        /// <remarks>
        /// Each part is real on the approach, so its limit compares the rates of what it holds, which the two directed
        /// infinities of the whole do not: sqrt(-x) + arccos(-x) at +oo is i sqrt(x) + pi - i arcosh(x), whose terms
        /// tend to +ooi and pi - ooi, and whose imaginary part, sqrt(x) - arcosh(x), tends to +oo, so the limit is
        /// pi + ooi. Where both parts are infinite the direction is a further comparison of rates, and nothing is
        /// answered. https://github.com/asc-community/AngouriMath/issues/2709
        /// </remarks>
        internal static Entity? ByRealAndImaginaryParts(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (!expr.Nodes.Any(static node => node is Arcsinf or Arccosf)
                || RealAndImaginaryParts(expr, x, dest, side) is not var (realPart, imaginaryPart)
                || !imaginaryPart.ContainsNode(x)
                || ComputeLimit(realPart, x, dest, side) is not { } realLimit
                || realLimit.Evaled is not Real { IsNaN: false } realValue
                || ComputeLimit(imaginaryPart, x, dest, side) is not { } imaginaryLimit
                || imaginaryLimit.Evaled is not Real { IsNaN: false } imaginaryValue
                || !realValue.IsFinite && !imaginaryValue.IsFinite)
                return null;
            if (!imaginaryValue.IsFinite)
                return realLimit + MathS.i * (imaginaryValue.IsNegative ? Real.NegativeInfinity : Real.PositiveInfinity);
            return imaginaryValue.IsZero ? realLimit : realLimit + MathS.i * imaginaryLimit;
        }

        /// <summary>
        /// The limit of <c>arg(u)</c>, <c>re(u)</c> or <c>im(u)</c>, for <paramref name="node"/> one of those, read off the
        /// real and the imaginary part of <paramref name="argument"/> on the approach; <see langword="null"/> where the parts
        /// are not read or do not settle it.
        /// </summary>
        /// <remarks>
        /// Where both parts grow, the limit of <c>u</c> is two infinities that say nothing of its direction: <c>-x - i x^2</c>
        /// at <c>+oo</c> tends to <c>-oo - ooi</c>, whose argument has no value, and <c>arg(-x - i x^2)</c> was NaN where it
        /// tends to <c>-pi/2</c>. The direction is the ratio of the parts, <c>-x^2 / -x = x</c>, tending to <c>+oo</c>, with
        /// the signs the parts keep: the imaginary part is negative, so the argument tends to <c>-pi/2</c>. Each part is
        /// real on the approach, so the limits taken here are of real expressions.
        /// https://github.com/asc-community/AngouriMath/issues/2841
        /// </remarks>
        internal static Entity? LimitOfAPart(Entity node, Entity argument, Variable x, Entity dest, ApproachFrom side)
        {
            // A side at a time, where a finite point is asked two-sidedly: the signs read below are a side's.
            if (side is ApproachFrom.BothSides && dest.IsFinite)
                return LimitOfAPart(node, argument, x, dest, ApproachFrom.Left) is { } left
                       && LimitOfAPart(node, argument, x, dest, ApproachFrom.Right) is { } right
                       && (left - right).Evaled is Complex { IsZero: true }
                    ? left : null;
            if (RealAndImaginaryParts(argument, x, dest, side) is not var (realPart, imaginaryPart))
                return null;
            return node switch
            {
                Entity.Ref => RealLimit(realPart),
                Entity.Imf => RealLimit(imaginaryPart),
                _ => ArgumentFromTheParts(realPart, imaginaryPart, x, dest, side)
            };

            Entity? RealLimit(Entity part)
                => ComputeLimit(part, x, dest, side) is { } limit && limit.Evaled is Real { IsNaN: false } ? limit : null;
        }

        /// <summary>
        /// The limit of the argument of <c>a + b i</c>, for <paramref name="realPart"/> <c>a</c> and
        /// <paramref name="imaginaryPart"/> <c>b</c> real on the approach, or <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// Off the origin and the cut the argument is continuous, so it is the argument of the limit. Otherwise it is
        /// the direction: <c>arg(a + b i)</c> is <c>arctan(b/a)</c> where <c>a &gt; 0</c>, and that turned by <c>pi</c>
        /// towards the side <c>b</c> is on where <c>a &lt; 0</c>, so it is read off the limit of <c>b/a</c> and the signs
        /// <c>a</c> and <c>b</c> keep. On the cut, <c>(-pi, pi]</c> takes <c>pi</c> from above and along it, and
        /// <c>-pi</c> is the limit from below.
        /// </remarks>
        private static Entity? ArgumentFromTheParts(Entity realPart, Entity imaginaryPart, Variable x, Entity dest, ApproachFrom side)
        {
            var realIsZero = realPart is Integer { IsZero: true };
            var imaginaryIsZero = imaginaryPart is Integer { IsZero: true };
            if (realIsZero && imaginaryIsZero)
                return null;
            if (imaginaryIsZero)
                return Sign(realPart) switch { 1 => Integer.Zero, -1 => MathS.pi, _ => null };
            if (realIsZero)
                return Sign(imaginaryPart) switch { 1 => MathS.pi / 2, -1 => -MathS.pi / 2, _ => null };
            if (ComputeLimit(realPart, x, dest, side) is not { } realLimit || realLimit.Evaled is not Real { IsNaN: false } a
                || ComputeLimit(imaginaryPart, x, dest, side) is not { } imaginaryLimit || imaginaryLimit.Evaled is not Real { IsNaN: false } b)
                return null;
            if (a.IsFinite && b.IsFinite && !(a.IsZero && b.IsZero))
                return !b.IsZero || a.IsPositive
                    ? new Argf(realLimit + MathS.i * imaginaryLimit).InnerSimplified
                    : OnTheCut();
            if (Sign(realPart) is not { } realSign || realSign == 0)
                return null;
            if (ComputeLimit(imaginaryPart / realPart, x, dest, side) is not { } ratioLimit
                || ratioLimit.Evaled is not Real { IsNaN: false } ratio)
                return null;
            if (!ratio.IsFinite)
                return ratio.IsPositive == realSign > 0 ? MathS.pi / 2 : -MathS.pi / 2;
            var angle = MathS.Arctan(ratioLimit);
            if (realSign > 0)
                return angle.InnerSimplified;
            if (!ratio.IsZero)
                return (ratio.IsPositive ? angle - MathS.pi : angle + MathS.pi).InnerSimplified;
            return OnTheCut();

            Entity? OnTheCut() => Sign(imaginaryPart) switch { 1 or 0 => MathS.pi, -1 => -MathS.pi, _ => null };
            int? Sign(Entity part) => SignOf(part, x, dest, side);
        }

        /// <summary>
        /// An arcsine or arccosine of an argument real on the approach and below -1 near the destination, or an
        /// arcsecant or arccosecant of one between -1 and 0, written through the function of the negated argument, which
        /// lies on the positive half of the cut; anything else as it is.
        /// </summary>
        /// <remarks>
        /// Read counter-clockwise continuous on its cut (see <see cref="InverseTrigonometryOnTheCut"/>), the arcsine is
        /// odd everywhere: arcsin(-t) = -arcsin(t), so arccos(-t) = pi - arccos(t), arcsec(-t) = pi - arcsec(t) and
        /// arccsc(-t) = -arccsc(t). Written through the positive half, a term below -1 cancels against the same function
        /// past 1 where both diverge: arccos(x) + arccos(-x) at +oo is i arcosh(x) + pi - i arcosh(x), which is pi, and
        /// was left unevaluated, since each tends to an infinity of its own direction, +ooi and pi - ooi.
        /// https://github.com/asc-community/AngouriMath/issues/2709
        /// </remarks>
        internal static Entity OnThePositiveHalfOfTheCut(Entity node, Variable x, Entity dest, ApproachFrom side)
        {
            var (argument, belowMinusOne) = node switch
            {
                Arcsinf(var a) => (a, true),
                Arccosf(var a) => (a, true),
                Arcsecantf(var a) => (a, false),
                Arccosecantf(var a) => (a, false),
                _ => (null, false)
            };
            if (argument is null || !argument.ContainsNode(x) || !IsRealOnTheApproach(argument, x, dest)
                || EvalAssumingContinuous(ComputeLimit(argument, x, dest, side) ?? MathS.NaN) is not Real { IsNaN: false } limit)
                return node;
            var onTheNegativeHalf = belowMinusOne
                ? limit < -1 || limit == -1 && SignOnEachSide(argument + 1, x, dest, side) is -1
                : limit > -1 && limit < 0
                  || limit == -1 && SignOnEachSide(argument + 1, x, dest, side) is 1
                  || limit.IsZero && SignOnEachSide(argument, x, dest, side) is -1;
            if (!onTheNegativeHalf)
                return node;
            var negated = (-argument).InnerSimplified;
            return node switch
            {
                Arcsinf => -MathS.Arcsin(negated),
                Arccosf => MathS.pi - MathS.Arccos(negated),
                Arcsecantf => MathS.pi - MathS.Arcsec(negated),
                _ => -MathS.Arccosec(negated)
            };
        }

        /// <summary>
        /// Whether putting the parts' own limits in place of the parts settles the whole -- that
        /// is, whether the combination of the two is a number rather than an indeterminate form.
        /// </summary>
        /// <remarks>
        /// The algebra of limits holds for the infinities as much as for the finite values:
        /// where f tends to A and g to B, f * g tends to A * B whenever A * B means anything, and
        /// 1 * +oo means +oo as surely as 2 * 3 means 6. The descent asked only whether both
        /// limits were finite, so the determinate infinite combinations were left to the solvers,
        /// which substitute the destination and read what comes out --
        /// https://github.com/asc-community/AngouriMath/issues/335. That left
        /// <c>lim x-&gt;0+ cos(x) / sin(x)</c> answered and <c>lim x-&gt;0+ cos(x) * (1 / sin(x))</c>
        /// not, the same limit written two ways.
        /// <para/>
        /// The indeterminate forms are exactly the ones the arithmetic calls NaN: 0 * oo,
        /// oo - oo, oo / oo, 0 / 0 and a non-zero over 0, whose answer depends on which side the
        /// divisor vanishes from. Each of those is left to fall through to the readings that can
        /// take it apart.
        /// <para/>
        /// Powers are not asked this question. The arithmetic answers <c>1 ^ (+oo)</c> with 1 and
        /// <c>(+oo) ^ 0</c> with 1, and as limits both are indeterminate -- <c>(1 + 1/x)^x</c>
        /// tends to e -- so a power settled this way would be settled wrongly.
        /// </remarks>
        internal static bool IsDeterminate(Entity combined, Variable x)
            => !combined.ContainsNode(x) && combined.Evaled is Number { IsNaN: false }
               && !HoldsZeroTimesWhatMayBeInfinite(combined);

        /// <summary>
        /// Whether <paramref name="limits"/>, assembled out of the limits of parts, has in it a product of 0 and a factor
        /// that may be infinite: <c>(+oo + a) * 0</c>, <c>0 * (+oo) ^ a</c>, <c>0 * lambertw(+oo)</c>, or 0 over what may be
        /// 0, <c>0 / (+oo) ^ a</c>. It evaluates to 0, as 0 times a symbol does, and as a limit it is the form 0 * oo.
        /// </summary>
        /// <remarks>
        /// Only a factor with no number for its value is asked, since the arithmetic answers <c>0 * +oo</c> with NaN. So
        /// (x + 2) * (1/x) at +oo was read past the form and was 1, where (x + a) * (1/x) was 0.
        /// https://github.com/asc-community/AngouriMath/issues/3061
        /// </remarks>
        internal static bool HoldsZeroTimesWhatMayBeInfinite(Entity limits)
        {
            foreach (var node in limits.Nodes)
                if (node is Mulf(var left, var right)
                        && (IsZero(left) && MayBeInfinite(right) || IsZero(right) && MayBeInfinite(left))
                    || node is Divf(var dividend, var divisor) && IsZero(dividend) && MayBeZero(divisor))
                    return true;
            return false;
            static bool IsZero(Entity part) => EvalAssumingContinuous(part) is Complex { IsZero: true };
        }

        /// <summary>
        /// Whether a value with no number for it may be an infinity: one with an infinity or an undecided limit in it, but
        /// not where that is under a bounded function or in a divisor alone, as in <c>a / (+oo)</c>, which is 0.
        /// </summary>
        internal static bool MayBeInfinite(Entity value)
            => value.Evaled is Number { IsFinite: var isFinite, IsNaN: false }
                ? !isFinite
                : value switch
                {
                    Limitf => true,
                    Sinf or Cosf or Signumf or Arctanf or Arccotanf or Erff => false,
                    // zeta(s) tends to 1 as s does to +oo, and is not evaluated there.
                    Zetaf(var argument, Integer(1)) when argument.Evaled == Real.PositiveInfinity => false,
                    Sumf or Minusf or Mulf => value.DirectChildren.Any(MayBeInfinite),
                    Divf(var dividend, var divisor) => MayBeInfinite(dividend) || MayBeZero(divisor),
                    Providedf(var under, _) => MayBeInfinite(under),
                    _ => HoldsAnUndecidedLimit(value) || IsInfiniteNode(value)
                };

        /// <summary>
        /// Whether a value with no number for it may be 0 for the infinity in it, as <c>(+oo) ^ a</c> is where a is negative
        /// and <c>1 / (+oo * a)</c> is for every a.
        /// </summary>
        private static bool MayBeZero(Entity value)
            => value.Evaled is not Number
               && (value is Divf(_, var divisor) && MayBeInfinite(divisor) || MayBeInfinite(value) && !DivergesByItsForm(value));

        /// <summary>Whether a value is an infinity beside or times what is finite: <c>+oo + a</c>, <c>+oo * a</c>.</summary>
        private static bool DivergesByItsForm(Entity value)
            => value switch
            {
                Real { IsFinite: false, IsNaN: false } => true,
                Sumf(var left, var right) => DivergesByItsForm(left) && !MayBeInfinite(right) || DivergesByItsForm(right) && !MayBeInfinite(left),
                Minusf(var left, var right) => DivergesByItsForm(left) && !MayBeInfinite(right) || DivergesByItsForm(right) && !MayBeInfinite(left),
                // A symbol times an infinity is one for every value of the symbol but 0.
                Mulf(var left, var right) => DivergesByItsForm(left) && !MayBeInfinite(right) || DivergesByItsForm(right) && !MayBeInfinite(left),
                _ => false
            };

        /// <summary>
        /// How many derivatives of the divisor to take looking for the order at which it
        /// vanishes. A divisor that is still flat after four of them is one whose sign this has
        /// no cheap reading of, and reading it wrongly would answer +oo where the truth is -oo,
        /// which is worse than not answering. The forms this is for vanish at the first order
        /// (sin(x), e^x - 1, x - a) or the second (1 - cos(x), x^2).
        /// </summary>
        private const int MaxVanishingOrder = 4;

        /// <summary>
        /// The infinity a quotient tends to when its divisor vanishes and its dividend does not,
        /// or <see langword="null"/> where that is not the shape or the side the divisor
        /// vanishes from cannot be read off.
        /// </summary>
        /// <remarks>
        /// The descent puts each part's own limit in place of the part, and for this shape that
        /// throws away the only thing that decides the answer. <c>cos(x) / sin(x)</c> at 0
        /// becomes <c>1 / 0</c>, which is NaN -- the claim that the limit does not exist -- where
        /// on the right it is +oo and on the left -oo.
        /// <para/>
        /// The side the divisor vanishes from is read off its first derivative that does not
        /// vanish with it. Where <c>g(a) = 0</c> and the first non-vanishing derivative there is
        /// the k-th, <c>g(x)</c> has the sign of <c>g_k(a) * (x - a)^k</c> near a, which is the
        /// sign of <c>g_k(a)</c> on the right and that times <c>(-1)^k</c> on the left. Nothing
        /// is claimed unless a derivative comes out finite and non-zero at the point: an
        /// expression that is not differentiable there, or whose derivative diverges as
        /// <c>sqrt(x)</c>'s does, is left alone.
        /// </remarks>
        internal static Entity? DivergesAtAVanishingDivisor(Entity dividend, Entity divisor, Variable x, Entity dest, ApproachFrom side)
        {
            if (side is not (ApproachFrom.Left or ApproachFrom.Right) || !dest.IsFinite || !divisor.ContainsNode(x))
                return null;
            if (EvalAssumingContinuous(divisor.Limit(x, dest, side)) is not Real { IsZero: true })
                return null;
            // A dividend that vanishes too makes the quotient indeterminate rather than
            // divergent. One with a definite sign that does not vanish, a finite one or an
            // infinity, leaves the divisor to decide the answer: -oo over a divisor vanishing from
            // below is +oo, and ln(x^2) / (cos(x) - 1) at 0 was left as (-oo) / 0, which is NaN.
            // https://github.com/asc-community/AngouriMath/issues/2274
            if (EvalAssumingContinuous(dividend.Limit(x, dest, side)) is not Real { IsZero: false, IsNaN: false } dividendLimit)
                return null;
            if ((IsNeverNegative(divisor, x) ? 1 : SignFromVanishingOrder(divisor, x, dest, side)) is not { } divisorSign)
                return null;
            return dividendLimit.IsNegative == divisorSign > 0
                ? Real.NegativeInfinity
                : Real.PositiveInfinity;
        }

        /// <summary>
        /// Whether an expression is real and not negative wherever it has a value, by its
        /// form: an absolute value, a power of such a thing to a real exponent, a product or a
        /// quotient of them, a positive constant.
        /// </summary>
        /// <remarks>
        /// The sign a vanishing divisor keeps is otherwise read off its derivatives, which an
        /// absolute value does not have where it vanishes: the derivative of abs(x) is sgn(x),
        /// 0 at 0, and the next one has no value there. So 1/abs(x) at 0 was left unevaluated
        /// from each side and NaN from both, where it is +oo. Where such an expression vanishes
        /// it does so from above, whatever its argument does.
        /// </remarks>
        internal static bool IsNeverNegative(Entity expr, Variable x) => expr switch
        {
            Absf => true,
            // An even power of something real: x^2, and sinh(x)^2, whose powers to a negative
            // exponent were NaN at 0 from both sides for want of it. The base has to be real for
            // real x, since sqrt(x)^2 is x.
            Powf(var @base, Integer { EInteger.IsEven: true }) when TreeAnalyzer.IsRealValued(@base, x) => true,
            Powf(var @base, var exponent) => IsNeverNegative(@base, x) && exponent.Evaled is Real { IsNaN: false },
            Mulf(var multiplier, var multiplicand) => IsNeverNegative(multiplier, x) && IsNeverNegative(multiplicand, x),
            Divf(var dividend, var divisor) => IsNeverNegative(dividend, x) && IsNeverNegative(divisor, x),
            _ when expr.Evaled is Real { IsNegative: false, IsNaN: false } => !expr.FreeVariables.Any(),
            _ => false
        };

        /// <summary>
        /// The sign an expression that vanishes at the destination keeps on one side of it,
        /// or <see langword="null"/> where it cannot be read off.
        /// </summary>
        /// <remarks>
        /// The sign is read off the first derivative that does not vanish with the expression.
        /// Where <c>g(a) = 0</c> and the first non-vanishing derivative there is the k-th,
        /// <c>g(x)</c> has the sign of <c>g_k(a) * (x - a)^k</c> near a, which is the sign of
        /// <c>g_k(a)</c> on the right and that times <c>(-1)^k</c> on the left. Nothing is
        /// claimed unless a derivative comes out finite and non-zero at the point: an expression
        /// that is not differentiable there, or whose derivative diverges as <c>sqrt(x)</c>'s
        /// does, is left alone.
        /// </remarks>
        private static int? SignFromVanishingOrder(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (side is not (ApproachFrom.Left or ApproachFrom.Right) || !dest.IsFinite)
                return null;
            var derivative = expr;
            for (var order = 1; order <= MaxVanishingOrder; order++)
            {
                MultithreadingFunctional.ExitIfCancelled();
                derivative = derivative.Differentiate(x).Simplify();
                // A derivative with an arccotangent at its jump in it has no single value at the point:
                // x arccot(x) differentiates to arccot(x) - x / (1 + x^2), pi/2 there by putting 0 in
                // and -pi/2 from the left, so its sign from the left came out -1 where it is +1.
                if (HasAnArccotangentAtItsJump(derivative, x, dest))
                    return null;
                var atThePoint = EvalAssumingContinuous(derivative.Substitute(x, dest).InnerSimplified);
                if (atThePoint is not Real { IsFinite: true } value)
                    return null;
                if (value.IsZero)
                    continue;
                // (x - a)^k is positive on the right whatever k is, and on the left it takes the
                // sign of (-1)^k, so approaching from the left at an odd order turns the sign of
                // the derivative around and nothing else does.
                var turnsAround = side is ApproachFrom.Left && order % 2 != 0;
                return value.IsNegative == turnsAround ? 1 : -1;
            }
            return null;
        }

        /// <summary>
        /// <paramref name="expr"/> at the decimal 10^6 with the downcasting off, so that a factorial or a power of the
        /// variable is taken in decimals: at the integer 10^6, 1/x! built a number of five and a half million digits, and
        /// asking whether floor(1/x!) was real short of +oo took four seconds.
        /// </summary>
        internal static Entity AtALargeDecimal(Entity expr, Variable x)
            => MathS.Settings.DowncastingEnabled.As(false,
                () => expr.Substitute(x, Real.Create(PeterO.Numbers.EDecimal.FromString("1E6"))).Evaled);

        /// <summary>
        /// <paramref name="expr"/> at <paramref name="point"/> put in as a decimal, with the downcasting off, where that is
        /// a number that is not NaN, and <see langword="null"/> otherwise; its parts may be infinite. A witness read this
        /// way is bounded in its cost: an exact point puts an exact integer into a factorial or a power, and gamma(x^x)
        /// at 100 asked for the factorial of 100^100 - 1, which threw, and at 1000 for that of 1000^1000 - 1. In decimals
        /// each is past the reach of the special functions and +oo, and ln(-gamma(x^x)) there is +oo + pi i, whose
        /// imaginary part is still read. A value whose imaginary part is a zero, as an odd root of a negative number's is
        /// in decimals, is the real number it is. https://github.com/asc-community/AngouriMath/issues/2716
        /// </summary>
        /// <remarks>
        /// An exact integer can still arise, and the evaluation refuses one it cannot hold: gamma(floor(x)) at 10^10 asks
        /// for the factorial of an integer past an int32, which throws, and arctan(gamma(floor(x))) at +oo threw out of
        /// the limit, where it is pi/2. A point the evaluation refuses is one that cannot be read, as a NaN is.
        /// https://github.com/asc-community/AngouriMath/issues/2807
        /// </remarks>
        internal static Complex? ValueAtADecimal(Entity expr, Variable x, Real point)
        {
            Entity evaluated;
            try
            {
                evaluated = MathS.Settings.DowncastingEnabled.As(false, () => expr.Substitute(x, Real.Create(point.EDecimal)).Evaled);
            }
            catch (AngouriMath.Core.Exceptions.InvalidNumberException)
            {
                return null;
            }
            return evaluated is Complex { IsNaN: false } value
                ? value.ImaginaryPart.EDecimal.IsZero ? value.RealPart : value
                : null;
        }

        /// <summary>
        /// The sign <paramref name="expr"/> keeps near the destination on each side approached, where it
        /// is real there and the sides agree, or <see langword="null"/>.
        /// </summary>
        internal static int? SignOnEachSide(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            int? sign = null;
            foreach (var oneSide in Sides(dest, side))
            {
                if (!IsRealNear(expr, x, dest, oneSide)
                    || SignNear(expr, x, dest, oneSide) is not { } here || sign is { } earlier && earlier != here)
                    return null;
                sign = here;
            }
            return sign;
        }

        /// <summary>Whether <paramref name="expr"/> is real near the destination on each side approached.</summary>
        internal static bool IsRealOnEachSide(Entity expr, Variable x, Entity dest, ApproachFrom side)
            => Sides(dest, side).All(oneSide => IsRealNear(expr, x, dest, oneSide));

        // Where the real region is not known, as arcsin's is not, the form can still say it is real there.
        private static bool IsRealNear(Entity expr, Variable x, Entity dest, ApproachFrom oneSide)
            => Functions.TreeAnalyzer.IsRealValued(expr, x)
                || Functions.TreeAnalyzer.WhereRealValued(expr, x) is { } whereReal && HoldsNear(whereReal, x, dest, oneSide) is true
                || IsRealOnBothSides(expr, x, dest);

        /// <summary>
        /// The points beside <paramref name="dest"/> on each side approached at which <see cref="TurnsBeside"/> and
        /// <see cref="HasAMovingPowerOfANegativeBaseBeside"/> read an expression, in pairs: 10^-6 and 10^-9 away from a
        /// finite one, 10^2 and 10^3 out towards an infinity. Witnesses, not proofs either way, and read in decimals by
        /// <see cref="ValueAtADecimal"/>, so that reading one is bounded.
        /// </summary>
        private static IEnumerable<(Real Nearer, Real Further)> PointsBeside(Entity dest, ApproachFrom side)
        {
            if (dest.Evaled is not Real { IsNaN: false } at)
                yield break;
            foreach (var oneSide in Sides(dest, side))
            {
                var sign = oneSide is ApproachFrom.Left ? -1 : 1;
                if (at.IsFinite)
                    yield return ((Real)(at + Rational.Create(sign, 1_000_000_000)), (Real)(at + Rational.Create(sign, 1_000_000)));
                else
                    yield return (at.IsNegative ? -1000 : 1000, at.IsNegative ? -100 : 100);
            }
        }

        /// <summary><paramref name="expr"/> with every symbol but <paramref name="x"/> read as one generic positive number.</summary>
        internal static Entity WithGenericSymbols(Entity expr, Variable x)
        {
            var generic = Rational.Create(3719, 10000);
            foreach (var other in expr.Vars.Where(v => v != x).Distinct().ToList())
                expr = expr.Substitute(other, generic);
            return expr;
        }

        /// <summary>
        /// Whether the values of <paramref name="expr"/> at two points beside the destination point in directions that
        /// differ, so that it is not a constant times a real function there.
        /// https://github.com/asc-community/AngouriMath/issues/2697
        /// </summary>
        internal static bool TurnsBeside(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            expr = WithGenericSymbols(expr, x);
            if (!expr.ContainsNode(x))
                return false;
            foreach (var (nearer, further) in PointsBeside(dest, side))
                if (ValueAtADecimal(expr, x, nearer) is { IsFinite: true, IsZero: false } here
                    && ValueAtADecimal(expr, x, further) is { IsFinite: true, IsZero: false } there
                    && (here / there).Evaled is Complex { IsFinite: true } ratio
                    && ratio.ImaginaryPart.EDecimal.Abs().CompareTo(ratio.RealPart.EDecimal.Abs().Add(ratio.ImaginaryPart.EDecimal.Abs())
                        .Multiply(PeterO.Numbers.EDecimal.FromString("1E-15"))) > 0)
                    return true;
            return false;
        }

        /// <summary>
        /// Whether the values of <paramref name="expr"/>, as <paramref name="x"/> tends to <c>+oo</c>, point away from the
        /// axis of <paramref name="infinity"/>, one of <c>+oo</c>, <c>-oo</c>, <c>+ooi</c> and <c>-ooi</c> with a finite
        /// other part, in one direction. Read at 10^10, 10^20 and 10^30: the angle between the value and the axis is not 0,
        /// and is the same at the three points to a part in a thousand, and the part of the value across the axis grows.
        /// Witnesses, not a proof either way; a value that cannot be read there says nothing.
        /// </summary>
        /// <remarks>
        /// An infinity reached by evaluating at the destination drops the bounded part that decides its direction under a
        /// function. arctan(u) tends to pi/4 - ooi as u tends to -i from below the real axis, and evaluates to -ooi there,
        /// so sin(arctan(-i + x^2)) at 0 was read as sin(-ooi), which is -ooi, where it grows along e^(-i pi/4):
        /// 5.0E+4 - 5.0E+4i at x = 1e-5, by mpmath. A direction off the axes is one the library does not write, and the
        /// limit is left unevaluated (https://github.com/asc-community/AngouriMath/issues/2697).
        /// <para/>
        /// The angle is asked to stay put, not to shrink by some amount, because a phase settles on the axis at the rate of
        /// a logarithm: ln(ln(x)) / x at 0 from the right is +oo, and its angle, pi / ln(ln(1/x)), is 0.73 at 10^-15 and 0.64
        /// at 10^-30, while that of sin(arctan(-i + x^2)) is pi/4 to within x^2. A phase that moves keeps the infinity,
        /// whichever way it moves; one that turns is read by <see cref="TurnsBeside"/>. A part across the axis that stays bounded keeps it
        /// too: arcsin(ln(ln(x))) at 0 from the right is pi/2 + ooi. The points are past an int32, so that an exact
        /// factorial at one, as gamma(floor(x)) asks for, is refused rather than computed (10^8! did not finish), and within
        /// the 100 digits a perturbation of x^3 needs at 10^30. https://github.com/asc-community/AngouriMath/issues/2807
        /// </remarks>
        internal static bool PointsOffTheAxisOf(Entity expr, Variable x, Complex infinity)
        {
            Complex direction;
            if (infinity.IsNaN) return false;
            else if (!infinity.RealPart.IsFinite && infinity.ImaginaryPart.IsFinite) direction = infinity.RealPart.IsNegative ? -1 : 1;
            else if (!infinity.ImaginaryPart.IsFinite && infinity.RealPart.IsFinite) direction = infinity.ImaginaryPart.IsNegative ? -MathS.i : MathS.i;
            else return false;
            expr = WithGenericSymbols(expr, x);
            if (!expr.ContainsNode(x)
                || AlongAndAcross("1E10") is not var (alongFar, acrossFar)
                || AlongAndAcross("1E20") is not var (alongMiddle, acrossMiddle)
                || AlongAndAcross("1E30") is not var (alongNear, acrossNear))
                return false;
            var far = Angle(alongFar, acrossFar);
            var middle = Angle(alongMiddle, acrossMiddle);
            var near = Angle(alongNear, acrossNear);
            return near > 1e-6
                && Math.Abs(middle - far) <= 1e-3 * far && Math.Abs(near - middle) <= 1e-3 * middle
                && acrossNear.CompareTo(EDecimal.One) > 0
                && acrossNear.CompareTo(acrossFar.Multiply(EDecimal.FromString("1.5"))) > 0;

            // The value's parts along the axis and across it, the latter as a modulus.
            (EDecimal Along, EDecimal Across)? AlongAndAcross(string point)
                => ValueAtADecimal(expr, x, Real.Create(EDecimal.FromString(point))) is { IsFinite: true, IsZero: false } value
                   && (value / direction).Evaled is Complex { IsFinite: true } turned
                    ? (turned.RealPart.EDecimal, turned.ImaginaryPart.EDecimal.Abs())
                    : null;

            // Scaled to the larger part, so that a value past the range of a double still has an angle.
            static double Angle(EDecimal along, EDecimal across)
            {
                var scale = along.Abs().CompareTo(across) > 0 ? along.Abs() : across;
                var context = EContext.Binary64;
                return Math.Atan2(across.Divide(scale, context).ToDouble(), along.Divide(scale, context).ToDouble());
            }
        }

        /// <summary>
        /// Whether <paramref name="expr"/> holds a power to an exponent that moves of a base seen to be negative beside
        /// the destination. https://github.com/asc-community/AngouriMath/issues/2697
        /// </summary>
        internal static bool HasAMovingPowerOfANegativeBaseBeside(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            expr = WithGenericSymbols(expr, x);
            foreach (var node in expr.Nodes)
                if (node is Powf(var @base, var exponent) && exponent.ContainsNode(x) && @base.ContainsNode(x))
                    foreach (var (nearer, further) in PointsBeside(dest, side))
                        if (ValueAtADecimal(@base, x, nearer) is Real { IsFinite: true, IsNegative: true }
                            || ValueAtADecimal(@base, x, further) is Real { IsFinite: true, IsNegative: true })
                            return true;
            return false;
        }

        // The sides a limit approaches from: both at a finite point asked two-sidedly, and one otherwise,
        // since an infinity is approached from one side whichever is asked.
        internal static ApproachFrom[] Sides(Entity dest, ApproachFrom side)
            => side is ApproachFrom.BothSides && dest.IsFinite
                ? new[] { ApproachFrom.Left, ApproachFrom.Right }
                : new[] { side is ApproachFrom.BothSides ? ApproachFrom.Left : side };

        /// <summary>
        /// The sign an expression keeps throughout a punctured one-sided neighbourhood of the
        /// destination, or <see langword="null"/> where it cannot be read off.
        /// </summary>
        internal static int? SignNear(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            // A difference with 0 is read as what it subtracts 0 from. A step function at a jump of 0 and a comparison
            // with 0 both ask about g - 0, which is not simplified on the way, and every reading below carried the 0
            // along: floor(sinh(2)^log(2, x)) at 0 from the right asked for the slope (g - 0) / (x - 0), which
            // l'Hopital's rule took seven seconds to decline, where g / x is declined in under half a second.
            while (expr is Minusf(var minuend, Integer { IsZero: true }))
                expr = minuend;
            if (EvalAssumingContinuous(expr.Limit(x, dest, side)) is not Real { IsNaN: false } limit)
                return null;
            // A non-zero limit, infinities included, fixes the sign on its own: the expression
            // is within any margin of that limit close enough to the destination, and one of
            // those margins keeps it on the same side of zero.
            if (!limit.IsZero)
                return limit.IsNegative ? -1 : 1;
            // Near an infinity, the sign at 0 from the right after putting 1/x, or -1/x, for x,
            // which is where the readers below are stated: 1/x at +oo had no sign. Not through a
            // slope: that of sinh(e^(-1/x)) at 0 is a limit l'Hopital's rule took 24 seconds
            // over, and sgn(sinh(e^x)) at -oo asked it. The factors are read at the infinity.
            if (dest.Evaled is Real { IsFinite: false, IsNaN: false } infinity)
                return SignFromVanishingOrder(expr.Substitute(x, infinity.IsNegative ? -1 / x : 1 / x), x, Integer.Zero, ApproachFrom.Right)
                    ?? SignOfTheFactors(expr, x, dest, side) ?? SignThroughAChangeOfVariable(expr, x, dest, side)
                    ?? SignOfAQuotientLessAConstant(expr, x, dest, side) ?? SignOfASumWithARoot(expr, x, dest, side);
            // A power is read by its base before its slope: a positive base to a real power is positive, and the base is
            // the smaller question. sgn((x * x)^arctan(1/2)) at 0 from the left asked for the slope of the power, which
            // l'Hopital's rule took 6.6 s over, for the sign x * x has as a product.
            return SignFromVanishingOrder(expr, x, dest, side)
                ?? (expr is Powf ? SignOfTheFactors(expr, x, dest, side) : null) ?? SignOfAQuotientLessAConstant(expr, x, dest, side)
                ?? SignFromTheSlope(expr, x, dest, side)
                ?? SignOfTheFactors(expr, x, dest, side) ?? SignThroughAChangeOfVariable(expr, x, dest, side)
                ?? SignOfASumWithARoot(expr, x, dest, side);
        }

        // A sum of two terms of opposite signs, one of them holding a square root, has the sign of the larger, and which
        // is larger is the sign of the difference of their squares, which has the root squared away: x - sqrt(x^2 + 1)
        // at +oo is negative, as x^2 - (x^2 + 1) is, so x / sqrt(x^2 + 1) arrives at 1 from below, and its floor there is
        // 0. Nothing above read it, and floor(x / sqrt(x^2 + 1))^(1/x) was read as 0^0, and was 1 where it is 0. Asked
        // once, not of the difference of squares it asks about. https://github.com/asc-community/AngouriMath/issues/2849
        [ThreadStatic] private static bool readingASumWithARoot;
        private static int? SignOfASumWithARoot(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (readingASumWithARoot)
                return null;
            var (left, right) = expr switch
            {
                Sumf(var a, var b) => (a, b),
                Minusf(var a, var b) => (a, -b),
                _ => (null!, null!)
            };
            if (left is null || !left.ContainsNode(x) || !right.ContainsNode(x)
                || !expr.Nodes.Any(static node => node is Powf(_, Rational { Denominator: var denominator }) && denominator == 2))
                return null;
            readingASumWithARoot = true;
            try
            {
                if (SignNear(left, x, dest, side) is not { } leftSign || SignNear(right, x, dest, side) is not { } rightSign
                    || leftSign == 0 || rightSign == 0)
                    return null;
                if (leftSign == rightSign)
                    return leftSign;
                return SignNear(MathS.Pow(left, 2) - MathS.Pow(right, 2), x, dest, side) switch
                {
                    1 => leftSign,
                    -1 => rightSign,
                    _ => null
                };
            }
            finally { readingASumWithARoot = false; }
        }

        // A quotient less a constant, a / b - c, is the one quotient (a - c b) / b, and has the sign of a - c b times that
        // of b, which are two smaller questions than its slope. floor(log(x / 2, tan(x))) at 0 from the right is the
        // floor of ln(tan(x)) / ln(x / 2), which tends to 1, and asks the sign of that less 1: a - b tends to ln(2) and
        // b to -oo, so it is negative, and the floor is 0. Read through the slope, l'Hopital's rule spent 20 s and
        // declined, and the limit was left unevaluated.
        //
        // Near an infinity as well, after the readers there, and with the constant in more than one term: x / (x + 1) - 1
        // at +oo is (x - (x + 1)) / (x + 1), negative, so floor(x / (x + 1)) there is 0, and round((x + 1) / (2 x)) asks
        // the sign of (x + 1) / (2 x) + 1/2 - 1. Through 1/x the first is a derivative with 1/x in it, which has no value
        // at 0, and both limits were left unevaluated. https://github.com/asc-community/AngouriMath/issues/2849
        private static int? SignOfAQuotientLessAConstant(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            return expr is not Divf && QuotientLessAConstant(expr) is (Divf(var dividend, var divisor), var constant)
                   && SignNear(dividend - constant.InnerSimplified * divisor, x, dest, side) is { } top
                   && SignNear(divisor, x, dest, side) is { } bottom
                ? top * bottom : null;

            // expr as q - c for a quotient q and a constant c, where its terms are a quotient and constants.
            (Divf Quotient, Entity Constant)? QuotientLessAConstant(Entity part)
                => part switch
                {
                    Divf quotient when quotient.ContainsNode(x) => (quotient, Integer.Zero),
                    Minusf(var rest, var constant) when !constant.ContainsNode(x)
                        => QuotientLessAConstant(rest) is var (quotient, less) ? (quotient, less + constant) : null,
                    Sumf(var rest, var constant) when !constant.ContainsNode(x)
                        => QuotientLessAConstant(rest) is var (quotient, less) ? (quotient, less - constant) : null,
                    Sumf(var constant, var rest) when !constant.ContainsNode(x)
                        => QuotientLessAConstant(rest) is var (quotient, less) ? (quotient, less - constant) : null,
                    _ => null
                };
        }

        // Where the variable is only ever inside one part u, the expression is h(u), and near the destination it has the
        // sign h(t) has as t tends to the limit of u, from the side u arrives from. sinh(e^x) at -oo is (e^t - e^-t) / 2
        // at 0 from the right, which has a slope; read at -oo itself, through 1/x, it is flat, every derivative of
        // e^(-1/x) vanishing at 0, so nothing had a sign for it. u is a proper part, and the side u arrives from is the
        // sign of u - L, which is skipped where it is this very expression: ln(1 + e^x) at -oo asks it of (1 + e^x) - 1,
        // whose own u - L is (1 + e^x) - 1 again, and that recursion overflowed the stack. Its next part, e^x, answers.
        // t is real, so u has to be real on the side approached: ln(x) on the left of 0 is ln|x| + i pi, and e^ln(x),
        // which is x and negative there, was read as e^t at -oo, positive, so floor(e^ln(x)) at 0 from the left was 0.
        private static int? SignThroughAChangeOfVariable(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            var t = Variable.CreateTemp(expr.Vars);
            foreach (var part in expr.Nodes)
            {
                if (ReferenceEquals(part, expr) || part == x || !part.ContainsNode(x)
                    || expr.Substitute(part, t) is not { } outer || outer.ContainsNode(x)
                    || !IsRealOnEachSide(part, x, dest, side))
                    continue;
                if (EvalAssumingContinuous(part.Limit(x, dest, side)) is not Real { IsNaN: false } limit)
                    return null;
                if (!limit.IsFinite)
                    return SignNear(outer, t, limit, ApproachFrom.Left);
                if (part - limit is var offset && offset == expr)
                    continue;
                return SignNear(offset, x, dest, side) is { } arrivesFrom
                    ? SignNear(outer, t, limit, arrivesFrom > 0 ? ApproachFrom.Right : ApproachFrom.Left)
                    : null;
            }
            return null;
        }

        // A product or a quotient has the product of its parts' signs: sqrt(x) * x at 0 from the
        // right has the slope sqrt(x), which tends to 0, and so had no sign. A positive base to a
        // real power is positive: sqrt(1/x) at +oo has no slope to read, and e^x at -oo none either.
        // floor(x^(3/2)) at 0 from the right was declined for want of the sign x^(3/2) has as a power.
        private static int? SignOfTheFactors(Entity expr, Variable x, Entity dest, ApproachFrom side)
            => expr switch
            {
                Mulf(var left, var right) => SignOfTheProduct(left, right, x, dest, side),
                Divf(var left, var right) => SignOfTheProduct(left, right, x, dest, side),
                Powf(var @base, var exponent) when IsRealNear(exponent, x, dest, side)
                    => SignNear(@base, x, dest, side) is 1 ? 1 : null,
                _ => null
            };

        private static int? SignOfTheProduct(Entity left, Entity right, Variable x, Entity dest, ApproachFrom side)
            => SignNear(left, x, dest, side) is { } leftSign && SignNear(right, x, dest, side) is { } rightSign
                ? leftSign * rightSign
                : null;

        /// <summary>
        /// The sign an expression tending to 0 keeps near a finite destination, read off the
        /// limit of its slope from the destination, <c>g(x) / (x - a)</c>, or
        /// <see langword="null"/> where that limit is 0 or not a real number.
        /// </summary>
        /// <remarks>
        /// Where the slope tends to a non-zero L, infinities included, it has the sign of L near
        /// a, and <c>x - a</c> is positive on the right and negative on the left, so g has the
        /// sign of L on the right and the other sign on the left. This needs no derivative, and
        /// answers where <see cref="SignFromVanishingOrder"/> cannot: <c>sqrt(x)</c> at 0, whose
        /// derivative diverges there, has the slope <c>1 / sqrt(x)</c>, which tends to +oo, and
        /// so <c>floor(sqrt(x))</c> at 0 from the right is 0, where it was not answered.
        /// <para/>
        /// A sign is a question about a real value, and the slope of a complex one can still tend to
        /// a real infinity: <c>x ^ tanh(pi)</c> on the left of 0 is <c>|x| ^ tanh(pi)</c> times
        /// <c>e ^ (i pi tanh(pi))</c>, and was read as negative. So the expression has to be real
        /// throughout the side approached: real wherever it is defined, or real where the bases of its
        /// roots are positive and those hold there, which <c>sqrt(x)</c>'s does on the right of 0 and
        /// not on the left. Its real domain condition does not say this: that of <c>x ^ tanh(pi)</c>
        /// is true. Each base is a part of the expression, so asking about it does not come back here
        /// with the same question.
        /// </remarks>
        private static int? SignFromTheSlope(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (side is not (ApproachFrom.Left or ApproachFrom.Right) || !dest.IsFinite)
                return null;
            if (!Functions.TreeAnalyzer.IsRealValued(expr, x)
                && !(Functions.TreeAnalyzer.WhereRealValued(expr, x) is { } whereReal && HoldsNear(whereReal, x, dest, side) is true))
                return null;
            // Over x itself at 0, for the reason SignNear reads g - 0 as g.
            var offset = dest is Integer { IsZero: true } ? (Entity)x : x - dest;
            if (EvalAssumingContinuous((expr / offset).Limit(x, dest, side)) is not Real { IsNaN: false, IsZero: false } slope)
                return null;
            return slope.IsNegative == (side is ApproachFrom.Left) ? 1 : -1;
        }

        /// <summary>
        /// Whether a predicate holds throughout a punctured one-sided neighbourhood of the
        /// destination, fails throughout one, or cannot be settled either way
        /// (<see langword="null"/>).
        /// </summary>
        /// <remarks>
        /// This is what a limit of a piecewise expression needs and all it needs: near enough to
        /// the destination one case is the whole of the expression, so the limit is that case's
        /// limit. What decides a comparison is the sign the difference of its two sides keeps
        /// near the destination, which is one question per comparison and not a solution set.
        /// <para/>
        /// A comparison whose difference vanishes identically -- <c>x &lt; x</c>, or any
        /// predicate whose truth changes infinitely often on the way in -- settles nothing here
        /// and comes back null, since neither answer would hold throughout a neighbourhood.
        /// </remarks>
        internal static bool? HoldsNear(Entity predicate, Variable x, Entity dest, ApproachFrom side)
        {
            // A predicate the variable does not occur in is the same statement everywhere, so
            // there is nothing to approach: it either evaluates or it says nothing.
            if (!predicate.ContainsNode(x))
                return predicate.Evaled is Entity.Boolean constant ? constant.Value : null;
            switch (predicate)
            {
                case Entity.Boolean(var value):
                    return value;
                case Notf(var argument):
                    return HoldsNear(argument, x, dest, side) is { } inner ? !inner : null;
                case Andf(var left, var right):
                    {
                        var (l, r) = (HoldsNear(left, x, dest, side), HoldsNear(right, x, dest, side));
                        if (l is false || r is false) return false;
                        return l is true && r is true ? true : null;
                    }
                case Orf(var left, var right):
                    {
                        var (l, r) = (HoldsNear(left, x, dest, side), HoldsNear(right, x, dest, side));
                        if (l is true || r is true) return true;
                        return l is false && r is false ? false : null;
                    }
                // Strict and non-strict read the same here. They differ only where the difference
                // is exactly zero, and a difference that is zero anywhere on the way in is one
                // this has no sign for either way.
                case Lessf(var left, var right):
                    return SignNear(left - right, x, dest, side) is { } lessSign ? lessSign < 0 : null;
                case LessOrEqualf(var left, var right):
                    return SignNear(left - right, x, dest, side) is { } lessOrEqualSign ? lessOrEqualSign < 0 : null;
                case Greaterf(var left, var right):
                    return SignNear(left - right, x, dest, side) is { } greaterSign ? greaterSign > 0 : null;
                case GreaterOrEqualf(var left, var right):
                    return SignNear(left - right, x, dest, side) is { } greaterOrEqualSign ? greaterOrEqualSign > 0 : null;
                // A difference that keeps a sign is never zero, so the two sides are unequal
                // throughout the neighbourhood. The other way round is not readable here: a
                // difference this cannot sign is not thereby zero.
                case Equalsf(var left, var right):
                    return SignNear(left - right, x, dest, side) is { } ? false : null;
                case Set.Inf(var element, var set):
                    return IsInNear(element, set, x, dest, side);
                default:
                    return null;
            }
        }

        /// <summary>
        /// Whether <paramref name="condition"/> fails throughout some way out to <c>+oo</c>, where a condition that
        /// simplification leaves behind is no longer the expression's.
        /// https://github.com/asc-community/AngouriMath/issues/2859
        /// </summary>
        internal static bool FailsOnTheWayToInfinity(Entity condition, Variable x)
            => HoldsOnTheWayToInfinity(condition, x) is false;

        /// <summary>
        /// Whether <paramref name="condition"/> holds throughout some way out to <c>+oo</c>, fails throughout one, or
        /// is not settled (<see langword="null"/>), reading its real and imaginary parts as
        /// <see cref="HoldsNearReadingParts"/> does.
        /// </summary>
        internal static bool? HoldsOnTheWayToInfinity(Entity condition, Variable x)
            => HoldsNearReadingParts(condition, x, Real.PositiveInfinity, ApproachFrom.Left);

        /// <summary>
        /// Whether <paramref name="condition"/> asks for the real or imaginary part of something that moves, as the
        /// condition <c>0 ^ g</c> is simplified under, <c>Re(g) &gt; 0</c>, does. Where such a condition is not settled
        /// near the point, the simplified form is not known to be the expression there, and the limit is declined
        /// rather than taken of that form: <c>0 ^ (sqrt(x) i + sin(x))</c> at +oo was 0, and has no value wherever
        /// sin(x) &lt; 0. A condition that only excludes points, as <c>x / x</c>'s does, is not one of these.
        /// https://github.com/asc-community/AngouriMath/issues/2870
        /// </summary>
        internal static bool AsksForAComplexPart(Entity condition, Variable x)
            => condition.Nodes.Any(node => node is Ref or Imf && node.ContainsNode(x));

        /// <summary>
        /// The parts of <paramref name="condition"/> that ask for a real or imaginary part of the symbols alone, or
        /// <see langword="null"/>. Such a part is not settled on the way in and is not about the way in: it is the limit's
        /// condition too, as that <c>x^c</c> tends to 0 at 0 is provided <c>Re(c) &gt; 0</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3137
        /// </summary>
        private static Entity? OnTheSymbolsAlone(Entity condition, Variable x)
            => Andf.LinearChildren(condition).Where(part => !part.ContainsNode(x) && part.Nodes.Any(static node => node is Ref or Imf)).ToList()
                is { Count: > 0 } parts ? parts.Aggregate(static (left, right) => left & right) : null;

        /// <summary>
        /// <see cref="HoldsNear"/>, with each real or imaginary part of something that moves written out first as a real
        /// expression near the destination, where <see cref="PartsNear"/> can; where it cannot, or that does not settle
        /// the predicate, the predicate as written, unless <paramref name="orAsWritten"/> is false.
        /// </summary>
        /// <remarks>
        /// The sign of <c>Re(g)</c> is not one <see cref="SignNear"/> reads, and where it is 0 throughout, as it is
        /// for <c>sqrt(x)</c> at -oo or <c>i x</c> at +oo, no sign is there to read: <c>0 ^ sqrt(x)</c>, which is 0
        /// provided <c>Re(sqrt(x)) &gt; 0</c>, had its condition dropped as undecided and its limit at -oo answered 0,
        /// where it has no value for any x &lt; 0. Written out, the part is 0 and the condition is false.
        /// https://github.com/asc-community/AngouriMath/issues/2870
        /// </remarks>
        internal static bool? HoldsNearReadingParts(Entity predicate, Variable x, Entity dest, ApproachFrom side, bool orAsWritten = true)
        {
            // The parts first: they are a sign each, where SignNear of Re(g) asks limits of it, which took seconds on
            // 0^(-sqrt(-x)) at 0 and settled nothing.
            if (!AsksForAComplexPart(predicate, x))
                return HoldsNear(predicate, x, dest, side);
            var unread = false;
            var read = predicate.Replace(node => node switch
            {
                Ref(var z) when z.ContainsNode(x) => PartsNear(z, x, dest, side) is var (re, _) ? Unconditional(re) : Unread(node),
                Imf(var z) when z.ContainsNode(x) => PartsNear(z, x, dest, side) is var (_, im) ? Unconditional(im) : Unread(node),
                _ => node
            });
            return (unread ? null : HoldsNear(read.InnerSimplified, x, dest, side))
                   ?? (orAsWritten ? HoldsNear(predicate, x, dest, side) : null);
            Entity Unread(Entity node) { unread = true; return node; }
            // The parts of a quotient are quotients by its divisor's squared modulus, and 0 over it, or 0 times a
            // logarithm, comes back as 0 provided the divisor or the logarithm's argument is not 0, which only excludes
            // points and is no question about the parts.
            static Entity Unconditional(Entity part)
                => part.InnerSimplified.Replace(static node => node is Providedf(var inner, _) ? inner : node).InnerSimplified;
        }

        /// <summary>
        /// The real and imaginary parts of <paramref name="z"/> near the destination on one side, each written as an
        /// expression real there, or <see langword="null"/> where they are not read.
        /// </summary>
        /// <remarks>
        /// Structural, on the principal branches the evaluator takes: an expression real near the point is its own real
        /// part; a constant has the parts of its value; sums, products and quotients combine their parts'; the square
        /// root of a real expression negative near the point is <c>i sqrt(-h)</c>, the logarithm of one is
        /// <c>ln(-h) + i pi</c>, and the arccosine of one greater than 1 is <c>i ln(h + sqrt(h^2 - 1))</c>, as
        /// <c>arccos(2)</c> evaluates to <c>1.3170 i</c>; and a positive base to a power is read through
        /// <c>e ^ (g ln(b))</c>. Unlisted is not read, which leaves a condition undecided and never decides it wrongly.
        /// https://github.com/asc-community/AngouriMath/issues/2870
        /// </remarks>
        private static (Entity Re, Entity Im)? PartsNear(Entity z, Variable x, Entity dest, ApproachFrom side)
        {
            if (!z.ContainsNode(x))
                return z.Evaled is Complex { IsNaN: false, IsFinite: true } value ? (value.RealPart, value.ImaginaryPart) : null;
            if (Entity.IsRealNear(z, x, dest, side))
                return (z, Integer.Zero);
            switch (z)
            {
                case Sumf(var augend, var addend)
                    when Parts(augend) is var (ar, ai) && Parts(addend) is var (br, bi):
                    return (ar + br, ai + bi);
                case Minusf(var minuend, var subtrahend)
                    when Parts(minuend) is var (ar, ai) && Parts(subtrahend) is var (br, bi):
                    return (ar - br, ai - bi);
                case Mulf(var multiplier, var multiplicand)
                    when Parts(multiplier) is var (ar, ai) && Parts(multiplicand) is var (br, bi):
                    return (ar * br - ai * bi, ar * bi + ai * br);
                case Divf(var dividend, var divisor)
                    when Parts(dividend) is var (ar, ai) && Parts(divisor) is var (br, bi):
                    {
                        var modulusSquared = br.Pow(2) + bi.Pow(2);
                        return ((ar * br + ai * bi) / modulusSquared, (ai * br - ar * bi) / modulusSquared);
                    }
                case Powf(var radicand, Rational half) when half == Rational.Create(1, 2) && NegativeNear(radicand):
                    return (Integer.Zero, MathS.Sqrt(-radicand));
                case Powf(var radicand, Rational minusHalf) when minusHalf == Rational.Create(-1, 2) && NegativeNear(radicand):
                    return (Integer.Zero, -1 / MathS.Sqrt(-radicand));
                case Powf(var @base, var exponent)
                    when PositiveNear(@base) && Parts(exponent) is var (er, ei):
                    {
                        var lnBase = MathS.Ln(@base);
                        var modulus = MathS.Pow(@base, er);
                        return (modulus * MathS.Cos(ei * lnBase), modulus * MathS.Sin(ei * lnBase));
                    }
                case Logf(var @base, var antilogarithm) when @base == MathS.e && NegativeNear(antilogarithm):
                    return (MathS.Ln(-antilogarithm), MathS.pi);
                case Arccosf(var argument) when Entity.IsRealNear(argument, x, dest, side) && SignNear(argument - 1, x, dest, side) is 1:
                    return (Integer.Zero, MathS.Ln(argument + MathS.Sqrt(argument.Pow(2) - 1)));
                default:
                    return null;
            }
            (Entity Re, Entity Im)? Parts(Entity part) => PartsNear(part, x, dest, side);
            bool NegativeNear(Entity part) => Entity.IsRealNear(part, x, dest, side) && SignNear(part, x, dest, side) is -1;
            bool PositiveNear(Entity part)
                => !part.ContainsNode(x) ? part.Evaled is Real { IsPositive: true }
                   : Entity.IsRealNear(part, x, dest, side) && SignNear(part, x, dest, side) is 1;
        }

        /// <summary>
        /// Whether <paramref name="difference"/> is 0 throughout a punctured one-sided
        /// neighbourhood of the destination: with every abs and sign in it whose argument keeps a
        /// sign there replaced by that argument or its negative, and by that sign, it simplifies to
        /// 0. Nothing is sampled, since a sample can land on a zero: sin(pi / x) is 0 at every
        /// power of ten.
        /// </summary>
        internal static bool VanishesNear(Entity difference, Variable x, Entity dest, ApproachFrom side)
        {
            var read = difference.Replace(node => node switch
            {
                Absf(var argument) when argument.ContainsNode(x) && SignNear(argument, x, dest, side) is { } sign
                    => sign > 0 ? argument : -argument,
                Signumf(var argument) when argument.ContainsNode(x) && SignNear(argument, x, dest, side) is { } sign
                    => Integer.Create(sign),
                _ => node
            });
            var simplified = read.Simplify();
            while (simplified is Providedf(var body, _)) simplified = body;
            return simplified == Integer.Zero;
        }

        /// <summary>
        /// How deep the rule may be applied to one limit. Differentiating both parts does not
        /// always make the quotient simpler -- x / sqrt(x^2 + 1) turns into sqrt(x^2 + 1) / x,
        /// which turns back, so the two stay indeterminate forever -- and without a bound the
        /// recursion below would not end. The bound has to leave room for the degree of a
        /// polynomial: x^10 / e^x takes ten steps.
        /// </summary>
        private const int MaxlHopitalDepth = 16;

        [ThreadStatic] private static int lHopitalDepth;

        /// <summary>
        /// Whether the limit being taken is one l'Hopital's rule asks for. A rule asked last, of what nothing else answers, is
        /// not asked of every quotient that rule writes on the way to declining.
        /// </summary>
        internal static bool IsDifferentiatingAQuotient => lHopitalDepth > 0;

        /// <summary>
        /// How many times in all the rule may differentiate a quotient while one limit is being
        /// computed. Bounding the depth alone does not bound the work: each step asks what the
        /// two parts of its quotient tend to, and those are limits the rule may be applied to
        /// in turn, so the steps fan out rather than follow one another, and sixteen deep is
        /// far more than sixteen of them. This is a backstop rather than the answer to that --
        /// the two conditions below are what keep the fan-out from starting.
        /// </summary>
        private const int MaxlHopitalApplications = 64;

        [ThreadStatic] private static int lHopitalApplications;

        [ThreadStatic] private static List<Entity>? lHopitalChain;

        /// <summary>
        /// Whether the rule is already partway through this very quotient. Differentiating both
        /// parts of sqrt(x^2 - x) / x gives its reciprocal, and differentiating that gives the
        /// first back, so the rule can go round for as long as the bound on its depth allows.
        /// Each step of the way costs a simplification and two limits of its own, which is why
        /// bounding the depth is not by itself enough to stop that limit running for a minute.
        /// </summary>
        private static bool AlreadyBeingDifferentiated(Entity quotient)
            => (lHopitalChain ??= new()).Contains(quotient);

        /// <summary>
        /// Whether <paramref name="expr"/> holds an arccotangent whose argument is 0 at <paramref name="dest"/>, where it
        /// jumps: it is arctan(1/t), with range (-pi/2, pi/2], so arccot(-0.001) = -1.5698 and arccot(0) = pi/2. Its value
        /// there is not its limit from below, as a step function's value at a jump is not.
        /// </summary>
        private static bool HasAnArccotangentAtItsJump(Entity expr, Variable x, Entity dest)
            => expr.Nodes.Any(node => node is Arccotanf(var argument) && argument.ContainsNode(x)
                                      && argument.Substitute(x, dest).Evaled is Complex { IsZero: true });

        /// <summary>
        /// The value of <paramref name="expr"/> at a finite <paramref name="dest"/>, where it is a finite real number and
        /// nothing in it jumps, which is its limit there; otherwise <see langword="null"/>.
        /// </summary>
        private static Entity? ItsValueAt(Entity expr, Variable x, Entity dest)
        {
            if (!dest.IsFinite || expr.Nodes.Any(node => node is Floorf or Ceilf or Roundf or Signumf or Piecewise || MayJump(node, x))
                || HasAnArccotangentAtItsJump(expr, x, dest))
                return null;
            var there = expr.Substitute(x, dest);
            return there.Evaled is Real { IsFinite: true, IsNaN: false } ? there.InnerSimplified : null;
        }

        /// <summary>
        /// The limit of a derivatives' quotient that grew past <see cref="GrewTooMuch"/>, read term by term at a finite
        /// destination without another step of the rule: each term has a finite value at the point, or is a product of
        /// factors with finite non-zero values there and a negative power of the variable's distance to it, a pole whose
        /// sign the side decides. Poles of one sign are that infinity; poles of both signs, or anything else, are
        /// <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// (sqrt(x) - erf(x)) / x at 0 from the right steps to 1/2 * x^(-1/2) - 2 / sqrt(pi) * e^(-x^2), which is +oo
        /// there and has no value at the point, so it was left unevaluated where 2.6.0 answered +oo, and so was
        /// floor(sqrt(x) - erf(x)), whose sign is read from that slope. Asking the grown quotient's limit with the rule
        /// kept out of it answers the same, but the descent it runs took seconds on the quotients that grow the most,
        /// and thirty on one of them. Reading the terms costs a substitution each.
        /// </remarks>
        private static Entity? ItsValueOrPoleAt(Entity applied, Variable x, Entity dest, ApproachFrom side)
        {
            if (!dest.IsFinite || side is ApproachFrom.BothSides
                || applied.Nodes.Any(node => node is Floorf or Ceilf or Roundf or Signumf or Piecewise || MayJump(node, x))
                || HasAnArccotangentAtItsJump(applied, x, dest))
                return null;
            var distance = dest is Integer { IsZero: true } ? (Entity)x : x - dest;
            Entity finite = Integer.Zero;
            var poles = 0;
            foreach (var (term, negated) in Terms(applied, false))
            {
                Entity value = Integer.One;
                Entity order = Integer.Zero;
                var logs = 0;
                if (!Factors(term, Integer.One, ref value, ref order, ref logs))
                    return null;
                if (order.Evaled is not Real { IsNaN: false, IsFinite: true } orderValue)
                    return null;
                if (value.Evaled is not Real { IsNaN: false, IsFinite: true, IsZero: false } coefficient)
                    return null;
                if (negated)
                    coefficient = -coefficient;
                // A power of the logarithm of the distance changes nothing beside a power of the distance itself,
                // which outweighs it, but alone it is a pole if it is above and vanishes if it is below. Only from the
                // right, where the logarithm is real, and negative, which is the sign each of its powers carries.
                var signOfLogs = logs % 2 == 0 ? 1 : -1;
                if (orderValue.IsPositive || orderValue.IsZero && logs < 0)
                    continue;
                if (orderValue.IsZero && logs == 0)
                {
                    finite += negated ? -value : value;
                    continue;
                }
                // (x - a)^k for k < 0 is positive to the right of a, and to the left (-1)^k where k is an integer and
                // not a real number at all where it is not.
                var signOfPower = side is ApproachFrom.Right || orderValue.IsZero ? 1
                    : orderValue is Integer { EInteger: var k } ? (k.IsEven ? 1 : -1)
                    : 0;
                if (signOfPower == 0)
                    return null;
                var sign = signOfPower * signOfLogs * (coefficient.IsPositive ? 1 : -1);
                if (poles != 0 && poles != sign)
                    return null;
                poles = sign;
            }
            if (poles != 0)
                return poles > 0 ? Real.PositiveInfinity : Real.NegativeInfinity;
            return finite.Evaled is Real { IsNaN: false, IsFinite: true } ? finite.InnerSimplified : null;

            // A sum over a constant, or a constant times one, is read a term at a time too.
            IEnumerable<(Entity Term, bool Negated)> Terms(Entity expr, bool negated)
                => expr switch
                {
                    Sumf(var left, var right) => Terms(left, negated).Concat(Terms(right, negated)),
                    Minusf(var left, var right) => Terms(left, negated).Concat(Terms(right, !negated)),
                    Divf(Sumf or Minusf, var divisor) when !divisor.ContainsNode(x)
                        => Terms(((Divf)expr).Dividend, negated).Select(term => (term.Term / divisor, term.Negated)),
                    Mulf(var factor, Sumf or Minusf) when !factor.ContainsNode(x)
                        => Terms(((Mulf)expr).Multiplicand, negated).Select(term => (factor * term.Term, term.Negated)),
                    _ => new[] { (expr, negated) }
                };

            // The factors of a product or a quotient, with the powers of the distance to the point added up in order,
            // and those of its logarithm in logs, and the rest multiplied into value at the point; false where a
            // factor is none of these.
            bool Factors(Entity expr, Entity power, ref Entity value, ref Entity order, ref int logs)
            {
                switch (expr)
                {
                    case Mulf(var left, var right):
                        return Factors(left, power, ref value, ref order, ref logs) && Factors(right, power, ref value, ref order, ref logs);
                    case Divf(var left, var right):
                        return Factors(left, power, ref value, ref order, ref logs) && Factors(right, -power, ref value, ref order, ref logs);
                    case Logf(var logBase, var argument) when argument == distance && logBase == MathS.e:
                        if (side is not ApproachFrom.Right || power.Evaled is not Integer { EInteger: var logPower } || !logPower.CanFitInInt32())
                            return false;
                        logs += logPower.ToInt32Unchecked();
                        return true;
                    case Powf(var @base, var exponent) when !exponent.ContainsNode(x) && @base == distance:
                        order += power * exponent;
                        return true;
                    case var _ when expr == distance:
                        order += power;
                        return true;
                    case var _ when !expr.ContainsNode(x):
                        value *= MathS.Pow(expr, power);
                        return true;
                    case var _ when ItsValueAt(expr, x, dest) is { } there && there.Evaled is Real { IsZero: false }:
                        value *= MathS.Pow(there, power);
                        return true;
                    // A whole power is its base's order that many times, where c * d^k to the n is c^n * d^(kn) exactly.
                    case Powf(var @base, Integer times):
                        return Factors(@base, power * times, ref value, ref order, ref logs);
                    default:
                        if (LeadingTerm(expr) is not var (leadingOrder, leadingLogs, leadingValue))
                            return false;
                        if (leadingLogs != 0)
                        {
                            if (power.Evaled is not Integer { EInteger: var leadingPower } || !leadingPower.CanFitInInt32())
                                return false;
                            logs += leadingLogs * leadingPower.ToInt32Unchecked();
                        }
                        order += power * leadingOrder;
                        value *= MathS.Pow(leadingValue, power);
                        return true;
                }
            }

            // A factor with no finite non-zero value at the point read as c * d^k, d the distance to it: a sum by its
            // terms of the lowest order, where their coefficients do not cancel, and one that vanishes there, a sum
            // among them, by the first of its derivatives that does not. The product rule leaves both inside one factor:
            // ln(cos(x) * sqrt(x)) / (1 / (e^(2x) - 1)) at 0 from the right steps to
            // -1/2 * (x^(-1/2) * cos(x) / 2 - sqrt(x) * sin(x)) * (e^(2x) - 1)^2 / (sqrt(x) * cos(x) * e^(2x)), whose
            // sum is of order -1/2 and whose e^(2x) - 1 is 2x to the first, so it is of order 1 and tends to 0. A
            // derivative read at the point is the Taylor coefficient only where the function is smooth there, so not
            // through an abs, and a value that is not a finite real at the point stops the reading. Of two terms of
            // the same order the one with more powers of the logarithm leads: (1 - cos(x)) * ln(x) + (x - sin(x)) / x
            // is x^2 * ln(x) / 2 to leading order, and (x - sin(x)) * ln(x) / x^3 at 0 from the right steps to it
            // over 3x^2, which is ln(x) / 6 and tends to -oo.
            (Entity Order, int Logs, Entity Value)? LeadingTerm(Entity expr)
            {
                if (ItsValueAt(expr, x, dest) is { } atThePoint && atThePoint.Evaled is Real { IsZero: true })
                    return ByItsDerivatives(expr);
                if (expr is Sumf or Minusf)
                {
                    Real? lowest = null;
                    var mostLogs = 0;
                    var parts = new List<(Real Order, int Logs, Entity Value)>();
                    foreach (var (term, negated) in Terms(expr, false))
                    {
                        Entity termValue = Integer.One, termOrder = Integer.Zero;
                        var termLogs = 0;
                        if (!Factors(term, Integer.One, ref termValue, ref termOrder, ref termLogs)
                            || termOrder.Evaled is not Real { IsNaN: false, IsFinite: true } termOrderValue)
                            return null;
                        parts.Add((termOrderValue, termLogs, negated ? -termValue : termValue));
                        if (lowest is null || termOrderValue < lowest || termOrderValue == lowest && termLogs > mostLogs)
                            (lowest, mostLogs) = (termOrderValue, termLogs);
                    }
                    if (lowest is null)
                        return null;
                    Entity coefficient = Integer.Zero;
                    foreach (var part in parts)
                        if (part.Order == lowest && part.Logs == mostLogs)
                            coefficient += part.Value;
                    return coefficient.Evaled is Real { IsNaN: false, IsFinite: true, IsZero: false }
                        ? (lowest, mostLogs, coefficient.InnerSimplified) : null;
                }
                // The logarithm of c * d^k, c > 0 and k not 0, is k * ln(d) + ln(c) and its error, which ln(d) outweighs:
                // ln(cos(x) * sqrt(x)) is ln(x) / 2 to leading order.
                if (expr is Logf(var logBase, var argument) && logBase == MathS.e && side is ApproachFrom.Right)
                {
                    Entity argumentValue = Integer.One, argumentOrder = Integer.Zero;
                    var argumentLogs = 0;
                    if (Factors(argument, Integer.One, ref argumentValue, ref argumentOrder, ref argumentLogs) && argumentLogs == 0
                        && argumentValue.Evaled is Real { IsNaN: false, IsFinite: true, IsPositive: true }
                        && argumentOrder.Evaled is Real { IsNaN: false, IsFinite: true, IsZero: false } k)
                        return (Integer.Zero, 1, k);
                }
                return null;
            }

            // The first derivative that is not 0 at the point, over its factorial, and its order.
            (Entity Order, int Logs, Entity Value)? ByItsDerivatives(Entity expr)
            {
                if (expr.Nodes.Any(static node => node is Absf))
                    return null;
                var derivative = expr;
                Entity factorial = Integer.One;
                for (var k = 1; k <= MaxVanishingOrderRead; k++)
                {
                    derivative = derivative.Differentiate(x);
                    factorial *= k;
                    if (ItsValueAt(derivative, x, dest) is not { } derivativeThere || derivativeThere.Evaled is not Real { IsNaN: false, IsFinite: true } read)
                        return null;
                    if (!read.IsZero)
                        return (Integer.Create(k), 0, (derivativeThere / factorial).InnerSimplified);
                }
                return null;
            }
        }

        /// <summary>How many derivatives <see cref="ItsValueOrPoleAt"/> takes of a vanishing factor to find its order.</summary>
        private const int MaxVanishingOrderRead = 3;

        /// <summary>
        /// Whether differentiating both parts has left a quotient bigger than the one it came
        /// from by more than a step on the way to an answer accounts for. Each step asks what
        /// the two parts of its quotient tend to, and a bigger quotient makes those two
        /// questions harder than the one being answered, so a step that grows without bound is
        /// a step away from an answer rather than towards one. One step of
        /// x^(3/2) * sqrt(1 + 1/x^2) / x^2 adds twelve nodes and the next adds twenty-six,
        /// which is that shape.
        /// </summary>
        /// <remarks>
        /// The room was a flat eight nodes, which is what growth looks like when the divisor is
        /// a power of the variable: differentiating that shrinks it, so the only thing that
        /// grows is the dividend and it grows by addition. A divisor that is a *product* of
        /// vanishing factors grows by the product rule instead, which is multiplication --
        /// x^2 * sin(x)^2 differentiates into a sum of two products, each about the size of the
        /// whole. Such a chain still terminates, since the order at which the divisor vanishes
        /// falls by one at every step, but it grows for as long as it takes to get there and
        /// only then collapses: 1/x^2 - 1/sin(x)^2 at 0 goes 17 -> 26 -> 33 -> 46 nodes before
        /// four steps settle it at -1/3. A flat budget cannot say that, and turned the first of
        /// those steps away, leaving the descent to answer +oo - +oo -- NaN, the claim that the
        /// limit does not exist -- for a limit that exists.
        /// <para/>
        /// So the room is the larger of the eight nodes and three fifths again, which is
        /// proportional where the growth is proportional and unchanged for the small quotients
        /// the flat budget was measured on. It is wider than the old rule everywhere, so no
        /// chain that reached an answer before is turned away now. It costs nothing on the
        /// shape that motivated the flat budget either: nineteen nodes to thirty-one is above
        /// three fifths again as surely as it is above eight more, so that chain still stops at
        /// the same step, and the limit still answers 0 in the same 240 ms. The corpus is
        /// unchanged at 112/117 and, in total time, within noise of where it was.
        /// </remarks>
        private static bool GrewTooMuch(Entity quotient, Entity applied)
            => applied.Nodes.Count() > Math.Max(quotient.Nodes.Count() + 8, quotient.Nodes.Count() * 8 / 5)
               || WholePowers(applied) > Math.Max(WholePowers(quotient) + 8, WholePowers(quotient) * 8 / 5);

        /// <summary>
        /// The whole exponents of <paramref name="expr"/>'s powers, added up: the growth a node count does not see.
        /// </summary>
        /// <remarks>
        /// <c>(e^(-1/x) - 1)^12</c> and <c>(e^(-1/x) - 1)^24</c> have the same nodes, and a chain whose divisor is
        /// a reciprocal power, <c>x^n / (1 / g^k)</c>, doubles k at every step, since the derivative of
        /// <c>1/g^k</c> is over <c>g^(2k)</c>: the limit of <c>(-ln(2)/ln(x))^(e^x - 1)</c> at 0 from the right
        /// went 6, 12, 24, ... and did not finish in ten minutes, the inner limits expanding the powers. A
        /// derivative lowers the degrees of a chain that is getting somewhere; so the same room as for the
        /// nodes, the larger of eight more and three fifths again.
        /// </remarks>
        private static int WholePowers(Entity expr)
            => expr.Nodes.Sum(static node => node is Powf(_, Integer { EInteger: var exponent }) && exponent.CanFitInInt32()
                ? Math.Abs(exponent.ToInt32Unchecked()) : 0);

        [ThreadStatic] private static bool suppresslHopital;

        /// <summary>
        /// One product broken into a numerator and a denominator, with every reciprocal factor
        /// taken into the latter. A product with no reciprocal factor in it comes back with a
        /// denominator of 1, which is what makes this usable term by term below.
        /// </summary>
        /// <remarks>
        /// A power of a quotient is one of these too, and is how a squared cosecant arrives:
        /// csc(x) is written 1/sin(x) in front of the descent, so csc(x)^2 reaches here as
        /// (1/sin(x))^2 with its denominator inside the power rather than at the top. Read as
        /// a factor with no denominator, csc(x)^2 - 1/x^2 at 0 was never put over a common
        /// denominator and came back unevaluated where it is 1/3.
        /// <para/>
        /// Only for a whole power, where (a/b)^n is a^n/b^n exactly. At a half it is not: the
        /// square root of 1/(-1) is i and the quotient of the two square roots is -i, and a
        /// limit taken of the second is a limit of a different function.
        /// </remarks>
        private static (Entity Numerator, Entity Denominator) SplitProduct(Entity expr)
        {
            Entity numerator = 1, denominator = 1;
            foreach (var factor in Mulf.LinearChildren(expr))
                switch (factor)
                {
                    case Powf(Divf(var dividend, var divisor), Integer { IsPositive: true } power):
                        numerator *= dividend.Pow(power);
                        denominator *= divisor.Pow(power);
                        break;
                    case Powf(var @base, Real { IsNegative: true } power):
                        denominator *= @base.Pow(-power);
                        break;
                    case Powf(var @base, Mulf(Real { IsNegative: true } coefficient, var rest)):
                        denominator *= @base.Pow(-coefficient * rest);
                        break;
                    case Divf(var dividend, var divisor):
                        numerator *= dividend;
                        denominator *= divisor;
                        break;
                    default:
                        numerator *= factor;
                        break;
                }
            return (numerator, denominator);
        }

        /// <summary>
        /// How many terms of a sum are worth putting over a common denominator. Each one
        /// multiplies the numerator by every other term's denominator, so the expression grows
        /// with the square of the count, and the rule below has to differentiate whatever comes
        /// out of it. Two and three terms is what the forms that need this are written with.
        /// </summary>
        private const int MaxTermsOverACommonDenominator = 3;

        /// <summary>
        /// The expression rewritten as a single quotient, or <see langword="null"/> where it is
        /// not one to begin with and nothing is gained by writing it as one. The rule below only
        /// reads quotients, and two kinds of expression are quotients without being written as
        /// one.
        /// <para/>
        /// A product with a reciprocal factor: <c>lim x -&gt; +oo x^4 * e^(-x)</c> came out as
        /// NaN while the same limit written <c>x^4 / e^x</c> gave 0 --
        /// https://github.com/asc-community/AngouriMath/issues/596.
        /// <para/>
        /// And a sum of them, which is where the differences of two divergent parts at a finite
        /// point live: <c>1/x - 1/sin(x)</c> at 0 is +oo - +oo on the right and -oo - -oo on the
        /// left, and nothing in the descent takes a difference apart any further than asking
        /// what each half tends to. Over the common denominator it is
        /// <c>(sin(x) - x) / (x * sin(x))</c>, which is 0/0 and which the rule settles at 0 in
        /// three steps.
        /// </summary>
        private static Entity? AsQuotient(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (expr is Mulf)
            {
                // Taking the reciprocal factors out is the better reading where it gives the
                // rule something it can use -- x * e^(-x) comes out as the clean x / e^x -- so
                // it is tried first. But it can also hide the indeterminacy rather than expose
                // it: tan(x) * ln(x) has been written sin(x) / cos(x) * ln(x) by the time it
                // arrives, and splitting on the reciprocal gives sin(x) * ln(x) / cos(x), whose
                // divisor tends to 1. That is no longer a quotient the rule reads, so the other
                // arrangement is tried in its place rather than after it.
                var (numerator, denominator) = SplitProduct(expr);
                if (denominator != 1 && IsIndeterminateQuotient(numerator, denominator, x, dest, side))
                    return numerator / denominator;
                return AsQuotientOfVanishingAndDiverging(expr, x, dest, side)
                    ?? (denominator == 1 ? null : numerator / denominator);
            }
            if (expr is not (Sumf or Minusf))
                return null;
            var terms = Sumf.LinearChildren(expr).ToList();
            if (terms.Count > MaxTermsOverACommonDenominator)
                return null;
            Entity? combined = null, common = null;
            var worthIt = false;
            foreach (var term in terms)
            {
                var (numerator, denominator) = SplitProduct(term);
                // A denominator that does not contain x is a constant factor and putting the sum
                // over it gains nothing, while still costing the rule an expression to
                // differentiate. It is the denominators that vanish or diverge that make the
                // difference indeterminate, and those are the ones that contain x.
                worthIt |= denominator != 1 && denominator.ContainsNode(x);
                (combined, common) = combined is null || common is null
                    ? (numerator, denominator)
                    : (combined * denominator + numerator * common, common * denominator);
            }
            return worthIt && combined is { } && common is { } ? (combined / common).InnerSimplified : null;
        }

        /// <summary>
        /// Whether a quotient is one of the two forms l'Hopital's rule reads: 0/0 or oo/oo.
        /// </summary>
        private static bool IsIndeterminateQuotient(Entity numerator, Entity denominator, Variable x, Entity dest, ApproachFrom side)
        {
            var above = EvalAssumingContinuous(numerator.Limit(x, dest, side));
            var below = EvalAssumingContinuous(denominator.Limit(x, dest, side));
            return above == 0 && below == 0 || DivergesDecidedly(above) && DivergesDecidedly(below);
        }

        /// <summary>
        /// A product of something vanishing with something diverging, written as the quotient
        /// of the diverging factor by the reciprocal of the vanishing one, or
        /// <see langword="null"/> where it is not that shape.
        /// </summary>
        /// <remarks>
        /// This is the other way a product can be indeterminate without being written as a
        /// quotient, and the split above cannot see it: <c>sin(x) * ln(x)</c> has no reciprocal
        /// factor at all, so both halves go into the numerator and it comes back unchanged.
        /// <para/>
        /// The diverging factor goes on top and the vanishing one is inverted underneath, not
        /// the other way round, though both give an indeterminate quotient. Differentiating
        /// <c>ln(x) / csc(x)</c> gets rid of the logarithm and arrives at an answer; the other
        /// arrangement, <c>sin(x) / (1 / ln(x))</c>, differentiates into a product of the same
        /// shape as the one it started from and goes round.
        /// </remarks>
        private static Entity? AsQuotientOfVanishingAndDiverging(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            Entity? vanishing = null, diverging = null;
            Entity rest = 1;
            foreach (var factor in Mulf.LinearChildren(expr))
            {
                if (!factor.ContainsNode(x))
                {
                    rest *= factor;
                    continue;
                }
                var limit = EvalAssumingContinuous(factor.Limit(x, dest, side));
                if (vanishing is null && limit == 0)
                    vanishing = factor;
                else if (diverging is null && DivergesDecidedly(limit))
                    diverging = factor;
                else
                    rest *= factor;
            }
            if (vanishing is not { } zero || diverging is not { } infinity)
                return null;
            // The leftover factors are split rather than multiplied on top, because the children
            // of a product arrive flattened through any division in it: tan(x) * ln(x) comes
            // apart into sin(x), cos(x)^(-1) and ln(x), and putting that cos(x)^(-1) into the
            // numerator would rebuild the very product this is meant to take apart -- the
            // quotient would simplify straight back to it and the rule would be handed its own
            // input. Into the denominator it gives ln(x) / (cos(x) / sin(x)), which is oo/oo
            // and which the rule settles at 0.
            var (restNumerator, restDenominator) = SplitProduct(rest);
            // At an infinity a power of the variable is the one exception, and it is inverted instead: its
            // reciprocal is another power, which differentiating lowers, where the reciprocal of the vanishing
            // factor squares it on every step. x^2 * ln(1 - 1 / x) at +oo went to x^3 * ln(1 - 1 / x)^2, then
            // x^4 * ln(1 - 1 / x)^3, for three seconds; written ln(1 - 1 / x) / x^(-2) it is settled in one. A
            // vanishing factor that leaves the reals keeps the old arrangement: over the power,
            // (sqrt(x) - erf(x)) / x at 0 from the left, which reaches here at +oo with sqrt(-1 / x) in it, came
            // out a directed complex infinity rather than unevaluated.
            if (!dest.IsFinite && IsAPowerOfTheVariable(infinity, x) && !LeavesTheRealsOnTheApproach(zero, x, dest, side))
                return restNumerator * zero / (restDenominator * (1 / infinity)).InnerSimplified;
            return restNumerator * infinity / (restDenominator * (1 / zero)).InnerSimplified;

            static bool IsAPowerOfTheVariable(Entity factor, Variable x)
                => factor == x || factor is Powf(var @base, Number) && @base == x;
        }

        /// <remarks>
        /// The side is carried through because the rule is stated one-sidedly to begin with --
        /// the two-sided case is the two one-sided ones agreeing -- so it is the same rule
        /// either way, asked of the same quotient under the same premises. Carrying it is what
        /// lets the rule answer where the two-sided reading has nothing to say, and the two
        /// questions the rule asks along the way are both of that kind: what the parts tend to,
        /// and what the differentiated quotient tends to. For <c>(1 - cos(x)) / x^3</c> at 0
        /// the second of those reaches <c>sin(x) / (3x^2)</c>, which is +oo on the right and
        /// -oo on the left, so asking about both sides at once gives NaN and the step is
        /// wasted. Asked one side at a time it answers.
        /// </remarks>
        private static Entity? ApplylHopitalRule(Entity expr, Variable x, Entity dest, ApproachFrom side = ApproachFrom.BothSides)
        {
            if (lHopitalDepth == 0)
                lHopitalApplications = 0;
            if (lHopitalDepth >= MaxlHopitalDepth || lHopitalApplications >= MaxlHopitalApplications || suppresslHopital)
                return null;
            // A factor with a symbol in it and not the variable is taken out, and what is left is asked whole: with it in, no
            // limit of a part is a number, and the rule differentiated a e^(e^x) sin(1/x) at +oo without an end.
            // https://github.com/asc-community/AngouriMath/issues/3061
            if (WithTheSymbolsTakenOut(expr, x, dest, side) is { } withoutTheSymbols)
                return withoutTheSymbols;
            // Held for the whole of the rule and not just for the recursive call below, since
            // asking what the two parts tend to is itself a limit that the rule may be applied
            // to, and counting only the recursion left those two free to nest without a bound.
            lHopitalDepth++;
            try { return ApplylHopitalRuleImpl(expr, x, dest, side); }
            finally { lHopitalDepth--; }
        }

        /// <summary>
        /// Whether a step function in <paramref name="expr"/> jumps in every neighbourhood of the
        /// destination: a floor, a ceil or a round whose argument does not tend to a finite value,
        /// or a sign whose argument has no limit, and so may cross zero all the way in.
        /// </summary>
        /// <remarks>
        /// l'Hopital's rule needs both parts differentiable on a punctured neighbourhood of the
        /// destination. The derivative of floor(x) is 0 provided not x in ZZ, and every
        /// neighbourhood of +oo holds integers, so floor(x) / x at +oo read 0 / 1 and answered 0,
        /// where it is 1. Where the argument tends to a finite value the step is constant on
        /// either side of the destination, and the rule holds there.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2281">#2281</a>
        /// </remarks>
        internal static bool HasAStepThatJumpsNear(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            return expr.Nodes.Any(node => node switch
            {
                Floorf(var argument) => DoesNotSettle(argument),
                Ceilf(var argument) => DoesNotSettle(argument),
                Roundf(var argument) => DoesNotSettle(argument),
                Signumf(var argument) => argument.ContainsNode(x)
                    && EvalAssumingContinuous(argument.Limit(x, dest, side)) is not Real { IsNaN: false },
                // A remainder jumps where the floor of its quotient does, and what else jumps and is not decided near the
                // destination may jump all the way in. https://github.com/asc-community/AngouriMath/issues/3162
                Modf(var dividend, var divisor) => DoesNotSettle(dividend / divisor),
                PrimePif(var argument) => DoesNotSettle(argument),
                _ => MayJump(node, x)
            });
            bool DoesNotSettle(Entity argument) => argument.ContainsNode(x)
                && EvalAssumingContinuous(argument.Limit(x, dest, side)) is not Real { IsFinite: true };
        }

        /// <summary>
        /// The factors of <paramref name="expr"/> that are continuous at a finite destination with a
        /// finite non-zero value there, as that value, or that tend to a finite non-zero limit at an
        /// infinite one, as that limit, and the product of the rest.
        /// </summary>
        /// <remarks>
        /// l'Hopital's rule differentiates both parts of the quotient, and a factor that tends to a
        /// number other than 0 only makes the derivative larger: lim c(x) f(x) / g(x) is c(a) lim
        /// f(x) / g(x). The product rule doubles it each time round, and with tanh written through
        /// exponentials (1 - tanh(x)^2) * x * (1 + x^2) / tanh(x) at 0 from the right did not finish
        /// in a minute, where x * (1 + x^2) / tanh(x) takes a tenth of a second. Only a factor real
        /// for real x and with no step in it, so that its value at the point is its limit from
        /// either side.
        /// <para/>
        /// At an infinity there is no value to substitute, and the factor's limit stands in for it:
        /// lim c(x) f(x) / g(x) is lim c(x) times lim f(x) / g(x) wherever the first is a finite
        /// number other than 0. Left in, tanh(x) * x / (x + tanh(x)) at +oo did not finish in a
        /// minute, and with it ln(x + tanh(x)) / ln(x), whose derivatives' quotient it is; taken
        /// out, x / (x + tanh(x)) is 1.
        /// </remarks>
        private static (Entity Value, Entity Others) TakeOutContinuousFactors(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (expr is not Mulf)
                return (Integer.One, expr);
            Entity value = Integer.One, rest = Integer.One;
            var any = false;
            Gather(expr);
            return any && rest.ContainsNode(x) ? (value.InnerSimplified, rest.InnerSimplified) : (Integer.One, expr);

            // A quotient is asked whole before it is taken apart. tanh(x) written through exponentials
            // is (e^(2x) - 1) / (e^(2x) + 1), which tends to 1 at +oo, while its two parts tend to +oo
            // and to 0 and neither is taken out.
            void Gather(Entity node)
            {
                if (node is Mulf(var left, var right))
                {
                    Gather(left);
                    Gather(right);
                }
                else if (TakeOut(node))
                    return;
                else if (node is Divf)
                    foreach (var factor in Mulf.LinearChildren(node))
                    {
                        if (!TakeOut(factor))
                            rest *= factor;
                    }
                else
                    rest *= node;
            }

            bool TakeOut(Entity factor)
            {
                if (factor.ContainsNode(x)
                    && !factor.Nodes.Any(node => node is Floorf or Ceilf or Roundf or Signumf or Piecewise || MayJump(node, x))
                    && !(dest.IsFinite && HasAnArccotangentAtItsJump(factor, x, dest))
                    && TreeAnalyzer.IsRealValued(factor, x)
                    && (dest.IsFinite ? factor.Substitute(x, dest) : IsAPolynomialPower(factor, x) ? MathS.NaN : ComputeLimit(factor, x, dest, side) ?? MathS.NaN) is var there
                    && there.Evaled is Real { IsFinite: true, IsNaN: false, IsZero: false })
                {
                    value *= there;
                    any = true;
                    return true;
                }
                return false;
            }
        }

        /// <summary>Whether <paramref name="node"/> is built from <paramref name="x"/> and real constants by sums, differences, products and positive whole powers.</summary>
        private static bool IsAPolynomialIn(Entity node, Variable x) => node switch
        {
            _ when !node.ContainsNode(x) => node.Evaled is Real { IsFinite: true },
            Variable variable => variable == x,
            Sumf(var left, var right) => IsAPolynomialIn(left, x) && IsAPolynomialIn(right, x),
            Minusf(var left, var right) => IsAPolynomialIn(left, x) && IsAPolynomialIn(right, x),
            Mulf(var left, var right) => IsAPolynomialIn(left, x) && IsAPolynomialIn(right, x),
            Powf(var @base, Integer { EInteger.Sign: > 0 }) => IsAPolynomialIn(@base, x),
            _ => false
        };

        /// <summary>
        /// Whether <paramref name="factor"/> is a polynomial in <paramref name="x"/> that is not a
        /// constant, or one to a whole power, which at an infinity tends to an infinity or to 0 and
        /// never to a finite number other than 0, so that asking its limit is wasted.
        /// </summary>
        private static bool IsAPolynomialPower(Entity factor, Variable x)
            => factor.ContainsNode(x) && (factor is Powf(var @base, Integer) ? IsAPolynomialIn(@base, x) : IsAPolynomialIn(factor, x));

        /// <summary>
        /// <paramref name="numerator"/> over <paramref name="denominator"/> with every factor in
        /// <paramref name="x"/> that is not identically 0 and is written on both sides to a whole
        /// power divided out by the smaller of the two powers; null where there is none.
        /// </summary>
        /// <remarks>
        /// A polynomial that is not identically 0 has finitely many zeros, so it is not 0 anywhere
        /// on a punctured neighbourhood of a point or of an infinity close enough in, and the two
        /// quotients agree there. A factor analytic where it is defined and not identically 0 has
        /// zeros that may gather at the destination but fill no interval, so the quotient with it
        /// cancelled agrees with the other wherever the other is defined, and where it has a limit
        /// the other has the same one. l'Hopital's rule turns ln(sinh(x)^3) into a quotient with
        /// (e^x - e^(-x))^2 above and (e^x - e^(-x))^3 below, and (sinh(x)^3)^tan(x) at 0, which
        /// is 1, was left unevaluated from each side for differentiating them. Differentiated instead, the factor is carried through the product
        /// rule with everything beside it: (x - pi)^2 / ((x + tanh(x)) * (x - pi)) at +oo took
        /// seven seconds, where x^2 / ((x + tanh(x)) * x), whose x the normalisation cancels, took
        /// a fortieth of one; and ln(x + tanh(x)) / ln((x - pi)^2), which l'Hopital's rule turns
        /// into the first, did not finish.
        /// </remarks>
        private static Entity? WithTheFactorsOnBothSidesCancelled(Entity numerator, Entity denominator, Variable x)
        {
            var above = Powers(numerator);
            var below = Powers(denominator);
            var cancelledAny = false;
            foreach (var @base in above.Keys.ToList())
                if (below.TryGetValue(@base, out var underneath) && @base.ContainsNode(x)
                    && (IsAPolynomialIn(@base, x) ? !VanishesIdentically(@base) : IsAnalyticAndNotZero(@base)))
                {
                    var common = Math.Min(above[@base], underneath);
                    above[@base] -= common;
                    below[@base] -= common;
                    cancelledAny = true;
                }
            if (!cancelledAny)
                return null;
            // Only where what is left above is still a function of x: 3x^2 / (x^3 * f(x)) at 0
            // became 3 / (x * f(x)), which is no longer a question for this rule, and the limits
            // machinery took more than twenty seconds over it where differentiating took one. What
            // is left below may be a constant, and then the quotient is a product whose limit is
            // asked as one: x^3 * arccsc(-x) * sqrt(1 - 1 / x^2) / x^2 at +oo is -1, and
            // differentiated instead it grew past the rule's bound and was left unevaluated.
            var (top, bottom) = (Rebuild(above), Rebuild(below));
            return top.ContainsNode(x) ? top / bottom : null;

            static Dictionary<Entity, int> Powers(Entity side)
            {
                var powers = new Dictionary<Entity, int>();
                foreach (var factor in Mulf.LinearChildren(side))
                {
                    var (@base, power) = factor is Powf(var repeated, Integer { EInteger.Sign: > 0 } times) && times.EInteger.CanFitInInt32()
                        ? (repeated, times.EInteger.ToInt32Unchecked()) : (factor, 1);
                    powers[@base] = powers.TryGetValue(@base, out var already) ? already + power : power;
                }
                return powers;
            }
            static Entity Rebuild(Dictionary<Entity, int> powers)
            {
                Entity built = Integer.One;
                foreach (var pair in powers)
                    if (pair.Value > 0)
                        built *= pair.Value == 1 ? pair.Key : MathS.Pow(pair.Key, pair.Value);
                return built.InnerSimplified;
            }
            // Any other base is cancelled only where it is made of functions analytic where they
            // are defined, so that one that is not 0 everywhere has zeros that do not fill an
            // interval, and only where it is plainly not 0 at a point: an abs, a sign, a step or
            // a piecewise can be 0 on one side and not the other, as abs(x) - x is, and
            // sin(x)^2 + cos(x)^2 - 1 is 0 though it may evaluate to a rounding error.
            bool IsAnalyticAndNotZero(Entity @base)
                => !@base.Nodes.Any(node => node is Absf or Signumf or Floorf or Ceilf or Roundf or Piecewise or Providedf || MayJump(node, x))
                   && (ClearlyNotZero(@base.Substitute(x, Rational.Create(7, 3))) || ClearlyNotZero(@base.Substitute(x, Rational.Create(-11, 5))));
            static bool ClearlyNotZero(Entity value)
                => value.Evaled is Complex { IsFinite: true } number && !number.IsNaN && Complex.Abs(number) > Rational.Create(1, 1000);
            // At two points, since a polynomial that is not 0 everywhere may still be 0 at one:
            // x - x is not cancelled, as 0 / 0 is not 1.
            bool VanishesIdentically(Entity polynomial)
                => polynomial.Substitute(x, Rational.Create(7, 3)).Evaled == Integer.Zero
                   && polynomial.Substitute(x, Rational.Create(-11, 5)).Evaled == Integer.Zero;
        }

        /// <summary>
        /// <c>u e^(-W(u))</c> as <c>W(u)</c>, which is the definition of W. The derivative of W(x) is e^(-W(x)) / (1 + W(x)), and
        /// left written so W(x) / ln(x) at +oo, which is 1, was differentiated until the rule gave up.
        /// https://github.com/asc-community/AngouriMath/issues/3061
        /// </summary>
        private static Entity AsTheProductLogarithm(Entity node)
            => node switch
            {
                Mulf(var factor, Powf(var @base, Mulf(Integer(-1), LambertWf(_, var of) w))) when @base == MathS.e => TimesTheExponentialOfMinus(w, factor, of) ?? node,
                Mulf(Powf(var @base, Mulf(Integer(-1), LambertWf(_, var of) w)), var factor) when @base == MathS.e => TimesTheExponentialOfMinus(w, factor, of) ?? node,
                Powf(var @base, Minusf(var exponent, LambertWf(_, Powf(var ofBase, var of)) w))
                    when exponent == of && @base == MathS.e && ofBase == MathS.e => w,
                _ => node
            };

        /// <summary>A factor times e^(-W(u)): W(u) for u, and W(u) (u + c) / u for u + c.</summary>
        private static Entity? TimesTheExponentialOfMinus(LambertWf logarithm, Entity factor, Entity argument)
            => factor == argument ? logarithm
                : factor is Sumf && Sumf.LinearChildren(factor).Contains(argument) ? logarithm * (factor / argument)
                : null;

        private static Entity? ApplylHopitalRuleImpl(Entity expr, Variable x, Entity dest, ApproachFrom side)
        {
            if (expr is not Divf && AsQuotient(expr, x, dest, side) is { } quotient)
                expr = quotient;
            if (expr is Divf(var num, var den))
                if (num.Limit(x, dest, side) is var numExact && den.Limit(x, dest, side) is var denExact
                    && EvalAssumingContinuous(numExact) is var numLimit && EvalAssumingContinuous(denExact) is var denLimit)
                {
                    // The parts asked whole may make a form that is not indeterminate, where the descent
                    // read one of them part by part as one that is: cot(x) - 1/x at 0 is +oo - +oo to the
                    // descent and 0 asked whole, and (cot(x) - 1/x) / ln(x) at 0 from the right, 0 over
                    // -oo, was left unevaluated. The rule has nothing to differentiate there, and the
                    // quotient of the two limits is the limit. Two-sided at a point, only where the
                    // quotient is real on both sides: a side with no real values makes no two-sided
                    // limit, the convention x^x at 0 is held to, and sinh(-1) (x^x - 1) is not 0.
                    if ((side is not ApproachFrom.BothSides || !dest.IsFinite || IsRealOnBothSides(expr, x, dest))
                        && QuotientOfDeterminateLimits(numExact, numLimit, denExact, denLimit) is { } determinate)
                        return determinate;
                    if (numLimit == 0 && denLimit == 0 ||
                            DivergesDecidedly(numLimit) && DivergesDecidedly(denLimit)
                            || DivergesDecidedly(denLimit) && GrowsWithoutADirectionOnTheAxes(num, numLimit, x, dest, side)
                            || DivergesDecidedly(numLimit) && GrowsWithoutADirectionOnTheAxes(den, denLimit, x, dest, side))
                        if (num is not Number && den is not Number)
                            if (num.ContainsNode(x) && den.ContainsNode(x)
                                && !HasAStepThatJumpsNear(expr, x, dest, side))
                            {
                                var (numValue, numRest) = TakeOutContinuousFactors(num, x, dest, side);
                                var (denValue, denRest) = TakeOutContinuousFactors(den, x, dest, side);
                                var taken = (numValue / denValue).InnerSimplified;
                                // A factor written on both sides is divided out rather than
                                // differentiated, and the smaller quotient is asked instead.
                                if (WithTheFactorsOnBothSidesCancelled(numRest, denRest, x) is { } cancelled)
                                    return ComputeLimit(cancelled, x, dest, side) is { } cancelledLimit ? Times(taken, cancelledLimit) : null;
                                // The rule is a theorem about real functions. Its proof is Cauchy's mean value theorem,
                                // which fails for a complex-valued denominator: x / (x + x^2 e^(i/x^2)) at 0 from the
                                // right tends to 1, while the quotient of the derivatives tends to 0. It holds where the
                                // denominator's derivative keeps one direction, c h' with h' real: the denominator is
                                // then c h + d, and the quotient is the real rule's over h, applied to the numerator's
                                // real and imaginary parts apart (and d vanishes against h where h grows, or is real
                                // where it vanishes). ln(x) at 0 from the left is ln(abs(x)) + i pi, whose derivative
                                // 1/x is real. Where the denominator's derivative is seen to turn beside the destination,
                                // the quotient is read upside down, 1/g over 1/f, which is the same indeterminate form
                                // and may have a denominator that does not: x^pi / log(x, 2) at 0 from the left, whose
                                // denominator is ln(2) / (ln(abs(x)) + i pi), is ln(x) / (ln(2) x^(-pi)) that way, and
                                // the derivative of x^(-pi) keeps its direction. Otherwise it is turned away.
                                // So, for its cost and not its truth, is a power of a negative base to a moving exponent:
                                // its derivatives are the same power again, and the rule differentiated them chain after
                                // chain: x^(x - 1) * x at 0 from the left took 5 s, where it is 1 by its exponent in
                                // under 1 s. https://github.com/asc-community/AngouriMath/issues/2697
                                if (HasAMovingPowerOfANegativeBaseBeside(numRest, x, dest, side)
                                    || HasAMovingPowerOfANegativeBaseBeside(denRest, x, dest, side))
                                    return null;
                                if (TurnsBeside(denRest.DerivativeBesideThePoint(x), x, dest, side))
                                {
                                    var (upsideDownAbove, upsideDownBelow) = ((1 / denRest).InnerSimplified, (1 / numRest).InnerSimplified);
                                    if (TurnsBeside(upsideDownBelow.DerivativeBesideThePoint(x), x, dest, side))
                                        return null;
                                    (numRest, denRest) = (upsideDownAbove, upsideDownBelow);
                                }
                                // Simplified, because the shape of the quotient is what the
                                // machinery below matches on and differentiation does not
                                // produce it: d/dx ln(x)^2 is 2 * ln(x) * (1 / x), a product
                                // with a quotient inside rather than the quotient
                                // 2 * ln(x) / x, and only the second has a limit here.
                                var applied = (numRest.DerivativeBesideThePoint(x) / denRest.DerivativeBesideThePoint(x)).Simplify();
                                // The domain condition simplification leaves behind is what the
                                // derivative of a logarithm or a root carries, and a Providedf is
                                // not a continuous node, so the quotient would be turned away
                                // unread. Limits already treat the expression as continuous, as
                                // SimplifyAndComputeLimitToInfinity does with the same shape.
                                while (applied is Providedf(var body, _)) applied = body;
                                if (expr.Nodes.Any(static node => node is LambertWf))
                                    applied = applied.Replace(AsTheProductLogarithm);
                                // And a factor written on both sides of it is divided out, as it is from the quotient
                                // above, since simplification leaves a power of the variable on both sides beside a root
                                // of something in it: arccsc(-x) / (1 / x^3) at +oo differentiates into
                                // -1/3 * x^6 / (x^4 * sqrt(1 - 1 / x^2)), whose powers count as growth, and
                                // x^3 * arccsc(-x), which is -oo there, was left unevaluated.
                                var (appliedAbove, appliedBelow) = SplitProduct(applied);
                                if (WithTheFactorsOnBothSidesCancelled(appliedAbove.InnerSimplified, appliedBelow.InnerSimplified, x) is { } appliedCancelled)
                                    applied = appliedCancelled;
                                // A derivative the library cannot compute comes back unevaluated
                                // (https://github.com/asc-community/AngouriMath/issues/958), and
                                // differentiating *that* again only raises its Iterations -- so
                                // every pass produces a quotient the chain below has not seen and
                                // AlreadyBeingDifferentiated never fires. The factorial reaches
                                // here and ran to 200,000 differentiations before this guard.
                                // l'Hopital has nothing to say about a derivative it cannot take.
                                if (applied.Nodes.Any(node => node is Derivativef))
                                    return null;
                                if (AlreadyBeingDifferentiated(applied))
                                    return null;
                                // The bound is on differentiating again, and a quotient that has a value at
                                // a finite destination needs no more of it: the product rule doubles
                                // cos(x) * (e^x - e^(-x)), and its derivatives' quotient, which is 2 at 0,
                                // was turned away, so cos(x) * sinh(x) / sin(x) from the right at 0 was
                                // left unevaluated, and ln(sin(x)) / ln(sinh(x)) with it.
                                // At an infinity the growth is measured against what was differentiated, not
                                // against the quotient with the settling factors still in it, which the
                                // taking out would otherwise count as room to grow:
                                // log(x, 1/2) ^ (e^x - sgn(x)) at 0 from the right, whose descent reaches
                                // here at +oo with e^(1/x) taken out, took nine seconds where it took a half.
                                // At a finite point the bound is as it was, whose taking out it was set for.
                                // A value at the point is read expanded too, where powers of the variable
                                // that the product rule left apart are gathered: ln(sqrt(x) * cos(x)) / (1 / x)
                                // becomes -x^(3/2) * (x^(-1/2) * cos(x) / 2 - sqrt(x) * sin(x)) * sec(x), which
                                // has no value at 0 as written, since x^(-1/2) has none, and expanded is
                                // -x * cos(x) * sec(x) / 2 + x^2 * sin(x) * sec(x), which is 0 there. A limit of the grown
                                // quotient, even with the rule kept out of it, cost seconds per step.
                                if (GrewTooMuch(dest.IsFinite ? expr : numRest / denRest, applied))
                                    return ItsValueAt(applied, x, dest) is { } value ? Times(taken, value)
                                         : dest.IsFinite && ItsValueAt(applied.Expand().InnerSimplified, x, dest) is { } expanded ? Times(taken, expanded)
                                         : dest.IsFinite && ItsValueOrPoleAt(applied, x, dest, side) is { } read ? Times(taken, read)
                                         : null;
                                // At a finite point the term-by-term reading is asked before another step too: it costs a
                                // substitution a factor, where the descent through the quotient may cost seconds.
                                // tanh(x) * ln(cos(x) * sqrt(x)) at 0 from the right reaches here with e^(2x) + 1 taken
                                // out, so what was differentiated is smaller and the step does not count as grown, and the
                                // descent through -1/2 * (x^(-1/2) * cos(x) / 2 - sqrt(x) * sin(x)) * (e^(2x) - 1)^2 / ...
                                // ran out of time where the reading says 0 at once.
                                if (dest.IsFinite && ItsValueOrPoleAt(applied, x, dest, side) is { } readFirst)
                                    return Times(taken, readFirst);
                                lHopitalApplications++;
                                MultithreadingFunctional.ExitIfCancelled();
                                lHopitalChain!.Add(applied);
                                try
                                {
                                    if (ComputeLimit(applied, x, dest, side) is { } resLim)
                                        return Times(taken, resLim);
                                }
                                finally { lHopitalChain.RemoveAt(lHopitalChain.Count - 1); }
                            }
                }
            return null;
            // A limit times the value taken out: unchanged where nothing was, exact where the limit is
            // finite, and the infinity itself where it is one, since a finite non-zero real times +oo
            // is +oo or -oo and a caller compares against that.
            static Entity Times(Entity taken, Entity limit)
                => taken == Integer.One ? limit
                   : limit.Evaled is Real { IsFinite: false, IsNaN: false } && (taken * limit).Evaled is Real { IsNaN: false } infinity ? infinity
                   : (taken * limit).InnerSimplified;
        }

        /// <summary>
        /// The limit of a quotient whose parts' limits make a determinate form, or <see langword="null"/> where they
        /// do not: a finite limit over an infinite one is 0, an infinite one over a finite one other than 0 is the
        /// infinity with the sign of the two, and a finite one over a finite one other than 0 is their quotient.
        /// 0/0 and oo/oo are left to l'Hopital's rule, and anything over 0 to the side it is approached from.
        /// </summary>
        private static Entity? QuotientOfDeterminateLimits(Entity numExact, Entity numLimit, Entity denExact, Entity denLimit)
            => (numLimit, denLimit) switch
            {
                (Real { IsNaN: false, IsFinite: true }, Real { IsNaN: false, IsFinite: false }) => Integer.Zero,
                (Real { IsNaN: false, IsFinite: false } infinity, Real { IsNaN: false, IsFinite: true, IsZero: false } divisor)
                    => infinity.IsNegative == divisor.IsNegative ? Real.PositiveInfinity : Real.NegativeInfinity,
                (Real { IsNaN: false, IsFinite: true }, Real { IsNaN: false, IsFinite: true, IsZero: false })
                    => (numExact / denExact).InnerSimplified,
                _ => null
            };

        /// <summary>
        /// How deep one limit may go into rewriting itself. Each of the rewrites below hands
        /// back another limit to take, and that one is entitled to be rewritten in turn, so
        /// without a bound the work would multiply.
        /// </summary>
        private const int MaxRewriteDepth = 2;

        [ThreadStatic] private static int rewriteDepth;

        /// <summary>
        /// The readings that need the expression rewritten before any solver can see anything
        /// in it. Every one of them costs an expansion or a simplification of the whole
        /// expression, which is why this sits here rather than in the descent that visits each
        /// of its parts, and why it is reached only once it is settled that the expression as
        /// written has no answer.
        /// </summary>
        private static Entity? SolveByRewriting(Entity expr, Variable x, Entity dest)
        {
            if (rewriteDepth >= MaxRewriteDepth)
                return null;
            // -oo is +oo with -x written for x, the same substitution the solvers are handed.
            // Reading the growth of a root off x^d depends on it: x^d is positive in the one
            // direction only.
            if (dest.Evaled is Real { IsNegative: true })
                expr = expr.Substitute(x, -x);
            // Everything below reads the expression on its way to +oo, which after the
            // substitution is where it is going -- while the approach in scope is still the one
            // the limit was asked for. A sign read against -oo of an expression written in -x is
            // the opposite sign: the simplifier took -x and 1 - x for positive, gathered
            // ln(-x) + ln(1 - x) into one logarithm, and lim x->-oo ln(x) + ln(x + 1) - ln(x^2 + x)
            // came back 0 where it is 2 pi i.
            // https://github.com/asc-community/AngouriMath/issues/2022
            var outerApproach = EnterApproach(x, Real.PositiveInfinity);
            try { return SolveByRewritingTowardsInfinity(expr, x); }
            finally { LeaveApproach(outerApproach); }
        }

        /// <summary>
        /// <see cref="SolveByRewriting"/> once the destination is +oo.
        /// </summary>
        private static Entity? SolveByRewritingTowardsInfinity(Entity expr, Variable x)
        {
            var toInfinity = Real.PositiveInfinity;
            var simplified = expr.Simplify();
            Entity? onTheSymbols = null;
            if (simplified is Providedf(var body, var condition))
            {
                onTheSymbols = OnTheSymbolsAlone(condition, x);
                // Not a form of the expression where the condition fails on the way out, as in
                // SimplifyAndComputeLimitToInfinityCore. https://github.com/asc-community/AngouriMath/issues/2859
                // Nor where a condition about a complex part is not settled. https://github.com/asc-community/AngouriMath/issues/2870
                if (HoldsOnTheWayToInfinity(condition, x) is var holds && (holds is false || holds is null && AsksForAComplexPart(condition, x)))
                    return null;
                simplified = body;
            }

            rewriteDepth++;
            try
            {
                // Simplification can hand back an expression of another kind altogether, and
                // which parts a limit is broken into is decided by that kind:
                // sqrt(x^2 + 1) / sqrt(x^2 + 3x) is broken up as a quotient, while what
                // simplifying gives is the single root sqrt((x^2 + 1) / (x^2 + 3x)), whose
                // argument can be read straight off.
                if (simplified.GetType() != expr.GetType()
                    && Settled(simplified.ComputeLimitDivideEtImpera(x, toInfinity, ApproachFrom.Left)) is { } byShape)
                    return byShape;

                if (ExtractRadicalGrowth(simplified, x) is { } extracted
                    && Settled(extracted.ComputeLimitDivideEtImpera(x, toInfinity, ApproachFrom.Left)) is { } byGrowth)
                    return byGrowth;

                if (FactorPowersByTheirOrder(simplified, x) is var (byOrder, coefficient)
                    && Settled(ComputeLimit(byOrder, x, toInfinity)) is { } byItsOrder)
                    return (coefficient * byItsOrder).InnerSimplified;

                // A factorial's logarithm has no reading anywhere else -- every route out of
                // ln(f) differentiates f, and a factorial's derivative wants the digamma
                // function. SolveAsIndeterminatePower reaches the ones sitting under a
                // vanishing exponent; this reaches the rest, which is why ln(x!)/x had no
                // answer while ((x!)/x^x)^(1/x) did.
                // https://github.com/asc-community/AngouriMath/issues/765
                if (StirlingRewritten(simplified, x, toInfinity) is { } byStirling
                    && Settled(ComputeLimit(byStirling, x, toInfinity)) is { } byFactorial)
                    return byFactorial;

                // And the factorials that are not under a logarithm at all, where what may be
                // dropped is a relative error rather than an additive one. Second, because the
                // logarithm above is the cheaper reading and the sounder one -- an additive
                // error that vanishes needs less of the expression to be true of it than a
                // relative one that tends to 1.
                if (!substitutingFactorial
                    && StirlingByItsOwnLogarithm(simplified, x, toInfinity) is { } logarithm)
                {
                    substitutingFactorial = true;
                    try
                    {
                        // e to an infinite limit of the logarithm is a direction only where the logarithm's
                        // imaginary part, the argument, settles, which it does where it is real: ln((x + i - 1)!) is
                        // +oo, and gamma(x + i) was +oo where its argument keeps turning as ln(x).
                        // https://github.com/asc-community/AngouriMath/issues/2708
                        if (Settled(ComputeLimit(logarithm, x, toInfinity)) is { } exponent
                            && (exponent.Evaled is not Complex { IsFinite: false }
                                || Entity.IsRealNear(logarithm, x, toInfinity, ApproachFrom.Left)))
                            return MathS.e.Pow(exponent).InnerSimplified;
                    }
                    finally { substitutingFactorial = false; }
                }

                return Settled(SolveAsDifferenceOfInfinities(simplified, x));
            }
            finally { rewriteDepth--; }

            // Rewriting brings domain conditions with it -- dividing by x^d is only the same
            // expression where x is not zero -- and a limit is taken of a continuous
            // expression regardless of the points where it is undefined, as the solvers
            // themselves do with the same shape. A condition on the symbols alone stays.
            Entity? Settled(Entity? limit)
            {
                var under = onTheSymbols;
                while (limit is Providedf(var inner, var its))
                {
                    if (OnTheSymbolsAlone(its, x) is { } ofTheLimit)
                        under = under is null ? ofTheLimit : under & ofTheLimit;
                    limit = inner;
                }
                return limit is null || limit.Evaled == MathS.NaN ? null : under is null ? limit : limit.Provided(under);
            }
        }

        /// <summary>
        /// The whole expression with every root of a polynomial rewritten so that its growth is
        /// a factor of its own -- <c>sqrt(x^2 + x)</c> becomes <c>x * sqrt(1 + 1/x)</c> -- or
        /// <see langword="null"/> if it has no such root. Every solver reads a polynomial or a
        /// substitution of +oo, and neither can say anything about a root of a sum, so
        /// <c>lim x -&gt; +oo sqrt(x^2 + x) / x</c> was left unevaluated while the rewritten
        /// <c>sqrt(1 + 1/x)</c> is settled by substitution alone.
        /// </summary>
        /// <remarks>
        /// <c>P = x^d * (P / x^d)</c>, and <c>(uv)^r = u^r v^r</c> needs <c>u</c> to be positive,
        /// which <c>x^d</c> is for every x past some point on the way to +oo. That is the only
        /// direction this is used in: a destination of -oo has already been turned into +oo by
        /// substituting -x for x before any of this runs.
        /// </remarks>
        private static Entity? ExtractRadicalGrowth(Entity expr, Variable x)
        {
            if (!expr.Nodes.Any(IsRootOfASum))
                return null;
            var extracted = expr.Replace(RewriteRoot);
            return extracted == expr ? null : extracted.Simplify();

            bool IsRootOfASum(Entity node)
                => node is Powf(Sumf or Minusf, Number.Rational and not Number.Integer);

            Entity RewriteRoot(Entity node)
            {
                if (!IsRootOfASum(node)
                    || node is not Powf(var @base, var power)
                    || !TreeAnalyzer.TryGetPolynomial(@base, x, out var monomials))
                    return node;
                var degree = monomials.Keys.Aggregate(EInteger.Zero, EInteger.Max);
                if (degree.CompareTo(EInteger.One) < 0)
                    return node;
                var growth = MathS.Pow(x, Number.Integer.Create(degree));
                return MathS.Pow(x, Number.Integer.Create(degree) * power) * MathS.Pow((@base / growth).Simplify(), power);
            }
        }

        /// <summary>
        /// The expression with every factor <c>g^a</c> of it -- a factor of the product or the quotient it is -- to a
        /// constant exponent that is not an integer, of a <c>g</c> tending to 0 or an infinity, replaced by
        /// <c>x^(k a)</c>, and the product of the limits <c>L^a</c> of what was taken out; or <see langword="null"/> if
        /// there is no such factor. <c>k</c> is the limit of <c>x g' / g</c>, the power of x that <c>g</c> behaves like,
        /// taken where it is rational, and <c>L</c> is the limit of <c>g / x^k</c>, taken where it is a positive number.
        /// <c>sin(x)^pi ln(x)</c> at 0 from the right is <c>sin(1/x)^pi ln(1/x)</c> here, and nothing read a power of
        /// <c>sin(1/x)</c> alongside a logarithm, while it is <c>(x sin(1/x))^pi</c>, which tends to 1, times
        /// <c>x^(-pi) ln(1/x)</c>, which tends to 0.
        /// </summary>
        /// <remarks>
        /// A factor tending to a positive number can be taken out of a limit, and <c>(uv)^a = u^a v^a</c> needs <c>u</c>
        /// positive, which <c>x^k</c> is on the way to +oo, the only direction this is used in. Only a factor: inside a
        /// sum, <c>sin(x)^pi - x^pi</c>, the part taken out is the whole of the answer.
        /// </remarks>
        private static (Entity Rewritten, Entity Coefficient)? FactorPowersByTheirOrder(Entity expr, Variable x)
        {
            Entity coefficient = Integer.One;
            var rewritten = Factor(expr, inDivisor: false);
            return rewritten == expr ? null : (rewritten, coefficient);

            Entity Factor(Entity node, bool inDivisor)
            {
                switch (node)
                {
                    case Mulf(var left, var right):
                        return Factor(left, inDivisor) * Factor(right, inDivisor);
                    case Divf(var dividend, var divisor):
                        return Factor(dividend, inDivisor) / Factor(divisor, !inDivisor);
                    case Powf(var @base, var exponent) when @base.ContainsNode(x) && @base != x
                        && !exponent.ContainsNode(x) && exponent.Evaled is Real { IsFinite: true } and not Integer:
                        var baseLimit = ComputeLimit(@base, x, Real.PositiveInfinity);
                        // Only a base tending to 0 or to +oo: a real power of a negative base is
                        // complex, and the limits below are too dear to ask for one.
                        if (InfiniteSign(baseLimit) != 1 && (baseLimit is null || EvalAssumingContinuous(baseLimit) is not Complex { IsZero: true }))
                            return node;
                        if (ComputeLimit(x * @base.Differentiate(x) / @base, x, Real.PositiveInfinity) is not { } orderLimit
                            || EvalAssumingContinuous(orderLimit) is not Rational order || order == 0)
                            return node;
                        if (ComputeLimit(@base / MathS.Pow(x, order), x, Real.PositiveInfinity) is not { } limit
                            || EvalAssumingContinuous(limit) is not Real { IsFinite: true, IsNegative: false } positive || positive == 0)
                            return node;
                        coefficient = inDivisor ? coefficient / MathS.Pow(limit, exponent) : coefficient * MathS.Pow(limit, exponent);
                        return MathS.Pow(x, order * exponent);
                    default:
                        return node;
                }
            }
        }

        /// <summary>
        /// How many times a single limit may be broken down as a difference of two divergent
        /// parts. The conjugate below turns one difference into another, and every part of it
        /// is a limit in its own right, so without a bound the work would multiply.
        /// </summary>
        private const int MaxDifferenceDepth = 2;

        [ThreadStatic] private static int differenceDepth;

        /// <summary>
        /// Which infinity an already computed limit is, or 0 if it is finite or not a number.
        /// </summary>
        private static int InfiniteSign(Entity? limit)
            => limit?.Evaled is Real { IsFinite: false, IsNaN: false } real ? (real.IsNegative ? -1 : 1) : 0;

        /// <summary>
        /// oo - oo, which says nothing on its own: whichever of the two grows faster decides
        /// the answer, and if neither does the difference can still be finite. Two of the
        /// standard readings are covered -- one part outgrowing the other, and the conjugate
        /// for a difference containing a root.
        /// </summary>
        private static Entity? SolveAsDifferenceOfInfinities(Entity expr, Variable x)
        {
            // A constant factor or divisor is taken out, and the difference read inside it: simplifying
            // log(2, sin(1/x)) - log(2, 1/x) puts it over ln(2) as one quotient. A real, nonzero constant
            // times an infinity, or a finite limit, is the limit times it.
            var (scaled, scale) = expr switch
            {
                Mulf(var factor, var rest) when IsNonzeroRealConstant(factor) => (rest, factor),
                Mulf(var rest, var factor) when IsNonzeroRealConstant(factor) => (rest, factor),
                Divf(var rest, var divisor) when IsNonzeroRealConstant(divisor) => (rest, 1 / divisor),
                _ => ((Entity?)null, (Entity?)null)
            };
            if (scaled is { } && scale is { })
                return SolveAsDifferenceOfInfinities(scaled, x) is { } inside ? (scale * inside).InnerSimplified : null;
            if (differenceDepth >= MaxDifferenceDepth || expr is not (Sumf or Minusf))
                return null;
            var terms = Sumf.LinearChildren(expr).ToArray();
            if (terms.Length != 2)
                return null;
            var dest = Real.PositiveInfinity;
            differenceDepth++;
            try
            {
                var (firstSign, secondSign) =
                    (InfiniteSign(ComputeLimit(terms[0], x, dest)), InfiniteSign(ComputeLimit(terms[1], x, dest)));
                if (firstSign == 0 || secondSign != -firstSign)
                    return null;
                // Written as minuend - subtrahend with both parts tending to +oo, so that the
                // reading below does not have to carry the signs around with it.
                var (minuend, subtrahend) = firstSign > 0
                    ? (terms[0], -terms[1])
                    : (terms[1], -terms[0]);

                // Two logarithms to one base are one logarithm: c log(a) + d log(b) = log(a^c b^d),
                // exactly, for a and b positive on the way and c and d real. The difference is then a
                // limit of one function, which ln(sin(1/x)) - ln(1/x), ln(sin(x)) - ln(x) at 0 from the
                // right, has: it is ln(x sin(1/x)), and tends to 0. The ratio of the two tends to 1 and
                // the conjugate needs a root, so nothing below had a reading of it.
                // Each antilogarithm's sign is asked, not inferred from its logarithm tending to a real
                // infinity: ln(-x) at 0 from the right is read as -oo, and ln(x) - ln(-x), which is
                // -pi i there, gathered into ln(-1), which is pi i.
                if (AsMultipleOfALogarithm(terms[0], x) is var (firstBase, firstArgument, firstMultiple)
                    && AsMultipleOfALogarithm(terms[1], x) is var (secondBase, secondArgument, secondMultiple)
                    && firstBase == secondBase
                    && IsPositiveOnTheWay(firstArgument) && IsPositiveOnTheWay(secondArgument))
                    // Where the multiples are rational multiples of each other, the common one is taken out and the
                    // powers inside are rational: c ln(a) - c ln(b) is c ln(a / b). Raised to c = sqrt(3)/12 and to
                    // -c, the arguments of the antiderivative of 1/(x^6 + 1) made a limit that took four and a half
                    // seconds; a / b is a quotient of two quadratics, and its limit takes half of one. https://github.com/asc-community/AngouriMath/issues/2619
                    return (secondMultiple / firstMultiple).Evaled is Number.Rational multiplesRatio
                        ? (ComputeLimit(
                            MathS.Log(firstBase, (firstArgument * MathS.Pow(secondArgument, multiplesRatio)).InnerSimplified), x, dest) is { } inside
                            ? (firstMultiple * inside).InnerSimplified : null)
                        : ComputeLimit(
                            MathS.Log(firstBase,
                                (MathS.Pow(firstArgument, firstMultiple) * MathS.Pow(secondArgument, secondMultiple)).InnerSimplified),
                            x, dest);

                // The faster growing part decides the answer whenever there is one, which is
                // what the ratio of the two says: lim x -> +oo e^x - x is +oo because x / e^x
                // tends to 0, and -oo the other way round. This settles nothing when the two
                // grow alike, and the ratio then tends to 1 rather than to 0 or to infinity.
                if (ComputeLimit((subtrahend / minuend).Simplify(), x, dest) is { } ratio)
                {
                    if (ratio.Evaled == Number.Integer.Zero)
                        return Real.PositiveInfinity;
                    if (InfiniteSign(ratio) > 0)
                        return Real.NegativeInfinity;
                }

                // a - b = (a^2 - b^2) / (a + b), an identity wherever a + b is not zero, which
                // it is not on the way to +oo. It is only an improvement when squaring removes
                // a root, and then the leading terms cancel in the numerator and what is left
                // is an ordinary quotient: sqrt(x^2 + x) - x becomes x / (sqrt(x^2 + x) + x).
                if (!ContainsRadical(minuend, x) && !ContainsRadical(subtrahend, x))
                    return null;
                MultithreadingFunctional.ExitIfCancelled();
                var conjugate = ((minuend * minuend - subtrahend * subtrahend) / (minuend + subtrahend)).Simplify();
                if (conjugate == expr)
                    return null;
                // Without the roots the numerator is an ordinary polynomial and the denominator
                // is what it was, so the quotient either falls to the solvers directly or it is
                // no better than what it replaced. Differentiating it repeatedly is a long way
                // round to the same nothing, and it is most of the cost here.
                suppresslHopital = true;
                try { return ComputeLimit(conjugate, x, dest); }
                finally { suppresslHopital = false; }
            }
            finally { differenceDepth--; }

            bool IsPositiveOnTheWay(Entity argument)
                => ComputeLimit(MathS.Signum(argument), x, Real.PositiveInfinity)?.Evaled is Integer one && one == 1;
        }

        /// <summary>
        /// <paramref name="term"/> as <c>c log(a)</c>, a logarithm to a base free of <paramref name="x"/> times a
        /// nonzero real constant or over one, or <see langword="null"/> if it is not one. Over one is how a logarithm to
        /// a base other than e comes out of simplifying: log(2, x) is ln(x) / ln(2).
        /// </summary>
        private static (Entity Base, Entity Argument, Entity Multiple)? AsMultipleOfALogarithm(Entity term, Variable x)
        {
            var read = Read(term);
            return read is var (_, _, multiple) && IsNonzeroRealConstant(multiple) ? read : null;

            (Entity Base, Entity Argument, Entity Multiple)? Read(Entity node) => node switch
            {
                Logf(var @base, var argument) when !@base.ContainsNode(x) => (@base, argument, Integer.One),
                Mulf(var constant, var rest) when !constant.ContainsNode(x) && Read(rest) is var (b, a, m) => (b, a, constant * m),
                Mulf(var rest, var constant) when !constant.ContainsNode(x) && Read(rest) is var (b, a, m) => (b, a, m * constant),
                Divf(var rest, var constant) when !constant.ContainsNode(x) && Read(rest) is var (b, a, m) => (b, a, m / constant),
                _ => null
            };
        }

        /// <summary>Whether <paramref name="entity"/> is a finite real number other than 0, which a limit may be scaled by.</summary>
        private static bool IsNonzeroRealConstant(Entity entity)
            => entity.Evaled is Real { IsFinite: true } real && !real.IsZero;

        private static bool ContainsRadical(Entity expr, Variable x)
            => expr.Nodes.Any(node =>
                node is Powf(var @base, Number.Rational and not Number.Integer) && @base.ContainsNode(x));

        /// <remarks>
        /// Each part is asked from the side the limit is, not from both: finite one-sided limits of the parts are the
        /// one-sided limit of their sum, difference or product. Asked from both sides, x^pi / log(x, 2) - 2 at 0 from
        /// the right had its quotient taken through l'Hopital's rule from the left as well, where x^pi is not real,
        /// and at +oo after the substitution that side asks for, and took 10 seconds where the quotient alone takes a
        /// fifth of one.
        /// </remarks>
        private static Entity ApplyTrivialTransformations(Entity expr, Variable x, Entity dest, ApproachFrom side, Func<Entity, Entity, Entity> transformation)
            => expr switch
            {
                Sumf(var a, var b)
                    when ComputeLimit(a, x, dest, side) is { } aLim && ComputeLimit(b, x, dest, side) is { } bLim &&
                        IsFiniteNode(aLim.Evaled) && IsFiniteNode(bLim.Evaled)
                        => transformation(a, aLim) + transformation(b, bLim),
                Minusf(var a, var b)
                    when ComputeLimit(a, x, dest, side) is { } aLim && ComputeLimit(b, x, dest, side) is { } bLim &&
                        IsFiniteNode(aLim.Evaled) && IsFiniteNode(bLim.Evaled)
                        => transformation(a, aLim) - transformation(b, bLim),
                Mulf(var a, var b)
                    when ComputeLimit(a, x, dest, side) is { } aLim && ComputeLimit(b, x, dest, side) is { } bLim &&
                        IsFiniteNode(aLim.Evaled) && IsFiniteNode(bLim.Evaled)
                        => transformation(a, aLim) * transformation(b, bLim),
                _ => expr
            };

        /// <summary>
        /// A tangent or a cotangent written as the quotient it is. Kept apart from
        /// <see cref="TrivialTrigonometricReplacement"/>, which runs in front of the first
        /// remarkable limit, because that limit matches a quotient and this rewrite would turn
        /// the quotient a tangent sits under into a product.
        /// </summary>
        private static Entity AsSineOverCosine(Entity expr, Variable x)
            => expr switch
            {
                Tanf(var arg) when arg.ContainsNode(x) => MathS.Sin(arg) / MathS.Cos(arg),
                Cotanf(var arg) when arg.ContainsNode(x) => MathS.Cos(arg) / MathS.Sin(arg),
                _ => expr
            };

        private static Entity TrivialTrigonometricReplacement(Entity expr, Variable x)
            => expr switch
            {
                Secantf(var arg) when arg.ContainsNode(x) => 1 / MathS.Cos(arg),
                Cosecantf(var arg) when arg.ContainsNode(x) => 1 / MathS.Sin(arg),
                _ => expr
            };

    }
}
