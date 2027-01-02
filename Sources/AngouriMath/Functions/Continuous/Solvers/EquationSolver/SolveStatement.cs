//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Extensions;
using AngouriMath.Functions;
using PeterO.Numbers;
using AngouriMath.Functions.Continuous.Solvers.SetSolver;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Functions.Algebra.AnalyticalSolving
{
    internal static class StatementSolver
    {
        private static Entity Minus(Entity left, Entity right)
        {
            // Not a side whose 0 only rounding made: x (1 - erf(20)) > 2 was -2 > 0.
            // https://github.com/asc-community/AngouriMath/issues/3097
            // For v3, which removes the rounding, to take out:
            // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
            if (left.Evaled == 0 && !Entity.RestsOnARounding(left))
                return -right;
            if (right.Evaled == 0 && !Entity.RestsOnARounding(right))
                return left;
            return left - right;
        }

        /// <summary>
        /// <paramref name="roots"/> with those that a count of the roots of a polynomial shows to be missing. The equation is
        /// left unsolved where there are some and they are not found. See <see cref="NumericalSolving.CountedRoots"/>.
        /// </summary>
        internal static Set WithTheRootsThatWereMissed(Set roots, Entity equation, Variable x)
            => roots is FiniteSet finite ? NumericalSolving.CountedRoots.Completed(finite, equation, x) ?? Unsolved(equation, x) : roots;

        /// <summary>
        /// Substitutes each root back into the equation it came from and drops the ones
        /// that do not satisfy it.
        /// </summary>
        /// <remarks>
        /// Several of the rewrites the solvers rely on widen the domain of the equation.
        /// <c>ln(a) + ln(b) = ln(a * b)</c> is the plainest: solving
        /// <c>ln(x) + ln(x+1) = 0</c> goes through <c>x^2 + x - 1 = 0</c> and hands back
        /// both of its roots, but at -1.618... the original is 2*pi*i, not 0. The
        /// individual rewrites cannot always carry a condition that survives the chain of
        /// substitutions that follows, so the answers are checked once, here, against the
        /// equation as the caller wrote it.
        /// <para>
        /// A root with only exact numbers in it that the check keeps, and that an interval enclosing
        /// its residual shows is none, leaves the equation unsolved; see
        /// <see cref="RootVerdict.ShownNotARoot"/>.
        /// </para>
        /// </remarks>
        internal static Set WithoutSpuriousRoots(Set roots, Entity equation, Variable x)
        {
            if (roots is not FiniteSet finite)
                return roots;
            // No root at all is a claim too, and a polynomial of degree one or more has one. A coefficient
            // that downcasting took for zero takes the degree with it, or the formula's branch: with
            // (1 + sqrt(2))^n = P + Q sqrt(2), (P - Q sqrt(2)) x - 1 at n = 200 and x^3 + (P - Q sqrt(2)) x - 1
            // at n = 60 were answered { }.
            // https://github.com/asc-community/AngouriMath/issues/2448
            if (finite.Count == 0)
                return HasADegreeTakenForZero(equation, x) ? Unsolved(equation, x) : roots;
            using var sharing = Numerics.PreciseEvaluation.SharingPowers();
            List<Entity>? survivors = null;
            List<Entity>? poles = null;
            var (failed, failedARealCandidate) = (false, false);
            var index = 0;
            var overTheReals = MathS.Settings.Codomain.Value == Core.Domain.Real;
            List<Entity>? realDomain = null;
            foreach (var written in finite)
            {
                // A family is its members where the equation has a value: sin(2x)/csc(2x) = 0 was
                // answered pi/2 + pi n, each a pole of csc(2x), whichever route found it, and a family
                // is judged below by one member, which can be a pole when the rest are roots.
                // https://github.com/asc-community/AngouriMath/issues/2852
                IReadOnlyList<Entity> pieces = written.Vars.Any()
                    ? SolutionParameters.AwayFromPoles(written, poles ??= AnalyticalEquationSolver.PolesOf(equation, x),
                        member => equation.Substitute(x, member).Evaled is Number.Complex { IsFinite: false }
                            ? null : AnalyticalEquationSolver.WhereItHasAValue(equation, x, member), equation, x)
                    // A number that is a root of a factor is one of the equation where that has a value: 0 is a pole of
                    // x ((x + a) / (a x)) = 1 for every a, and is read by a check on numbers in an equation without names.
                    : equation.Vars.Any(name => name != x)
                        ? AnalyticalEquationSolver.WhereItHasAValue(equation, x, written) is { } defined ? new[] { defined } : System.Array.Empty<Entity>()
                        : new[] { written };
                // Over the reals a family is its real members: sin(x^2) = 3/2 was answered
                // sqrt(arcsin(3/2) + 2 pi n), and cos(x^2) = -1/2 sqrt(-2 pi/3 + 2 pi n) at n < 1.
                // https://github.com/asc-community/AngouriMath/issues/2811
                // And sgn(x) = i was answered i r for r > 0, none of whose members is real.
                // https://github.com/asc-community/AngouriMath/issues/2843
                IReadOnlyList<Entity> members = overTheReals
                    ? pieces.SelectMany(piece => piece.Vars.Any() ? SolutionParameters.WhereReal(piece) : new[] { piece }).ToList()
                    : pieces;
                if (members.Count != 1 || !ReferenceEquals(members[0], written))
                    survivors ??= finite.Take(index).ToList();
                foreach (var root in members)
                    switch (overTheReals && IsShownOffTheRealDomain(equation, x, root, ref realDomain) ? RootVerdict.Spurious : Verdict(equation, x, root))
                    {
                        case RootVerdict.ShownNotARoot:
                            return Unsolved(equation, x);
                        case RootVerdict.Spurious:
                            survivors ??= finite.Take(index).ToList();
                            failed = true;
                            failedARealCandidate |= IsARealNumber(root);
                            break;
                        default:
                            survivors?.Add(root);
                            break;
                    }
                index++;
            }
            if ((survivors?.Count ?? finite.Count) > 1 && !HasAnotherName(equation, x)
                && WithoutNumbersBesideARoot(survivors ?? (IReadOnlyCollection<Entity>)finite, equation, x) is { } apart)
                survivors = apart;
            if (survivors is null)
                return roots;
            // An equation that is a polynomial as written has no root a rewrite could have added, so a
            // candidate that fails it is the solver's number, not a spurious root, and the roots that
            // pass are not known to be all of them. Where every candidate fails, the empty set left
            // would claim there is no root, which a polynomial of degree one or more always has over
            // the complex numbers: (x + 1)^3 = 2 was { } while Cardano's C was 0 for a shifted cube,
            // and 31x^4 - 62x^3 + 33x^2 - 2x - 1 = 0 while a biquadratic quartic was shifted by
            // -b a / 4. And where some pass, they are an answer with roots missing: a degree-twelve
            // polynomial with roots near 1e-12 had eleven numerical candidates fail and was answered
            // with the twelfth alone. Left unsolved, which says only that the roots were not found.
            // A family written as its values is no candidate that fails: e^(ln(x)) = 1, read as x = 1, is { 1 }.
            // https://github.com/asc-community/AngouriMath/issues/3104
            if (failed && IsAPolynomialWithARoot(equation, x) || failedARealCandidate && IsARealPolynomial(equation, x))
                return Unsolved(equation, x);
            return survivors.ToSet();
        }

        /// <summary>Whether <paramref name="equation"/> has a name in it other than <paramref name="x"/>. Every solve asks it, so it allocates nothing.</summary>
        private static bool HasAnotherName(Entity equation, Variable x)
        {
            var names = equation.Vars;
            for (var i = 0; i < names.Count; i++)
                if (names[i] != x)
                    return true;
            return false;
        }

        /// <summary>
        /// <paramref name="roots"/>, of an equation with no other name in it, without the decimals that are none and lie beside one that is; <see langword="null"/>
        /// where there is no such decimal.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Raising a radical to a power adds the roots of the equation with another branch of it, and where the other terms are
        /// large those are near true ones: <c>sqrt(x + 1) - x^5 = 3 - 8^5</c> has the root 8, and 7.9997070121746799... has
        /// <c>-sqrt(x + 1)</c> for the radical. It leaves 6 beside terms of 32768, under <see cref="RelativeResidualTolerance"/>.
        /// </para>
        /// <para>
        /// What a number leaves does not say how far a root is from it, nor do its digits: a root the search gives to 14 digits
        /// can be right to 7, and one worked out by a formula that cancels to 24 of a hundred. So a number is dropped only for
        /// another in the answer, which is the root it is beside, and the answer keeps a number for each solution it had one for.
        /// One that is no root and has none beside it in the answer is kept.
        /// </para>
        /// </remarks>
        private static List<Entity>? WithoutNumbersBesideARoot(IReadOnlyCollection<Entity> roots, Entity equation, Variable x)
        {
            // Nothing is added to the roots of a polynomial, and two of them can be as near as one likes.
            if (roots.All(IsExact) || IsPolynomialArithmetic(equation, x))
                return null;
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            if (context.Precision.IsZero || !context.Precision.CanFitInInt32())
                return null;
            var written = roots.ToList();
            var numbers = written.Select(static root => root.Vars.Any() ? null : root.Evaled as Complex is { IsFinite: true } number ? number : null).ToList();
            var near = numbers.Select(static number => number is null ? default
                : (Re: number.RealPart.EDecimal.ToDouble(), Im: number.ImaginaryPart.EDecimal.ToDouble())).ToList();
            // What each number leaves, read as Verdict read it and with the settings of IsBesideTheRoot.
            var (judged, left) = (new Entity?[written.Count], new Entity?[written.Count]);
            HashSet<int>? dropped = null;
            for (var i = 0; i < written.Count; i++)
                if (numbers[i] is { } number && !IsExact(written[i]))
                    for (var j = 0; j < written.Count; j++)
                        if (j != i && numbers[j] is { } root && AreNear(near[i], near[j])
                            && (judged[i] ??= MoreThanRounding(number)) is Complex { IsZero: false } asJudged && IsBesideTheRoot(number, root, asJudged, ref left[i], ref left[j]))
                        {
                            (dropped ??= new()).Add(i);
                            break;
                        }
            return dropped is null ? null : written.Where((_, index) => !dropped.Contains(index)).ToList();

            // To within a tenth. A number that leaves a hundredth of the terms or less is nearer than that to a root, or
            // the terms cancel there.
            static bool AreNear((double Re, double Im) one, (double Re, double Im) another)
                => System.Math.Max(System.Math.Abs(one.Re - another.Re), System.Math.Abs(one.Im - another.Im))
                   <= System.Math.Max(System.Math.Abs(another.Re), System.Math.Abs(another.Im)) / 10;

            // Whether the equation runs evenly to 0 from the number to the root and has no jump beside the number, which is
            // then none itself, and stands for no other root. The number is moved and the equation is not: its own decimals can be
            // in the formula of the root, and moved with it would leave the same.
            bool IsBesideTheRoot(Complex number, Complex root, Complex asJudged, ref Entity? leftByTheNumber, ref Entity? leftByTheRoot)
            {
                // A value downcasting takes for a rational near it would be read in place of what is left. The exponents are
                // those of the default settings: with none to bound them e^(-10^10) is a number of that many digits, and under
                // 10^-100 the terms of an equation in small numbers are gone.
                using var _ = MathS.Settings.DowncastingEnabled.Set(false);
                using var __ = MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithTheDefaultExponents(context));
                leftByTheNumber ??= At(number);
                leftByTheRoot ??= At(root);
                if (leftByTheNumber is not Complex { IsFinite: true, IsZero: false } residual || leftByTheRoot is not Complex { IsFinite: true } ofTheRoot)
                    return false;
                var size = residual.Abs().EDecimal;
                if (!IsWithin(ofTheRoot, size, 1000000) || !IsWithin(asJudged - residual, size, 10))
                    return false;
                // A tenth of the way there and as far back, a tenth of what is left goes and comes.
                var step = (Complex)((root - number) * Tenth);
                var part = (Complex)(residual * Tenth);
                var aside = step * Complex.ImaginaryOne;
                return Changes(step, -part, 40) && Changes(-step, part, 40) && Changes(aside, Integer.Zero, 4) && Changes(-aside, Integer.Zero, 4);

                bool Changes(Complex by, Complex expected, int parts)
                    => At(number + by) is Complex { IsFinite: true } moved && IsWithin(moved - residual - expected, size, parts);
            }

            Entity At(Complex value) => equation.Substitute(x, value).Evaled;

            // What the number leaves, or 0 where that is under half the working digits beside the largest value in the equation,
            // which can be rounding: see HasARootWithinItsRounding.
            Entity MoreThanRounding(Complex number)
            {
                var substituted = equation.Substitute(x, number);
                if (substituted.Evaled is not Complex { IsFinite: true, IsZero: false } residual)
                    return Integer.Zero;
                var share = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(context.Precision.ToInt32Unchecked() / 2)));
                return residual.Abs().EDecimal.CompareTo(LargestValueIn(substituted).Multiply(share).Multiply(RoundingCushion)) > 0 ? residual : Integer.Zero;
            }

            // Whether value is no more than one of so many parts of size.
            static bool IsWithin(Complex value, EDecimal size, int parts)
                => value.Abs().EDecimal.Multiply(EDecimal.FromInt32(parts)).CompareTo(size) <= 0;
        }

        [ConstantField] private static readonly Rational Tenth = Rational.Create(1, 10);

        /// <summary>
        /// Whether <paramref name="root"/>, a number, is shown to be where <paramref name="equation"/>
        /// has no value over the reals: where a part of its condition over the reals that mentions
        /// <paramref name="x"/> is shown false there. <paramref name="realDomain"/> keeps those parts.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The check every root passes puts it back into the equation over the complex numbers, and a real
        /// root can be one there while the equation has no real value at it: <c>sqrt(x) = sqrt(-2 - x)</c>
        /// is <c>i = i</c> at <c>x = -1</c>, and was answered <c>{ -1 }</c> over the reals, as were
        /// <c>(x - 4)^(1/4) = (4 x - 4)^(1/4)</c> with <c>{ 0 }</c> and <c>sqrt(x) = i</c> with <c>{ -1 }</c>.
        /// <see cref="Entity.DomainConditionIn"/> says where each node has a value over the reals, an even
        /// root a radicand of at least 0 and an odd one below 10 any radicand, as the evaluator takes it.
        /// The logarithm solver asked this of its own arguments, so <c>ln(x) = ln(-2 - x)</c> was already
        /// <c>{ }</c>.
        /// </para>
        /// <para>
        /// Decided by intervals, so a root on the boundary, a radicand that is 0 written with radicals, is
        /// kept. A decimal root is a rounding of the root it stands for, found by Newton's method to as
        /// little as a few digits, so it is dropped only where the condition is shown false a thousandth of
        /// <c>1 + |root|</c> to either side of it too: <c>(4x - 5)^(1/4) = 2 (2x - 5x^2)^(1/4)</c> was answered
        /// with the decimal <c>-0.1301...</c>, where <c>4x - 5</c> is near <c>-5.5</c>. A member of a family is
        /// not judged, since its other members may be in the domain. Parts without <paramref name="x"/> are
        /// the equation's constants and not the root's.
        /// https://github.com/asc-community/AngouriMath/issues/2886
        /// </para>
        /// </remarks>
        private static bool IsShownOffTheRealDomain(Entity equation, Variable x, Entity root, ref List<Entity>? realDomain)
        {
            if (root.Vars.Any())
                return false;
            Entity[] points;
            if (IsExact(root))
                points = new[] { root };
            else if (root is Real { IsFinite: true } @decimal)
            {
                var step = (1 + @decimal.Abs()) / 1000;
                points = new Entity[] { root, (root - step).Evaled, (root + step).Evaled };
            }
            else
                return false;
            realDomain ??= Conjuncts(equation.DomainConditionIn(Core.Domain.Real)).Where(part => part.ContainsNode(x)).ToList();
            var digits = IntervalDigits();
            foreach (var part in realDomain)
                if (points.All(point => IsShownFalse(part.Substitute(x, point))))
                    return true;
            return false;

            static IEnumerable<Entity> Conjuncts(Entity condition)
                => condition is Andf(var left, var right) ? Conjuncts(left).Concat(Conjuncts(right)) : new[] { condition };

            // An order is false of a number whose real part is shown on the wrong side, whether or not it is
            // real, since a number that is not real is in no order: a root that Cardano's formula writes
            // through sqrt(-765072) encloses with an imaginary part that holds 0 without being 0.
            bool IsShownFalse(Entity statement)
                => statement switch
                {
                    Andf(var left, var right) => IsShownFalse(left) || IsShownFalse(right),
                    Orf(var left, var right) => IsShownFalse(left) && IsShownFalse(right),
                    GreaterOrEqualf(var left, var right) => RealPartOf(left - right) is { } re && re.High.Sign < 0,
                    Greaterf(var left, var right) => RealPartOf(left - right) is { } re && re.High.Sign <= 0,
                    LessOrEqualf(var left, var right) => RealPartOf(right - left) is { } re && re.High.Sign < 0,
                    Lessf(var left, var right) => RealPartOf(right - left) is { } re && re.High.Sign <= 0,
                    _ => Numerics.PreciseEvaluation.Of(new Iversonf(statement), digits) is { IsReal: true } holds && holds.Re.IsZero,
                };

            Numerics.PreciseInterval? RealPartOf(Entity value)
                => Numerics.PreciseEvaluation.Of(value, digits) is { IsFinite: true } enclosure ? enclosure.Re : null;
        }

        /// <summary>
        /// Over the reals, <paramref name="roots"/> of <paramref name="equation"/>, as the scope open on this
        /// thread has them, with each member of a family through a whole parameter of the whole numbers that
        /// the equation minted provided where it is real, as <see cref="WhereTheRadicalRootsAreReal"/>
        /// provides a root through the equation's names; and without it where it is real nowhere.
        /// </summary>
        /// <remarks>
        /// The family is bound by an indexed union once solved, and InTheCodomain, which is asked after,
        /// reads the members through the equation's names alone, so a family through one was kept whole:
        /// <c>sin(x) = y</c> was answered <c>arcsin(y) + 2 pi n</c> at every real <c>y</c>,
        /// <c>cos(x^2 + y^2) = y^2</c> <c>sqrt(arccos(y^2) + 2 pi n - y^2)</c> at every whole <c>n</c>, and
        /// <c>sin(x^3 - x) = pi/4</c> with Cardano's roots of a line in <c>n</c>, which are real for
        /// some <c>n</c> only. A family a step of a system mints is left to the system's rows.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// A member can be through a parameter over a part of the reals as well: <c>floor(sin(x)) = 1</c> is
        /// <c>arcsin(1 + t_1) + 2 pi n</c> for <c>0 &lt;= t_1 &lt; 1</c>, real where <c>1 + t_1 &lt;= 1</c>. That parameter
        /// is a real name to the shapes read here, and what holds wherever it ranges is not said.
        /// https://github.com/asc-community/AngouriMath/issues/3095
        /// </remarks>
        internal static Set WhereTheFamiliesAreReal(Set roots, Entity equation, Variable x)
        {
            if (MathS.Settings.Codomain.Value != Core.Domain.Real || roots is not FiniteSet finite
                || EquationSolver.IsSolvingASystem || SolutionParameters.Current is not { } scope)
                return roots;
            // One over a part of the whole numbers was cut where its members are real already, unless a name stands beside it:
            // then only the members the equation has no value at were left out.
            var parameters = finite.SelectMany(root => root.Vars).Distinct()
                .Where(name => name != x && scope.IsOwnWholeParameter(name)
                    && (scope.SetOf(name) is { } over && SolutionParameters.IsAllButAFew(over)
                        || finite.Any(root => root.ContainsNode(name) && root.Vars.Any(other => scope.SetOf(other) is null)))).ToList();
            if (parameters.Count == 0)
                return roots;
            var continua = finite.SelectMany(root => root.Vars).Distinct().Where(name => name != x && scope.IsOwnRealParameter(name)).ToList();
            return WhereTheRadicalRootsAreReal(finite, equation is Equalsf(var left, var right) ? left - right : equation, IntervalDigits(), parameters, continua) ?? roots;
        }

        /// <summary>
        /// <paramref name="root"/> with each name that a conjunct of <paramref name="condition"/> sets equal to a number
        /// replaced by that number: where the condition holds, the two are the same.
        /// </summary>
        private static Entity AtItsPinnedNames(Entity root, Entity condition)
        {
            foreach (var conjunct in ConjunctsOf(condition))
                if (conjunct is Equalsf(var left, var right))
                {
                    if (left is Variable name && !right.Vars.Any() && root.ContainsNode(name))
                        root = root.Substitute(name, right).InnerSimplified;
                    else if (right is Variable other && !left.Vars.Any() && root.ContainsNode(other))
                        root = root.Substitute(other, left).InnerSimplified;
                }
            return root;

            static IEnumerable<Entity> ConjunctsOf(Entity statement)
                => statement is Andf(var left, var right) ? ConjunctsOf(left).Concat(ConjunctsOf(right)) : new[] { statement };
        }

        /// <summary>
        /// Over the reals, each root with a name in it provided where <paramref name="equation"/> has a value over
        /// the reals at it: where each order its condition over the reals sets on <paramref name="x"/>, a radicand
        /// of at least 0 or an argument of an arcsine within [-1, 1], holds at the root.
        /// A root that the order shows false at is dropped.
        /// </summary>
        /// <remarks>
        /// A root that is a number is judged the same way, by <see cref="WithoutSpuriousRoots"/>: over the reals an
        /// equation holds at a real number only where every value in it is real, so <c>sqrt(x) = i</c> has no real
        /// root, though <c>sqrt(-1)</c> is <c>i</c>. https://github.com/asc-community/AngouriMath/issues/2886
        /// A root with a name in it was only checked by putting it back into the equation over the complex numbers,
        /// which a real root passes where the equation's values are not real: <c>x + sqrt(x) = -y^2 + i y</c> was
        /// answered <c>-y^2</c> for every <c>y &gt; 0</c>, <c>sqrt(x) sqrt(x - 1) = y</c> a negative root at
        /// <c>y = -1</c>, and <c>sqrt(x)^2 = y</c> the root <c>y</c> where <c>y &lt; 0</c>; each of those equations
        /// with the number written for the name had no root. The orders are the equation's, put at the root, so
        /// the condition is exact. https://github.com/asc-community/AngouriMath/issues/3010
        /// </remarks>
        internal static Set WhereTheEquationHasARealValue(Set roots, Entity equation, Variable x)
        {
            if (MathS.Settings.Codomain.Value != Core.Domain.Real || roots is not FiniteSet finite
                || EquationSolver.IsSolvingASystem)
                return roots;
            if (equation is Equalsf(var left, var right))
                equation = left - right;
            // A number is a root of an equation with names where their values let it be: -1 is one of sqrt(x - a) (x + 1) = 0
            // for a <= -1. https://github.com/asc-community/AngouriMath/issues/2956
            var hasNames = equation.Vars.Any(name => name != x);
            if (!hasNames && !finite.Any(root => root.Vars.Any()))
                return roots;
            // A logarithm's own orders are left out: log(-2, -2) is 1 over the reals, and where a logarithm to a base
            // that is not positive has a real value is read where it is inverted, not here. The orders of what is around
            // it hold the logarithm itself: sqrt(5 - ln(x)) sets 5 - ln(x) >= 0.
            // https://github.com/asc-community/AngouriMath/issues/2956
            // https://github.com/asc-community/AngouriMath/issues/3107
            var orders = Conjuncts(equation.DomainConditionWithoutLogarithms(Core.Domain.Real, x))
                .Where(part => part.ContainsNode(x) && part.Nodes.Any(node => node is GreaterOrEqualf or Greaterf or LessOrEqualf or Lessf))
                .ToList();
            // To a base that is a positive number the order is the logarithm's own: ln(x) (x - a) = 0 is a provided a > 0. It is
            // read at a root that is not one through the logarithm, which stays one with any other value for it.
            var logarithms = new List<(Entity Order, Entity WithoutIt)>();
            foreach (var logarithm in equation.Nodes.OfType<Logf>().Distinct())
                if (logarithm.ContainsNode(x) && SolutionParameters.IsAPositiveNumberOtherThanOne(logarithm.Base)
                    && !equation.Nodes.Any(node => node is Piecewise && node.ContainsNode(logarithm)))
                    logarithms.Add((logarithm.Antilogarithm > Integer.Zero, equation.Substitute(logarithm, Variable.CreateUnique(equation, "l"))));
            if (orders.Count == 0 && logarithms.Count == 0)
                return roots;
            // An order can hold through a logarithm that is not real: abs(ln(a) / 4) <= 1 does at a = -2. To a base that is a
            // positive number a logarithm is real exactly where its antilogarithm is positive. One in a branch of a piecewise
            // need not be real where another branch is taken.
            // https://github.com/asc-community/AngouriMath/issues/3107
            for (var i = orders.Count - 1; i >= 0; i--)
                foreach (var logarithm in orders[i].Nodes.OfType<Logf>().Distinct().ToList())
                    if (logarithm.ContainsNode(x) && SolutionParameters.IsAPositiveNumberOtherThanOne(logarithm.Base)
                        && !HoldsOnlyWhereItIsReal(orders[i], logarithm) && !equation.Nodes.Any(node => node is Piecewise && node.ContainsNode(logarithm))
                        && (logarithm.Antilogarithm > Integer.Zero) is var positive && !orders.Contains(positive))
                        orders.Add(positive);
            List<Entity>? realDomain = null;
            var changed = false;
            var result = new List<Entity>();
            foreach (var root in finite)
            {
                if (!root.Vars.Any() && !hasNames)
                {
                    result.Add(root);
                    continue;
                }
                var (bare, already) = root is Providedf(var expression, var condition) ? (expression, condition) : (root, null);
                // A number provided a condition on the names is judged as a number is.
                if (!bare.Vars.Any())
                {
                    if (IsShownOffTheRealDomain(equation, x, bare, ref realDomain))
                    {
                        changed = true;
                        continue;
                    }
                    if (!hasNames)
                    {
                        result.Add(root);
                        continue;
                    }
                }
                Entity? added = null;
                var nowhere = false;
                foreach (var order in orders.Concat(logarithms.Where(logarithm => !orders.Contains(logarithm.Order)
                    && IdenticalZero.Of(logarithm.WithoutIt.Substitute(x, bare)) == IdenticalZero.Verdict.Yes).Select(logarithm => logarithm.Order)))
                {
                    var atTheRoot = SolutionParameters.WithLogarithmsOfPowers(order.Substitute(x, bare).Replace(AsItsSquare)).InnerSimplified;
                    if (atTheRoot is Entity.Boolean { Value: var holds })
                    {
                        if (holds)
                            continue;
                        nowhere = true;
                        break;
                    }
                    if (already is not null && HasTheConjunct(already, atTheRoot) || added is not null && HasTheConjunct(added, atTheRoot)
                        || SolutionParameters.IsShownToHoldWhereDefined(atTheRoot)
                        || atTheRoot is Greaterf(var positive, Integer { IsZero: true })
                            && SolutionParameters.IsShownToHoldWhereDefined(SolutionParameters.WithOppositesCancelled(positive) > Integer.Zero))
                        continue;
                    added = added is null ? atTheRoot : added & atTheRoot;
                }
                if (nowhere)
                {
                    changed = true;
                    continue;
                }
                if (added is null)
                {
                    result.Add(root);
                    continue;
                }
                changed = true;
                result.Add(already is null ? bare.Provided(added) : bare.Provided(Conjoined(already, added)));
            }
            return changed ? result.ToSet() : roots;

            // What a root is put into: the square of a square root is what is under it, and a name less itself is 0.
            static Entity AsItsSquare(Entity node) => node switch
            {
                Powf(Powf(var under, Rational { ERational: var half }), Integer(2)) when half.CompareTo(ERational.Create(1, 2)) == 0 => under,
                Powf(Mulf(Integer(-1), Powf(var under, Rational { ERational: var half })), Integer(2)) when half.CompareTo(ERational.Create(1, 2)) == 0 => under,
                Minusf(Variable one, var other) when one == other => Integer.Zero,
                _ => node,
            };

            static IEnumerable<Entity> Conjuncts(Entity condition)
                => condition is Andf(var left, var right) ? Conjuncts(left).Concat(Conjuncts(right)) : new[] { condition };

            // A number that is not real is in no order, so 5 - ln(a) >= 0 holds only where ln(a) is real.
            bool HoldsOnlyWhereItIsReal(Entity order, Logf logarithm)
                => order is GreaterOrEqualf or Greaterf or LessOrEqualf or Lessf
                    && IsRealOnlyWhere(new Minusf(order.DirectChildren[0], order.DirectChildren[1]), logarithm);

            // Whether value, a real number plus a multiple of the logarithm, is real only where the logarithm is.
            bool IsRealOnlyWhere(Entity value, Logf logarithm)
                => value == logarithm || value switch
                {
                    Logf(var @base, var antilogarithm) => SolutionParameters.IsAPositiveNumberOtherThanOne(@base) && IsRealOnlyWhere(antilogarithm, logarithm),
                    Sumf(var one, var other) => IsReal(one) && IsRealOnlyWhere(other, logarithm) || IsReal(other) && IsRealOnlyWhere(one, logarithm),
                    Minusf(var one, var other) => IsReal(one) && IsRealOnlyWhere(other, logarithm) || IsReal(other) && IsRealOnlyWhere(one, logarithm),
                    Mulf(Real { IsZero: false }, var multiple) => IsRealOnlyWhere(multiple, logarithm),
                    Divf(var multiple, Real { IsZero: false }) => IsRealOnlyWhere(multiple, logarithm),
                    _ => false,
                };

            bool IsReal(Entity part) => part.Vars.Any() ? IsRealWhereverDefined(part, x) : part.Evaled is Real;
        }

        /// <summary>
        /// <paramref name="roots"/> without the ones shown not to be real where the codomain is
        /// <see cref="Core.Domain.Real"/>. Asked where an equation is answered to a caller; the
        /// library's own callers that need every root of a polynomial, a partial fraction
        /// decomposition or a sign table, solve without it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The polynomial solver answers every complex root, so over the reals <c>x^3 = 2</c> was
        /// answered with all three cube roots of 2 and <c>x^2 + 1 = 0</c> with <c>{ i, -i }</c>, where
        /// the exponential solver already answers <c>e^x = -1</c> with <c>{ }</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2789
        /// </para>
        /// <para>
        /// Decided by value, and a root is dropped only where an interval enclosing its imaginary
        /// part leaves zero out. A real root can be written through non-real intermediates: each
        /// root of <c>x^3 - 3x + 1</c>, three real ones, goes through <c>sqrt(-2187)</c>, and the
        /// enclosure of its imaginary part holds zero without being zero. Such a root is kept.
        /// </para>
        /// <para>
        /// So is a root whose imaginary part is too small for the digits: <c>sqrt(2) -+ 10^-150 i</c>,
        /// the roots of <c>x^2 - 2 sqrt(2) x + 2 + 10^-300</c>, hold zero in a hundred digits. Where no count
        /// of the real roots checks what is kept, an undecided root is enclosed again in more digits, by
        /// <see cref="IsShownNotRealAsTheDigitsRise"/>.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </para>
        /// <para>
        /// Where the equation is a polynomial with rational coefficients, Sturm's count of its
        /// distinct real roots checks what is left. Where as many roots are shown real, each a
        /// different number, the undecided ones are not real. Otherwise more roots kept than the
        /// count means one of the undecided ones is not real: they are enclosed to more digits, and where that does not
        /// settle it the equation is left unsolved, since answering would either include a root that
        /// is not real or drop one that is. Fewer than the count means the roots found were not all
        /// of them, and it is left unsolved too. Over the complex numbers
        /// <see cref="IsAPolynomialWithARoot"/> catches that, and it cannot over the reals, where a
        /// polynomial need not have a root.
        /// </para>
        /// </remarks>
        internal static Set InTheCodomain(Set roots, Entity equation, Variable x)
        {
            if (MathS.Settings.Codomain.Value != Core.Domain.Real || roots is not FiniteSet finite)
                return roots;
            var digits = IntervalDigits();
            if (WhereTheRadicalRootsAreReal(finite, equation, digits) is { } conditioned)
                roots = finite = conditioned;
            var kept = new List<Entity>();
            var real = new List<Numerics.PreciseInterval>();
            List<Entity>? undecided = null;
            foreach (var root in finite)
                switch (Enclosed(root, digits))
                {
                    case { } enclosure when enclosure.Im.Mignitude.Sign > 0:
                        break;
                    case { } enclosure when enclosure.IsReal:
                        kept.Add(root);
                        real.Add(enclosure.Re);
                        break;
                    case null when IsShownNotRealOnEachSideOfTheCuts(root, digits):
                        break;
                    default:
                        kept.Add(root);
                        (undecided ??= new()).Add(root);
                        break;
                }
            var count = DistinctRealRootCount(equation, x);
            // Without a count to check against, an undecided root, whose interval holds 0 in its imaginary
            // part or which had none, is enclosed again in as many more digits as its numbers are written
            // with, where a root with an imaginary part of 1e-150 is told from the axis; a real root still
            // holds 0 there, and is kept.
            if (undecided is not null && count is null)
                foreach (var root in undecided)
                    if (IsShownNotRealAsTheDigitsRise(root))
                        kept.Remove(root);
            if (undecided is not null && count is { } most)
            {
                // The real roots shown real, each a different number, are all of them: the rest are not real.
                if (real.Count == most && AreApart(real))
                    kept.RemoveAll(undecided.Contains);
                else if (kept.Count > most)
                {
                    foreach (var root in undecided)
                        if (Enclosed(root, digits + MostMoreDigits) is { } finer && finer.Im.Mignitude.Sign > 0)
                            kept.Remove(root);
                    if (kept.Count > most)
                        return Unsolved(equation, x);
                }
            }
            if (count is { } least && kept.Count < least)
                return Unsolved(equation, x);
            return kept.Count == finite.Count ? roots : kept.ToSet();

            static Numerics.PreciseComplexInterval? Enclosed(Entity root, int digits)
                => root switch
                {
                    Integer value => new(Numerics.PreciseInterval.Exactly(EDecimal.FromEInteger(value.EInteger)), Numerics.PreciseInterval.Exactly(EDecimal.Zero)),
                    _ when root.Vars.Any() => null,
                    _ => Numerics.PreciseEvaluation.Of(root, digits) is { IsFinite: true } enclosure ? enclosure : null,
                };

            // A root with no interval, where an argument of a logarithm or a power is enclosed across
            // the negative real axis, is not real where it is shown not real on each side of each: in as
            // many digits again where the first digits do not show it, since a root of a quartic with an
            // imaginary part of 1e-40 is not told from the axis in 100.
            // https://github.com/asc-community/AngouriMath/issues/2891
            static bool IsShownNotRealOnEachSideOfTheCuts(Entity root, int digits)
                => root is not Integer && !root.Vars.Any()
                    && (IsShownNotRealIn(root, digits) || IsShownNotRealIn(root, 2 * digits));

            static bool IsShownNotRealIn(Entity root, int digits)
                => Numerics.PreciseEvaluation.OnEachSideOfTheCuts(root, digits, MostSidesOfTheCuts) is { } values
                    && values.All(value => value.Im.Mignitude.Sign > 0);

            static bool AreApart(List<Numerics.PreciseInterval> values)
            {
                for (var i = 0; i < values.Count; i++)
                    for (var j = i + 1; j < values.Count; j++)
                        if (values[i].High.CompareTo(values[j].Low) >= 0 && values[j].High.CompareTo(values[i].Low) >= 0)
                            return false;
                return true;
            }
        }

        /// <summary>
        /// Over the reals, each root with a name in it that is <c>s + c v ^ (k/q)</c>, for a number
        /// <c>c</c>, a rational <c>k/q</c> that is not whole, and <c>s</c> and <c>v</c> real wherever
        /// they are defined, provided where it is real, and left out where it is real only where another
        /// root equals it. <see langword="null"/> where no root is of that shape.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The numbers are dropped by value below, and a root with a name in it was kept whole: over the
        /// reals <c>x^3 = b</c> was answered with the two cube roots of <c>b</c> that a primitive cube
        /// root of unity multiplies, which are real at no <c>b</c> other than 0, and <c>x^2 = b</c> with
        /// <c>{ sqrt(b), -sqrt(b) }</c>, which are not real where <c>b</c> is negative.
        /// https://github.com/asc-community/AngouriMath/issues/2965
        /// </para>
        /// <para>
        /// Where <c>v</c> is positive, <c>v ^ (k/q)</c> is positive, and the root is real exactly where
        /// <c>c</c> is. Where <c>v</c> is negative, the evaluator takes <c>v ^ (k/q)</c> as
        /// <c>|v| ^ (k/q)</c> times <c>(-1) ^ k</c> where the denominator is odd and below ten, the real
        /// root, (-8)^(1/3) being -2, and times <c>e ^ (i pi k/q)</c> otherwise; the root is real exactly
        /// where <c>c</c> times that is. Where <c>v</c> is 0 and <c>k</c> positive the root is <c>s</c>.
        /// Only a number shown off the real line by its enclosure rules a sign out, so a root is never
        /// dropped where it may be real. A root real only where <c>v</c> is 0 is dropped where another
        /// with the same <c>s</c> and power is real there as well, being equal to it: of the four roots
        /// of <c>x^4 = b</c>, <c>b^(1/4)</c> and <c>-b^(1/4)</c> remain, provided <c>b &gt;= 0</c>.
        /// A root with a name that is not in <paramref name="equation"/>, the parameter of a family, is
        /// left to the family's own conditions. A root that has conditions already keeps them, and gains
        /// these: <c>x^(2/3) = b</c> is <c>b^(3/2)</c> where <c>arg(b)</c> is within <c>2/3 pi</c> of 0, and a
        /// root of <c>a x^4 + x + 1</c> where <c>a</c> is not 0.
        /// </para>
        /// <para>
        /// A root through a power of something that may itself be off the real line can be real by way of
        /// numbers that are not. Cardano's are, with three real roots, and <see cref="CardanoRoot"/> says
        /// where they are real. So a square root of one of them is real where that root is and is not
        /// negative, as for <c>x^6 + x^2 + b</c>. Ferrari's roots <c>s -+ sqrt(y)/2 -+ sqrt(z)/2</c>, with
        /// <c>y</c> a root of the resolvent cubic, are real where <c>y</c> is positive exactly where
        /// <c>z &gt;= 0</c>; where <c>y</c> is not shown real and positive, a root can still be real through
        /// numbers that are not, and it is kept. https://github.com/asc-community/AngouriMath/issues/2969
        /// </para>
        /// </remarks>
        private static FiniteSet? WhereTheRadicalRootsAreReal(FiniteSet roots, Entity equation, int digits, IReadOnlyCollection<Variable>? parameters = null, IReadOnlyCollection<Variable>? continua = null)
        {
            if (!roots.Any(root => root.Vars.Any()))
                return null;
            var members = roots.ToList();
            var overAContinuum = members.Select(root => continua is not null && root.Vars.Any(continua.Contains)).ToList();
            // One condition for the conditions inside conditions a replacement and its inversion each gave.
            for (var i = 0; i < members.Count; i++)
                while (overAContinuum[i] && members[i] is Providedf(Providedf(var expression, var inner), var outer))
                    members[i] = expression.Provided(Conjoined(inner, outer));
            // A parameter a family minted is read with the family, by WhereTheFamiliesAreReal, which names it.
            var symbols = parameters is null ? equation.Vars.ToList() : equation.Vars.Concat(parameters).Concat(continua ?? Enumerable.Empty<Variable>()).ToList();
            // A root that has a condition already, as a quartic's with a name for its leading coefficient has
            // that it is not 0, is weighed without it, and keeps it.
            // A root provided a name equal to a number is that root at the number, wherever it is in the set, and is read
            // there: sin(x^2 - 2x) = y + i y has 1 -+ sqrt(1 + arcsin(y + i y) + 2 pi n) provided y = 0, read at y = 0
            // as the square roots of 1 + 2 pi n, not real at n < 0. https://github.com/asc-community/AngouriMath/issues/3010
            var bare = members.Select(root => root is Providedf(var expression, var condition) ? AtItsPinnedNames(expression, condition) : root).ToList();
            // arcsin(t_1) with t_1 in [0, 1) is real at each of them, and is read as a real name.
            var written = new Dictionary<Variable, Entity>();
            if (continua is { Count: > 0 })
                for (var i = 0; i < bare.Count; i++)
                    if (overAContinuum[i])
                        bare[i] = bare[i].Replace(node =>
                        {
                            if (!(node is Arcsinf(var u) ? u.Vars.Any(continua.Contains) && SolutionParameters.IsShownWithinOne(u)
                                : node is Arccosf(var v) && v.Vars.Any(continua.Contains) && SolutionParameters.IsShownWithinOne(v)))
                                return node;
                            var name = written.FirstOrDefault(pair => pair.Value == node).Key;
                            if (name is null)
                            {
                                name = Variable.CreateUnique(new FiniteSet(symbols.Concat(members.SelectMany(root => root.Vars))), "u");
                                written[name] = node;
                                symbols.Add(name);
                            }
                            return name;
                        }).InnerSimplified is var simplified and not Providedf ? simplified : bare[i];
            var radicals = bare.Select(root => root.Vars.All(symbols.Contains) ? RadicalRoot.Of(root, digits) : null).ToList();
            var changed = false;
            var result = new List<Entity>();
            Entity Within(int i, Entity condition)
            {
                if (overAContinuum[i])
                {
                    foreach (var pair in written)
                        condition = condition.Substitute(pair.Key, pair.Value);
                    if (WhatIsNotShownToHold(condition) is not { } rest)
                        return members[i];
                    condition = rest;
                }
                return members[i] is Providedf(var expression, var already)
                    ? HasTheConjunct(already, condition) ? members[i] : expression.Provided(Conjoined(already, condition))
                    : members[i].Provided(condition);
            }
            // -1 <= 1 + t_1 holds at every t_1 from 0 up to 1.
            static Entity? WhatIsNotShownToHold(Entity condition)
                => condition is Andf(var left, var right)
                    ? (WhatIsNotShownToHold(left), WhatIsNotShownToHold(right)) switch
                    {
                        ({ } first, { } second) => first & second,
                        var (first, second) => first ?? second,
                    }
                    : SolutionParameters.IsShownToHoldWhereDefined(condition) ? null : condition;
            for (var i = 0; i < members.Count; i++)
            {
                // Read with its family's parameters, a root without one is left to InTheCodomain.
                if (parameters is not null && !bare[i].Vars.Any(parameters.Contains))
                {
                    result.Add(members[i]);
                    continue;
                }
                if (radicals[i] is not { } radical)
                {
                    // A member s + c f(u) of a family, f an arcsine, an arccosine or a logarithm, is real where f(u)
                    // is, and so are its quotient by and its product with a factor real wherever defined, the product
                    // where that factor is 0 as well: sin(x) = y is answered arcsin(y) + 2 pi n, real where
                    // -1 <= y <= 1, and cos(x / y - 1) = y^2 (arccos(y^2) + 2 pi n + 1) y.
                    // https://github.com/asc-community/AngouriMath/issues/3010
                    if (parameters is not null && bare[i].Vars.All(symbols.Contains)
                        && (WhereItsOneFunctionIsReal(bare[i]) ?? WhereRealThroughAFactor(bare[i], digits)) is { } whereItsFunctionIsReal)
                    {
                        changed = true;
                        if (whereItsFunctionIsReal is not Entity.Boolean { Value: false })
                            result.Add(whereItsFunctionIsReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereItsFunctionIsReal));
                        continue;
                    }
                    if (bare[i].Vars.All(symbols.Contains)
                        && CardanoRoot.WhereReal(bare[i]) is { } whereReal)
                    {
                        changed = true;
                        if (whereReal is not Entity.Boolean { Value: false })
                            result.Add(whereReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereReal));
                        continue;
                    }
                    if (bare[i].Vars.All(symbols.Contains)
                        && LogarithmRoot.WhereReal(bare[i], digits, exactly: false) is { } whereTheLogarithmIsReal)
                    {
                        changed = true;
                        if (whereTheLogarithmIsReal is not Entity.Boolean { Value: false })
                            result.Add(whereTheLogarithmIsReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereTheLogarithmIsReal));
                        continue;
                    }
                    if (bare[i].Vars.All(symbols.Contains)
                        && ImaginaryRoot.Of(bare[i]) is var (realPart, imaginaryPart))
                    {
                        changed = true;
                        // A member of a family is kept as it was written, where its imaginary part is 0, and not as
                        // its real part, which can come out in decimals.
                        if (parameters is not null)
                        {
                            // The member's own condition says where it is defined, and the part's is that one.
                            var part = imaginaryPart;
                            while (part is Providedf(var expression, _))
                                part = expression;
                            var whereItIsReal = part.EqualTo(Integer.Zero).InnerSimplified;
                            var decided = whereItIsReal as Entity.Boolean ?? whereItIsReal.Evaled as Entity.Boolean ?? whereItIsReal;
                            if (decided is not Entity.Boolean { Value: false })
                                result.Add(decided is Entity.Boolean { Value: true } ? members[i] : Within(i, decided));
                            continue;
                        }
                        // Equal to its real part where its imaginary part is 0, and answered as that.
                        var equality = imaginaryPart.EqualTo(Integer.Zero).InnerSimplified;
                        var whereZero = equality as Entity.Boolean ?? equality.Evaled as Entity.Boolean ?? equality;
                        // Of r + i m and r - i m, both r where m = 0, one is answered.
                        var conjugate = (-imaginaryPart).InnerSimplified.EqualTo(Integer.Zero).InnerSimplified;
                        if (whereZero is not Entity.Boolean { Value: false }
                            && !(members[i] is not Providedf && result.Contains(realPart.Provided(conjugate))))
                        {
                            var condition = members[i] is Providedf(_, var already) ? already & whereZero : whereZero;
                            result.Add(whereZero is Entity.Boolean { Value: true } && members[i] is not Providedf ? realPart : realPart.Provided(condition));
                        }
                        continue;
                    }
                    // Through a whole power v^n of something that is not real wherever defined, as sqrt(x) = ln(a)
                    // is answered with ln(a)^2, real exactly where its imaginary part is 0, at each positive a and
                    // at a = -1, where it is -pi^2; or through an arcsine, not real where |a| > 1.
                    if (bare[i].Vars.All(symbols.Contains)
                        && bare[i].Nodes.Any(node => node is Powf { Exponent: Integer } power
                            && !RadicalRoot.IsRealWhereDefined(power.Base) && !ByValue.IsAWholePowerOfARealRoot(power)
                            // e^v answering ln(x) = v carries where it is real, Im(v) = 0 or pi, already.
                            || node is Arcsinf or Arccosf or Arcsecantf or Arccosecantf
                                && !(bare[i] is Powf { Base: var @base } && RadicalRoot.IsAPositiveNumber(@base)))
                        && ByValue.WhereReal(bare[i]) is { } whereItsValueIsReal)
                    {
                        changed = true;
                        if (whereItsValueIsReal is not Entity.Boolean { Value: false })
                            result.Add(whereItsValueIsReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereItsValueIsReal));
                        continue;
                    }
                    // A quotient by something real wherever defined, or a product with it, is real where the rest
                    // is, or where that factor is 0: ln(y) / y answering e^(x y) = y is not real where y < 0, and was
                    // kept there whole. https://github.com/asc-community/AngouriMath/issues/2908
                    if (bare[i].Vars.All(symbols.Contains) && WhereRealThroughAFactor(bare[i], digits) is { } whereTheRestIsReal)
                    {
                        changed = true;
                        if (whereTheRestIsReal is not Entity.Boolean { Value: false })
                            result.Add(whereTheRestIsReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereTheRestIsReal));
                        continue;
                    }
                    // s + c ln(w) with c i real, real where |w| = 1, as sin(x) + cos(x) = y^2 - 1 is answered; and
                    // (a L + b) / (c L + d), real where L is, as cosh(x / (x + 1)) = y + 1 is.
                    // https://github.com/asc-community/AngouriMath/issues/3010
                    if (bare[i].Vars.All(symbols.Contains)
                        && (UnitLogarithmRoot.WhereReal(bare[i], digits) ?? FractionalLinearRoot.WhereReal(bare[i], digits)) is { } whereItsModulusOrInnerDecides)
                    {
                        changed = true;
                        if (whereItsModulusOrInnerDecides is not Entity.Boolean { Value: false })
                            result.Add(whereItsModulusOrInnerDecides is Entity.Boolean { Value: true } ? members[i] : Within(i, whereItsModulusOrInnerDecides));
                        continue;
                    }
                    // A sine, cosine or power of r + i m, read last: arcsin(x) = -y^2 + i y is answered sin(-y^2 + i y),
                    // real where y = 0 or cos(-y^2) = 0. https://github.com/asc-community/AngouriMath/issues/3010
                    if (bare[i].Vars.All(symbols.Contains) && bare[i] is Sinf or Cosf or Powf
                        && WhereItsImaginaryPartIsZero(bare[i], digits) is { } whereTheFunctionIsReal)
                    {
                        changed = true;
                        if (whereTheFunctionIsReal is not Entity.Boolean { Value: false })
                            result.Add(whereTheFunctionIsReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereTheFunctionIsReal));
                        continue;
                    }
                    // One or two parts that need not be real, each of something real or of the other, as the
                    // linear and polynomial solvers answer x ln(b) = c with c / ln(b), e^(x sqrt(b)) = c with
                    // ln(c) / sqrt(b) and x^2 = b^c with sqrt(b^c): real where the imaginary part is 0, as the inversion
                    // provides its roots through a logarithm.
                    // https://github.com/asc-community/AngouriMath/issues/2956
                    if (parameters is null && bare[i].Vars.All(symbols.Contains) && WhereItsFewPartsMakeItReal(bare[i]) is { } whereItsPartsMakeItReal)
                    {
                        changed = true;
                        if (whereItsPartsMakeItReal is not Entity.Boolean { Value: false })
                            result.Add(whereItsPartsMakeItReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereItsPartsMakeItReal));
                        continue;
                    }
                    // Last, any other root that is not real wherever defined, which none of the shapes above reads, as one
                    // written through a number off the real line or a square root of a name, is real where its imaginary
                    // part is 0. Its conditions said nowhere where it is real, only an order on it, which on a number
                    // that is not real is not decided: sin(arcsin(x)) = y + i y kept y + i y, arcsin(x)^2 = y
                    // sin(sqrt(y)) at y < 0, and e^x - x = -y^2 + i y Lambert W's roots provided
                    // -e^(y^2 - i y) >= -1/e, 0.49 + 2.4i at y = -13/10.
                    // A family through no name but its own parameter, as e^(x sqrt(-1)) = -1 has (i pi + 2 pi i n) / i,
                    // is a line of numbers the family's own readers weigh; asked here, its imaginary part is 0 at every n
                    // and is not shown so, and was only a longer answer.
                    // https://github.com/asc-community/AngouriMath/issues/3010
                    if (bare[i].Vars.All(symbols.Contains) && bare[i].Vars.Any(name => parameters is null || !parameters.Contains(name))
                        && (IsWrittenThroughANumberOffTheRealLine(bare[i]) || !RadicalRoot.IsRealWhereDefined(bare[i])))
                    {
                        var equality = MathS.Im(bare[i]).EqualTo(Integer.Zero).InnerSimplified;
                        var whereItIsReal = equality as Entity.Boolean ?? equality.Evaled as Entity.Boolean ?? equality;
                        changed = true;
                        if (whereItIsReal is not Entity.Boolean { Value: false })
                            result.Add(whereItIsReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereItIsReal));
                        continue;
                    }
                    result.Add(members[i]);
                    continue;
                }
                changed = true;
                // A power v^(k/q) with k other than 1, as x^(2/3) = ln(a) is answered with ln(a)^(3/2), is real
                // where v is not, so the conditions above are only enough for it to be real; its imaginary part
                // being 0 is exact.
                if (!radical.IsExact && ByValue.WhereReal(bare[i]) is { } whereThePowerIsReal)
                {
                    if (whereThePowerIsReal is not Entity.Boolean { Value: false })
                        result.Add(whereThePowerIsReal is Entity.Boolean { Value: true } ? members[i] : Within(i, whereThePowerIsReal));
                    continue;
                }
                // A root with a condition of its own may be the one left out where the others are: it stays.
                if (radical.IsRealOnlyAtZero && members[i] is not Providedf)
                {
                    // Equal to s at v = 0, as each root of its group is: kept where none other is real there.
                    var group = Enumerable.Range(0, members.Count).Where(j => members[j] is not Providedf && radicals[j] is { } other && radical.SharesThePowerWith(other)).ToList();
                    if (group.Any(j => radicals[j]!.IsRealAtZero && !radicals[j]!.IsRealOnlyAtZero) || group.First() != i)
                        continue;
                }
                if (radical.Condition is not Entity.Boolean { Value: false })
                    result.Add(Within(i, radical.Condition));
            }
            // A family whose members are each kept as they were is left as it was.
            if (parameters is not null && result.SequenceEqual(members))
                return null;
            return changed ? result.ToSet() : null;
        }

        /// <summary>Whether <paramref name="root"/> has a number in it that is not real, as <c>y + i y</c> has.</summary>
        private static bool IsWrittenThroughANumberOffTheRealLine(Entity root)
            => root.Nodes.Any(node => node is Number.Complex number and not Real && !number.ImaginaryPart.IsZero);

        /// <summary>
        /// Where <paramref name="root"/> is real and defined, read as its imaginary part being 0, where it has one or two
        /// parts with a name in them that need not be real where their arguments are, as a logarithm or a power to an
        /// exponent that is not whole, and is not real wherever it is defined. <see langword="null"/> otherwise.
        /// </summary>
        /// <remarks>
        /// More parts than two are left as they were: a root of a cubic or a quartic through radicals is real by way of
        /// parts that are not, whose imaginary parts cancel only to the digits.
        /// https://github.com/asc-community/AngouriMath/issues/2956
        /// </remarks>
        private static Entity? WhereItsFewPartsMakeItReal(Entity root)
        {
            var parts = root.Nodes.Where(node => node.Vars.Any() && !RadicalRoot.IsRealWhereItsArgumentsAre(node)).Distinct().Take(3).Count();
            if (parts is 0 or > 2 || RadicalRoot.IsRealWhereDefined(root) || !Powf.MayBeOffTheRealLineWhereDefined(root))
                return null;
            // Where it is defined as well, as a quotient and a logarithm say: c / ln(b) is 0 at b = 0. Not as a power's domain
            // says, which leaves 0 ^ 0 out, where the evaluator takes it for 1 and x ^ 2 = b ^ c has the roots 1 and -1.
            Entity condition = MathS.Im(root).EqualTo(Integer.Zero);
            foreach (var node in root.Nodes.Distinct())
                if (node is Divf(_, var divisor) && divisor.Vars.Any())
                    condition &= !divisor.EqualTo(Integer.Zero);
                else if (node is Logf(var @base, var antilogarithm) && node.Vars.Any())
                {
                    condition &= !antilogarithm.EqualTo(Integer.Zero);
                    if (@base.Vars.Any())
                        condition = condition & !@base.EqualTo(Integer.Zero) & !@base.EqualTo(Integer.One);
                }
            condition = condition.InnerSimplified;
            return condition as Entity.Boolean ?? condition.Evaled as Entity.Boolean ?? condition;
        }

        /// <summary>
        /// Where <paramref name="root"/>, <c>r / d</c> or <c>r d</c> with <c>d</c> real wherever defined, is real:
        /// where <c>r</c> is, as an exact radical root, one of Cardano's or a logarithm says, or for a product
        /// where <c>d</c> is 0 as well. <see langword="null"/> for any other shape.
        /// </summary>
        /// <remarks>
        /// The quotient is defined only where <c>d</c> is not 0, so it is real exactly where <c>r</c> is. The
        /// product is 0 where <c>d</c> is, whatever <c>r</c> is there, and is kept there as it was.
        /// https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        private static Entity? WhereRealThroughAFactor(Entity root, int digits)
        {
            Entity? zero = null;
            var rest = root;
            while (true)
            {
                if (rest is Divf(var numerator, var denominator) && denominator.Vars.Any() && RadicalRoot.IsRealWhereDefined(denominator))
                    rest = numerator;
                else if (rest is Mulf(var left, var right) && left.Vars.Any() && RadicalRoot.IsRealWhereDefined(left) && !RadicalRoot.IsRealWhereDefined(right))
                {
                    zero = zero is null ? left.EqualTo(Integer.Zero) : zero | left.EqualTo(Integer.Zero);
                    rest = right;
                }
                else if (rest is Mulf(var first, var second) && second.Vars.Any() && RadicalRoot.IsRealWhereDefined(second) && !RadicalRoot.IsRealWhereDefined(first))
                {
                    zero = zero is null ? second.EqualTo(Integer.Zero) : zero | second.EqualTo(Integer.Zero);
                    rest = first;
                }
                else
                    break;
            }
            if (ReferenceEquals(rest, root) || RadicalRoot.IsRealWhereDefined(rest))
                return null;
            var whereReal = (RadicalRoot.Of(rest, digits) is { IsExact: true } radical ? radical.Condition : null)
                ?? CardanoRoot.WhereReal(rest)
                ?? LogarithmRoot.WhereReal(rest, digits, exactly: true)
                // (arccos(y^2) + 2 pi n + 1) y, answering cos(x / y - 1) = y^2.
                // https://github.com/asc-community/AngouriMath/issues/3010
                ?? WhereItsOneFunctionIsReal(rest);
            if (whereReal is null)
                return null;
            var condition = (zero is null ? whereReal : whereReal | zero).InnerSimplified;
            return condition as Entity.Boolean ?? condition.Evaled as Entity.Boolean ?? condition;
        }

        /// <summary>
        /// Over the reals, where <paramref name="entry"/>, an entry of a system's row whose every name is
        /// real, is real, as <see cref="WhereTheRadicalRootsAreReal"/> reads a root: <see langword="true"/>
        /// wherever it is defined, <see langword="false"/> nowhere, a condition on its names, or
        /// <see langword="null"/> where it is not of a shape read there.
        /// </summary>
        /// <remarks>
        /// A row of a system is a root of each equation in turn, so the same shapes come out of it:
        /// <c>x + y = a</c>, <c>x y = b</c> has the rows <c>(a &#177; sqrt(a^2 - 4b)) / 2</c>, and
        /// <c>x^2 + y^2 = 1</c> has <c>[t_1, &#177;sqrt(1 - t_1^2)]</c>, neither real where the radicand
        /// is negative. https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        internal static Entity? WhereARowEntryIsReal(Entity entry)
        {
            if (!entry.Vars.Any())
                return null;
            // A radicand written with a number off the real line that its arithmetic takes back onto it is read as
            // it expands. x^3 = a y, y^2 = b x has rows through y = (-(-b w)^3 a)^(1/5), with w a cube root of unity,
            // and that radicand is a b^3; read as written, it was not told real, and the rows were kept unconditioned
            // over the reals, with x = w (a y)^(1/3) not real at any a b other than 0. Each radicand is replaced by one
            // equal to it wherever it is defined, innermost first, so the entry's value is unchanged where it has one.
            // https://github.com/asc-community/AngouriMath/issues/2908
            // So is the largest part with a name and no radical of one, as it expands: Cardano's and Ferrari's roots of a
            // polynomial whose coefficients are written through a root of unity, as (-b w)^3 is -b^3 and
            // 3 w^4 (w^4 a)^2 is 3 a^2, are read by CardanoRoot and RadicalRoot only with coefficients real wherever
            // defined. x^3 + y^3 = a, y^3 = b x over y, x has rows through Cardano's roots of u^3 + (-b w)^3 u + ...,
            // with u = y^3, and was kept over the reals with y and x not real.
            // The largest first: a part can also stand inside a larger one elsewhere, and replacing it there first
            // would leave the larger one unmatched.
            var onTheLine = new Dictionary<Entity, Entity>();
            WrittenOnTheRealLine(entry, onTheLine);
            foreach (var part in onTheLine.OrderByDescending(pair => pair.Key.Complexity))
                entry = entry.Replace(node => node == part.Key ? part.Value : node);
            entry = entry.Replace(node => node is Powf { Base: var radicand, Exponent: Rational and not Integer } power
                && HasANumberOffTheRealLine(radicand)
                && OnTheRealLine(radicand) is { } real
                    ? MathS.Pow(real, power.Exponent)
                : node);
            // A quotient by something real wherever defined is real exactly where its numerator is, the
            // denominator not being 0 where the entry is defined: the roots of a x^2 + b x + 1 = 0 are
            // (-b -+ sqrt(b^2 - 4a)) / (2a).
            while (entry is Divf(var numerator, var denominator) && RadicalRoot.IsRealWhereDefined(denominator))
                entry = numerator;
            var digits = IntervalDigits();
            if (RadicalRoot.Of(entry, digits) is { } radical)
                return radical.Condition;
            return CardanoRoot.WhereReal(entry) ?? WhereItsOneFunctionIsReal(entry) ?? WhereANumberTimesASquareRootIsReal(entry, digits)
                // b sqrt(a), 1 / sqrt(a) and sqrt(a) + sqrt(b), as a root of one equation is.
                ?? WhereRealThroughAFactor(entry, digits) ?? WhereItsFewPartsMakeItReal(entry);
        }

        /// <summary>
        /// Where <paramref name="entry"/>, <c>k (s + c sqrt(v))</c> for numbers <c>k</c> off the real line and <c>c</c>,
        /// is real: exactly, where <c>s</c> and <c>v</c> are shown real, and kept elsewhere. <see langword="null"/>
        /// for any other shape.
        /// </summary>
        /// <remarks>
        /// <c>x^3 + y^3 = a</c>, <c>y^4 = b x</c> over <c>x, y</c> has rows <c>x = w F</c>, with <c>w</c> a cube root
        /// of unity and <c>F</c> one of Ferrari's roots <c>s -+ sqrt(y)/2 -+ sqrt(z)/2</c>. They were kept over the
        /// reals, with <c>x</c> not real at <c>a = 3/2</c>, <c>b = 7/5</c>. Where <c>s</c> and <c>v</c> are real, the
        /// imaginary part of the entry is <c>Im(k) s + Im(k c) sqrt(v)</c> where <c>v &gt;= 0</c>, and
        /// <c>Im(k) s + Re(k c) sqrt(-v)</c> where <c>v &lt; 0</c>, <c>sqrt(v)</c> being <c>i sqrt(-v)</c> there; the
        /// parts of the numbers are taken exactly. Elsewhere the entry may be real by way of numbers that are not, and
        /// it is kept. https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        private static Entity? WhereANumberTimesASquareRootIsReal(Entity entry, int digits)
        {
            Entity number = Integer.One;
            var inner = entry;
            while (true)
            {
                if (inner is Mulf(var left, var right) && !left.Vars.Any())
                    (number, inner) = (number * left, right);
                else if (inner is Mulf(var first, var second) && !second.Vars.Any())
                    (number, inner) = (number * second, first);
                else if (inner is Divf(var numerator, var denominator) && !denominator.Vars.Any())
                    (number, inner) = (number / denominator, numerator);
                else
                    break;
            }
            if (ReferenceEquals(inner, entry) || number.Evaled is not Complex { IsFinite: true, IsZero: false } value || value is Real)
                return null;
            var powers = inner.Nodes.OfType<Powf>().Where(node => node.Exponent is Rational and not Integer && node.Base.Vars.Any()).ToList();
            var outermost = powers.Where(node => !powers.Any(other => other.Base.ContainsNode(node))).Distinct().ToList();
            if (outermost.Count != 1 || outermost[0] is not { Base: var radicand, Exponent: Rational { ERational: var half } } squareRoot
                || !half.Equals(ERational.Create(1, 2))
                || RadicalRoot.Linear(inner, squareRoot) is not { Coefficient: var coefficient, Shift: var shift }
                || coefficient.Vars.Any() || coefficient.Evaled is not Complex { IsFinite: true, IsZero: false }
                || RadicalRoot.WhereSurelyRealAt(shift, digits) is not { } whereTheShiftIsReal
                || RadicalRoot.WhereSurelyRealAt(radicand, digits) is not { } whereTheRadicandIsReal)
                return null;
            // The parts of the numbers exactly, or not at all: one left as Re or Im of a number would be decided in
            // decimals.
            Entity Part(Entity of, bool imaginary) => ByValue.Part(of, imaginary).InnerSimplified;
            var scaled = (number * coefficient).InnerSimplified;
            var parts = new[] { Part(number, imaginary: true), Part(scaled, imaginary: true), Part(scaled, imaginary: false) };
            if (parts.Any(part => part.Nodes.Any(node => node is Ref or Imf) || HasANumberOffTheRealLine(part)))
                return null;
            var shifted = parts[0] * shift;
            var condition = (!(whereTheShiftIsReal & whereTheRadicandIsReal)
                | new GreaterOrEqualf(radicand, Integer.Zero) & (shifted + parts[1] * squareRoot).EqualTo(Integer.Zero)
                | new Lessf(radicand, Integer.Zero) & (shifted + parts[2] * MathS.Sqrt(-radicand)).EqualTo(Integer.Zero)).InnerSimplified;
            return condition as Entity.Boolean ?? condition.Evaled as Entity.Boolean ?? condition;
        }

        /// <summary>
        /// <paramref name="radicand"/> written without a number off the real line, equal to it wherever it is defined, or
        /// null. Its expansion is tried first and its simplification after: (-(-b w)^5 a), with w the fifth root of
        /// unity 1/4 (sqrt(5) - 1) + i/4 sqrt(10 + 2 sqrt(5)), expands to terms in a b^5 that the expansion does not
        /// gather. The condition either attaches, as b^3 / a provided a is not 0 for (-(-b w)^3 / a), is dropped: the
        /// radicand it replaces is not defined there either.
        /// </summary>
        private static Entity? OnTheRealLine(Entity radicand)
        {
            if (Bare(radicand.Expand()).InnerSimplified is var expanded && !HasANumberOffTheRealLine(expanded))
                return expanded;
            if (TheRealPartWhereTheImaginaryVanishes(expanded) is { } realPart)
                return realPart;
            // Simplified only where no radical of a name is inside, which leaves out Cardano's roots: simplifying
            // those is slow, as for x^3 + y^3 = a, y^4 = b x, and does not take them onto the real line.
            if (!HasARadicalOfAName(radicand)
                && Bare(radicand.Simplify()) is var simplified && !HasANumberOffTheRealLine(simplified))
                return simplified;
            return null;
        }

        /// <summary>
        /// The real part of <paramref name="expanded"/>, written without a number off the real line, where its imaginary
        /// part, carried through sums and through products with what is real wherever defined, vanishes identically;
        /// otherwise null. An expansion leaves such terms ungathered: the coefficients of Ferrari's roots of a quartic
        /// written through w^4, with w a cube root of unity, expand to terms in i sqrt(3) that cancel and are not
        /// gathered. The imaginary part is shown 0 by expansion, or by simplification where no radical of a name is in it.
        /// </summary>
        private static Entity? TheRealPartWhereTheImaginaryVanishes(Entity expanded)
        {
            var imaginary = ByValue.Part(expanded, imaginary: true).InnerSimplified;
            var real = ByValue.Part(expanded, imaginary: false).InnerSimplified;
            if (imaginary.Nodes.Any(node => node is Ref or Imf) || real.Nodes.Any(node => node is Ref or Imf) || HasANumberOffTheRealLine(real))
                return null;
            static bool IsZero(Entity value) => value is Rational { IsZero: true } or Providedf(Rational { IsZero: true }, _);
            return IsZero(imaginary) || IsZero(imaginary.Expand().InnerSimplified)
                || !HasARadicalOfAName(imaginary) && IsZero(imaginary.Simplify())
                ? real : null;
        }

        /// <summary>
        /// Each largest part of <paramref name="expression"/> with a name in it, no radical of one and a number off the real
        /// line, with what it expands to where that is written without such a number, into <paramref name="parts"/>; a
        /// part that does not is looked into.
        /// </summary>
        private static void WrittenOnTheRealLine(Entity expression, Dictionary<Entity, Entity> parts)
        {
            if (!HasANumberOffTheRealLine(expression) || parts.ContainsKey(expression))
                return;
            if (expression.Vars.Any() && !HasARadicalOfAName(expression))
            {
                var expanded = Bare(expression.Expand()).InnerSimplified;
                if ((HasANumberOffTheRealLine(expanded) ? TheRealPartWhereTheImaginaryVanishes(expanded) : expanded) is { } real)
                {
                    parts[expression] = real;
                    return;
                }
            }
            foreach (var child in expression.DirectChildren)
                WrittenOnTheRealLine(child, parts);
        }

        /// <summary><paramref name="expression"/> without the condition an expansion attaches.</summary>
        private static Entity Bare(Entity expression) => expression is Providedf { Expression: var bare } ? bare : expression;

        /// <summary>Whether <paramref name="expression"/> has a power to a rational that is not whole of something with a name in it.</summary>
        private static bool HasARadicalOfAName(Entity expression)
            => expression.Nodes.Any(node => node is Powf { Exponent: Rational and not Integer, Base.Vars.Count: > 0 });

        /// <summary>Whether <paramref name="expression"/> has a number in it that is not real, as <c>i</c> or a root of unity.</summary>
        private static bool HasANumberOffTheRealLine(Entity expression)
            => expression.Nodes.Any(node => node is Complex and not Real);

        /// <summary>
        /// Where <paramref name="entry"/>, <c>s + c f(u)</c> with <c>s</c> and <c>u</c> real wherever defined,
        /// <c>c</c> a real number other than 0 and <c>f</c> an arcsine, an arccosine or a logarithm to a positive
        /// base other than 1, is real: exactly where <c>f(u)</c> is, <c>-1 &lt;= u &lt;= 1</c> or <c>u &gt; 0</c>.
        /// A <c>u</c> real only where <see cref="WhereAnExpressionIsReal"/> says is read there too.
        /// <see langword="null"/> for any other shape.
        /// </summary>
        /// <remarks>
        /// <c>sin(x) = a</c>, <c>x + y = b</c> has the rows through <c>arcsin(a) + 2 pi n_1</c>, not real where
        /// <c>|a| &gt; 1</c>, and <c>e^x = a y</c>, <c>y = b</c> the row through <c>ln(a b)</c>, not real where
        /// <c>a b &lt; 0</c>. https://github.com/asc-community/AngouriMath/issues/2908
        /// </remarks>
        private static Entity? WhereItsOneFunctionIsReal(Entity entry)
        {
            switch (entry)
            {
                case Sumf(var left, var right) when RadicalRoot.IsRealWhereDefined(left):
                    return WhereItsOneFunctionIsReal(right);
                case Sumf(var left, var right) when RadicalRoot.IsRealWhereDefined(right):
                    return WhereItsOneFunctionIsReal(left);
                case Minusf(var left, var right) when RadicalRoot.IsRealWhereDefined(left):
                    return WhereItsOneFunctionIsReal(right);
                case Minusf(var left, var right) when RadicalRoot.IsRealWhereDefined(right):
                    return WhereItsOneFunctionIsReal(left);
                case Mulf(var left, var right) when IsANonzeroRealNumber(left):
                    return WhereItsOneFunctionIsReal(right);
                case Mulf(var left, var right) when IsANonzeroRealNumber(right):
                    return WhereItsOneFunctionIsReal(left);
                // The denominator is not 0 where the entry is defined.
                case Divf(var left, var right) when RadicalRoot.IsRealWhereDefined(right):
                    return WhereItsOneFunctionIsReal(left);
                case Arcsinf(var u) when u.Vars.Any() && RadicalRoot.IsRealWhereDefined(u):
                    return Decided(new LessOrEqualf(Integer.MinusOne, u) & new LessOrEqualf(u, Integer.One));
                case Arccosf(var u) when u.Vars.Any() && RadicalRoot.IsRealWhereDefined(u):
                    return Decided(new LessOrEqualf(Integer.MinusOne, u) & new LessOrEqualf(u, Integer.One));
                case Logf(var logBase, var u) when u.Vars.Any() && LogarithmRoot.IsABase(logBase) && RadicalRoot.IsRealWhereDefined(u):
                    return Decided(new Greaterf(u, Integer.Zero));
                // An argument real only somewhere, as sqrt(y^2 + 2) is where cos(x^3 - x)^2 = y^2 + 2 brings
                // arccos(sqrt(y^2 + 2)): sin, cos and e^ take a real value only at a real argument, so the
                // function is real exactly where its argument is real and in its range.
                // https://github.com/asc-community/AngouriMath/issues/3010
                case Arcsinf(var u) when u.Vars.Any() && WhereAnExpressionIsReal(u, IntervalDigits()) is { } whereUIsReal:
                    return Decided(whereUIsReal & new LessOrEqualf(Integer.MinusOne, u) & new LessOrEqualf(u, Integer.One));
                case Arccosf(var u) when u.Vars.Any() && WhereAnExpressionIsReal(u, IntervalDigits()) is { } whereUIsReal:
                    return Decided(whereUIsReal & new LessOrEqualf(Integer.MinusOne, u) & new LessOrEqualf(u, Integer.One));
                case Logf(var logBase, var u) when u.Vars.Any() && LogarithmRoot.IsABase(logBase) && WhereAnExpressionIsReal(u, IntervalDigits()) is { } whereUIsReal:
                    return Decided(whereUIsReal & new Greaterf(u, Integer.Zero));
                default:
                    return null;
            }

            static bool IsANonzeroRealNumber(Entity node)
                => !node.Vars.Any() && node.Evaled is Real { IsFinite: true, IsZero: false };

            static Entity Decided(Entity condition)
            {
                var simplified = condition.InnerSimplified;
                return simplified as Entity.Boolean ?? simplified.Evaled as Entity.Boolean ?? simplified;
            }
        }

        /// <summary>
        /// Whether <paramref name="condition"/> is <paramref name="conjunction"/> or one of its conjuncts, so that a root
        /// provided it already is not provided it twice. Two spellings of one condition can be different trees that
        /// print alike, and are the same statement.
        /// </summary>
        internal static bool HasTheConjunct(Entity conjunction, Entity condition)
            => conjunction == condition || conjunction.Stringize() == condition.Stringize()
               || conjunction is Andf(var left, var right) && (HasTheConjunct(left, condition) || HasTheConjunct(right, condition));

        /// <summary>
        /// <paramref name="already"/> and <paramref name="condition"/>, without the conjuncts of the condition that
        /// <paramref name="already"/> has.
        /// </summary>
        internal static Entity Conjoined(Entity already, Entity condition)
        {
            if (HasTheConjunct(already, condition))
                return already;
            if (condition is Andf(var left, var right))
                return Conjoined(Conjoined(already, left), right);
            return already & condition;
        }

        /// <summary>
        /// Exactly where <paramref name="root"/>, a root of an equation in a replacement for a subtree real at
        /// every real value of the unknown, is real, as <see cref="WhereAnExpressionIsReal"/> reads it: over the
        /// reals a root of the equation in the unknown is real only there. <see langword="null"/> where no shape
        /// read there says.
        /// </summary>
        internal static Entity? WhereAReplacementRootIsReal(Entity root)
        {
            while (root is Providedf(var expression, _))
                root = expression;
            return WhereAnExpressionIsReal(root, IntervalDigits());
        }

        /// <summary>
        /// Where <paramref name="root"/> is real: where its imaginary part, carried through sums and through products and
        /// quotients by what is real wherever defined, is 0.
        /// </summary>
        internal static Entity WhereItsImaginaryPartVanishes(Entity root)
        {
            while (root is Providedf(var expression, _))
                root = expression;
            var condition = ByValue.Part(root, imaginary: true).InnerSimplified.EqualTo(Integer.Zero).InnerSimplified;
            return condition as Entity.Boolean ?? condition.Evaled as Entity.Boolean ?? condition;
        }

        /// <summary>
        /// Exactly where <paramref name="expression"/> is real, as one of the shapes read here says: a radical
        /// root, one of Cardano's, a logarithm, an arcsine or arccosine, a logarithm whose modulus decides it,
        /// a real fractional linear function of one of these, or a sum whose imaginary part is written out.
        /// <see langword="null"/> where none of them says.
        /// </summary>
        private static Entity? WhereAnExpressionIsReal(Entity expression, int digits)
            => RadicalRoot.IsRealWhereDefined(expression) ? Entity.Boolean.True
                : RadicalRoot.WhereReal(expression, digits)
                    ?? CardanoRoot.WhereReal(expression, decideARealCoefficient: true)
                    ?? LogarithmRoot.WhereReal(expression, digits)
                    ?? WhereItsOneFunctionIsReal(expression)
                    ?? UnitLogarithmRoot.WhereReal(expression, digits)
                    ?? FractionalLinearRoot.WhereReal(expression, digits)
                    ?? WhereItsImaginaryPartIsZero(expression, digits);

        /// <summary>
        /// Where <paramref name="expression"/>, up to real factors other than 0 and real terms, is real: a number,
        /// decided by its enclosure, or <c>r + i m</c> with <c>r</c> and <c>m</c> real wherever defined, real
        /// exactly where <c>m = 0</c>. <see langword="null"/> for any other shape, and for a number whose
        /// enclosure decides nothing.
        /// </summary>
        /// <remarks>
        /// The shift of a cubic's <c>W</c> through <c>x^3 - x = arccos(-3) + 2 pi n</c> is
        /// <c>27 (-arccos(-3) - 2 pi n) / 2</c>, not real at any <c>n</c>, and through
        /// <c>x^3 - x = a^2 + 1/2 + i a</c> it is <c>27 (-a^2 - 1/2 - i a) / 2</c>, real where <c>a = 0</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3008
        /// </remarks>
        private static Entity? WhereItsImaginaryPartIsZero(Entity expression, int digits)
        {
            while (true)
            {
                if (expression is Mulf(var left, var right) && IsANonzeroRealNumber(left))
                    expression = right;
                else if (expression is Mulf(var first, var second) && IsANonzeroRealNumber(second))
                    expression = first;
                // The divisor is not 0 where the expression is defined.
                else if (expression is Divf(var dividend, var divisor) && RadicalRoot.IsRealWhereDefined(divisor))
                    expression = dividend;
                else if (expression is Sumf(var addend, var augend) && RadicalRoot.IsRealWhereDefined(addend))
                    expression = augend;
                else if (expression is Sumf(var summand, var real) && RadicalRoot.IsRealWhereDefined(real))
                    expression = summand;
                else if (expression is Minusf(var minuend, var subtrahend) && RadicalRoot.IsRealWhereDefined(minuend))
                    expression = subtrahend;
                else if (expression is Minusf(var reduced, var taken) && RadicalRoot.IsRealWhereDefined(taken))
                    expression = reduced;
                else
                    break;
            }
            // A sine, cosine or power of a positive base of r + i m, with r and m real wherever defined:
            // sin(r + i m) = sin(r) cosh(m) + i cos(r) sinh(m), cos(r + i m) = cos(r) cosh(m) - i sin(r) sinh(m) and
            // b^(r + i m) = b^r e^(i m ln(b)), and sinh(m) is 0 exactly where m is. arcsin(x^3 - 3x + 1) = i y is
            // answered with Cardano's roots of x^3 - 3x + 1 = sin(i y), which is i sinh(y), real only at y = 0.
            // https://github.com/asc-community/AngouriMath/issues/3010
            Entity? whereTheFunctionIsReal = expression switch
            {
                Sinf(var argument) when argument.Vars.Any() && ImaginaryRoot.Of(argument) is var (r, m)
                    => m.EqualTo(Integer.Zero) | MathS.Cos(r).EqualTo(Integer.Zero),
                Cosf(var argument) when argument.Vars.Any() && ImaginaryRoot.Of(argument) is var (r, m)
                    => m.EqualTo(Integer.Zero) | MathS.Sin(r).EqualTo(Integer.Zero),
                Powf(var @base, var argument) when argument.Vars.Any() && LogarithmRoot.IsABase(@base) && ImaginaryRoot.Of(argument) is var (_, m)
                    => MathS.Sin(m * MathS.Ln(@base)).EqualTo(Integer.Zero),
                _ => null,
            };
            if (whereTheFunctionIsReal is not null)
            {
                var decided = whereTheFunctionIsReal.InnerSimplified;
                return decided as Entity.Boolean ?? decided.Evaled as Entity.Boolean ?? decided;
            }
            // arccos(-3), which the enclosure does not reach, is written out as i ln(3 + sqrt(8)) first.
            if (!expression.Vars.Any())
                return Numerics.PreciseEvaluation.Of(expression, digits) is { IsFinite: true, IsReal: true } ? Entity.Boolean.True
                    : SolutionParameters.IsShownNotReal(expression) ? Entity.Boolean.False
                    : null;
            if (ImaginaryRoot.Of(expression) is not var (_, imaginaryPart))
                return null;
            var condition = imaginaryPart.EqualTo(Integer.Zero).InnerSimplified;
            return condition as Entity.Boolean ?? condition.Evaled as Entity.Boolean ?? condition;
        }

        private static bool IsANonzeroRealNumber(Entity node)
            => !node.Vars.Any() && node.Evaled is Real { IsFinite: true, IsZero: false };

        /// <summary>
        /// A number <c>s + c log(w)</c> with no name in it, for <c>s</c> real, <c>c i</c> a real other than 0 and a base
        /// that is a positive number other than 1, shown exactly to have <c>|w| = 1</c>: real, its value being
        /// <c>s + c i arg(w)</c> over <c>ln</c> of the base.
        /// </summary>
        /// <remarks>
        /// <c>sin(x^4 - 5x^2) + cos(x^4 - 5x^2) = 0</c> brings <c>-ln(sqrt(-i)) / i</c>, which is <c>pi / 4</c>, and
        /// <c>sin(x^3 - x) + cos(x^3 - x) = 1/2</c> brings <c>ln((1/2 - sqrt(-7/4)) / (1 - i)) / i</c>. Neither was read
        /// as real, its enclosure holding 0 in its imaginary part without being 0, so the quartic's square roots
        /// were kept where their radicand is negative and the cubic's roots through a cube root of unity at
        /// every <c>n</c>. The modulus is worked out in exact arithmetic, never in decimals.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </remarks>
        private static class UnitCircle
        {
            internal static bool IsARealLogarithmOfANumberOnIt(Entity number)
            {
                var logarithms = number.Nodes.OfType<Logf>().ToList();
                if (logarithms.Count == 0)
                    return false;
                var outermost = logarithms.Where(node => !logarithms.Any(other => other != node && other.ContainsNode(node))).Distinct().ToList();
                return outermost.Count == 1 && outermost[0] is { Base: var @base, Antilogarithm: var argument } logarithm
                    && LogarithmRoot.IsABase(@base)
                    && RadicalRoot.Linear(number, logarithm) is { Coefficient: var coefficient, Shift: var shift }
                    && RadicalRoot.IsRealWhereDefined(shift.InnerSimplified)
                    && Numerics.PreciseEvaluation.Of(coefficient * MathS.i, IntervalDigits()) is { IsFinite: true, IsReal: true } turned
                    && turned.Re.Mignitude.Sign > 0
                    && ModulusSquared(argument) is { } squared
                    && CardanoRoot.VanishesIdentically(squared - Integer.One);
            }

            // |w|^2, exactly, for a number w of rationals, i and square roots of rationals under arithmetic, and
            // powers of such to a rational exponent; null for any other.
            private static Entity? ModulusSquared(Entity number)
            {
                switch (number)
                {
                    case Powf(var @base, Rational exponent) when ModulusSquared(@base) is { } baseSquared:
                        return MathS.Pow(baseSquared, exponent).InnerSimplified;
                    case Mulf(var left, var right) when ModulusSquared(left) is { } l && ModulusSquared(right) is { } r:
                        return (l * r).InnerSimplified;
                    case Divf(var left, var right) when ModulusSquared(left) is { } l && ModulusSquared(right) is { } r && !CardanoRoot.VanishesIdentically(r):
                        return (l / r).InnerSimplified;
                }
                return Parts(number) is var (re, im) ? (MathS.Sqr(re) + MathS.Sqr(im)).InnerSimplified : null;
            }

            // The real and imaginary parts, exactly.
            private static (Entity Re, Entity Im)? Parts(Entity number)
            {
                if (number.Vars.Any())
                    return null;
                if (number is Complex { RealPart: Rational re, ImaginaryPart: Rational im })
                    return (re, im);
                switch (number)
                {
                    case Powf(var radicand, Rational { ERational: var half }) when half.Equals(ERational.Create(1, 2))
                        && radicand.InnerSimplified is Rational rational:
                        return rational.IsNegative ? (Integer.Zero, MathS.Sqrt(-rational)) : (number, Integer.Zero);
                    case Sumf(var left, var right) when Parts(left) is var (lr, li) && Parts(right) is var (rr, ri):
                        return (lr + rr, li + ri);
                    case Minusf(var left, var right) when Parts(left) is var (lr, li) && Parts(right) is var (rr, ri):
                        return (lr - rr, li - ri);
                    case Mulf(var left, var right) when Parts(left) is var (lr, li) && Parts(right) is var (rr, ri):
                        return (lr * rr - li * ri, lr * ri + li * rr);
                    case Divf(var left, var right) when Parts(left) is var (lr, li) && Parts(right) is var (rr, ri)
                        && (MathS.Sqr(rr) + MathS.Sqr(ri)) is var squared && !CardanoRoot.VanishesIdentically(squared):
                        return ((lr * rr + li * ri) / squared, (li * rr - lr * ri) / squared);
                }
                return number.Nodes.All(node => RadicalRoot.IsRealWhereItsArgumentsAre(node)) ? (number, Integer.Zero) : null;
            }
        }

        /// <summary>
        /// A root <c>s + c log(w)</c>, for a number <c>c</c> that is <c>i</c> times a real other than 0, a base
        /// that is a positive number other than 1, and <c>s</c> real wherever defined: real exactly where
        /// <c>|w| = 1</c>, its imaginary part being <c>c / i</c> times <c>ln|w|</c> over <c>ln</c> of the base.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Over the reals <c>sin(x) + cos(x) = c</c> was answered with
        /// <c>ln((c -+ sqrt(c^2 - 2)) / (1 - i)) / i + 2 pi n</c> at every real <c>c</c>, where it has real roots
        /// only for <c>|c| &lt;= sqrt(2)</c>: at <c>c = 2.41</c> a member is <c>0.7854 + 1.5272 i</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </para>
        /// <para>
        /// Read here is <c>w = (A + B sqrt(R)) / K</c> for <c>A</c> and <c>R</c> real wherever defined, a real
        /// number <c>B</c> other than 0 and a number <c>K</c> other than 0, or <c>w = A / K</c>. Where
        /// <c>R &lt; 0</c>, <c>|A + B sqrt(R)|^2 = A^2 - B^2 R</c>; where <c>R &gt;= 0</c> it is
        /// <c>(A + B sqrt(R))^2</c>. So <c>|w| = 1</c> exactly where <c>R &lt;= 0</c> and
        /// <c>A^2 - B^2 R = |K|^2</c>, or <c>R &gt;= 0</c> and <c>(A + B sqrt(R))^2 = |K|^2</c>. Where
        /// <c>A^2 - B^2 R = |K|^2</c> identically, as for <c>a sin(x) + b cos(x) = c</c>, whose
        /// <c>R = c^2 - a^2 - b^2</c>, the second holds at <c>R = 0</c> only, the difference of the two squares
        /// being <c>2 B sqrt(R) (A + B sqrt(R))</c> and <c>w</c> not 0: the root is real exactly where
        /// <c>R &lt;= 0</c>.
        /// </para>
        /// </remarks>
        private static class UnitLogarithmRoot
        {
            internal static Entity? WhereReal(Entity root, int digits)
            {
                var logarithms = root.Nodes.OfType<Logf>().Where(node => node.Antilogarithm.Vars.Any()).ToList();
                var outermost = logarithms.Where(node => !logarithms.Any(other => other != node && other.ContainsNode(node))).Distinct().ToList();
                if (outermost.Count != 1 || outermost[0] is not { Base: var @base, Antilogarithm: var argument } logarithm
                    || !LogarithmRoot.IsABase(@base)
                    || RadicalRoot.Linear(root, logarithm) is not { Coefficient: var coefficient, Shift: var shift }
                    || coefficient.Vars.Any() || !RadicalRoot.IsRealWhereDefined(shift.InnerSimplified)
                    // c i is real and not 0.
                    || Numerics.PreciseEvaluation.Of(coefficient * MathS.i, digits) is not { IsFinite: true, IsReal: true } turned
                    || turned.Re.Mignitude.Sign <= 0)
                    return null;
                var (numerator, divisor) = argument is Divf(var dividend, var by) && !by.Vars.Any() ? (dividend, by) : (argument, (Entity)Integer.One);
                if (ModulusSquared(divisor) is not { } k2)
                    return null;
                Entity condition;
                if (RadicalRoot.IsRealWhereDefined(numerator))
                    condition = MathS.Sqr(numerator).EqualTo(k2);
                else
                {
                    var roots = numerator.Nodes.OfType<Powf>().Where(node => node.Exponent is Rational and not Integer && node.Base.Vars.Any()).Distinct().ToList();
                    if (roots.Count != 1 || roots[0] is not { Base: var radicand, Exponent: Rational { ERational: var half } } squareRoot
                        || !half.Equals(ERational.Create(1, 2)) || !RadicalRoot.IsRealWhereDefined(radicand)
                        || RadicalRoot.Linear(numerator, squareRoot) is not { Coefficient: var b, Shift: var a }
                        || !RadicalRoot.IsRealWhereDefined(a) || !IsANonzeroRealNumber(b))
                        return null;
                    var whereNegative = MathS.Sqr(a) - MathS.Sqr(b) * radicand;
                    var atMostZero = new LessOrEqualf(radicand, Integer.Zero);
                    condition = CardanoRoot.VanishesIdentically(whereNegative - k2)
                        ? atMostZero
                        : atMostZero & whereNegative.EqualTo(k2) | new GreaterOrEqualf(radicand, Integer.Zero) & MathS.Sqr(numerator).EqualTo(k2);
                }
                var simplified = condition.InnerSimplified;
                return simplified as Entity.Boolean ?? simplified.Evaled as Entity.Boolean ?? simplified;
            }

            // |K|^2 for a number K other than 0 whose real and imaginary parts are rational, or a number real.
            private static Entity? ModulusSquared(Entity divisor)
            {
                if (divisor.Vars.Any())
                    return null;
                if (RadicalRoot.IsRealWhereDefined(divisor))
                    return IsANonzeroRealNumber(divisor) ? MathS.Sqr(divisor).InnerSimplified : null;
                return divisor.InnerSimplified is Complex { RealPart: Rational re, ImaginaryPart: Rational im } && !(re.IsZero && im.IsZero)
                    ? (MathS.Sqr(re) + MathS.Sqr(im)).InnerSimplified : null;
            }
        }

        /// <summary>
        /// A root <c>(a L + b) / (c L + d)</c>, for real numbers <c>a</c> and <c>c</c>, <c>b</c> and <c>d</c> real
        /// wherever defined, and <c>a d - b c</c> a number other than 0: real exactly where <c>L</c> is, as
        /// <see cref="WhereAnExpressionIsReal"/> reads it.
        /// </summary>
        /// <remarks>
        /// Its inverse <c>L = (d M - b) / (a - c M)</c> has the same shape, so where the root <c>M</c> is real
        /// so is <c>L</c>, and the other way round. Over the reals <c>cosh(x / (x + 1)) = y + 1</c> was
        /// answered with <c>L / (1 - L)</c>, <c>L = ln(y + 1 -+ sqrt((y + 1)^2 - 1))</c>, at every real
        /// <c>y</c>: at <c>y = -1.3</c> a member is <c>-0.7786 - 0.4152 i</c>.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </remarks>
        private static class FractionalLinearRoot
        {
            internal static Entity? WhereReal(Entity root, int digits)
            {
                // A term real wherever defined, or a real factor other than 0, leaves where the rest is real as it
                // was: 1 / ln(1 / y) - 1, answering e^(1 / (x + 1)) = 1 / y, is real exactly where ln(1 / y) is.
                // https://github.com/asc-community/AngouriMath/issues/3010
                while (true)
                {
                    if (root is Sumf(var addend, var augend) && RadicalRoot.IsRealWhereDefined(addend))
                        root = augend;
                    else if (root is Sumf(var summand, var real) && RadicalRoot.IsRealWhereDefined(real))
                        root = summand;
                    else if (root is Minusf(var minuend, var subtrahend) && RadicalRoot.IsRealWhereDefined(minuend))
                        root = subtrahend;
                    else if (root is Minusf(var reduced, var taken) && RadicalRoot.IsRealWhereDefined(taken))
                        root = reduced;
                    else if (root is Mulf(var left, var right) && IsANonzeroRealNumber(left))
                        root = right;
                    else if (root is Mulf(var first, var second) && IsANonzeroRealNumber(second))
                        root = first;
                    else
                        break;
                }
                if (root is not Divf(var dividend, var divisor))
                    return null;
                var candidates = new List<Entity> { dividend, divisor };
                var notReal = root.Nodes.Where(node => node.Vars.Any() && !RadicalRoot.IsRealWhereItsArgumentsAre(node)).ToList();
                candidates.AddRange(notReal.Where(node => !notReal.Any(other => other != node && other.ContainsNode(node))).Distinct());
                foreach (var inner in candidates)
                {
                    if (RadicalRoot.IsRealWhereDefined(inner)
                        || RadicalRoot.Linear(dividend, inner) is not { Coefficient: var a, Shift: var b }
                        || RadicalRoot.Linear(divisor, inner) is not { Coefficient: var c, Shift: var d }
                        || !RadicalRoot.IsRealWhereDefined(a) || a.Vars.Any() || !RadicalRoot.IsRealWhereDefined(c) || c.Vars.Any()
                        || a.Evaled is Real { IsZero: true } && c.Evaled is Real { IsZero: true }
                        || !RadicalRoot.IsRealWhereDefined(b) || !RadicalRoot.IsRealWhereDefined(d))
                        continue;
                    var determinant = (a * d - b * c).Expand().InnerSimplified;
                    if (!IsANonzeroRealNumber(determinant))
                        continue;
                    return WhereAnExpressionIsReal(inner, digits);
                }
                return null;
            }
        }

        /// <summary>
        /// Where a root of a real cubic written by Cardano's formula is real.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The root is <c>s + c1 P + c2 / P</c> with <c>P = W ^ (1/3)</c> and <c>W = alpha + beta sqrt(R)</c>, for
        /// <c>s</c>, <c>alpha</c> and <c>R</c> real wherever they are defined, a real number <c>beta</c> other than 0,
        /// and <c>c1 = mu M</c>, <c>c2 = nu Q</c> for numbers <c>mu</c>, <c>nu</c> and <c>M</c>, <c>Q</c> real wherever
        /// they are defined. Over the reals the cubic formula left a symbolic cubic's two non-real roots in:
        /// <c>x^3 + x + b = 0</c> was answered with three roots, two of them <c>0.34116 -+ 1.16154 i</c> at <c>b = 1</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2967
        /// </para>
        /// <para>
        /// Write <c>t = c1 P</c>, <c>k = c1 c2</c> and <c>m = c1^3</c>, and let <c>W' = alpha - beta sqrt(R)</c>. Where
        /// <c>k</c> and <c>m</c> are real and <c>k^3 = m^2 W W' = m^2 (alpha^2 - beta^2 R)</c>, checked here
        /// identically, <c>t^3 = m W</c> and <c>(k / t)^3 = m W'</c>, so the root less <c>s</c>, <c>y = t + k / t</c>, is
        /// a root of <c>y^3 - 3k y - 2m alpha = 0</c>: a real depressed cubic, for which
        /// <c>(q/2)^2 + (p/3)^3 = m^2 beta^2 R</c>, of the sign of <c>R</c>. Where <c>R &lt; 0</c> each of its three roots
        /// is real, so the root is. Where <c>R &gt;= 0</c>, <c>W</c> is real and so is <c>P</c>, the evaluator taking
        /// the real cube root of a negative number. Then a real <c>c1</c> makes the root real; and a <c>c1</c> that is
        /// not real, with <c>c1^3</c> real, is a real <c>rho / P</c> times a primitive cube root of unity <c>w</c>, and
        /// <c>y = rho w + (k / rho) conj(w)</c> is real exactly where <c>rho^2 = k</c>, so <c>rho^6 = k^3</c>, that is
        /// <c>m^2 W^2 = m^2 W W'</c>, <c>R = 0</c>. So a root with <c>c1</c> real is real wherever it is defined, and one
        /// with <c>c1</c> not real exactly where <c>R &lt;= 0</c>: of the three roots of the cubic it is one of the two
        /// that are real only where all three are.
        /// </para>
        /// <para>
        /// Where <c>alpha</c> is not real wherever defined, with <c>s</c>, <c>M</c> and <c>Q</c> still so and <c>m</c> a
        /// number other than 0, the identity checked with each number written with a function as a name, a real root
        /// makes <c>2 m alpha = y^3 - 3k y</c> real, and so <c>alpha</c>; where <c>alpha</c> is real, so is <c>R</c>, by
        /// the identity, and the above holds. So the root is real exactly where <c>alpha</c> is, and for a <c>c1</c>
        /// that is not real where <c>R &lt;= 0</c> as well. <c>cos(x^3 - x) = -3</c> was answered with Cardano's roots
        /// of <c>x^3 - x = arccos(-3) + 2 pi n</c>, real at no <c>n</c>, <c>sin(x^3 - x) = 1/y</c> with those of
        /// <c>x^3 - x = arcsin(1/y) + 2 pi n</c> where <c>|y| &lt; 1</c>, and <c>x^3 - x = a^2 + 1/2 + i a</c> at every
        /// <c>a</c>. https://github.com/asc-community/AngouriMath/issues/3008
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </para>
        /// </remarks>
        private static class CardanoRoot
        {
            /// <summary>
            /// The condition on the names in <paramref name="root"/> for it to be real, or <see langword="null"/> where
            /// it is not of the shape above, or is shown real wherever defined, and is left as it was, unless
            /// <paramref name="decideARealCoefficient"/>, when such a root is checked like the others and is
            /// <see langword="true"/>.
            /// </summary>
            internal static Entity? WhereReal(Entity root, bool decideARealCoefficient = false)
            {
                var powers = root.Nodes.OfType<Powf>().Where(node => node.Exponent is Rational and not Integer && node.Base.Vars.Any()).ToList();
                var outermost = powers.Where(node => !powers.Any(other => other.Base.ContainsNode(node))).Distinct().ToList();
                if (outermost.Count != 1 || outermost[0] is not { Base: var w, Exponent: Rational { ERational: var exponent } } cubeRoot
                    || !exponent.Equals(ERational.Create(1, 3)))
                    return null;
                // W = alpha + beta sqrt(R).
                var inner = powers.Where(node => node != cubeRoot && w.ContainsNode(node)).ToList();
                var innerOutermost = inner.Where(node => !inner.Any(other => other.Base.ContainsNode(node))).Distinct().ToList();
                // W is linear in sqrt(R) alone; a square root inside a function of alpha, as in the logarithm that
                // sin(x^3 - x) + cos(x^3 - x) = y brings, is part of alpha.
                var linearIn = innerOutermost.Count == 1 ? innerOutermost
                    : innerOutermost.Where(node => node.Exponent is Rational { ERational: var e } && e.Equals(ERational.Create(1, 2))
                        && Terms.Of(w, node, anyShift: true) is { Direct.IsZero: false }).ToList();
                if (linearIn.Count != 1 || linearIn[0] is not { Base: var radicand, Exponent: Rational { ERational: var half } } squareRoot
                    || !half.Equals(ERational.Create(1, 2))
                    || Terms.Of(w, squareRoot, anyShift: true) is not { } wTerms
                    || wTerms.Shift is not { } alpha || wTerms.Inverse.Number.Evaled is not Complex { IsZero: true }
                    || wTerms.Direct.Number.Evaled is not Real { IsZero: false } || wTerms.Direct.Real.Vars.Any()
                    || (wTerms.Direct.Number * wTerms.Direct.Real).InnerSimplified is not { } beta)
                    return null;
                // alpha not real wherever defined, as x^3 - x = arcsin(1/y) + 2 pi n and x^3 - x = a^2 + 1/2 + i a bring
                // it: see the remarks. R is then whatever the identity below makes it.
                Entity whereAlphaIsReal = Entity.Boolean.True;
                if (!RadicalRoot.IsRealWhereDefined(alpha))
                {
                    if (WhereAnExpressionIsReal(alpha, IntervalDigits()) is not { } alphaIsReal)
                        return null;
                    whereAlphaIsReal = alphaIsReal;
                }
                else if (!RadicalRoot.IsRealWhereDefined(radicand))
                    return null;
                if (Terms.Of(root, cubeRoot) is not { Shift: not null } terms
                    || terms.Direct.Number.Evaled is not Complex { IsFinite: true, IsZero: false } mu
                    || terms.Inverse.Number.Evaled is not Complex { IsFinite: true, IsZero: false })
                    return null;
                // A real c1 makes a root real wherever defined, and nothing changes.
                if (mu is Real && !decideARealCoefficient && whereAlphaIsReal is Entity.Boolean { Value: true })
                    return null;
                if (MathS.Pow(terms.Direct.Number, 3).InnerSimplified is not Real { IsZero: false } muCubed
                    || (terms.Direct.Number * terms.Inverse.Number).InnerSimplified is not Real { IsZero: false } muNu)
                    return null;
                var (m, q) = (terms.Direct.Real, terms.Inverse.Real);
                // With alpha not real, m is a number other than 0, so that 2 m alpha = y^3 - 3 k y.
                if (whereAlphaIsReal is not Entity.Boolean { Value: true } && (m.Vars.Any() || m.Evaled is not Real { IsZero: false }))
                    return null;
                var identity = MathS.Pow(muNu, 3) * MathS.Pow(m * q, 3) - MathS.Pow(muCubed, 2) * MathS.Pow(m, 6) * (MathS.Sqr(alpha) - MathS.Sqr(beta) * radicand);
                if (!VanishesIdentically(WithNumbersAsNames(identity)))
                    return null;
                if (whereAlphaIsReal is Entity.Boolean { Value: false } || mu is Real)
                    return whereAlphaIsReal;
                // Where alpha is real at one value of a name only, R is read there: x^3 - x = a^2 + 1/2 + i a is real
                // at a = 0 alone, where R = 729/4 - 108 is positive, and two of its roots are real nowhere.
                var compared = whereAlphaIsReal is Equalsf(Variable name, var value) && !value.Vars.Any() ? radicand.Substitute(name, value)
                    : whereAlphaIsReal is Equalsf(var at, Variable named) && !at.Vars.Any() ? radicand.Substitute(named, at)
                    : radicand;
                var condition = (whereAlphaIsReal & new LessOrEqualf(compared, Integer.Zero)).InnerSimplified;
                return condition as Entity.Boolean ?? condition.Evaled as Entity.Boolean ?? condition;
            }

            // Where it is defined: with a leading coefficient a name, the identity holds provided it is not 0,
            // where the root is not defined either.
            /// <summary>
            /// <paramref name="expression"/> with each number written with a function, as <c>arccos(-3)</c>, a new
            /// name, so that an identity through it is checked as a polynomial identity rather than in decimals.
            /// </summary>
            private static Entity WithNumbersAsNames(Entity expression)
            {
                var numbers = expression.Nodes.Where(node => node is Function and not Powf && !node.Vars.Any() && node is not Number).Distinct().ToList();
                var outermost = numbers.Where(node => !numbers.Any(other => other != node && other.ContainsNode(node))).ToList();
                foreach (var number in outermost)
                {
                    var name = Variable.CreateUnique(expression, "c");
                    expression = expression.Replace(node => node == number ? name : node);
                }
                return expression;
            }

            internal static bool VanishesIdentically(Entity expression)
                => IsZero(expression.Expand().InnerSimplified) || IsZero(expression.Simplify());

            private static bool IsZero(Entity value)
                => value is Rational { IsZero: true } or Providedf(Rational { IsZero: true }, _);

            /// <summary>A number times a factor real wherever defined.</summary>
            private readonly record struct Scaled(Entity Number, Entity Real)
            {
                internal static Scaled Zero => new(Integer.Zero, Integer.One);
                internal bool IsZero => Number.Evaled is Complex { IsZero: true };
            }

            /// <summary><c>s + c1 p + c2 / p</c>, a <see langword="null"/> shift where it is not real.</summary>
            private sealed record Terms(Entity? Shift, Scaled Direct, Scaled Inverse)
            {
                /// <summary>
                /// Unless <paramref name="anyShift"/>, a shift must be real wherever defined, as the root's own
                /// must; <c>alpha</c>, the shift of <c>W</c>, is read by the caller.
                /// </summary>
                internal static Terms? Of(Entity expression, Powf p, bool anyShift = false)
                {
                    if (expression == p)
                        return new(Integer.Zero, new(Integer.One, Integer.One), Scaled.Zero);
                    if (!expression.ContainsNode(p))
                        return anyShift || RadicalRoot.IsRealWhereDefined(expression) ? new(expression, Scaled.Zero, Scaled.Zero) : null;
                    switch (expression)
                    {
                        case Sumf(var left, var right):
                            return Add(Of(left, p, anyShift), Of(right, p, anyShift), false);
                        case Minusf(var left, var right):
                            return Add(Of(left, p, anyShift), Of(right, p, anyShift), true);
                        case Divf(var numerator, var denominator) when denominator == p && !numerator.ContainsNode(p):
                            return Factor(numerator) is { } c2 ? new(Integer.Zero, Scaled.Zero, c2) : null;
                        // b / (3 p), as the quartic's resolvent cubic is written.
                        case Divf(var numerator, Mulf(var left, var right)) when right == p && !numerator.ContainsNode(p) && !left.ContainsNode(p):
                            return Factor(numerator / left) is { } c2Over ? new(Integer.Zero, Scaled.Zero, c2Over) : null;
                        case Divf(var numerator, Mulf(var left, var right)) when left == p && !numerator.ContainsNode(p) && !right.ContainsNode(p):
                            return Factor(numerator / right) is { } c2Under ? new(Integer.Zero, Scaled.Zero, c2Under) : null;
                        case Mulf(var left, var right) when !left.ContainsNode(p):
                            return Times(Of(right, p, anyShift), left, false);
                        case Mulf(var left, var right) when !right.ContainsNode(p):
                            return Times(Of(left, p, anyShift), right, false);
                        case Divf(var left, var right) when !right.ContainsNode(p):
                            return Times(Of(left, p, anyShift), right, true);
                        default:
                            return null;
                    }
                }

                private static Scaled? Factor(Entity factor)
                    => !factor.Vars.Any()
                        ? factor.Evaled is Complex { IsFinite: true } ? new Scaled(factor, Integer.One) : null
                        : RadicalRoot.IsRealWhereDefined(factor) ? new Scaled(Integer.One, factor) : null;

                private static Terms? Add(Terms? left, Terms? right, bool subtract)
                {
                    if (left is null || right is null || left.Shift is null || right.Shift is null
                        || Sum(left.Direct, right.Direct, subtract) is not { } direct || Sum(left.Inverse, right.Inverse, subtract) is not { } inverse)
                        return null;
                    return new(subtract ? left.Shift - right.Shift : left.Shift + right.Shift, direct, inverse);
                }

                private static Scaled? Sum(Scaled left, Scaled right, bool subtract)
                    => left.IsZero ? (subtract ? new(-right.Number, right.Real) : right)
                        : right.IsZero ? left
                        : left.Real == right.Real ? new(subtract ? left.Number - right.Number : left.Number + right.Number, left.Real)
                        : null;

                private static Terms? Times(Terms? terms, Entity factor, bool divide)
                {
                    if (terms?.Shift is null || Factor(factor) is not { } f)
                        return null;
                    // A shift that is not 0 times a number that is not real is not real.
                    if (f.Number.Evaled is not Real && terms.Shift.Evaled is not Complex { IsZero: true })
                        return null;
                    Entity Apply(Entity value, Entity by) => divide ? value / by : value * by;
                    return new(Apply(terms.Shift, f.Number * f.Real),
                        new(Apply(terms.Direct.Number, f.Number), Apply(terms.Direct.Real, f.Real)),
                        new(Apply(terms.Inverse.Number, f.Number), Apply(terms.Inverse.Real, f.Real)));
                }
            }
        }

        /// <summary>
        /// A root <c>s + c v ^ (k/q)</c>, with where it is real: see <see cref="WhereTheRadicalRootsAreReal"/>.
        /// </summary>
        private sealed class RadicalRoot
        {
            private Entity Shift = Integer.Zero;
            private Entity Radicand = Integer.Zero;
            private Entity Compared = Integer.Zero;
            private ERational Exponent = ERational.Zero;
            private bool WherePositive, WhereNegative, WhereZero;
            private Entity WhereTheRadicandIsReal = Entity.Boolean.True;
            private Entity WhereTheShiftIsReal = Entity.Boolean.True;
            // Where the radicand may be real at all, as a root that is not exact says: a radicand off the real line
            // makes the root not real where its coefficient to the q-th power is real, so the root is dropped there
            // even where the conditions above are not settled.
            private Entity WhereTheRadicandMayBeReal = Entity.Boolean.True;
            // Whether the root is not real where the radicand is not, so that it is dropped there. Otherwise the
            // two conditions are only enough for the radicand and the shift to be real, and outside them the
            // root is kept, as it may be real by way of numbers that are not.
            private bool Exact = true;

            internal bool IsExact => Exact;
            internal bool IsRealAtZero => WhereZero;
            internal bool IsRealOnlyAtZero => Exact && WhereZero && !WherePositive && !WhereNegative;
            internal bool SharesThePowerWith(RadicalRoot other)
                => Exponent.Equals(other.Exponent) && Radicand == other.Radicand && Shift == other.Shift;

            internal Entity Condition
            {
                get
                {
                    Entity? condition = (WherePositive, WhereNegative, WhereZero) switch
                    {
                        (true, true, _) => Entity.Boolean.True,
                        (true, false, true) => new GreaterOrEqualf(Compared, Integer.Zero),
                        (false, true, true) => new LessOrEqualf(Compared, Integer.Zero),
                        (true, false, false) => new Greaterf(Compared, Integer.Zero),
                        (false, true, false) => new Lessf(Compared, Integer.Zero),
                        (false, false, true) => Compared.EqualTo(Integer.Zero),
                        (false, false, false) => Entity.Boolean.False,
                    };
                    var simplified = (Exact ? WhereTheRadicandIsReal & condition
                        : WhereTheRadicandMayBeReal is Entity.Boolean { Value: true } ? !(WhereTheShiftIsReal & WhereTheRadicandIsReal) | condition
                        : (!(WhereTheShiftIsReal & WhereTheRadicandIsReal) | condition) & WhereTheRadicandMayBeReal).InnerSimplified;
                    return simplified as Entity.Boolean ?? simplified.Evaled as Entity.Boolean ?? simplified;
                }
            }

            /// <summary>
            /// Enough for the root to be real: where its shift and radicand are and the signs allow. As
            /// <see cref="Condition"/> where that is exact.
            /// </summary>
            private Entity WhereSurelyReal
                => Exact ? Condition : (WhereTheShiftIsReal & WhereTheRadicandIsReal & Condition).InnerSimplified;

            /// <summary>Exactly where <paramref name="root"/>, of this shape, is real, or <see langword="null"/>.</summary>
            internal static Entity? WhereReal(Entity root, int digits)
                => Of(root, digits) is { Exact: true } radical ? radical.Condition : null;

            internal static RadicalRoot? Of(Entity root, int digits)
            {
                if (!root.Vars.Any())
                    return null;
                // The outermost power to a rational that is not whole with a name in its base, alone.
                var powers = root.Nodes.OfType<Powf>().Where(node => node.Exponent is Rational and not Integer && node.Base.Vars.Any()).ToList();
                var outermost = powers.Where(node => !powers.Any(other => other.Base.ContainsNode(node))).Distinct().ToList();
                if (outermost.Count != 1 || outermost[0] is not { Base: var radicand, Exponent: Rational { ERational: var exponent } } power
                    || Linear(root, power) is not { Coefficient: var coefficient, Shift: var shift }
                    || coefficient.Evaled is not Complex { IsFinite: true } c || c.IsZero)
                    return null;
                // A shift through a power that may be off the real line, as -sqrt(y) / 2 in Ferrari's roots with
                // y a root of the resolvent cubic, is real where it is shown to be; elsewhere the root is kept.
                var exact = true;
                Entity whereTheShiftIsReal = Entity.Boolean.True;
                // A number shift, as the 0 a cube root of unity times 0 leaves, is exactly real or not.
                if (!IsRealWhereDefined(shift) && !(!shift.Vars.Any() && shift.InnerSimplified is Real))
                {
                    if (WhereSurelyRealAt(shift, digits) is not { } shiftIsReal)
                        return null;
                    (whereTheShiftIsReal, exact) = (shiftIsReal, false);
                }
                // A radicand that is itself such a root, or one of Cardano's, is real where it says. Elsewhere
                // c v ^ (1/q) is not real where c ^ q is a real other than 0, its q-th power being c ^ q v: so the
                // root is real only where the radicand is and the signs below allow. ((-1 + sqrt(1 - 4b))/2) ^ (1/3)
                // times a cube root of unity, a root of x^6 + x^3 + b, is not real at b = 1, and the square roots
                // of a root of a cubic in x^2 are real only where it is, as for x^6 + x^2 + b.
                // https://github.com/asc-community/AngouriMath/issues/2969
                Entity whereTheRadicandIsReal = Entity.Boolean.True;
                Entity whereTheRadicandMayBeReal = Entity.Boolean.True;
                // Signed where the radicand is real: its real part there, which rounding cannot leave off the line.
                var compared = radicand;
                if (!IsRealWhereDefined(radicand))
                {
                    var decides = exponent.Numerator.Equals(EInteger.One)
                        && MathS.Pow(coefficient, Integer.Create(exponent.Denominator)) is var coefficientToTheQ
                        && (coefficientToTheQ.InnerSimplified is Rational || coefficientToTheQ.Simplify() is Rational);
                    if (decides && Of(radicand, digits) is { Exact: true } inner)
                        whereTheRadicandIsReal = inner.Condition;
                    else if (decides && CardanoRoot.WhereReal(radicand, decideARealCoefficient: true) is { } cardano)
                        whereTheRadicandIsReal = cardano;
                    else if (decides && LogarithmRoot.WhereReal(radicand, digits) is { } logarithm)
                        whereTheRadicandIsReal = logarithm;
                    else if (decides && ByValue.WhereReal(radicand) is { } byValue)
                        (whereTheRadicandIsReal, compared) = (byValue, ByValue.Part(radicand, imaginary: false).InnerSimplified);
                    // s + c ln(w) with c i real, real where |w| = 1, and its real part there: sin(x^2) + cos(x^2) = y^2
                    // is answered -+ sqrt(ln(w) / i + 2 pi n), real where |w| = 1 and that is not negative.
                    // https://github.com/asc-community/AngouriMath/issues/3010
                    else if (decides && UnitLogarithmRoot.WhereReal(radicand, digits) is { } onTheUnitCircle)
                        (whereTheRadicandIsReal, compared) = (onTheUnitCircle, ByValue.Part(radicand, imaginary: false).InnerSimplified);
                    // r + i m, real exactly where m = 0, and r there: x^2 = a - b + i a b is answered
                    // -+ sqrt(a - b + i a b), real where a b = 0 and a - b >= 0.
                    // https://github.com/asc-community/AngouriMath/issues/3008
                    else if (decides && ImaginaryRoot.Of(radicand) is var (realPart, imaginaryPart))
                    {
                        var whereZero = imaginaryPart.EqualTo(Integer.Zero).InnerSimplified;
                        (whereTheRadicandIsReal, compared) = (whereZero as Entity.Boolean ?? whereZero.Evaled as Entity.Boolean ?? whereZero, realPart);
                    }
                    // A radicand that is such a root but not exact, as one of Ferrari's roots s -+ sqrt(y)/2 -+ sqrt(z)/2
                    // with y a root of the resolvent cubic, is surely real where it says, and may be real only where its
                    // own condition holds: with y positive, not where z < 0. The square roots of a Ferrari root of
                    // u^4 + b^2 u - a b^2, answering x^2 + y^2 = a, y^4 = b x over y, x, were kept there.
                    // https://github.com/asc-community/AngouriMath/issues/2908
                    else if (decides && Of(radicand, digits) is { Exact: false } mayBe && WhereSurelyRealAt(radicand, digits) is { } surely)
                        (whereTheRadicandIsReal, whereTheRadicandMayBeReal, exact) = (surely, mayBe.Condition, false);
                    else if (WhereSurelyRealAt(radicand, digits) is { } radicandIsReal)
                        (whereTheRadicandIsReal, exact) = (radicandIsReal, false);
                    else
                        return null;
                }
                // On the negative side the evaluator's power is |v| ^ (k/q) times this factor.
                var factor = Core.Compilation.RealProducts.TakesTheRealRootOfANegative(exponent)
                    ? (Entity)(exponent.Numerator.IsEven ? Integer.One : Integer.MinusOne)
                    : MathS.Pow(MathS.e, MathS.i * MathS.pi * Rational.Create(exponent));
                return new RadicalRoot
                {
                    Shift = shift.InnerSimplified,
                    Radicand = radicand,
                    Compared = compared,
                    Exponent = exponent,
                    WherePositive = !IsShownNotReal(coefficient, digits),
                    WhereNegative = !IsShownNotReal(coefficient * factor, digits),
                    WhereZero = exponent.Sign > 0,
                    WhereTheRadicandIsReal = whereTheRadicandIsReal,
                    WhereTheShiftIsReal = whereTheShiftIsReal,
                    WhereTheRadicandMayBeReal = whereTheRadicandMayBeReal,
                    Exact = exact,
                };
            }

            /// <summary>
            /// A condition on the names in <paramref name="expression"/> enough for it to be real, or
            /// <see langword="null"/> where none is found: names and real numbers under arithmetic, a power
            /// to a rational of something real and not negative, or of anything real where the evaluator
            /// takes the real root of a negative, and Cardano's roots where <see cref="CardanoRoot"/> says.
            /// </summary>
            internal static Entity? WhereSurelyRealAt(Entity expression, int digits)
            {
                if (IsRealWhereDefined(expression))
                    return Entity.Boolean.True;
                if (!expression.Vars.Any())
                    return expression.Evaled is Real ? Entity.Boolean.True : null;
                if (expression is not Powf && CardanoRoot.WhereReal(expression, decideARealCoefficient: true) is { } cardano)
                    return cardano;
                if (expression is Powf { Exponent: Rational { ERational: var exponent } } && !exponent.Denominator.Equals(EInteger.One)
                    && Of(expression, digits) is { } radical)
                    return radical.WhereSurelyReal;
                Entity? Both(Entity left, Entity right)
                    => WhereSurelyRealAt(left, digits) is { } l && WhereSurelyRealAt(right, digits) is { } r ? (l & r).InnerSimplified : null;
                return expression switch
                {
                    Sumf(var left, var right) => Both(left, right),
                    Minusf(var left, var right) => Both(left, right),
                    // A radical times a number off the real line, read as one root: e^(10 pi i / 11) (a b^3)^(1/11), a
                    // root of x^3 = a y, y^4 = b x, is real where a b^3 <= 0, and its factors are not each real there.
                    // https://github.com/asc-community/AngouriMath/issues/2908
                    Mulf(var left, var right) => Both(left, right) ?? (Of(expression, digits) is { } scaled ? scaled.WhereSurelyReal : null),
                    Divf(var left, var right) => Both(left, right),
                    Powf(var @base, Integer) => WhereSurelyRealAt(@base, digits),
                    Logf(var @base, var antilogarithm) when LogarithmRoot.IsABase(@base)
                        => WhereSurelyRealAt(antilogarithm, digits) is { } argumentIsReal ? (argumentIsReal & new Greaterf(antilogarithm, Integer.Zero)).InnerSimplified : null,
                    _ => null,
                };
            }

            private static bool IsShownNotReal(Entity number, int digits)
                => number.Evaled is not Real
                   && Numerics.PreciseEvaluation.Of(number, digits) is { } enclosure && enclosure.Im.Mignitude.Sign > 0;

            /// <summary>
            /// Names and real numbers under arithmetic, whole powers, powers of a positive number, and
            /// functions real at each real argument where they are defined: real wherever defined. A radicand
            /// <c>-sin(a)</c> or <c>1 - 4 e^a</c> is weighed as one polynomial in the names is.
            /// https://github.com/asc-community/AngouriMath/issues/2975
            /// </summary>
            /// <remarks>
            /// A number written with a function, as <c>arcsin(pi/4)</c>, is real where its enclosure is: the family
            /// <c>x^3 - x = arcsin(pi/4) + 2 pi n</c> brings is through Cardano's roots of a real line in <c>n</c>.
            /// So is a logarithm over <c>i</c> of a number shown exactly to be on the unit circle, as <see cref="UnitCircle"/>
            /// reads it, though its enclosure does not settle it: <c>-ln(sqrt(-i)) / i</c> is <c>pi / 4</c>.
            /// https://github.com/asc-community/AngouriMath/issues/3010
            /// </remarks>
            internal static bool IsRealWhereDefined(Entity expression)
                => expression.Vars.Any()
                    ? IsRealWhereItsArgumentsAre(expression) && expression.DirectChildren.All(IsRealWhereDefined)
                    : expression.Nodes.All(node => IsRealWhereItsArgumentsAre(node) || IsARealNumberWrittenWithAFunction(node))
                      || UnitCircle.IsARealLogarithmOfANumberOnIt(expression);

            private static bool IsARealNumberWrittenWithAFunction(Entity node)
                => node is Function and not Powf && !node.Vars.Any()
                   && Numerics.PreciseEvaluation.Of(node, IntervalDigits()) is { IsFinite: true, IsReal: true };

            /// <summary>A node whose value is real wherever those of its arguments are and it is defined.</summary>
            internal static bool IsRealWhereItsArgumentsAre(Entity node)
                => node is Variable or Real or Sumf or Minusf or Mulf or Divf or Powf { Exponent: Integer }
                    or Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arctanf or Arccotanf
                    or Absf or Signumf or Floorf or Ceilf or Erff or Erfcf or Minf or Maxf
                    || node is Powf { Base: var @base } && IsAPositiveNumber(@base);

            /// <summary>A number with no name in it, real and positive, as <c>e</c> or 2.</summary>
            internal static bool IsAPositiveNumber(Entity number)
                => !number.Vars.Any() && number.Evaled is Real { IsFinite: true } value && value > 0;

            /// <summary><c>(c, s)</c> with <paramref name="expression"/> <c>= s + c</c> <paramref name="power"/>, for a number <c>c</c> and a real <c>s</c>.</summary>
            internal static (Entity Coefficient, Entity Shift)? Linear(Entity expression, Entity power)
            {
                if (expression == power)
                    return (Integer.One, Integer.Zero);
                // A shift not real wherever defined is weighed by the caller.
                if (!expression.ContainsNode(power))
                    return (Integer.Zero, expression);
                switch (expression)
                {
                    case Sumf(var left, var right):
                        return Linear(left, power) is { } sumLeft && Linear(right, power) is { } sumRight
                            ? (sumLeft.Coefficient + sumRight.Coefficient, sumLeft.Shift + sumRight.Shift) : null;
                    case Minusf(var left, var right):
                        return Linear(left, power) is { } minuend && Linear(right, power) is { } subtrahend
                            ? (minuend.Coefficient - subtrahend.Coefficient, minuend.Shift - subtrahend.Shift) : null;
                    case Mulf(var left, var right) when !left.ContainsNode(power):
                        return Scaled(left, Linear(right, power), false);
                    case Mulf(var left, var right) when !right.ContainsNode(power):
                        return Scaled(right, Linear(left, power), false);
                    case Divf(var left, var right) when !right.ContainsNode(power):
                        return Scaled(right, Linear(left, power), true);
                    default:
                        return null;
                }

                // A number times the root: a number off the real line only where s is 0, which it keeps real.
                static (Entity, Entity)? Scaled(Entity number, (Entity Coefficient, Entity Shift)? inner, bool divide)
                {
                    if (inner is not { Coefficient: var coefficient, Shift: var shift } || number.Vars.Any() || number.Evaled is not Complex { IsFinite: true, IsZero: false } value)
                        return null;
                    if (value is not Real && shift.Evaled is not Complex { IsZero: true })
                        return null;
                    return divide ? (coefficient / number, shift / number) : (number * coefficient, number * shift);
                }
            }
        }

        /// <summary>
        /// A root <c>s + c log(v)</c>, for a real number <c>c</c> other than 0, a base that is a positive number
        /// other than 1, and <c>s</c> real wherever defined: real exactly where <c>v</c> is real and positive.
        /// </summary>
        /// <remarks>
        /// Over the reals <c>e^x = a</c> was answered with <c>{ ln(a) }</c>, which is <c>pi i</c> at <c>a = -1</c>,
        /// and <c>e^x + e^(-x) = a</c> with two logarithms that are not real where <c>|a| &lt; 2</c>. The principal
        /// logarithm of a number off the positive real axis has an imaginary part, its argument, other than 0,
        /// so <c>c log(v)</c> is real exactly where <c>v &gt; 0</c>. Where <c>v</c> is itself not real wherever
        /// defined, the condition is that <c>v</c> is real, as a radical root, one of Cardano's, another
        /// logarithm or, for logarithms and square roots nested in other ways, its imaginary part being 0
        /// (<see cref="ByValue"/>) says exactly, and positive; where no exact condition is found the root is
        /// left as it is.
        /// https://github.com/asc-community/AngouriMath/issues/2975
        /// </remarks>
        private static class LogarithmRoot
        {
            internal static bool IsABase(Entity @base)
                => RadicalRoot.IsAPositiveNumber(@base) && @base.Evaled is Real value && value.EDecimal.CompareTo(EDecimal.One) != 0;

            /// <summary>
            /// The condition on the names in <paramref name="root"/> for it to be real, or <see langword="null"/>.
            /// Unless <paramref name="exactly"/>, where the argument is only known to be real where some condition
            /// holds, the root is provided positive there and kept as it is elsewhere, where it may be real by way
            /// of numbers that are not, as <c>log(2, 3 - ln(a) - sqrt(a))</c> for <c>a &lt; 0</c>.
            /// </summary>
            internal static Entity? WhereReal(Entity root, int digits, bool exactly = true)
            {
                var logarithms = root.Nodes.OfType<Logf>().Where(node => node.Antilogarithm.Vars.Any()).ToList();
                var outermost = logarithms.Where(node => !logarithms.Any(other => other != node && other.ContainsNode(node))).Distinct().ToList();
                if (outermost.Count != 1 || outermost[0] is not { Base: var @base, Antilogarithm: var argument } logarithm
                    || !IsABase(@base)
                    || RadicalRoot.Linear(root, logarithm) is not { Coefficient: var coefficient, Shift: var shift }
                    || coefficient.Evaled is not Real { IsFinite: true } c || c.IsZero
                    || !RadicalRoot.IsRealWhereDefined(shift))
                    return null;
                Entity whereTheArgumentIsReal;
                if (RadicalRoot.IsRealWhereDefined(argument))
                    whereTheArgumentIsReal = Entity.Boolean.True;
                else if (RadicalRoot.WhereReal(argument, digits) is { } radical)
                    whereTheArgumentIsReal = radical;
                else if (CardanoRoot.WhereReal(argument, decideARealCoefficient: true) is { } cardano)
                    whereTheArgumentIsReal = cardano;
                else if (WhereReal(argument, digits) is { } inner)
                    whereTheArgumentIsReal = inner;
                else if (ByValue.WhereReal(argument) is { } byValue)
                {
                    if (byValue is Entity.Boolean { Value: false })
                        return byValue;
                    var whereRealAndPositive = (byValue & new Greaterf(ByValue.Part(argument, imaginary: false).InnerSimplified, Integer.Zero)).InnerSimplified;
                    return whereRealAndPositive as Entity.Boolean ?? whereRealAndPositive.Evaled as Entity.Boolean ?? whereRealAndPositive;
                }
                else if (!exactly && RadicalRoot.WhereSurelyRealAt(argument, digits) is { } surely and not Entity.Boolean { Value: false })
                {
                    var keptOutside = (!surely | new Greaterf(argument, Integer.Zero)).InnerSimplified;
                    return keptOutside as Entity.Boolean ?? keptOutside.Evaled as Entity.Boolean ?? keptOutside;
                }
                else
                    return null;
                if (whereTheArgumentIsReal is Entity.Boolean { Value: false })
                    return whereTheArgumentIsReal;
                var condition = (whereTheArgumentIsReal & new Greaterf(argument, Integer.Zero)).InnerSimplified;
                return condition as Entity.Boolean ?? condition.Evaled as Entity.Boolean ?? condition;
            }
        }

        /// <summary>
        /// Exactly where an expression built of logarithms and square roots of things that need not be
        /// positive is real: where its imaginary part is 0, decided at the values of the names.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Over the reals <c>sinh(x)^2 = -(a^2 + 1)</c>, with no real root, was answered with logarithms of
        /// <c>(sqrt(-4 (a^2 + 1)) -+ sqrt(sqrt(-4 (a^2 + 1))^2 + 4)) / 2</c>; <c>sqrt(x) = ln(a)</c> with
        /// <c>ln(a)^2</c>, which is not real at <c>a = -2</c>; and <c>2^x = 3 - ln(a) - sqrt(a)</c> with a logarithm
        /// not real at any negative <c>a</c>. Such an argument goes through powers and logarithms of things whose
        /// sign varies, and no condition on the names in the shape of a polynomial says where it is real.
        /// Its imaginary part being 0 does, exactly; it is false only where the expression is not real, and so
        /// drops no real root. <c>(2 ln(a) - 1)^2</c> is real at <c>a = -sqrt(e)</c> as well, where it is
        /// <c>-4 pi^2</c> and <c>sqrt(-4 pi^2) = 2 ln(-sqrt(e)) - 1</c> holds, and it is kept there.
        /// https://github.com/asc-community/AngouriMath/issues/2975
        /// </para>
        /// <para>
        /// The expression is one whose value at a point is computed with its parts on the axes: square roots and
        /// logarithms, of anything such, and roots the evaluator takes real of a negative, and <c>arcsin</c>,
        /// <c>arccos</c>, <c>arcsec</c> and <c>arccsc</c>, which are not real outside their real domain, of anything
        /// such: <c>x^2 = arcsin(a)</c> was answered with <c>-+ sqrt(arcsin(a))</c> at every <c>a</c>. A value
        /// that a cancellation leaves real is not told apart from 0 by rounding: <see cref="Equalsf"/> answers
        /// such an imaginary part as 0 or leaves it undecided, never as not 0. A fourth root of a negative or a
        /// cube root of a number off the line, as in Cardano's roots, is left to the shapes above.
        /// </para>
        /// </remarks>
        private static class ByValue
        {
            internal static Entity? WhereReal(Entity expression)
            {
                if (!expression.Vars.Any() || !expression.Nodes.All(IsComputedOnTheAxes))
                    return null;
                var condition = Part(expression, imaginary: true).InnerSimplified.EqualTo(Integer.Zero).InnerSimplified;
                return condition as Entity.Boolean ?? condition.Evaled as Entity.Boolean ?? condition;
            }

            /// <summary>
            /// <c>(c w^(p/q))^n</c> with <c>p n / q</c> whole, a number <c>c</c> and <c>w</c> real wherever defined:
            /// <c>c^n w^(p n / q)</c>, real wherever defined, as <c>sqrt(a)^2</c> is <c>a</c>.
            /// </summary>
            internal static bool IsAWholePowerOfARealRoot(Powf power)
                => power is { Exponent: Integer { EInteger: var n } }
                   && (power.Base switch { Mulf(Real, var root) => root, Mulf(var root, Real) => root, var root => root })
                       is Powf { Base: var radicand, Exponent: Rational { ERational: var exponent } }
                   && RadicalRoot.IsRealWhereDefined(radicand)
                   && exponent.Numerator.Multiply(n).Remainder(exponent.Denominator).IsZero;

            /// <summary>
            /// The real or imaginary part, carried through sums and through products and quotients by what is
            /// real wherever defined, whose imaginary part is 0 where the expression has a value.
            /// </summary>
            internal static Entity Part(Entity expression, bool imaginary)
                => expression switch
                {
                    _ when RadicalRoot.IsRealWhereDefined(expression) => imaginary ? Integer.Zero : expression,
                    Sumf(var left, var right) => Part(left, imaginary) + Part(right, imaginary),
                    Minusf(var left, var right) => Part(left, imaginary) - Part(right, imaginary),
                    Mulf(var left, var right) when RadicalRoot.IsRealWhereDefined(left) => left * Part(right, imaginary),
                    Mulf(var left, var right) when RadicalRoot.IsRealWhereDefined(right) => Part(left, imaginary) * right,
                    Divf(var left, var right) when RadicalRoot.IsRealWhereDefined(right) => Part(left, imaginary) / right,
                    _ => imaginary ? MathS.Im(expression) : MathS.Re(expression),
                };

            private static bool IsComputedOnTheAxes(Entity node)
                => RadicalRoot.IsRealWhereItsArgumentsAre(node)
                   || node is Powf { Exponent: Rational { ERational: var half } } && half.Denominator.Equals(EInteger.FromInt32(2))
                   || node is Powf { Base: var real, Exponent: Rational { ERational: var exponent } }
                       && Core.Compilation.RealProducts.TakesTheRealRootOfANegative(exponent) && RadicalRoot.IsRealWhereDefined(real)
                   || node is Logf { Base: var logarithmBase } && LogarithmRoot.IsABase(logarithmBase)
                   || node is Arcsinf or Arccosf or Arcsecantf or Arccosecantf;
        }

        /// <summary>
        /// A root <c>r + i m</c> with <c>r</c> and <c>m</c> real wherever defined and <c>m</c> not shown 0, as
        /// a root splits by arithmetic over numbers that are not all real.
        /// </summary>
        /// <remarks>
        /// Over the reals <c>x^2 + a^2 = 0</c> was answered with <c>{ -i a, i a }</c>, real at <c>a = 0</c> only.
        /// Such a root is real exactly where <c>m = 0</c>, and is <c>r</c> there.
        /// https://github.com/asc-community/AngouriMath/issues/2975
        /// </remarks>
        private static class ImaginaryRoot
        {
            internal static (Entity Real, Entity Imaginary)? Of(Entity root)
            {
                if (!root.Vars.Any() || !root.Nodes.Any(node => !node.Vars.Any() && node is Complex and not Real)
                    || Parts(root) is not var (real, imaginary))
                    return null;
                var simplified = imaginary.InnerSimplified;
                if (simplified is Rational { IsZero: true })
                    return null;
                return (real.InnerSimplified, simplified);
            }

            private static (Entity Real, Entity Imaginary)? Parts(Entity expression)
            {
                if (!expression.Vars.Any())
                    return expression.Evaled is Complex { IsFinite: true } value ? (value.RealPart, value.ImaginaryPart) : null;
                if (RadicalRoot.IsRealWhereDefined(expression))
                    return (expression, Integer.Zero);
                if (expression is Divf(var dividend, var divisor) && RadicalRoot.IsRealWhereDefined(divisor))
                    return Parts(dividend) is { } quotient ? (quotient.Real / divisor, quotient.Imaginary / divisor) : null;
                if (expression is not (Sumf or Minusf or Mulf) || Parts(expression.DirectChildren[0]) is not { } l || Parts(expression.DirectChildren[1]) is not { } r)
                    return null;
                return expression switch
                {
                    Sumf => (l.Real + r.Real, l.Imaginary + r.Imaginary),
                    Minusf => (l.Real - r.Real, l.Imaginary - r.Imaginary),
                    _ => (l.Real * r.Real - l.Imaginary * r.Imaginary, l.Real * r.Imaginary + l.Imaginary * r.Real),
                };
            }
        }

        /// <summary>
        /// How many distinct real roots <paramref name="equation"/> has, where it is a polynomial in
        /// <paramref name="x"/> with rational coefficients; <see langword="null"/> otherwise.
        /// </summary>
        private static int? DistinctRealRootCount(Entity equation, Variable x)
        {
            if (!TreeAnalyzer.TryGetPolynomial(Functions.PartialFractions.Bare(equation), x, out var monomials))
                return null;
            var degree = 0;
            foreach (var power in monomials.Keys)
            {
                if (power.Sign < 0 || power.CompareTo(IntegerPolynomial.MaxDegree) > 0)
                    return null;
                degree = System.Math.Max(degree, power.ToInt32Checked());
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
            return RationalPolynomial.Create(coefficients).DistinctRealRootCount();
        }

        /// <summary><paramref name="equation"/> as a condition on <paramref name="x"/>: the roots were not found.</summary>
        private static Set Unsolved(Entity equation, Variable x)
            => new ConditionalSet(x, equation is Minusf(var left, var right) ? left.Equalizes(right) : equation.Equalizes(0));

        /// <summary>
        /// Whether <paramref name="equation"/> is a polynomial in <paramref name="x"/> with numbers
        /// for coefficients and a degree of one or more, read over the complex numbers, where such a
        /// polynomial has a root.
        /// </summary>
        private static bool IsAPolynomialWithARoot(Entity equation, Variable x)
            // Read through a condition the equation carries, as a polynomial's does once simplified.
            => MathS.Settings.Codomain.Value != Core.Domain.Real
                && TreeAnalyzer.TryGetPolynomial(Functions.PartialFractions.Bare(equation), x, out var monomials)
                && monomials.Keys.All(power => power.Sign >= 0)
                && monomials.Where(monomial => monomial.Key.Sign > 0)
                    .Any(monomial => monomial.Value.Evaled is Number.Complex { IsZero: false })
                && monomials.Values.All(coefficient => coefficient.Evaled is Number.Complex { IsFinite: true });

        /// <summary>
        /// Whether <paramref name="equation"/> is, as written, a polynomial in <paramref name="x"/> with
        /// numbers for coefficients, of which one at a power of one or more is not zero, by its value or,
        /// where downcasting reads it as zero, by an interval: a polynomial with a root over the complex
        /// numbers, which an answer of none denies.
        /// </summary>
        /// <remarks>
        /// As written, since simplifying it folds the coefficient the same way: <c>(P - Q sqrt(2)) x - 1</c>
        /// with <c>(1 + sqrt(2))^200 = P + Q sqrt(2)</c> simplifies to <c>-1</c>. And made of sums,
        /// products and whole positive powers of <paramref name="x"/> alone, with no condition, so that no
        /// root of the polynomial is one the equation excludes: <c>x^0 x = 0</c> reads as <c>x</c>, and
        /// has no root, since <c>0^0</c> has no value.
        /// https://github.com/asc-community/AngouriMath/issues/2448
        /// </remarks>
        private static bool HasADegreeTakenForZero(Entity equation, Variable x)
            => MathS.Settings.Codomain.Value != Core.Domain.Real
                && IsPolynomialArithmetic(equation, x)
                && TreeAnalyzer.TryGetPolynomial(equation, x, out var monomials)
                && monomials.Keys.All(power => power.Sign >= 0)
                && monomials.Values.All(coefficient => coefficient.Evaled is Number.Complex { IsFinite: true })
                && monomials.Any(monomial => monomial.Key.Sign > 0 && !monomial.Value.Vars.Any()
                    && (monomial.Value.Evaled is Number.Complex { IsZero: false } || IsShownNotZeroAsTheDigitsRise(monomial.Value)));

        /// <summary>
        /// Whether <paramref name="expression"/> is sums, differences and products of <paramref name="x"/>
        /// raised to whole positive powers and of expressions free of it, which have no symbol in them.
        /// </summary>
        private static bool IsPolynomialArithmetic(Entity expression, Variable x)
            => expression switch
            {
                _ when !expression.ContainsNode(x) => !expression.Vars.Any(),
                Variable => true,
                Sumf(var a, var b) => IsPolynomialArithmetic(a, x) && IsPolynomialArithmetic(b, x),
                Minusf(var a, var b) => IsPolynomialArithmetic(a, x) && IsPolynomialArithmetic(b, x),
                Mulf(var a, var b) => IsPolynomialArithmetic(a, x) && IsPolynomialArithmetic(b, x),
                Powf(var @base, Integer { EInteger: var power }) when power.Sign > 0 => IsPolynomialArithmetic(@base, x),
                _ => false,
            };

        /// <summary>
        /// Whether <paramref name="equation"/> is, over the reals, a polynomial in <paramref name="x"/> with
        /// real numbers for coefficients and a degree of one or more: <see cref="IsAPolynomialWithARoot"/>
        /// where the codomain is <see cref="Core.Domain.Real"/>.
        /// </summary>
        /// <remarks>
        /// Asked where a candidate that is a real number fails the equation. Such a polynomial has no root
        /// a rewrite added, so that candidate is the solver's number for a root it did not find, and the
        /// roots that pass are not all of them, over the reals as over the complex numbers. A candidate
        /// that is not real, or has no value over the reals, still fails there and is dropped, since a
        /// real polynomial need not have a real root. With a decimal coefficient below the zero range, the
        /// small roots the formulas give come out as 0, a cubic's because its discriminant is taken for
        /// zero: <c>x^2 + x - 1e-60 = 0</c> and <c>x^3 + x^2 - 1e-60 x - 1e-60 = 0</c> were answered
        /// <c>{ -1 }</c> over the reals, and left unsolved over the complex numbers.
        /// https://github.com/asc-community/AngouriMath/issues/2793
        /// </remarks>
        private static bool IsARealPolynomial(Entity equation, Variable x)
            => MathS.Settings.Codomain.Value == Core.Domain.Real
                && TreeAnalyzer.TryGetPolynomial(Functions.PartialFractions.Bare(equation), x, out var monomials)
                && monomials.Keys.All(power => power.Sign >= 0)
                && monomials.Where(monomial => monomial.Key.Sign > 0)
                    .Any(monomial => monomial.Value.Evaled is Real { IsZero: false })
                && monomials.Values.All(coefficient => coefficient.Evaled is Real { IsFinite: true });

        /// <summary>Whether <paramref name="root"/> is a number with a real value.</summary>
        private static bool IsARealNumber(Entity root)
            => !root.Vars.Any() && root.Evaled is Real { IsFinite: true };

        /// <summary>
        /// Answers the condition itself where a root denies the independence the calculus
        /// operators in the equation were evaluated under.
        /// </summary>
        /// <remarks>
        /// <c>derivative(y, x) + y - x</c> was answered <c>{ x }</c>: the derivative went to
        /// zero because <c>y</c> is not <c>x</c>, and the root then says that it is. Putting
        /// it back gives <c>derivative(x, x) + x - x</c>, which is 1 — so the set named a
        /// member that is not a root. A root free of that name is untouched, because nothing
        /// was assumed that it goes on to deny: <c>derivative(y * x, x) + y - 1</c> is still
        /// <c>{ 1/2 }</c>.
        ///
        /// The equation is not thereby unsatisfiable, so the empty set would be a second
        /// false claim in place of the first. What holds is the condition as written, and
        /// solving it needs a differential-equation solver this library does not have.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/964">#964</a>,
        /// <a href="https://github.com/asc-community/AngouriMath/issues/746">#746</a>
        /// </remarks>
        internal static Set UnsolvedWhereIndependenceIsDenied(Set roots, Entity condition, Variable x)
        {
            if (roots is not FiniteSet finite)
                return roots;
            var assumed = CalculusOperator.NamesAssumedFreeOf(condition, x);
            return assumed.Count > 0 && finite.Any(root => assumed.Any(root.ContainsNode))
                ? new ConditionalSet(x, condition)
                : roots;
        }

        /// <summary>
        /// How large the residual has to be next to the terms it is the sum of before it
        /// counts as evidence against a root.
        /// </summary>
        /// <remarks>
        /// A residual that is merely non-zero is not evidence. A root found numerically is
        /// only as accurate as the search that found it, and the terms of the equation at
        /// such a root cancel to within that accuracy rather than exactly. Judging the
        /// residual on its own size threw away every root of
        /// <c>1/210 - 17x/210 + 101x^2/210 - 247x^3/210 + x^4</c>, whose four roots come
        /// back as decimals and leave 5.2e-6 against terms of about 1.2e-2, and answered
        /// that quartic with the empty set.
        ///
        /// The two cases are far apart, which is what makes a threshold possible at all.
        /// A spurious root is not a near miss: it comes from a rewrite that widened the
        /// domain, so the residual is a whole quantity in its own right -- 2*pi*i for the
        /// logarithm sum, or the difference between -3 and 9 for an exponential. Over the
        /// equations measured, every genuine root sits at 4.5e-4 or below and most at
        /// 1e-15, while every spurious one sits between 1.5 and 2. This is a hundredth:
        /// twenty times above the worst genuine root and a hundred and fifty times below
        /// the mildest spurious one.
        ///
        /// It is a bound for roots found numerically. An equation and a root that are exact numbers
        /// are held to the working precision instead, in <see cref="IsEvidenceAgainst"/>.
        /// </remarks>
        [ConstantField] private static readonly EDecimal RelativeResidualTolerance = EDecimal.FromString("0.01");

        /// <summary>
        /// <paramref name="answer"/> without the real points at which <paramref name="expr"/>, as
        /// written, has no value because a denominator in it is zero; <paramref name="answer"/> as
        /// it is where a denominator's zeros are not found as finitely many numbers.
        /// </summary>
        /// <remarks>
        /// The inequality solver reads the expression after a factor common to a numerator and a
        /// denominator has cancelled, so its answer had the points where that factor is zero, at
        /// which the quotient is 0/0 and has no value: (4x - x^3)/x > 0 was (-2; 2), with 0 in it,
        /// and x/x > 0 was RR. A pole that has not cancelled is outside the answer already, since a
        /// quotient is solved as the product of its numerator and denominator.
        /// </remarks>
        private static Set? WithoutPoles(Set? answer, Entity expr, Variable x)
        {
            if (answer is null)
                return null;
            var poles = new List<Entity>();
            foreach (var node in expr.Nodes)
            {
                var denominator = node switch
                {
                    Divf(_, var divisor) => divisor,
                    Powf(var @base, Integer { EInteger.Sign: < 0 }) => @base,
                    _ => null,
                };
                if (denominator is null || !denominator.ContainsNode(x))
                    continue;
                if (AnalyticalEquationSolver.Solve(denominator, x) is not FiniteSet zeros || zeros.Any(zero => zero.Vars.Any()))
                    return answer;
                poles.AddRange(zeros.Where(zero => zero.Evaled is Number.Real));
            }
            // A denominator in a condition, or in a case not taken there, leaves a piecewise the value it has:
            // piecewise(1 provided 1/x > 1, x) is 0 at 0. https://github.com/asc-community/AngouriMath/issues/3176
            if (poles.Count > 0 && expr.Nodes.Any(static node => node is Piecewise))
                poles.RemoveAll(pole => !expr.Substitute(x, pole).Evaled.Nodes.Any(static node => node == MathS.NaN));
            return poles.Count == 0 ? answer : (Set)MathS.SetSubtraction(answer, new FiniteSet(poles)).InnerSimplified;
        }

        /// <summary>
        /// <paramref name="answer"/>, to the inequality <paramref name="inequality"/> between
        /// <paramref name="left"/> and <paramref name="right"/>, where both sides are real; the set of
        /// <c>x</c> with the inequality where that is not found.
        /// </summary>
        /// <remarks>
        /// An inequality has a truth value only between real numbers, and it is solved through the difference of its
        /// sides, in which a part that is real on some of the line only can cancel: sqrt(x) + 1 > sqrt(x) was RR, and at
        /// -1 it compares 1 + i with i. A side built of x and real numbers by arithmetic is real wherever it has a value,
        /// and its answer is returned as it is. Over the complex numbers a side is read by its value, so that
        /// sqrt(x)^2 > -5 holds at -1, and over the reals every part of it has to be real.
        /// https://github.com/asc-community/AngouriMath/issues/3082
        /// </remarks>
        private static Set? WhereBothSidesAreReal(Set? answer, Entity left, Entity right, Entity inequality, Variable x)
        {
            if (answer is null || IsArithmetic(left, x) && IsArithmetic(right, x) || answer is FiniteSet { IsSetEmpty: true })
                return answer;
            if (WhereItIsReal(left, x) is { } conditions && WhereItIsReal(right, x) is { } ofTheRight)
            {
                conditions.UnionWith(ofTheRight);
                if (conditions.Count == 0)
                    return answer;
                if (Meet(answer, conditions, x) is { } met)
                    return (Set)met.InnerSimplified;
            }
            // Not found, it does not matter to an answer inside the part of the line on which every part of both sides is real.
            var everyPart = new HashSet<Entity>();
            AddConjuncts(left.DomainConditionIn(Core.Domain.Real), x, everyPart);
            AddConjuncts(right.DomainConditionIn(Core.Domain.Real), x, everyPart);
            return answer.InnerSimplified is Set { IsSetEmpty: true }
                || !HasANumberOffTheRealLine(left) && !HasANumberOffTheRealLine(right)
                    && Meet(MathS.Sets.R, everyPart, x) is { } line
                    && Core.Sets.SetOperators.Subset(answer, line.InnerSimplified, isExact: true) == Entity.Boolean.True
                ? answer
                : new ConditionalSet(x, inequality);
        }

        /// <summary>The part of <paramref name="set"/> on which every one of <paramref name="conditions"/> holds, or <see langword="null"/> where one is not solved.</summary>
        private static Set? Meet(Set set, HashSet<Entity> conditions, Variable x)
        {
            foreach (var condition in conditions)
                if (condition is Notf(Equalsf(var one, var another)))
                {
                    if (AnalyticalEquationSolver.Solve(one - another, x).InnerSimplified is not FiniteSet zeros || zeros.Any(zero => zero.Vars.Any()))
                        return null;
                    set = MathS.SetSubtraction(set, zeros);
                }
                else if (Solved(condition, x) is { } holds && !holds.Nodes.Any(node => node is ConditionalSet))
                    set = MathS.Intersection(set, holds);
                else
                    return null;
            return set;
        }

        /// <summary>
        /// Adds the parts of the conjunction <paramref name="condition"/> with <paramref name="x"/> in them, or false where
        /// one with no name in it does not hold.
        /// </summary>
        private static void AddConjuncts(Entity condition, Variable x, HashSet<Entity> conditions)
        {
            if (condition is Andf(var one, var another))
            {
                AddConjuncts(one, x, conditions);
                AddConjuncts(another, x, conditions);
            }
            else if (condition.ContainsNode(x) || condition.Evaled is Entity.Boolean { Value: false })
                conditions.Add(condition);
        }

        /// <summary>
        /// Whether <paramref name="side"/> is built by sums, differences, products, quotients, whole powers and
        /// choices of <paramref name="x"/> and of parts without <paramref name="x"/>, each a real number or with a name in it.
        /// </summary>
        private static bool IsArithmetic(Entity side, Variable x)
            => side switch
            {
                Variable => true,
                Number number => number is Real,
                Sumf(var left, var right) => IsArithmetic(left, x) && IsArithmetic(right, x),
                Minusf(var left, var right) => IsArithmetic(left, x) && IsArithmetic(right, x),
                Mulf(var left, var right) => IsArithmetic(left, x) && IsArithmetic(right, x),
                Divf(var left, var right) => IsArithmetic(left, x) && IsArithmetic(right, x),
                Powf(var @base, Integer) => IsArithmetic(@base, x),
                Providedf(var value, _) => IsArithmetic(value, x),
                Piecewise cases => cases.Cases.All(one => IsArithmetic(one.Expression, x)),
                _ => !side.ContainsNode(x) && (side.Vars.Any() || side.Evaled is Real),
            };

        /// <summary>
        /// Conditions on <paramref name="x"/>, all of which hold exactly where <paramref name="side"/> is real, for a
        /// real <paramref name="x"/> and real names; <see langword="null"/> where they are not found.
        /// </summary>
        private static HashSet<Entity>? WhereItIsReal(Entity side, Variable x)
        {
            var conditions = new HashSet<Entity>();
            var (numbers, partial) = Terms(side.InnerSimplified);
            // x + i is real nowhere.
            if (numbers.Evaled is Complex and not Real)
                return partial.Count == 0 ? new() { Entity.Boolean.False } : null;
            if (MathS.Settings.Codomain.Value == Core.Domain.Real)
                return HasANumberOffTheRealLine(side) ? null : Conjuncts(side.DomainConditionIn(Core.Domain.Real));
            if (partial.Count == 0)
                return conditions;
            // Terms real only somewhere can be real together where none is, as sqrt(x) - sqrt(x - 1) could be for x < 0,
            // unless there is one, or each is a square root under a factor of one sign: i a + i b is not real for a and
            // b that are not negative, and not both 0.
            if (partial.Count == 1 && WhereTheTermIsReal(partial[0], x) is { } whereReal)
                return Conjuncts(whereReal);
            if (partial.Count > 1 && (partial.All(term => IsASquareRoot(term, x, 1)) || partial.All(term => IsASquareRoot(term, x, -1))))
                return Conjuncts(partial.Select(term => term.DomainConditionIn(Core.Domain.Real)).Aggregate((all, one) => all & one));
            // sqrt(x)^2 is x. A quotient by a part that is not real, sqrt(x)/sqrt(x), is 1 only on a condition, and the
            // solver reads its sign from the product of its two parts, which at -1 is that of i * i.
            return side.Simplify() is var simplified && !simplified.Nodes.Any(static part => part is Providedf or Piecewise)
                && IsArithmetic(simplified, x) ? conditions : null;

            // The sum of the terms that are numbers, and the terms with x in them that may be off the real line.
            (Entity Numbers, List<Entity> Partial) Terms(Entity sum)
            {
                Entity numbers = Integer.Zero;
                var partial = new List<Entity>();
                foreach (var term in Sumf.LinearChildren(sum))
                    if (!term.ContainsNode(x))
                    {
                        if (!term.Vars.Any())
                            numbers += term;
                    }
                    else if (!IsArithmetic(term, x) && !IsRealWhereverDefined(term, x))
                        partial.Add(term);
                return (numbers, partial);
            }

            HashSet<Entity> Conjuncts(Entity condition)
            {
                AddConjuncts(condition, x, conditions);
                return conditions;
            }
        }

        /// <summary>Whether <paramref name="part"/> is real wherever it has a value, for a real <paramref name="x"/> and real names.</summary>
        private static bool IsRealWhereverDefined(Entity part, Variable x)
            => TreeAnalyzer.Assuming(part.Vars.Select(name => name.In(Core.Domain.Real)).Aggregate((all, one) => all & one),
                () => TreeAnalyzer.IsRealValued(part, x));

        /// <summary>
        /// Where <paramref name="term"/> is real, for a power with a constant exponent, a logarithm to a positive base, an
        /// arcsine or an arccosine of something real, each real only where its condition over the reals holds, and for one
        /// times or over a factor built by arithmetic, which is real where the factor is 0 too; otherwise <see langword="null"/>.
        /// </summary>
        private static Entity? WhereTheTermIsReal(Entity term, Variable x)
        {
            return term switch
            {
                Mulf(var factor, var rest) when IsArithmetic(factor, x) => Times(factor, rest),
                Mulf(var rest, var factor) when IsArithmetic(factor, x) => Times(factor, rest),
                Divf(var rest, var factor) when IsArithmetic(factor, x) => Times(factor, rest),
                Divf(var factor, var rest) when IsArithmetic(factor, x) => Times(factor, rest),
                Powf(var @base, var exponent) when exponent.Evaled is Real { IsFinite: true } => IfReal(@base),
                Logf(var @base, var argument) when @base.Evaled is Real { IsPositive: true } => IfReal(argument),
                Arcsinf(var argument) => IfReal(argument),
                Arccosf(var argument) => IfReal(argument),
                _ => null,
            };

            Entity? IfReal(Entity argument) => IsRealWhereverDefined(argument, x) ? term.DomainConditionIn(Core.Domain.Real) : null;

            Entity? Times(Entity factor, Entity rest)
                => WhereTheTermIsReal(rest, x) is not { } where ? null
                    : RealConstant(factor, x) is { IsZero: false } ? where
                    : where | factor.EqualTo(Integer.Zero) & rest.DomainCondition;
        }

        /// <summary>Whether <paramref name="term"/> is a square root of something real, times a factor of the sign <paramref name="sign"/>.</summary>
        private static bool IsASquareRoot(Entity term, Variable x, int sign)
            => term switch
            {
                Mulf(var factor, var rest) when RealConstant(factor, x) is { IsZero: false } real => IsASquareRoot(rest, x, real.IsNegative ? -sign : sign),
                Mulf(var rest, var factor) when RealConstant(factor, x) is { IsZero: false } real => IsASquareRoot(rest, x, real.IsNegative ? -sign : sign),
                Divf(var rest, var factor) when RealConstant(factor, x) is { IsZero: false } real => IsASquareRoot(rest, x, real.IsNegative ? -sign : sign),
                Powf(var @base, Rational { ERational: var half }) => sign > 0 && half.CompareTo(PeterO.Numbers.ERational.Create(1, 2)) == 0 && IsRealWhereverDefined(@base, x),
                _ => false,
            };

        /// <summary>
        /// Whether a root demonstrably fails the equation. Anything that cannot be
        /// evaluated to a number -- a root still carrying a symbol of the equation's, or one
        /// whose residual is not finite -- is kept, so that a root is only ever dropped on
        /// positive evidence against it. A family, <c>pi + 2 * pi * n_1</c>, is judged by a member. A function
        /// undefined at exact arguments is such evidence; see <see cref="IsUndefinedExactly"/>.
        /// </summary>
        private static RootVerdict Verdict(Entity equation, Variable x, Entity root)
        {
            // A root that still mentions the variable it solves for is the equation
            // rearranged, not an answer to it: x = sqrt(-1 - x) says nothing about x. This
            // is decided before the parameter exemption below, which would otherwise keep
            // such a root unconditionally -- it carries a variable, so substituting it back
            // leaves an expression rather than a residual, and there is no evidence to drop
            // it on. That is how (x^2 + x + 1)^2 = 0 came to be answered with two of them.
            //
            // No equation reaches this today: the routes that produced such a root are
            // fixed at their source in AnalyticalEquationSolver, which is what makes those
            // equations answer correctly rather than emptily. It is kept because Invert
            // requires the variable to occur once and only one of its five callers checks
            // that, so the next caller to forget is caught here rather than in a bug report.
            // https://github.com/asc-community/AngouriMath/issues/744
            if (root.ContainsNode(x))
                return RootVerdict.Spurious;
            // A family of roots, whose parameters are whole numbers, is judged by one of its
            // members, as the principal root alone was before the family was written: a member
            // that fails is evidence against the family, and one that passes proves nothing
            // about the rest, so the family is kept. https://github.com/asc-community/AngouriMath/issues/2319
            // So is a family the modulus is inverted into, |u| = c being u = c e^(i r) for every real r,
            // where the equation has x only inside that one modulus: there it is a function of |u|,
            // which is c wherever u is. Raising sqrt(abs(x)) = -1 gives abs(x) = 1, and e^(i r) was
            // answered, whose members all have sqrt(abs(x)) = 1. https://github.com/asc-community/AngouriMath/issues/2712
            // But the inverse of what is inside the modulus can be one branch of many, so the family is
            // dropped only where no member at a few angles is a root: abs(arctan(x)) = 2 is answered
            // tan(2 e^(i r)), whose member tan(2) at r = 0 fails, as arctan(tan(2)) = 2 - pi, and whose
            // member i tanh(2) at r = pi/2 is a root. A member where the root has no value, or its own
            // condition excludes it, is no evidence either way: abs((x + 1) / (x - 1)) = 1 is answered
            // -(e^(i r) + 1) / (1 - e^(i r)), the imaginary axis, which at r = 0 is -2 / 0.
            if (root.Vars.Any())
            {
                // Over the reals a family with a real step and a member that is not real has no
                // member that is: sin(x) = 2 was answered arcsin(2) + 2 pi n.
                // https://github.com/asc-community/AngouriMath/issues/2792
                if (MathS.Settings.Codomain.Value == Core.Domain.Real && SolutionParameters.IsNeverReal(root))
                    return RootVerdict.Spurious;
                if (root.Vars.All(SolutionParameters.IsNoParameter))
                    return VerdictWithNames(equation, x, root);
                if (root.Vars.Any(SolutionParameters.IsNoParameter) && NothingIsShownWithNames(equation, x, root))
                    return RootVerdict.Kept;
                // A member the family's own condition leaves out is no evidence, and the next one is
                // judged: e^(arccotan(x)) = 1 is answered cotan(2 pi i n) provided not n = 0, and its
                // member at 0 is cotan(0), which has no value. https://github.com/asc-community/AngouriMath/issues/2946
                RootVerdict? againstAMember = null;
                if (!HasXOnlyInsideOneModulus(equation, x) || !SolutionParameters.HasAnAngle(root))
                    for (var passing = 0; ; passing++)
                    {
                        if (SolutionParameters.AtAMember(root, passing: passing) is not { } member)
                            return againstAMember ?? RootVerdict.Kept;
                        if (member is Providedf { Predicate: var condition } && condition.Evaled == Entity.Boolean.False)
                            continue;
                        // Nor is one without a value: cos(x / x^2) = 1 is answered 1 / (2 pi n), which has none at 0.
                        if (!member.Vars.Any() && member.Evaled is Complex { IsFinite: false })
                            continue;
                        // With a name of the caller's in it, a family is dropped where each member put in fails.
                        if (member.Vars.Any())
                        {
                            if (VerdictWithNames(equation, x, member) is RootVerdict.Kept)
                                return RootVerdict.Kept;
                            againstAMember = RootVerdict.Spurious;
                            continue;
                        }
                        return Verdict(equation, x, member) is var verdict and not RootVerdict.Kept ? verdict : RootVerdict.Kept;
                    }
                RootVerdict? against = null;
                foreach (var angle in Angles)
                {
                    if (SolutionParameters.AtAMember(root, angle) is not { } member)
                        return RootVerdict.Kept;
                    var hasAName = member.Vars.Any();
                    if (!hasAName && member.Evaled is not Complex { IsFinite: true })
                        continue;
                    var verdict = hasAName ? VerdictWithNames(equation, x, member) : Verdict(equation, x, member);
                    if (verdict is RootVerdict.Kept)
                        return RootVerdict.Kept;
                    against ??= verdict;
                }
                return against ?? RootVerdict.Kept;
            }
            var substituted = equation.Substitute(x, root);
            if (IsUndefinedExactly(substituted))
                return RootVerdict.Spurious;
            var weight = Weigh(substituted);
            // https://github.com/asc-community/AngouriMath/issues/2627
            if (weight is ResidualWeight.CannotTell)
                return RootVerdict.ShownNotARoot;
            if (weight is ResidualWeight.Against || !IsExact(root) && IsLargeBesideTheTermsAsWritten(equation, x, root, substituted))
                switch (HasARootWithinItsRounding(equation, x, root, substituted))
                {
                    case false:
                        return RootVerdict.Spurious;
                    case null:
                        return RootVerdict.ShownNotARoot;
                }
            if (substituted.Vars.Any())
                return VerdictWithNames(equation, x, root);
            // A fresh tree, since the residual is evaluated below without downcasting, and a tree that
            // was evaluated with it keeps what it was evaluated to wherever the settings come back.
            var afresh = equation.Substitute(x, root);
            var size = SizeOf(afresh);
            if (size.HasAWorkedOutDecimal)
                return RootVerdict.Kept;
            // The digits rise only for a polynomial as written, whose roots are worked out by formulas that a
            // coefficient downcasting read as zero or as another number leads astray, and whose residual a
            // true root keeps at zero to every digit. An equation with sgn or abs in it is solved by pieces
            // whose roots are put back as they are found, and enclosed again here to hundreds of digits each,
            // -1 - i + i x + (-1 + (2 + i) x) sgn(3x - 2) = 0 with x written 10^-30 x took twice as long.
            // https://github.com/asc-community/AngouriMath/issues/2448
            return IsAboveTheIntervalFloor(afresh, size.MostDigits) && IsShownNotZero(substituted)
                || IsPolynomialArithmetic(equation, x) && IsShownNotZeroAsTheDigitsRise(substituted, size.WrittenDigits, size.Reach)
                ? RootVerdict.ShownNotARoot
                : RootVerdict.Kept;
        }

        /// <summary>
        /// The verdict on a root where the equation or the root has a name of the caller's in it: spurious where the
        /// equation with it put in is shown to be 0 at single values of the names at most, and kept otherwise.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The residual of <c>a (x - sqrt(x) - 6) = 0</c> at 4 is <c>-4 a</c>, which is no number, and 4 was kept beside the root 9.
        /// An answer in names is right for all but single values of them, as <c>b / a</c> is for <c>a x = b</c>, so what is a
        /// root at those only is none, and what is one for a part of the values is kept: <c>a^2</c> for <c>sqrt(x) = a</c> is a
        /// root where <c>Re(a) &gt; 0</c>.
        /// </para>
        /// <para>
        /// A root provided some equality of the names holds is a claim at single values, which this says nothing of. A name in a
        /// step of a system can be an unknown that the next step gives such a value: <c>y (x - sqrt(x) - 6) = 0</c> and
        /// <c>x = 4</c> has the solution <c>y = 0</c>. An equation that is a polynomial in <paramref name="x"/> as written was
        /// given no root by a rewrite.
        /// </para>
        /// https://github.com/asc-community/AngouriMath/issues/3106
        /// </remarks>
        private static RootVerdict VerdictWithNames(Entity equation, Variable x, Entity root)
        {
            if (NothingIsShownWithNames(equation, x, root) || !root.Vars.All(SolutionParameters.IsNoParameter))
                return RootVerdict.Kept;
            while (root is Providedf(var inner, var condition))
            {
                if (!HoldsBesidesAtSingleValues(condition))
                    return RootVerdict.Kept;
                root = inner;
            }
            // A factor free of x was taken not to be 0 when the rest was solved, whatever is in it.
            while (true)
                switch (equation)
                {
                    case Minusf(var left, Integer { IsZero: true }):
                        equation = left;
                        break;
                    case Mulf(var factor, var rest) when !factor.ContainsNode(x):
                        equation = rest;
                        break;
                    case Mulf(var rest, var factor) when !factor.ContainsNode(x):
                        equation = rest;
                        break;
                    case Divf(var rest, var divisor) when !divisor.ContainsNode(x):
                        equation = rest;
                        break;
                    default:
                        return NonzeroInGeneral.IsShown(equation.Substitute(x, root)) ? RootVerdict.Spurious : RootVerdict.Kept;
                }

            // An order, or that two things differ or that one is real, holds for more than single values where it holds.
            static bool HoldsBesidesAtSingleValues(Entity condition)
                => condition switch
                {
                    Andf(var left, var right) => HoldsBesidesAtSingleValues(left) && HoldsBesidesAtSingleValues(right),
                    Orf(var left, var right) => HoldsBesidesAtSingleValues(left) && HoldsBesidesAtSingleValues(right),
                    Notf(Equalsf) or Greaterf or GreaterOrEqualf or Lessf or LessOrEqualf or Inf(_, SpecialSet.Reals) => true,
                    _ => condition.Evaled == Entity.Boolean.True,
                };
        }

        /// <summary>
        /// Whether <see cref="VerdictWithNames"/> keeps <paramref name="root"/>, a root or a family of them, whatever it leaves:
        /// asked before a member is put in, which for the roots of a function of a function is most of the work.
        /// </summary>
        private static bool NothingIsShownWithNames(Entity equation, Variable x, Entity root)
        {
            return !SolutionParameters.IsForOneEquation || IsAPolynomialAsWritten(equation, x)
                   || !equation.Vars.All(SolutionParameters.IsNoParameter) || NonzeroInGeneral.CannotReadWith(root);

            static bool IsAPolynomialAsWritten(Entity expression, Variable x)
                => !expression.ContainsNode(x) || expression switch
                {
                    Variable => true,
                    Sumf(var a, var b) => IsAPolynomialAsWritten(a, x) && IsAPolynomialAsWritten(b, x),
                    Minusf(var a, var b) => IsAPolynomialAsWritten(a, x) && IsAPolynomialAsWritten(b, x),
                    Mulf(var a, var b) => IsAPolynomialAsWritten(a, x) && IsAPolynomialAsWritten(b, x),
                    Divf(var a, var b) => !b.ContainsNode(x) && IsAPolynomialAsWritten(a, x),
                    Powf(var @base, Integer { EInteger.Sign: > 0 }) => IsAPolynomialAsWritten(@base, x),
                    _ => false,
                };
        }

        /// <summary>
        /// Whether <paramref name="number"/>, with no symbol in it, is over the share <see cref="RelativeResidualTolerance"/>
        /// of the largest value of any part of it.
        /// </summary>
        internal static bool IsLargeBesideEveryValueIn(Entity number)
            => number.Evaled is Complex { IsFinite: true } value
               && value.Abs().EDecimal.GreaterThan(LargestValueIn(number).Multiply(RelativeResidualTolerance));

        /// <summary>
        /// Whether a root whose residual reads as large beside the terms of <paramref name="equation"/> has, read
        /// with the digits the cancellation inside those terms takes, a root of the equation within its rounding:
        /// false where the reading at the working digits could not be rounding, or where the digits show no root
        /// near it, and null where those digits are past <see cref="MostRisenDigits"/>, which cannot tell.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The terms the residual is read beside are those of the sum the equation is, each evaluated whole, and a
        /// term can be a value that is itself a sum cancelling at the root: in <c>|x^3 - 10 x + 10^-70| = 10^-71</c>,
        /// <c>x^3</c> and <c>10 x</c> are near 31.6 at the roots near <c>±sqrt(10)</c> and cancel to about
        /// <c>10^-70</c>, which evaluation takes for zero below about half its digits beside 31.6. The modulus read as
        /// <c>10^-70</c>, the residual as <c>9 10^-71</c> against terms of <c>10^-71</c>, and the four true roots near
        /// <c>±3.16</c> were dropped as spurious, which answered the equation with <c>{ }</c>. Rounding is relative to
        /// the largest value anywhere in the tree, so a residual under half the digits beside that value is no
        /// evidence; a spurious root leaves a whole quantity, 2 pi i or the difference between -3 and 9, and is
        /// dropped as before.
        /// </para>
        /// <para>
        /// Where the residual is under that rounding, the equation is read again without downcasting, with digits
        /// enough that the largest value's rounding is far under the terms, and where the root is a decimal it is
        /// taken by Newton's method from where it was found. It is a root where the residual there is a hundredth
        /// of the terms or less, at a point within half the working digits of the root, which is then kept as it was
        /// found. An exact root is read at its value to those digits, and not moved. A root of <c>|x^3 - 10 x + 10^-150| = 10^-151</c> is <c>10^-152</c> from the other near it, closer
        /// than a hundred digits tell, and the root found to a hundred digits leaves <c>10^-98</c> at any number of
        /// digits; the root it rounds is a step away. A decimal that comes of a rewrite and is none stays none: at
        /// every point near a root of <c>x^3 - 10 x = -10^-71</c>, <c>|x^3 - 10 x| + 10^-71</c> is no less than
        /// <c>10^-71</c>, which is one of its terms.
        /// https://github.com/asc-community/AngouriMath/issues/2783
        /// </para>
        /// </remarks>
        private static bool? HasARootWithinItsRounding(Entity equation, Variable x, Entity root, Entity substituted)
        {
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            if (substituted.Vars.Any() || context.Precision.IsZero || !context.Precision.CanFitInInt32()
                || substituted.Evaled is not Complex { IsFinite: true } residual)
                return false;
            var precision = context.Precision.ToInt32Unchecked();
            var share = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(precision / 2)));
            var largestValue = LargestValueIn(substituted);
            var unused = false;
            var terms = LargestTerm(substituted, ref unused);
            if (terms.IsZero || largestValue.IsZero || residual.Abs().EDecimal.GreaterThan(largestValue.Multiply(share).Multiply(RoundingCushion)))
                return false;
            var lost = DecimalOrder(largestValue) - DecimalOrder(terms);
            if (lost > MostRisenDigits)
                return null;
            var digits = precision + (int)System.Math.Max(0, lost) + PolishingMargin;
            var exact = IsExact(root);
            // An exact root is read at the digits, but answered with the value it has at the working ones, so one whose
            // formula cancels past those is no answer: x^4 - 10 x^2 - |x| + 10^-50 has a root near 10^-50 that a formula
            // writes exactly and evaluates to 1.03e-50. https://github.com/asc-community/AngouriMath/issues/2777
            var atTheWorkingDigits = exact && root.Evaled is Complex { IsFinite: true } working ? working.RealPart.EDecimal : null;
            Entity? derivative = null;
            using var _ = MathS.Settings.DowncastingEnabled.Set(false);
            using var __ = MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(context).WithPrecision(digits));
            // A root written with radicals of complex numbers, as Cardano's formula writes three real roots, evaluates
            // with an imaginary part the digits leave, which is no part of a real root.
            if (root.Evaled is not Complex { IsFinite: true } start
                || start.ImaginaryPart.EDecimal.Abs().CompareTo(start.RealPart.EDecimal.Abs().Multiply(share)) > 0)
                return false;
            var radius = start.RealPart.EDecimal.Abs().Multiply(share);
            if (exact && (atTheWorkingDigits is null || atTheWorkingDigits.Subtract(start.RealPart.EDecimal).Abs().CompareTo(radius) > 0))
                return false;
            var at = start.RealPart.EDecimal;
            for (var step = 0; ; step++)
            {
                var afresh = equation.Substitute(x, Real.Create(at));
                if (afresh.Evaled is not Complex { IsFinite: true } value || !value.ImaginaryPart.EDecimal.IsZero)
                    return false;
                var termsHere = LargestTerm(afresh, ref unused);
                if (value.RealPart.EDecimal.Abs().CompareTo(termsHere.Multiply(RelativeResidualTolerance)) <= 0)
                    return true;
                if (exact || step == PolishingSteps)
                    return false;
                derivative ??= equation.Differentiate(x);
                if (derivative.Substitute(x, Real.Create(at)).Evaled is not Complex { IsFinite: true } slope
                    || !slope.ImaginaryPart.EDecimal.IsZero || slope.RealPart.EDecimal.IsZero)
                    return false;
                at = at.Subtract(value.RealPart.EDecimal.Divide(slope.RealPart.EDecimal, MathS.Settings.DecimalPrecisionContext), MathS.Settings.DecimalPrecisionContext);
                if (at.Subtract(start.RealPart.EDecimal).Abs().CompareTo(radius) > 0)
                    return false;
            }
        }

        /// <summary>
        /// The largest modulus of a number anywhere in <paramref name="expression"/>, a tree with no symbol in it: of
        /// each node's value, which is what the rounding of the whole is relative to.
        /// </summary>
        private static EDecimal LargestValueIn(Entity expression)
        {
            var largest = expression.Evaled is Complex { IsFinite: true } value ? value.Abs().EDecimal : EDecimal.Zero;
            // A number a power is raised to is no value of the tree's: the -71 of 10^-71 is not a term near 71.
            if (expression is Powf(var @base, Number))
                return EDecimal.Max(largest, LargestValueIn(@base));
            var children = expression.DirectChildren;
            for (var i = 0; i < children.Count; i++)
                largest = EDecimal.Max(largest, LargestValueIn(children[i]));
            return largest;
        }

        /// <summary>The decimal order of <paramref name="value"/>, not zero: e with 10^e &lt;= |value| &lt; 10^(e + 1).</summary>
        private static long DecimalOrder(EDecimal value)
        {
            var order = value.Exponent.Add(value.UnsignedMantissa.GetDigitCountAsEInteger()).Subtract(1);
            return order.CanFitInInt64() ? order.ToInt64Unchecked() : order.Sign > 0 ? long.MaxValue / 2 : long.MinValue / 2;
        }

        /// <summary>
        /// How far above half the working digits beside the largest value in a tree a residual may be and still be
        /// read as what rounding left of it, by <see cref="HasARootWithinItsRounding"/>.
        /// </summary>
        [ConstantField] private static readonly EDecimal RoundingCushion = EDecimal.FromInt32(100);

        /// <summary>The Newton steps <see cref="HasARootWithinItsRounding"/> takes from a decimal root.</summary>
        private const int PolishingSteps = 6;

        /// <summary>The digits <see cref="HasARootWithinItsRounding"/> reads past those the cancellation takes.</summary>
        private const int PolishingMargin = 20;

        /// <summary>
        /// Whether <paramref name="expression"/> has a decimal in it that was worked out, as
        /// <see cref="IsAWrittenInteger"/> tells one from an integer written with more digits than
        /// downcasting reads; the most digits of a number in it, by <see cref="DigitCount"/>; and the span
        /// of the sizes of the numbers it is written with, in decimal orders: how many the largest is above
        /// one and the smallest below it, added, a number raised to a whole power past
        /// <see cref="FewWrittenDigits"/> counted as the power of its size; and from those, the digits past the
        /// working ones a residual with them in may take to tell from zero.
        /// </summary>
        /// <remarks>
        /// That reach is twice the orders above one and twice the more of those below one and those above:
        /// a quadratic's terms have twice the orders of its numbers, and what it leaves can be as small as the
        /// square of the smallest number in it, which a difference of numbers <c>s</c> orders above one makes as
        /// small as <c>10^-s</c>, as <c>P - Q sqrt(2) = 1 / (P + Q sqrt(2))</c> is. With
        /// <c>(1 + sqrt(2))^160 = P + Q sqrt(2)</c>, near <c>10^61</c>, that is 246 digits. It is the cost of
        /// every true root whose numbers are large or small, whose enclosure holds zero at every step: four
        /// times the span, the exact roots of <c>-1 - i + i x + (-1 + (2 + i) x) sgn(3x - 2) = 0</c> with
        /// <c>x</c> written <c>10^-30 x</c>, whose numbers span 190 orders, were enclosed to 860 digits, and the
        /// solve took three times as long.
        /// </remarks>
        private static (bool HasAWorkedOutDecimal, int MostDigits, int WrittenDigits, int Reach) SizeOf(Entity expression)
        {
            var hasADecimal = false;
            var mostDigits = 0;
            long above = 0, below = 0;
            foreach (var node in expression.Nodes)
                switch (node)
                {
                    case Complex number:
                        hasADecimal |= !IsAWrittenInteger(number.RealPart) || !IsAWrittenInteger(number.ImaginaryPart);
                        mostDigits = System.Math.Max(mostDigits, System.Math.Max(DigitCount(number.RealPart), DigitCount(number.ImaginaryPart)));
                        foreach (var part in new[] { number.RealPart, number.ImaginaryPart })
                            if (OrderOf(part) is { } order)
                                (above, below) = (System.Math.Max(above, order + 1), System.Math.Max(below, -order));
                        break;
                    case Powf(var @base, Integer power) when power.EInteger.Abs().CompareTo(FewWrittenDigits) > 0 && !@base.Vars.Any()
                                                            && power.EInteger.CanFitInInt32()
                                                            && @base.Evaled is Complex value && OrderOf(value.Abs()) is { } baseOrder:
                        // |base|^k is within k orders of 10^(k e), e the order of the base.
                        var k = (long)power.EInteger.ToInt32Unchecked();
                        var orders = System.Math.Abs(k) * System.Math.Max(System.Math.Abs(baseOrder), System.Math.Abs(baseOrder + 1));
                        if (baseOrder >= 0 == k > 0)
                            above = System.Math.Max(above, orders);
                        else
                            below = System.Math.Max(below, orders);
                        break;
                    // The distance of an error function from the limit it tends to, which a discriminant past its
                    // cancellation is written with: erfc(28), near 10^-343, is written with two digits, and over the
                    // reals the roots sqrt(2) -+ sqrt(erfc(28)) i of x^2 - 2 sqrt(2) x + 3 - erf(28) were kept.
                    // https://github.com/asc-community/AngouriMath/issues/2891
                    case Erfcf(var argument) when !argument.Vars.Any() && node.Evaled is Complex value && OrderOf(value.RealPart) is < 0 and var order:
                        below = System.Math.Max(below, -order);
                        break;
                }
            var span = above + below;
            var reach = 2 * (above + System.Math.Max(above, below));
            return (hasADecimal, mostDigits, span > int.MaxValue ? int.MaxValue : (int)span, reach > int.MaxValue ? int.MaxValue : (int)reach);

            // The decimal order of a part: e with 10^e <= |part| < 10^(e + 1), null for zero or no number.
            static long? OrderOf(Real part)
            {
                if (part is Rational rational)
                {
                    if (rational.ERational.IsZero)
                        return null;
                    var order = rational.ERational.Numerator.Abs().GetDigitCountAsEInteger().Subtract(rational.ERational.Denominator.GetDigitCountAsEInteger());
                    return order.CanFitInInt32() ? order.ToInt32Unchecked() : null;
                }
                if (!part.EDecimal.IsFinite || part.EDecimal.IsZero)
                    return null;
                var adjusted = part.EDecimal.Exponent.Add(part.EDecimal.UnsignedMantissa.GetDigitCountAsEInteger()).Subtract(1);
                return adjusted.CanFitInInt32() ? adjusted.ToInt32Unchecked() : null;
            }
        }

        /// <summary>
        /// Whether <paramref name="part"/> is exact, or a decimal holding an integer digit for digit, with no
        /// exponent: the integer as it was written.
        /// </summary>
        /// <remarks>
        /// An integer of more digits than half the working precision is parsed as a decimal, since
        /// evaluation cannot round it onto an integer (https://github.com/asc-community/AngouriMath/issues/2615),
        /// so an equation with <c>(1 + sqrt(2))^160 = P + Q sqrt(2)</c> in it has <c>P</c> and <c>Q</c> as
        /// decimals, and its roots, <c>(-(P - Q sqrt(2)) +- 2 sqrt(3)) / 2</c> with <c>b^2 + 12</c> read as
        /// <c>12</c>, were never enclosed. Such a decimal is the number it says, and a residual with it is
        /// enclosed as that number. One a solver worked out is not: rounded, it has the working digits, or a
        /// part below its point, and a root of an equation with it in is only as accurate as it. The roots of
        /// the univariate equations a Groebner basis is solved through have the decimals of the roots already
        /// put in, and enclosed exactly, each of those was a residual the rounding left and none the solve
        /// did: <c>-3 - x + 3 x^2 - 3 sgn(-x) - 3 Im(x) = 0</c> with <c>x</c> written <c>10^12 x</c> was left
        /// unsolved.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2448">#2448</a>
        /// </remarks>
        private static bool IsAWrittenInteger(Real part)
        {
            if (part is Rational)
                return true;
            // An integer parsed is held digit for digit, with no exponent; a number worked out is rounded to
            // the working digits, which below one leaves it a part below its point and above them an exponent.
            return part.EDecimal.IsFinite && part.EDecimal.Exponent.IsZero;
        }

        /// <summary>The angles a family a modulus is inverted into is judged at: it is dropped where no member at them with a value is a root.</summary>
        [ConstantField] private static readonly Entity[] Angles = { 0, MathS.pi / 2, MathS.pi, -MathS.pi / 2, MathS.pi / 4, 3 * MathS.pi / 4, 1, 2 };

        /// <summary>
        /// Whether every <paramref name="x"/> in <paramref name="equation"/> is inside a modulus, and
        /// every modulus with <paramref name="x"/> in it, outermost, is the same one.
        /// </summary>
        private static bool HasXOnlyInsideOneModulus(Entity equation, Variable x)
        {
            Entity? modulus = null;
            bool Walk(Entity node)
            {
                if (node is Absf && node.ContainsNode(x))
                {
                    modulus ??= node;
                    return modulus == node;
                }
                if (node == x)
                    return false;
                var children = node.DirectChildren;
                for (var i = 0; i < children.Count; i++)
                    if (!Walk(children[i]))
                        return false;
                return true;
            }
            return Walk(equation) && modulus is not null;
        }

        /// <summary>What <see cref="WithoutSpuriousRoots"/> does with a root.</summary>
        private enum RootVerdict
        {
            /// <summary>Kept: nothing shows it is not a root.</summary>
            Kept,
            /// <summary>Dropped: it came of a rewrite that widened the domain, and fails the equation as written.</summary>
            Spurious,
            /// <summary>
            /// Declines the equation. The root has only exact numbers in it, so it is a root only
            /// where its residual is exactly zero, and an interval enclosing the residual leaves
            /// zero out, however small the residual is next to the terms. That the check above
            /// passed it means rounding reached the solve, which can have lost a true root as well
            /// as made this one, so it is not dropped, which would answer an incomplete set. In
            /// <c>x^2 + (P - Q sqrt(2)) x - 3</c>, with <c>(1 + sqrt(2))^70 = P + Q sqrt(2)</c>,
            /// downcasting reads <c>b^2 + 12</c> as <c>12</c>, and the roots came back as
            /// <c>(-b +- 2 sqrt(3)) / 2</c>, each leaving <c>-b^2 / 4</c>, about <c>-6.4e-55</c>, against
            /// terms near <c>3</c>. Rounding reaches an exact solve through downcasting, which v3
            /// removes; the decline is to be reconsidered then, and the check kept.
            /// <a href="https://github.com/asc-community/AngouriMath/issues/2448">#2448</a>,
            /// <a href="https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225">#1019</a>
            /// </summary>
            ShownNotARoot,
        }

        /// <summary>Whether <paramref name="entity"/> has no number in it that is not exact.</summary>
        internal static bool IsExact(Entity entity)
            => !entity.Nodes.Any(node => node is Number { IsExact: false });

        /// <summary>
        /// Whether an interval enclosing <paramref name="residual"/>, a number with no symbol in
        /// it, leaves out zero. Interval arithmetic rounds each bound outward, so that is a proof
        /// and not an estimate; an interval that holds zero, or that cannot be worked out, proves
        /// nothing either way.
        /// </summary>
        /// <remarks>
        /// To as many decimal places as evaluation works to significant digits: a residual under
        /// that is what the tolerance takes for zero whatever the terms are, and one that
        /// evaluation took for zero above it is under about half of the digits next to its terms.
        /// The digits are significant ones, so where the terms are large the first interval is wider than that,
        /// and it is worked out once more with the digits the terms take besides: with
        /// <c>(1 + sqrt(2))^140</c> in the coefficients the terms are near <c>1e107</c>, and the
        /// residual <c>-2</c> is inside an interval of a hundred digits.
        /// </remarks>
        internal static bool IsShownNotZero(Entity residual) => ExcludesZero(residual, out _) is true;

        /// <summary>
        /// Whether an interval enclosing <paramref name="residual"/> leaves out zero, as
        /// <see cref="IsShownNotZero"/> works it out; <see langword="false"/> where it holds zero,
        /// and <see langword="null"/> where no interval can be worked out.
        /// </summary>
        private static bool? ExcludesZero(Entity residual, out Numerics.PreciseComplexInterval? excluding)
        {
            excluding = null;
            var digits = IntervalDigits();
            if (Numerics.PreciseEvaluation.Of(residual, digits) is not { } enclosure)
                return null;
            if (Excludes(enclosure))
            {
                excluding = enclosure;
                return true;
            }
            var width = PeterO.Numbers.EDecimal.Max(
                enclosure.Re.High.Subtract(enclosure.Re.Low), enclosure.Im.High.Subtract(enclosure.Im.Low));
            if (width.IsZero)
                return false;
            // The decimal exponent of the width: how many more digits put it under 10^-digits.
            // Ten or fewer are what rounding leaves of terms near one, which is every residual whose
            // terms are not large, and are not worth a second evaluation.
            var magnitude = width.Exponent.Add(width.UnsignedMantissa.GetDigitCountAsEInteger()).Subtract(1);
            var more = magnitude.Add(digits);
            if (more.CompareTo(10) <= 0)
                return false;
            if (!more.CanFitInInt32() || more.ToInt32Unchecked() > MostMoreDigits)
                more = MostMoreDigits;
            if (Numerics.PreciseEvaluation.Of(residual, digits + more.ToInt32Unchecked()) is not { } finer || !Excludes(finer))
                return false;
            excluding = finer;
            return true;

            static bool Excludes(Numerics.PreciseComplexInterval enclosure)
                => enclosure.Re.Mignitude.Sign > 0 || enclosure.Im.Mignitude.Sign > 0;
        }

        /// <summary>
        /// The decimal places <see cref="IsShownNotZero"/> first encloses a residual to: as many as
        /// evaluation works to significant digits.
        /// </summary>
        private static int IntervalDigits()
        {
            var precision = MathS.Settings.DecimalPrecisionContext.Value.Precision;
            return precision.IsZero || !precision.CanFitInInt32() ? 100 : System.Math.Max(precision.ToInt32Unchecked(), 30);
        }

        /// <summary>
        /// Whether <paramref name="substituted"/>, a residual in a tree of its own whose largest number has
        /// <paramref name="mostDigits"/> digits, evaluated without downcasting, is further from zero than
        /// rounding leaves of a true root's: only such a residual is enclosed by <see cref="IsShownNotZero"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The evaluation is what keeps the common case cheap. An interval evaluation of each exact
        /// root was twice the allocation of solving <c>x^2 + x + 1</c>, whose roots leave <c>0</c>
        /// here and are not enclosed; this costs about a tenth of that.
        /// </para>
        /// <para>
        /// Without downcasting, because downcasting is what made the roots wrong, and it reads what
        /// such a root leaves as zero too: <c>-b^2 / 4</c> evaluates to <c>0</c> with it, and to
        /// <c>-6.4e-55</c> without. A fresh tree, since <see cref="Entity.Evaled"/> keeps a value
        /// with the precision it was computed at and not with this setting. With the digits of the
        /// largest number in the tree besides, where those are more than ten: at
        /// <c>(1 + sqrt(2))^140 = P + Q sqrt(2)</c>, <c>P - Q sqrt(2)</c> is <c>2.6e-54</c> with
        /// <c>P</c> near <c>1.9e53</c>, which takes 108 digits to tell from zero.
        /// </para>
        /// </remarks>
        private static bool IsAboveTheIntervalFloor(Entity substituted, int mostDigits)
        {
            var digits = IntervalDigits();
            Entity value;
            using (MathS.Settings.DowncastingEnabled.Set(false))
                if (mostDigits > 10)
                    using (MathS.Settings.DecimalPrecisionContext.Set(
                        MathS.Settings.DecimalPrecisionContext.Value.WithPrecision(digits + System.Math.Min(mostDigits, MostMoreDigits))))
                        value = substituted.Evaled;
                else
                    value = substituted.Evaled;
            if (value is not Complex residual)
                return false;
            var floor = EDecimal.Create(EInteger.One, EInteger.FromInt32(TrueRootFloorDigits - digits));
            return residual.RealPart.EDecimal.Abs().GreaterThan(floor) || residual.ImaginaryPart.EDecimal.Abs().GreaterThan(floor);
        }

        /// <summary>
        /// The decimal digits <paramref name="part"/> is written with: those of the numerator or the
        /// denominator of a rational, and of a decimal the digits of its mantissa or the places from
        /// its point to its first digit, whichever are more.
        /// </summary>
        private static int DigitCount(Real part)
        {
            EInteger count;
            if (part is Rational rational)
                count = EInteger.Max(rational.ERational.Numerator.Abs().GetDigitCountAsEInteger(),
                    rational.ERational.Denominator.GetDigitCountAsEInteger());
            else if (part.EDecimal.IsFinite && !part.EDecimal.IsZero)
            {
                var value = part.EDecimal;
                var mantissa = value.UnsignedMantissa.GetDigitCountAsEInteger();
                count = EInteger.Max(mantissa, value.Exponent.Add(mantissa).Abs());
            }
            else
                return 0;
            return count.CanFitInInt32() ? count.ToInt32Unchecked() : int.MaxValue;
        }

        /// <summary>
        /// Whether an interval enclosing <paramref name="residual"/>, a number with no symbol in it,
        /// leaves out zero at some number of digits up to the reach <see cref="SizeOf"/> works out from the
        /// numbers it is written with, beyond those <see cref="IntervalDigits"/> start from; never where
        /// a decimal in it was worked out, which is only as accurate as what worked it out.
        /// </summary>
        /// <remarks>
        /// <para>
        /// What rounding leaves of a root's residual is no smaller in absolute terms than the
        /// digits the evaluation drops, and those are the size of the terms beyond the working
        /// precision; what a root the solve got wrong leaves can be smaller than either, since it is
        /// the size of whatever the downcasting took for zero. <see cref="IsShownNotZero"/> gives the
        /// terms their digits once, which is not enough where the residual is smaller than the
        /// rounding of the terms: with <c>(1 + sqrt(2))^160 = P + Q sqrt(2)</c> and
        /// <c>b = P - Q sqrt(2)</c>, near <c>1.1e-61</c>, the roots of <c>x^2 + b x - 3</c> were
        /// answered with <c>b^2 + 12</c> read as <c>12</c>, and leave <c>b^2 / 4</c>, about
        /// <c>8.1e-124</c>, against terms near <c>1.9e123</c>: 246 digits tell it from zero, and the
        /// enclosure stopped at 224.
        /// </para>
        /// <para>
        /// So the digits are doubled until the enclosure leaves zero out, as far as a bound set by the
        /// orders the numbers in the tree span, written or raised to an integer power: a residual built
        /// from numbers within <c>s</c> orders of one in a polynomial of low degree is a nonzero
        /// algebraic number whose size, and whose terms', are within a few times <c>s</c> orders of
        /// one. A true root's enclosure holds zero at every step, so the bound is what such a root
        /// costs, and it is met only where the numbers are large or small: where they span
        /// <see cref="FewWrittenDigits"/> orders or fewer, nothing is evaluated here.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2448">#2448</a>,
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225">#1019</a>
        /// </para>
        /// </remarks>
        internal static bool IsShownNotZeroAsTheDigitsRise(Entity residual)
            => SizeOf(residual) is { HasAWorkedOutDecimal: false } size && IsShownNotZeroAsTheDigitsRise(residual, size.WrittenDigits, size.Reach);

        /// <summary>The most digits a number in <paramref name="expression"/> is written with, by <see cref="SizeOf"/>.</summary>
        internal static int MostDigitsWritten(Entity expression) => SizeOf(expression).MostDigits;

        /// <summary>
        /// The orders the numbers <paramref name="expression"/> is written with span, by <see cref="SizeOf"/>, a number
        /// raised to a whole power counted as the power of its size: <c>(sqrt(2) - 1)^700</c>, near <c>10^(-268)</c>, is
        /// written with three digits and counted as 700 orders.
        /// </summary>
        internal static int OrdersSpanned(Entity expression) => SizeOf(expression).WrittenDigits;

        /// <summary>
        /// Whether an interval enclosing <paramref name="value"/>, a number with no symbol in it, leaves out
        /// zero at some number of digits up to the reach <see cref="SizeOf"/> works out, or up to twice the
        /// digits of the longest number it is written with, whichever is more; never where a decimal in it
        /// was worked out, nor where every number in it is written with <see cref="FewWrittenDigits"/> or fewer.
        /// </summary>
        /// <remarks>
        /// <see cref="IsShownNotZeroAsTheDigitsRise(Entity)"/> reaches as far as the sizes of the numbers
        /// span, which is what a residual made of large or small numbers needs. A quantity a formula
        /// branches on can instead be small because the numbers it is written with are close, each held
        /// to many digits near one: the roots <c>a</c> and <c>a +- 10^(-100)</c> make the <c>D0</c> of
        /// Cardano's formula <c>3 10^(-200)</c>, from coefficients written with two hundred digits that are
        /// all near one, and a product of two such numbers cancels to twice their digits.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </remarks>
        internal static bool IsShownNotZeroToTheDigitsWritten(Entity value)
        {
            if (risingDigitsOff > 0 || SizeOf(value) is not { HasAWorkedOutDecimal: false } size || size.MostDigits <= FewWrittenDigits)
                return false;
            var start = IntervalDigits();
            var most = start + System.Math.Min(System.Math.Max(size.Reach, 2 * size.MostDigits), MostRisenDigits);
            for (var digits = FirstOfTheRise(start + size.WrittenDigits, most); ; digits = System.Math.Min(2 * digits, most))
            {
                if (Numerics.PreciseEvaluation.Of(value, digits) is { } enclosure
                    && (enclosure.Re.Mignitude.Sign > 0 || enclosure.Im.Mignitude.Sign > 0))
                    return true;
                if (digits >= most)
                    return false;
            }
        }

        /// <summary>
        /// <see cref="IsShownNotZeroAsTheDigitsRise(Entity)"/>, with <paramref name="size"/> the orders the
        /// numbers <paramref name="residual"/> is written with span and <paramref name="reach"/> the digits past
        /// the working ones to enclose it to at most, as <see cref="SizeOf"/> works them out.
        /// </summary>
        private static bool IsShownNotZeroAsTheDigitsRise(Entity residual, int size, int reach)
        {
            if (size <= FewWrittenDigits || risingDigitsOff > 0)
                return false;
            var start = IntervalDigits();
            var most = start + System.Math.Min(reach, MostRisenDigits);
            for (var digits = FirstOfTheRise(start + size, most); ; digits = System.Math.Min(2 * digits, most))
            {
                if (Numerics.PreciseEvaluation.Of(residual, digits) is { } enclosure
                    && (enclosure.Re.Mignitude.Sign > 0 || enclosure.Im.Mignitude.Sign > 0))
                    return true;
                if (digits >= most)
                    return false;
            }
        }

        /// <summary>
        /// Where digits rising from <paramref name="first"/> to <paramref name="most"/> start: at the most, where the
        /// first is more than two thirds of it, as a residual enclosed to 4099 digits and then to 4100 cost twice.
        /// </summary>
        private static int FirstOfTheRise(int first, int most) => 3 * first > 2 * most ? most : System.Math.Min(first, most);

        /// <summary>
        /// Whether an interval enclosing <paramref name="root"/>, a number with no symbol in it, leaves 0 out of
        /// its imaginary part at some number of digits up to a reach set by the numbers it is written with, as
        /// <see cref="IsShownNotZeroAsTheDigitsRise(Entity)"/> encloses a residual; never where a decimal in it
        /// was worked out.
        /// </summary>
        /// <remarks>
        /// A root that is not real but is within <c>10^-100</c> of the axis encloses with an imaginary part that
        /// holds 0, as a real root written through non-real intermediates does. Its imaginary part is that
        /// small only where the numbers it is written with are large, small, or written with many digits:
        /// <c>sqrt(2) -+ 10^-150 i</c>, the roots of <c>x^2 - 2 sqrt(2) x + 2 + 10^-300</c>, and
        /// <c>0.7071... -+ 4.1e-121 i</c>, two roots of <c>x^3 - 3/2 x + (2 + 10^-240) / (2 sqrt(2))</c>, whose
        /// <c>2 + 10^-240</c> has 241 digits. So the digits start past those the numbers take, and double as
        /// far as twice them, or as the reach <see cref="SizeOf"/> works out where that is further. A real
        /// root holds 0 at every step, so that is what it costs; with numbers of <see cref="FewWrittenDigits"/>
        /// digits or fewer nothing is evaluated here, which keeps the real roots of a cubic or a quartic with
        /// small coefficients, written through non-real intermediates, free of it.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// <para>
        /// A root with no interval, where an argument of a logarithm or a power is enclosed across the negative
        /// real axis, is not real where it is shown not real on each side of each: a cluster of roots closer
        /// than the working digits answered by Ferrari's formula has such roots, and over the reals the four
        /// roots of a quartic with the roots <c>sqrt(2) -+ 10^-100</c> and <c>1 -+ 10^-100 i</c> were all answered.
        /// The powers its roots share are worked out once for each number of digits.
        /// https://github.com/asc-community/AngouriMath/issues/2913
        /// </para>
        /// <para>
        /// The size of a power or a product is also read from its value, by <see cref="OrdersOfTheProducts"/>: a number
        /// is as small when it is a power of a power, each written to the tenth, and over the reals the roots
        /// <c>sqrt(2) -+ (sqrt(2) - 1)^300 i</c> of <c>x^2 - 2 sqrt(2) x + 2 + (((sqrt(2) - 1)^10)^10)^6</c>, about
        /// <c>10^-115</c> off the axis, were kept.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </para>
        /// </remarks>
        private static bool IsShownNotRealAsTheDigitsRise(Entity root)
        {
            if (root.Vars.Any() || risingDigitsOff > 0 || SizeOf(root) is not { HasAWorkedOutDecimal: false } size)
                return false;
            var (above, below) = OrdersOfTheProducts(root);
            var written = (int)System.Math.Max(System.Math.Max(size.WrittenDigits, size.MostDigits), System.Math.Min(above + below, MostRisenDigits));
            if (written <= FewWrittenDigits)
                return false;
            var start = IntervalDigits();
            var reach = System.Math.Max(size.Reach, 2 * (above + System.Math.Max(above, below)));
            var most = start + (int)System.Math.Min(System.Math.Max(reach, 2L * written), MostRisenDigits);
            using var sharing = Numerics.PreciseEvaluation.SharingPowers();
            for (var digits = FirstOfTheRise(start + System.Math.Min(written, MostRisenDigits), most); ; digits = System.Math.Min(2 * digits, most))
            {
                if (Numerics.PreciseEvaluation.Of(root, digits) is { IsFinite: true } enclosure
                        ? enclosure.Im.Mignitude.Sign > 0
                        : Numerics.PreciseEvaluation.OnEachSideOfTheCuts(root, digits, MostSidesOfTheCuts) is { } values
                          && values.All(value => value.Im.Mignitude.Sign > 0))
                    return true;
                if (digits >= most)
                    return false;
            }
        }

        /// <summary>
        /// The decimal orders above one and below it of the largest and the smallest product, quotient or power
        /// in <paramref name="root"/>, a number with no symbol in it, each order worked out from those of its
        /// operands: <see cref="SizeOf"/> reads a power's size from a whole exponent written with more than
        /// <see cref="FewWrittenDigits"/> digits, and <c>(((sqrt(2) - 1)^10)^10)^6</c>, near <c>10^-230</c>, is
        /// three powers to the tenth or less, as <c>((sqrt(2) - 1)^10)^10 ((sqrt(3) - 1)^10)^10 ((2 - sqrt(3))^10)^10</c>,
        /// near <c>10^-109</c>, is a product of three. Each is at most <see cref="MostRisenDigits"/>, as far as
        /// it is read.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Only the value of anything else is read, a sum among them, and as no smaller than
        /// <c>10^-</c><see cref="FewWrittenDigits"/>: a sum that is 0, as one in a real root through non-real
        /// intermediates can be, is worked out as what rounding leaves of it, and a product with it read by its
        /// value would raise the digits for that root, which holds 0 at each.
        /// </para>
        /// <para>
        /// A sum of real terms that evaluates to less than that is read by <see cref="OrderOfASumPastTheDigits"/>
        /// instead, as small as an enclosure of it alone shows it to be: <c>8 - 4 (3 - erf(25))</c>, near
        /// <c>-3.3 10^-273</c>, is a sum of ordinary numbers, and over the reals the roots
        /// <c>sqrt(2) -+ 2.9 10^-137 i</c> of <c>x^2 - 2 sqrt(2) x + 2 + (1 - erf(25))</c> were kept.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </para>
        /// </remarks>
        private static (long Above, long Below) OrdersOfTheProducts(Entity root)
        {
            double above = 0, below = 0;
            OrderOf(root);
            return ((long)System.Math.Min(System.Math.Ceiling(above), MostRisenDigits), (long)System.Math.Min(System.Math.Ceiling(below), MostRisenDigits));

            // log10 of the size of node, or null where it is 0 or not known.
            double? OrderOf(Entity node)
            {
                double? order = node switch
                {
                    Complex number => Log10OfTheSizeOf(number.Abs().EDecimal),
                    Mulf(var left, var right) => OrderOf(left) + OrderOf(right),
                    Divf(var left, var right) => OrderOf(left) - OrderOf(right),
                    Powf(var @base, var exponent) => OfThePower(@base, exponent),
                    _ => OfTheValue(node),
                };
                if (node is Mulf or Divf or Powf && order is { } found && !double.IsNaN(found))
                    (above, below) = (System.Math.Max(above, found), System.Math.Max(below, -found));
                return order is { } known && !double.IsNaN(known) && !double.IsInfinity(known) ? known : null;
            }

            // A real power multiplies the order of its base.
            double? OfThePower(Entity @base, Entity exponent)
            {
                var ofTheBase = OrderOf(@base);
                OrderOf(exponent);
                return ofTheBase is { } order && exponent.Evaled is Complex { ImaginaryPart.IsZero: true } power
                    ? order * power.RealPart.EDecimal.ToDouble() : null;
            }

            // A sum or a function, whose operands are read for their products, by its value.
            double? OfTheValue(Entity node)
            {
                foreach (var operand in node.DirectChildren)
                    OrderOf(operand);
                if (node is Sumf or Minusf && OrderOfASumPastTheDigits(node) is { } cancelled)
                {
                    below = System.Math.Max(below, -cancelled);
                    return cancelled;
                }
                return node.Evaled is Complex value && Log10OfTheSizeOf(value.Abs().EDecimal) is { } ofTheValue
                    ? System.Math.Max(ofTheValue, -FewWrittenDigits) : null;
            }
        }

        /// <summary>
        /// The decimal order of <paramref name="sum"/>, a sum of real terms that evaluates to under
        /// <c>10^-</c><see cref="FewWrittenDigits"/>, from an enclosure of it alone that leaves 0 out, in as many
        /// more digits as it takes, up to <see cref="MostRisenDigits"/> more; <see langword="null"/> where it
        /// evaluates to more, where none does, as for a sum that is 0, or where it has no real enclosure.
        /// </summary>
        /// <remarks>
        /// Read for <see cref="OrdersOfTheProducts"/>: what a sum of ordinary terms such as <c>1 - erf(25)</c>
        /// evaluates to past the working digits is rounding, so its size is not read from that value.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </remarks>
        private static double? OrderOfASumPastTheDigits(Entity sum)
        {
            if (sum.Evaled is not Real { EDecimal: var value } || value.Abs().CompareTo(BelowFewWrittenDigits) >= 0)
                return null;
            var start = IntervalDigits();
            for (var digits = start; ; digits = System.Math.Min(2 * digits, start + MostRisenDigits))
            {
                if (Numerics.PreciseEvaluation.Of(sum, digits) is not { IsFinite: true, IsReal: true } enclosure)
                    return null;
                if (enclosure.Re.Mignitude.Sign > 0)
                    return Log10OfTheSizeOf(enclosure.Re.Magnitude);
                if (digits >= start + MostRisenDigits)
                    return null;
            }
        }

        /// <summary>
        /// The sign of <paramref name="value"/>, a real number with no symbol in it: exactly where it simplifies to a
        /// number, else from an enclosure in doubles that leaves 0 out, else 0 where it simplifies to 0, else from an
        /// enclosure in decimals that leaves 0 out at as many digits as it takes, doubling from the working ones up to
        /// <see cref="RisenDigitsForASign"/> more, as <see cref="OrderOfASumPastTheDigits"/> encloses a sum;
        /// <see langword="null"/> where none of those settles it.
        /// </summary>
        /// <remarks>
        /// For a condition that has to say the mathematics rather than the digits: a value read from a decimal
        /// evaluation can miss an exact 0 by a residual, as the imaginary part of a derivative through
        /// <c>(-3)^(-1/2)</c> does, and a bound on that residual makes the answer depend on the precision.
        /// https://github.com/asc-community/AngouriMath/issues/2819
        /// </remarks>
        internal static int? SignAsTheDigitsRise(Entity value)
        {
            if (value.InnerSimplified is Real { EDecimal: var exact })
                return exact.Sign;
            if (Numerics.IntervalEvaluation.Of(value) is { IsReal: true, Re.Mignitude: > 0 } inDoubles)
                return System.Math.Sign(inDoubles.Re.Low);
            if (value.Simplify() == Integer.Zero)
                return 0;
            var start = IntervalDigits();
            for (var digits = start; ; digits = System.Math.Min(2 * digits, start + RisenDigitsForASign))
            {
                if (Numerics.PreciseEvaluation.Of(value, digits) is not { IsFinite: true, IsReal: true } enclosure)
                    break;
                if (enclosure.Re.Mignitude.Sign > 0)
                    return enclosure.Re.Low.Sign;
                if (digits >= start + RisenDigitsForASign)
                    break;
            }
            return null;
        }

        /// <summary>The digits past the working ones <see cref="SignAsTheDigitsRise"/> encloses a value to at most.</summary>
        private const int RisenDigitsForASign = 300;

        [AngouriMath.Core.ConstantField] private static readonly EDecimal BelowFewWrittenDigits = EDecimal.FromString("1E-" + FewWrittenDigits);

        /// <summary>log10 of <paramref name="size"/>, a number not below 0, or <see langword="null"/> where it is 0 or not finite.</summary>
        private static double? Log10OfTheSizeOf(EDecimal size)
            => size is { IsFinite: true, IsZero: false } && size.Exponent.CanFitInInt32()
                ? size.Exponent.ToInt64Checked() + size.UnsignedMantissa.GetDigitCountAsEInteger().ToInt64Checked()
                  + System.Math.Log10(EDecimal.FromEInteger(size.UnsignedMantissa).ScaleByPowerOfTen(-size.UnsignedMantissa.GetDigitCountAsEInteger().ToInt32Checked()).ToDouble())
                : null;

        [System.ThreadStatic] private static int risingDigitsOff;

        /// <summary>
        /// A scope in which <see cref="IsShownNotZeroAsTheDigitsRise(Entity)"/> encloses nothing, for a solve
        /// whose roots are checked against equations of the caller's afterwards: the univariate equations a
        /// Groebner basis is solved through are made by elimination, and each root of one is put back into
        /// the system. Enclosed there, every exact root of those equations, true ones included, was taken
        /// to hundreds of digits, which made <c>-1 - i + i x + (-1 + (2 + i) x) sgn(3x - 2) = 0</c> with
        /// <c>x</c> written <c>10^-30 x</c> eight times slower. A thread-static count, so a solve the scope
        /// covers is synchronous.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2448">#2448</a>
        /// </summary>
        internal static RisingDigitsOff WithoutRisingDigits()
        {
            risingDigitsOff++;
            return default;
        }

        /// <summary>Closes <see cref="WithoutRisingDigits"/>.</summary>
        internal readonly struct RisingDigitsOff : System.IDisposable
        {
            public void Dispose() => risingDigitsOff--;
        }

        /// <summary>
        /// The orders the numbers in a residual span, up to which <see cref="IsShownNotZeroAsTheDigitsRise(Entity)"/>
        /// leaves it to <see cref="IsShownNotZero"/>: what rounding leaves of terms near one.
        /// </summary>
        private const int FewWrittenDigits = 10;

        /// <summary>
        /// The most digits <see cref="IsShownNotZeroAsTheDigitsRise(Entity)"/> adds, which bounds what one root costs.
        /// </summary>
        private const int MostRisenDigits = 4000;

        /// <summary>
        /// How many of <see cref="IntervalDigits"/> rounding takes from a true root's residual,
        /// by <see cref="IsAboveTheIntervalFloor"/>: the roots of <c>x^2 + 3x - 5</c> leave
        /// <c>1e-98</c> at a hundred digits.
        /// </summary>
        private const int TrueRootFloorDigits = 5;

        /// <summary>
        /// The most digits <see cref="IsShownNotZero"/> adds for large terms, which bounds what one
        /// residual costs: a thousand digits is terms past <c>1e900</c>.
        /// </summary>
        private const int MostMoreDigits = 1000;

        /// <summary>
        /// The most intervals <see cref="InTheCodomain"/> works a root out to, one for each choice of side at
        /// the arguments enclosed across the negative real axis: six such arguments, or four where a cube root
        /// may be the real one.
        /// </summary>
        private const int MostSidesOfTheCuts = 64;

        /// <summary>
        /// Whether <paramref name="substituted"/>, with no symbol left in it, has no value because
        /// some function in it is undefined at its arguments: a node whose arguments are all exact
        /// numbers and whose own value is not a finite number. <c>x^i + x</c> at 0 is one, since
        /// <c>0^i</c> is undefined, so 0 is not a root of <c>x^i + x = 0</c> however small the
        /// compiled function Newton's method iterated on is there.
        /// </summary>
        /// <remarks>
        /// A residual that is not finite is otherwise no evidence against a root: a root found in
        /// decimals carries rounding, and a function taken at it next to the edge of its domain, or
        /// a term that overflows, may have no value where the root itself gives one. Exact arguments
        /// have neither to come from. https://github.com/asc-community/AngouriMath/issues/2424
        /// </remarks>
        internal static bool IsUndefinedExactly(Entity substituted)
        {
            static bool IsExact(Entity argument)
                => argument.Evaled is Complex value && value.RealPart is Rational && value.ImaginaryPart is Rational;
            // A connective that is decided is decided whatever has no value under it: the condition
            // (2 pi n) ^ 2 is provided at n = 0, 0 = 0 or -pi/2 < arg(0) <= pi/2, is true, and the
            // arg(0) in it dropped the family of cos(sqrt(x)) = 1 whole.
            // https://github.com/asc-community/AngouriMath/issues/2710
            var pending = new Stack<Entity>();
            pending.Push(substituted);
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                if (node is Orf or Andf or Impliesf && node.Evaled is Entity.Boolean)
                    continue;
                // An argument only rounding makes exact is not: 1 - erf(20) evaluates to 0, and (x + erf(20))/(x + 1) = 0
                // lost its root -erf(20). https://github.com/asc-community/AngouriMath/issues/3102
                if (node.DirectChildren.Count > 0 && node.DirectChildren.All(IsExact)
                    && node.Evaled is Complex { IsFinite: false } && !node.DirectChildren.Any(Entity.RestsOnARounding))
                    return true;
                foreach (var child in node.DirectChildren)
                    pending.Push(child);
            }
            return false;
        }

        /// <summary>
        /// Whether <paramref name="substituted"/>, an equation with what was found for its
        /// unknowns put in and no symbol left, shows that what was put in is not a solution:
        /// it evaluates to a number, and one that is large next to the terms it is the sum of.
        /// See <see cref="RelativeResidualTolerance"/> for why the size alone is not enough.
        /// </summary>
        internal static bool IsEvidenceAgainst(Entity substituted)
        {
            if (substituted.Evaled is not Number.Complex residual || !residual.IsFinite)
                return false;
            var size = residual.Abs().EDecimal;
            // Exact numbers in sums, products, quotients and rational powers are evaluated to the
            // working precision, so what they leave is either what rounding leaves of zero or a whole
            // quantity, and a percent is no bound for it. (3x - 4) sqrt(x) + 3 + 3x - 4x^2 = 0, raised
            // to a quartic, has a root of the quartic in radicals at 1.3233 that leaves 0.069 against
            // terms of 7, which a percent of them kept.
            if (IsExactAndAlgebraic(substituted))
            {
                var share = EDecimal.Create(EInteger.One, MathS.Settings.DecimalPrecisionContext.Value.Precision.Divide(2).Negate());
                // No more than share^2, which a true root usually leaves, is under the bound whatever
                // the terms are, so they are not evaluated again for their size: that cost nearly a
                // tenth more allocation on solving x^2 + x + 1.
                if (size.CompareTo(share.Multiply(share)) <= 0)
                    return false;
                var unused = false;
                return size.GreaterThan(EDecimal.Max(LargestTerm(substituted, ref unused), share).Multiply(share));
            }
            var cancels = false;
            var largest = LargestTerm(substituted, ref cancels);
            // Where nothing cancels, as in an equation that is one function's value, the residual
            // is the only term and its size against itself says nothing, so its size alone is
            // read. Where terms cancel the comparison is with them and nothing else: an absolute
            // floor took a residual of 3.46e-12 against terms of 2e-12 for none, so the equation
            // times 10^-12 kept two candidates that cubing it had added.
            if (!cancels)
                return !size.LessThan(MathS.Settings.PrecisionErrorCommon);
            return size.GreaterThan(largest.Multiply(RelativeResidualTolerance));
        }

        /// <summary>
        /// <see cref="IsEvidenceAgainst"/>, weighed against an interval where
        /// <paramref name="substituted"/> is exact numbers in sums, products, quotients and rational
        /// powers, whose enclosures are tight: one that holds zero says the residual is what
        /// rounding left, and is no evidence.
        /// </summary>
        /// <remarks>
        /// The small root of <c>x^2 + b x - 3</c>, with <c>b = (1 + sqrt(2))^70</c> near
        /// <c>6e26</c>, is <c>-b/2 + sqrt(b^2 + 12)/2</c>, and at a hundred digits that difference
        /// keeps 46 digits of the root's <c>4.8e-27</c>, which leaves <c>5.9e-48</c> against terms
        /// of <c>3</c>: over the bound for exact numbers, and rounding.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2448">#2448</a>
        /// </remarks>
        internal static bool IsEvidenceAgainstUnlessEnclosed(Entity substituted)
            => Weigh(substituted) is ResidualWeight.Against;

        /// <summary>What a residual says of the root or the row put in.</summary>
        internal enum ResidualWeight
        {
            /// <summary>Nothing against it.</summary>
            None,
            /// <summary>It is no solution.</summary>
            Against,
            /// <summary>Rounding reached it, and whether it is one cannot be told.</summary>
            CannotTell,
        }

        /// <summary>
        /// <see cref="IsEvidenceAgainst"/>, weighed against an interval where <paramref name="substituted"/> is exact and
        /// algebraic. An enclosure that holds zero says the residual is what rounding left, and is no evidence. One that
        /// leaves zero out but is no further from it than rounding leaves, or none at all where twice the digits evaluate
        /// the residual to something else, says rounding reached what found the root or the row: whether it is one cannot
        /// be told, and the caller declines, since dropping it may lose a solution and keeping it may keep a point that is
        /// none.
        /// </summary>
        /// <remarks>
        /// In <c>y^2 - 2, x^2 + (P - Q y) x - 3</c>, with <c>(1 + sqrt(2))^n = P + Q sqrt(2)</c>, a system solved for
        /// <c>y</c> from the second equation goes through <c>((x^2 + P x - 3)/(Q x))^2 = 2</c>, a quartic in <c>x</c> with
        /// coefficients near <c>Q^2</c>. At <c>n = 90</c> its small root, exact, left <c>-0.042</c> against terms of 3 at a
        /// hundred digits, with no enclosure, and something else at two hundred; at <c>n = 70</c>, merged with a
        /// change that kept <c>P + Q sqrt(2)</c> exact, the row of that root left <c>-7.2e-21</c> where its enclosure is
        /// near <c>6e-53</c>, exact and not zero. Each was dropped as no solution, and three rows of four were answered.
        /// https://github.com/asc-community/AngouriMath/issues/2627
        /// </remarks>
        internal static ResidualWeight Weigh(Entity substituted)
        {
            // A residual that weighs against the root is weighed again without the exponent floor of the decimals, ten
            // to the minus a hundred by default: under it a value flushes to 0, and that is no rounding twice the digits
            // take away. A root near 10^-30 of a quartic has a fourth power near 10^-120, and the residual of a true
            // root, flushed term by term, came to 0.087 at a hundred digits and at two hundred, and the root was dropped
            // as none. Only then: a setting set is a new state that every cached value is computed again under, and
            // set on every call it was a third more bytes on solving x^2 + x + 1.
            // https://github.com/asc-community/AngouriMath/issues/2650
            if (WeighWithin(substituted) is var weight && weight is ResidualWeight.None)
                return weight;
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(MathS.Settings.DecimalPrecisionContext.Value));
            return WeighWithin(substituted);
        }

        /// <summary><see cref="Weigh"/> in the decimal context in force.</summary>
        private static ResidualWeight WeighWithin(Entity substituted)
        {
            // A residual of rational numbers alone is decided exactly. Evaluated, a residual of 3e-217 is zero to the
            // working digits, and an enclosure to them holds zero: y^2 - 3 = 0, x^2 + (P - Q y) x - 1 = 0 at the 190th
            // power of 2 + sqrt(3) was answered with the rows x = -668385287/2 and y a rational within 1e-217 of
            // sqrt(3), which hold every equation to every digit asked and are no solution.
            // https://github.com/asc-community/AngouriMath/issues/2634
            if (AsAnExactRational(substituted) is { } exactly)
                return exactly.IsZero ? ResidualWeight.None
                    : IsSmallBesideTheTerms(substituted, exactly.Abs().EDecimal) ? ResidualWeight.CannotTell : ResidualWeight.Against;
            if (!IsEvidenceAgainst(substituted))
                return ResidualWeight.None;
            if (!IsExactAndAlgebraic(substituted))
                return ResidualWeight.Against;
            return ExcludesZero(substituted, out var excluding) switch
            {
                false => ResidualWeight.None,
                true => IsWithinRounding(substituted, excluding!.Value) ? ResidualWeight.CannotTell : ResidualWeight.Against,
                // No interval: an enclosure divides by one that holds zero where the terms cancel past the digits it
                // is worked to. A residual that twice the digits evaluate to about the same is a whole quantity; one
                // they move is what rounding left.
                null => IsEvidenceAgainstWithMoreDigits(substituted) ? ResidualWeight.Against : ResidualWeight.CannotTell,
            };
        }

        /// <summary>
        /// Whether <paramref name="substituted"/> evaluates to about the same residual with twice the working digits,
        /// to within a half of it: rounding's residual moves with the digits, and a whole quantity does not.
        /// </summary>
        private static bool IsEvidenceAgainstWithMoreDigits(Entity substituted)
        {
            var context = MathS.Settings.DecimalPrecisionContext.Value;
            if (context.Precision.IsZero || !context.Precision.CanFitInInt32() || substituted.Evaled is not Number.Complex atTheDigits)
                return true;
            Entity atMoreDigits;
            using (MathS.Settings.DecimalPrecisionContext.Set(context.WithPrecision(2 * context.Precision.ToInt32Unchecked())))
                atMoreDigits = substituted.Evaled;
            return atMoreDigits is Number.Complex more && more.IsFinite
                && ((Number.Complex)(more - atTheDigits)).Abs().EDecimal.CompareTo(atTheDigits.Abs().EDecimal.Divide(2)) <= 0;
        }

        /// <summary>
        /// Whether <paramref name="enclosure"/> of <paramref name="substituted"/>, exact and algebraic, is no
        /// further from zero than <see cref="IsEvidenceAgainst"/> takes rounding to leave: a share of the
        /// largest term or of one, the share being ten to the minus half the working digits.
        /// </summary>
        private static bool IsWithinRounding(Entity substituted, Numerics.PreciseComplexInterval enclosure)
            => IsSmallBesideTheTerms(substituted, EDecimal.Max(enclosure.Re.Magnitude, enclosure.Im.Magnitude));

        /// <summary>
        /// Whether a residual of size <paramref name="size"/>, exact and not zero, is no more than
        /// <see cref="RoundingReach"/> of the largest term of <paramref name="substituted"/>, or than the share
        /// <see cref="IsEvidenceAgainst"/> takes rounding to leave where that is larger.
        /// </summary>
        private static bool IsSmallBesideTheTerms(Entity substituted, EDecimal size)
        {
            var share = EDecimal.Create(EInteger.One, MathS.Settings.DecimalPrecisionContext.Value.Precision.Divide(2).Negate());
            var unused = false;
            var largest = LargestTerm(substituted, ref unused);
            var bound = EDecimal.Max(EDecimal.Max(largest, share).Multiply(share), largest.Multiply(RoundingReach));
            return size.CompareTo(bound) <= 0;
        }

        /// <summary>
        /// How small beside its largest term an exact residual that is not zero is read as rounding having reached
        /// the root or the row, rather than as its being none: a part in 10^12. Rounding reaches an exact solve where
        /// downcasting rounds a number it built onto a nearby rational, and that rational is near the right value, so
        /// the residual is a small part of the terms; a root that a rewrite added leaves a residual of their size.
        /// <c>x y = 1, x + y = 10^45 + 7</c> was answered with one row of two: the other's <c>y</c> came out as
        /// <c>10^45</c> exactly, and left <c>-7</c> against terms near <c>10^45</c>, read as no solution.
        /// https://github.com/asc-community/AngouriMath/issues/2635
        /// </summary>
        [ConstantField] private static readonly EDecimal RoundingReach = EDecimal.FromString("1E-12");

        /// <summary>
        /// <paramref name="expression"/> as the rational it is, where it is rational numbers in sums, products, quotients
        /// and whole powers alone, and so is worked out exactly; <see langword="null"/> elsewhere.
        /// </summary>
        private static Rational? AsAnExactRational(Entity expression)
        {
            static bool IsRationalArithmetic(Entity e) => e switch
            {
                Rational => true,
                Sumf(var a, var b) => IsRationalArithmetic(a) && IsRationalArithmetic(b),
                Minusf(var a, var b) => IsRationalArithmetic(a) && IsRationalArithmetic(b),
                Mulf(var a, var b) => IsRationalArithmetic(a) && IsRationalArithmetic(b),
                Divf(var a, var b) => IsRationalArithmetic(a) && IsRationalArithmetic(b),
                Powf(var a, Integer) => IsRationalArithmetic(a),
                _ => false,
            };
            return IsRationalArithmetic(expression) && expression.InnerSimplified is Rational value ? value : null;
        }

        /// <summary>
        /// Whether <paramref name="expression"/> is exact numbers in sums, products, quotients and
        /// rational powers, which evaluation carries to the working precision. A function, a constant
        /// such as <c>pi</c> or a decimal is not: a special function may be evaluated in doubles, and
        /// a decimal is only as accurate as what found it.
        /// </summary>
        /// <remarks>
        /// Walked by hand rather than through <see cref="Entity.Nodes"/>: the tree is a fresh
        /// substitution, so the lazy enumerators behind that are built anew for every root checked,
        /// and they were a percent more allocation on solving <c>x^2 + x + 1</c>.
        /// </remarks>
        private static bool IsExactAndAlgebraic(Entity expression)
            => expression switch
            {
                Complex number => number.RealPart is Rational && number.ImaginaryPart is Rational,
                Sumf(var augend, var addend) => IsExactAndAlgebraic(augend) && IsExactAndAlgebraic(addend),
                Minusf(var minuend, var subtrahend) => IsExactAndAlgebraic(minuend) && IsExactAndAlgebraic(subtrahend),
                Mulf(var multiplier, var multiplicand) => IsExactAndAlgebraic(multiplier) && IsExactAndAlgebraic(multiplicand),
                Divf(var dividend, var divisor) => IsExactAndAlgebraic(dividend) && IsExactAndAlgebraic(divisor),
                Powf(var @base, Rational) => IsExactAndAlgebraic(@base),
                _ => false,
            };

        /// <summary>
        /// Whether a root found in decimals leaves a residual large beside the terms of
        /// <paramref name="equation"/> as it is written in <paramref name="x"/>, each term's size its value at the root.
        /// </summary>
        /// <remarks>
        /// <see cref="LargestTerm"/> reads the equation after the root is put in, where every part is a number, so it
        /// multiplies out a sum that is a factor of a term, or the numerator of one, though that sum depends on the
        /// root and cancels there. tanh is written with exponentials, and <c>10^3 tanh(x / 10^3) = x / 2</c> is
        /// <c>10^3 (e^(2x / 10^3) - 1) / (e^(2x / 10^3) + 1) - x / 2</c>: near 0, <c>e^(2x / 10^3) - 1</c> cancels, and was
        /// read as terms of 500, beside which the residual 5.5e-14 at 1.1e-13 was nothing, so 1.1e-13 was answered
        /// beside 0. The terms are 1.1e-13 and 5.5e-14. Here the terms are those of the sum the equation is, each read
        /// whole, and that sum is reached through a factor or a divisor that does not depend on <paramref name="x"/>,
        /// as the terms of <c>(sin(x) - x) 10^-12</c> are <c>sin(x) 10^-12</c> and <c>x 10^-12</c>. sinh and cosh are
        /// written with exponentials too, and <c>10^6 sinh(x / 10^6) = 2x</c> had <c>±4.9e-13</c> beside 0 the same way.
        /// https://github.com/asc-community/AngouriMath/issues/2645
        /// </remarks>
        private static bool IsLargeBesideTheTermsAsWritten(Entity equation, Variable x, Entity root, Entity substituted)
        {
            // A residual that reads as large is read again without the exponent floor, as Weigh reads one: a root near
            // 10^-30 has terms whose products fall under ten to the minus a hundred, and flushed, a true root's residual
            // is no residual of it. https://github.com/asc-community/AngouriMath/issues/2650
            if (!IsLargeBesideTheTermsAsWrittenWithin(equation, x, root, substituted))
                return false;
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(InternalAMExtensions.WithUnboundedExponents(MathS.Settings.DecimalPrecisionContext.Value));
            return IsLargeBesideTheTermsAsWrittenWithin(equation, x, root, substituted);
        }

        private static bool IsLargeBesideTheTermsAsWrittenWithin(Entity equation, Variable x, Entity root, Entity substituted)
        {
            if (substituted.Evaled is not Number.Complex residual || !residual.IsFinite)
                return false;
            var cancels = false;
            if (LargestTermAsWritten(equation, x, root, ref cancels) is not { } largest || !cancels)
                return false;
            return residual.Abs().EDecimal.GreaterThan(largest.Multiply(RelativeResidualTolerance));
        }

        /// <summary>
        /// The largest term of <paramref name="expr"/> at <paramref name="root"/>: the terms are those of the sum the
        /// equation is, reached through factors and divisors that do not depend on <paramref name="x"/>, each its value
        /// at the root and not split further; <see langword="null"/> where a part has no finite value there.
        /// </summary>
        private static EDecimal? LargestTermAsWritten(Entity expr, Variable x, Entity root, ref bool cancels)
        {
            switch (expr)
            {
                case Sumf or Minusf:
                    cancels = true;
                    var largest = EDecimal.Zero;
                    foreach (var term in Sumf.LinearChildren(expr))
                    {
                        if (SizeAt(term, x, root) is not { } size)
                            return null;
                        largest = EDecimal.Max(largest, size);
                    }
                    return largest;
                case Mulf(var multiplier, var multiplicand) when !multiplier.ContainsNode(x):
                    return SizeAt(multiplier, x, root) is { } factor && LargestTermAsWritten(multiplicand, x, root, ref cancels) is { } rest ? factor.Multiply(rest) : null;
                case Mulf(var multiplier, var multiplicand) when !multiplicand.ContainsNode(x):
                    return SizeAt(multiplicand, x, root) is { } constant && LargestTermAsWritten(multiplier, x, root, ref cancels) is { } other ? constant.Multiply(other) : null;
                case Divf(var dividend, var divisor) when !divisor.ContainsNode(x):
                    return SizeAt(divisor, x, root) is { } below && !below.IsZero && LargestTermAsWritten(dividend, x, root, ref cancels) is { } above
                        ? above.Divide(below, MathS.Settings.DecimalPrecisionContext) : null;
                default:
                    return SizeAt(expr, x, root);
            }

            static EDecimal? SizeAt(Entity part, Variable x, Entity root)
                => part.Substitute(x, root).Evaled is Number.Complex { IsFinite: true } value ? value.Abs().EDecimal : null;
        }

        /// <summary>
        /// The largest of the terms the equation adds up to at the root, which is the scale
        /// the residual has to be read against, and in <paramref name="cancels"/> whether there
        /// are terms at all: whether a sum was split.
        /// </summary>
        /// <remarks>
        /// A product or a quotient by a number is multiplied out first. The terms of
        /// <c>(sin(x) - x) 10^-12</c> are <c>sin(x) 10^-12</c> and <c>x 10^-12</c>; read as one
        /// term, it was its own scale, and every root Newton's method found for it was thrown out
        /// at <c>10^12</c>, where its residual is past the floor.
        /// </remarks>
        private static EDecimal LargestTerm(Entity substituted, ref bool cancels)
        {
            switch (substituted)
            {
                case Sumf or Minusf:
                    cancels = true;
                    var largest = EDecimal.Zero;
                    foreach (var term in Sumf.LinearChildren(substituted))
                        largest = EDecimal.Max(largest, LargestTerm(term, ref cancels));
                    return largest;
                case Mulf(var multiplier, var multiplicand):
                    return LargestTerm(multiplier, ref cancels).Multiply(LargestTerm(multiplicand, ref cancels));
                case Divf(var dividend, var divisor) when divisor.Evaled is Number.Complex { IsFinite: true } value
                                                          && !value.Abs().EDecimal.IsZero:
                    return LargestTerm(dividend, ref cancels).Divide(value.Abs().EDecimal, MathS.Settings.DecimalPrecisionContext);
                default:
                    return substituted.Evaled is Number.Complex { IsFinite: true } number ? number.Abs().EDecimal : EDecimal.Zero;
            }
        }

        /// <summary>
        /// What <c>not a</c> is as a statement about <paramref name="x"/>: the negation pushed
        /// inward as far as there is an arm for it, and named as a set-builder where there is not.
        /// </summary>
        /// <remarks>
        /// <para>
        /// There was no arm for <see cref="Notf"/> at all, so every negation fell to
        /// <see cref="Set.Empty"/> — <c>not (x = 1)</c>, <c>not (x &gt; 1)</c> and
        /// <c>not (x in RR)</c> each answered "no x satisfies this", which is a positive claim and
        /// false of all three. That is the defect
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1036">#1036</a> fixed for
        /// equations, left standing for negation.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1127">#1127</a>
        /// </para>
        /// <para>
        /// Pushing the negation inward is unambiguous <i>here</i> in a way it is not in the
        /// simplifier, which is why it is done here and not as a rule: this switch has arms for
        /// the connectives and for the comparisons and none for <c>not</c>, so inward is the
        /// direction that reaches one. A negated comparison is a comparison, and
        /// <see cref="Core.Transformations.RewriteRules.InequalityEquality"/> is where that is
        /// already written down — asking it rather than restating it keeps the two from drifting.
        /// </para>
        /// <para>
        /// What is left over is answered as written rather than as nothing: <c>not (x in RR)</c>
        /// is <c>{ x : not x in RR }</c>, which names the non-real complex numbers exactly and
        /// asserts of them only that they are what the statement says.
        /// </para>
        /// </remarks>
        private static Set? Negation(Entity statement, Entity operand, Variable x)
        {
            switch (operand)
            {
                // not not a = a
                case Notf(var inner):
                    return Solve(inner, x);
                // De Morgan, in the direction that reaches an arm.
                case Andf(var left, var right):
                    return Solve(!left, x) is { } notLeft && Solve(!right, x) is { } notRight ? (Set)MathS.Union(notLeft, notRight) : null;
                case Orf(var left, var right):
                    return Solve(!left, x) is { } neitherLeft && Solve(!right, x) is { } neitherRight ? Conjunction(neitherLeft, neitherRight, statement, x) : null;
            }

            var asAComparison = Core.Transformations.RewriteRules.InequalityEquality.ApplyOnce(statement);
            if (asAComparison is not Notf)
                return Solve(asAComparison, x);

            return new ConditionalSet(x, statement);
        }

        /// <summary>
        /// <c>a implies b</c> holds where <c>a</c> fails or where <c>b</c> holds, and the first
        /// half of that is a set-builder rather than a complement.
        /// </summary>
        /// <remarks>
        /// <para>
        /// This used to read <c>expr.Codomain \ Solve(a) \/ Solve(b)</c>, taking the
        /// complement inside the <b>statement node's</b> codomain. That is
        /// <see cref="Domain.Boolean"/> for every <see cref="Impliesf"/>, so
        /// <c>(x = 1) implies (x = 2)</c> was answered <c>{ 2 } \/ BB</c> — a solution set for
        /// a numeric question containing <c>True</c> and <c>False</c>. That is exactly the
        /// confusion between a codomain and a set that
        /// <a href="https://github.com/asc-community/AngouriMath/issues/996">#996</a> is about,
        /// and a <c>TODO</c> here asked for a universal set to subtract from instead.
        /// </para>
        /// <para>
        /// <b>Neither is needed.</b> "The values of <c>x</c> where <c>a</c> does not hold" is
        /// <c>{ x : not a }</c>, which names no universe at all — a set-builder is already this
        /// library's unconstrained set, and a complement written that way is right whatever
        /// <c>x</c> ranges over. Which is #996's answer: what the solver wanted was the
        /// difference, and the difference is expressible without the universe.
        /// </para>
        /// <para>
        /// It does not make the implication solver complete. <c>Solve(b, x)</c> is still
        /// <see cref="Set.Empty"/> where <c>b</c> does not mention <c>x</c>, so
        /// <c>A implies True</c> comes back as <c>{ A : not A }</c> and not as <c>BB</c> — as it
        /// did before, where the answer was <c>BB \ { True }</c>. What this stops is answering
        /// with a set the question was never asked over.
        /// </para>
        /// </remarks>
        private static Set? Implication(Entity left, Entity right, Variable x)
            => Solve(right, x) is { } solved ? (Set)MathS.Union(new ConditionalSet(x, !left), solved) : null;

        /// <summary>
        /// Where both sides of a conjunction were settled, its solution set is the
        /// intersection of theirs.
        /// </summary>
        /// <remarks>
        /// Where one of them is a condition nothing settled, it is not: intersecting a
        /// finite set with one keeps an element whose membership could not be decided, so
        /// <c>x^6 + x*y + 1 = 0 and x - 1 = 0</c> comes back as <c>{ 1 }</c> — and 1 is a
        /// root of the first only when <c>y</c> is -2. The conjunction as written asserts
        /// exactly what is known about it and nothing more.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1036">#1036</a>
        /// </remarks>
        private static Set Conjunction(Set left, Set right, Entity statement, Variable x)
        {
            NumericalSolving.SearchedRoots.NoteAConjunction(left, right);
            return (left, right) switch
            {
                (ConditionalSet condition, FiniteSet listed) => Filtered(listed, condition, statement, x),
                (FiniteSet listed, ConditionalSet condition) => Filtered(listed, condition, statement, x),
                _ => (Set)MathS.Intersection(left, right),
            };
        }

        /// <summary>
        /// The members of a listed solution set at which the other side's condition is
        /// decided: kept where it evaluates to <c>True</c>, dropped where <c>False</c> -- so
        /// <c>x^2 = 4 and not x = 2</c> is <c>{ -2 }</c> -- and the conjunction as written the
        /// moment one member is undecided, which is #1036's case, where a search left the
        /// condition open and 1 was a root only when y was -2.
        /// </summary>
        private static Set Filtered(FiniteSet listed, ConditionalSet condition, Entity statement, Variable x)
        {
            if (condition.Var is not Variable bound)
                return new ConditionalSet(x, statement);
            var kept = new List<Entity>();
            foreach (var member in listed)
            {
                // Evaluated, and simplified where evaluation leaves it open: the solution of
                // 2 v + 1 = 2 u + 1 arrives as -(1 - 2u - 1)/2, and `not that = u` is decided
                // by the simplifier and not by evaluation.
                var at = condition.Predicate.Substitute(bound, member);
                var decided = at.Evaled;
                if (decided is not Entity.Boolean)
                    decided = at.Simplify();
                if (decided == Entity.Boolean.True)
                    kept.Add(member);
                else if (decided != Entity.Boolean.False)
                    return new ConditionalSet(x, statement);
            }
            return new FiniteSet(kept);
        }

        /// <summary>
        /// The solutions of <c>difference = 0 (mod modulus)</c> in <paramref name="x"/>, where
        /// the difference is a polynomial in it with whole coefficients: solved outright when
        /// linear, and by trying every residue when not and the modulus is small.
        /// </summary>
        private static Set? Congruence(Entity difference, Integer modulus, Variable x)
        {
            var simplified = difference.InnerSimplified;
            if (simplified.Vars.Any(v => v != x))
                return null;
            var indices = new Dictionary<Variable, int> { [x] = 0 };
            if (MultivariatePolynomial.TryParse(simplified, indices) is not { HasIntegerCoefficients: true } polynomial)
                return null;
            var n = modulus.EInteger.Abs();
            if (polynomial.DegreeIn(0) <= 1)
            {
                var coefficients = polynomial.CoefficientsIn(0);
                var a = coefficients.TryGetValue(1, out var slope) ? slope.Terms.Single().Value.Numerator : EInteger.Zero;
                var b = coefficients.TryGetValue(0, out var constant) ? constant.Terms.SingleOrDefault().Value?.Numerator ?? EInteger.Zero : EInteger.Zero;
                return ResidueClasses.SolveLinear(x, a, -b, n);
            }
            if (n.IsZero || n.CompareTo(EInteger.FromInt32(LargestModulusTried)) > 0)
                return null;
            Entity? classes = null;
            for (var residue = EInteger.Zero; residue.CompareTo(n) < 0; residue += 1)
                if (polynomial.ValueModulo(new[] { residue }, n) is { IsZero: true })
                {
                    Entity one = new Congruentf(x, Integer.Create(residue), Integer.Create(n));
                    classes = classes is null ? one : classes | one;
                }
            return classes is null ? Set.Empty : new ConditionalSet(x, x.In(MathS.Sets.Z) & classes);
        }

        /// <summary>How large a modulus is tried residue by residue for a congruence that is not linear.</summary>
        private const int LargestModulusTried = 4096;

        /// <summary>
        /// The equation as it was written where the solver left the whole of it unsolved: the
        /// solver works on <c>left - right = 0</c>, and <c>{ x : x! = 6 }</c> reads better than
        /// <c>{ x : x! - 6 = 0 }</c>, which says the same. The difference is either simplified or as
        /// it was asked, which is how an equation left unsolved for a term rounded away is stated.
        /// https://github.com/asc-community/AngouriMath/issues/2891
        /// </summary>
        private static Set AsWritten(Set solved, Entity difference, Entity equation, Variable x)
            => solved is ConditionalSet { Predicate: Equalsf(var rearranged, Integer { IsZero: true }) }
               && (rearranged == difference || rearranged == difference.InnerSimplified)
                ? new ConditionalSet(x, equation)
                : solved;

        /// <summary>
        /// <c>a = b</c> between two statements, as the statement it is: <c>a</c> where <c>b</c> is
        /// <c>True</c>, <c>not a</c> where it is <c>False</c>, and the two agreeing otherwise.
        /// </summary>
        private static Entity Equivalent(Entity left, Entity right)
            => (left, right) switch
            {
                (_, Entity.Boolean truth) => truth == Entity.Boolean.True ? left : !left,
                (Entity.Boolean truth, _) => truth == Entity.Boolean.True ? right : !right,
                _ => (left & right) | (!left & !right),
            };

        /// <summary>
        /// The solution set as <see cref="Entity.Solve(Variable)"/> gives it, simplified, or
        /// <see langword="null"/> where the solver declines the statement: an inequality it
        /// cannot read. The public method reports that by throwing, and the library's own
        /// callers read it as not solved. https://github.com/asc-community/AngouriMath/issues/1540
        /// </summary>
        internal static Set? Solved(Entity statement, Variable x)
        {
            if (Solve(statement, x) is not { } solved)
                return null;
            // A statement left unsolved is kept as it was written where its numbers are large or decimals:
            // simplifying it evaluates them, and where they cancel past the working digits it rounds the
            // statement into another. (P - Q sqrt(2)) x - 1 = 0, with (1 + sqrt(2))^300 = P + Q sqrt(2),
            // was declined and then simplified into { x : -758453587749999 x - 1 = 0 }, which names another
            // number, and at the 200th power into { }, which says there is none.
            // https://github.com/asc-community/AngouriMath/issues/2448
            if (solved is ConditionalSet { Predicate: var predicate } && predicate == statement
                && SizeOf(statement) is var size && !size.HasAWorkedOutDecimal && size.WrittenDigits > FewWrittenDigits
                && HasAConstantTheDigitsMisread(statement))
                return solved;
            return solved.InnerSimplified as Set;
        }

        /// <summary>
        /// Whether <paramref name="expression"/> has a part with no symbol in it, a sum or a difference, that
        /// the working digits evaluate to something else than it is: an interval enclosing it, to as many
        /// more digits as it takes, leaves zero out and is not near what it evaluates to. Simplifying such an
        /// expression puts that value in its place. <c>10^12 x</c> has none; <c>(P - Q sqrt(2)) x - 1</c>,
        /// with <c>(1 + sqrt(2))^300 = P + Q sqrt(2)</c>, evaluates <c>P - Q sqrt(2)</c> to
        /// <c>241546412250001</c>.
        /// </summary>
        private static bool HasAConstantTheDigitsMisread(Entity expression)
        {
            switch (expression)
            {
                case Sumf or Minusf when !expression.Vars.Any():
                    if (expression.Evaled is not Complex value)
                        return false;
                    var size = SizeOf(expression).WrittenDigits;
                    var digits = IntervalDigits() + (int)System.Math.Min((long)size * 2, MostRisenDigits);
                    if (Numerics.PreciseEvaluation.Of(expression, digits) is not { } enclosure
                        || enclosure.Re.Mignitude.Sign <= 0 && enclosure.Im.Mignitude.Sign <= 0)
                        return false;
                    var near = EDecimal.Max(enclosure.Re.Magnitude, enclosure.Im.Magnitude).Multiply(MisreadShare);
                    return !(IsNear(value.RealPart.EDecimal, enclosure.Re) && IsNear(value.ImaginaryPart.EDecimal, enclosure.Im));

                    bool IsNear(EDecimal decimalValue, Numerics.PreciseInterval interval)
                        => decimalValue.Subtract(interval.High).CompareTo(near) <= 0 && interval.Low.Subtract(decimalValue).CompareTo(near) <= 0;
                default:
                    foreach (var child in expression.DirectChildren)
                        if (HasAConstantTheDigitsMisread(child))
                            return true;
                    return false;
            }
        }

        /// <summary>
        /// How far from its enclosure, as a share of the enclosure's size, the value a constant evaluates to is
        /// read as another number by <see cref="HasAConstantTheDigitsMisread"/>: further than rounding to a
        /// hundred digits puts it, and nearer than any number it was mistaken for.
        /// </summary>
        [ConstantField] private static readonly EDecimal MisreadShare = EDecimal.FromString("1E-20");

        /// <summary>
        /// An <c>abs(u)</c> in <paramref name="statement"/> with <paramref name="x"/> in it and no
        /// other <c>abs</c> inside it, where <c>u</c> is real at every real <c>x</c>: built from
        /// <c>x</c>, real numbers and named constants by sums, differences, products, quotients
        /// and whole powers. <c>abs(sqrt(x))</c> is not one, since <c>sqrt(x)</c> is imaginary
        /// for a negative <c>x</c> and neither half of the split would hold there.
        /// </summary>
        private static Absf? InnermostRealAbs(Entity statement, Variable x)
            => statement.Nodes.OfType<Absf>().FirstOrDefault(abs => IsRealAtRealX(abs.Argument, x));

        /// <summary>
        /// Whether <paramref name="expression"/> mentions <paramref name="x"/> and is real at every
        /// real <c>x</c> where it is defined: built from <c>x</c>, real numbers and named constants
        /// by sums, differences, products, quotients and whole powers.
        /// </summary>
        private static bool IsRealAtRealX(Entity expression, Variable x)
            => expression.ContainsNode(x)
                && expression.Nodes.All(node => node switch
                {
                    Variable variable => variable == x || variable is Constant,
                    Real => true,
                    Sumf or Minusf or Mulf or Divf => true,
                    Powf(_, Integer) => true,
                    _ => false,
                });

        /// <summary>Whether a real-at-real-x expression has a pole: a quotient or a negative whole power.</summary>
        private static bool MayHaveAPole(Entity expression)
            => expression.Nodes.Any(node => node is Divf || node is Powf(_, Integer { EInteger.Sign: < 0 }));

        /// <summary><c>u &gt; c</c>, <c>u &gt;= c</c>, <c>u &lt; c</c> or <c>u &lt;= c</c>.</summary>
        private static Entity Comparison(Entity u, bool above, bool strict, Entity bound)
            => (above, strict) switch
            {
                (true, true) => u > bound,
                (true, false) => u >= bound,
                (false, true) => u < bound,
                (false, false) => u <= bound,
            };

        /// <summary>A real number, other than <c>x</c>, that <paramref name="entity"/> evaluates to, or <see langword="null"/>.</summary>
        private static Real? RealConstant(Entity entity, Variable x)
            => !entity.ContainsNode(x) && entity.Evaled is Real { IsFinite: true } real ? real : null;

        /// <summary>
        /// An inequality between a strictly monotone function of <c>u</c> and a real constant
        /// <c>c</c>, solved as the inequality in <c>u</c> it is equivalent to, where <c>u</c> is
        /// real at real <c>x</c>: <c>log(b, u) &gt; c</c> is <c>u &gt; 0</c> and <c>u &gt; b^c</c>;
        /// <c>b^u &lt; c</c> is <c>u &lt; log(b, c)</c> for <c>c &gt; 0</c> and nothing otherwise, and
        /// <c>b^u &gt; c</c> for <c>c &lt;= 0</c> holds wherever <c>u</c> is defined;
        /// <c>u^(p/q)</c> with <c>q</c> even is defined for <c>u &gt;= 0</c>, and below a negative
        /// <c>c</c> nowhere. A base below 1 reverses the comparison. <see langword="null"/> for any
        /// other inequality. https://github.com/asc-community/AngouriMath/issues/2585
        /// </summary>
        private static Set? MonotoneInverted(ComparisonSign comparison, Variable x)
        {
            var (left, right, above, strict) = comparison switch
            {
                Greaterf(var l, var r) => (l, r, true, true),
                GreaterOrEqualf(var l, var r) => (l, r, true, false),
                Lessf(var l, var r) => (l, r, false, true),
                LessOrEqualf(var l, var r) => (l, r, false, false),
                _ => ((Entity?)null, (Entity?)null, false, false),
            };
            if (left is null || right is null)
                return null;
            if (!left.ContainsNode(x))
                (left, right, above) = (right, left, !above);
            if (RealConstant(right, x) is not { } bound)
                return BothSides(left, right, above, strict, x);
            // The sign of the constant and not of its rounding: e^x > 1 - erf(20) was RR.
            // https://github.com/asc-community/AngouriMath/issues/3097
            var sign = bound.EDecimal.Sign;
            if (sign == 0 && Entity.RestsOnARounding(right))
            {
                if (Entity.OrderByEnclosures(right, Integer.Zero) is not { } order)
                    return null;
                sign = order;
                right = Entity.WithErrorFunctionTailsWritten(right);
            }
            var positive = sign > 0;
            switch (left)
            {
                case Logf(var @base, var u) when RealConstant(@base, x) is { } b && IsAPositiveBaseOtherThanOne(b) && IsRealAtRealX(u, x):
                    return Solve(u > 0 & Comparison(u, above == IsAboveOne(b), strict, MathS.Pow(@base, right)), x);
                case Powf(var @base, var u) when RealConstant(@base, x) is { } b && IsAPositiveBaseOtherThanOne(b) && IsRealAtRealX(u, x):
                    if (positive)
                        return Solve(Comparison(u, above == IsAboveOne(b), strict, MathS.Log(@base, right)), x);
                    return !above ? Empty : MayHaveAPole(u) ? Solve(u > 0 | u <= 0, x) : MathS.Sets.R;
                case Powf(var u, Rational { ERational: var power } exponent) when exponent is not Integer
                    && power.Denominator.IsEven && power.Sign > 0 && IsRealAtRealX(u, x):
                    if (sign >= 0)
                        return Solve(u >= 0 & Comparison(u, above, strict, MathS.Pow(right, Rational.Create(power.Denominator, power.Numerator))), x);
                    return above ? Solve(u >= 0, x) : Empty;
                default:
                    return null;
            }

            static bool IsAPositiveBaseOtherThanOne(Real b) => b.EDecimal.Sign > 0 && b.EDecimal.CompareTo(EDecimal.One) != 0;
            static bool IsAboveOne(Real b) => b.EDecimal.CompareTo(EDecimal.One) > 0;
        }

        /// <summary>
        /// An inequality with <c>x</c> on both sides, through the same strictly increasing function of each side -- a
        /// logarithm or an exponential to one constant base, or a square root -- or a square root against an expression
        /// without one, solved as the inequalities it is equivalent to; <see langword="null"/> for any other.
        /// </summary>
        /// <remarks>
        /// <c>F(u) op F(v)</c> is <c>u op v</c> where both are defined, the comparison reversed for a base below 1:
        /// <c>ln(u) &lt; ln(v)</c> is <c>u &gt; 0</c>, <c>v &gt; 0</c> and <c>u &lt; v</c>. A square root against
        /// <c>w</c> is squared where both sides are nonnegative: <c>sqrt(u) &lt; w</c> is <c>u &gt;= 0</c>,
        /// <c>w &gt; 0</c> and <c>u &lt; w^2</c>, and <c>sqrt(u) &gt; w</c> holds where <c>u &gt;= 0</c> and <c>w &lt; 0</c>, or
        /// <c>w &gt;= 0</c> and <c>u &gt; w^2</c>. <c>sqrt(x + 5) &lt;= x</c> and <c>exp(x) &gt; exp(3x - 1)</c> were refused.
        /// https://github.com/asc-community/AngouriMath/issues/2660
        /// </remarks>
        private static Set? BothSides(Entity left, Entity right, bool above, bool strict, Variable x)
        {
            switch (left, right)
            {
                case (Logf(var leftBase, var u), Logf(var rightBase, var v))
                    when leftBase == rightBase && RealConstant(leftBase, x) is { } b && IsAPositiveBaseOtherThanOne(b)
                         && IsRealAtRealX(u, x) && IsRealAtRealX(v, x):
                    return Solve(u > 0 & v > 0 & Comparison(u, above == IsAboveOne(b), strict, v), x);
                case (Powf(var leftBase, var u), Powf(var rightBase, var v))
                    when leftBase == rightBase && RealConstant(leftBase, x) is { } b && IsAPositiveBaseOtherThanOne(b)
                         && IsRealAtRealX(u, x) && IsRealAtRealX(v, x) && !MayHaveAPole(u) && !MayHaveAPole(v):
                    return Solve(Comparison(u, above == IsAboveOne(b), strict, v), x);
                case (Powf(var u, Rational { ERational: var p }), Powf(var v, Rational { ERational: var q }))
                    when IsASquareRoot(p) && IsASquareRoot(q) && IsRealAtRealX(u, x) && IsRealAtRealX(v, x):
                    return Solve(u >= 0 & v >= 0 & Comparison(u, above, strict, v), x);
                case (Powf(var u, Rational { ERational: var p }), var w)
                    when IsASquareRoot(p) && IsRealAtRealX(u, x) && IsRealAtRealX(w, x) && !HoldsARoot(w):
                    return SquareRootAgainst(u, w, above, strict, x);
                case (var w, Powf(var u, Rational { ERational: var p }))
                    when IsASquareRoot(p) && IsRealAtRealX(u, x) && IsRealAtRealX(w, x) && !HoldsARoot(w):
                    return SquareRootAgainst(u, w, !above, strict, x);
                default:
                    return null;
            }

            static bool IsASquareRoot(ERational power) => power.Numerator.Equals(EInteger.One) && power.Denominator.Equals(EInteger.FromInt32(2));
            static bool HoldsARoot(Entity w) => w.Nodes.Any(node => node is Powf(_, Rational and not Integer));
            static bool IsAPositiveBaseOtherThanOne(Real b) => b.EDecimal.Sign > 0 && b.EDecimal.CompareTo(EDecimal.One) != 0;
            static bool IsAboveOne(Real b) => b.EDecimal.CompareTo(EDecimal.One) > 0;
        }

        /// <summary><c>sqrt(u) op w</c>: above it, or below it, strictly or not.</summary>
        private static Set? SquareRootAgainst(Entity u, Entity w, bool above, bool strict, Variable x)
        {
            var squared = MathS.Pow(w, 2);
            return above
                ? Solve(u >= 0 & w < 0 | w >= 0 & Comparison(u, true, strict, squared), x)
                : Solve(u >= 0 & Comparison(w, true, strict, Integer.Zero) & Comparison(u, false, strict, squared), x);
        }

        /// <summary>
        /// The real roots of <c>difference = 0</c>, the ends an inequality that is not strict includes. Where parts
        /// that are not polynomial cancel in <paramref name="difference"/>, they are the roots of the polynomial left,
        /// which is what the strict inequality is solved as.
        /// </summary>
        /// <remarks>
        /// The equation solver does not cancel them: <c>x^2 + sin(x) - (sin(x) + 2) = 0</c> was answered with the
        /// decimals of <c>-+sqrt(2)</c>, which are rounded and not those numbers, so <c>x^2 + sin(x) &lt;= sin(x) + 2</c>
        /// was <c>(-sqrt(2); sqrt(2))</c>. A root where a side has no value or is not real is left out after, by
        /// <see cref="WithoutPoles"/> and <see cref="WhereBothSidesAreReal"/>.
        /// https://github.com/asc-community/AngouriMath/issues/3094
        /// </remarks>
        private static Set EndsOf(Entity difference, Variable x)
        {
            // Where x cancels there is no root, and the sides are equal at every x or at none: x + a <= x holds at every
            // real x where a is 0 as well as where it is negative.
            if (TreeAnalyzer.TryGetPolyLinear(difference, x, out var slope, out var constant) && slope.InnerSimplified == Integer.Zero
                && constant.InnerSimplified is var apart && apart.Vars.Any())
                return new ConditionalSet(x, apart.EqualTo(Integer.Zero) & x.In(MathS.Sets.R));
            if (!IsWrittenAsAPolynomial(difference, x)
                && TreeAnalyzer.TryGetPolynomial(difference, x, out var monomials)
                && monomials.All(monomial => monomial.Key.Sign >= 0 && !monomial.Value.ContainsNode(x)))
            {
                Entity polynomial = Integer.Zero;
                foreach (var monomial in monomials.OrderByDescending(monomial => monomial.Key))
                    polynomial += monomial.Key.IsZero ? monomial.Value : monomial.Value * MathS.Pow(x, Integer.Create(monomial.Key));
                polynomial = polynomial.InnerSimplified;
                if (polynomial.ContainsNode(x))
                    difference = polynomial;
            }
            var roots = AnalyticalEquationSolver.Solve(difference, x);
            // Left unsolved for a coefficient only rounding makes 0, it is solved with that coefficient written as a number
            // that evaluates to its value, as the strict inequality is.
            // https://github.com/asc-community/AngouriMath/issues/3097
            if (roots is ConditionalSet && AnalyticalInequalitySolver.WithCoefficientsNotRoundedToZero(difference, x) is { } written)
                roots = AnalyticalEquationSolver.Solve(written, x);
            return RealRoots(roots);

            static bool IsWrittenAsAPolynomial(Entity node, Variable x)
                => !node.ContainsNode(x) || node switch
                {
                    Variable => true,
                    Sumf or Minusf or Mulf => node.DirectChildren.All(child => IsWrittenAsAPolynomial(child, x)),
                    Divf(var dividend, var divisor) => !divisor.ContainsNode(x) && IsWrittenAsAPolynomial(dividend, x),
                    Powf(var @base, Integer { IsNegative: false }) => IsWrittenAsAPolynomial(@base, x),
                    _ => false,
                };
        }

        /// <summary>
        /// The real members of an equation's roots: a listed root kept where it is a real number, left
        /// out where an enclosure shows its imaginary part is not zero, and left intersected with the
        /// reals where neither is decided, as <c>sqrt(a)</c> is. Roots that are not listed are
        /// intersected with the reals as a whole.
        /// https://github.com/asc-community/AngouriMath/issues/2733
        /// </summary>
        private static Set RealRoots(Set roots)
        {
            switch (roots)
            {
                case FiniteSet listed:
                    var real = new List<Entity>();
                    List<Entity>? undecided = null;
                    foreach (var root in listed)
                        if (root.Evaled is Real)
                            real.Add(root);
                        else if (!IsShownNotReal(root))
                            (undecided ??= new()).Add(root);
                    if (real.Count == listed.Count)
                        return listed;
                    Set kept = new FiniteSet(real);
                    return undecided is null ? kept : MathS.Union(kept, MathS.Intersection(new FiniteSet(undecided), MathS.Sets.R));
                case Unionf(Set left, Set right):
                    return MathS.Union(RealRoots(left), RealRoots(right));
                // An equation that holds everywhere: its two sides are one.
                case ConditionalSet { Predicate: var predicate } when predicate.InnerSimplified is Entity.Boolean { Value: true }:
                    return MathS.Sets.R;
                default:
                    return roots.IsSetEmpty ? roots : MathS.Intersection(roots, MathS.Sets.R);
            }

            static bool IsShownNotReal(Entity root)
                => !root.Vars.Any() && root.Evaled is Complex
                   && Numerics.PreciseEvaluation.Of(root, RealnessDigits) is { Im: var im } && (im.Low.Sign > 0 || im.High.Sign < 0);
        }

        /// <summary>The digits a root's imaginary part is enclosed in by <see cref="RealRoots"/>.</summary>
        private const int RealnessDigits = 60;

        /// <summary>
        /// <paramref name="solved"/>, and where that is every number, the ones <paramref name="equation"/> has a value at:
        /// <c>x / x = 1</c> was answered with <c>CC</c>, and 0 is no root of it. Written as the answer to <c>0 / x = 0</c> is.
        /// </summary>
        private static Set WhereAnIdentityHasAValue(Set solved, Entity equation, Variable x)
        {
            if (solved != MathS.Sets.C)
                return solved;
            Entity? where = null;
            foreach (var part in AnalyticalEquationSolver.PartsOfTheDomainCondition(equation, x))
                if (part.InnerSimplified is var condition && condition != Entity.Boolean.True
                    && (where is null || !HasTheConjunct(where, condition)))
                    where = where is null ? condition : where & condition;
            return where is null ? solved : new ConditionalSet(x, where & x.In(solved));
        }

        /// <summary>
        /// <paramref name="solved"/>, and over the reals each range in it where <paramref name="equation"/> has a real value:
        /// <c>(abs(x) - x) sqrt(5 - x) = 0</c> is <c>[0; 5]</c> and was <c>[0; +oo)</c>, what its first factor says, and <c>sqrt(x)^2 = x</c> is
        /// <c>[0; +oo)</c> and was every number. Where the equation has a real value everywhere, or the answer says already where
        /// it has one, as that to <c>x / x = 1</c>, it stays as it is written.
        /// https://github.com/asc-community/AngouriMath/issues/2956
        /// </summary>
        internal static Set WhereARangeHasARealValue(Set solved, Entity equation, Variable x)
        {
            if (MathS.Settings.Codomain.Value != Core.Domain.Real || !HasARange(solved))
                return solved;
            var asked = new List<Entity>();
            Ask((equation is Equalsf(var left, var right) ? left - right : equation).DomainConditionIn(Core.Domain.Real));
            return asked.Count == 0 ? solved : At(solved);

            void Ask(Entity condition)
            {
                if (condition is Andf(var one, var other))
                {
                    Ask(one);
                    Ask(other);
                }
                else if (condition.ContainsNode(x) && condition.InnerSimplified is var part && part != Entity.Boolean.True && !asked.Contains(part))
                    asked.Add(part);
            }

            static bool HasARange(Set set) => set switch
            {
                Unionf(Set one, Set other) => HasARange(one) || HasARange(other),
                Interval or SpecialSet => true,
                ConditionalSet { Predicate: Andf(_, Inf(_, SpecialSet)) } => true,
                _ => false,
            };

            Set At(Set part)
            {
                switch (part)
                {
                    case Unionf(Set one, Set other):
                        var (first, second) = (At(one), At(other));
                        return ReferenceEquals(first, one) && ReferenceEquals(second, other) ? part : MathS.Union(first, second);
                    case Interval or SpecialSet:
                        return Within(part, asked);
                    // Every number but a few, as the answer to 0 / x = 0 is written.
                    case ConditionalSet(var own, Andf(var already, Inf(var element, SpecialSet range))) when own == x && element == x:
                        return asked.All(condition => HasTheConjunct(already, condition)) ? part : Within(range, asked);
                    default:
                        return part;
                }
            }

            // not x = 0 says nothing of (0; +oo).
            bool HoldsIn(Entity condition, Set range)
                => condition is Notf(Equalsf(var one, var other)) && EquationSolver.SolveBound(one - other, x).InnerSimplified is FiniteSet zeros
                    && zeros.All(zero => range.TryContains(zero is Providedf(var value, _) ? value : zero, out var contains) && !contains);

            Set Within(Set range, List<Entity> conditions)
            {
                conditions = conditions.Where(condition => !HoldsIn(condition, range)).ToList();
                if (conditions.Count == 0)
                    return range;
                var where = conditions.Aggregate(static (all, condition) => all & condition);
                // A condition over the reals is a set of ranges where no other name is in it.
                if (!where.Vars.Any(name => name != x) && Solve(where, x)?.InnerSimplified is Set set and not ConditionalSet
                    && (range == MathS.Sets.C || range == MathS.Sets.R ? set : MathS.Intersection(range, set).InnerSimplified as Set) is { } narrowed)
                    return narrowed;
                return new ConditionalSet(x, where & x.In(range == MathS.Sets.C ? MathS.Sets.R : range));
            }
        }

        /// <summary>
        /// The real ones of <paramref name="roots"/> where the codomain is <see cref="Core.Domain.Real"/>, and
        /// <paramref name="roots"/> otherwise. Beside a factor left unsolved the roots of the others are read as they are
        /// alone: <c>(x^2 + 1) (sin(x) + sin(pi x) - 1/3) = 0</c> had the roots <c>i</c> and <c>-i</c> over the reals.
        /// </summary>
        private static Set TheRealOnesOf(Set roots, Entity equation, Variable x)
            => MathS.Settings.Codomain.Value == Core.Domain.Real && roots is Unionf(Set left, Set right)
                ? (Set)MathS.Union(TheRealOnesOf(left, equation, x), TheRealOnesOf(right, equation, x))
                : InTheCodomain(WhereTheEquationHasARealValue(WhereTheFamiliesAreReal(SolutionParameters.WithoutRootsRealNowhere(roots, equation, x), equation, x), equation, x), equation, x);

        /// <summary>
        /// The solution set, or <see langword="null"/> where a part of the statement is declined. Not the empty set where
        /// the roots left out were searched for; see <see cref="NumericalSolving.SearchedRoots"/>.
        /// </summary>
        internal static Set? Solve(Entity expr, Variable x)
            => NumericalSolving.SearchedRoots.UnlessNothingIsLeft(expr, x, SolveAsWritten);

        /// <summary><see cref="Solve"/>, with the empty set where nothing is left of what a search found.</summary>
        private static Set? SolveAsWritten(Entity expr, Variable x)
            => expr switch
            {
                // A statement equal to a truth value is the statement or its negation, and two
                // statements equal are equivalent: (x > 2) = (3 > 1) holds where x > 2 does. The
                // arm for an equation of numbers subtracted them, and answered { }.
                // https://github.com/asc-community/AngouriMath/issues/1549
                Equalsf(Statement left, Statement right) => Solve(Equivalent(left, right), x),

                Equalsf(var left, var right) when left is Set || right is Set
                    => AnalyticalSetSolver.Solve(left, right, x),

                // A divisor that only rounding makes 0 is written as a number that evaluates to its value, before
                // x / (1 - erf(20)) is read as x / 0, as an inequality's is.
                // https://github.com/asc-community/AngouriMath/issues/3102
                Equalsf(var left, var right) when left is not Set && right is not Set && AnalyticalInequalitySolver.DividesByARoundedZero(expr)
                    => AnalyticalInequalitySolver.WithDivisorsNotRoundedToZero(expr) is { } written ? Solve(written, x) : new ConditionalSet(x, expr),

                Equalsf(var left, var right) when left is not Set && right is not Set
                    => WhereARangeHasARealValue(UnsolvedWhereIndependenceIsDenied(
                        TheRealOnesOf(WithTheRootsThatWereMissed(WithoutSpuriousRoots(AsWritten(WhereAnIdentityHasAValue(AnalyticalEquationSolver.Solve(left - right, x), left - right, x), left - right, expr, x), left - right, x), left - right, x), left - right, x),
                        expr, x), left - right, x),

                Equalsf => Empty,

                // x in ZZ and an inequality with an exponential or a factorial in x: a window
                // searched and its tails proved by induction, so that { n in ZZ : 2^n > n^2 }
                // is {0, 1} \/ ZZ /\ [5; +oo) rather than a refusal from the inequality solver.
                // https://github.com/asc-community/AngouriMath/issues/1409
                Andf(Inf(var name, Set integers), ComparisonSign inequality) when name == x && ThresholdSearch.Solve(x, integers, inequality) is { } thresholds => thresholds,
                Andf(ComparisonSign inequality, Inf(var name, Set integers)) when name == x && ThresholdSearch.Solve(x, integers, inequality) is { } thresholds => thresholds,
                Andf(var left, var right) =>
                    Solve(left, x) is { } leftSolved && Solve(right, x) is { } rightSolved ? Conjunction(leftSolved, rightSolved, expr, x) : null,
                Orf(var left, var right) =>
                    Solve(left, x) is { } leftSolved && Solve(right, x) is { } rightSolved ? (Set)MathS.Union(leftSolved, rightSolved) : null,
                Impliesf(var left, var right) => Implication(left, right, x),
                Notf(var operand) => Negation(expr, operand, x),

                // Left as the statement where a limit or an integral in it is another number at some x than its general form.
                // https://github.com/asc-community/AngouriMath/issues/3220
                ComparisonSign comparison when comparison is not Equalsf && InfiniteTerms.HoldsALimitThatIsInfiniteInGeneral(comparison, x) => new ConditionalSet(x, expr),

                // abs(u) of a real u is u where u >= 0 and -u where u < 0, so an inequality in
                // abs(u) is two inequalities without it, each on its own half of the line, and
                // the arms for and and or intersect and unite them. abs(2x - 3) <= 5 was refused.
                // https://github.com/asc-community/AngouriMath/issues/2579
                //
                // Left as the statement, first, where a name stands beside a factor only rounding makes 0: the sign of
                // a (1 - erf(20)) and the end of a x (1 - erf(20)) > 2 are not read off its value.
                // https://github.com/asc-community/AngouriMath/issues/3097
                ComparisonSign comparison when comparison is not Equalsf && comparison.Vars.Any(name => name != x)
                    && comparison.Nodes.Any(node => node is Mulf or Divf && node.ContainsNode(x) && node.Vars.Any(name => name != x)
                        && Entity.HasAProductOfARoundedZero(node)) => new ConditionalSet(x, expr),
                ComparisonSign comparison when comparison is not Equalsf && AnalyticalInequalitySolver.DividesByARoundedZero(comparison) =>
                    AnalyticalInequalitySolver.WithDivisorsNotRoundedToZero(comparison) is { } written ? Solve(written, x) : new ConditionalSet(x, expr),
                ComparisonSign comparison when comparison is not Equalsf && InnermostRealAbs(comparison, x) is { } abs =>
                    Solve(abs.Argument >= 0 & comparison.Substitute(abs, abs.Argument)
                        | abs.Argument < 0 & comparison.Substitute(abs, -abs.Argument), x),

                // An inequality through a logarithm, an exponential with a constant base or an even
                // root, solved as the inequality inside it. ln(x) > 1 was refused.
                // https://github.com/asc-community/AngouriMath/issues/2585
                ComparisonSign comparison when MonotoneInverted(comparison, x) is { } inverted => inverted,

                Greaterf(var left, var right) => OrTheStatement(WhereBothSidesAreReal(
                    WithoutPoles(AnalyticalInequalitySolver.Solve(Minus(left, right), x), Minus(left, right), x), left, right, expr, x), left, right, expr, x),
                // An inequality is over the reals, so of the equation's roots only the real ones
                // are solutions: x^2 + 1 <= 0 was { i, -i }. https://github.com/asc-community/AngouriMath/issues/2733
                LessOrEqualf(var left, var right) => OrTheStatement(WhereBothSidesAreReal(
                    WithoutPoles(AnalyticalInequalitySolver.Solve(Minus(right, left), x, whereZero: Entity.Boolean.True)
                        ?.Unite(EndsOf(Minus(left, right), x)), Minus(left, right), x), left, right, expr, x), left, right, expr, x),
                GreaterOrEqualf(var left, var right) => OrTheStatement(WhereBothSidesAreReal(
                    WithoutPoles(AnalyticalInequalitySolver.Solve(Minus(left, right), x, whereZero: Entity.Boolean.True) is { } above
                        ? (Set)MathS.Union(above, EndsOf(Minus(left, right), x)) : null, Minus(left, right), x), left, right, expr, x), left, right, expr, x),

                Lessf(var left, var right) => OrTheStatement(WhereBothSidesAreReal(
                    WithoutPoles(AnalyticalInequalitySolver.Solve(Minus(right, left), x), Minus(left, right), x), left, right, expr, x), left, right, expr, x),

                Variable when expr == x => new FiniteSet(true),

                // The x in S are the members of S where S is one set, whatever x is. Where x is free in S, the x in S are
                // those in the S of that x: x in { 1, x^2 } holds at 0 and 1, and { 1, x^2 } says nothing of x.
                // https://github.com/asc-community/AngouriMath/issues/3108
                Inf(var var, Set set) when var == x && !set.FreeVariables.Contains(x) => set,
                // f(x) in S: the members of a listed S each as an equation, an interval as its
                // two bounds, and anything else left as the set of x with the property, since
                // a solver that answered "no x" here was answering wrongly -- x^2 in (0; 1) was
                // the empty set. https://github.com/asc-community/AngouriMath/issues/1409
                Inf(var member, Set set) when member == x => InASetOfItself(set, expr, x) ?? new ConditionalSet(x, expr),
                Inf(var member, Set set) when member.ContainsNode(x) => Membership(member, set, x) switch
                {
                    (Set solved, _) => solved,
                    (null, Read: true) => null,
                    _ => new ConditionalSet(x, expr),
                },

                // a x + b = c (mod n): one residue class, or none, by the gcd; a congruence of
                // higher degree by the residues that satisfy it, where the modulus is small
                // enough to list them. https://github.com/asc-community/AngouriMath/issues/1409
                Congruentf(var left, var right, Integer modulus) when Congruence(left - right, modulus, x) is { } classes => classes,
                
                Providedf(var e, var predicate) => TreeAnalyzer.Assuming(predicate, () => Solve(e, x)) is { } solved ? EquationSolver.FilterRoots(solved, predicate, x) : null,
                Piecewise p => EquationSolver.SolvePiecewiseOrNull(p, x, Solve),

                // A statement the solver has no arm for is the set of x with the property, left
                // as written -- not the empty set, which claims there is no such x. A statement
                // that does not mention x is one of everything or of nothing, and the set
                // builder over it evaluates to that.
                _ => new ConditionalSet(x, expr)
            };

        /// <summary>
        /// <paramref name="solved"/>, or the set of <paramref name="x"/> for which <paramref name="statement"/>, an
        /// inequality of <paramref name="left"/> and <paramref name="right"/>, holds, where it was not solved and has a
        /// coefficient that only rounding makes 0: membership in it is decided number by number, by enclosures.
        /// https://github.com/asc-community/AngouriMath/issues/3097
        /// </summary>
        private static Set? OrTheStatement(Set? solved, Entity left, Entity right, Entity statement, Variable x)
            => solved ?? (AnalyticalInequalitySolver.HasACoefficientRoundedToZero(left - right, x) ? new ConditionalSet(x, statement) : null);

        /// <summary>
        /// The <c>x</c> in <paramref name="set"/>, a set with <paramref name="x"/> free in it: as <see cref="Membership"/>
        /// says it of another member, and in a union those in either side, in an intersection those in both, in a
        /// difference those in the first and not in the second, and in <c>{ y : p(y) }</c> those with <c>p(x)</c>.
        /// <see langword="null"/> where that is not solved.
        /// https://github.com/asc-community/AngouriMath/issues/3108
        /// </summary>
        private static Set? InASetOfItself(Set set, Entity statement, Variable x)
        {
            switch (set)
            {
                case Unionf(Set left, Set right):
                    return Solve(x.In(left) | x.In(right), x);
                case Intersectionf(Set left, Set right):
                    return Solve(x.In(left), x) is { } inLeft && Solve(x.In(right), x) is { } inRight ? Conjunction(inLeft, inRight, statement, x) : null;
                case SetMinusf(Set left, Set right):
                    return Solve(x.In(left), x) switch
                    {
                        FiniteSet listed => Conjunction(listed, new ConditionalSet(x, !x.In(right)), statement, x),
                        // Only where each member of the second has a value at every x: 0 is not shown to be in RR \ { 1/x }.
                        // And where it is a polynomial, whose roots are all listed: of x = floor(x) and x = 30 sin(x) the
                        // equation solver lists the ones Newton's method found, and 11 was left in RR \ { floor(x) }.
                        { } within and not ConditionalSet when right is FiniteSet members
                            && members.All(member => TreeAnalyzer.TryGetPolynomial(member, x, out var monomials) && monomials.Keys.All(power => power.Sign >= 0)
                                && member.DomainCondition.InnerSimplified is Entity.Boolean { Value: true })
                            && Solve(x.In(right), x) is FiniteSet without => (Set)MathS.SetSubtraction(within, without),
                        _ => null,
                    };
                case ConditionalSet { Var: var bound, Predicate: var predicate }:
                    return Solve(predicate.Substitute(bound, x), x);
                // x = { x } is an equation between sets, which says nothing of a number x.
                case FiniteSet listed when listed.Any(member => member is Set && member.FreeVariables.Contains(x)):
                    return null;
                default:
                    return Membership(x, set, x).Solved;
            }
        }

        /// <summary>
        /// The <c>x</c> at which <paramref name="member"/> has a value and it is real, which is in <paramref name="line"/>;
        /// the set of those <c>x</c> as written where its poles are not found as finitely many numbers, as those of tan(x).
        /// </summary>
        private static Set? WhereItIsARealNumber(Entity member, Set line, Variable x)
        {
            var conditions = new HashSet<Entity>();
            AddConjuncts(member.DomainCondition, x, conditions);
            return Meet(MathS.Sets.R, conditions, x) is null
                ? new ConditionalSet(x, member.In(line))
                : WhereBothSidesAreReal(WithoutPoles(MathS.Sets.R, member, x), member, Integer.Zero, member.In(line), x);
        }

        /// <summary>
        /// The <c>x</c> with <c>f(x)</c> in a set: for a listed set, the union of the equations
        /// <c>f(x) = s</c>; for an interval, the conjunction of its bounds, each strict or not as
        /// the end is, and for one without a bound where <c>f(x)</c> is real. <c>Read</c> is false for a set that is neither, and the solution set is
        /// <see langword="null"/> there and where the solver declines what it was read as.
        /// </summary>
        private static (Set? Solved, bool Read) Membership(Entity member, Set set, Variable x)
        {
            switch (set)
            {
                case FiniteSet listed:
                    Set? union = null;
                    foreach (var element in listed)
                    {
                        if (Solve(member.Equalizes(element), x) is not { } solutions)
                            return (null, true);
                        union = union is null ? solutions : MathS.Union(union, solutions);
                    }
                    return (union ?? Set.Empty, true);
                case Interval when InfiniteTerms.CanBeInfinite(member, x):
                    return (new ConditionalSet(x, member.In(set)), true);
                case Interval interval:
                    Entity? condition = null;
                    if (interval.Left.Evaled != Real.NegativeInfinity)
                        condition = interval.LeftClosed ? member >= interval.Left : member > interval.Left;
                    if (interval.Right.Evaled != Real.PositiveInfinity)
                    {
                        var upper = interval.RightClosed ? member <= interval.Right : member < interval.Right;
                        condition = condition is null ? upper : condition & upper;
                    }
                    // The whole line, of which every real number is a member, and i and a member without a value are none:
                    // sqrt(x) in (-oo; +oo) was RR. https://github.com/asc-community/AngouriMath/issues/3205
                    return (condition is null ? WhereItIsARealNumber(member, set, x) : Solve(condition, x), true);
                default:
                    return (null, false);
            }
        }
    }
}
