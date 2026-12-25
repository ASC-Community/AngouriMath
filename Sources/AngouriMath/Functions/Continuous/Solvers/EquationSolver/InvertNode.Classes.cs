//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Exceptions;
using AngouriMath.Functions.Algebra;
using AngouriMath.Functions.Algebra.AnalyticalSolving;

namespace AngouriMath
{
    partial record Entity : ILatexizeable
    {
        partial record Number
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => throw new AngouriBugException("This function must contain " + nameof(x));
        }

        partial record Variable
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) => new[] { value };
        }

        partial record Matrix
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) => new[] { this };
        }

        // The transpose is its own inverse. The determinant, the trace and an entry forget most of the matrix, and
        // no matrix is found from one of them. https://github.com/asc-community/AngouriMath/issues/2147
        partial record Transposef
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Argument.Invert(new Transposef(value), x);
        }

        partial record Determinantf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) => null;
        }

        partial record Tracef
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) => null;
        }

        partial record MatrixEntryf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) => null;
        }

        // Neither product determines an operand from its value and the other operand: dot(a, b) = c leaves every
        // component of a but one free, and cross(a, b) = c a multiple of b. https://github.com/asc-community/AngouriMath/issues/105
        partial record DotProductf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) => null;
        }

        partial record CrossProductf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) => null;
        }

        // Each function and operator processing
        partial record Sumf
        {
            // x + a = value => x = value - a
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Augend.ContainsNode(x) ? Augend.Invert(value - Addend, x) : Addend.Invert(value - Augend, x);
        }

        partial record Minusf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Minuend.ContainsNode(x)
                // x - a = value => x = value + a
                ? Minuend.Invert(value + Subtrahend, x)
                // a - x = value => x = a - value. This used to return `value - Minuend`,
                // the negation of the right answer, which is why solving
                // `a = 1 / (b - c)` for c gave `1/a - b` instead of `b - 1/a`.
                : Subtrahend.Invert(Minuend - value, x);
        }

        partial record Mulf
        {
            // x * a = value => x = value / a, with a minus sign in front of a moved onto value
            // Over the reals, a factor that need not be real, as ln(b), makes a root that need not be either: e ^ (x ln(b)) = c,
            // solved as x ln(b) = ln(c), was { ln(c) / ln(b) }, which is not real at b = -1 and c = 2.
            // https://github.com/asc-community/AngouriMath/issues/2956
            // An infinite factor leaves no x, where the quotient by it is 0: ln(ln(x) ln(0)) = 2 was solved as ln(x) = e ^ 2 / (-oo)
            // and was { 1 }.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                InfiniteTerms.IsNeverFinite(Multiplier.ContainsNode(x) ? Multiplicand : Multiplier) ? Enumerable.Empty<Entity>()
                : Multiplier.ContainsNode(x)
                ? Powf.OnlyTheRealOnesBy(Multiplicand, Multiplier.Invert(PolynomialSolver.Quotient(value, Multiplicand), x), x)
                : Powf.OnlyTheRealOnesBy(Multiplier, Multiplicand.Invert(PolynomialSolver.Quotient(value, Multiplier), x), x);
        }

        partial record Divf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Dividend.ContainsNode(x)
                // x / a = value => x = a * value, real over the reals only where it is, as for a product
                ? Powf.OnlyTheRealOnesBy(Divisor, Dividend.Invert(value * Divisor, x), x)
                // a / x = value => x = a / value, where value is not 0, which a / x never is for
                // a number a other than 0: tan(1/x) = 0 is 1/x = pi n, so x = 1/(pi k) for a whole
                // k other than 0, and the family was dropped whole for its member 1/0.
                // https://github.com/asc-community/AngouriMath/issues/2710
                // Nor is a / x ever 0 / 0: with a name in a or the value, a / value is a root only where neither is 0.
                // 1/x = a was { 1/a }, no root at a = 0, and b^(1/x) = c had 1/log(b, c) at c = 1, which is 1/0.
                // https://github.com/asc-community/AngouriMath/issues/2956
                : WhereNeitherIsZero(Dividend, value, Divisor.Invert(Dividend / (Dividend.Evaled is Complex { IsZero: false } ? Powf.WhereAPowerCanBe(value, false) : value), x));

            /// <summary>
            /// <paramref name="roots"/> of <c>a / x = v</c>, for <paramref name="dividend"/> <c>a</c> and <paramref name="value"/>
            /// <c>v</c>, each provided that <c>a</c> and <c>v</c> are not 0 where either has a name of the caller's in it, and
            /// where that is not shown to hold. A whole parameter the solve minted is ranged by <see cref="Powf.WhereAPowerCanBe"/>.
            /// </summary>
            private static IEnumerable<Entity>? WhereNeitherIsZero(Entity dividend, Entity value, IEnumerable<Entity>? roots)
            {
                if (roots is null)
                    return null;
                Entity? condition = null;
                foreach (var part in new[] { dividend, value })
                {
                    var bare = part;
                    while (bare is Providedf(var expression, _))
                        bare = expression;
                    if (!bare.Vars.Any(name => SolutionParameters.Current?.SetOf(name) is null))
                        continue;
                    var notZero = !bare.EqualTo(Integer.Zero);
                    condition = condition is null ? notZero : condition & notZero;
                }
                if (condition is null)
                    return roots;
                var simplified = condition.InnerSimplified;
                var decided = simplified as Boolean ?? simplified.Evaled as Boolean;
                return decided == Boolean.True ? roots
                    : decided == Boolean.False ? Enumerable.Empty<Entity>()
                    : roots.Select(root => root is Providedf(var expression, var already) ? expression.Provided(already & simplified) : root.Provided(simplified)).ToList();
            }
        }

        partial record Modf
        {
            // x mod a = value has one solution per period, and is solved the way the
            // trigonometric inversions are, with a whole parameter n. The remainder is the
            // floored one, taking the sign of the divisor -- -1 mod 4 is 3, 5 mod (-4) is -3 and
            // 5/2 mod 2 is 1/2 -- so it takes each value in [0, a) once per period for a positive
            // a, and each in (a, 0] for a negative one. So x = value + |a| n for every whole n
            // where value is in that range -- the same family as value + a n, since n runs over
            // every whole number -- and there is no x where it is not: (x mod 4) + 1 = 3 is
            // x = 2 + 4 n, the congruence x = 2 (mod 4) written out. A divisor with x in it, or a
            // divisor or value that is not a number, leaves the equation unsolved, which is not
            // the same as claiming it has no solution.
            // https://github.com/asc-community/AngouriMath/issues/1629
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                if (Divisor.ContainsNode(x)
                    || Divisor.Evaled is not Real { IsFinite: true, IsZero: false } period
                    || value.Evaled is not Real { IsFinite: true } remainder)
                    return null;
                var inRange = period.IsNegative
                    ? (remainder.IsNegative || remainder.IsZero) && remainder > period
                    : !remainder.IsNegative && remainder < period;
                if (!inRange)
                    return Enumerable.Empty<Entity>();
                var step = period.IsNegative ? (-Divisor).InnerSimplified : Divisor;
                return Dividend.Invert(value + step * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z), x);
            }
        }

        partial record Powf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                if (Base.ContainsNode(x))
                {
                    if (Exponent is Integer { EInteger: var pow })
                    {
                        // x^n = v has |n| roots for a negative n as well, those of x^|n| = 1/v:
                        // each n-th root of v times a root of unity of order |n|, whose n-th
                        // power is 1. GetAllRootsOf1 counts up to its argument, so given -2 it
                        // gave no roots at all, and 1/(1 + x^(-2)) = 1/2 was answered { }. A
                        // negative power is never zero, so x^(-2) = 0 is the one that has none.
                        // https://github.com/asc-community/AngouriMath/issues/2144
                        if (pow.IsZero)
                            return null;
                        if (pow.Sign < 0 && value.Evaled is Complex { IsZero: true })
                            return Enumerable.Empty<Entity>();
                        // And x^(-2) = 2 pi n is the same away from n = 0.
                        // https://github.com/asc-community/AngouriMath/issues/2710
                        if (pow.Sign < 0)
                            value = WhereAPowerCanBe(value, false);
                        // Over the reals a whole power of a real x is real, and an even one not negative, so a value
                        // with a name that need not be real has a real preimage only where it is real, and not
                        // negative for an even power: log(b, x^2) = 1 was { sqrt(b), -sqrt(b) } at b = -4, which are
                        // 2i and -2i. A value real wherever it is defined is left to the check of the roots.
                        // https://github.com/asc-community/AngouriMath/issues/2956
                        if (Base == x && pow.Abs() > 1 && value.Vars.Any() && IsTheUnknownOverTheReals(x) && MayBeOffTheRealLineWhereDefined(value))
                        {
                            var isReal = MathS.Im(value).EqualTo(Integer.Zero);
                            var where = (pow.IsEven ? isReal & new GreaterOrEqualf(MathS.Re(value), Integer.Zero) : isReal).InnerSimplified;
                            var decided = where as Boolean ?? where.Evaled as Boolean;
                            if (decided == Boolean.False)
                                return Enumerable.Empty<Entity>();
                            if (decided != Boolean.True)
                                return Number.GetAllRootsOf1(pow.Abs()).Select(root => (root * MathS.Pow(value, 1 / Exponent)).Provided(where)).ToList();
                        }
                        return Together(Number.GetAllRootsOf1(pow.Abs()).Select(root => Base.Invert(root * MathS.Pow(value, 1 / Exponent), x)));
                    }
                    // Nor to an exponent that only rounding makes 0, whose reciprocal has no value here: x^(1 - erf(20)) = 2.
                    // https://github.com/asc-community/AngouriMath/issues/3102
                    if (IsZeroOnlyByRounding(Exponent))
                        return null;
                    // A power to an infinite real exponent is 0, infinite or without a value, and the preimage v ^ (1 / (-oo)) is 1:
                    // e ^ (ln(x) ln(0)) = 2 is x ^ (-oo) = 2, and was { 1 }.
                    // https://github.com/asc-community/AngouriMath/issues/2956
                    if (Exponent is Real { IsFinite: false } && value.Evaled is not Complex { IsZero: true })
                        return value.Evaled is Complex ? Enumerable.Empty<Entity>() : null;
                    // A symbolic exponent p leaves the equation unsolved, but for a value of 0. The
                    // preimages of v are e^((ln(v) + 2 pi i k)/p) for each whole k whose
                    // (ln(v) + 2 pi i k)/p is a principal logarithm, as many as p's size allows, and
                    // more again where p turns out to be a rational the evaluator takes the real
                    // root for, (-8)^(2/3) being 4. v^(1/p) alone was answered, which misses -2
                    // from x^a = 4 at a = 2, and is no preimage at all of -1 under x^(1/a) at
                    // a = 2, its power being 1. Only 0 has one preimage, 0, wherever it has any;
                    // and over the reals a positive base to a real exponent is one-to-one on the
                    // positive reals, so there v^(1/p) is the only preimage, as for the e ^ x an
                    // exponential equation is solved in.
                    // https://github.com/asc-community/AngouriMath/issues/2938
                    if (Exponent.Evaled is not Number && value.Evaled is not Complex { IsZero: true }
                        && !(MathS.Settings.Codomain.Value == Core.Domain.Real && TreeAnalyzer.IsKnown(new Greaterf(Base, Integer.Zero))))
                        return null;
                    // There the power is positive, so only a positive value has that preimage: u^y + u^(-y) = -2,
                    // for u = e^x, had the root (-1)^(1/y), and cosh(x y) = -1 the root ln((-1)^(1/y)), where it
                    // has none over the reals. https://github.com/asc-community/AngouriMath/issues/2908
                    if (Exponent.Evaled is not Number && MathS.Settings.Codomain.Value == Core.Domain.Real
                        && TreeAnalyzer.IsKnown(new Greaterf(Base, Integer.Zero)) && IsRealAtEveryRealValue(Exponent))
                        return !value.Vars.Any()
                            ? value.Evaled is Real { IsPositive: true } ? Base.Invert(MathS.Pow(value, 1 / Exponent), x) : Enumerable.Empty<Entity>()
                            : Base.Invert(MathS.Pow(value, 1 / Exponent), x)?.Select(root => root.Provided(new Greaterf(value, Integer.Zero)));
                    // And to an exponent that is not real at every real value, as ln(y) for (e ^ x) ^ ln(y), which
                    // y ^ x is written as, v ^ (1/p) is a positive preimage only where it is a positive real whose
                    // power is v: y^x + y^(2x) = 2 had the root ln((-2) ^ (1 / ln(y))) at every y, not real at
                    // y = 37/100, and real at y = e^(1/2), where it is ln(4) and y ^ ln(4) is 2. v ^ (1/p) is
                    // e ^ (ln(v) / p), whose power is v where ln(v) / p is real: that disjunct decides the power
                    // where comparing two values of it could not.
                    // https://github.com/asc-community/AngouriMath/issues/3008
                    if (Exponent.Evaled is not Number && MathS.Settings.Codomain.Value == Core.Domain.Real
                        && TreeAnalyzer.IsKnown(new Greaterf(Base, Integer.Zero)))
                    {
                        var candidate = MathS.Pow(value, 1 / Exponent);
                        var positivePreimage = MathS.Im(candidate).EqualTo(Integer.Zero) & new Greaterf(MathS.Re(candidate), Integer.Zero)
                                               & (MathS.Im(MathS.Ln(value) / Exponent).EqualTo(Integer.Zero) | MathS.Pow(candidate, Exponent).EqualTo(value));
                        return Base.Invert(candidate, x)?.Select(root => root.Provided(positivePreimage));
                    }
                    if (Exponent.Evaled is Real { IsNegative: true })
                        value = WhereAPowerCanBe(value, false);
                    if (PreimagesOfANumber(value) is { } preimages)
                        return Together(preimages.Select(preimage => Base.Invert(preimage, x)));
                    if (PreimagesBeyondThePrincipal(value, out var beyond))
                        return beyond is null ? null : Together(beyond.Select(preimage => Base.Invert(preimage, x)));
                    var principal = Base.Invert(MathS.Pow(value, 1 / Exponent), x)
                        ?.Select(root => root.Provided(InTheRange(value)));
                    // With an even numerator a negative base has a positive power, (-8)^(2/3) = 4,
                    // so a positive value has the negative of its principal preimage for a
                    // preimage as well: x^(2/3) = 4 is 8 and -8.
                    if (principal is { } && TakesTheRealRootOfANegative(out var oddNumerator) && !oddNumerator)
                        return Base.Invert(-MathS.Pow(value, 1 / Exponent), x) is { } negative
                            ? principal.Concat(negative.Select(root => root.Provided(new Greaterf(value, Integer.Zero))))
                            : null;
                    return principal;
                }  
                // Over the reals a positive base to a real power is positive, so a value that is not
                // a positive real is no power of it: e^x = -1 has no real root, and log(e, -1) is
                // i pi. https://github.com/asc-community/AngouriMath/issues/2425
                var overTheReals = MathS.Settings.Codomain.Value == Core.Domain.Real;
                if (overTheReals && IsNotAPowerOverTheReals(value, x))
                    return Enumerable.Empty<Entity>();
                // a ^ f = value is e ^ (f ln(a)) = value, so f ln(a) is ln(value) + 2 pi i n for
                // every whole n, and the principal logarithm log(a, value) is the n = 0 root alone:
                // e ^ x = 2 is ln(2) + 2 pi i n, and 2 ^ x = 5 is log(2, 5) + 2 pi i n / ln(2). Over the
                // reals, with f real, every n but 0 takes f ln(a) off the real line, so there the
                // principal root is the only one -- except where the exponent is i times something,
                // e ^ (i t) = value, which is how the trigonometric equations are solved: then
                // t = ln(value) / i + 2 pi n, a family in either reading.
                // https://github.com/asc-community/AngouriMath/issues/2319
                // A positive base has a positive real power, and only there is the value positive.
                value = WhereAPowerCanBe(value, overTheReals && Rotated() is null && Base.Evaled is Real { IsPositive: true });
                // Where the value is -1, i or -i, t is its argument, pi, pi / 2 or -pi / 2, and not
                // ln(-1) / i, which folds only as far as i pi / i: sin(2x) = sin(x) had the root
                // ln(-1) / i + 2 pi n. https://github.com/asc-community/AngouriMath/issues/2581
                if (Rotated() is { } angle)
                    return angle.Invert((value.InnerSimplified is Complex point && Logf.UnitCircleArgument(point) is { } argument
                                            ? argument : MathS.Log(Base, value) / MathS.i)
                                        + 2 * MathS.pi * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z), x);
                if (overTheReals)
                    return RealExponents(value, x);
                if (Base.Evaled is Complex { IsZero: true } || Base.Evaled == Integer.One)
                    return Exponent.Invert(MathS.Log(Base, value), x);
                // e ^ (f ln(a)) is never 0, so a base with a name in it, taken as not 0, has no root there: log(a, 0) is
                // an infinity. https://github.com/asc-community/AngouriMath/issues/3143
                if (Base.Vars.Any() && value.Evaled is Complex { IsZero: true } && !IsZeroOnlyByRounding(value))
                    return Enumerable.Empty<Entity>();
                var turn = 2 * MathS.pi * MathS.i * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z);
                var family = Exponent.Invert(MathS.Log(Base, value) + (Base == MathS.e ? turn : turn / MathS.Ln(Base)), x);
                // The evaluator takes a negative base to a rational power with an odd denominator
                // below ten as the real root, (-8)^(2/3) being 4, which no principal power is: so
                // (-8)^x = 4 has 2/3 for a root beyond the family. A whole power is principal, and
                // in the family already. https://github.com/asc-community/AngouriMath/issues/2956
                if (family is { } && !Base.Vars.Any() && Base.Evaled is Real { IsNegative: true }
                    && !value.Vars.Any() && value.Evaled is Complex { IsFinite: true, IsZero: false }
                    && MathS.Log(MathS.Abs(Base), MathS.Abs(value)).Evaled is Rational real and not Integer
                    && IsDecided(MathS.Pow(Base, real).EqualTo(value)) == Boolean.True
                    && Exponent.Invert(real, x) is { } realRoot)
                    return family.Concat(realRoot);
                // And so for a base or a value with a name in it, where the base may be a negative
                // real: b ^ x = 4 has 2/3 at b = -8. The candidate is log(-b, |value|), and a root
                // where b is negative and its power is the value. A base of -1 and a value of 0 are
                // left out before the power is asked for, log(1, |value|) and log(-b, 0) having no
                // value: b ^ x = 2 at b = -1 is the family alone, as it was.
                // https://github.com/asc-community/AngouriMath/issues/2962
                if (family is { } && (Base.Vars.Any() || value.Vars.Any())
                    && (Base.Vars.Any() ? !TreeAnalyzer.IsKnown(new Greaterf(Base, Integer.Zero)) : Base.Evaled is Real { IsNegative: true }))
                {
                    var candidate = MathS.Log(-Base, MathS.Abs(value));
                    var condition = (new Lessf(Base, Integer.Zero) & !Base.EqualTo(Integer.MinusOne) & !value.EqualTo(Integer.Zero)
                                     & MathS.Pow(Base, candidate).EqualTo(value)).InnerSimplified;
                    if ((condition as Boolean ?? condition.Evaled as Boolean) is { } decided)
                        return decided == Boolean.True && Exponent.Invert(candidate, x) is { } decidedRoot ? family.Concat(decidedRoot) : family;
                    return Exponent.Invert(candidate, x) is { } realRoots
                        ? family.Concat(realRoots.Select(root => root.Provided(condition)))
                        : family;
                }
                return family;
            }

            /// <summary>
            /// The real <c>f</c> with <c>a ^ f = value</c>, for this power <c>a ^ f</c>. A positive
            /// base has one, <c>log(a, value)</c>, where the value is positive. Of any other base,
            /// <c>|a| ^ f = |value|</c> for a real <c>f</c>, whether the power is principal or the
            /// evaluator's real root of a negative base, so <c>log(|a|, |value|)</c> is the one
            /// candidate, and a root exactly where its power is the value: (-2)^x = 4 is 2, and
            /// (-8)^x = 4 is 2/3, where <c>log(-2, 4)</c>, which was answered, is not real.
            /// https://github.com/asc-community/AngouriMath/issues/2956
            /// </summary>
            private IEnumerable<Entity>? RealExponents(Entity value, Entity x)
            {
                var principal = MathS.Log(Base, value);

                // A base e^(i t) of modulus 1 to a real power f is e^(i t f), which runs round the unit
                // circle once for each 2 pi / t, so a value on the circle has a family of real roots and
                // any other value none: (-1)^x = 1 is 2 n for every whole n, where {0} was answered.
                IEnumerable<Entity>? OnTheUnitCircle()
                    => Roots(principal + (2 * MathS.pi / MathS.Arg(Base)).InnerSimplified * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z),
                        MathS.Abs(value).EqualTo(Integer.One), x);
                if (Base.Evaled is Real { IsPositive: true } || TreeAnalyzer.IsKnown(new Greaterf(Base, Integer.Zero)))
                    return Exponent.Invert(principal, x);
                var numbers = !Base.Vars.Any() && !value.Vars.Any();
                if (!Base.Vars.Any() && Base != Integer.One && Logf.IsRealOverTheReals(Exponent) && IsDecided(MathS.Abs(Base).EqualTo(Integer.One)) == Boolean.True)
                    return OnTheUnitCircle();
                if (numbers && (Base.Evaled is not Complex { IsFinite: true, IsZero: false } @base
                                || Number.Abs(@base) == Integer.One))
                    return Exponent.Invert(principal, x);
                var candidate = MathS.Log(MathS.Abs(Base), MathS.Abs(value));
                var isARoot = MathS.Pow(Base, candidate).EqualTo(value);
                if (numbers)
                    return IsDecided(isARoot) is { } decided
                        ? decided == Boolean.True ? Exponent.Invert(candidate.InnerSimplified, x) : Enumerable.Empty<Entity>()
                        : Exponent.Invert(principal, x);
                // A real base: log(a, value) where a is positive, or where log(a, value) is 0 or 1,
                // which a negative base has as well; and for a negative base the candidate where it
                // is a root. A base of -1 keeps its root 0 of (-1) ^ x = 1, as it was.
                if (Logf.IsRealOverTheReals(Base) && Logf.IsRealOverTheReals(value))
                {
                    var aBase = !Base.EqualTo(Integer.Zero) & !Base.EqualTo(Integer.One);
                    var positive = (new Greaterf(Base, Integer.Zero) & new Greaterf(value, Integer.Zero))
                                   | value.EqualTo(Integer.One) | value.EqualTo(Base);
                    var ofItsNegative = MathS.Log(-Base, MathS.Abs(value));
                    var negative = new Lessf(Base, Integer.Zero) & !Base.EqualTo(Integer.MinusOne)
                                   & MathS.Pow(Base, ofItsNegative).EqualTo(value);
                    return Roots(principal, aBase & positive, x)
                        ?.Concat(Roots(ofItsNegative, negative, x) ?? Enumerable.Empty<Entity>());
                }
                // A base of modulus 1 keeps log(a, value) where that is real: i ^ x = -1 is 2.
                var modulus = MathS.Abs(Base);
                return Roots(candidate, !modulus.EqualTo(Integer.Zero) & !modulus.EqualTo(Integer.One) & !value.EqualTo(Integer.Zero) & isARoot, x)
                    ?.Concat(Roots(principal, modulus.EqualTo(Integer.One) & !Base.EqualTo(Integer.One) & MathS.Im(principal).EqualTo(Integer.Zero), x)
                             ?? Enumerable.Empty<Entity>());
            }

            /// <summary>
            /// <paramref name="roots"/>, roots in <paramref name="x"/> of an equation with <paramref name="factor"/> for a
            /// factor or a divisor, each where it is real if the factor is a logarithm of a name, which need not be real.
            /// </summary>
            internal static IEnumerable<Entity>? OnlyTheRealOnesBy(Entity factor, IEnumerable<Entity>? roots, Entity x)
                => MathS.Settings.Codomain.Value == Core.Domain.Real && !factor.ContainsNode(x)
                   && factor.Nodes.Any(node => node is Logf && node.Vars.Any())
                   && MayBeOffTheRealLineWhereDefined(factor)
                    ? OnlyTheRealOnes(roots, x)
                    : roots;

            /// <summary>
            /// Whether <paramref name="expression"/> may have a value off the real line at real values of its names: where
            /// it has a value is not where it has a real one. c / a is real wherever it is defined, and b ^ c and ln(b) are not.
            /// </summary>
            internal static bool MayBeOffTheRealLineWhereDefined(Entity expression)
            {
                var real = expression.DomainConditionIn(Core.Domain.Real).InnerSimplified;
                return real is not Boolean { Value: true } && real != expression.DomainCondition.InnerSimplified;
            }

            /// <summary>Over the reals, whether <paramref name="x"/> is an unknown the caller asked for, and not a name the solver put for a subtree.</summary>
            private static bool IsTheUnknownOverTheReals(Entity x)
                => MathS.Settings.Codomain.Value == Core.Domain.Real && x is Variable { Name: var name } && !name.StartsWith("%");

            /// <summary>
            /// Over the reals, each of <paramref name="roots"/> with a name in it, roots in <paramref name="x"/>, where it
            /// is real. Only for an unknown the caller asked for: a name the solver substituted for a subtree, as
            /// <c>%1</c> for ln(x), need not be real where x is.
            /// </summary>
            internal static IEnumerable<Entity>? OnlyTheRealOnes(IEnumerable<Entity>? roots, Entity x)
                => !IsTheUnknownOverTheReals(x)
                    ? roots
                    : roots?.SelectMany(root => !root.Vars.Any() ? new[] { root } : WhereItIsReal(root));

            /// <summary><paramref name="root"/> where it is real and defined, decided where it can be.</summary>
            private static IEnumerable<Entity> WhereItIsReal(Entity root)
            {
                var (expression, already) = root is Providedf(var written, var condition) ? (written, condition) : (root, (Entity)Boolean.True);
                // Where it is defined as well: e ^ (x ln(b)) = c is ln(c) / ln(b), which is 0 at b = 0 and c = 2.
                var real = (MathS.Im(expression).EqualTo(Integer.Zero) & expression.DomainCondition).InnerSimplified;
                var decided = real as Boolean ?? real.Evaled as Boolean;
                return decided == Boolean.False ? Enumerable.Empty<Entity>()
                    : decided == Boolean.True ? new[] { root }
                    : new[] { expression.Provided(already is Boolean { Value: true } ? real : already & real) };
            }

            /// <summary>Each root of the exponent at <paramref name="value"/>, where <paramref name="condition"/> holds.</summary>
            private IEnumerable<Entity>? Roots(Entity value, Entity condition, Entity x)
            {
                var simplified = condition.InnerSimplified;
                var decided = simplified as Boolean ?? simplified.Evaled as Boolean;
                if (decided == Boolean.False)
                    return Enumerable.Empty<Entity>();
                return decided == Boolean.True
                    ? Exponent.Invert(value, x)
                    : Exponent.Invert(value, x)?.Select(root => root.Provided(simplified));
            }

            /// <summary>The value of a statement about numbers, or <see langword="null"/> where it is not decided.</summary>
            private static Boolean? IsDecided(Entity statement)
            {
                var simplified = statement.InnerSimplified;
                return simplified as Boolean ?? simplified.Evaled as Boolean;
            }

            /// <summary>
            /// Names known real and real numbers under arithmetic and whole powers: real at every real value of its
            /// names, and not only where it has one, as <c>ln(a)</c>, which a rewrite of <c>a ^ x</c> as
            /// <c>e ^ (x ln(a))</c> brings in and which has no real value where <c>a &lt; 0</c>.
            /// </summary>
            private static bool IsRealAtEveryRealValue(Entity expression)
                => expression.Nodes.All(node => node switch
                {
                    Variable name => TreeAnalyzer.IsKnownToBeReal(name),
                    Number => node.Evaled is Real,
                    Sumf or Minusf or Mulf or Divf or Powf { Exponent: Integer } => true,
                    _ => false,
                });

            /// <summary>
            /// <c>t</c> where this is <c>e ^ (i t)</c>, whose preimages in <c>t</c> are a family
            /// <c>2 pi</c> apart; otherwise <see langword="null"/>.
            /// </summary>
            private Entity? Rotated()
                => Base == MathS.e && Exponent is Mulf(var left, var right)
                    ? left == MathS.i ? right : right == MathS.i ? left : null
                    : null;

            /// <summary>
            /// <paramref name="value"/> with each whole parameter of the solve it is linear in ranging
            /// only where the value is a power: away from 0, which no power is, and over the reals
            /// where the value is positive. <c>sin(e ^ x) = 0</c> is <c>e ^ x = 2 pi n</c>, which
            /// has no root at <c>n = 0</c>, and over the reals none for a negative <c>n</c>; so it is
            /// <c>e ^ x = 2 pi k</c> for a whole <c>k</c> other than 0, or a positive one. A new
            /// parameter is minted for that set, since the one in the value may be shared with
            /// another root, as the two of a sine are.
            /// https://github.com/asc-community/AngouriMath/issues/2319
            /// </summary>
            internal static Entity WhereAPowerCanBe(Entity value, bool positive)
            {
                if (SolutionParameters.Current is not { } scope)
                    return value;
                foreach (var parameter in value.Vars.Distinct().ToList())
                {
                    if (scope.SetOf(parameter) != MathS.Sets.Z
                        || SolutionParameters.NumericLine(value, parameter) is not var (a, b))
                        continue;
                    Set? where = null;
                    if (positive)
                    {
                        if (a is not Real ra || b is not Real rb)
                            continue;
                        // a n + b > 0 is n > -b / a for a positive a, and n < -b / a for a negative one.
                        var bound = ((Real)(-rb / ra)).EDecimal;
                        var context = PeterO.Numbers.EContext.ForPrecision(0);
                        where = ra.IsPositive
                            ? MathS.Intersection(MathS.Sets.Z, MathS.Sets.Interval(Integer.Create(bound.RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.Floor)).ToEInteger() + 1), true, Real.PositiveInfinity, false))
                            : MathS.Intersection(MathS.Sets.Z, MathS.Sets.Interval(Real.NegativeInfinity, false, Integer.Create(bound.RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.Ceiling)).ToEInteger() - 1), true));
                    }
                    else if ((-b / a).InnerSimplified is Integer zero)
                        where = MathS.SetSubtraction(MathS.Sets.Z, new Set.FiniteSet(zero));
                    if (where is null)
                        continue;
                    value = value.Substitute(parameter, SolutionParameters.Mint(value, parameter.SplitIndex() is var (prefix, _) ? prefix : parameter.Name, where));
                }
                return value;
            }

            /// <summary>
            /// Whether, for a positive real base and an exponent real at every real
            /// <paramref name="x"/>, <paramref name="value"/> is decidedly not a positive real.
            /// </summary>
            /// <remarks>
            /// Decided on an enclosure of the value, never on its printed form: <c>ln(-1)</c> stays
            /// a node, and only its value says it is <c>i pi</c>. A value is not a positive real
            /// where its imaginary part is enclosed away from zero, where its real part is enclosed
            /// below zero whatever its imaginary part is, or where it is exactly zero. Anything
            /// else -- a value the enclosure cannot separate from the positive reals, or one with a
            /// free variable -- is left to the inversion as before, so this only ever removes a
            /// root it has proved is not one.
            /// </remarks>
            private bool IsNotAPowerOverTheReals(Entity value, Entity x)
            {
                if (x is not Variable variable || value.ContainsNode(x)
                    || !TreeAnalyzer.IsRealValued(Exponent, variable)
                    || Numerics.PreciseEvaluation.Of(Base, EnclosureDigits) is not { } @base
                    || !@base.Im.IsZero || @base.Re.Low.Sign <= 0)
                    return false;
                if (value.Evaled is Integer { IsZero: true })
                    return true;
                if (Numerics.PreciseEvaluation.Of(value, EnclosureDigits) is not { } enclosure)
                    return false;
                return enclosure.Im.Mignitude.Sign > 0 || enclosure.Re.High.Sign < 0;
            }

            private const int EnclosureDigits = 40;

            /// <summary>
            /// Every <c>w</c> whose power is <paramref name="value"/>, a number other than 0, for a
            /// rational exponent <c>p/q</c>, as the evaluator takes the power: principal, but the real
            /// root of a negative real where <see cref="TakesTheRealRootOfANegative"/> says so.
            /// <see langword="null"/> where this does not apply or cannot be decided, which leaves the
            /// principal preimage, as it was taken before.
            /// </summary>
            /// <remarks>
            /// <c>w^(p/q) = v</c> gives <c>w^p = v^q</c>, whose <c>|p|</c> roots are the candidates
            /// <c>|v|^(q/p) e^(i (arg(v) + 2 pi k) q/p)</c>. Each is a preimage exactly where its own
            /// power is <c>v</c>: with <c>arg(w)</c> taken in <c>(-pi; pi]</c>, where <c>p/q arg(w)</c>
            /// is <c>arg(v)</c> plus a whole number of turns, or, for a negative <c>w</c> whose power
            /// is the real root, where <c>p pi</c> is. <c>v^(q/p)</c> alone, which was all that was
            /// taken, need not be one -- <c>(-1)^(2/3)</c> is 1, whose power is 1 -- and it is not the
            /// only one: <c>x^(3/2) = -1</c> was answered <c>{ }</c>, where <c>e^(2 pi i/3)</c> and
            /// <c>e^(-2 pi i/3)</c> are its roots, and <c>x^(5/2) = i</c> lacked <c>-1</c>. The angles
            /// are compared as rational multiples of pi where <c>arg(v)</c> is one; otherwise by value,
            /// since no candidate is then real and the comparison is of whole numbers of turns over
            /// <c>q</c>, which the value tells apart. A candidate that cannot be told off the real line
            /// leaves the principal preimage alone, as before: that is where <c>arg(v)</c> is a
            /// rational multiple of pi that did not fold, and declining there turned answers that
            /// were right into unsolved sets. <see cref="ArgumentOf"/> reads the argument of a real
            /// value, and of a product of such and of numbers, exactly: <c>arg(-sqrt(3))</c> stays
            /// as written, and <c>arctan(sqrt(x)) = -pi/3</c>, which is <c>sqrt(x) = -sqrt(3)</c>,
            /// has no root.
            /// https://github.com/asc-community/AngouriMath/issues/2854
            /// </remarks>
            private List<Entity>? PreimagesOfANumber(Entity value)
            {
                if (Exponent.Evaled is not Rational { ERational: var exponent }
                    || value.Evaled is not Complex { IsFinite: true, IsZero: false } number)
                    return null;
                var (p, q) = (exponent.Numerator, exponent.Denominator);
                if (p.Abs().CompareTo(PeterO.Numbers.EInteger.FromInt32(MaxPreimageCandidates)) > 0
                    || q.CompareTo(PeterO.Numbers.EInteger.FromInt64(1_000_000_000_000)) > 0)
                    return null;
                var two = PeterO.Numbers.ERational.FromInt32(2);
                var reciprocal = PeterO.Numbers.ERational.Create(q, p);
                // A negative real to a power with an odd denominator below ten is the real root.
                var realRootOfANegative = !q.IsEven && q.CompareTo(PeterO.Numbers.EInteger.FromInt32(10)) < 0;
                var inverse = MathS.Pow(value, 1 / Exponent);
                var modulus = MathS.Pow(MathS.Abs(value).InnerSimplified, 1 / Exponent);
                var count = p.Abs().ToInt32Checked();
                var found = new List<Entity>();
                if (ArgumentOf(value) is { } argument)
                {
                    // The angle of v^(q/p) as evaluated: the real root of a negative real is real.
                    var inverseAngle = argument.CompareTo(PeterO.Numbers.ERational.One) == 0
                                       && !p.IsEven && p.Abs().CompareTo(PeterO.Numbers.EInteger.FromInt32(10)) < 0
                        ? (q.IsEven ? PeterO.Numbers.ERational.Zero : PeterO.Numbers.ERational.One)
                        : argument.Multiply(reciprocal);
                    for (var k = 0; k < count; k++)
                    {
                        var angle = ReduceToAHalfTurn(argument.Add(two.Multiply(PeterO.Numbers.ERational.FromInt32(k))).Multiply(reciprocal));
                        var negative = angle.CompareTo(PeterO.Numbers.ERational.One) == 0;
                        var power = negative && realRootOfANegative ? PeterO.Numbers.ERational.FromEInteger(p) : exponent.Multiply(angle);
                        if (!IsWholeTurns(power.Subtract(argument)))
                            continue;
                        var turn = ReduceToAHalfTurn(angle.Subtract(inverseAngle));
                        found.Add(turn.IsZero ? inverse
                                  : angle.IsZero ? modulus
                                  : negative ? -modulus
                                  : inverse * UnitAt(turn));
                    }
                }
                else
                {
                    if ((MathS.Arg(value) / MathS.pi).Evaled is not Real { EDecimal: var turns } || !turns.IsFinite)
                        return null;
                    var context = PeterO.Numbers.EContext.ForPrecision(60);
                    var tolerance = PeterO.Numbers.EDecimal.FromString("1e-30");
                    var decimalReciprocal = reciprocal.ToEDecimal(context);
                    var decimalExponent = exponent.ToEDecimal(context);
                    for (var k = 0; k < count; k++)
                    {
                        var angle = ReduceToAHalfTurn(turns.Add(PeterO.Numbers.EDecimal.FromInt32(2 * k), context).Multiply(decimalReciprocal, context), context);
                        if (DistanceToAWhole(angle, context).CompareTo(tolerance) < 0)
                            return null;
                        var excess = decimalExponent.Multiply(angle, context).Subtract(turns, context).Divide(PeterO.Numbers.EDecimal.FromInt32(2), context);
                        if (DistanceToAWhole(excess, context).CompareTo(tolerance) >= 0)
                            continue;
                        var turn = ReduceToAHalfTurn(two.Multiply(PeterO.Numbers.ERational.FromInt32(k)).Multiply(reciprocal));
                        found.Add(turn.IsZero ? inverse : inverse * UnitAt(turn));
                    }
                }
                return found;
            }

            private const int MaxPreimageCandidates = 64;

            /// <summary>
            /// Whether the preimages of <paramref name="value"/> under this power, with a number for
            /// an exponent, are decided here rather than by the principal preimage alone; then
            /// <paramref name="preimages"/> is every one of them, or <see langword="null"/> where
            /// the equation is better left unsolved. Not decided here: a rational exponent with a
            /// number for a value, which <see cref="PreimagesOfANumber"/> answers; a value that is 0
            /// or not finite; and a real exponent of size below 1 with a value that is not a number,
            /// whose one preimage <see cref="InTheRange"/> states the sector of.
            /// </summary>
            /// <remarks>
            /// <c>w^p = v</c> is <c>e^(p ln(w)) = v</c>, so <c>w</c> is <c>e^((ln(v) + 2 pi i k)/p)</c>
            /// for each whole <c>k</c> whose <c>(ln(v) + 2 pi i k)/p</c> is a principal logarithm,
            /// with its imaginary part in <c>(-pi; pi]</c>. That part is
            /// <c>Im(ln(v)/p) + 2 pi k Re(1/p)</c>, so for a real <c>p</c> there are about
            /// <c>|p|</c> such <c>k</c>, and for an imaginary one either every <c>k</c> or none.
            /// <c>v^(1/p)</c>, which was all that was answered, is the one at <c>k = 0</c>:
            /// <c>x^pi = 2</c> has <c>2^(1/pi) e^(2 i k)</c> for <c>k</c> = -1, 0 and 1, and
            /// <c>x^i = 2</c> has <c>2^(-i) e^(2 pi k)</c> for every whole <c>k</c>; while
            /// <c>x^i = e^10</c> has none, the modulus of <c>w^i</c> being <c>e^(-arg(w))</c>.
            /// With a value that is not a number, which <c>k</c> it is depends on <c>arg(v)</c>, and
            /// each is answered with the sector it holds in, as <see cref="InTheRange"/> states it for
            /// <c>k = 0</c>; an exponent off the real line puts a condition on <c>|v|</c> as well, and
            /// leaves the equation unsolved. Where the evaluator takes <c>v^(1/p)</c> as the real root
            /// of a negative <c>v</c>, <c>(-1)^(2/3)</c> being 1, that is no preimage under
            /// <c>x^(3/2)</c>, and the preimages are written <c>e^((ln(v) + 2 pi i k)/p)</c>. Where it
            /// takes <c>w^p</c> as the real root of a negative <c>w</c>, the negative <c>w</c> are
            /// preimages of a real value of their own, and no principal candidate lands there.
            /// https://github.com/asc-community/AngouriMath/issues/2943
            /// </remarks>
            private bool PreimagesBeyondThePrincipal(Entity value, out List<Entity>? preimages)
            {
                preimages = null;
                if (Exponent.Evaled is not Complex { IsFinite: true, IsZero: false } exponent)
                    return false;
                // Over the reals a real exponent has no preimage off the real line, and the
                // principal one is the only real one with a value that is a number.
                var overTheReals = MathS.Settings.Codomain.Value == Core.Domain.Real;
                // A rational exponent with more numerator than PreimagesOfANumber lists is left
                // unsolved: x^(101/2) = 1 was answered { 1 }, one of its 51 roots.
                if (value.Evaled is Complex { IsFinite: true, IsZero: false })
                    return exponent is Rational { ERational.Numerator: var numerator }
                        ? numerator.Abs().CompareTo(PeterO.Numbers.EInteger.FromInt32(MaxPreimageCandidates)) > 0 && !overTheReals
                        : !(overTheReals && exponent is Real) && PreimagesOfANumberAtAnyExponent(value, overTheReals, out preimages);
                if (value.Evaled is Number)
                    return false;
                // Which k it is depends on |v| as well as on arg(v): unsolved.
                if (exponent is not Real real)
                    return true;
                if (real.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.One) <= 0)
                    return false;
                preimages = overTheReals ? RealPreimagesOfASymbol(value, real) : PreimagesOfASymbol(value, real);
                return true;
            }

            [ConstantField] private static readonly PeterO.Numbers.EContext PreimageContext = PeterO.Numbers.EContext.ForPrecision(60);
            [ConstantField] private static readonly PeterO.Numbers.EDecimal PreimageTolerance = PeterO.Numbers.EDecimal.FromString("1e-30");

            /// <summary>
            /// The preimages of a number other than 0 under a power to an exponent that is a number
            /// but not a rational, or <see langword="null"/> to leave it unsolved: where too many
            /// <c>k</c> qualify, or where one sits too close to the edge of <c>(-pi; pi]</c> for the
            /// value to tell which side it is on.
            /// </summary>
            private bool PreimagesOfANumberAtAnyExponent(Entity value, bool overTheReals, out List<Entity>? preimages)
            {
                preimages = null;
                var context = PreimageContext;
                if ((MathS.Ln(value) / Exponent).Evaled is not Complex { IsFinite: true } scaled
                    || (1 / Exponent).Evaled is not Complex { IsFinite: true } reciprocal
                    || MathS.pi.Evaled is not Real { EDecimal: var pi })
                    return true;
                // The imaginary part of (ln(v) + 2 pi i k)/p is shift + 2 pi k slope.
                var shift = scaled.ImaginaryPart.EDecimal;
                var slope = reciprocal.RealPart.EDecimal;
                var principal = MathS.Pow(value, 1 / Exponent);
                bool NearAWhole(PeterO.Numbers.EDecimal d) => DistanceToAWhole(d, context).CompareTo(PreimageTolerance) < 0;
                if (slope.IsZero)
                {
                    var below = shift.Subtract(pi, context);
                    var above = shift.Add(pi, context);
                    if (below.Abs().CompareTo(PreimageTolerance) < 0 || above.Abs().CompareTo(PreimageTolerance) < 0)
                        return true;
                    preimages = new List<Entity>();
                    // Each member is the principal one times a positive real, so over the reals
                    // the family is there where the principal preimage is real.
                    if (above.Sign > 0 && below.Sign <= 0
                        && (!overTheReals || principal.Evaled is Complex { ImaginaryPart.IsZero: true }))
                    {
                        var n = SolutionParameters.Mint(this + value, "n", MathS.Sets.Z);
                        preimages.Add(principal * MathS.Pow(MathS.e, 2 * MathS.pi * MathS.i * n / Exponent).InnerSimplified);
                    }
                    return true;
                }
                var twoPiSlope = pi.Multiply(slope, context).Multiply(PeterO.Numbers.EDecimal.FromInt32(2), context);
                var a = pi.Subtract(shift, context).Divide(twoPiSlope, context);
                var b = pi.Negate().Subtract(shift, context).Divide(twoPiSlope, context);
                if (NearAWhole(a) || NearAWhole(b))
                    return true;
                var (low, high) = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                if (high.Subtract(low, context).CompareTo(PeterO.Numbers.EDecimal.FromInt32(MaxPreimageCandidates)) > 0)
                    return true;
                var first = low.RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.Ceiling)).ToInt32Checked();
                var last = high.RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.Floor)).ToInt32Checked();
                preimages = WholesFromZero(first, last)
                    .Select(k => k == 0 ? principal : principal * MathS.Pow(MathS.e, 2 * MathS.pi * MathS.i * k / Exponent).InnerSimplified)
                    .ToList();
                return true;
            }

            /// <summary>The whole numbers from <paramref name="first"/> to <paramref name="last"/>, 0 first, then by size.</summary>
            private static IEnumerable<int> WholesFromZero(int first, int last)
                => Enumerable.Range(first, System.Math.Max(0, last - first + 1)).OrderBy(k => System.Math.Abs(k)).ThenBy(k => -k);

            /// <summary>
            /// The real preimages of a real value that is not a number under a power to a real
            /// exponent of size above 1: a positive w has the one positive power, and a negative w a
            /// real power only where the evaluator takes its real root, (-1)^m |w|^p for a numerator m.
            /// <c>x^(3/2) = a</c> is <c>a^(2/3)</c> where <c>a</c> is not negative, and nothing where
            /// it is: <c>a^(2/3)</c> at <c>a = -1</c> is 1, whose power is 1.
            /// https://github.com/asc-community/AngouriMath/issues/2943
            /// </summary>
            private List<Entity> RealPreimagesOfASymbol(Entity value, Real exponent)
            {
                var inverse = MathS.Pow(value, 1 / Exponent);
                Entity notNegative = exponent.IsPositive ? new GreaterOrEqualf(value, Integer.Zero) : new Greaterf(value, Integer.Zero);
                if (!TakesTheRealRootOfANegative(out var oddNumerator))
                    return new List<Entity> { inverse.Provided(notNegative) };
                if (!oddNumerator)
                    return new List<Entity> { inverse.Provided(notNegative), (-inverse).Provided(new Greaterf(value, Integer.Zero)) };
                // An odd numerator below 10 is the denominator of 1/p, and v^(1/p) is then the real
                // root at a negative v as well: x^(5/3) = -32 is (-32)^(3/5) = -8.
                if (Exponent is Rational { ERational: var ratio } && ratio.Numerator.Abs().CompareTo(PeterO.Numbers.EInteger.FromInt32(10)) < 0)
                    return new List<Entity> { inverse };
                return new List<Entity> { inverse.Provided(notNegative), (-MathS.Pow((-value).InnerSimplified, 1 / Exponent)).Provided(new Lessf(value, Integer.Zero)) };
            }

            /// <summary>
            /// The preimages of a value that is not a number under a power to a real exponent of size
            /// above 1, each with the sector of <c>arg(v)</c> it is a preimage in; or
            /// <see langword="null"/> where a sector's edge cannot be told from <c>pm pi</c>.
            /// </summary>
            private List<Entity>? PreimagesOfASymbol(Entity value, Real exponent)
            {
                var context = PreimageContext;
                var positive = exponent.IsPositive;
                var exact = exponent is Rational { ERational: var ratio } ? ratio.Abs() : null;
                var size = exponent.EDecimal.Abs();
                if (size.CompareTo(PeterO.Numbers.EDecimal.FromInt32(2 * MaxPreimageCandidates)) > 0)
                    return null;
                // The sign of s |p| - 2 k - c, exactly for a rational exponent.
                int? Sign(int s, int k, int c)
                {
                    if (exact is { } q)
                        return q.Multiply(PeterO.Numbers.ERational.FromInt32(s)).Subtract(PeterO.Numbers.ERational.FromInt32(2 * k + c)).Sign;
                    var d = size.Multiply(PeterO.Numbers.EDecimal.FromInt32(s), context).Subtract(PeterO.Numbers.EDecimal.FromInt32(2 * k + c), context);
                    return d.Abs().CompareTo(PreimageTolerance) < 0 ? null : d.Sign;
                }
                // arg(w) = (arg(v) + 2 pi k)/p is in (-pi; pi], and short of pi where the evaluator
                // takes the real root of a negative w; so arg(v) is above (-|p| - 2 k) pi and at most
                // (|p| - 2 k) pi for a positive p, and the other way round for a negative one.
                var realRoot = TakesTheRealRootOfANegative(out var oddNumerator);
                var (lowerStrict, upperStrict) = positive ? (true, realRoot) : (realRoot, true);
                var reciprocal = (1 / Exponent).InnerSimplified;
                var sizeExpr = positive ? Exponent : (-Exponent).InnerSimplified;
                // The evaluator takes v^(1/p) as the real root of a negative v: (-1)^(2/3) is 1.
                var realInverse = exact is { } e && !e.Numerator.IsEven
                                  && e.Numerator.CompareTo(PeterO.Numbers.EInteger.FromInt32(10)) < 0;
                var angle = MathS.Arg(value);
                var bound = size.ToEInteger().ToInt32Checked() / 2 + 1;
                var found = new List<Entity>();
                foreach (var k in WholesFromZero(-bound, bound))
                {
                    // lo = -|p| - 2 k and hi = |p| - 2 k, as multiples of pi.
                    if (Sign(-1, k, 1) is not { } loAbove1 || Sign(-1, k, -1) is not { } loAboveMinus1
                        || Sign(1, k, -1) is not { } hiAboveMinus1 || Sign(1, k, 1) is not { } hiAbove1)
                        return null;
                    if ((lowerStrict ? loAbove1 >= 0 : loAbove1 > 0) || hiAboveMinus1 <= 0)
                        continue;
                    // 0 has the one preimage 0, at k = 0 for a positive p, and none for a negative
                    // one; and the condition says so rather than leave arg(0) to be read, which has
                    // no value, and dropped the family 2 pi n of sin(x^(3/2)) = 0 whole at n = 0.
                    Entity condition = positive && k == 0 ? Boolean.True : !value.EqualTo(Integer.Zero);
                    if (loAboveMinus1 > 0)
                    {
                        var lo = ((Integer.Create(-2 * k) - sizeExpr) * MathS.pi).InnerSimplified;
                        condition &= lowerStrict ? new Lessf(lo, angle) : new LessOrEqualf(lo, angle);
                    }
                    if (upperStrict ? hiAbove1 <= 0 : hiAbove1 < 0)
                    {
                        var hi = ((k == 0 ? sizeExpr : sizeExpr - Integer.Create(2 * k)) * MathS.pi).InnerSimplified;
                        condition &= upperStrict ? new Lessf(angle, hi) : new LessOrEqualf(angle, hi);
                    }
                    Entity preimage = realInverse
                        ? MathS.Pow(MathS.e, (k == 0 ? MathS.Ln(value) : MathS.Ln(value) + 2 * k * MathS.i * MathS.pi) * reciprocal)
                        : k == 0 ? MathS.Pow(value, 1 / Exponent)
                        : MathS.Pow(value, 1 / Exponent) * (exponent is Rational { ERational: var r }
                            ? UnitAt(ReduceToAHalfTurn(PeterO.Numbers.ERational.FromInt32(2 * k).Divide(r)))
                            : MathS.Pow(MathS.e, 2 * MathS.pi * MathS.i * k / Exponent).InnerSimplified);
                    found.Add(condition == Boolean.True ? preimage : preimage.Provided(condition));
                }
                // A negative w is a preimage of (-1)^m |w|^p where the evaluator takes its real root.
                if (realRoot)
                    found.Add(oddNumerator
                        ? (-MathS.Pow((-value).InnerSimplified, 1 / Exponent)).Provided(angle.EqualTo(MathS.pi))
                        : (-MathS.Pow(value, 1 / Exponent)).Provided(new Greaterf(value, Integer.Zero)));
                return found;
            }

            /// <summary>
            /// The argument of <paramref name="value"/> as a multiple of pi in <c>(-1; 1]</c>, or
            /// <see langword="null"/>: where it folds to one; where the value is real, by its sign;
            /// for <c>e^z</c>, the imaginary part of <c>z</c> where that is a rational multiple of pi;
            /// and for a product or a quotient, the sum or the difference of its factors'. Neither
            /// <c>arg(-sqrt(3))</c> nor <c>arg(i sqrt(2))</c> nor <c>arg(e^(1 + i pi))</c> folds, and
            /// the codomain of <c>-sqrt(3)</c> is the complex numbers.
            /// </summary>
            private static PeterO.Numbers.ERational? ArgumentOf(Entity value)
            {
                if (MultipleOfPi(MathS.Arg(value).InnerSimplified) is { } folded)
                    return ReduceToAHalfTurn(folded);
                if (RealValue(value) is { IsZero: false } real)
                    return real.IsNegative ? PeterO.Numbers.ERational.One : PeterO.Numbers.ERational.Zero;
                return value switch
                {
                    Powf(var @base, var exponent) when @base == MathS.e && ImaginaryPartOverPi(exponent) is { } turns
                        => ReduceToAHalfTurn(turns),
                    Mulf(var a, var b) when ArgumentOf(a) is { } left && ArgumentOf(b) is { } right
                        => ReduceToAHalfTurn(left.Add(right)),
                    Divf(var a, var b) when ArgumentOf(a) is { } left && ArgumentOf(b) is { } right
                        => ReduceToAHalfTurn(left.Subtract(right)),
                    _ => null
                };
            }

            /// <summary>
            /// The value of <paramref name="expr"/> where it is real: written with no number off the
            /// real line, and evaluated with no imaginary part, so that the part is 0 because nothing
            /// complex was computed rather than because something cancelled.
            /// </summary>
            private static Real? RealValue(Entity expr)
                => !expr.Nodes.Any(node => node is Complex { ImaginaryPart.IsZero: false })
                   && expr.Evaled is Complex { IsFinite: true, ImaginaryPart.IsZero: true, RealPart: var real } ? real : null;

            /// <summary>
            /// <c>t</c> where <paramref name="z"/> is a real number plus <c>i t pi</c> for a rational
            /// <c>t</c>, read off the terms: <c>-(-1 + -i pi)</c>, as the inverse of <c>ln</c> writes
            /// <c>1 + i pi</c>, is 1.
            /// </summary>
            private static PeterO.Numbers.ERational? ImaginaryPartOverPi(Entity z)
            {
                if (RealValue(z) is { })
                    return PeterO.Numbers.ERational.Zero;
                static PeterO.Numbers.ERational? Imaginary(Entity number)
                    => number is Complex { RealPart.IsZero: true, ImaginaryPart: Rational { ERational: var t } } ? t : null;
                return z switch
                {
                    Sumf(var a, var b) => ImaginaryPartOverPi(a) is { } left && ImaginaryPartOverPi(b) is { } right ? left.Add(right) : null,
                    Minusf(var a, var b) => ImaginaryPartOverPi(a) is { } left && ImaginaryPartOverPi(b) is { } right ? left.Subtract(right) : null,
                    Mulf(Rational r, var b) => ImaginaryPartOverPi(b) is { } t ? t.Multiply(r.ERational) : null,
                    Mulf(var a, Rational r) => ImaginaryPartOverPi(a) is { } t ? t.Multiply(r.ERational) : null,
                    Mulf(var a, var b) when Imaginary(a) is { } t && MultipleOfPi(b) is { } m => t.Multiply(m),
                    Mulf(var a, var b) when Imaginary(b) is { } t && MultipleOfPi(a) is { } m => t.Multiply(m),
                    Divf(var a, Rational r) when !r.ERational.IsZero => ImaginaryPartOverPi(a) is { } t ? t.Divide(r.ERational) : null,
                    _ => null
                };
            }

            private static bool IsWholeTurns(PeterO.Numbers.ERational multipleOfPi)
            {
                var half = multipleOfPi.Divide(PeterO.Numbers.ERational.FromInt32(2));
                return half.Numerator.Remainder(half.Denominator).IsZero;
            }

            /// <summary>The same angle, as a multiple of pi, in <c>(-1; 1]</c>.</summary>
            private static PeterO.Numbers.ERational ReduceToAHalfTurn(PeterO.Numbers.ERational multiple)
            {
                var two = PeterO.Numbers.ERational.FromInt32(2);
                multiple = multiple.Subtract(two.Multiply(PeterO.Numbers.ERational.FromEInteger(multiple.Divide(two).ToEInteger())));
                if (multiple.CompareTo(PeterO.Numbers.ERational.One) > 0)
                    multiple = multiple.Subtract(two);
                else if (multiple.CompareTo(PeterO.Numbers.ERational.FromInt32(-1)) <= 0)
                    multiple = multiple.Add(two);
                return multiple;
            }

            private static PeterO.Numbers.EDecimal ReduceToAHalfTurn(PeterO.Numbers.EDecimal multiple, PeterO.Numbers.EContext context)
            {
                var two = PeterO.Numbers.EDecimal.FromInt32(2);
                var turns = multiple.Divide(two, context).RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.Down));
                multiple = multiple.Subtract(two.Multiply(turns, context), context);
                if (multiple.CompareTo(PeterO.Numbers.EDecimal.One) > 0)
                    multiple = multiple.Subtract(two, context);
                else if (multiple.CompareTo(PeterO.Numbers.EDecimal.FromInt32(-1)) <= 0)
                    multiple = multiple.Add(two, context);
                return multiple;
            }

            private static PeterO.Numbers.EDecimal DistanceToAWhole(PeterO.Numbers.EDecimal value, PeterO.Numbers.EContext context)
                => value.Subtract(value.RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.HalfEven)), context).Abs();

            /// <summary><c>e^(i multiple pi)</c>, written as its cosine and sine, exactly.</summary>
            private static Entity UnitAt(PeterO.Numbers.ERational multiple)
            {
                var angle = Rational.Create(multiple.Numerator, multiple.Denominator) * MathS.pi;
                return (MathS.Cos(angle) + MathS.i * MathS.Sin(angle)).InnerSimplified;
            }

            // The principal power z^p is e^(p ln z), so its argument is p arg(z): in (-p pi, p pi]
            // for 0 < p < 1, and in [p pi, -p pi) for -1 < p < 0, where it is never 0. A value
            // outside that sector is no power of anything, and v^(1/p) is then a number whose
            // power is not v: sqrt(y) = x was answered { x ^ 2 }, and sqrt((-1) ^ 2) is 1. For
            // |p| > 1 the sector is the whole plane, and v^(1/p) is a preimage of every v. A
            // symbolic exponent has no sector to state.
            // https://github.com/asc-community/AngouriMath/issues/212
            private Entity InTheRange(Entity value)
            {
                if (Exponent.Evaled is not Real { EDecimal.IsFinite: true } p
                    || p.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.One) >= 0)
                    return Boolean.True;
                // A negative base with an odd numerator has a negative power, (-8)^(1/3) = -2, so
                // the negative reals are in the range as well, and x^(1/3) = -2 is x = -8, as it
                // was before the sector was stated.
                var realRoot = TakesTheRealRootOfANegative(out var oddNumerator);
                var reachesTheNegatives = realRoot && oddNumerator;
                // Where the value is known to be real -- by its codomain, or by what the equation
                // it came from was provided -- arg(value) is 0 or pi, so the sector is the half-line
                // value >= 0 for p > 0 and value > 0 for p < 0, and nothing is stated where that is
                // known as well: sqrt(x) = a provided a > 0 is a ^ 2 provided a > 0. With the
                // negatives it is every real, or every real but 0.
                Entity halfLine = reachesTheNegatives
                    ? (p.IsPositive ? Boolean.True : !value.EqualTo(Integer.Zero))
                    : p.IsPositive ? new GreaterOrEqualf(value, Integer.Zero) : new Greaterf(value, Integer.Zero);
                Entity outside = reachesTheNegatives
                    ? (p.IsPositive ? Boolean.False : value.EqualTo(Integer.Zero))
                    : p.IsPositive ? new Lessf(value, Integer.Zero) : new LessOrEqualf(value, Integer.Zero);
                if (TreeAnalyzer.IsKnown(halfLine))
                    return Boolean.True;
                if (TreeAnalyzer.IsKnown(outside))
                    return Boolean.False;
                if (Conjugatef.IsKnownReal(value) || TreeAnalyzer.IsKnownToBeReal(value))
                    return halfLine;
                var bound = (Exponent * MathS.pi).InnerSimplified;
                var opposite = ((-Exponent).InnerSimplified * MathS.pi).InnerSimplified;
                var angle = MathS.Arg(value);
                // At the edge of the sector v^(1/p) is a negative real, and where the evaluator takes
                // its real root that is no preimage: (e^(2 pi i/3))^(3/2) is -1, and (-1)^(2/3) is 1.
                // https://github.com/asc-community/AngouriMath/issues/2943
                Entity sector = p.IsPositive
                    ? value.EqualTo(Integer.Zero) | (new Lessf(opposite, angle) & (realRoot ? new Lessf(angle, bound) : new LessOrEqualf(angle, bound)))
                    : !value.EqualTo(Integer.Zero) & (realRoot ? new Lessf(bound, angle) : new LessOrEqualf(bound, angle)) & new Lessf(angle, opposite);
                return reachesTheNegatives ? sector | angle.EqualTo(MathS.pi) : sector;
            }

            /// <summary>
            /// Whether a negative real base has a real power, as the evaluator takes it: a rational
            /// power whose denominator is odd and below ten is the real root of a negative real to
            /// the numerator, as Number.Pow's search for a good root finds it, and any other is the
            /// principal power. (-8)^(1/3) is -2, (-8)^(2/3) is 4, and (-1)^(1/11) is not real.
            /// </summary>
            private bool TakesTheRealRootOfANegative(out bool oddNumerator)
            {
                oddNumerator = false;
                if (Exponent is not Rational { ERational: var ratio } || ratio.Denominator.IsEven
                    || ratio.Denominator.CompareTo(PeterO.Numbers.EInteger.FromInt32(10)) >= 0)
                    return false;
                oddNumerator = !ratio.Numerator.IsEven;
                return true;
            }
        }

        // TODO: Consider case when sin(sin(x)) where double-mention of n occures
        partial record Function
        {
            /// <summary>
            /// <paramref name="angle"/> as one rational multiple of pi where it is a sum of them,
            /// and as written otherwise. <c>arccos(-1/2)</c> is exactly <c>pi / 2 - arcsin(-1/2)</c>,
            /// so a root of <c>cos(x) = -1/2</c> was <c>pi / 2 - -pi / 6</c> where it is
            /// <c>2/3 pi</c>, and <c>sin(x) = 1</c> listed <c>pi / 2</c> and <c>pi - pi / 2</c>, one
            /// root twice. Only whole and rational coefficients are read, never a decimal, so the
            /// fold is exact. The angle is reduced into <c>(-pi; pi]</c>, which only a caller adding
            /// <c>2 pi n</c> may ask for. https://github.com/asc-community/AngouriMath/issues/2581
            /// </summary>
            private protected static Entity Angle(Entity angle)
            {
                if (MultipleOfPi(angle.InnerSimplified) is not { } multiple)
                    return angle;
                // Every caller adds 2 pi n, so the angle is taken in (-pi; pi]: sin(x) = -1 had
                // -pi / 2 and 3 pi / 2, one family written twice.
                var two = PeterO.Numbers.ERational.FromInt32(2);
                var turns = multiple.Divide(two).ToEInteger(); // toward zero
                multiple = multiple.Subtract(two.Multiply(PeterO.Numbers.ERational.FromEInteger(turns)));
                if (multiple.CompareTo(PeterO.Numbers.ERational.One) > 0)
                    multiple = multiple.Subtract(two);
                else if (multiple.CompareTo(PeterO.Numbers.ERational.FromInt32(-1)) <= 0)
                    multiple = multiple.Add(two);
                var gcd = multiple.Numerator.Gcd(multiple.Denominator);
                var (numerator, denominator) = gcd.IsZero ? (multiple.Numerator, multiple.Denominator)
                    : (multiple.Numerator.Divide(gcd), multiple.Denominator.Divide(gcd));
                if (numerator.IsZero)
                    return Integer.Zero;
                // Written as the library writes them: pi / 6 and -pi / 2 for a unit numerator, 5/6 * pi
                // otherwise, the coefficient made from its two integers so that no decimal is involved.
                if (numerator.Abs().Equals(PeterO.Numbers.EInteger.One))
                {
                    Entity unit = numerator.Sign < 0 ? -MathS.pi : MathS.pi;
                    return denominator.Equals(PeterO.Numbers.EInteger.One) ? unit : unit / Integer.Create(denominator);
                }
                return Rational.Create(numerator, denominator) * MathS.pi;
            }

            /// <summary>
            /// The rational <c>q</c> with <paramref name="expr"/> exactly <c>q pi</c>, or <see langword="null"/>,
            /// computed on <see cref="PeterO.Numbers.ERational"/> so that no decimal is involved.
            /// </summary>
            private protected static PeterO.Numbers.ERational? MultipleOfPi(Entity expr)
                => expr switch
                {
                    Variable when expr == MathS.pi => PeterO.Numbers.ERational.One,
                    Integer { IsZero: true } => PeterO.Numbers.ERational.Zero,
                    Sumf(var a, var b) => MultipleOfPi(a) is { } p && MultipleOfPi(b) is { } q ? p.Add(q) : null,
                    Minusf(var a, var b) => MultipleOfPi(a) is { } p && MultipleOfPi(b) is { } q ? p.Subtract(q) : null,
                    Mulf(Rational r, var b) => MultipleOfPi(b) is { } q ? r.ERational.Multiply(q) : null,
                    Mulf(var a, Rational r) => MultipleOfPi(a) is { } p ? p.Multiply(r.ERational) : null,
                    Divf(var a, Rational r) when !r.ERational.IsZero => MultipleOfPi(a) is { } p ? p.Divide(r.ERational) : null,
                    _ => null,
                };

            /// <summary>
            /// The real values of an inverse trigonometric function: the multiples <c>q pi</c> with
            /// <c>q</c> from <paramref name="Low"/> to <paramref name="High"/>, each end among them where
            /// its flag says so, and <paramref name="Except"/> not. Its complex values have their real
            /// parts between the two ends, and on the line through an end the half-plane
            /// <paramref name="AboveAtLow"/> names: above the real line at the low end and below it at
            /// the high one where it is <see langword="true"/>, and the other way round where it is not.
            /// </summary>
            private protected sealed record PrincipalRange(int Low, bool LowIn, int High, bool HighIn, int? Except, int Over, bool AboveAtLow)
            {
                private PeterO.Numbers.ERational At(int multiple) => PeterO.Numbers.ERational.Create(multiple, Over);

                private Entity End(int multiple) => (Rational.Create(PeterO.Numbers.ERational.Create(multiple, Over)) * MathS.pi).InnerSimplified;

                /// <summary>
                /// That <paramref name="value"/>, which is not a number, is a value of the function:
                /// <see cref="Boolean.True"/> where that is shown, <see cref="Boolean.False"/> where the
                /// opposite is, and the condition otherwise. Where it is real, as a sign shown against an
                /// end says, the condition is the interval, less the ends already shown inside it;
                /// elsewhere it is stated on its real and imaginary parts. arcsin(x) = abs(a) + 2 has no
                /// root, abs(a) + 2 being above pi / 2, and arccos(x) = abs(a) is cos(abs(a)) provided
                /// abs(a) &lt;= pi. https://github.com/asc-community/AngouriMath/issues/2937
                /// </summary>
                internal Entity Holds(Entity value)
                {
                    if (AlongALine(value) is { } along)
                        return along;
                    Entity low = End(Low), high = End(High);
                    var fromLow = SolutionParameters.SignAgainst(value, low);
                    var toHigh = SolutionParameters.SignAgainst(value, high);
                    if (fromLow is SolutionParameters.Sign.Negative || !LowIn && fromLow is SolutionParameters.Sign.NotPositive
                        || toHigh is SolutionParameters.Sign.Positive || !HighIn && toHigh is SolutionParameters.Sign.NotNegative)
                        return Boolean.False;
                    var except = Except is { } multiple ? End(multiple) : null;
                    if (fromLow is not null || toHigh is not null
                        || Conjugatef.IsKnownReal(value) || TreeAnalyzer.IsKnownToBeReal(value))
                    {
                        var conditions = new List<Entity>();
                        if (!(fromLow is SolutionParameters.Sign.Positive || LowIn && fromLow is SolutionParameters.Sign.NotNegative))
                            conditions.Add(LowIn ? new LessOrEqualf(low, value) : new Lessf(low, value));
                        if (!(toHigh is SolutionParameters.Sign.Negative || HighIn && toHigh is SolutionParameters.Sign.NotPositive))
                            conditions.Add(HighIn ? new LessOrEqualf(value, high) : new Lessf(value, high));
                        if (except is { } && SolutionParameters.SignAgainst(value, except) is not (SolutionParameters.Sign.Positive or SolutionParameters.Sign.Negative))
                            conditions.Add(!value.EqualTo(except));
                        return conditions.Count == 0 ? Boolean.True : conditions.Aggregate((left, right) => left & right);
                    }
                    var re = MathS.Re(value);
                    var im = MathS.Im(value);
                    // On the line through an end only one half-plane is taken, and the real point
                    // where the end is among the real values.
                    Entity Side(bool above, bool withTheRealPoint)
                        => above ? (withTheRealPoint ? new GreaterOrEqualf(im, Integer.Zero) : new Greaterf(im, Integer.Zero))
                                 : (withTheRealPoint ? new LessOrEqualf(im, Integer.Zero) : new Lessf(im, Integer.Zero));
                    Entity holds = new Lessf(low, re) & new Lessf(re, high)
                        | re.EqualTo(low) & Side(AboveAtLow, LowIn)
                        | re.EqualTo(high) & Side(!AboveAtLow, HighIn);
                    return except is { } ? holds & !value.EqualTo(except) : holds;
                }

                /// <summary>
                /// Which members of <paramref name="value"/>, a line <c>a n + b</c> in a whole parameter
                /// <c>n</c> of the solve with <c>a</c> imaginary, are values of the function, where that
                /// is decided by the real part <c>Re(b)</c>, the same at every <c>n</c>. Strictly inside
                /// the range every member is: e ^ arctan(x) = e is arctan(x) = 1 + 2 pi i n, and every
                /// member is tan(1 + 2 pi i n). On the one point the function leaves out, every member
                /// but the real one is, and that one is not: e ^ arccotan(x) = 1 is arccotan(x) = 2 pi i n,
                /// a root at every n but 0, so <c>not n = 0</c>. <see langword="null"/> otherwise: one
                /// whose real part is outside is ruled out by <see cref="Members"/> already, and one on
                /// an edge is left to the condition. https://github.com/asc-community/AngouriMath/issues/2946
                /// </summary>
                private Entity? AlongALine(Entity value)
                {
                    if (SolutionParameters.Current is not { } scope
                        || value.Vars.Distinct().ToList() is not { Count: 1 } vars
                        || vars[0] is not Variable n
                        || !scope.IsOwnWholeParameter(n)
                        || Line(value, n) is not var (slope, constant)
                        || slope.IsZero || !slope.RealPart.IsZero)
                        return null;
                    var context = PeterO.Numbers.EContext.ForPrecision(50);
                    var pi = MathS.DecimalConst.pi;
                    var margin = PeterO.Numbers.EDecimal.FromString("1e-30");
                    var re = constant.RealPart.EDecimal;
                    PeterO.Numbers.EDecimal EndAt(int multiple) => At(multiple).ToEDecimal(context).Multiply(pi, context);
                    if (re.CompareTo(EndAt(Low).Add(margin, context)) <= 0
                        || re.CompareTo(EndAt(High).Subtract(margin, context)) >= 0)
                        return null;
                    if (Except is not { } except || re.Subtract(EndAt(except), context).Abs().CompareTo(margin) > 0)
                        return Boolean.True;
                    // On the point left out: only the member on the real line, Im(b) + Im(a) k = 0, can
                    // be that point, and whether it is is decided exactly.
                    var at = constant.ImaginaryPart.EDecimal.Negate().Divide(slope.ImaginaryPart.EDecimal, context);
                    var k = at.RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.HalfEven));
                    if (at.Subtract(k, context).Abs().CompareTo(margin) > 0)
                        return Boolean.True;
                    var whole = Integer.Create(k.ToEInteger());
                    return MultipleOfPi(value.Substitute(n, whole).InnerSimplified) is { } q && q.CompareTo(At(except)) == 0
                        ? !n.EqualTo(whole)
                        : null;
                }

                /// <summary>
                /// Whether <paramref name="angle"/> is not a value of the function: for a real angle
                /// against the range itself, decided exactly where the angle is a rational multiple of
                /// pi; for a complex one where its real part is outside both ends. An angle that cannot
                /// be told apart from an end, or not evaluated, is not ruled out.
                /// </summary>
                internal bool RulesOut(Entity angle)
                {
                    if (MultipleOfPi(angle) is { } q)
                        return q.CompareTo(At(Low)) is var low && (low < 0 || low == 0 && !LowIn)
                            || q.CompareTo(At(High)) is var high && (high > 0 || high == 0 && !HighIn)
                            || Except is { } except && q.CompareTo(At(except)) == 0;
                    return angle.Evaled is Complex value && OutsideTheEnds(value);
                }

                /// <summary>
                /// Whether the real part of <paramref name="value"/> is outside both ends, by more than
                /// can be told apart from them; then no number with that real part is a value.
                /// </summary>
                private bool OutsideTheEnds(Complex value)
                {
                    var context = PeterO.Numbers.EContext.ForPrecision(50);
                    var pi = MathS.DecimalConst.pi;
                    var margin = PeterO.Numbers.EDecimal.FromString("1e-30");
                    var re = value.RealPart.EDecimal;
                    return re.CompareTo(At(Low).ToEDecimal(context).Multiply(pi, context).Subtract(margin, context)) < 0
                        || re.CompareTo(At(High).ToEDecimal(context).Multiply(pi, context).Add(margin, context)) > 0;
                }

                /// <summary>
                /// The members of <paramref name="value"/>, a line <c>a n + b</c> in a whole
                /// parameter <c>n</c> the equation being solved minted, that are values of the function;
                /// or <see langword="null"/> where it is no such line. A line whose real part moves with
                /// <c>n</c> crosses the range in finitely many members; one whose real part stays has
                /// all of its members or none.
                /// </summary>
                internal List<Entity>? Members(Entity value)
                {
                    if (SolutionParameters.Current is not { } scope
                        || value.Vars.Distinct().ToList() is not { Count: 1 } vars
                        || vars[0] is not Variable n
                        || !scope.IsOwnWholeParameter(n)
                        || scope.SetOf(n) is not { } over
                        || Line(value, n) is not var (slope, constant)
                        || slope.IsZero)
                        return null;
                    var context = PeterO.Numbers.EContext.ForPrecision(50);
                    var pi = MathS.DecimalConst.pi;
                    var a = slope.RealPart.EDecimal;
                    var b = constant.RealPart.EDecimal;
                    // All the members share the real part Re(b), and only one of them can be on the real
                    // line, so it is the real part that rules them out, not the member b: 2 pi i n has
                    // arccotan's left-out 0 at n = 0 only.
                    if (a.IsZero)
                        return OutsideTheEnds(constant) ? new List<Entity>() : null;
                    // a n + b runs from Low pi to High pi between these two, one member wider each way.
                    var first = At(Low).ToEDecimal(context).Multiply(pi, context).Subtract(b, context).Divide(a, context);
                    var last = At(High).ToEDecimal(context).Multiply(pi, context).Subtract(b, context).Divide(a, context);
                    if (first.CompareTo(last) > 0)
                        (first, last) = (last, first);
                    var from = first.RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.Floor)).ToEInteger().Subtract(1);
                    var to = last.RoundToIntegerNoRoundedFlag(context.WithRounding(PeterO.Numbers.ERounding.Ceiling)).ToEInteger().Add(1);
                    if (to.Subtract(from).CompareTo(64) > 0)
                        return null;
                    var members = new List<Entity>();
                    for (var k = from; k.CompareTo(to) <= 0; k = k.Add(1))
                    {
                        var whole = Integer.Create(k);
                        if (!over.TryContains(whole, out var contains))
                            return null;
                        if (!contains)
                            continue;
                        var member = value.Substitute(n, whole).InnerSimplified;
                        if (!RulesOut(member))
                            members.Add(member);
                    }
                    return members;
                }
            }

            /// <summary>
            /// The numbers <c>a</c> and <c>b</c> where <paramref name="value"/> is <c>a n + b</c> in
            /// <paramref name="n"/>, read through sums, differences, and products and quotients by
            /// numbers; otherwise <see langword="null"/>. <c>sin(2 arccos(x)) = -1/2</c> asks for
            /// <c>arccos(x) = (-pi/6 + 2 pi n) / 2</c>, a quotient.
            /// </summary>
            private static (Complex Slope, Complex Constant)? Line(Entity value, Variable n)
            {
                if (value == n)
                    return (Integer.One, Integer.Zero);
                if (!value.ContainsNode(n))
                    return value.Evaled is Complex number ? (Integer.Zero, number) : null;
                switch (value)
                {
                    case Sumf(var a, var b) when Line(a, n) is var (p, q) && Line(b, n) is var (r, t):
                        return (p + r, q + t);
                    case Minusf(var a, var b) when Line(a, n) is var (p, q) && Line(b, n) is var (r, t):
                        return (p - r, q - t);
                    case Mulf(var a, var b) when Line(a, n) is var (p, q) && Line(b, n) is var (r, t):
                        return p.IsZero ? (q * r, q * t) : r.IsZero ? (p * t, q * t) : null;
                    case Divf(var a, var b) when Line(a, n) is var (p, q) && Line(b, n) is var (r, t)
                        && r.IsZero && !t.IsZero:
                        return (p / t, q / t);
                    default:
                        return null;
                }
            }

            /// <summary>
            /// The preimages of <paramref name="value"/> under an inverse trigonometric function whose
            /// values are <paramref name="range"/> and whose argument is <paramref name="argument"/>,
            /// <paramref name="forward"/> being the function it inverts; or <see langword="null"/> where
            /// <paramref name="value"/> is not a family the range cuts. <c>tan(arcsin(x)) = 1</c> is
            /// <c>arcsin(x) = pi/4 + pi n</c>, and only <c>pi/4</c> is a value of arcsin: the family
            /// <c>sin(pi/4 + pi n)</c> had <c>-sqrt(2)/2</c> in it, where the tangent is -1, and a family
            /// is judged by its member at 0. https://github.com/asc-community/AngouriMath/issues/2711
            /// </summary>
            private protected static IEnumerable<Entity>? InvertWithin(PrincipalRange range, Entity argument, System.Func<Entity, Entity> forward, Entity value, Entity x)
                => range.Members(value) is { } members
                    ? Together(members.Select(member => argument.Invert(forward(member), x)))
                    : null;

            /// <summary>
            /// The preimage of <paramref name="value"/>, which is not a number, under an inverse
            /// trigonometric function whose values are <paramref name="range"/>: <c>forward(value)</c>
            /// provided <paramref name="value"/> is a value of the function. It was given
            /// unconditionally, and arcsin(x) = a was answered sin(a), which at a = 2 is sin(2), whose
            /// arcsin is pi - 2. https://github.com/asc-community/AngouriMath/issues/2937
            /// </summary>
            private protected IEnumerable<Entity>? InvertOntoTheRange(PrincipalRange range, System.Func<Entity, Entity> forward, Entity value, Entity x)
            {
                var argument = DirectChildren[0];
                // A value of the same function is in its range wherever it has one: arcsin(x) = arcsin(a)
                // is sin(arcsin(a)), which is a.
                var holds = value.GetType() == GetType() ? Boolean.True : range.Holds(value);
                if (holds == Boolean.False)
                    return Enumerable.Empty<Entity>();
                var roots = argument.Invert(forward(value), x);
                return holds == Boolean.True ? roots : roots?.Select(root => root.Provided(holds));
            }
        }

        partial record Sinf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                // sin(x) = value => x = arcsin(value) + 2pi * n
                Argument.Invert(Angle(MathS.Arcsin(value)) + 2 * MathS.pi * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z), x) is { } first
                // sin(x) = value => x = pi - arcsin(value) + 2pi * n
                && Argument.Invert(Angle(MathS.pi - MathS.Arcsin(value)) + 2 * MathS.pi * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z), x) is { } second
                ? first.Concat(second) : null;
        }

        partial record Cosf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                // cos(x) = value => x = arccos(value) + 2pi * n
                Argument.Invert(Angle(MathS.Arccos(value)) + 2 * MathS.pi * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z), x) is { } first
                // cos(x) = value => x = -arccos(value) + 2pi * n
                && Argument.Invert(Angle(-MathS.Arccos(value)) + 2 * MathS.pi * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z), x) is { } second
                ? first.Concat(second) : null;
        }

        partial record Secantf
        {
            // sec(f(x)) = value
            // 1 / cos(f(x)) = value
            // 1 / value = cos(f(x))
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Argument.Cos().Invert(1 / value, x);
        }

        partial record Cosecantf
        {
            // csc(f(x)) = value
            // 1 / sin(f(x)) = value
            // 1 / value = sin(f(x))
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Argument.Sin().Invert(1 / value, x);
        }

        partial record Tanf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                // tan(x) = value => x = arctan(value) + pi * n
                Argument.Invert(MathS.Arctan(value) + MathS.pi * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z), x);
        }

        partial record Cotanf
        {
            // cotan(x) = value => x = arccotan(value) + pi * n
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Argument.Invert(MathS.Arccotan(value) + MathS.pi * SolutionParameters.Mint(this + value, "n", MathS.Sets.Z), x);
        }

        partial record Logf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                var overTheReals = MathS.Settings.Codomain.Value == Core.Domain.Real;
                // The root carries the value's own condition, so it is read without it here: r_1 provided r_1 > 0,
                // from sgn(ln(x)) = 1, is on the line of a real parameter. https://github.com/asc-community/AngouriMath/issues/3084
                var bare = value;
                while (bare is Providedf(var expression, _))
                    bare = expression;
                if (Base.ContainsNode(x))
                    // log_x(a) = value => a = x ^ value => x = a ^ (1 / value), a base that is 0 or 1
                    // exactly where a is. Of a negative a only value = 1 has a real logarithm, log(a, a).
                    return Within(Base.Invert(overTheReals ? MathS.Pow(Antilogarithm, 1 / value) : PrincipalPower(Antilogarithm, 1 / value, MathS.Ln(Antilogarithm) / value), x), Both(Defined(value, true), overTheReals
                        ? (Antilogarithm.ContainsNode(x) ? Boolean.True : ABaseOverTheReals(Antilogarithm, bare, MathS.Ln(Antilogarithm) / bare, true))
                        : ABase(Antilogarithm, x, InTheStrip(MathS.Ln(Antilogarithm) / bare))));
                // log_a(x) = value => x = a ^ value
                return Within(Antilogarithm.Invert(overTheReals ? MathS.Pow(Base, value) : PrincipalPower(Base, value, value * MathS.Ln(Base)), x), Both(Defined(value, false), overTheReals
                    ? ABaseOverTheReals(Base, bare, bare * MathS.Ln(Base), false)
                    : ABase(Base, x, InTheStrip(Base == MathS.e ? bare : bare * MathS.Ln(Base)))));
            }

            /// <summary>
            /// Where <paramref name="value"/> has a value, and with <paramref name="inTheBase"/> is not 0, which no
            /// logarithm to a base other than 1 is: a logarithm equal to something undefined has no root, and
            /// ln(x) = c ln(b) was { e ^ (c ln(b)) } at b = 0, which is 0 or oo, log(b, x) = log(b, c) { c } at
            /// c = 0, and log(x, a) = c { a ^ (1 / c) } at c = 0, which is NaN. A value with no name in it is left
            /// to the check of the roots.
            /// https://github.com/asc-community/AngouriMath/issues/2956
            /// </summary>
            private static Entity Defined(Entity value, bool inTheBase)
            {
                // The value's own condition is the inversion's to weigh, and a domain would carry it whole.
                while (value is Providedf(var expression, _))
                    value = expression;
                if (!value.Vars.Any())
                    return Boolean.True;
                var condition = inTheBase ? value.DomainCondition & !value.EqualTo(Integer.Zero) : value.DomainCondition;
                var simplified = condition.InnerSimplified;
                return simplified as Boolean ?? simplified.Evaled as Boolean ?? simplified;
            }

            // A condition that carries a condition of its own keeps it outside, as it was without the left one.
            private static Entity Both(Entity left, Entity right)
                => right is Providedf(var condition, var itsOwn) ? Both(left, condition).Provided(itsOwn)
                    : left is Boolean { Value: true } ? right
                    : right is Boolean { Value: true } ? left
                    : left is Boolean { Value: false } || right is Boolean { Value: false } ? Boolean.False
                    : left & right;

            /// <summary>
            /// The principal power <c>a ^ p</c>, which is <c>e ^ w</c> for <paramref name="logarithm"/>
            /// <c>w = p ln(a)</c>, and the root of <c>log(a, x) = p</c> and of <c>log(x, a) = 1 / p</c>.
            /// Written <c>a ^ p</c> it is the evaluator's real root wherever <c>a</c> is a negative real
            /// and <c>p</c> a rational with an odd denominator below ten, (-8)^(1/3) being -2, which no
            /// logarithm of -8 has 1/3 for: log(x, -8) = 3 was { }, its root 1 + sqrt(3) i checked as
            /// -2 and dropped, and log(x, a) = 3 was { a ^ (1/3) }, -2 at a = -8. There, and wherever a
            /// name may make it so, it is <c>e ^ w</c>, which Simplify keeps.
            /// https://github.com/asc-community/AngouriMath/issues/2960
            /// </summary>
            private static Entity PrincipalPower(Entity @base, Entity power, Entity logarithm)
            {
                var mayBeNegative = @base.Vars.Any()
                    ? !TreeAnalyzer.IsKnown(new Greaterf(@base, Integer.Zero))
                    : @base.Evaled is Real { IsNegative: true };
                var mayTakeTheRealRoot = power.Vars.Any() || Core.Compilation.RealProducts.RealRootExponent(power) is not null;
                return mayBeNegative && mayTakeTheRealRoot ? MathS.Pow(MathS.e, logarithm) : MathS.Pow(@base, power);
            }

            /// <summary>
            /// <paramref name="inTheStrip"/>, and over the complex numbers as well a base other than 0
            /// and 1, which have no logarithm: log(1, 1) and log(0, 0) are NaN, so log(b, x) = 2 was
            /// { b ^ 2 } at b = 1, and log(x, a) = 2 was { sqrt(a) } at a = 0. A base that is a number
            /// is left to the check of the roots.
            /// https://github.com/asc-community/AngouriMath/issues/2956
            /// </summary>
            private static Entity ABase(Entity @base, Entity x, Entity inTheStrip)
            {
                if (@base.ContainsNode(x) || !@base.Vars.Any() || inTheStrip is Boolean { Value: false })
                    return inTheStrip;
                var condition = !@base.EqualTo(Integer.Zero) & !@base.EqualTo(Integer.One);
                var simplified = (inTheStrip is Boolean { Value: true } ? condition : condition & inTheStrip).InnerSimplified;
                return simplified as Boolean ?? simplified.Evaled as Boolean ?? simplified;
            }

            /// <summary>
            /// Whether <paramref name="expression"/> is real wherever it is defined over the reals:
            /// every name real, and no number in it off the real line. DomainConditionIn(Real)
            /// alone asks the first, and is True of c i.
            /// </summary>
            internal static bool IsRealOverTheReals(Entity expression)
                => expression.Vars.Any()
                    ? expression.DomainConditionIn(Core.Domain.Real) is Boolean { Value: true }
                      && expression.Nodes.All(node => node is not Complex number || number is Real)
                    : expression.Evaled is Real;

            /// <summary>
            /// Over the reals, where <c>log(b, b ^ v) = v</c> for <c>b</c> the <paramref name="base"/>,
            /// or with <paramref name="inTheBase"/> where <c>log(a ^ (1 / v), a) = v</c> for <c>a</c>
            /// the <paramref name="base"/>. A base of 0 or 1 has no logarithm, log(1, 1) and log(0, 0)
            /// being NaN. A real base below 0 has a real logarithm only of 1 and of itself, log(-1, 1)
            /// = 0 and log(-2, -2) = 1, where log(-2, 4) is not real; so log(b, x) = 2 was { b ^ 2 } at
            /// b = -1, where log(-1, 1) is 0, and holds only for b above 0, while log(b, x) = 0 keeps
            /// b = -1. Where the base or the value need not be real, as sqrt(b) or log(b, 3), b ^ v
            /// has v for its logarithm where <paramref name="logarithm"/>, v ln(b), is in ln's strip:
            /// log(sqrt(-4), -4) is 2. A number for both is left to the check of the roots.
            /// https://github.com/asc-community/AngouriMath/issues/2956
            /// </summary>
            private static Entity ABaseOverTheReals(Entity @base, Entity value, Entity logarithm, bool inTheBase)
            {
                var valueIsReal = IsRealOverTheReals(value);
                var zeroOrOne = inTheBase ? value.EqualTo(Integer.One) : value.EqualTo(Integer.Zero) | value.EqualTo(Integer.One);
                Entity condition;
                if (!@base.Vars.Any())
                {
                    if (value.Evaled is Number)
                        return Boolean.True;
                    if (!valueIsReal)
                        condition = ThePowerIsReal(logarithm);
                    else if (@base.Evaled is not Real { IsNegative: true })
                        return Boolean.True;
                    else
                        condition = zeroOrOne;
                }
                else if (!valueIsReal || !IsRealOverTheReals(@base))
                    condition = !@base.EqualTo(Integer.Zero) & !@base.EqualTo(Integer.One) & ThePowerIsReal(logarithm);
                else
                {
                    var aBase = !@base.EqualTo(Integer.Zero) & !@base.EqualTo(Integer.One);
                    var positive = new Greaterf(@base, Integer.Zero);
                    condition = value.Evaled is Number number
                        ? number == Integer.One || (!inTheBase && number == Integer.Zero) ? aBase : positive & !@base.EqualTo(Integer.One)
                        : aBase & (positive | zeroOrOne);
                }
                var simplified = condition.InnerSimplified;
                return simplified as Boolean ?? simplified.Evaled as Boolean ?? simplified;
            }

            /// <summary>
            /// Over the reals, where <c>e ^ w</c>, for <c>w</c> the <paramref name="logarithm"/>, is
            /// real and has <c>w</c> for its logarithm: where the imaginary part of <c>w</c> is 0 or
            /// pi, which is in ln's strip. The strip alone kept a root off the real line:
            /// log(sqrt(b), x) = 1 was { sqrt(b) } at b = -4, which is 2i, and ln(x) / ln(b) = 2 was
            /// { e ^ (2 ln(b)) } at b = -2, which is 4, where ln(4) / ln(-2) is not 2. A
            /// logarithm of pi i has the negative root, ln(x) / ln(b) = 1 being -1 at b = -1.
            /// https://github.com/asc-community/AngouriMath/issues/2956
            /// </summary>
            private static Entity ThePowerIsReal(Entity logarithm)
            {
                if (logarithm.Evaled is Complex
                    || Conjugatef.IsKnownReal(logarithm) || TreeAnalyzer.IsKnownToBeReal(logarithm))
                    return Boolean.True;
                if (ImaginaryPartOfNumbers(logarithm) is { } number
                    && number.InnerSimplified is var part
                    && (part.EqualTo(Integer.Zero) | part.EqualTo(MathS.pi)).InnerSimplified is var real
                    && (real as Boolean ?? real.Evaled as Boolean) is { } decided)
                    return decided;
                var imaginary = MathS.Im(logarithm);
                return imaginary.EqualTo(Integer.Zero) | imaginary.EqualTo(MathS.pi);
            }

            private static IEnumerable<Entity>? Within(IEnumerable<Entity>? roots, Entity condition)
                => condition is Boolean { Value: false } ? Enumerable.Empty<Entity>() : roots?.Select(root => root.Provided(condition));

            // ln(z) has its imaginary part in (-pi, pi], so e ^ w is a preimage of ln(x) = w only
            // there: e ^ (ln(x) ^ 2) = 1 is ln(x) = sqrt(2 pi i n), and at n = 5 that is
            // 3.96 + 3.96i, which ln never takes. A value with a number for its imaginary part is
            // decided by the check of a finite answer, and a real one is in the strip.
            // https://github.com/asc-community/AngouriMath/issues/2713
            private static Entity InTheStrip(Entity logarithm)
                => MathS.Settings.Codomain.Value == Core.Domain.Real ? Boolean.True : Strip(logarithm);

            private static Entity Strip(Entity logarithm)
            {
                if (logarithm.Evaled is Complex
                    || Conjugatef.IsKnownReal(logarithm) || TreeAnalyzer.IsKnownToBeReal(logarithm))
                    return Boolean.True;
                if (OnALine(logarithm) is { } decided)
                    return decided;
                // Simplified before it is evaluated, which cannot tell pi from pi at the edge.
                if (ImaginaryPartOfNumbers(logarithm) is { } number
                    && (new Lessf(-MathS.pi, number.InnerSimplified) & new LessOrEqualf(number.InnerSimplified, MathS.pi)).InnerSimplified is var strip
                    && (strip as Boolean ?? strip.Evaled as Boolean) is { } inside)
                    return inside;
                var imaginary = MathS.Im(logarithm);
                return new Lessf(-MathS.pi, imaginary) & new LessOrEqualf(imaginary, MathS.pi);
            }

            /// <summary>
            /// The imaginary part of <paramref name="logarithm"/> where it is a sum of numbers and of
            /// terms known to be real, scaled by real constants, which is then the numbers' alone;
            /// otherwise <see langword="null"/>. ln(x) = abs(a) + 4i has no root, 4 being above pi.
            /// </summary>
            private static Entity? ImaginaryPartOfNumbers(Entity logarithm)
            {
                if (logarithm is Complex number)
                    return number.ImaginaryPart;
                if (IsARealNumber(logarithm) || Conjugatef.IsKnownReal(logarithm) || TreeAnalyzer.IsKnownToBeReal(logarithm))
                    return Integer.Zero;
                switch (logarithm)
                {
                    case Sumf or Minusf:
                        Entity imaginary = Integer.Zero;
                        foreach (var term in Sumf.LinearChildren(logarithm))
                            if (ImaginaryPartOfNumbers(term) is { } termPart)
                                imaginary += termPart;
                            else
                                return null;
                        return imaginary;
                    case Mulf(var factor, var rest) when IsARealNumber(factor):
                        return ImaginaryPartOfNumbers(rest) is { } scaled ? factor * scaled : null;
                    case Mulf(var rest, var factor) when IsARealNumber(factor):
                        return ImaginaryPartOfNumbers(rest) is { } leftPart ? factor * leftPart : null;
                    default:
                        // A constant is read through its real factors first, so that pi * i is pi
                        // exactly and the edge of the strip is decided.
                        return logarithm.Vars.Any() ? null : MathS.Im(logarithm);
                }

                // ln(2) in log(2, x) = abs(a) + 5i, which scales the logarithm by a real number.
                static bool IsARealNumber(Entity factor) => !factor.Vars.Any() && factor.Evaled is Real;
            }

            /// <summary>
            /// Whether a logarithm <c>a n + b</c>, for a parameter <c>n</c> of the solve, is in the
            /// strip, where that does not depend on <c>n</c>; otherwise <see langword="null"/>. With
            /// <c>a</c> real its imaginary part is <c>Im(b)</c> throughout, as in sin(ln(x)) = 0. With
            /// <c>2 pi i</c> a whole multiple <c>m a</c> and <c>n</c> whole, the member at <c>n</c> is
            /// the member at <c>n - m</c>, so each is the exponential of a logarithm in the strip:
            /// e ^ ln(x) = 2 is <c>ln(2) + 2 pi i n</c>, and every member of it is 2.
            /// </summary>
            private static Boolean? OnALine(Entity logarithm)
            {
                if (SolutionParameters.Current is not { } scope
                    || logarithm.Vars.Distinct().ToList() is not { Count: 1 } vars
                    || scope.SetOf(vars[0]) is not { } set
                    || SolutionParameters.NumericLine(logarithm, vars[0]) is not var (slope, constant))
                    return null;
                var context = PeterO.Numbers.EContext.ForPrecision(50);
                var margin = PeterO.Numbers.EDecimal.FromString("1E-30");
                if (slope.ImaginaryPart.IsZero)
                {
                    var im = constant.ImaginaryPart.EDecimal;
                    var pi = MathS.DecimalConst.pi;
                    if (im.CompareTo(pi.Negate().Add(margin, context)) > 0 && im.CompareTo(pi.Subtract(margin, context)) < 0)
                        return Boolean.True;
                    if (im.CompareTo(pi.Negate().Subtract(margin, context)) < 0 || im.CompareTo(pi.Add(margin, context)) > 0)
                        return Boolean.False;
                    return null;
                }
                if (set != MathS.Sets.Z || !slope.RealPart.IsZero)
                    return null;
                // 2 pi i / a for a = i t is 2 pi / t.
                var turns = MathS.DecimalConst.pi.Multiply(PeterO.Numbers.EDecimal.FromInt32(2), context).Divide(slope.ImaginaryPart.EDecimal, context);
                var whole = turns.RoundToIntegerNoRoundedFlag(context);
                return !whole.IsZero && turns.Subtract(whole, context).Abs().CompareTo(margin) < 0 ? Boolean.True : null;
            }
        }

        partial record Arcsinf
        {
            [ConstantField] private static readonly Complex From = Complex.Create(-MathS.DecimalConst.pi / 2, Real.NegativeInfinity.EDecimal);
            [ConstantField] private static readonly Complex To = Complex.Create(MathS.DecimalConst.pi / 2, Real.PositiveInfinity.EDecimal);
            // [-pi/2; pi/2]: arcsin(-1) = -pi/2, arcsin(0) = 0, arcsin(1) = pi/2. Off the real line
            // above it at -pi/2 and below it at pi/2: arcsin(-2) = -pi/2 + 1.317i, arcsin(2) = pi/2 - 1.317i.
            [ConstantField] private static readonly PrincipalRange Values = new(-1, true, 1, true, null, 2, true);
            // arcsin(x) = value => x = sin(value)
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                InvertWithin(Values, Argument, MathS.Sin, value, x)
                ?? (!EntityInBounds(value, From, To) ? Enumerable.Empty<Entity>()
                    : value.Evaled is Complex ? Argument.Invert(MathS.Sin(value), x)
                    : InvertOntoTheRange(Values, MathS.Sin, value, x));
        }

        partial record Arccosf
        {
            [ConstantField] private static readonly Complex From = Complex.Create(0, Real.NegativeInfinity.EDecimal);
            [ConstantField] private static readonly Complex To = Complex.Create(MathS.DecimalConst.pi, Real.PositiveInfinity.EDecimal);
            // [0; pi]: arccos(1) = 0, arccos(0) = pi/2, arccos(-1) = pi. Off the real line above it at 0
            // and below it at pi: arccos(2) = 1.317i, arccos(-2) = pi - 1.317i.
            [ConstantField] private static readonly PrincipalRange Values = new(0, true, 1, true, null, 1, true);
            // arccos(x) = value => x = cos(value)
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                InvertWithin(Values, Argument, MathS.Cos, value, x)
                ?? (!EntityInBounds(value, From, To) ? Enumerable.Empty<Entity>()
                    : value.Evaled is Complex ? Argument.Invert(MathS.Cos(value), x)
                    : InvertOntoTheRange(Values, MathS.Cos, value, x));
        }
        
        partial record Arctanf
        {
            [ConstantField] private static readonly Complex From = Complex.Create(-MathS.DecimalConst.pi / 2, Real.NegativeInfinity.EDecimal);
            [ConstantField] private static readonly Complex To = Complex.Create(MathS.DecimalConst.pi / 2, Real.PositiveInfinity.EDecimal);
            // (-pi/2; pi/2): arctan(-2) = -1.107, arctan(0) = 0, arctan(2) = 1.107. Off the real line
            // below it at -pi/2 and above it at pi/2: arctan(tan(pi/2 + i)) = pi/2 + i, and
            // arctan(tan(pi/2 - i)) = -pi/2 - i.
            [ConstantField] private static readonly PrincipalRange Values = new(-1, false, 1, false, null, 2, false);
            // arctan(x) = value => x = tan(value)
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                InvertWithin(Values, Argument, MathS.Tan, value, x)
                ?? (!EntityInBounds(value, From, To) ? Enumerable.Empty<Entity>()
                    : value.Evaled is Complex ? Argument.Invert(MathS.Tan(value), x)
                    : InvertOntoTheRange(Values, MathS.Tan, value, x));
        }

        partial record Arccotanf
        {
            [ConstantField] private static readonly Complex From = Complex.Create(-MathS.DecimalConst.pi / 2, Real.NegativeInfinity.EDecimal);
            [ConstantField] private static readonly Complex To = Complex.Create(MathS.DecimalConst.pi / 2, Real.PositiveInfinity.EDecimal);
            // (-pi/2; pi/2] without 0: arccotan(-2) = -0.464, arccotan(0) = pi/2, arccotan(2) = 0.464.
            // Off the real line as arctan: arccotan(cotan(pi/2 + i)) = pi/2 + i, arccotan(cotan(pi/2 - i))
            // = -pi/2 - i; and only the point 0 is left out, arccotan(cotan(i)) being i.
            [ConstantField] private static readonly PrincipalRange Values = new(-1, false, 1, true, 0, 2, false);
            // arccotan(x) = value => x = cotan(value)
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                InvertWithin(Values, Argument, MathS.Cotan, value, x)
                ?? (!EntityInBounds(value, From, To) ? Enumerable.Empty<Entity>()
                    : value.Evaled is Complex ? Argument.Invert(MathS.Cotan(value), x)
                    : InvertOntoTheRange(Values, MathS.Cotan, value, x));
        }

        partial record Arcsecantf
        {
            // arcsec(f(x)) = value
            // f(x) = sec(value)
            // x = f(x).Invert(sec(value))
            // [0; pi] without pi/2: arcsec(1) = 0, arcsec(2) = pi/3, arcsec(-2) = 2/3 pi, arcsec(-1) = pi.
            // Off the real line as arccos: arcsec(1/2) = 1.317i.
            [ConstantField] private static readonly PrincipalRange Values = new(0, true, 2, true, 1, 2, true);
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                InvertWithin(Values, Argument, MathS.Sec, value, x)
                ?? (value.Evaled is Complex ? Argument.Invert(value.Sec(), x) : InvertOntoTheRange(Values, MathS.Sec, value, x));
        }

        partial record Arccosecantf
        {
            // arccsc(f(x)) = value
            // f(x) = csc(value)
            // x = f(x).Invert(csc(value))
            // [-pi/2; pi/2] without 0: arccosec(-1) = -pi/2, arccosec(2) = pi/6, arccosec(1) = pi/2.
            // Off the real line as arcsin: arccosec(1/2) = pi/2 - 1.317i.
            [ConstantField] private static readonly PrincipalRange Values = new(-1, true, 1, true, 0, 2, true);
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                InvertWithin(Values, Argument, MathS.Cosec, value, x)
                ?? (value.Evaled is Complex ? Argument.Invert(value.Cosec(), x) : InvertOntoTheRange(Values, MathS.Cosec, value, x));
        }

        partial record Factorialf
        {
            // The factorial is the gamma function one along, and the gamma function has no
            // zeros anywhere in the complex plane, so x! = 0 has no roots. Every other value
            // has some -- x! = 6 at 3 -- and no node here writes them. An equation solved for x
            // has its whole roots from FactorialSolver before it is inverted.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                value is Integer { IsZero: true } ? Enumerable.Empty<Entity>() : null;
        }

        // The error functions have no inverse among the library's nodes, so there is nothing to
        // write the preimage in -- and it is not empty: erf(x) = 1/2 at about 0.4769, and at
        // infinitely many complex points besides. https://github.com/asc-community/AngouriMath/issues/1501
        partial record Erff
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Erfcf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Erfif
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        // Neither integral has an inverse among the library's nodes, and neither preimage is
        // empty: Ei(x) = 0 at about 0.3725, and li(x) = 0 at about 1.4513, Soldner's constant.
        // https://github.com/asc-community/AngouriMath/issues/1501
        partial record Eif
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Lif
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        // The polygamma functions have no inverse among the library's nodes.
        // https://github.com/asc-community/AngouriMath/issues/171
        partial record LambertWf
        {
            // W_k(f) = v is f = v e^v, where v is a value of that branch; which values a branch takes is
            // not decided here, so it is left unsolved rather than answered wrongly.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Zetaf
        {
            // The zeta function has no inverse among the library's nodes, so an equation in it is left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Betaf
        {
            // The beta function has no inverse among the library's nodes, so an equation in it is left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Normf
        {
            // Neither has the p-norm: an equation in one is left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Polygammaf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        // Neither has an inverse among the library's nodes. https://github.com/asc-community/AngouriMath/issues/2075
        partial record IncompleteGammaf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        // None of the four has an inverse among the library's nodes, and none of their preimages
        // is empty: Si(x) = 1 near 1.1654, Ci(x) = 0 near 0.6165.
        // https://github.com/asc-community/AngouriMath/issues/1501
        partial record Sif
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Cif
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Shif
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Chif
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Binomialf
        {
            // The preimage of a binomial coefficient is not a function of either argument
            // that can be undone: binomial(n, k) = binomial(n, n - k), and 1 is taken at
            // every (n, 0) and (n, n). It has one all the same -- binomial(x, 2) = 3 at 3 and
            // at -2 -- so the equation is left unsolved rather than answered with none.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record FallingFactorialf
        {
            // A factorial power takes a value at as many arguments as its order has factors, and at
            // others for an order that is not whole. Left unsolved rather than answered with none.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record RisingFactorialf
        {
            // A factorial power takes a value at as many arguments as its order has factors, and at
            // others for an order that is not whole. Left unsolved rather than answered with none.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Ref
        {
            // Where the real part is a value is a line, which no list of values of x is. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Imf
        {
            // Where the imaginary part is a value is a line, which no list of values of x is. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record DoubleFactorialf
        {
            // An integer argument found among finitely many by a value: not inverted. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Argf
        {
            // Where the argument is a value is a ray, a set of points no list of values of x is.
            // Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Conjugatef
        {
            // The conjugate is its own inverse: conjugate(f) = value is f = conjugate(value).
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Argument.Invert(new Conjugatef(value), x);
        }

        partial record Iversonf
        {
            // Where an Iverson bracket is 1 is where its statement holds: a set, which the
            // statement solver answers and a list of values of x cannot. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Alephf
        {
            // A size is no number an equation between numbers could be solved for.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Derivativef
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Expression.ContainsNode(x)
                ? Expression.Invert(MathS.Derivative(value, Var, -Iterations), x)
                : Enumerable.Empty<Entity>();
        }

        partial record PartialDerivativef
        {
            // Inverting would need an antiderivative in a slot, holding the others fixed, which
            // nothing here takes; declining leaves the equation unsolved rather than claiming it
            // has no roots.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Integralf
        {
            // An integral without a closed form is not inverted, which leaves the equation unsolved; no roots would claim it
            // has none, and integral(sqrt(1 + t^4), t, 0, x) = 1 has one near 0.93.
            // https://github.com/asc-community/AngouriMath/issues/3200
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                Range is { }
                ? InnerSimplified is var integrated && integrated != this ? integrated.Invert(value, x) : null
                : Expression.ContainsNode(x) ? Expression.Invert(MathS.Derivative(value, Var), x) : null;
        }

        partial record SumOverSetf
        {
            // The unknown sits under a binder; see Summationf below.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record ProductOverSetf
        {
            // The unknown sits under a binder; see Summationf below.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Maximumf
        {
            // The unknown sits under a binder; see Summationf below.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Minimumf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Argmaxf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Argminf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Summationf
        {
            // The unknown sits under a binder, and inverting would have to solve for it inside a
            // sum whose length may be symbolic. Declining is the honest answer -- and the wrong
            // one is on record: solving through an opaque Derivativef returns a non-solution,
            // https://github.com/asc-community/AngouriMath/issues/964. Declining is leaving the
            // equation unsolved; no roots would claim it has none.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Productf
        {
            // Same reasoning as Summationf above.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Limitf
        {
            // We can't just do a limit on the inverse function: https://math.stackexchange.com/q/3397326/627798
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x) =>
                null;
        }

        partial record Signumf
        {
            // signum(f(x)) = value
            // f(x) = value * r, r > 0
            // x = f(x).InvertNode(value * r, x)
            //
            // sgn(z) is z / |z| away from 0 and 0 at 0 -- sgn(3 + 4i) = 3/5 + 4/5 i, sgn(-2i) = -i,
            // sgn(0) = 0 -- so it takes the values on the unit circle and 0, and no others. value * r
            // has the sign value only where value is one of those, so the preimage is provided it is:
            // without the condition sgn(x) = 2 was answered { 2 r }, whose members have the sign 1.
            // https://github.com/asc-community/AngouriMath/issues/2831
            //
            // And r, which is |f(x)|, is stated to be positive: sgn(x) = 1 was answered { r_1 }, which
            // holds -3 at r_1 = -3. Where the value is 0, value * r is 0 and there is no r to state.
            // https://github.com/asc-community/AngouriMath/issues/3084
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                var r = SolutionParameters.Mint(Argument + value, "r", MathS.Sets.Interval(0, false, Real.PositiveInfinity, false));
                var isASign = value.EqualTo(0) | MathS.Abs(value).EqualTo(1);
                var condition = value.Evaled is Complex { IsZero: true } ? isASign : isASign & new Greaterf(r, 0);
                return Argument.Invert(value * r, x)?.Select(c => c.Provided(condition));
            }
        }

        partial record Absf
        {
            // abs(f(x)) = value
            // f(x) = value * e ^ (i * n)
            // x = f(x).InvertNode(value * e ^ (i * n), x)
            //
            // value * e ^ (i * r) has modulus |value|, not value, so it solves the equation
            // only where the two agree -- that is, where value is real and not negative.
            // Without that condition abs(x) = -1 came back as { -e ^ (i * r) provided r in RR },
            // whose members have modulus 1 and solve nothing.
            // https://github.com/asc-community/AngouriMath/issues/812
            //
            // Over the reals x is real, and where f(x) is real wherever x is, f(x) is value or -value:
            // abs(x) = a, y = x was answered [a e^(i r_1), a e^(i r_1)], real only where r_1 is a whole
            // multiple of pi, and abs(x) = a alone { a e^(i r_1) }. Whatever a is: a e^(i r) is real
            // only at a and -a, and a modulus is real and not negative.
            // https://github.com/asc-community/AngouriMath/issues/2908
            //
            // A value shown negative by the set of a parameter in it has no preimage: sgn(abs(x)) = -1 is
            // abs(x) = -r for r > 0. https://github.com/asc-community/AngouriMath/issues/3084
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                if (value.Vars.Any() && SolutionParameters.SignAgainst(value, 0) is SolutionParameters.Sign.Negative)
                    return Enumerable.Empty<Entity>();
                if (MathS.Settings.Codomain.Value == Core.Domain.Real && x is Variable real
                    && SolutionParameters.IsRealWithItsParameters(Argument, real))
                    return Argument.Invert(value, x) is { } positive && Argument.Invert(-value, x) is { } negative
                        ? positive.Concat(negative).Select(c => c.Provided(new GreaterOrEqualf(value, 0)))
                        : null;
                var @var = SolutionParameters.Mint(value + Argument, "r", MathS.Sets.R);
                return Argument.Invert(value * MathS.e.Pow(MathS.i * @var), x)
                    ?.Select(c => c.Provided(@var.In(MathS.Sets.R) & new GreaterOrEqualf(value, 0)));
            }
        }

        partial record Floorf
        {
            // floor(f(x)) = value
            // solvable only where value is an integer, and then f(x) is anywhere in the
            // half-open interval [value, value + 1) -- so the preimage is a parameter t in
            // [0, 1) rather than a point, which is the same device Signumf and Absf use for
            // their own many-to-one inverses.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                if (IsAWholeNumberOffTheRealLine(value))
                    return InvertInASquare(Argument, value, x, (part, offset) => part + offset, MathS.Sets.Interval(0, true, 1, false), MathS.Sets.Interval(0, true, 1, false));
                var t = SolutionParameters.Mint(value + Argument, "t", MathS.Sets.Interval(0, true, 1, false));
                return Argument.Invert(value + t, x)
                    ?.Select(c => c.Provided(
                        value.In(MathS.Sets.Z)
                        & t.In(MathS.Sets.R)
                        & new GreaterOrEqualf(t, 0)
                        & new Lessf(t, 1)));
            }

            /// <summary>
            /// Whether <paramref name="value"/> is a number <c>m + n i</c> for whole <c>m</c> and <c>n</c>
            /// with <c>n</c> not 0, solved for over the complex numbers. floor, ceil and round are taken
            /// componentwise, floor(5/2 + 3/2 i) = 2 + i, so each takes these values as well as the whole
            /// numbers: floor(x) = 2 + i was { }, the value not being in ZZ.
            /// https://github.com/asc-community/AngouriMath/issues/3085
            /// </summary>
            internal static bool IsAWholeNumberOffTheRealLine(Entity value)
                => !SolutionParameters.AskedOverTheReals
                    && value.Evaled is Complex { RealPart: Integer, ImaginaryPart: Integer { IsZero: false } };

            /// <summary>
            /// The preimages of <paramref name="value"/>, one that <see cref="IsAWholeNumberOffTheRealLine"/>:
            /// where <paramref name="argument"/> is <c>value</c> moved by <c>t + i s</c>, for <c>t</c> in
            /// <paramref name="realOffsets"/> and <c>s</c> in <paramref name="imaginaryOffsets"/>.
            /// </summary>
            internal static IEnumerable<Entity>? InvertInASquare(
                Entity argument, Entity value, Entity x, System.Func<Entity, Entity, Entity> move, Set.Interval realOffsets, Set.Interval imaginaryOffsets)
            {
                var t = SolutionParameters.Mint(value + argument, "t", realOffsets);
                var s = SolutionParameters.Mint(value + argument + t, "s", imaginaryOffsets);
                return argument.Invert(move(value, t + MathS.i * s), x)?.Select(c => c.Provided(Within(t, realOffsets) & Within(s, imaginaryOffsets)));
            }

            /// <summary>That <paramref name="offset"/> is a real number in <paramref name="offsets"/>, written as comparisons.</summary>
            internal static Entity Within(Entity offset, Set.Interval offsets)
                => offset.In(MathS.Sets.R)
                    & (offsets.LeftClosed ? new GreaterOrEqualf(offset, offsets.Left) : new Greaterf(offset, offsets.Left))
                    & (offsets.RightClosed ? new LessOrEqualf(offset, offsets.Right) : new Lessf(offset, offsets.Right));
        }

        partial record Ceilf
        {
            // ceil(f(x)) = value
            // likewise integer-valued, with f(x) in (value - 1, value] -- so the parameter
            // is subtracted rather than added.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                if (Floorf.IsAWholeNumberOffTheRealLine(value))
                    return Floorf.InvertInASquare(Argument, value, x, (part, offset) => part - offset, MathS.Sets.Interval(0, true, 1, false), MathS.Sets.Interval(0, true, 1, false));
                var t = SolutionParameters.Mint(value + Argument, "t", MathS.Sets.Interval(0, true, 1, false));
                return Argument.Invert(value - t, x)
                    ?.Select(c => c.Provided(
                        value.In(MathS.Sets.Z)
                        & t.In(MathS.Sets.R)
                        & new GreaterOrEqualf(t, 0)
                        & new Lessf(t, 1)));
            }
        }

        partial record Roundf
        {
            // round(f(x)) = value, solvable only for a whole value, and then f(x) lies between
            // value - 1/2 and value + 1/2. A tie goes to the even neighbour, round(3/2) = 2 and
            // round(5/2) = 2, so both ends are preimages of an even value and neither of an odd
            // one. A value with a name in it has its ends where it is even.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                if (Floorf.IsAWholeNumberOffTheRealLine(value) && value.Evaled is Complex { RealPart: Integer re, ImaginaryPart: Integer im })
                    return Floorf.InvertInASquare(Argument, value, x, (part, offset) => part + offset, Offsets(re), Offsets(im));
                var offsets = Offsets(value);
                var t = SolutionParameters.Mint(value + Argument, "t", offsets);
                var within = Floorf.Within(t, offsets);
                if (value.Evaled is not Number)
                    within &= (value / 2).In(MathS.Sets.Z) | (new Greaterf(t, offsets.Left) & new Lessf(t, offsets.Right));
                return Argument.Invert(value + t, x)?.Select(c => c.Provided(value.In(MathS.Sets.Z) & within));

                static Set.Interval Offsets(Entity value)
                {
                    var closed = value.Evaled is not Integer whole || whole.EInteger.IsEven;
                    return MathS.Sets.Interval(Rational.Create(-1, 2), closed, Rational.Create(1, 2), closed);
                }
            }
        }

        partial record Minf
        {
            // min(a, b) = value says one of them is value and the other is no smaller, which
            // is a disjunction over which one it was rather than an inversion of a function
            // of x. Nothing here can express that, and inventing a branch would answer
            // confidently and wrongly, so this declines the way Factorialf and Phif do.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Maxf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Gcdf
        {
            // The preimage of a gcd is every pair whose greatest common divisor is the
            // value, which is not a function of x that can be undone.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Lcmf
        {
            // As for the gcd.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Boolean
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => throw new AngouriBugException("This function must contain " + nameof(x));
        }

        partial record Notf
        {
            // !f(x) = value
            // f(x) = !value
            // x = f(x).InvertNode(!value, x)
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => Argument.Invert(!value, x);
        }

        partial record Andf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                var (cont, notCont) = Left.ContainsNode(x) ? (Left, Right) : (Right, Left);

                if (cont.Invert(true, x) is not { } contInvTrue || cont.Invert(false, x) is not { } contInvFalse)
                    return null;

                // x and true = true => x = true
                var ifThoseTT = contInvTrue.Select(c => c.Provided(value & notCont));

                // x and true = false => x = false
                var ifThoseTF = contInvFalse.Select(c => c.Provided(notCont & !value));

                // x and false = false => x is any
                var ifThoseFF = contInvTrue.Concat(contInvFalse).Select(c => c.Provided(!notCont & !value));

                return ifThoseTT.Concat(ifThoseTF).Concat(ifThoseFF);
            }
        }

        partial record Orf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                var (cont, notCont) = Left.ContainsNode(x) ? (Left, Right) : (Right, Left);

                if (cont.Invert(true, x) is not { } contInvTrue || cont.Invert(false, x) is not { } contInvFalse)
                    return null;

                // x and false = true => x = true
                var ifThoseFT = contInvTrue.Select(c => c.Provided(!notCont & value));

                // x and false = false => x = false
                var ifThoseFF = contInvFalse.Select(c => c.Provided(!notCont & !value));

                // x and true = true => x is any
                var ifThoseTT = contInvTrue.Concat(contInvFalse).Select(c => c.Provided(notCont & value));

                return ifThoseTT.Concat(ifThoseFT).Concat(ifThoseFF);
            }
        }

        partial record Xorf
        {
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                var (cont, notCont) = Left.ContainsNode(x) ? (Left, Right) : (Right, Left);
                if (cont.Invert(value, x) is not { } rootsIfBFalse || cont.Invert(!value, x) is not { } rootsIfBTrue)
                    return null;
                var ifBFalse = rootsIfBFalse.Select(c => c.Provided(!notCont));
                var ifBTrue = rootsIfBTrue.Select(c => c.Provided(notCont));
                return ifBFalse.Concat(ifBTrue);
            }
        }

        partial record Impliesf
        {
            
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                // f(x) implies b = value
                if (Assumption.ContainsNode(x))
                {
                    if (Assumption.Invert(false, x) is not { } rootsIfFXFalse || Assumption.Invert(true, x) is not { } rootsIfFXTrue)
                        return null;
                    // thoseIf{A}{B} is A == b, B == value

                    // b = true, value = true => f(x) can be any
                    var thoseIfTT = rootsIfFXFalse.Concat(rootsIfFXTrue).Select(c => c.Provided(Conclusion & value));

                    // b = false, value = true => f(x) is false
                    var thoseIfFT = rootsIfFXFalse.Select(c => c.Provided(!Conclusion & value));

                    // b = false, value = false => f(x) is true
                    var thoseIfFF = rootsIfFXTrue.Select(c => c.Provided(!Conclusion & !value));

                    return thoseIfTT.Concat(thoseIfFT).Concat(thoseIfFF);
                }
                // a implies f(x) = value
                else
                {
                    if (Conclusion.Invert(false, x) is not { } rootsIfFXFalse || Conclusion.Invert(true, x) is not { } rootsIfFXTrue)
                        return null;
                    // thoseIf{A}{B} is A == a, B == value

                    // a = true, value = true
                    var thoseIfTT = rootsIfFXTrue.Select(c => c.Provided(Assumption & value));

                    // a = false, value = true
                    var thoseIfFT = rootsIfFXFalse.Concat(rootsIfFXTrue).Select(c => c.Provided(!Conclusion & value));

                    // a = true, value = false
                    var thoseIfTF = rootsIfFXFalse.Select(c => c.Provided(Conclusion & !value));

                    return thoseIfTT.Concat(thoseIfFT).Concat(thoseIfTF);
                }
            }

        }

        partial record Equalsf
        {
            // A statement equal to a value has a set for its preimage, which the inverter cannot
            // write, so it declines, and the solver leaves the equation unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Greaterf
        {
            // A statement equal to a value has a set for its preimage, which the inverter cannot
            // write, so it declines, and the solver leaves the equation unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record GreaterOrEqualf
        {
            // A statement equal to a value has a set for its preimage, which the inverter cannot
            // write, so it declines, and the solver leaves the equation unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Lessf
        {
            // A statement equal to a value has a set for its preimage, which the inverter cannot
            // write, so it declines, and the solver leaves the equation unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record LessOrEqualf
        {
            // A statement equal to a value has a set for its preimage, which the inverter cannot
            // write, so it declines, and the solver leaves the equation unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Set
        {
            partial record FiniteSet
            {
                // set{,,,} = value
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => this == x ? new[] { value } : null;
            }

            partial record Interval
            {
                // [f(x), b] = value
                // [a, f(x)] = value
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                {
                    if (this == x)
                        return new[] { value };
                    if (x is FiniteSet fs && fs.Count == 1 && LeftClosed && RightClosed)
                        if (Left.ContainsNode(x))
                            return Left.Invert(Right, x)?.Select(c => c.Provided(MathS.Equality(Right, value)));
                        else
                            return Right.Invert(Left, x)?.Select(c => c.Provided(MathS.Equality(Left, value)));
                    return null;
                }
            }

            partial record ConditionalSet
            {
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => this == x ? new[] { value } : null;
            }

            partial record SpecialSet
            {
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => new[] { this };
            }

            partial record Unionf
            {
                // f(x) \/ A = value
                // f(x) = (value \ A) \/ PowerSet(A), for a listed value and a listed A. A set that is not
                // listed has more parts than can be, and whether A is in the value may not be decided: neither
                // is an equation with no root. https://github.com/asc-community/AngouriMath/issues/3081
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                {
                    var (withX, withoutX) = Left.ContainsNode(x) ? (Left, Right) : (Right, Left);
                    if (value is FiniteSet valueFiniteSet && withoutX is FiniteSet A)
                    {
                        if (!A.TryIsSubsetOf(valueFiniteSet, out var isSub))
                            return null;
                        if (isSub)
                        {
                            // What is left of the value is a listed set only where each of its
                            // members is decided to be in A or not; otherwise the preimages are
                            // not listed here. https://github.com/asc-community/AngouriMath/issues/2770
                            if (!FiniteSet.TryFullSubtract(valueFiniteSet, A, out var sub))
                                return null;
                            var answers = new List<Entity>();
                            foreach (var ans in A.GetPowerSet())
                            {
                                if (ans is not FiniteSet finiteSet)
                                    throw new AngouriBugException("PowerSet must return a set of sets");
                                if (withX.InvertNode(FiniteSet.Unite(sub, finiteSet), x) is not { } preimages)
                                    return null;
                                answers.AddRange(preimages);
                            }
                            return answers;
                        }
                        else return Empty;
                    }
                    return null;
                }
            }

            partial record Intersectionf
            {
                // f(x) /\ A = value
                // Deciding the membership would need a piecewise condition, which is not written
                // here; declined.
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => null;
            }

            partial record SetMinusf
            {
                // f(x) \ A = value
                // Deciding the membership would need a piecewise condition, which is not written
                // here; declined.
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => null;
            }

            partial record Inf
            {
                // TODO: CSet is needed here => InvertNode to return a Set, not an IEnumerable
                // f(x) in A = value
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => null;
            }

            partial record Subsetf
            {
                // A subset B = value asks for a set of sets, which the inverter cannot return.
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => null;
            }

            partial record IndexedSetOperation
            {
                // The unknown sits under a binder; see Summationf.
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => null;
            }

            partial record Powersetf
            {
                // powerset(f(x)) = value has no inverse the inverter can write.
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => null;
            }
        }

        partial record Valuationf
        {
            // valuation(n, p) = k has every multiple of p^k prime to p for a solution, a set the
            // inverter cannot hand back.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record PrimeFactorizationf
        {
            // factorization(n) = F has the one solution n = product(p ^ F(p)), and the inverter has
            // no map to read F from; declined.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Set
        {
            partial record PrimeFactorsf
            {
                // primefactors(f(x)) = S has every n with that support for a solution, which the
                // inverter cannot hand back.
                private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                    => null;
            }
        }

        partial record Primef
        {
            // prime(n) = p has the one solution n = pi(p) where p is prime and none otherwise,
            // and pi is not a node here; declined the way Phif is.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Mobiusf
        {
            // Every argument with a given value is a set no list of values of x is. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record DivisorSigmaf
        {
            // Every argument with a given value is a set no list of values of x is. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record PrimeNuf
        {
            // Every argument with a given value is a set no list of values of x is. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record PrimeOmegaf
        {
            // Every argument with a given value is a set no list of values of x is. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record PrimePif
        {
            // Every argument with a given value is a set no list of values of x is. Left unsolved.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record CatalanNumberf
        {
            // The Catalan numbers are not one to one off the whole numbers, and a value is taken at
            // arguments no list here gives. Left unsolved rather than answered with none.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record HarmonicNumberf
        {
            // A harmonic number takes a value at arguments no list here gives. Left unsolved rather
            // than answered with none.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Phif
        {
            // We can't easily calculate (compute) all solutions there are for this function
            // There is an algorithm to find exactly one solution but we can do no more.
            // TODO: Mess with that...
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Cardf
        {
            // card(S) = n has every set of n elements for its solutions, which is not something
            // the inverter can hand back.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Dividesf
        {
            // (a divides x) = value has the multiples of a for its solutions -- a set, which the
            // inverter cannot return, the same as membership.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Congruentf
        {
            // (x = b (mod n)) = value has a residue class for its solutions -- a set, which the
            // inverter cannot return, the same as divisibility and membership.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Quantifier
        {
            // The unknown sits under a binder; see Summationf.
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Providedf
        {
            // (f(x) provided B) = value
            // f(x) = (value provided B)
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => Expression.InvertNode(value, x)?.Select(c => c.Provided(Predicate));
        }

        partial record Piecewise
        {            
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
            {
                Entity cond = true;
                var res = new List<Entity>();
                foreach (var c in Cases)
                {
                    if (c.Expression.InvertNode(value, x) is not { } preimages)
                        return null;
                    res.AddRange(preimages.Select(el => el.Provided(c.Predicate & cond)));
                    cond &= !c.Predicate;
                }
                return res;
            }
        }

        partial record Application
        {
            // TODO
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }

        partial record Lambda
        {
            // TODO
            private protected override IEnumerable<Entity>? InvertNode(Entity value, Entity x)
                => null;
        }
    }
}
