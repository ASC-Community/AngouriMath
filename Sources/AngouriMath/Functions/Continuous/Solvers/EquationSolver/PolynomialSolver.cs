//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Exceptions;
using AngouriMath.Core.Multithreading;
using PeterO.Numbers;
using static AngouriMath.Entity;

namespace AngouriMath.Functions
{
    internal static partial class TreeAnalyzer
    {
        internal interface IPrimitive<T>
        {
            void Add(Real a);
            void AddMp(T a, Real b);
            void Clear();
            T Value { get; }
            bool AllowFloat { get; }
        }
        internal sealed class PrimitiveDecimal : IPrimitive<EDecimal>
        {
            public void Add(Real a) => Value += a.EDecimal;
            public void AddMp(EDecimal a, Real b) => Value += a * b.EDecimal;
            public void Clear() => Value = 0;
            public EDecimal Value { get; private set; } = 0;
            public bool AllowFloat => true;
        }
        internal sealed class PrimitiveInteger : IPrimitive<EInteger>
        {
            public void Add(Real a) => Value += a.EDecimal.ToEInteger();
            public void AddMp(EInteger a, Real b) => Value += (a * b.EDecimal).ToEInteger();
            public void Clear() => Value = 0;
            public EInteger Value { get; private set; } = 0;
            public bool AllowFloat => false;
        }
        /// <summary>
        /// If an evaluable expression is equal to zero, <see langword="true"/>, otherwise, <see langword="false"/>
        /// For example, 1 - 1 is zero, but 1 + a is not
        /// </summary>
        internal static bool IsZero(Entity e) => e.Evaled is Complex c && c == 0;
    }
}

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    /// <summary>Solves all forms of Polynomials that are trivially solved</summary>
    internal static class PolynomialSolver
    {
        /// <summary>Solves ax + b</summary>
        /// <param name="a">Coefficient of x</param>
        /// <param name="b">Free coefficient</param>
        /// <returns>Set of roots</returns>
        // ax + b = 0
        // ax = -b
        // x = -b / a
        internal static IEnumerable<Entity> SolveLinear(Entity a, Entity b) => new[] { MinusQuotient(b, a) };

        /// <summary>
        /// <c>-numerator / denominator</c>, with a minus sign written in front of the denominator taken off it and
        /// off the numerator: solving <c>p V = n R T</c> for <c>T</c> reads <c>a = -n R</c> and <c>b = p V</c>, and
        /// <c>-b / a</c> was <c>-p * V / (-n * R)</c>, where it is <c>p * V / (n * R)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2566
        /// </summary>
        internal static Entity MinusQuotient(Entity numerator, Entity denominator)
            => (WithoutALeadingMinus(denominator) is { } positive ? numerator / positive : -numerator / denominator).InnerSimplified;

        /// <summary>
        /// <c>numerator / denominator</c>, with a minus sign written in front of the denominator taken off both:
        /// inverting <c>-n R * T = -p V</c> for <c>T</c> divides the two, and gave <c>-p * V / (-n * R)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2566
        /// </summary>
        internal static Entity Quotient(Entity numerator, Entity denominator)
            => WithoutALeadingMinus(denominator) is { } positive
                ? (WithoutALeadingMinus(numerator) ?? -numerator) / positive
                : numerator / denominator;

        /// <summary>
        /// <paramref name="term"/> negated, where it is written with a minus in front: a negative number, a product
        /// whose numbers multiply to one, a quotient whose dividend is one, or a sum all of whose terms are.
        /// <see langword="null"/> for any other.
        /// </summary>
        private static Entity? WithoutALeadingMinus(Entity term)
        {
            switch (term)
            {
                case Real real:
                    return real.IsNegative ? (-real).InnerSimplified : null;
                case Divf(var dividend, var divisor):
                    return WithoutALeadingMinus(dividend) is { } positiveDividend ? positiveDividend / divisor : null;
                case Mulf mulf:
                    // The numbers among the factors, however the product nests them: a coefficient read off a
                    // polynomial arrives as 1 * (-1) * n * R.
                    var factors = Mulf.LinearChildren(mulf).ToList();
                    var numbers = factors.OfType<Real>().ToList();
                    if (numbers.Count == 0)
                        return null;
                    var coefficient = numbers.Aggregate((Real)Integer.One, (product, number) => product * number);
                    if (!coefficient.IsNegative)
                        return null;
                    var rest = factors.Where(factor => factor is not Real).ToList();
                    var positive = (-coefficient).InnerSimplified;
                    if (rest.Count == 0)
                        return positive;
                    var product = rest.Aggregate((left, right) => left * right);
                    return positive == Integer.One ? product : positive * product;
                case Sumf or Minusf:
                    // A sum each of whose terms is written with a minus: -1 / a + -1 / b.
                    var positives = new List<Entity>();
                    foreach (var summand in Sumf.LinearChildren(term))
                        if (WithoutALeadingMinus(summand) is { } positiveSummand)
                            positives.Add(positiveSummand);
                        else
                            return null;
                    return positives.Aggregate((left, right) => left + right);
                default:
                    return null;
            }
        }

        /// <summary>Solves ax^2 + bx + c</summary>
        /// <param name="a">Coefficient of x^2</param>
        /// <param name="b">Coefficient of x</param>
        /// <param name="c">Free coefficient</param>
        /// <param name="nearRootsExactly">
        /// Whether roots that evaluate alike, their discriminant flushed to 0, are written with the discriminant
        /// that evaluates to its value. An equation's are: a set keeps two members that evaluate alike apart, and
        /// <c>x^2 - 2 (1 + sqrt(3)) x + (1 + sqrt(3))^2 - 10^(-500) = 0</c> was answered with one root that is
        /// neither of its two, <c>1 + sqrt(3)</c>. An inequality's are not, since the interval between
        /// two such ends collapses (see <see cref="ApartWhenEvaluated"/>).
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </param>
        /// <returns>Set of roots</returns>
        internal static IEnumerable<Entity> SolveQuadratic(Entity a, Entity b, Entity c, bool nearRootsExactly = true)
        {
            if (TreeAnalyzer.IsZero(c)) return SolveLinear(a, b).Append(0);
            if (TreeAnalyzer.IsZero(a)) return SolveLinear(b, c);
            if (RootsOverASquareDiscriminant(a, b, c) is { } exact)
                return exact;
            var D = MathS.Sqr(b) - 4 * a * c;
            // Simplifying a sum whose terms cancel past the working digits can flush it to 0, which
            // is then no longer read: (2 + 2 sqrt(3))^2 - 4 (2 sqrt(3) + 4 - 10^(-500)) is 4 10^(-500).
            // https://github.com/asc-community/AngouriMath/issues/2913
            var simplifiedD = D.InnerSimplified;
            // Its terms can cancel to a small number of either sign as well as to 0: that of
            // x^2 - (4 + pi 10^(-50)) x + 2 (2 + pi 10^(-50)) is pi^2 10^(-100) and evaluated to -2.5 10^(-49), so
            // both roots were written with the square root of a negative number, and the real roots of its
            // <= 0 were none. https://github.com/asc-community/AngouriMath/issues/2885
            var readD = simplifiedD == Integer.Zero ? D : simplifiedD;
            if ((NonzeroWhereEvaluationSaysZero(readD)
                 ?? (readD.Evaled is not Complex { IsZero: true } && CancelsPastTheWorkingDigits(readD, MathS.Sqr(b), 4 * a * c)
                     ? NonzeroPastTheCancellation(readD) : null)) is { } exactly
                && (nearRootsExactly || ApartWhenEvaluated(((-b - MathS.Sqrt(exactly)) / (2 * a)).InnerSimplified, ((-b + MathS.Sqrt(exactly)) / (2 * a)).InnerSimplified)))
                D = exactly;
            return new[] { WithoutTheCancellation(((-b - MathS.Sqrt(D)) / (2 * a)).InnerSimplified, b, D, c, plus: true),
                           WithoutTheCancellation(((-b + MathS.Sqrt(D)) / (2 * a)).InnerSimplified, b, D, c, plus: false) };
        }

        /// <summary>
        /// <paramref name="value"/>, a number, expanded with each radical of a number and each constant in it read
        /// as a symbol, then simplified with them put back; null where nothing in it is either. Terms that cancel
        /// are then cancelled before anything is evaluated: <c>(2 - 4 sqrt(2))^2 - 4 (9 - 10^(-150) - 4 sqrt(2))</c>,
        /// a discriminant, was 0, because a sum whose parts evaluate alike is read as 0, and is <c>4 10^(-150)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </summary>
        internal static Entity? ExpandedOverItsAtoms(Entity value) => ExpandedOverItsAtoms(value, powersOfSums: false);

        /// <summary>The terms <see cref="ExpandedOverItsAtoms(Entity, bool)"/> lets an expansion reach: the library's default cap.</summary>
        private const long NumberExpansionTermCount = 2_000;

        /// <summary>
        /// Whether <paramref name="node"/> is a power of a sum of numbers to a whole exponent past
        /// <see cref="FewestPowersOfASum"/>.
        /// </summary>
        private static bool IsAHighPowerOfASum(Entity node)
            => node is Powf(Sumf or Minusf, Integer exponent) && exponent.EInteger.Abs().CompareTo(FewestPowersOfASum) > 0 && !node.Vars.Any();

        /// <summary>
        /// <paramref name="exponent"/> as the fraction it is, not a whole number, however it is written: the quadratic's
        /// root is written with <c>2 ^ (1/2)</c>, the <c>1/2</c> a quotient and not a number, where the equation is solved
        /// without simplifying it. Null for anything else.
        /// </summary>
        private static Rational? FractionIn(Entity exponent)
            => exponent switch
            {
                Integer => null,
                Rational fraction => fraction,
                Divf(Integer, Integer) => exponent.InnerSimplified is Rational fraction and not Integer ? fraction : null,
                _ => null,
            };

        /// <summary>The exponents up to which <see cref="ExpandedOverItsAtoms(Entity, bool)"/> multiplies a power of a sum out.</summary>
        private const int FewestPowersOfASum = 4;

        /// <summary>
        /// <see cref="ExpandedOverItsAtoms(Entity)"/>, with each power of a sum of numbers to a whole exponent past
        /// <see cref="FewestPowersOfASum"/> read as a symbol too where <paramref name="powersOfSums"/> is set: so the sums
        /// it is a term of are multiplied out, and it is not. A square or a cube is multiplied out still, as the
        /// discriminants of the formulas are written with them, and their terms cancel only so.
        /// </summary>
        /// <remarks>
        /// <c>8 - 4 (2 - (pi - 3)^200)</c> is <c>4 (pi - 3)^200</c>, near <c>10^(-170)</c>, and evaluates to its value
        /// written that way. Expanded with the power multiplied out, it is a polynomial in <c>pi</c> with coefficients
        /// near <c>10^100</c>, which evaluates to rounding.
        /// https://github.com/asc-community/AngouriMath/issues/2979
        /// </remarks>
        private static Entity? ExpandedOverItsAtoms(Entity value, bool powersOfSums)
        {
            var atoms = new Dictionary<Entity, Variable>();
            var symbolic = value;
            if (powersOfSums)
            {
                // The outermost first, so a power inside one stays inside its symbol.
                foreach (var power in value.Nodes.Where(IsAHighPowerOfASum).ToList())
                    if (symbolic.ContainsNode(power))
                        symbolic = symbolic.Substitute(power, atoms[power] = Variable.CreateVariableUnchecked("%atom" + atoms.Count));
                if (atoms.Count == 0)
                    return null;
            }
            symbolic = symbolic.Replace(node =>
                node is Variable.Constant || node is Powf(Number, var exponent) && FractionIn(exponent) is not null
                    ? atoms.TryGetValue(node, out var symbol) ? symbol : atoms[node] = Variable.CreateVariableUnchecked("%atom" + atoms.Count)
                    : node);
            if (atoms.Count == 0)
                return null;
            // The solver caps expansion at a few dozen terms for the equation it reads; this is a number, the atoms
            // the only symbols in it, and the formulas' discriminants pass the cap before their terms cancel.
            using var _ = MathS.Settings.MaxExpansionTermCount.Value < NumberExpansionTermCount
                ? (System.IDisposable?)MathS.Settings.MaxExpansionTermCount.Set(NumberExpansionTermCount) : null;
            var expanded = symbolic.Expand();
            foreach (var pair in atoms)
                expanded = expanded.Substitute(pair.Value, pair.Key);
            return expanded.InnerSimplified;
        }

        /// <summary>
        /// A constant discriminant that evaluates to 0 without being 0, written so that it
        /// evaluates to its value; <see langword="null"/> where it evaluates to anything else,
        /// or is 0, or neither could be shown.
        /// </summary>
        /// <remarks>
        /// <c>(x - pi)(x - pi - 10^(-30))</c> has discriminant
        /// <c>(2 pi + 10^(-30))^2 - 4 pi (pi + 10^(-30))</c>, exactly <c>10^(-60)</c>, and its
        /// two terms cancel past what evaluation keeps, so it evaluated to 0. Read as a double
        /// root, <c>&gt; 0</c> came back as every real number and <c>&lt; 0</c> as none; and
        /// <c>(x - pi)^2 + 10^(-60)</c>, whose discriminant is negative, was answered as though
        /// it touched zero at <c>pi</c>. Expanded, the terms that cancel are gone and what is
        /// left evaluates to its sign. Where neither form shows a value, the discriminant may
        /// well be 0, and the answer is left as it was.
        /// The 0 is downcasting's, which v3 removes, and the check with it.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </remarks>
        internal static Entity? NonzeroWhereEvaluationSaysZero(Entity discriminant)
        {
            if (discriminant == Integer.Zero || discriminant.Evaled is not Complex { IsZero: true })
                return null;
            return NonzeroPastTheCancellation(discriminant);
        }

        /// <summary>
        /// Whether a discriminant <c>b^2 - 4ac</c> that is not a number as written evaluates to 0, or to under
        /// <c>10^(-45)</c> of its terms, where what is left of them is the rounding's and its sign is not read:
        /// that of <c>(x - sqrt(2))(x - sqrt(2) - sqrt(2) 10^(-60))</c> evaluated below 0.
        /// The digits are downcasting's, which v3 removes, and the check with it.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        internal static bool CancelsPastTheWorkingDigits(Entity discriminant, Entity squared, Entity product)
        {
            if (discriminant is Number || discriminant.Evaled is not Real { EDecimal: var value })
                return false;
            if (value.IsZero)
                return true;
            if (squared.Evaled is not Complex { IsFinite: true } first || product.Evaled is not Complex { IsFinite: true } second)
                return false;
            var size = first.RealPart.EDecimal.Abs().Add(first.ImaginaryPart.EDecimal.Abs())
                .Add(second.RealPart.EDecimal.Abs()).Add(second.ImaginaryPart.EDecimal.Abs());
            return value.Abs().CompareTo(size.Multiply(CancellationShare)) < 0;
        }

        [AngouriMath.Core.ConstantField] private static readonly EDecimal CancellationShare = EDecimal.FromString("1E-45");

        /// <summary>
        /// <see cref="NonzeroWhereEvaluationSaysZero"/> for a discriminant whatever it evaluates to: one whose
        /// terms cancel past the working digits can evaluate to a small number of either sign as well as to 0.
        /// That of <c>(x - sqrt(2))(x - sqrt(2) - sqrt(2) 10^(-60))</c> is <c>2 10^(-120)</c> and evaluated
        /// below 0, so its <c>&lt; 0</c> was <c>{ }</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// </summary>
        internal static Entity? NonzeroPastTheCancellation(Entity discriminant)
        {
            if (discriminant == Integer.Zero)
                return null;
            bool Evaluable(Entity candidate)
                => candidate.Evaled is Real { IsZero: false } && EvaluatesToItsValue(candidate) && !IsShownToBeAnotherNumber(candidate, discriminant);
            var expanded = discriminant.Expand().InnerSimplified;
            if (Evaluable(expanded))
                return expanded;
            if (ExpandedOverItsAtoms(discriminant) is { } overAtoms && Evaluable(overAtoms))
                return overAtoms;
            if (ExpandedOverItsAtoms(discriminant, powersOfSums: true) is { } overPowers && Evaluable(overPowers))
                return overPowers;
            if (WithErrorFunctionsAsTails(discriminant) is { } tails && Evaluable(tails))
                return tails;
            if (expanded == Integer.Zero)
                return null;
            var simplified = Functions.PartialFractions.Bare(discriminant.Simplify());
            return Evaluable(simplified) ? simplified : null;
        }

        /// <summary>
        /// <paramref name="value"/>, a number, with each error function of a real constant written as the limit it tends to
        /// and the complementary function of the distance from it, <c>erf(a) = 1 - erfc(a)</c>, <c>erf(-a) = -1 + erfc(a)</c>
        /// and <c>erfc(-a) = 2 - erfc(a)</c> for <c>a &gt;= 2</c>, then expanded with each <c>erfc(a)</c> a symbol, and over
        /// its other atoms too where that does not evaluate to its value; null where it has none. The limits then cancel with the other terms before anything is evaluated: the
        /// discriminant of <c>x^2 - 2 sqrt(2) x + 3 - erf(28)</c>, <c>8 - 4 (3 - erf(28))</c>, expanded is
        /// <c>-4 + 4 erf(28)</c>, which evaluates to 0, and is <c>-4 erfc(28)</c>, near <c>-2.6 10^(-342)</c>, which evaluates
        /// to its value. Read as 0, the equation, which has no real root, was answered <c>{ sqrt(2) }</c>. The argument of
        /// Ferrari's square root for <c>4 x^4 - 4 sqrt(2) x + 4 - erf(25)</c> is a cubic in <c>erf(25)</c>, and is a cubic in
        /// <c>erfc(25)</c> with no constant term.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        internal static Entity? WithErrorFunctionsAsTails(Entity value)
        {
            if (!value.Nodes.Any(static node => node is Erff or Erfcf) || value.Vars.Any())
                return null;
            // As a polynomial in its radicals, constants and tails, the terms that cancel are cancelled in rationals,
            // whatever the expansion below is capped at: the discriminant of (x - r)^2 (x^2 + x + 1) + 1 - erf(15),
            // expanded, r = sqrt(2)/2, passed the cap, and its pair, which is not real, was answered as r.
            // https://github.com/asc-community/AngouriMath/issues/2891
            // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
            if (InItsAtoms(value, ERational.One) is { } inAtoms && inAtoms.Evaled is Complex { IsFinite: true, IsZero: false }
                && IsEnclosedNearItsValue(inAtoms) is true)
                return inAtoms;
            var tails = new Dictionary<Entity, Variable>();
            Variable TailOf(Entity argument)
            {
                argument = argument.InnerSimplified;
                return tails.TryGetValue(argument, out var symbol) ? symbol : tails[argument] = Variable.CreateVariableUnchecked("%tail" + tails.Count);
            }
            var rewritten = value.Replace(node => node switch
            {
                Erff(var argument) when SignOf(argument) is { } sign
                    => sign > 0 ? 1 - TailOf(argument) : -1 + TailOf(-argument),
                Erfcf(var argument) when SignOf(argument) is { } sign
                    => sign > 0 ? TailOf(argument) : 2 - TailOf(-argument),
                _ => node
            });
            if (tails.Count == 0)
                return null;
            // Expanded as it is first, and then over its atoms: the argument of Cardano's square root for
            // x^3 - 3/2 x + (1 + erf(30)) / (2 sqrt(2)) is (27 (2 - t) / (2 sqrt(2)))^2 - 729/2, which expands to
            // -729/2 t + 729/8 t^2 as it is, and with sqrt(2) a symbol keeps powers of 1 / sqrt(2) that do not cancel.
            using var _ = MathS.Settings.MaxExpansionTermCount.Value < NumberExpansionTermCount
                ? (System.IDisposable?)MathS.Settings.MaxExpansionTermCount.Set(NumberExpansionTermCount) : null;
            var expanded = WithTheTails(rewritten.Expand());
            if (expanded.Evaled is Complex { IsZero: false } && EvaluatesToItsValue(expanded) || ExpandedOverItsAtoms(rewritten) is not { } overAtoms)
                return expanded;
            return WithTheTails(overAtoms);

            Entity WithTheTails(Entity expression)
            {
                foreach (var pair in tails)
                    expression = expression.Substitute(pair.Value, MathS.Erfc(pair.Key));
                return expression.InnerSimplified;
            }
        }

        /// <summary>
        /// The sign of <paramref name="argument"/>, an argument of an error function read as its limit less a tail:
        /// only one at least 2 from 0, where erf is within 0.005 of its limit; null elsewhere.
        /// </summary>
        private static int? SignOf(Entity argument)
            => argument.Evaled is Real { IsFinite: true } real && real.EDecimal.Abs().CompareTo(EDecimal.FromInt32(2)) >= 0
                ? (real.IsNegative ? -1 : 1) : null;

        /// <summary>
        /// Whether <paramref name="rewritten"/>, a rational that <paramref name="value"/>, which is not, was rewritten
        /// to, is shown to be another number by enclosures of both past the working digits. Rewriting a sum that
        /// cancels can lose what is left of it: the discriminant of <c>(x + pi)(x^2 - 2 sqrt(2) x + 2 + 10^(-300))</c>,
        /// near <c>4.65 10^(-296)</c>, expanded over its atoms and simplified, was the rational <c>1.296 10^(-297)</c>,
        /// and Cardano's formula built from it gave a root <c>-pi</c> that the residual check then took for none.
        /// A rewritten form that keeps its constants is not enclosed again: that costs enclosures to up to two
        /// thousand digits on every discriminant read past its cancellation.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </summary>
        private static bool IsShownToBeAnotherNumber(Entity rewritten, Entity value)
            => rewritten is Rational && value is not Rational && ShownApartPastTheWorkingDigits(rewritten, value);

        /// <summary>
        /// Whether <paramref name="value"/>, a number, evaluates to what it is: an enclosure of it to the working digits
        /// is narrow beside its size, and holds what it evaluates to. A form read past a cancellation is taken for its
        /// value only where it is; otherwise it cancels past the digits itself, and what it evaluates to is rounding.
        /// </summary>
        /// <remarks>
        /// Expanding a power of a sum multiplies it out, and the terms of what it gives can be far larger than the
        /// value: <c>(pi - 3)^200</c>, near <c>10^(-170)</c>, expanded is a polynomial in <c>pi</c> with coefficients
        /// near <c>10^100</c>. The discriminant of <c>x^2 - 2 sqrt(2) x + 2 - (pi - 3)^200</c>, which evaluates to 0, was
        /// expanded into that, which evaluates to some number near <c>10^58</c>, and the roots were written with it.
        /// Neither was a root at the working digits, and both were dropped: <c>sqrt(x^2 + 2) = sqrt(2 sqrt(2) x + (pi - 3)^200)</c>,
        /// whose roots are <c>sqrt(2) -+ (pi - 3)^100</c>, was answered <c>{ }</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2979
        /// </remarks>
        internal static bool EvaluatesToItsValue(Entity value) => IsEnclosedNearItsValue(value) ?? value.Evaled is Complex { IsFinite: true };

        /// <summary>
        /// <see cref="EvaluatesToItsValue"/>, and <see langword="null"/> where no enclosure can be worked out, as of a
        /// function the intervals do not read.
        /// </summary>
        private static bool? IsEnclosedNearItsValue(Entity value)
        {
            if (value is Rational)
                return true;
            if (value.Evaled is not Complex { IsFinite: true } evaluated)
                return false;
            var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
            var digits = precision.IsZero || !precision.CanFitInInt32() ? 100 : System.Math.Max(precision.ToInt32Unchecked(), 30);
            if (Numerics.PreciseEvaluation.Of(value, digits) is not { } enclosure)
                return null;
            var size = EDecimal.Max(enclosure.Re.Magnitude, enclosure.Im.Magnitude);
            if (!size.IsFinite)
                return false;
            var near = size.Multiply(NearItsEnclosure);
            return IsNear(evaluated.RealPart.EDecimal, enclosure.Re) && IsNear(evaluated.ImaginaryPart.EDecimal, enclosure.Im);

            bool IsNear(EDecimal part, Numerics.PreciseInterval interval)
                => interval.High.Subtract(interval.Low).CompareTo(near) <= 0
                   && part.Subtract(interval.High).CompareTo(near) <= 0 && interval.Low.Subtract(part).CompareTo(near) <= 0;
        }

        /// <summary>
        /// How wide beside its size an enclosure of a number may be, and how far from it what the number evaluates to,
        /// for <see cref="EvaluatesToItsValue"/>: a part in <c>10^20</c>, far wider than rounding to a hundred digits leaves.
        /// </summary>
        [ConstantField] private static readonly EDecimal NearItsEnclosure = EDecimal.FromString("1E-20");

        /// <summary>
        /// Whether two roots evaluate apart by more than <c>10^(-90)</c> of their size. Closer
        /// than the digits evaluation keeps, an interval between them collapses to nothing and
        /// the two are listed as one, so writing them exactly turns an answer the sets leave
        /// undecided into a wrong one: <c>3 (x - pi)(x - pi - 10^(-99)) &lt;= 0</c> lost its
        /// upper end though the two ends differed in the hundredth digit. The difference is
        /// taken on the decimals, which a subtraction of entities would flush to 0 at
        /// <c>10^(-50)</c> of them, and they are read without downcasting.
        /// The digits are downcasting's, which v3 removes, and the check with it.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        internal static bool ApartWhenEvaluated(Entity first, Entity second)
        {
            // Without downcasting, which rounds 1/3 + pi 10^(-60) onto 1/3.
            Entity firstValue, secondValue;
            using (MathS.Settings.DowncastingEnabled.Set(false))
                (firstValue, secondValue) = (first.Evaled, second.Evaled);
            if (firstValue is not Complex one || secondValue is not Complex other)
                return false;
            var (p, q, r, s) = (one.RealPart.EDecimal, one.ImaginaryPart.EDecimal, other.RealPart.EDecimal, other.ImaginaryPart.EDecimal);
            if (!p.IsFinite || !q.IsFinite || !r.IsFinite || !s.IsFinite)
                return false;
            var apart = p.Subtract(r).Abs().Add(q.Subtract(s).Abs());
            var size = p.Abs().Add(q.Abs()).Add(r.Abs()).Add(s.Abs());
            return apart.CompareTo(size.Multiply(EDecimal.FromString("1E-90"))) > 0;
        }

        /// <summary>
        /// Whether two constants are shown to be different numbers past the digits they evaluate to: an
        /// enclosure of their difference leaves 0 out (see <see cref="EnclosedPastTheWorkingDigits"/>).
        /// <c>7 + pi 10^(-60)</c> evaluates to <c>7</c> and is not <c>7</c>. False where it is not shown,
        /// which includes where the two are the same number.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// </summary>
        internal static bool ShownApartPastTheWorkingDigits(Entity first, Entity second)
            => EnclosedPastTheWorkingDigits(first - second, static box => box.Re.Mignitude.Sign > 0 || box.Im.Mignitude.Sign > 0) is not null
               // How near a limit an error function is, or a power whose exponent is not a number, does not show in the
               // digits it is written with: erf(20) is 5.4 10^(-176) from 1, and x = erf(20) was { 1 }.
               // https://github.com/asc-community/AngouriMath/issues/3102
               // For v3, which removes the rounding, to take out:
               // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
               || second is Complex && first.Nodes.Any(static node => node is Erff or Erfcf or Powf(_, not Number)) && Entity.IsARationalOnlyRoundingMade(first, second);

        /// <summary>
        /// The sign of a real constant, read from an enclosure past the working digits (see
        /// <see cref="EnclosedPastTheWorkingDigits"/>); <see langword="null"/> where every enclosure has 0
        /// in it or is not real.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// </summary>
        internal static int? SignPastTheWorkingDigits(Entity value)
            => EnclosedPastTheWorkingDigits(value, static box => box.Im.ContainsZero && box.Re.Mignitude.Sign > 0) is { } decided
                ? decided.Re.Low.Sign : null;

        /// <summary>
        /// The first enclosure of <paramref name="value"/> that <paramref name="decides"/> accepts, to as many
        /// more digits than the working ones as the longest number in it is written with, and on up to three
        /// times that, where a value written with numbers that long and with their squares comes apart from 0;
        /// <see langword="null"/> where none is. <c>pi^2 10^(-300)</c>, the discriminant of
        /// <c>(x - pi)(x - pi - pi 10^(-150))</c>, is written with 151 digits and needs 300.
        /// The working digits are downcasting's, which v3 removes, and the check with it.
        /// https://github.com/asc-community/AngouriMath/issues/2885
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        private static Numerics.PreciseComplexInterval? EnclosedPastTheWorkingDigits(Entity value, System.Func<Numerics.PreciseComplexInterval, bool> decides)
        {
            var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
            var working = System.Math.Max(precision.CanFitInInt32() ? precision.ToInt32Unchecked() : MostDigitsToTellApart, 50);
            // A power written with a few digits can be far from 1, and what it is part of as close to another number:
            // the roots 2 -+ (sqrt(2) - 1)^350 were each taken for 2 at a hundred and three digits.
            // https://github.com/asc-community/AngouriMath/issues/2979
            var written = System.Math.Max(StatementSolver.MostDigitsWritten(value), StatementSolver.OrdersSpanned(value));
            var most = System.Math.Min(MostDigitsToTellApart, working + 3 * written);
            for (var digits = System.Math.Min(most, working + written); ; digits = System.Math.Min(2 * digits, most))
            {
                if (Numerics.PreciseEvaluation.Of(value, digits) is { } box && decides(box))
                    return box;
                if (digits >= most)
                    return null;
            }
        }

        /// <summary>The most digits <see cref="ShownApartPastTheWorkingDigits"/> encloses a difference to.</summary>
        private const int MostDigitsToTellApart = 2000;

        /// <summary>
        /// <paramref name="root"/>, or where its value is 0 though <paramref name="c"/> is not 0,
        /// the same root written as <c>2c / (-b + sqrt(D))</c>, or with <c>-sqrt(D)</c>, which cancels
        /// nothing. The product of the roots is <c>c / a</c>, so neither is 0, and a 0 is what evaluation made
        /// of <c>-b - sqrt(D)</c> where the two nearly cancel: in <c>x^2 - s x + 2</c> with <c>s = 10^60 + 7</c>
        /// the root near <c>2e-60</c> was 0, and <c>x + 2/x = s</c> and the system <c>x y = 2, x + y = s</c>
        /// were answered with the other root alone. Asked of the value, not of the simplified root: where
        /// simplification keeps a value that only rounding makes an integer written, the root stays
        /// <c>(s - sqrt(D)) / 2</c>, and is still 0 when evaluated.
        /// The 0 is downcasting's, which v3 removes, and the check with it.
        /// https://github.com/asc-community/AngouriMath/issues/2793
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </summary>
        private static Entity WithoutTheCancellation(Entity root, Entity b, Entity D, Entity c, bool plus)
            => root.Evaled is Complex { IsZero: true } && c.InnerSimplified is Complex exactly && exactly.IsExact
                    && !(exactly.RealPart is Rational { ERational.IsZero: true } && exactly.ImaginaryPart is Rational { ERational.IsZero: true })
                ? (2 * c / (plus ? -b + MathS.Sqrt(D) : -b - MathS.Sqrt(D))).InnerSimplified
                : root;

        /// <summary>
        /// The two roots, written without a radical, where the coefficients are polynomials and
        /// the discriminant is a rational number times the square of one; otherwise
        /// <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Either square root of the discriminant will do. The roots are <c>(-b - r)/(2a)</c> and
        /// <c>(-b + r)/(2a)</c>, the same pair for <c>r</c> and <c>-r</c>, so any <c>r</c> with
        /// <c>r^2 = b^2 - 4ac</c> gives the same set, and a polynomial one needs no absolute value.
        /// <c>a z^2 - (a^2 - bc) z - abc</c> has discriminant <c>(a^2 + bc)^2</c> and roots
        /// <c>a</c> and <c>-bc/a</c>; through <c>sqrt</c> they were written with the square under
        /// it, and <c>z^2 - (p + q) z + pq</c> with <c>sqrt((p + q)^2 - 4pq)</c> for <c>p - q</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2140">#2140</a>
        /// </para>
        /// <para>
        /// The numerators are polynomials then too, so each root is reduced by the greatest common
        /// divisor of its numerator and <c>2a</c> rather than left for a later pass to cancel.
        /// The discriminant's rational factor comes out first, and where its square root is not
        /// rational -- <c>2 (p - q)^2</c>, or <c>-(p - q)^2</c> -- the roots are written with it,
        /// <c>sqrt(2) (p - q)</c> and <c>i (p - q)</c>, and left as quotients. A discriminant that
        /// is a number is left to the formula, whose evaluation settles it already.
        /// </para>
        /// </remarks>
        private static Entity[]? RootsOverASquareDiscriminant(Entity a, Entity b, Entity c)
        {
            // A square has an even degree in every variable, and where 2 deg b and deg a + deg c
            // differ, that larger one is the discriminant's degree. Most quadratics with a symbol
            // in them are refused here, before any polynomial is built: x^2 + x + a, whose
            // discriminant 1 - 4a is of degree one in a, allocated 4.6% more to be solved without
            // it. Degrees as written bound the true ones, so a coefficient that cancels inside
            // itself can be refused when it need not be, which only leaves it to the formula.
            if (!HasEvenDegreesWherever(a, b, c))
                return null;
            var names = new SortedSet<Variable>(Comparer<Variable>.Create(static (x, y) => string.CompareOrdinal(x.Name, y.Name)));
            foreach (var coefficient in new[] { a, b, c })
                foreach (var variable in coefficient.Vars)
                    names.Add(variable);
            if (names.Count == 0 || names.Count > MultivariatePolynomial.MaxVariables)
                return null;
            var variables = names.ToList();
            var indices = new Dictionary<Variable, int>(variables.Count);
            for (var i = 0; i < variables.Count; i++)
                indices[variables[i]] = i;
            if (MultivariatePolynomial.TryParse(a, indices) is not { } pa
                || MultivariatePolynomial.TryParse(b, indices) is not { } pb
                || MultivariatePolynomial.TryParse(c, indices) is not { } pc
                || pa.IsZero
                || pb.Multiply(pb) is not { } bSquared || pa.Multiply(pc) is not { } ac)
                return null;
            var discriminant = bSquared.Subtract(ac.ScaleBy(ERational.FromInt32(4)));
            if (discriminant.Normalized(out var scale).TrySquareRoot() is not { } root)
                return null;
            var denominator = pa.ScaleBy(ERational.FromInt32(2));
            var order = Enumerable.Range(0, variables.Count).ToArray();
            // A quotient over 2a with what it shares with 2a cancelled, rational factors included.
            Entity Reduced(MultivariatePolynomial numerator)
            {
                if (numerator.IsZero)
                    return Integer.Zero;
                var below = denominator;
                if (PolynomialGcd.Gcd(numerator, denominator, order, 0) is { } common
                    && numerator.DivideExact(common) is { } reducedAbove
                    && denominator.DivideExact(common) is { } reducedBelow)
                    (numerator, below) = (reducedAbove, reducedBelow);
                below = below.Normalized(out var unit);
                numerator = numerator.ScaleBy(unit);
                return below.IsConstant
                    ? numerator.ScaleBy(ERational.One.Divide(below.Terms.Single().Value)).ToEntity(variables)
                    : numerator.ToEntity(variables) / below.ToEntity(variables);
            }
            var minusB = MultivariatePolynomial.Zero(variables.Count).Subtract(pb);
            var overScale = ERational.Create(scale.Denominator, scale.Numerator);
            if (MultivariatePolynomial.Constant(variables.Count, overScale).TrySquareRoot() is { } rational)
            {
                var r = root.ScaleBy(rational.IsZero ? ERational.Zero : rational.Terms.Single().Value);
                return new[] { Reduced(minusB.Subtract(r)), Reduced(minusB.Add(r)) };
            }
            // sqrt(2) (p - q), i (p - q): sqrt(n/d) is (s/d) sqrt(k) for n d = s^2 k, the s/d goes
            // into the polynomial, and sqrt(k) -- or i sqrt(k) for a negative scale -- is the one
            // factor left outside it.
            var (square, rest) = SquarePart(overScale.Numerator.Multiply(overScale.Denominator).Abs());
            var outside = MathS.Sqrt(overScale.Sign < 0 ? -(Entity)Integer.Create(rest) : Integer.Create(rest)).InnerSimplified;
            var middle = Reduced(minusB);
            var spread = (outside * Reduced(root.ScaleBy(ERational.Create(square, overScale.Denominator)))).InnerSimplified;
            return new[] { (middle - spread).InnerSimplified, (middle + spread).InnerSimplified };
        }

        /// <summary>
        /// Whether, for every variable in <paramref name="a"/>, <paramref name="b"/> or
        /// <paramref name="c"/>, the degree of <c>b^2 - 4ac</c> is not known to be odd.
        /// </summary>
        private static bool HasEvenDegreesWherever(Entity a, Entity b, Entity c)
        {
            static bool Even(Entity a, Entity b, Entity c, Variable v)
            {
                var (twiceB, ac) = (2 * DegreeAsWritten(b, v), DegreeAsWritten(a, v) + DegreeAsWritten(c, v));
                return twiceB == ac || System.Math.Max(twiceB, ac) % 2 == 0;
            }
            foreach (var coefficient in new[] { a, b, c })
                foreach (var variable in coefficient.Vars)
                    if (!Even(a, b, c, variable))
                        return false;
            return true;
        }

        /// <summary>
        /// The degree of <paramref name="expr"/> in <paramref name="x"/> as it is written, which
        /// bounds the degree it has: of a power its base's times the exponent, of a product the
        /// sum, of a sum the most.
        /// </summary>
        private static int DegreeAsWritten(Entity expr, Variable x) => expr switch
        {
            _ when !expr.ContainsNode(x) => 0,
            Variable => 1,
            Powf(var @base, Integer power) when power.EInteger.CanFitInInt32() => DegreeAsWritten(@base, x) * power.EInteger.ToInt32Checked(),
            Mulf(var left, var right) => DegreeAsWritten(left, x) + DegreeAsWritten(right, x),
            Sumf(var left, var right) => System.Math.Max(DegreeAsWritten(left, x), DegreeAsWritten(right, x)),
            Minusf(var left, var right) => System.Math.Max(DegreeAsWritten(left, x), DegreeAsWritten(right, x)),
            _ => 0,
        };

        /// <summary>
        /// <paramref name="value"/> as <c>s^2 k</c>, with the square taken out by trial division
        /// by the primes up to 1000 and by whatever of <c>k</c> is left a square; a larger square
        /// factor stays in <c>k</c>, which leaves <c>sqrt(k)</c> correct and only less reduced.
        /// </summary>
        private static (EInteger Root, EInteger Remaining) SquarePart(EInteger value)
        {
            var root = EInteger.One;
            var rest = value;
            for (var prime = 2; prime <= 1000 && EInteger.FromInt32(prime * prime).CompareTo(rest) <= 0; prime++)
            {
                var square = EInteger.FromInt32(prime * prime);
                while (rest.Remainder(square).IsZero)
                {
                    rest = rest.Divide(square);
                    root = root.Multiply(prime);
                }
            }
            var whole = rest.Sqrt();
            return whole.Multiply(whole).Equals(rest) ? (root.Multiply(whole), EInteger.One) : (root, rest);
        }

        /// <summary>Solves ax^3 + bx^2 + cx + d</summary>
        /// <param name="a">Coefficient of x^3</param>
        /// <param name="b">Coefficient of x^2</param>
        /// <param name="c">Coefficient of x</param>
        /// <param name="d">Free coefficient</param>
        /// <returns>Set of roots</returns>
        internal static IEnumerable<Entity> SolveCubic(Entity a, Entity b, Entity c, Entity d)
        {
            // en: https://en.wikipedia.org/wiki/Cubic_equation
            // ru: https://ru.wikipedia.org/wiki/%D0%A4%D0%BE%D1%80%D0%BC%D1%83%D0%BB%D0%B0_%D0%9A%D0%B0%D1%80%D0%B4%D0%B0%D0%BD%D0%BE

            if (TreeAnalyzer.IsZero(d)) return SolveQuadratic(a, b, c).Append(0);
            if (TreeAnalyzer.IsZero(a)) return SolveQuadratic(b, c, d);

            var coeff = MathS.i * MathS.Sqrt(3) / 2;
            var u1 = Integer.Create(1);
            var u2 = Rational.Create(-1, 2) + coeff;
            var u3 = Rational.Create(-1, 2) - coeff;
            var D0 = MathS.Sqr(b) - 3 * a * c;
            var writtenD1 = 2 * MathS.Pow(b, 3) - 9 * a * b * c + 27 * MathS.Sqr(a) * d;
            var D1 = writtenD1.InnerSimplified;
            // C is a cube root of either root of C^6 - D1 C^3 + D0^3 = 0, and only one that is not 0
            // can be divided by. With D0 = 0 those roots are D1 and 0, and the square root of D1^2
            // is |D1|, so for a negative D1 the sum below is 0: a(x + h)^3 = k, a cube shifted, had
            // C = 0 and every root taken for -b/(3a), which is none, and (x + 1)^3 = 2 was answered
            // { }. With D0 = 0 a cube root of D1 itself is C, and the roots are -(b + u C)/(3a),
            // D0/C being 0; that is -b/(3a) three times where D1 is 0 as well. For a negative D1 the
            // cube root is written as the negative of the cube root of -D1, which is a cube root of
            // D1 whichever root of a negative number a power is read as.
            // With a name in the coefficients D0 is not a number, and can be 0 for every value of the names:
            // (x + y^2)^3 = 1 has D0 = (3 y^2)^2 - 9 (y^2)^2, and taken for not 0 its C was the cube root of
            // (-27 + sqrt(27^2)) / 2, which is 0, and D0/C was 0/0 at every y, so the root 1 - y^2 was lost. D1 is then
            // collected too, so that -27 is read as a number.
            // https://github.com/asc-community/AngouriMath/issues/3017
            // https://github.com/asc-community/AngouriMath/issues/3090
            var shifted = D0.Vars.Any()
                ? IsZeroForEveryValueOfItsNames(D0)
                : IsZeroBesideItsTerms(D0, MathS.Sqr(b), 3 * a * c);
            if (shifted && D1.Vars.Any())
                D1 = Collected(writtenD1).InnerSimplified;
            if (!shifted)
            {
                D0 = EvaluableWhereSmall(D0, MathS.Sqr(b), 3 * a * c);
                D1 = EvaluableWhereSmall(D1 is Rational { IsZero: true } ? writtenD1 : D1, 2 * MathS.Pow(b, 3), 9 * a * b * c, 27 * MathS.Sqr(a) * d);
            }
            // The square root's argument is -27 a^2 times the discriminant, which two roots close together make small
            // beside its terms. Where it cancels past the working digits it evaluates with either sign, and the sign
            // decides which root each cube root of unity gives: with the roots 5 and pi -+ s, s = 2^(1/4) (pi - 3)^75,
            // two of the three formulas evaluated to 5, which was answered twice, and pi - s was not answered.
            // https://github.com/asc-community/AngouriMath/issues/2913
            var underTheRoot = MathS.Sqr(D1) - 4 * MathS.Pow(D0, 3);
            if (!shifted)
                underTheRoot = EvaluableWhereSmall(underTheRoot, simplifying: false, MathS.Sqr(D1), 4 * MathS.Pow(D0, 3));
            var C = !shifted
                ? TheSquareRootIsSubtracted(a, D0, D1)
                    ? -MathS.Pow((MathS.Sqrt(underTheRoot) - D1) / 2, Rational.Create(1, 3))
                    : MathS.Pow((D1 + MathS.Sqrt(underTheRoot)) / 2, Rational.Create(1, 3))
                : D1.Evaled is Real { IsNegative: true }
                    ? -MathS.Pow(-D1, Rational.Create(1, 3))
                    : MathS.Pow(D1, Rational.Create(1, 3));

            return new[] { u1, u2, u3 }.Select(uk =>
                shifted ? -(b + uk * C) / 3 / a : -(b + uk * C + D0 / C / uk) / 3 / a);
        }

        /// <summary>
        /// Whether <c>C^3 = (D1 - sqrt(D1^2 - 4 D0^3)) / 2</c> is to be taken in Cardano's formula, for coefficients with names.
        /// </summary>
        /// <remarks>
        /// Either sign gives the same three roots. Only one that is not 0 can be divided by, and the sum is 0 where <c>D0 = 0</c> and
        /// <c>sqrt(D1^2) = -D1</c>, the difference where <c>D0 = 0</c> and <c>sqrt(D1^2) = D1</c>. So what counts is <c>D1</c> at
        /// the values of the names for which <c>D0</c> is 0. For <c>x^3 + a x - 1</c> it is -27, and for <c>x^3 + a x^2 - 1</c>, where it
        /// is <c>2 a^3 - 27</c>, too, as <c>D0 = a^2</c> is 0 for <c>a = 0</c> only. With the sum the roots were <c>0/0</c> there.
        /// Where <c>D1</c> has both signs at such values, as for <c>x^3 + a x + b</c>, neither serves for all, and the sum is taken;
        /// where only values that are not real differ, the real ones decide.
        /// https://github.com/asc-community/AngouriMath/issues/3223
        /// </remarks>
        private static bool TheSquareRootIsSubtracted(Entity a, Entity D0, Entity D1)
        {
            if (!D0.Vars.Any())
                return false;
            if (D1.Evaled is Complex number)
                return IsMinusTheRootOfItsSquare(number);
            if (a.Vars.Concat(D0.Vars).Concat(D1.Vars).Distinct().ToList() is not { Count: 1 } names || AsAPolynomial(D0, out _) is null
                || AnalyticalEquationSolver.Solve(D0, names[0]) is not Entity.Set.FiniteSet values)
                return false;
            var (all, real) = ((bool?)null, (bool?)null);
            var (mixed, mixedReal) = (false, false);
            foreach (var value in values)
            {
                if (value.Evaled is not Complex at || a.Substitute(names[0], value).Evaled is Complex { IsZero: true }
                    || D1.Substitute(names[0], value).Evaled is not Complex { IsFinite: true, IsZero: false } there)
                    continue;
                var minus = IsMinusTheRootOfItsSquare(there);
                (all, mixed) = (all ?? minus, mixed || all is { } before && before != minus);
                if (at is Real)
                    (real, mixedReal) = (real ?? minus, mixedReal || real is { } first && first != minus);
            }
            return !mixed ? all is true : !mixedReal && real is true;

            // sqrt(z^2) = -z, for the principal root.
            static bool IsMinusTheRootOfItsSquare(Complex value)
                => value.RealPart is { IsNegative: true } || value.RealPart.IsZero && value.ImaginaryPart is { IsNegative: true };
        }

        /// <summary>
        /// <paramref name="value"/> read as a polynomial over the rationals in the names in it, which are listed in
        /// <paramref name="names"/>; null where it is not one.
        /// </summary>
        private static MultivariatePolynomial? AsAPolynomial(Entity value, out List<Variable> names)
        {
            names = value.Vars.ToList();
            var indices = new Dictionary<Variable, int>();
            for (var i = 0; i < names.Count; i++)
                indices[names[i]] = i;
            return names.Count == 0 ? null : MultivariatePolynomial.TryParse(value, indices);
        }

        /// <summary>
        /// <paramref name="value"/>, a polynomial over the rationals in the names in it, with its terms collected; null
        /// where it is not one.
        /// </summary>
        private static Entity? ExactlyExpanded(Entity value)
            => AsAPolynomial(value, out var names) is { } polynomial ? polynomial.ToEntity(names) : null;

        /// <summary>
        /// Whether <paramref name="value"/>, which a formula below divides by or branches on, is zero: exactly where
        /// it is a rational number, and otherwise where it is small beside its terms, by <see cref="IsSmallBesideItsTerms"/>,
        /// and enclosures to the digits its numbers are written with do not show it is not zero; never where it is not
        /// a number.
        /// </summary>
        /// <remarks>
        /// The formulas asked <c>value.Evaled == 0</c>, and two numbers are equal within
        /// <see cref="MathS.Settings.PrecisionErrorCommon"/>, a millionth, so every quantity under a millionth was
        /// taken for 0. In a quartic whose roots are near <c>10^-30</c>, <c>U</c> is near <c>10^-30</c>, and the branch for
        /// <c>U = 0</c> wrote the roots of another quartic, which every check then refused: the system for the parts of x
        /// in <c>(1 - i) + (1 - 2i) 10^30 x + 2 (10^30 x)^2 - 3 Im(10^30 x) = 0</c>, and the quartic
        /// <c>10^120 x^4 + 10^90 x^3 - 7 10^60 x^2 + 2 10^30 x + 5 = 0</c> itself, were left unsolved. A branch taken on a
        /// value that is not zero gives roots that fail their check and are not answered, so this decides zero only
        /// where it is.
        /// https://github.com/asc-community/AngouriMath/issues/2650
        /// A part in 10^30 is no bound for roots closer than that: <c>(x - a)(x - a - s)(x - a + s)</c> has
        /// <c>D0 = 3 s^2</c>, and taken for 0 its three roots were answered as <c>a</c> alone.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </remarks>
        private static bool IsZeroBesideItsTerms(Entity value, params Entity[] terms)
        {
            var simplified = value.InnerSimplified;
            // Simplifying a sum whose terms cancel past the working digits can flush it to 0.
            if (simplified is Rational { IsZero: true } && value is not Rational)
                simplified = value.Expand().InnerSimplified;
            if (simplified is Rational { IsZero: true } && ExpandedOverItsAtoms(value) is { } overAtoms)
                simplified = overAtoms;
            if (simplified is Rational exactly)
                return exactly.IsZero;
            return IsSmallBesideItsTerms(simplified, terms) && !StatementSolver.IsShownNotZeroToTheDigitsWritten(simplified);
        }

        /// <summary>
        /// Whether <paramref name="value"/> evaluates to no more than a part in 10^30 of the largest of the
        /// <paramref name="terms"/> it is the sum of; never where it is not a number.
        /// </summary>
        private static bool IsSmallBesideItsTerms(Entity value, params Entity[] terms)
        {
            if (value.Evaled is not Complex { IsFinite: true } number)
                return false;
            var largest = EDecimal.Zero;
            foreach (var term in terms)
                if (term.Evaled is Complex { IsFinite: true } part)
                    largest = EDecimal.Max(largest, part.Abs().EDecimal);
            var size = number.Abs().EDecimal;
            return size.IsZero || !largest.IsZero && size.CompareTo(largest.Multiply(EDecimal.Create(1, -30))) <= 0;
        }

        /// <summary>
        /// <paramref name="value"/>, small beside its <paramref name="terms"/> and not zero, written so that it
        /// evaluates to its value where expanding it or simplifying it does that; otherwise as it is.
        /// </summary>
        /// <remarks>
        /// Its terms cancel past the working digits, so as written it evaluates to what rounding leaves, and a
        /// formula that takes its root or divides by it gives roots that evaluate to nothing near their values:
        /// the roots <c>a</c> and <c>a +- 10^(-100)</c> make the <c>D0</c> of Cardano's formula <c>3 10^(-200)</c>
        /// from terms near ten. Expanded, the terms that cancel are gone, as
        /// <see cref="NonzeroWhereEvaluationSaysZero"/> does for a quadratic's discriminant.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </remarks>
        private static Entity EvaluableWhereSmall(Entity value, params Entity[] terms)
            => EvaluableWhereSmall(value, simplifying: true, terms);

        /// <summary>
        /// <see cref="EvaluableWhereSmall(Entity, Entity[])"/>, trying a simplified form only where
        /// <paramref name="simplifying"/>: the argument of a square root in Cardano's or Ferrari's formula is built of
        /// what has been made evaluable already, and simplifying one of a quartic with <c>10^(-170) pi</c> in it took
        /// nine seconds to give nothing the expanded forms had not.
        /// </summary>
        private static Entity EvaluableWhereSmall(Entity value, bool simplifying, params Entity[] terms)
        {
            if (value is Rational || !IsSmallBesideItsTerms(value, terms))
                return value;
            // A candidate small beside the terms is taken only where an enclosure shows it evaluates to its value, as
            // the argument of Cardano's square root is when two roots are close; without one, a small value is what
            // rounding leaves.
            bool Evaluable(Entity candidate)
                => (candidate is Rational { IsZero: false }
                    || candidate.Evaled is Complex { IsFinite: true, IsZero: false }
                       && (IsSmallBesideItsTerms(candidate, terms) ? IsEnclosedNearItsValue(candidate) is true : EvaluatesToItsValue(candidate)))
                   && !IsShownToBeAnotherNumber(candidate, value);
            var expanded = value.Expand().InnerSimplified;
            if (Evaluable(expanded))
                return expanded;
            var overAtoms = ExpandedOverItsAtoms(value);
            if (overAtoms is not null && Evaluable(overAtoms))
                return overAtoms;
            if (InItsAtoms(value, ERational.One, powersOfSums: true) is { } inAtomsAndPowers && Evaluable(inAtomsAndPowers))
                return inAtomsAndPowers;
            if (ExpandedOverItsAtoms(value, powersOfSums: true) is { } overPowers && Evaluable(overPowers))
                return overPowers;
            if (WithErrorFunctionsAsTails(value) is { } tails && Evaluable(tails))
                return tails;
            // As a polynomial over the rationals in its radicals, constants and their negative powers, which no expansion
            // cap stops before its terms cancel.
            // https://github.com/asc-community/AngouriMath/issues/2891
            // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
            if (InItsAtoms(value, ERational.One) is { } inAtoms && Evaluable(inAtoms))
                return inAtoms;
            if (simplifying && Functions.PartialFractions.Bare(value.Simplify()) is var simplified && Evaluable(simplified))
                return simplified;
            // Zero only where nothing shows otherwise: a sum whose parts evaluate alike is read as 0 by
            // each of these, and x^3 + (3 - 6 sqrt(2)) x^2 + ... with three roots 10^(-300) apart has a D1 so read.
            return expanded is Rational { IsZero: true } && overAtoms is null or Rational { IsZero: true }
                   && !StatementSolver.IsShownNotZeroToTheDigitsWritten(value)
                ? expanded : value;
        }

        /// <summary>
        /// <paramref name="value"/>, a number that is a sum of <paramref name="terms"/>, simplified; or, where that is
        /// small beside them or a 0 that simplifying flushed it to, expanded with each radical and constant in it read
        /// as a symbol, so that the terms that cancel are cancelled before anything is evaluated.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </summary>
        private static Entity ExactWhereSmall(Entity value, params Entity[] terms)
        {
            ExactWhereSmall(value, out var exact, terms);
            return exact;
        }

        /// <summary>
        /// <see cref="ExactWhereSmall(Entity, Entity[])"/> in <paramref name="exact"/>, and whether
        /// <paramref name="value"/> is small beside its <paramref name="terms"/>, or 0.
        /// </summary>
        private static bool ExactWhereSmall(Entity value, out Entity exact, params Entity[] terms)
        {
            var simplified = value.InnerSimplified;
            exact = simplified;
            // A rational is exact, small or not.
            if (simplified is Rational { IsZero: false } || simplified is Rational && value is Rational)
                return simplified is Rational { IsZero: true } || IsSmallBesideItsTerms(simplified, terms);
            // Simplifying a sum whose terms cancel past the working digits can flush it to 0.
            if (simplified is not Rational && !IsSmallBesideItsTerms(simplified, terms))
                return false;
            exact = InItsAtoms(value, ERational.One) ?? ExpandedOverItsAtoms(value) ?? value.Expand().InnerSimplified;
            return true;
        }

        /// <summary>
        /// <paramref name="value"/>, a number, times <paramref name="factor"/>, written as a polynomial with rational
        /// coefficients in the radicals, constants and <c>i</c> it is written with, each power of a radical
        /// <c>n^(1/d)</c> past <c>d - 1</c> and of <c>i</c> past 1 reduced: so the terms that cancel are cancelled in
        /// rationals, exactly. Null where it is not such a polynomial, as where it divides by a radical.
        /// </summary>
        /// <remarks>
        /// <see cref="ExpandedOverItsAtoms(Entity)"/> expands too, but leaves <c>sqrt(2)^3</c> and two rationals in a sum
        /// beside one another, so what it gives can still be terms near 1 that cancel to <c>10^(-200)</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </remarks>
        private static Entity? InItsAtoms(Entity value, ERational factor) => InItsAtoms(value, factor, powersOfSums: false);

        /// <summary>
        /// <see cref="InItsAtoms(Entity, ERational)"/>, with each power of a sum of numbers to a whole exponent past
        /// <see cref="FewestPowersOfASum"/> read as one more atom where <paramref name="powersOfSums"/> is set, as
        /// <see cref="ExpandedOverItsAtoms(Entity, bool)"/> reads it.
        /// https://github.com/asc-community/AngouriMath/issues/2979
        /// </summary>
        private static Entity? InItsAtoms(Entity value, ERational factor, bool powersOfSums)
        {
            var atoms = new List<Entity>();
            var relations = new List<(int Degree, ERational Power)?>();
            var indices = new Dictionary<Variable, int>();
            var keys = new Dictionary<Entity, Variable>();
            Variable AtomOf(Entity atom, (int, ERational)? relation)
            {
                if (keys.TryGetValue(atom, out var symbol))
                    return symbol;
                symbol = Variable.CreateVariableUnchecked("%exact" + atoms.Count);
                keys[atom] = symbol;
                indices[symbol] = atoms.Count;
                atoms.Add(atom);
                relations.Add(relation);
                return symbol;
            }
            // n^(t/d), as n^q times the radical n^(1/d) to the power r, for t = q d + r and 0 <= r < d.
            Entity Radical(ERational n, EInteger t, int d)
            {
                var (whole, rest) = (t.Divide(d), t.Remainder(d));
                if (rest.Sign < 0)
                    (whole, rest) = (whole - 1, rest + d);
                Entity power = MathS.Pow(Rational.Create(n), Integer.Create(whole));
                return rest.IsZero ? power : power * MathS.Pow(AtomOf(MathS.Pow(Rational.Create(n), Rational.Create(1, d)), (d, n)), Integer.Create(rest));
            }
            var unreadable = false;
            var symbolic = value;
            if (powersOfSums)
            {
                foreach (var power in value.Nodes.Where(IsAHighPowerOfASum).ToList())
                    if (symbolic.ContainsNode(power))
                        symbolic = symbolic.Substitute(power, AtomOf(power, null));
                if (atoms.Count == 0)
                    return null;
            }
            // A constant to a negative power, e^(-100), is an atom of its own, not a polynomial in e: a perturbation
            // (1 - erf(12)) e^(-100) of a double root was otherwise read as rounding.
            // https://github.com/asc-community/AngouriMath/issues/2891
            // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
            foreach (var power in value.Nodes.Where(static node => node is Powf(Variable.Constant, Integer { EInteger.Sign: < 0 })).ToList())
                if (symbolic.ContainsNode(power))
                    symbolic = symbolic.Substitute(power, AtomOf(power, null));
            symbolic = symbolic.Replace(node =>
            {
                switch (node)
                {
                    case Variable.Constant:
                        return AtomOf(node, null);
                    // An error function near its limit is the limit less its tail, erf(a) = 1 - erfc(a), and the tail is
                    // the atom: so the limit cancels in rationals, where as an atom erf(15) left a sum of numbers near 1
                    // that cancel to 10^(-100), which evaluates to rounding.
                    // https://github.com/asc-community/AngouriMath/issues/2891
                    // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
                    case Erff(var argument) when SignOf(argument) is { } sign:
                        return sign > 0 ? 1 - AtomOf(MathS.Erfc(argument.InnerSimplified), null) : -1 + AtomOf(MathS.Erfc((-argument).InnerSimplified), null);
                    case Erfcf(var argument) when SignOf(argument) is { } sign:
                        return sign > 0 ? AtomOf(MathS.Erfc(argument.InnerSimplified), null) : 2 - AtomOf(MathS.Erfc((-argument).InnerSimplified), null);
                    case Powf(Rational @base, var written) when FractionIn(written) is { ERational: var exponent }:
                        if (!exponent.Denominator.CanFitInInt32() || exponent.Denominator.ToInt32Checked() > MultivariatePolynomial.MaxDegree
                            || !exponent.Numerator.CanFitInInt32() || @base.ERational.IsZero)
                        {
                            unreadable = true;
                            return node;
                        }
                        var degree = exponent.Denominator.ToInt32Checked();
                        // A root of a negative number is a radical of its own; of a positive one, the product of
                        // the roots of its prime factors, so that sqrt(6) is sqrt(2) sqrt(3): p^(t/d) = p^q (p^(1/d))^r
                        // for t = q d + r, 0 <= r < d, and (p^(1/d))^d = p.
                        if (@base.ERational.Sign < 0)
                            return Radical(@base.ERational, exponent.Numerator, degree);
                        Entity product = Integer.One;
                        foreach (var (prime, power) in PrimePowers(@base.ERational))
                            product *= Radical(ERational.FromEInteger(prime), power * exponent.Numerator.ToInt32Checked(), degree);
                        return product;
                    case Complex { ImaginaryPart: Rational imaginary, RealPart: Rational real } and not Real:
                        return real + imaginary * AtomOf(MathS.i, (2, ERational.One.Negate()));
                    case Number and not Rational:
                        unreadable = true;
                        return node;
                    default:
                        return node;
                }
            });
            if (unreadable || atoms.Count == 0 || atoms.Count > MultivariatePolynomial.MaxVariables
                || MultivariatePolynomial.TryParse(symbolic, indices) is not { } polynomial)
                return null;
            var reduced = MultivariatePolynomial.Zero(atoms.Count);
            foreach (var pair in polynomial.Terms)
            {
                var monomial = pair.Key;
                var term = MultivariatePolynomial.Constant(atoms.Count, pair.Value.Multiply(factor));
                for (var i = 0; i < atoms.Count; i++)
                {
                    var power = MultivariatePolynomial.PowerOf(monomial, i);
                    if (relations[i] is var (degree, of))
                        for (; power >= degree; power -= degree)
                            term = term.ScaleBy(of);
                    if (power > 0 && term.Multiply(MultivariatePolynomial.Monomial(atoms.Count, i).Power(power) ?? MultivariatePolynomial.Zero(atoms.Count)) is { } multiplied)
                        term = multiplied;
                    else if (power > 0)
                        return null;
                }
                reduced = reduced.Add(term);
            }
            var written = reduced.ToEntity(atoms.Select((_, i) => indices.First(pair => pair.Value == i).Key).ToList());
            foreach (var pair in keys)
                written = written.Substitute(pair.Value, pair.Key);
            return written;
        }

        /// <summary>
        /// Where the resolvent <c>t^3 + P t + Q</c> of a depressed quartic <c>y^4 + alpha y^2 + beta y + gamma</c>
        /// has its roots within <c>10^(-20)</c> of 0, a power of ten <c>s</c> near them, with <paramref name="P"/>
        /// and <paramref name="Q"/> made <c>P / s^2</c> and <c>Q / s^3</c>, exactly: <c>t = s T</c> for a root
        /// <c>T</c> of <c>T^3 + (P / s^2) T + Q / s^3</c>. Null, and the two left as they are, elsewhere.
        /// </summary>
        /// <remarks>
        /// Three roots of the quartic in a cluster make all three roots of the resolvent near 0: <c>(x - a)^3 (x - b)</c>
        /// has <c>P = Q = 0</c>, and the roots <c>a - h</c>, <c>a</c>, <c>a + h</c> and <c>b</c> make <c>P</c> near
        /// <c>h^2</c> and <c>Q</c> near <c>h^4</c>. Written in the coefficients, <c>P</c> and <c>Q</c> cancel down to
        /// that from terms near 1, which simplifying flushes to 0 or to what rounding leaves; and their cube root
        /// <c>U</c>, near <c>h</c>, was divided by in <c>U - P/(3U)</c>, which for <c>h = 10^(-100)</c> evaluated to
        /// <c>NaN</c>. <c>(x - sqrt(2) + 10^(-100)) (x - sqrt(2)) (x - sqrt(2) - 10^(-100)) (x - 1) = 0</c> was answered
        /// <c>{ }</c>. Expanded over the radicals and constants in it, each is exact, and divided by a power of ten
        /// near its size, near 1; so <c>T</c> is computed from numbers near 1, and the smallness is in <c>s</c> alone.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </remarks>
        private static Entity? ResolventNearATripleRoot(Entity alpha, Entity beta, Entity gamma, ref Entity P, ref Entity Q)
        {
            var exactP = ExactWhereSmall(-MathS.Sqr(alpha) / 12 - gamma, MathS.Sqr(alpha) / 12, gamma);
            var exactQ = ExactWhereSmall(-MathS.Pow(alpha, 3) / 108 + alpha * gamma / 3 - MathS.Sqr(beta) / 8,
                MathS.Pow(alpha, 3) / 108, alpha * gamma / 3, MathS.Sqr(beta) / 8);
            // The order of ten of the size of each, rounded down: the size is an upper bound of an enclosure.
            static int? Order(Entity value)
            {
                if (value is Rational { IsZero: true })
                    return int.MinValue;
                if (Numerics.PreciseEvaluation.Of(value, 40) is not { } enclosure)
                    return null;
                var size = EDecimal.Max(enclosure.Re.Magnitude, enclosure.Im.Magnitude);
                if (size.IsZero)
                    return int.MinValue;
                var order = size.Exponent.Add(size.Mantissa.Abs().GetDigitCountAsEInteger()).Subtract(1);
                return order.CanFitInInt32() ? order.ToInt32Checked() : null;
            }
            if (Order(exactP) is not { } orderP || Order(exactQ) is not { } orderQ)
                return null;
            static int FloorDivide(int value, int by) => value == int.MinValue ? int.MinValue : (int)System.Math.Floor(value / (double)by);
            var order = System.Math.Max(FloorDivide(orderP, 2), FloorDivide(orderQ, 3));
            if (order == int.MinValue || order > -20)
                return null;
            var power = (Entity)Rational.Create(EInteger.One, EInteger.FromInt32(10).Pow(-order));
            Entity Scaled(Entity value, int times)
            {
                var by = ERational.FromEInteger(EInteger.FromInt32(10).Pow(-order * times));
                if (value is Rational exactly)
                    return Rational.Create(exactly.ERational.Multiply(by));
                return InItsAtoms(value, by) ?? (value * Rational.Create(by)).Expand().InnerSimplified;
            }
            P = Scaled(exactP, 2);
            Q = Scaled(exactQ, 3);
            return power;
        }

        /// <summary>
        /// <paramref name="value"/>, positive, as its prime factors below 1000 to their powers, negative for the
        /// denominator's, with what is left of the numerator and of the denominator above 1000 each as one factor.
        /// </summary>
        private static List<(EInteger Prime, int Power)> PrimePowers(ERational value)
        {
            var factors = new List<(EInteger, int)>();
            void Factor(EInteger n, int sign)
            {
                for (var prime = 2; prime < 1000 && EInteger.FromInt32(prime).CompareTo(n) <= 0; prime++)
                {
                    var power = 0;
                    while (n.Remainder(prime).IsZero)
                    {
                        n = n.Divide(prime);
                        power++;
                    }
                    if (power > 0)
                        factors.Add((EInteger.FromInt32(prime), sign * power));
                }
                if (n.CompareTo(EInteger.One) > 0)
                    factors.Add((n, sign));
            }
            Factor(value.Numerator, 1);
            Factor(value.Denominator, -1);
            return factors;
        }

        [ConstantField] private static readonly int[] sqrtsOf1 = { -1, 1 };
        /// <summary>Solves ax^4 + bx^3 + cx^2 + dx + e</summary>
        /// <param name="a">Coefficient of x^4</param>
        /// <param name="b">Coefficient of x^3</param>
        /// <param name="c">Coefficient of x^2</param>
        /// <param name="d">Coefficient of x</param>
        /// <param name="e">Free coefficient</param>
        /// <returns>Set of roots</returns>
        internal static IEnumerable<Entity> SolveQuartic(Entity a, Entity b, Entity c, Entity d, Entity e)
        {
            // en: https://en.wikipedia.org/wiki/Quartic_function
            // ru: https://ru.wikipedia.org/wiki/%D0%9C%D0%B5%D1%82%D0%BE%D0%B4_%D0%A4%D0%B5%D1%80%D1%80%D0%B0%D1%80%D0%B8

            if (TreeAnalyzer.IsZero(e)) return SolveCubic(a, b, c, d).Append(0);
            if (TreeAnalyzer.IsZero(a)) return SolveCubic(b, c, d, e);

            var alpha = (-3 * MathS.Sqr(b) / (8 * MathS.Sqr(a)) + c / a)
                .InnerSimplified;
            var beta = (MathS.Pow(b, 3) / (8 * MathS.Pow(a, 3)) - (b * c) / (2 * MathS.Sqr(a)) + d / a)
                .InnerSimplified;
            var gamma = (-3 * MathS.Pow(b, 4) / (256 * MathS.Pow(a, 4)) + MathS.Sqr(b) * c / (16 * MathS.Pow(a, 3)) - (b * d) / (4 * MathS.Sqr(a)) + e / a)
                .InnerSimplified;
            // Four roots in a cluster make alpha, beta and gamma all small beside their terms, and what simplifying
            // leaves of them is rounding: (x - a)(x - a - h)(x - a - 3h)(x - a - 7h) has them near h^2, h^3 and h^4.
            // Only then are they read exactly: one of them small alone, as beta is for a double root beside a pair, is
            // read as before, and a double root is then written once.
            // https://github.com/asc-community/AngouriMath/issues/2913
            var numeric = alpha.Vars.Count == 0 && beta.Vars.Count == 0 && gamma.Vars.Count == 0;
            if (numeric
                && ExactWhereSmall(-3 * MathS.Sqr(b) / (8 * MathS.Sqr(a)) + c / a, out var exactAlpha, 3 * MathS.Sqr(b) / (8 * MathS.Sqr(a)), c / a)
                && ExactWhereSmall(MathS.Pow(b, 3) / (8 * MathS.Pow(a, 3)) - (b * c) / (2 * MathS.Sqr(a)) + d / a, out var exactBeta,
                    MathS.Pow(b, 3) / (8 * MathS.Pow(a, 3)), (b * c) / (2 * MathS.Sqr(a)), d / a)
                && ExactWhereSmall(-3 * MathS.Pow(b, 4) / (256 * MathS.Pow(a, 4)) + MathS.Sqr(b) * c / (16 * MathS.Pow(a, 3)) - (b * d) / (4 * MathS.Sqr(a)) + e / a, out var exactGamma,
                    3 * MathS.Pow(b, 4) / (256 * MathS.Pow(a, 4)), MathS.Sqr(b) * c / (16 * MathS.Pow(a, 3)), (b * d) / (4 * MathS.Sqr(a)), e / a))
                (alpha, beta, gamma) = (exactAlpha, exactBeta, exactGamma);

            // Biquadratic once depressed: y^4 + alpha y^2 + gamma = 0 for y = x + b/(4a), so x is
            // the root of the quadratic in y^2 shifted back by b/(4a). The shift was written
            // -b / 4 * a, which is -b a / 4, and for a leading coefficient other than 1 or -1 every
            // candidate was off and failed its check: 31x^4 - 62x^3 + 33x^2 - 2x - 1 = 0, with four
            // real roots, was answered { }.
            // With a name in it beta can be 0 for every value of the names, and Ferrari's formula then divides by W = 0 at the
            // values where the cube root in it is the one that makes W so: each member of (x + a)^4 = 2 was 0/0 at every a.
            // https://github.com/asc-community/AngouriMath/issues/3089
            var betaVanishes = !numeric && IsZeroForEveryValueOfItsNames(beta);
            if (betaVanishes)
                (alpha, gamma) = (Collected(alpha), Collected(gamma));
            if (betaVanishes || IsZeroBesideItsTerms(beta, MathS.Pow(b, 3) / (8 * MathS.Pow(a, 3)), (b * c) / (2 * MathS.Sqr(a)), d / a))
                return sqrtsOf1.SelectMany(_ => sqrtsOf1,
                    (s, t) => -b / (4 * a) + s * MathS.Sqrt((-alpha + t * MathS.Sqrt(MathS.Sqr(alpha) - 4 * gamma)) / 2));

            var oneThird = Rational.Create(1, 3);
            var P = (-MathS.Sqr(alpha) / 12 - gamma)
                .InnerSimplified;
            var Q = (-MathS.Pow(alpha, 3) / 108 + alpha * gamma / 3 - MathS.Sqr(beta) / 8)
                .InnerSimplified;
            // With a name in them P and Q can be 0 for every value of the names. Where P is, as for x^4 - 6 a x^2 + x - 3 a^2,
            // R below is 0 wherever Q is positive, and each member was 0/0 there.
            // https://github.com/asc-community/AngouriMath/issues/3089
            var pVanishes = !numeric && IsZeroForEveryValueOfItsNames(P);
            if (pVanishes)
                (P, Q) = (Integer.Zero, Collected(Q));
            if (!numeric && IsZeroForEveryValueOfItsNames(Q))
                Q = Integer.Zero;
            // t = scale T, and T^3 + P' T + Q' = 0 is solved for T.
            Entity scale = Integer.One;
            if (numeric && ResolventNearATripleRoot(alpha, beta, gamma, ref P, ref Q) is { } power)
                scale = power;
            // The argument is the resolvent's discriminant over -108, small where two roots of the quartic are close,
            // and read past its cancellation as Cardano's is in SolveCubic, since its sign picks the cube root U: the roots
            // 1, 7 and sqrt(2) -+ (pi - 3)^100 were answered without 1 and with sqrt(2) - (pi - 3)^100 twice. The form read
            // so is larger, and a quartic with two such pairs, one 10^(-150) apart, took 20 seconds where it took 4.
            // https://github.com/asc-community/AngouriMath/issues/2913
            var S = MathS.Sqrt(scale == Integer.One
                ? numeric ? EvaluableWhereSmall(MathS.Sqr(Q) / 4 + MathS.Pow(P, 3) / 27, simplifying: false, MathS.Sqr(Q) / 4, MathS.Pow(P, 3) / 27) : MathS.Sqr(Q) / 4 + MathS.Pow(P, 3) / 27
                : ExactWhereSmall(MathS.Sqr(Q) / 4 + MathS.Pow(P, 3) / 27, MathS.Sqr(Q) / 4, MathS.Pow(P, 3) / 27));
            var R = -Q / 2 + S;
            // Either sign of the square root gives a cube U^3 whose U - P/(3U) is a root of the resolvent, and the one
            // whose sum cancels is the one not to take: with three roots of the quartic in a cluster read exactly, P is
            // far smaller than Q, S is |Q|/2 to past the working digits, and for a positive Q the sum was 0, U was 0 and
            // t was NaN. (x - sqrt(3))^3 (x + sqrt(3)) - (1 - erf(15)) = 0, written out, was answered { }.
            // https://github.com/asc-community/AngouriMath/issues/2891
            if (numeric && !(P is Rational && Q is Rational) && IsSmallBesideItsTerms(R, Q / 2, S)
                && !IsSmallBesideItsTerms(-Q / 2 - S, Q / 2, S))
                R = -Q / 2 - S;
            var U = MathS.Pow(R, oneThird)
                .InnerSimplified;
            // R is 0 exactly where P is 0 and the square root of Q^2/4 is Q/2, Q not negative: decided on the rationals
            // where P and Q are rational, since R itself can be past the decimal range.
            var rIsZero = P is Rational exactP && Q is Rational exactQ
                ? exactP.IsZero && !exactQ.ERational.IsNegative
                : IsZeroBesideItsTerms(R, Q / 2, S);
            // y is -5/6 alpha plus a root t of t^3 + P t + Q, and any root serves. Where Q is 0, t = 0 is one, and is
            // taken rather than U - P/(3U), which is 0 too but divides by U: for 9 10^120 x^4 + 12 10^90 x^3 +
            // 4 10^30 x - 1 = 0, U is near 10^-60, evaluated to 0, and no root could be checked.
            // https://github.com/asc-community/AngouriMath/issues/2650
            // And where P is 0, t^3 = -Q.
            var t = Q is Rational { ERational.IsZero: true } ? Integer.Zero
                : pVanishes ? -MathS.Pow(Q, oneThird)
                : U + (rIsZero ? -MathS.Pow(Q, oneThird) : -P / (3 * U));
            var y = (Rational.Create(-5, 6) * alpha + (scale == Integer.One ? t : scale * t))
                .InnerSimplified;
            var W = MathS.Sqrt(alpha + 2 * y)
                .InnerSimplified;

            // The argument of the last square root for a pair close together is read past its cancellation, which
            // decides whether the pair is real.
            // https://github.com/asc-community/AngouriMath/issues/2891
            var close = numeric ? ClosePairPastTheCancellation(alpha, beta, gamma, y, W) : null;

            // Now we need to permutate all four combinations
            return sqrtsOf1.SelectMany(_ => sqrtsOf1,
                (s, t) => -b / (4 * a) + (s * W + t * (close is not { } pair ? MathS.Sqrt(-(3 * alpha + 2 * y + s * 2 * beta / W))
                    : SquareRootPastTheCut(pair.Sign == s ? pair.Argument : -(3 * alpha + 2 * y + s * 2 * beta / W)))) / 2);
        }

        /// <summary>
        /// The square root of <paramref name="radicand"/>, a real number, written <c>i sqrt(-radicand)</c> where an enclosure
        /// shows it below 0: the same number, the principal root of a negative one.
        /// </summary>
        /// <remarks>
        /// The last radicand of Ferrari's formula for a close pair is one read past its cancellation, and where it is negative,
        /// an enclosure of it is an interval on the negative real axis, across the cut of the square root, and a root
        /// written with it has none. Two such roots that evaluate alike were then told apart only by simplifying their
        /// difference: <c>4 x^4 - 4 sqrt(2) x + 3 + (1 - erf(25))^2 = 0</c>, whose roots <c>1/sqrt(2) -+ 2.4 10^(-274) i</c>
        /// are each written with thousands of nodes, took minutes. So is the argument of the other pair, which is real
        /// where the close one is, and holds an imaginary part as wide as the root of the resolvent it is written with:
        /// across the cut, the residual of each of <c>-1/sqrt(2) -+ i</c> was shown not 0, and the equation left unsolved.
        /// The digits are downcasting's, which v3 removes, and the check with it.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        /// </remarks>
        private static Entity SquareRootPastTheCut(Entity radicand)
            => radicand.Evaled is Real { IsNegative: true }
               && Numerics.PreciseEvaluation.Of(radicand, IntervalDigits()) is { IsFinite: true } enclosure
               && enclosure.Re.High.Sign < 0 && enclosure.Im.ContainsZero
                ? MathS.i * MathS.Sqrt(-radicand)
                : MathS.Sqrt(radicand);

        /// <summary>The digits an enclosure is first worked out to: as many as evaluation works to.</summary>
        private static int IntervalDigits()
        {
            var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
            return precision.IsZero || !precision.CanFitInInt32() ? 100 : System.Math.Max(precision.ToInt32Unchecked(), 30);
        }

        /// <summary>
        /// For a depressed quartic <c>u^4 + alpha u^2 + beta u + gamma</c> solved by Ferrari's formula through the root
        /// <paramref name="y"/> of its resolvent and <c>W = sqrt(alpha + 2 y)</c>, the sign <c>s</c> of the pair of roots
        /// <c>(s W -+ sqrt(A_s)) / 2</c> whose <c>A_s = -(3 alpha + 2 y + 2 s beta / W)</c> is small beside its terms, and
        /// <c>A_s</c> written so that it evaluates to its value; <see langword="null"/> where neither or both are small, or
        /// where no such form is found.
        /// </summary>
        /// <remarks>
        /// <c>A_s</c> is the square of the difference of the pair, and two roots close together make it small: it is then
        /// what is left of numbers near 1, one of them the root of the resolvent, a nested radical, and evaluated it is
        /// rounding, of either sign, which no expansion reaches. Whether the pair is real is its sign.
        /// <c>4 x^4 - 4 sqrt(2) x + 3 + (1 - erf(25))^2 = 0</c>, with no real root, was answered <c>{ sqrt(2)/2 }</c>,
        /// and so was the same equation less <c>(1 - erf(25))^2</c>, which has two real roots <c>1/sqrt(2) -+ 2.4 10^(-274)</c>.
        /// The discriminant of the quartic, a polynomial in its coefficients, is the product of the squared differences
        /// of its roots: <c>A_+ A_- R^2</c>, with <c>R = beta^2 / W^2 + 4 W^2 (alpha + y)</c> the resultant of the two
        /// quadratic factors, whose roots are far apart where only one pair is close. So the small one is the
        /// discriminant over the other two, and the discriminant is read past its cancellation as a quadratic's is.
        /// </remarks>
        private static (int Sign, Entity Argument)? ClosePairPastTheCancellation(Entity alpha, Entity beta, Entity gamma, Entity y, Entity W)
        {
            // Real quadratic factors, whose A_s are real. Read from the values of the parts, which the roots are evaluated
            // with too: built and evaluated as entities, the two arguments were 3% more allocation on solving
            // x^4 - sqrt(3) x + pi = 0.
            if (W.Evaled is not Real { IsPositive: true } w || alpha.Evaled is not Real alphaValue || beta.Evaled is not Real betaValue
                || gamma.Evaled is not Real || y.Evaled is not Complex { IsFinite: true } t)
                return null;
            var (outerValue, innerValue) = (Integer.Create(3) * alphaValue + Integer.Create(2) * t, Integer.Create(2) * betaValue / w);
            var largest = EDecimal.Max(outerValue.Abs().EDecimal, innerValue.Abs().EDecimal);
            bool IsSmall(Complex value) => value.Abs().EDecimal.CompareTo(largest.Multiply(EDecimal.Create(1, -30))) <= 0;
            var smallPlus = IsSmall(outerValue + innerValue);
            if (largest.IsZero || smallPlus == IsSmall(outerValue - innerValue))
                return null;
            var sign = smallPlus ? 1 : -1;
            var other = -(3 * alpha + 2 * y + -sign * 2 * beta / W);
            var (byW, byY) = (MathS.Sqr(beta) / MathS.Sqr(W), 4 * MathS.Sqr(W) * (alpha + y));
            var resultant = byW + byY;
            if (IsSmallBesideItsTerms(resultant, byW, byY))
                return null;
            var terms = new[]
            {
                256 * MathS.Pow(gamma, 3), 128 * MathS.Sqr(alpha) * MathS.Sqr(gamma), 144 * alpha * MathS.Sqr(beta) * gamma,
                27 * MathS.Pow(beta, 4), 16 * MathS.Pow(alpha, 4) * gamma, 4 * MathS.Pow(alpha, 3) * MathS.Sqr(beta)
            };
            var discriminant = terms[0] - terms[1] + terms[2] - terms[3] + terms[4] - terms[5];
            // Not simplified: for a pair pi 10^(-200) apart, simplifying it took the quartic from 3 seconds to 23, and gave
            // nothing the expansions do not.
            var evaluable = EvaluableWhereSmall(discriminant, simplifying: false, terms);
            // A 0 is what each expansion reads of terms that evaluate alike, and no more than that: the pair is then left to
            // the formula as written.
            if (evaluable is Rational { IsZero: true } || ReferenceEquals(evaluable, discriminant) && IsSmallBesideItsTerms(discriminant, terms))
                return null;
            return (sign, evaluable / (other * MathS.Sqr(resultant)));
        }

        /// <summary>
        /// So that the final list of powers contains power = 0 and all powers >= 0
        /// (e. g. if the dictionaty's keys are 3, 4, 6, the final answer will contain keys
        /// 0, 1, 3, if the dictionary's keys are -2, 0, 3, the final answer will contain keys
        /// 0, 2, 5)
        /// </summary>
        /// <param name="monomials">
        /// Dictionary to process. Key - power, value - coefficient of the corresponding term
        /// </param>
        /// <returns>
        /// Whether all initial powers where > 0 (if so, x = 0 is a root)
        /// </returns>
        internal static bool ReduceCommonPower(ref Dictionary<EInteger, Entity> monomials)
        {
            var commonPower = monomials.Keys.Min() ?? throw new AngouriBugException("No null expected");
            if (commonPower.IsZero)
                return false;
            var newDict = new Dictionary<EInteger, Entity>();
            foreach (var pair in monomials)
                newDict[pair.Key - commonPower] = pair.Value;
            monomials = newDict;
            return commonPower > 0;
        }

        /// <summary>
        /// Whether a polynomial this thread's outermost solve met had a term whose coefficient is 0 only by rounding, or
        /// one that <see cref="IsZeroForEveryValueOfItsNames"/> could not settle, so that the equation is not to be answered:
        /// read and reset by <see cref="AnalyticalEquationSolver"/>.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        [System.ThreadStatic] internal static bool ATermWasRoundedAway;

        /// <summary>
        /// Whether <paramref name="value"/>, a coefficient or what a formula divides by, is 0 for every value of the names
        /// in it, as <see cref="IdenticalZero"/> decides. One that is 0 at each value tried and is not shown to be 0 at every
        /// one is not taken for 0, and a formula that divides by it is <c>0/0</c> at each of those, so the equation is then left
        /// unsolved, through <see cref="ATermWasRoundedAway"/>.
        /// https://github.com/asc-community/AngouriMath/issues/3088
        /// </summary>
        private static bool IsZeroForEveryValueOfItsNames(Entity value)
        {
            switch (IdenticalZero.Of(value))
            {
                case IdenticalZero.Verdict.Yes:
                    return true;
                case IdenticalZero.Verdict.Unproved:
                    ATermWasRoundedAway = true;
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>
        /// <paramref name="expr"/> with 0 for each factor free of <paramref name="x"/> beside one with it, and for each divisor
        /// free of it, that is 0 for every value of the names in it, as <see cref="IsZeroForEveryValueOfItsNames"/> says;
        /// <paramref name="expr"/> itself where there is none.
        /// https://github.com/asc-community/AngouriMath/issues/3088
        /// </summary>
        internal static Entity WithItsIdenticalZerosWritten(Entity expr, Variable x)
        {
            if (expr is Number or Variable)
                return expr;
            var hasX = expr.ContainsNode(x);
            // One free of x with a value that is not 0 at one value of the names has no divisor in it that is 0 at every one.
            if (!hasX && SampleInDouble.IsApartFromZero(expr))
                return expr;
            return expr switch
            {
                Sumf(var left, var right) => Made(left, Written(left), right, Written(right), static (l, r) => l + r),
                Minusf(var left, var right) => Made(left, Written(left), right, Written(right), static (l, r) => l - r),
                Mulf(var left, var right) => Made(left, hasX ? OrZero(left) : Written(left), right, hasX ? OrZero(right) : Written(right), static (l, r) => l * r),
                Divf(var left, var right) => Made(left, hasX ? OrZero(left) : Written(left), right, OrZero(right), static (l, r) => l / r),
                Powf(var @base, Real { IsNegative: true } power) => Made(@base, OrZero(@base), power, power, static (l, r) => MathS.Pow(l, r)),
                _ => expr
            };

            Entity Written(Entity part) => WithItsIdenticalZerosWritten(part, x);

            Entity OrZero(Entity part)
                => part is not (Number or Variable) && !part.ContainsNode(x) && IsZeroForEveryValueOfItsNames(part) ? Integer.Zero : Written(part);

            Entity Made(Entity left, Entity writtenLeft, Entity right, Entity writtenRight, System.Func<Entity, Entity, Entity> made)
                => ReferenceEquals(writtenLeft, left) && ReferenceEquals(writtenRight, right) ? expr : made(writtenLeft, writtenRight);
        }

        /// <summary>
        /// <paramref name="value"/>, with a name in it, with its terms collected: -54 for the <c>D1</c> of
        /// <c>(x + sqrt(a))^3 = 2</c>, which as written is not shown to be real.
        /// </summary>
        private static Entity Collected(Entity value)
            => ExactlyExpanded(value) ?? IdenticalZero.CollectedOverItsAtoms(value);

        /// <summary>Tries to solve as polynomial</summary>
        /// <param name="expr">Polynomial of an expression</param>
        /// <param name="subtree">
        /// The expression the polynomial of (e. g. cos(x)^2 + cos(x) + 1 is a polynomial of cos(x))
        /// </param>
        /// <param name="isIdentity">
        /// Whether every coefficient cancelled, which leaves an equation that every value of
        /// <paramref name="subtree"/> satisfies rather than one that none does
        /// </param>
        /// <returns>A finite <see cref="Set"/> if successful, <see langword="null"/> otherwise</returns>
        internal static IEnumerable<Entity>? SolveAsPolynomial(Entity expr, Variable subtree, out bool isIdentity)
            => SolveAsPolynomial(expr, subtree, out isIdentity, out _);

        /// <summary>
        /// <see cref="SolveAsPolynomial(Entity, Variable, out bool)"/>, with the coefficients of the polynomial
        /// it read, by power, in <paramref name="monomials"/>: null where it read none.
        /// </summary>
        internal static IEnumerable<Entity>? SolveAsPolynomial(Entity expr, Variable subtree, out bool isIdentity,
            out Dictionary<EInteger, Entity>? monomials)
        {
            isIdentity = false;
            monomials = null;

            // Safely expand the expression
            // Here we find all terms
            var children = TreeAnalyzer.GatherLinearChildrenOverSumAndExpand(expr, entity => entity.ContainsNode(subtree));
            if (children is null)
                return null;
            // // //

            // Check if all are like {1} * x^n & gather information about them
            var monomialsByPower = GatherMonomialInformation
                <EInteger, TreeAnalyzer.PrimitiveInteger>(children, subtree);
            if (monomialsByPower == null)
                return null; // meaning that the given equation is not polynomial

            // A monomial whose coefficient cancelled is not a term of the polynomial, and
            // leaving it in makes the equation look as though it had a degree it does not.
            // x - x was read as one times x and answered with the root 0, when in fact
            // every x satisfies it -- https://github.com/asc-community/AngouriMath/issues/550.
            // One whose 0 is only rounding is a term, and the polynomial without it is another, so it is not solved: the
            // coefficient of x^3 in 4 (x - 1/sqrt(2)) (x - 1/sqrt(2) - (1 - erf(25))) (x^2 + sqrt(2) x + 3/2) is
            // -4 erfc(25), and the quartic without it has no real root where this one has two.
            // https://github.com/asc-community/AngouriMath/issues/2891
            // One with a name in it is a number only where the names are given, and has cancelled where it is 0 for every value
            // of them: a x = a x was { 0 }, and (a + b) x^2 = a x^2 + b x^2 + x - 3 two members over 2 (a + b + -a + -b). One that
            // is 0 at some values alone, as the a of a x = b, is a term.
            // https://github.com/asc-community/AngouriMath/issues/3088
            foreach (var power in monomialsByPower.Keys.ToList())
                if (monomialsByPower[power].Evaled is Complex { IsZero: true })
                {
                    // One whose terms cancel as they are written is 0 however they are rounded:
                    // x (1 - erf(20)) = x (1 - erf(20)).
                    if (Entity.RestsOnARounding(monomialsByPower[power]) && !IdenticalZero.CancelsOverItsAtoms(monomialsByPower[power]))
                    {
                        ATermWasRoundedAway = true;
                        return null;
                    }
                    monomialsByPower.Remove(power);
                }
                else if (IsZeroForEveryValueOfItsNames(monomialsByPower[power]))
                    monomialsByPower.Remove(power);
            if (ATermWasRoundedAway)
                return null;
            if (monomialsByPower.Count == 0)
            {
                isIdentity = true;
                return null;
            }
            monomials = monomialsByPower;

            // A negative power of x is x in a denominator, which is not 0 at a root, and the root has a value: b/x = c was
            // { b/c }, which is 0 at b = 0, where b/x has none, and 1/x = a { 1/a }, which is 1/0 at a = 0.
            // https://github.com/asc-community/AngouriMath/issues/2956
            var inADenominator = monomialsByPower.Keys.Min() is { Sign: < 0 } lowest ? monomialsByPower[lowest] : null;
            var res = ReduceCommonPower(ref monomialsByPower)
                ? new Entity[] { 0 } // x5 + x3 + x2 - common power is 2, one root is 0, then x3 + x + 1
                : Enumerable.Empty<Entity>();
            var powers = monomialsByPower.Keys.ToList();
            var gcdPower = powers.Aggregate((accumulate, current) => accumulate.GreatestCommonDivisor(current));
            // // //

            if (gcdPower.IsZero)
                gcdPower = EInteger.One;
            // Change all replacements, x6 + x3 + 1 => x2 + x + 1
            if (!gcdPower.Equals(EInteger.One))
            {
                for (int i = 0; i < powers.Count; i++)
                    powers[i] /= gcdPower;
                monomialsByPower = monomialsByPower.ToDictionary(pair => pair.Key / gcdPower, pair => pair.Value);
            }
            // // //

            MultithreadingFunctional.ExitIfCancelled();

            var gcdPowerRoots = GetAllRootsOf1(gcdPower);
            Entity GetMonomialByPower(EInteger power) =>
                monomialsByPower.TryGetValue(power, out var monomial) ? monomial.InnerSimplified : 0;
            powers.Sort();
            if (!powers.Last().CanFitInInt32())
                return null;
            IEnumerable<Entity>? found = (powers.Count, powers.Last().ToInt32Unchecked()) switch
            {
                (0, _) => null,
                (_, 0) => Enumerable.Empty<Entity>(),
                (> 2, > 4) => null, // So far, we can't solve equations of powers more than 4
                // By this moment we know for sure that expr's power is <= 4, that expr is not a monomial,
                // and that it consists of more than 2 monomials
                (1, _) => new Entity[] { 0 },
                (2, _) =>
                    // Solve a x ^ n + b = 0 for x ^ n -> x ^ n = -b / a
                    MathS.Pow(subtree, Integer.Create(powers[1]))
                    .Invert(MinusQuotient(monomialsByPower[powers[0]], monomialsByPower[powers[1]]), subtree),
                (_, 2) => SolveQuadratic(GetMonomialByPower(2), GetMonomialByPower(1), GetMonomialByPower(0)),
                (_, 3) => SolveCubic(GetMonomialByPower(3), GetMonomialByPower(2), GetMonomialByPower(1), GetMonomialByPower(0)),
                (_, 4) => SolveQuartic(GetMonomialByPower(4), GetMonomialByPower(3),
                    GetMonomialByPower(2), GetMonomialByPower(1), GetMonomialByPower(0)),
                _ => null
            } is { } resConcat && !ATermWasRoundedAway
            ? !gcdPower.Equals(EInteger.One)
              // if we had x^6 + x^3 + 1, we replace it with x^2 + x + 1 and find all cubic roots of the final answer
              // x^2 = y is a quadratic in x, so a y that is a rational number times a square has
              // its two roots written without the root, as the formula's are: x^2 = (a + b)^2 was
              // { sqrt((a + b)^2), -sqrt((a + b)^2) } and is { -a - b, a + b }.
              // https://github.com/asc-community/AngouriMath/issues/2140
              ? res.Concat(resConcat).SelectMany(root =>
                  gcdPower.Equals(EInteger.FromInt32(2)) && RootsOverASquareDiscriminant(1, 0, -root) is { } exact
                  ? exact
                  : gcdPowerRoots.Select(coef => coef * MathS.Pow(root, Rational.Create(1, gcdPower))))
              : res.Concat(resConcat)
            : null;
            // Read for two terms, a x^n + b with x in a denominator, whose roots are 0 only where b is and have no value only
            // where a is 0. A polynomial of more terms in powers of x, as a sine and a cosine are in e^(i x), is not read: its
            // roots, through radicals, are not 0 where its constant term is not, and reading their divisors cost SolveHard half
            // again of its allocation.
            return inADenominator is null || powers.Count != 2 ? found : AwayFromAPole(found, inADenominator);
        }

        /// <summary>
        /// <paramref name="roots"/>, of a polynomial in powers of x some of them negative, each with a name of the caller's
        /// in it provided that it is not 0 and has a value, where that is not shown: provided that <paramref name="lowest"/>,
        /// the coefficient of the lowest power, the constant term once x is multiplied out of the denominators, is not 0,
        /// and that no divisor in the root is.
        /// </summary>
        private static IEnumerable<Entity>? AwayFromAPole(IEnumerable<Entity>? roots, Entity lowest)
        {
            if (roots is null)
                return null;
            var result = new List<Entity>();
            foreach (var root in roots)
            {
                var (bare, already) = root is Providedf(var expression, var condition) ? (expression, condition) : (root, null);
                if (!HasANameOfTheCallers(bare))
                {
                    result.Add(root);
                    continue;
                }
                var notZero = new List<Entity>();
                NotZero(lowest, notZero);
                foreach (var node in bare.Nodes)
                    if (node is Divf(_, var divisor))
                        NotZero(divisor, notZero);
                if (notZero.Count == 0)
                {
                    result.Add(root);
                    continue;
                }
                var where = notZero.Distinct().Aggregate((left, right) => left & right).InnerSimplified;
                var decided = where as Entity.Boolean ?? where.Evaled as Entity.Boolean;
                if (decided == Entity.Boolean.True)
                    result.Add(root);
                else if (decided != Entity.Boolean.False)
                    result.Add(already is null ? bare.Provided(where) : bare.Provided(already & where));
            }
            return result;

            static bool HasANameOfTheCallers(Entity value)
                => value.Vars.Any(name => SolutionParameters.Current?.SetOf(name) is null);

            // That value is not 0, as the conditions for it: a quotient is 0 where its dividend is and has none where its
            // divisor is, a product is 0 where a factor is, a power to a positive exponent where its base is and one to a
            // negative exponent has none there, and a number is never 0 where it is not 0 already.
            static void NotZero(Entity value, List<Entity> conditions)
            {
                value = value.InnerSimplified;
                switch (value)
                {
                    case var _ when !HasANameOfTheCallers(value):
                        return;
                    case Divf(var dividend, var divisor):
                        NotZero(dividend, conditions);
                        NotZero(divisor, conditions);
                        return;
                    case Mulf(var left, var right):
                        NotZero(left, conditions);
                        NotZero(right, conditions);
                        return;
                    case Powf(var @base, var exponent) when exponent.Evaled is Real { IsZero: false, IsFinite: true }:
                        NotZero(@base, conditions);
                        return;
                    default:
                        conditions.Add(!value.EqualTo(Integer.Zero));
                        return;
                }
            }
        }

        /// <summary>Finds all terms of a polynomial</summary>
        /// <param name="terms">The terms of the sum.</param>
        /// <param name="subtree">The variable the polynomial is in.</param>
        /// <param name="aPositiveVariable">Whether the caller reads the terms only where the
        /// variable is positive: see <see cref="ParseMonomial{T, TPrimitive}"/>.</param>
        /// <returns><see langword="null"/> if polynomial is bad</returns>
        internal static Dictionary<T, Entity>? GatherMonomialInformation<T, TPrimitive>(IEnumerable<Entity> terms, Variable subtree, bool aPositiveVariable = false)
            where TPrimitive : TreeAnalyzer.IPrimitive<T>, new()
            where T : notnull
        {
            var monomialsByPower = new Dictionary<T, Entity>();
            // here we fill the dictionary with information about monomials' coefficiants
            foreach (var child in terms)
                if (ParseMonomial<T, TPrimitive>(subtree, child, aPositiveVariable) is var (free, q))
                    monomialsByPower[q.Value] =
                        monomialsByPower.TryGetValue(q.Value, out var power) ? power + free : free;
                else return null;
            return monomialsByPower;
        }
        /// <summary>Finds all terms of a polynomial</summary>
        internal static (Dictionary<T, Entity> poly, Entity rem) GatherMonomialInformationAllowingBad<T, TPrimitive>(IEnumerable<Entity> terms, Variable subtree)
            where TPrimitive : TreeAnalyzer.IPrimitive<T>, new()
            where T : notnull
        {
            var monomialsByPower = new Dictionary<T, Entity>();
            Entity rem = 0;
            // here we fill the dictionary with information about monomials' coefficiants
            foreach (var child in terms)
                if (ParseMonomial<T, TPrimitive>(subtree, child) is var (free, q))
                    monomialsByPower[q.Value] =
                        monomialsByPower.TryGetValue(q.Value, out var power) ? power + free : free;
                else
                    rem += child;
            return (monomialsByPower, rem);
        }


        /// <summary>Whether a factor is a number greater than zero, which a power of a product
        /// that is not whole may take out of it.</summary>
        private static bool IsAPositiveNumber(Entity factor) =>
            !factor.Vars.Any() && factor.Evaled is Real { IsPositive: true };

        /// <summary>Whether a monomial's power, integer, rational or decimal, is one.</summary>
        private static bool IsOne<T>(T power) => power switch
        {
            EInteger whole => whole.Equals(EInteger.One),
            ERational rational => rational.Equals(ERational.One),
            EDecimal decimalPower => decimalPower.CompareTo(EDecimal.One) == 0,
            _ => false,
        };

        /// <summary>
        /// A term read as a coefficient free of <paramref name="aVar"/> times a power of it, or
        /// <see langword="null"/> where it is not one.
        /// </summary>
        /// <remarks>
        /// A power of a product that is not whole is the product of the powers only where the
        /// factor taken out is positive: <c>(b x)^(5/2)</c> is <c>b^(5/2) x^(5/2)</c> for
        /// <c>b &gt; 0</c> or <c>x &gt; 0</c>, and its negative at <c>b &lt; 0</c>, <c>x &lt; 0</c>,
        /// where <c>b x</c> is positive and each of the two roots is imaginary. Read so, the long
        /// division made <c>b^(5/2) x^(5/2) + b^(5/2) x^(3/2)</c> of <c>(b x)^(5/2) (x + 1)/x</c>, and
        /// the integrator answered Rubi's <c>(b sec(x))^(5/2) tan(x)^3</c> wrongly wherever
        /// <c>b sec(x) &gt; 0</c> with <c>b &lt; 0</c>; a negative number likewise, and
        /// <c>sqrt(-x) (x + 1)/x</c> was simplified to <c>i (sqrt(x) + x^(-1/2))</c>, its negative
        /// for every <c>x &lt; 0</c>. A positive number comes out, and any factor where
        /// <paramref name="aPositiveVariable"/> says the variable is positive, as the limits at
        /// <c>+oo</c> read it.
        /// https://github.com/asc-community/AngouriMath/issues/233
        /// </remarks>
        internal static (Entity FreeMono, TPrimitive Power)? ParseMonomial<T, TPrimitive>(Variable aVar, Entity expr, bool aPositiveVariable = false)
            where TPrimitive : TreeAnalyzer.IPrimitive<T>, new()
        {
            var power = new TPrimitive();
            if (!expr.ContainsNode(aVar))
                return (expr, power);

            Entity freeMono = 1; // a * b
            foreach (var mp in Mulf.LinearChildren(expr))
                if (!mp.ContainsNode(aVar))
                    freeMono *= mp;
                else if (mp is Powf(var @base, var pow_num))
                {
                    // x ^ a or x ^ i is bad
                    if (pow_num.Evaled is not Real value)
                        return null;
                    // Nor is an exponent the variable is in whose value only rounding made a number:
                    // e^(x (1 - erf(20))) was read as e^0, and e^(x (1 - erf(20))) > 2 was { }.
                    // https://github.com/asc-community/AngouriMath/issues/3097
                    // Nor is any other it made 0: x^(1 - erf(20)) was simplified to 1, as x^0.
                    // https://github.com/asc-community/AngouriMath/issues/3102
                    // Nor a whole number: t^erf(20) was simplified to t.
                    // https://github.com/asc-community/AngouriMath/issues/3229
                    if (Entity.RestsOnARounding(pow_num) || !pow_num.ContainsNode(aVar) && Entity.IsZeroOnlyByRounding(pow_num))
                        return null;
                    // x ^ 0.3 is bad
                    if (!power.AllowFloat && value is not Integer)
                        return null;
                    if (mp == aVar)
                        power.Add(value);
                    // (x^q)^v is x^(q v) for a whole v, and for a fractional v only where x^q
                    // is not negative: (x^2)^(3/2) is |x|^3, and read as x^3 it let the long
                    // division make u^2 of (u^2)^(3/2)/u, whereupon (sin(x)^2)^(3/2) under
                    // u = cos(x) was integrated as sin(x)^3, wrong on every other half-turn.
                    // Any q but one is refused, an odd one too: (u^3)^(3/2)/u is not u^(7/2)
                    // at u = -1, where the first is i and the second -i, and Simplify does not
                    // change a value off the real line either (#752).
                    // https://github.com/asc-community/AngouriMath/issues/1387
                    else if (ParseMonomial<T, TPrimitive>(aVar, @base, aPositiveVariable) is var (tmpFree, q))
                    {
                        if (value is not Integer && !IsOne(q.Value))
                            return null;
                        if (value is not Integer && !aPositiveVariable && !IsAPositiveNumber(tmpFree))
                            return null;
                        freeMono *= MathS.Pow(tmpFree, value);
                        power.AddMp(q.Value, value);
                    }
                    else return null;
                }
                else if (mp == aVar)
                    power.Add(1);
                // a ^ x, (a + x) etc. are bad
                else if (mp.ContainsNode(aVar))
                    return null;
                else freeMono *= mp;
            // TODO: do we need to simplify freeMono?
            return (freeMono, power);
        }
    }
}