//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using PeterO.Numbers;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Core.Sets
{
    internal static partial class SetOperators
    {
        /// <summary>
        /// The two set builders written with one bound name: that of the first, or a fresh one where the name of
        /// the first is a name of the second's predicate, which would be captured. The union of <c>{ x : x > y }</c>
        /// and <c>{ y : y &lt; x }</c> was read with <c>x &lt; x</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3175
        /// </summary>
        internal static (ConditionalSet one, ConditionalSet another) MergeToOneVariable
            (ConditionalSet one, ConditionalSet another)
        {
            if (one.Var != another.Var && another.Predicate.ContainsNode(one.Var))
                one = one.WithFreshName(another.Predicate + another.Var);
            var stat1 = another.Predicate.Substitute(another.Var, one.Var);
            return (one, (ConditionalSet)another.New(one.Var, stat1));
        }

        /// <summary>
        /// Negative, zero or positive as the real constant <paramref name="a"/> is below, at or above
        /// <paramref name="b"/>, each given with its value; <see langword="null"/> where that is not decided.
        /// </summary>
        /// <remarks>
        /// Two spellings of one number evaluate to decimals that can differ in the last digit:
        /// <c>(1 + sqrt(5)) / 2</c> and <c>1/2 + sqrt(5) / 2</c> do, so comparing the decimals put
        /// the first strictly inside <c>(0; 1/2 + sqrt(5) / 2)</c>, and <c>x^2 + x &lt;= 1</c> lost its
        /// root. Decimals far enough apart that rounding cannot have put them there are compared as
        /// they are; nearer ones by an interval enclosing the difference, and as equal only where
        /// the difference simplifies to zero. Two decimals that agree are not taken for one number.
        /// https://github.com/asc-community/AngouriMath/issues/2732 Reading the decimals at all goes with
        /// downcasting in v3: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </remarks>
        internal static int? Order(Entity a, Entity.Number.Real aValue, Entity b, Entity.Number.Real bValue)
        {
            if (a == b)
                return 0;
            if (aValue.IsNaN || bValue.IsNaN)
                return null;
            // Two rationals are compared exactly: their decimals are alike to the working digits for 2 and
            // 2 + 10^(-120), and (2; 2 + 2 10^(-120)) /\ (2 + 10^(-120); 2 + 3 10^(-120)) was { }. Rationals
            // as written, not as evaluated: 2 + sqrt(2) 10^(-60) evaluates to a rational near it.
            // https://github.com/asc-community/AngouriMath/issues/2885
            if (a is Entity.Number.Rational aRational && b is Entity.Number.Rational bRational)
                return aRational.ERational.CompareTo(bRational.ERational);
            var (x, y) = (aValue.EDecimal, bValue.EDecimal);
            if (a is Entity.Number.Real && b is Entity.Number.Real || !x.IsFinite || !y.IsFinite)
                return x.CompareTo(y);
            var difference = x.Subtract(y);
            var scale = EDecimal.Max(EDecimal.One, EDecimal.Max(x.Abs(), y.Abs()));
            if (difference.Abs().CompareTo(scale.Multiply(ApartShare)) > 0)
                return difference.Sign;
            var gap = a - b;
            foreach (var digits in OrderDigits)
                if (Numerics.PreciseEvaluation.Of(gap, digits) is { Re: var re } && (re.Low.Sign > 0 || re.High.Sign < 0))
                    return re.Low.Sign > 0 ? 1 : -1;
            // Ends written with a part smaller than those digits, as pi and pi + pi 10^(-150) are, come apart
            // in as many more digits as they are written with. https://github.com/asc-community/AngouriMath/issues/2885
            var written = Functions.Algebra.AnalyticalSolving.StatementSolver.MostDigitsWritten(gap);
            if (written > FewOrderDigits
                && Numerics.PreciseEvaluation.Of(gap, System.Math.Min(MostOrderDigits, OrderDigits[^1] + written)) is { Re: var further } && (further.Low.Sign > 0 || further.High.Sign < 0))
                return further.Low.Sign > 0 ? 1 : -1;
            return gap.Simplify() is Entity.Number.Complex { IsZero: true } ? 0 : null;
        }

        /// <summary><see cref="Order(Entity, Entity.Number.Real, Entity, Entity.Number.Real)"/> of two constants that evaluate to real numbers.</summary>
        internal static int? Order(Entity a, Entity b)
            => a == b ? 0
                : a.Evaled is Entity.Number.Real aValue && b.Evaled is Entity.Number.Real bValue ? Order(a, aValue, b, bValue) : null;

        /// <summary>
        /// How far apart, relative to their size, two decimals are told apart as they are: ten digits
        /// short of <see cref="MathS.Settings.DowncastingTolerance"/>, half the working digits.
        /// </summary>
        /// <remarks>
        /// An evaluation rounds each part within that tolerance onto a rational, and can be off by
        /// about as much, so a share of the tolerance itself is not past the rounding.
        /// <c>(4 + pi / 10^50 + sqrt(pi^2 / 10^100)) / 2</c>, the root <c>2 + pi 10^(-50)</c> of
        /// <c>x^2 - (4 + pi 10^(-50)) x + 2 (2 + pi 10^(-50)) = 0</c>, evaluates to 2, as its radicand is
        /// rounded onto 0. Its decimals were then <c>3 10^(-50)</c> from those of <c>2 + pi 10^(-50)</c>
        /// and were read as apart, so the root was a member of the open interval it ends.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// </remarks>
        private static EDecimal ApartShare => MathS.Settings.DowncastingTolerance.ScaleByPowerOfTen(10);

        /// <summary>The digits a difference nearer than <see cref="ApartShare"/> is enclosed in, in turn.</summary>
        [ConstantField] private static readonly int[] OrderDigits = { 60, 150 };

        /// <summary>The most digits a difference is enclosed in for the digits its ends are written with.</summary>
        private const int MostOrderDigits = 2000;

        /// <summary>The digits of the longest number in ends past which they are enclosed for them.</summary>
        private const int FewOrderDigits = 20;
    }
}
