//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Functions.Algebra.AnalyticalSolving;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions
{
    /// <summary>
    /// Whether an expression in the caller's names is shown to be 0 at single values of them at most, as <c>-4 a</c> and
    /// <c>-4 (4 - a)</c> are, and <c>sqrt(a^2) - a</c>, 0 for every positive <c>a</c>, is not.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An expression made of the names by arithmetic, exponentials, sines and the like is analytic in them, so where it is
    /// not 0 at one value of them it is 0 on no interval of them. A root <c>b^(p/q)</c> is analytic in pieces, and the piece
    /// at any value of the names, continued to another, is one of the <c>q</c> roots there, whichever way round the zeros of
    /// <c>b</c> it is continued. So where the expression is not 0 at one value of the names with any of the roots written for
    /// each such power, it is 0 on no piece. <c>sqrt(a^2) - a</c> at 2 is 0 with the root 2 and -4 with -2, and nothing is shown.
    /// A modulus and a sign are analytic in the real and the imaginary part of a name but for their own sign, and are read so,
    /// with both signs, at a real value and at one off the real line.
    /// </para>
    /// <para>
    /// A part whose value is one number for every value of the names, as <c>a (-3/a) + 7</c> is 4, is that number, and its
    /// square root is 2 and not -2. That is decided by <see cref="IdenticalZero"/>. A function with infinitely many
    /// branches, a logarithm or an arcsine, of what does change with the names is not read, and shows nothing.
    /// </para>
    /// https://github.com/asc-community/AngouriMath/issues/3106
    /// </remarks>
    internal sealed class NonzeroInGeneral
    {
        /// <summary>Whether <paramref name="value"/> is shown to be 0 at single values of its names at most.</summary>
        internal static bool IsShown(Entity value)
        {
            // Nearly every root put back is one, and leaves 0 in double at the first value of the names.
            if (SampleInDouble.IsWithinRoundingOfZero(value))
                return false;
            switch (value)
            {
                case Providedf(var inner, _):
                    return IsShown(inner);
                case Mulf(var left, var right):
                    return IsShown(left) && IsShown(right);
                case Divf(var dividend, _):
                    return IsShown(dividend);
                case Minusf(var left, Integer { IsZero: true }):
                    return IsShown(left);
                // A power is 0 only where its base is, whatever the exponent.
                case Powf(var @base, _):
                    return IsShown(@base);
                // Each of these is 0 only where its argument is.
                case Absf or Signumf or Arctanf or Arcsinf:
                    return IsShown(value.DirectChildren[0]);
                case Logf(_, var antilogarithm) when antilogarithm.Vars.Any():
                    return IsShown(antilogarithm - 1);
            }
            if (IsConstant(value))
                return IsNotZero(AtAPoint(value, offTheRealLine: false));
            var onTheRealLine = new NonzeroInGeneral(offTheRealLine: false);
            return onTheRealLine.IsNotZeroOnAnyBranch(value)
                   && (!onTheRealLine.hasAModulus || MathS.Settings.Codomain.Value == Core.Domain.Real
                       || new NonzeroInGeneral(offTheRealLine: true).IsNotZeroOnAnyBranch(value));
        }

        /// <summary>
        /// Whether <paramref name="root"/> has a function with infinitely many branches in it, of what is not seen to be one
        /// number for every value of the names, so that nothing is shown of an equation it is put into: <c>arcsin(a) + 2 pi n</c>,
        /// and most roots with a name that come of a function in the equation. Asked first, since it takes no putting in. A
        /// function of more than <see cref="MostNodesOfAConstant"/> nodes is not looked at.
        /// </summary>
        internal static bool CannotReadWith(Entity root)
            => root is not (Variable or Number)
               && (root is Logf or Arcsinf or Arccosf or Arctanf or Arccotanf or Arcsecantf or Arccosecantf
                   && (root.Complexity > MostNodesOfAConstant || SampleInDouble.ChangesWithTheNames(root) is not false)
                   || root.DirectChildren.Any(CannotReadWith));

        /// <summary>The size of a function of the names past which <see cref="CannotReadWith"/> does not evaluate it to see whether they cancel.</summary>
        private const int MostNodesOfAConstant = 60;

        private readonly bool offTheRealLine;

        /// <summary>The nodes met with a root or a sign to choose, in the order they were, each with the one chosen and of how many.</summary>
        private readonly List<(Entity Node, int Chosen, int Count)> branches = new();

        /// <summary>Whether a node that is not analytic in the names was met.</summary>
        private bool hasAModulus;

        private NonzeroInGeneral(bool offTheRealLine) => this.offTheRealLine = offTheRealLine;

        /// <summary>The choices of branches that are tried, at most: a root for each of five square roots.</summary>
        private const int MostCombinations = 32;

        private bool IsNotZeroOnAnyBranch(Entity value)
        {
            for (var tried = 0; tried < MostCombinations; tried++)
            {
                if (At(value) is not { } number || !IsNotZero(number))
                    return false;
                // The next choice: the last node on its next branch, and those after it met afresh.
                while (branches.Count > 0 && branches[branches.Count - 1] is var last && last.Chosen == last.Count - 1)
                    branches.RemoveAt(branches.Count - 1);
                if (branches.Count == 0)
                    return true;
                var (node, chosen, count) = branches[branches.Count - 1];
                branches[branches.Count - 1] = (node, chosen + 1, count);
            }
            return false;
        }

        /// <summary>
        /// <paramref name="expr"/> at the value of the names, with each root and each sign of what changes with them on the
        /// branch chosen for it; null where a node is not read.
        /// </summary>
        private Entity? At(Entity expr)
        {
            if (!expr.Vars.Any() || expr is Variable)
                return AtAPoint(expr, offTheRealLine);
            switch (expr)
            {
                case Sumf(var left, var right):
                    return At(left) is { } augend && At(right) is { } addend ? augend + addend : null;
                case Minusf(var left, var right):
                    return At(left) is { } minuend && At(right) is { } subtrahend ? minuend - subtrahend : null;
                case Mulf(var left, var right):
                    return At(left) is { } multiplier && At(right) is { } multiplicand ? multiplier * multiplicand : null;
                case Divf(var left, var right):
                    return At(left) is { } dividend && At(right) is { } divisor ? dividend / divisor : null;
                case Powf(var @base, Integer power):
                    return At(@base) is { } raised ? MathS.Pow(raised, power) : null;
            }
            // A function of what does not change with the names has one value, on its principal branch.
            if (IsConstant(expr))
                return AtAPoint(expr, offTheRealLine: false);
            switch (expr)
            {
                case Powf(var @base, var exponent) when !@base.Vars.Any():
                    return At(exponent) is { } power ? MathS.Pow(@base, power) : null;
                case Powf(var @base, Rational { ERational: { Denominator: var degree } } fraction) when degree.CompareTo(MostCombinations) <= 0:
                    return At(@base) is { } radicand && degree.ToInt32Checked() is var roots
                        ? OnABranch(expr, MathS.Pow(radicand, fraction), roots) : null;
                case Sinf(var argument):
                    return At(argument) is { } sine ? MathS.Sin(sine) : null;
                case Cosf(var argument):
                    return At(argument) is { } cosine ? MathS.Cos(cosine) : null;
                case Tanf(var argument):
                    return At(argument) is { } tangent ? MathS.Tan(tangent) : null;
                case Cotanf(var argument):
                    return At(argument) is { } cotangent ? MathS.Cotan(cotangent) : null;
                case Secantf(var argument):
                    return At(argument) is { } secant ? MathS.Sec(secant) : null;
                case Cosecantf(var argument):
                    return At(argument) is { } cosecant ? MathS.Cosec(cosecant) : null;
                case Absf(var argument):
                    return AtAnAnalytic(argument) is { } modulus ? OnABranch(expr, MathS.Abs(modulus), 2) : null;
                case Signumf(var argument):
                    return AtAnAnalytic(argument) is { } sign ? OnABranch(expr, MathS.Signum(sign), 2) : null;
                case Ref(var argument):
                    return AtAnAnalytic(argument) is { } real ? new Ref(real) : null;
                case Imf(var argument):
                    return AtAnAnalytic(argument) is { } imaginary ? new Imf(imaginary) : null;
                default:
                    return null;
            }
        }

        /// <summary>
        /// The argument of a modulus, a sign or a part at the value of the names, where no branch is chosen in it: a root there
        /// would be continued apart from its conjugate, and the modulus have more values than two.
        /// </summary>
        private Entity? AtAnAnalytic(Entity argument)
        {
            hasAModulus = true;
            return HasABranch(argument) ? null : At(argument);

            static bool HasABranch(Entity expr)
                => expr.Vars.Any() && (expr is Powf(var @base, not Integer) && @base.Vars.Any() || expr is Absf or Signumf
                                       || expr.DirectChildren.Any(HasABranch));
        }

        /// <summary><paramref name="principal"/>, the value of <paramref name="node"/>, times the root of 1 of degree <paramref name="count"/> chosen for it.</summary>
        private Entity OnABranch(Entity node, Entity principal, int count)
        {
            var chosen = 0;
            var at = branches.FindIndex(branch => branch.Node == node);
            if (at < 0)
                branches.Add((node, 0, count));
            else
                chosen = branches[at].Chosen;
            return chosen == 0 ? principal
                : 2 * chosen == count ? -principal
                : principal * MathS.Pow(MathS.e, 2 * MathS.pi * MathS.i * Rational.Create(chosen, count));
        }

        /// <summary>Whether <paramref name="expr"/> is shown to be one number for every value of its names, as <c>a (-3/a)</c> is.</summary>
        private static bool IsConstant(Entity expr)
            => !expr.Vars.Any()
               || expr is not Variable && SampleInDouble.ChangesWithTheNames(expr) is not true
                  && (expr.DirectChildren.All(IsConstant)
                      || !PartialFractions.Bare(expr.InnerSimplified).Vars.Any()
                      || IdenticalZero.Of(expr - AtAPoint(expr, offTheRealLine: false)) is IdenticalZero.Verdict.Yes);

        /// <summary>
        /// Whether a number is evidence that what it is the value of is not 0, as the residual of a root with no name in it is
        /// weighed. A root worked out in decimals can be right to a few digits only, so where there is a decimal the number is
        /// weighed beside the largest value of any part of the expression as well, or is not 0 whatever the digits past those
        /// of the decimals are.
        /// </summary>
        private static bool IsNotZero(Entity number)
            => StatementSolver.Weigh(number) is StatementSolver.ResidualWeight.Against
               && (StatementSolver.IsExact(number) || StatementSolver.IsLargeBesideEveryValueIn(number))
               || !StatementSolver.IsExact(number) && StatementSolver.IsNotZeroNearItsDecimals(number);

        /// <summary><paramref name="value"/> at one value of its names, each real or each off the real line.</summary>
        private static Entity AtAPoint(Entity value, bool offTheRealLine)
        {
            foreach (var name in value.Vars.ToList())
            {
                // By the name and not by its place, so that a part of an expression is at the same value as the whole.
                var pin = PinOf(name.Name);
                value = value.Substitute(name, offTheRealLine
                    ? Complex.Create(Rational.Create(pin, 1000), Rational.Create(-(pin % 1009 + 211), 1500)) : Rational.Create(pin, 1000));
            }
            return value;

            // Two names given one value make a difference of them 0, which shows nothing.
            static int PinOf(string name)
            {
                var hash = 17u;
                foreach (var letter in name)
                    hash = unchecked(hash * 16777619u ^ letter);
                return 1009 + (int)(hash % 4001);
            }
        }
    }
}
