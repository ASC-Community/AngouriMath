//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Generic;
using System.Linq;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions
{
    internal static partial class TreeAnalyzer
    {
        /// <summary>
        /// Whether the expression is real wherever it is defined, given that <paramref name="x"/>
        /// is, and given what <see cref="Assuming"/> says is known to hold. A free variable is
        /// read as complex by this library, so one appearing anywhere but under a modulus
        /// settles nothing and the answer is no. Nothing is claimed for a shape not listed: the
        /// list costs coverage and never correctness.
        /// </summary>
        /// <remarks>
        /// Asked by the limit reader, for which a bound or an oscillation is a fact about a real
        /// argument, and by differentiation, for which <c>|f|' = sgn(f) * f'</c> and
        /// <c>sgn(f)' = 0</c> are facts about a real-valued <c>f</c>: <c>|i / x|</c> is
        /// <c>1 / |x|</c>, whose derivative is <c>-sgn(x) / x^2</c>, where the real-line formula
        /// gives <c>sgn(i / x) * (-i / x^2) = sgn(x) / x^2</c> -- the wrong sign, and through
        /// l'Hopital's rule the limit of <c>(i / x) / |i / x|</c> at <c>+oo</c> read as <c>1</c>
        /// where it is <c>i</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1186">#1186</a>
        /// </remarks>
        internal static bool IsRealValued(Entity expr, Variable x)
        {
            // A constant is real where it is a real number, or is built of names that what is
            // known makes real: differentiation writes a step as a real constant `k`, so that
            // |k x| differentiates where |floor(x) x| is constant on a piece.
            // https://github.com/asc-community/AngouriMath/issues/2734
            if (!expr.ContainsNode(x) && (assumed is null || IsARealNumber(expr.Evaled)))
                return IsARealNumber(expr.Evaled);
            switch (expr)
            {
                case Variable variable:
                    return variable == x || IsKnownToBeReal(variable);
                case Sumf(var augend, var addend):
                    return IsRealValued(augend, x) && IsRealValued(addend, x);
                case Minusf(var minuend, var subtrahend):
                    return IsRealValued(minuend, x) && IsRealValued(subtrahend, x);
                case Mulf(var multiplier, var multiplicand):
                    return IsRealValued(multiplier, x) && IsRealValued(multiplicand, x);
                case Divf(var dividend, var divisor):
                    return IsRealValued(dividend, x) && IsRealValued(divisor, x);
                // Only an integer exponent keeps a real base real: x ^ (1/2) is not real below 0.
                case Powf(var @base, Integer):
                    return IsRealValued(@base, x);
                // A positive constant base is real to any real exponent: e^x, and so
                // `e^x - 1/e^x - 2`, whose sign the antiderivative of a hyperbolic integrand
                // carries under `u = e^x`.
                case Powf(var constantBase, var exponent) when !constantBase.ContainsNode(x)
                        && IsARealNumber(constantBase.Evaled) && ((Complex)constantBase.Evaled).RealPart.IsPositive:
                    return IsRealValued(exponent, x);
                // So is a base that what is known keeps positive: x ^ (1/3) under `x > 0`. Only a
                // strict bound is read as one, so the base is positive on an open set around the
                // point, which is what a derivative needs.
                case Powf(var @base, var exponent) when assumed is { } known
                        && PredicateEntailment.Entails(known, new Greaterf(@base, Integer.Zero)):
                    return IsRealValued(@base, x) && IsRealValued(exponent, x);
                case Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf
                     or Arctanf or Arccotanf or Signumf or Erff or Erfcf or Erfif or Eif or Sif or Shif
                     or Conjugatef:
                    return IsRealValued(expr.DirectChildren[0], x);
                // The integer below, above or nearest to a real number is real, and so is the larger or the smaller
                // of two. https://github.com/asc-community/AngouriMath/issues/2286
                case Floorf or Ceilf or Roundf:
                    return IsRealValued(expr.DirectChildren[0], x);
                case Maxf(var left, var right):
                    return IsRealValued(left, x) && IsRealValued(right, x);
                case Minf(var left, var right):
                    return IsRealValued(left, x) && IsRealValued(right, x);
                // A polygamma function of a whole order is real on the real line between its poles.
                case Polygammaf(var order, var argument) when !order.ContainsNode(x):
                    return IsRealValued(argument, x);
                // A modulus is real whatever it is taken of, and so are an argument and a real
                // and an imaginary part; an Iverson bracket is 0 or 1, and the Möbius function and
                // the counts of primes are integers.
                case Absf or Iversonf or Argf or Ref or Imf or Mobiusf or PrimeNuf or PrimeOmegaf or PrimePif:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Where an expression that is not real everywhere is real on an open set: the
        /// conjunction of <c>b &gt; 0</c> over the bases <c>b</c> of its powers to a real
        /// exponent that is not whole and the arguments <c>b</c> of its logarithms to a positive
        /// constant base, or <see langword="null"/> where it has no such power or logarithm or
        /// a shape <see cref="IsRealValued"/> does not list. <c>sqrt(1 + x) + 1/2</c> is real
        /// where <c>1 + x &gt; 0</c>, <c>x^(1/3) - 1</c> where <c>x &gt; 0</c>, and
        /// <c>ln(2 x^3)</c> where <c>2 x^3 &gt; 0</c>, which is all that is claimed: with the
        /// downcasting off a cube root of a negative is the principal one. Strict for the reason
        /// <see cref="IsRealValued"/> reads only a strict bound: a derivative needs the
        /// expression real on an interval around the point.
        /// </summary>
        /// <remarks>
        /// Asked by differentiation where the sign or the modulus of such an expression is
        /// differentiated, so that the real-line rule is claimed where the expression is real and
        /// the derivative is left unevaluated elsewhere. The antiderivatives of
        /// <c>sqrt(1 + x + sqrt(1 + x))</c> and <c>(x - 4)/((1 + x^(1/3)) sqrt(x))</c> carry
        /// <c>sgn(sqrt(1 + x) + 1/2)</c> and <c>sgn(x^(1/3))</c>, and could not be checked by
        /// differentiating them back anywhere.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1186">#1186</a>
        /// </remarks>
        internal static Entity? WhereRealValued(Entity expr, Variable x)
        {
            var bases = new List<Entity>();
            if (!GatherTheBasesOfRoots(expr, x, bases) || bases.Count is 0)
                return null;
            var condition = (Entity)new Greaterf(bases[0], Integer.Zero);
            foreach (var @base in bases.Skip(1))
                condition &= new Greaterf(@base, Integer.Zero);
            return condition;
        }

        /// <summary>
        /// The real and the imaginary part of <paramref name="expr"/> along the real line of
        /// <paramref name="x"/>, each real-valued there, or <see langword="false"/> where the
        /// expression is not a sum, difference, product or quotient of what
        /// <see cref="IsRealValued"/> reads as real and of constants. <c>x + i</c> is
        /// <c>(x, 1)</c>, <c>i x</c> is <c>(0, x)</c> and <c>(2 + i) x^2</c> is
        /// <c>(2 x^2, x^2)</c>. A constant that is not a number is split by <c>re</c> and
        /// <c>im</c> nodes, which are constant in <paramref name="x"/> as it is.
        /// </summary>
        /// <remarks>
        /// Asked by differentiation where floor, ceil and round are differentiated: this library
        /// takes each of them on each part, so they jump where either part crosses a jump, and
        /// <c>floor(x + i)</c> is <c>floor(x) + i</c>, which jumps at every integer <c>x</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2785">#2785</a>
        /// </remarks>
        internal static bool TrySplitIntoParts(Entity expr, Variable x, out Entity real, out Entity imaginary)
        {
            real = imaginary = Integer.Zero;
            if (!TrySplit(expr, x, out var re, out var im))
                return false;
            real = re.InnerSimplified;
            imaginary = im.InnerSimplified;
            return true;

            static bool IsZero(Entity e) => e is Integer { IsZero: true };
            static Entity Times(Entity a, Entity b) => IsZero(a) || IsZero(b) ? Integer.Zero : a * b;
            static Entity Plus(Entity a, Entity b) => IsZero(a) ? b : IsZero(b) ? a : a + b;
            static Entity Less(Entity a, Entity b) => IsZero(b) ? a : IsZero(a) ? -b : a - b;

            static bool TrySplit(Entity expr, Variable x, out Entity re, out Entity im)
            {
                re = im = Integer.Zero;
                if (!expr.ContainsNode(x))
                {
                    if (expr.Evaled is Complex { IsNaN: false } number)
                        (re, im) = (number.RealPart, number.ImaginaryPart);
                    else
                        (re, im) = (new Ref(expr), new Imf(expr));
                    return true;
                }
                if (IsRealValued(expr, x))
                {
                    re = expr;
                    return true;
                }
                switch (expr)
                {
                    case Sumf(var augend, var addend)
                        when TrySplit(augend, x, out var ar, out var ai) && TrySplit(addend, x, out var br, out var bi):
                        (re, im) = (Plus(ar, br), Plus(ai, bi));
                        return true;
                    case Minusf(var minuend, var subtrahend)
                        when TrySplit(minuend, x, out var ar, out var ai) && TrySplit(subtrahend, x, out var br, out var bi):
                        (re, im) = (Less(ar, br), Less(ai, bi));
                        return true;
                    case Mulf(var multiplier, var multiplicand)
                        when TrySplit(multiplier, x, out var ar, out var ai) && TrySplit(multiplicand, x, out var br, out var bi):
                        (re, im) = (Less(Times(ar, br), Times(ai, bi)), Plus(Times(ar, bi), Times(ai, br)));
                        return true;
                    // Divided by what is real, part by part; by a constant that is not known to be,
                    // as a product with its reciprocal.
                    case Divf(var dividend, var divisor) when IsRealValued(divisor, x)
                        && TrySplit(dividend, x, out var ar, out var ai):
                        (re, im) = (IsZero(ar) ? ar : ar / divisor, IsZero(ai) ? ai : ai / divisor);
                        return true;
                    case Divf(var dividend, var divisor) when !divisor.ContainsNode(x)
                        && TrySplit(dividend, x, out var ar, out var ai):
                        var (cr, ci) = divisor.Evaled switch
                        {
                            Complex { IsNaN: false, IsZero: false } number when (Complex)(Integer.One / number).Evaled is var reciprocal
                                => ((Entity)reciprocal.RealPart, (Entity)reciprocal.ImaginaryPart),
                            var constant when constant is Number => (null, null),
                            _ => (new Ref(1 / divisor), new Imf(1 / divisor))
                        };
                        if (cr is null || ci is null)
                            return false;
                        (re, im) = (Less(Times(ar, cr), Times(ai, ci)), Plus(Times(ar, ci), Times(ai, cr)));
                        return true;
                    default:
                        return false;
                }
            }
        }

        /// <summary>
        /// Where, along the real line of <paramref name="x"/>, the real and the imaginary part of
        /// <paramref name="expr"/> are each constant on an open set around the point: a condition
        /// on <paramref name="x"/> for each, <see cref="Entity.Boolean.True"/> where it is constant
        /// everywhere and <see cref="Entity.Boolean.False"/> where nothing is known. <c>arccos(x)</c> is
        /// real where <c>x^2 &lt; 1</c>, so its imaginary part is 0 there; <c>sqrt(x) + 1</c> is
        /// <c>1</c> plus an imaginary number where <c>x &lt; 0</c>, so its real part is 1 there.
        /// </summary>
        /// <remarks>
        /// Asked by differentiation where floor, ceil and round are differentiated: they are taken
        /// on each part, so they jump where a part crosses a jump, and a part that is constant on
        /// an interval crosses none there, even where it sits on one. A sufficient condition only:
        /// a part said constant is, and one not said constant may be.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2785">#2785</a>
        /// </remarks>
        internal static (Entity Real, Entity Imaginary) WherePartsAreConstant(Entity expr, Variable x)
        {
            if (!expr.ContainsNode(x))
                return (Entity.Boolean.True, Entity.Boolean.True);
            switch (expr)
            {
                case Sumf(var augend, var addend):
                    {
                        var (ar, ai) = WherePartsAreConstant(augend, x);
                        var (br, bi) = WherePartsAreConstant(addend, x);
                        return (Both(ar, br), Both(ai, bi));
                    }
                case Minusf(var minuend, var subtrahend):
                    {
                        var (ar, ai) = WherePartsAreConstant(minuend, x);
                        var (br, bi) = WherePartsAreConstant(subtrahend, x);
                        return (Both(ar, br), Both(ai, bi));
                    }
                // c w, with c = p + q i, is p Re(w) - q Im(w) + (p Im(w) + q Re(w)) i.
                case Mulf(var c, var w) when !c.ContainsNode(x) && c.Evaled is Complex { IsNaN: false } number:
                    return TimesANumber(number, w, x);
                case Mulf(var w, var c) when !c.ContainsNode(x) && c.Evaled is Complex { IsNaN: false } number:
                    return TimesANumber(number, w, x);
                case Divf(var w, var c) when !c.ContainsNode(x) && c.Evaled is Complex { IsNaN: false, IsZero: false } number:
                    return TimesANumber((Complex)(Integer.One / number).Evaled, w, x);
                default:
                    return (WhereImaginary(expr, x), WhereReal(expr, x));
            }

            static (Entity, Entity) TimesANumber(Complex number, Entity w, Variable x)
            {
                var (wr, wi) = WherePartsAreConstant(w, x);
                var (p, q) = (number.RealPart.IsZero, number.ImaginaryPart.IsZero);
                return (Both(p ? Entity.Boolean.True : wr, q ? Entity.Boolean.True : wi), Both(p ? Entity.Boolean.True : wi, q ? Entity.Boolean.True : wr));
            }
        }

        /// <summary>
        /// Where <paramref name="expr"/> is real on an open set around a real point of <paramref name="x"/> because its
        /// other symbols are real: <c>a in RR</c> for <c>sin(a x)</c>. <see cref="Entity.Boolean.False"/> where it has no
        /// other symbol, or nothing is known.
        /// </summary>
        /// <remarks><a href="https://github.com/asc-community/AngouriMath/issues/3136">#3136</a></remarks>
        internal static Entity WhereRealForRealSymbols(Entity expr, Variable x)
        {
            var symbols = expr.FreeVariables.Where(symbol => symbol != x).ToList();
            if (symbols.Count is 0)
                return Entity.Boolean.False;
            var areReal = symbols.Select(symbol => (Entity)symbol.In(MathS.Sets.R)).Aggregate(Both);
            return Both(Assuming(areReal, () => WhereReal(expr, x)), areReal);
        }

        /// <summary>
        /// Where <paramref name="expr"/> is real on an open set around a real point of
        /// <paramref name="x"/>: <see cref="Entity.Boolean.True"/> where <see cref="IsRealValued"/> says
        /// so, a condition on <paramref name="x"/> where the shapes below are real on part of the
        /// line, <see cref="Entity.Boolean.False"/> where nothing is known. A bound is only written on
        /// what is continuous where it is real, so the set it holds on is open.
        /// </summary>
        internal static Entity WhereReal(Entity expr, Variable x)
        {
            if (IsRealValued(expr, x))
                return Entity.Boolean.True;
            if (!expr.ContainsNode(x))
                return Entity.Boolean.False;
            switch (expr)
            {
                case Sumf(var a, var b):
                    return Both(WhereReal(a, x), WhereReal(b, x));
                case Minusf(var a, var b):
                    return Both(WhereReal(a, x), WhereReal(b, x));
                case Mulf(var a, var b):
                    return Either(Both(WhereReal(a, x), WhereReal(b, x)), Both(WhereImaginary(a, x), WhereImaginary(b, x)));
                case Divf(var a, var b):
                    return Either(Both(WhereReal(a, x), WhereReal(b, x)), Both(WhereImaginary(a, x), WhereImaginary(b, x)));
                // An even power of an imaginary number is real.
                case Powf(var @base, Integer { EInteger.IsEven: true }):
                    return Either(WhereReal(@base, x), WhereImaginary(@base, x));
                case Powf(var @base, Integer):
                    return WhereReal(@base, x);
                case Powf(var constantBase, var exponent) when !constantBase.ContainsNode(x)
                        && IsARealNumber(constantBase.Evaled) && ((Complex)constantBase.Evaled).RealPart.IsPositive:
                    return WhereReal(exponent, x);
                // A real base to an odd root below 10 is real: (-8)^(1/3) is -2.
                // https://github.com/asc-community/AngouriMath/issues/2799
                case Powf(var @base, var exponent) when Numerics.IntervalEvaluation.TheRealRootIsTaken(exponent) is not null:
                    return WhereReal(@base, x);
                // A positive base to a real power is real.
                case Powf(var @base, var exponent):
                    return Both(Both(WhereReal(@base, x), Bound(@base, new Greaterf(@base, Integer.Zero), x)), WhereReal(exponent, x));
                case Logf(var logBase, var antilogarithm) when !logBase.ContainsNode(x)
                        && IsARealNumber(logBase.Evaled) && ((Complex)logBase.Evaled).RealPart.IsPositive:
                    return Both(WhereReal(antilogarithm, x), Bound(antilogarithm, new Greaterf(antilogarithm, Integer.Zero), x));
                // log(x, 2) is ln(2) / ln(x), real for a positive x other than 1.
                // https://github.com/asc-community/AngouriMath/issues/3121
                case Logf(var logBase, var antilogarithm) when logBase.ContainsNode(x):
                    return Both(
                        Both(WhereReal(logBase, x), Bound(logBase, new Greaterf(logBase, Integer.Zero) & !logBase.EqualTo(Integer.One), x)),
                        antilogarithm.ContainsNode(x)
                            ? Both(WhereReal(antilogarithm, x), Bound(antilogarithm, new Greaterf(antilogarithm, Integer.Zero), x))
                            : IsARealNumber(antilogarithm.Evaled) && ((Complex)antilogarithm.Evaled).RealPart.IsPositive
                                ? Entity.Boolean.True : Entity.Boolean.False);
                // cos(i y) is cosh(y).
                case Cosf or Secantf:
                    return Either(WhereReal(expr.DirectChildren[0], x), WhereImaginary(expr.DirectChildren[0], x));
                case Sinf or Tanf or Cotanf or Cosecantf or Arctanf or Arccotanf:
                    return WhereReal(expr.DirectChildren[0], x);
                case Arcsinf(var argument):
                    return Both(WhereReal(argument, x), Bound(argument, new Lessf(argument.Pow(2), Integer.One), x));
                case Arccosf(var argument):
                    return Both(WhereReal(argument, x), Bound(argument, new Lessf(argument.Pow(2), Integer.One), x));
                // li is real on the positive reals but 1, where it goes to -oo: li(1/2) = -0.3787.
                // W_0 is real on (-1/e, +oo) and W_(-1) on (-1/e, 0): W_(-1)(-1/10) = -3.5772.
                // https://github.com/asc-community/AngouriMath/issues/2819
                case Lif(var argument):
                    return Both(WhereReal(argument, x), Bound(argument, new Greaterf(argument, Integer.Zero) & !argument.EqualTo(Integer.One), x));
                case LambertWf(Integer { IsZero: true }, var argument):
                    return Both(WhereReal(argument, x), Bound(argument, new Greaterf(argument, -1 / MathS.e), x));
                case LambertWf(Integer { EInteger: var branch }, var argument) when branch.Equals(EInteger.FromInt32(-1)):
                    return Both(WhereReal(argument, x), Bound(argument, new Greaterf(argument, -1 / MathS.e) & new Lessf(argument, Integer.Zero), x));
                default:
                    return Entity.Boolean.False;
            }
        }

        /// <summary>
        /// Where <paramref name="expr"/> is imaginary, its real part 0, on an open set around a
        /// real point of <paramref name="x"/>, as <see cref="WhereReal"/> says where it is real.
        /// </summary>
        internal static Entity WhereImaginary(Entity expr, Variable x)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled is Complex { IsNaN: false } number && number.RealPart.IsZero ? Entity.Boolean.True : Entity.Boolean.False;
            if (IsRealValued(expr, x))
                return Entity.Boolean.False;
            switch (expr)
            {
                case Sumf(var a, var b):
                    return Both(WhereImaginary(a, x), WhereImaginary(b, x));
                case Minusf(var a, var b):
                    return Both(WhereImaginary(a, x), WhereImaginary(b, x));
                case Mulf(var a, var b):
                    return Either(Both(WhereReal(a, x), WhereImaginary(b, x)), Both(WhereImaginary(a, x), WhereReal(b, x)));
                case Divf(var a, var b):
                    return Either(Both(WhereReal(a, x), WhereImaginary(b, x)), Both(WhereImaginary(a, x), WhereReal(b, x)));
                case Powf(var @base, Integer { EInteger.IsEven: false }):
                    return WhereImaginary(@base, x);
                // A negative base to a power half an odd integer: sqrt(-4) is 2 i.
                case Powf(var @base, var exponent) when !exponent.ContainsNode(x)
                        && (exponent * 2).Evaled is Integer { EInteger.IsEven: false }:
                    return Both(WhereReal(@base, x), Bound(@base, new Lessf(@base, Integer.Zero), x));
                // sin(i y) is i sinh(y), and tan(i y) is i tanh(y).
                case Sinf or Tanf or Cotanf or Cosecantf:
                    return WhereImaginary(expr.DirectChildren[0], x);
                // arccos(2) is 1.3170 i.
                case Arccosf(var argument):
                    return Both(WhereReal(argument, x), Bound(argument, new Greaterf(argument, Integer.One), x));
                default:
                    return Entity.Boolean.False;
            }
        }

        /// <summary>
        /// Where, along the real line of <paramref name="x"/>, the imaginary part of
        /// <paramref name="expr"/> keeps the sign <paramref name="sign"/>, +1 or -1, or is 0, on an
        /// open set around the point: <see cref="Entity.Boolean.True"/> where it does everywhere,
        /// a condition on <paramref name="x"/>, or <see cref="Entity.Boolean.False"/> where nothing
        /// is known. <c>arccos(x)</c> is <c>1.3170 i</c> at 2, <c>pi - 1.3170 i</c> at -2 and
        /// real between, so its imaginary part is not negative where <c>x &gt; -1</c>;
        /// <c>sqrt(x)</c>'s is never negative.
        /// </summary>
        /// <remarks>
        /// Asked by differentiation where floor and ceil are differentiated: floor of a part that
        /// is 0 at the point and not negative beside it is 0 on both sides, so it does not jump
        /// there. <c>x arccos(x)</c> tends to <c>-pi</c> from both sides of -1, with an imaginary
        /// part 0 on the right and positive on the left, and floor of it is <c>-4</c> on both.
        /// A sufficient condition only.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2785">#2785</a>
        /// </remarks>
        internal static Entity WhereImaginaryPartKeepsSign(Entity expr, Variable x, int sign)
        {
            if (!expr.ContainsNode(x))
                return expr.Evaled is Complex { IsNaN: false } number
                    && (number.ImaginaryPart.IsZero || number.ImaginaryPart.IsPositive == sign > 0)
                    ? Entity.Boolean.True : Entity.Boolean.False;
            if (IsRealValued(expr, x))
                return Entity.Boolean.True;
            switch (expr)
            {
                case Sumf(var a, var b):
                    return Both(WhereImaginaryPartKeepsSign(a, x, sign), WhereImaginaryPartKeepsSign(b, x, sign));
                case Minusf(var a, var b):
                    return Both(WhereImaginaryPartKeepsSign(a, x, sign), WhereImaginaryPartKeepsSign(b, x, -sign));
                // The imaginary part of a w, a real, is a Im(w).
                case Mulf(var a, var w) when IsRealValued(a, x):
                    return TimesAReal(a, w, x, sign);
                case Mulf(var w, var a) when IsRealValued(a, x):
                    return TimesAReal(a, w, x, sign);
                case Divf(var w, var a) when IsRealValued(a, x):
                    return TimesAReal(a, w, x, sign);
                // arccos(t) is pi - 1.3170 i at t = -2 and 1.3170 i at t = 2, and arcsin(t) is
                // -pi/2 + 1.3170 i and pi/2 - 1.3170 i: real between -1 and 1.
                case Arccosf(var t) when IsRealValued(t, x):
                    return sign > 0 ? Bound(t, new Greaterf(t, Integer.MinusOne), x) : Bound(t, new Lessf(t, Integer.One), x);
                case Arcsinf(var t) when IsRealValued(t, x):
                    return sign > 0 ? Bound(t, new Lessf(t, Integer.One), x) : Bound(t, new Greaterf(t, Integer.MinusOne), x);
                // sqrt(-4) is 2 i.
                case Powf(var @base, var exponent) when IsRealValued(@base, x)
                        && exponent.Evaled == Rational.Create(1, 2):
                    return sign > 0 ? Entity.Boolean.True : Bound(@base, new Greaterf(@base, Integer.Zero), x);
                default:
                    return WhereReal(expr, x);
            }

            static Entity TimesAReal(Entity a, Entity w, Variable x, int sign)
            {
                if (!a.ContainsNode(x))
                    return a.Evaled is Complex { RealPart: var value } && !value.IsZero
                        ? WhereImaginaryPartKeepsSign(w, x, value.IsPositive ? sign : -sign) : Entity.Boolean.True;
                return Either(WhereReal(w, x), Either(
                    Both(Bound(a, new Greaterf(a, Integer.Zero), x), WhereImaginaryPartKeepsSign(w, x, sign)),
                    Both(Bound(a, new Lessf(a, Integer.Zero), x), WhereImaginaryPartKeepsSign(w, x, -sign))));
            }
        }

        // A bound on what is continuous at the point: one through a part, a sign or a step can
        // hold at a point and fail beside it, and then the set it holds on is not open. A sign or
        // a step of a real argument is continuous off its jumps, so a bound through one is written
        // with them excluded: x floor(x) > 0 holds around 8/5, and at 1 it holds while 0 beside it.
        // https://github.com/asc-community/AngouriMath/issues/2799
        private static Entity Bound(Entity on, Entity bound, Variable x)
        {
            var continuous = WhereContinuous(on, x);
            return continuous == Entity.Boolean.False ? Entity.Boolean.False : Both(bound, continuous);
        }

        // Where every node of `on` is continuous at the point along the real line of `x`, or false
        // where a node is not known to be. A step, and sgn of a real argument, is continuous where
        // it is constant, which is where its derivative, 0, is defined: off its jumps, where its
        // own argument is continuous, and on a piece where that argument is constant. So a step of
        // a step is not continuous where the inner one jumps and the outer one is not constant:
        // floor(floor(x) + x/2) at 1, where its argument goes from 1/2 to 3/2. sgn is continuous
        // off 0 wherever its argument is. A function with a branch cut jumps where its argument
        // crosses the cut, which only an argument off the real line does -- ln(-2 + i x) at 0 --
        // except arccot, whose range (-pi/2, pi/2] makes it jump at 0 on the real line too. The
        // cuts, as this library takes them: the negative reals for a logarithm, a power to an
        // exponent that is not whole, Ei, Ci and Chi; the reals past 1 and -1 for arcsin and
        // arccos and those between them for arcsec and arccsc; the imaginary axis past i and -i
        // for arctan and between them for arccot; the reals below 1 for li, below -1/e for the
        // principal branch of LambertW and below 0 for its other branches. The other nodes below
        // are continuous wherever they are defined.
        // https://github.com/asc-community/AngouriMath/issues/2799
        // https://github.com/asc-community/AngouriMath/issues/2812
        internal static Entity WhereContinuous(Entity on, Variable x)
        {
            if (!on.ContainsNode(x))
                return Entity.Boolean.True;
            switch (on)
            {
                case Floorf or Ceilf or Roundf:
                case Signumf(var real) when IsRealValued(real, x):
                    return on.DerivativeOver(x) is var derivative && derivative.AnyNode(node => node is Derivativef)
                        ? Entity.Boolean.False : derivative.DomainCondition;
                case Signumf(var t):
                    return Both(WhereContinuous(t, x), !t.EqualTo(Integer.Zero));
                // a ^ log_a(t) is t, and (t ^ (p/q)) ^ k is t ^ (k p / q) when that exponent is
                // whole, whichever branch the inner node takes: floor(e ^ ln(i x)) is floor(i x).
                case Powf(var @base, Logf(var logBase, var t)) when @base == logBase:
                    return Both(WhereContinuous(@base, x), WhereContinuous(t, x));
                case Powf(Powf(var t, Rational inner), Integer outer) when inner * outer is Integer:
                    return WhereContinuous(t, x);
                case Powf(var @base, var exponent) when exponent is Integer || IsRealValued(@base, x)
                        || !@base.ContainsNode(x) && IsARealNumber(@base.Evaled) && ((Complex)@base.Evaled).RealPart.IsPositive:
                    return Both(WhereContinuous(@base, x), WhereContinuous(exponent, x));
                case Powf(var @base, var exponent):
                    return Both(Both(WhereContinuous(@base, x), WhereContinuous(exponent, x)), OffTheCut(@base, NegativeReal));
                case Logf(var @base, var antilogarithm):
                    return Both(Both(WhereContinuous(@base, x), WhereContinuous(antilogarithm, x)),
                        Both(OffTheCut(@base, NegativeReal), OffTheCut(antilogarithm, NegativeReal)));
                case Eif(var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, NegativeReal));
                case Cif(var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, NegativeReal));
                case Chif(var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, NegativeReal));
                case Arcsinf(var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, t => new Imf(t).EqualTo(Integer.Zero) & new Greaterf(new Ref(t).Pow(2), Integer.One)));
                case Arccosf(var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, t => new Imf(t).EqualTo(Integer.Zero) & new Greaterf(new Ref(t).Pow(2), Integer.One)));
                case Arcsecantf(var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, t => new Imf(t).EqualTo(Integer.Zero) & new Lessf(new Ref(t).Pow(2), Integer.One)));
                case Arccosecantf(var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, t => new Imf(t).EqualTo(Integer.Zero) & new Lessf(new Ref(t).Pow(2), Integer.One)));
                case Arctanf(var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, t => new Ref(t).EqualTo(Integer.Zero) & new Greaterf(new Imf(t).Pow(2), Integer.One)));
                case Arccotanf(var t):
                    return Both(Both(WhereContinuous(t, x), OffTheCut(t, t => new Ref(t).EqualTo(Integer.Zero) & new Lessf(new Imf(t).Pow(2), Integer.One))),
                        !t.EqualTo(Integer.Zero));
                // li(t) = Ei(ln t) has ln's cut and Ei's below 1, and goes to -oo at 1. The
                // principal branch of LambertW has its cut on (-oo, -1/e), and every other branch on
                // the negative reals, going to -oo at 0.
                case Lif(var t):
                    return Both(Both(WhereContinuous(t, x), OffTheCut(t, t => new Imf(t).EqualTo(Integer.Zero) & new Lessf(new Ref(t), Integer.One))),
                        !t.EqualTo(Integer.One));
                case LambertWf(Integer { IsZero: true }, var t):
                    return Both(WhereContinuous(t, x), OffTheCut(t, t => new Imf(t).EqualTo(Integer.Zero) & new Lessf(new Ref(t), -1 / MathS.e)));
                case LambertWf(Integer, var t):
                    return Both(Both(WhereContinuous(t, x), OffTheCut(t, NegativeReal)), !t.EqualTo(Integer.Zero));
                case Variable or Sumf or Minusf or Mulf or Divf or Absf or Ref or Imf or Conjugatef or Sinf or Cosf or Tanf
                        or Cotanf or Secantf or Cosecantf or Erff or Erfcf or Erfif or Sif or Shif or Factorialf or Polygammaf:
                    return on.DirectChildren.Aggregate((Entity)Entity.Boolean.True, (all, child) => Both(all, WhereContinuous(child, x)));
                case Maxf or Minf:
                    return on.DirectChildren.Aggregate((Entity)Entity.Boolean.True, (all, child) => Both(all, Both(WhereContinuous(child, x), WhereReal(child, x))));
                default:
                    return Entity.Boolean.False;
            }

            static Entity NegativeReal(Entity t)
                => new Imf(t).EqualTo(Integer.Zero) & new Lessf(new Ref(t), Integer.Zero);

            // Off the cut, or real on an open set around the point, and so moving along it.
            Entity OffTheCut(Entity argument, System.Func<Entity, Entity> onTheCut)
                => IsRealValued(argument, x) ? Entity.Boolean.True : Either(!onTheCut(argument), WhereReal(argument, x));
        }

        /// <summary>How the argument of a function with a branch cut meets the cut at a point.</summary>
        internal enum MeetingACut
        {
            /// <summary>Off the cut, along it, or touching it from the side the function takes its value from: the function is one branch around the point.</summary>
            Off,
            /// <summary>Across the cut: the function takes one branch on each side.</summary>
            Crosses,
            /// <summary>Touching the cut from the side the function does not take its value from: it takes the other branch on both sides.</summary>
            TouchesFromTheOtherSide,
            /// <summary>Not decided.</summary>
            Undecided
        }

        /// <summary>
        /// How the arguments of <paramref name="node"/>, a function with a branch cut, meet the cut
        /// at <paramref name="point"/> of the real line of <paramref name="x"/>. A function jumps
        /// where its argument crosses its cut, and the chain rule writes the derivative of the
        /// branch it takes at the point, which is one side's: <c>arctan(ln(x))</c> at -1, where
        /// <c>ln(x) = i pi</c> crosses the imaginary axis above <c>i</c>, is
        /// <c>1.5708 + 0.3298 i</c> there and on the left and <c>-1.5708 + 0.3298 i</c> on the right,
        /// and the rule gave the left side's derivative, <c>0.1127</c>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Along the cut, where the argument stays on the line the cut is on for an open set
        /// around the point -- real for a cut along the reals, <c>x^2 + 2</c> under arcsin,
        /// imaginary for one along the imaginary axis, <c>i x</c> under arctan -- the function
        /// takes one branch throughout. Otherwise the coordinate normal to the cut, the argument's
        /// imaginary part for a cut along the reals and its real part for one along the imaginary
        /// axis, says how: it crosses where its derivative is not 0, and touches from one side
        /// where its derivative is 0 and its second derivative is not. <c>ln(i x^2 - 2)</c> has
        /// imaginary part <c>x^2</c>, which touches the negative reals from above at 0, the side
        /// <c>ln(-2) = ln(2) + i pi</c> is taken from, so it is one branch there;
        /// <c>ln(-i x^2 - 2)</c> touches from below, and takes the other branch on both sides.
        /// </para>
        /// <para>
        /// The sides, measured on this library by evaluating on the cut and beside it: from above
        /// for the logarithm, a power, Ci and Chi -- <c>ln(-2) = 0.6931 + 3.1416 i</c>; from below
        /// past 1 and from above past -1 for arcsin and arccos -- <c>arcsin(2) = 1.5708 - 1.3170 i</c>,
        /// <c>arcsin(-2) = -1.5708 + 1.3170 i</c>; from above on (0, 1) and below on (-1, 0) for
        /// arcsec and arccsc -- <c>arcsec(1/2) = 1.3170 i</c>, <c>arcsec(-1/2) = 3.1416 - 1.3170 i</c>;
        /// from the right above <c>i</c> and the left below <c>-i</c> for arctan --
        /// <c>arctan(2 i) = 1.5708 + 0.5493 i</c>; from the left on <c>(0, i)</c> and the right on
        /// <c>[0, -i)</c> for arccot, which is <c>pi/2</c> at 0; from above on the negative reals for
        /// li, which is <c>Ei(ln t)</c> -- <c>li(-2) = 0.0355 + 3.7352 i</c>, and
        /// <c>0.0355 - 3.7352 i</c> just below -- and for the principal branch of LambertW on
        /// <c>(-oo, -1/e)</c> -- <c>W(-1) = -0.3181 + 1.3372 i</c>, and <c>-0.3181 - 1.3372 i</c> just
        /// below. A real root of a negative base, <c>(-8)^(1/3) = -2</c>, Ei, real on the negative
        /// reals, and li on <c>(0, 1)</c>, real there -- <c>li(1/2) = -0.3787</c>, and
        /// <c>-0.3787 + 3.1416 i</c> just above -- take neither side. The other branches of
        /// LambertW have their cut on the negative reals and take the value from above too:
        /// <c>W_(-1)(-1/10) = -3.5772</c>, and <c>-4.4491 - 7.3071 i</c> just below; their far side
        /// is the next branch down: see <see cref="TheOtherBranch"/>.
        /// </para>
        /// <para>
        /// An argument with a name other than <paramref name="x"/> in it is read as it is where the
        /// name does not decide whether it is on the cut or how it moves, and otherwise is not
        /// decided, unless the argument is on the cut only where the names keep it moving along
        /// it: see <see cref="TheNamesKeepItAlongItsCut"/>. A name known real, under a
        /// <c>provided</c>, is real.
        /// </para>
        /// <para>
        /// Where it crosses, <paramref name="valueSide"/> says on which side of the point the
        /// function takes the value it has there: 1 to the right, -1 to the left, 0 where that
        /// is not decided or the function takes neither side.
        /// </para>
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </remarks>
        internal static MeetingACut HowItMeetsItsCut(Entity node, Variable x, Entity point, out int valueSide)
        {
            var meeting = MeetingACut.Off;
            valueSide = 0;
            foreach (var (argument, onTheCut, alongTheReals, fromAbove, fromBelow) in CutsOf(node, x))
            {
                if (!argument.ContainsNode(x) || alongTheReals && IsRealValued(argument, x))
                    continue;
                // The parts as expressions real along the line where they can be written so, and
                // as re and im of the argument otherwise.
                var split = TrySplitIntoParts(argument, x, out var re, out var im);
                if (!split)
                    (re, im) = (new Ref(argument), new Imf(argument));
                var on = At(onTheCut(re, im));
                // Off the cut, or an argument that does not move: 3 / (-1 + i + i (x - 1) - i x).
                if (on is false || argument.DerivativeOver(x).Evaled is Integer { IsZero: true } or Providedf(Integer { IsZero: true }, _)
                    || argument.Vars.Any(name => name != x) && TheNamesKeepItAlongItsCut(node, argument, x, point, alongTheReals))
                    continue;
                var along = At(alongTheReals ? WhereReal(argument, x) : WhereImaginary(argument, x));
                if (on is null || along is null)
                    return MeetingACut.Undecided;
                var (normal, inThePart, above, below) = (alongTheReals ? im : re, alongTheReals, fromAbove, fromBelow);
                // A coordinate normal to the cut that is constant: -i (x - 1) + i x - 2 has
                // imaginary part -(x - 1) + x - 1, whose derivative is 0 everywhere.
                if (along is false && (split ? normal.DerivativeOver(x) : Part(argument.DerivativeOver(x), inThePart)).Evaled is Integer { IsZero: true })
                    along = true;
                if (along is true)
                {
                    // arccot takes the value from the left on (0, i) and from the right on (-i, 0],
                    // so an argument moving along the imaginary axis through 0 changes side:
                    // arccot(i x) jumps at 0. Read by the imaginary part, from below.
                    if (node is not Arccotanf || At(im.EqualTo(Integer.Zero)) is not true)
                        continue;
                    (normal, inThePart, above, below) = (im, true, Never, Always);
                }
                var (this_, holds, side) = (MeetingACut.Undecided, false, 0);
                // The first derivative of the normal coordinate that is not 0 at the point: of odd
                // order it crosses, of even order it touches from the side of its sign.
                var derivative = split ? normal : Part(argument, inThePart);
                var whole = argument;
                for (var order = 1; order <= 4; order++)
                {
                    if (split)
                        derivative = derivative.DerivativeOver(x);
                    else
                        derivative = Part(whole = whole.DerivativeOver(x), inThePart);
                    var zero = At(derivative.EqualTo(Integer.Zero));
                    if (zero is null)
                        break;
                    if (zero is true)
                        continue;
                    var (fromHere, rises) = above is null || below is null ? (0, null)
                        : (At(above(re, im)) is true ? 1 : At(below(re, im)) is true ? -1 : 0, At(new Greaterf(derivative, Integer.Zero)));
                    if (order % 2 == 1)
                    {
                        // The side of the point the value is taken from: where the normal
                        // coordinate has the sign of the side the function takes on the cut.
                        this_ = MeetingACut.Crosses;
                        if (fromHere is not 0 && rises is { } upwards)
                            side = upwards == (fromHere > 0) ? 1 : -1;
                        break;
                    }
                    if (above is null || below is null)
                        break;
                    if (fromHere is not 0 && rises is { } up)
                    {
                        if (up == (fromHere > 0))
                            holds = true;
                        else
                            this_ = MeetingACut.TouchesFromTheOtherSide;
                    }
                    break;
                }
                if (holds)
                    continue;
                if (this_ is MeetingACut.Undecided || meeting is not MeetingACut.Off)
                    return MeetingACut.Undecided;
                (meeting, valueSide) = (this_, side);
            }
            return meeting;

            static Entity Always(Entity re, Entity im) => Entity.Boolean.True;
            static Entity Never(Entity re, Entity im) => Entity.Boolean.False;

            static Entity Part(Entity value, bool imaginary) => imaginary ? new Imf(value) : new Ref(value);

            bool? At(Entity condition)
                => condition.Substitute(x, point).Evaled is Entity.Boolean decided ? (bool)decided : null;
        }

        /// <summary>
        /// Whether <paramref name="argument"/>, which has names other than <paramref name="x"/> in
        /// it, is on the cut of <paramref name="node"/> at <paramref name="point"/> only for values
        /// of the names that keep it moving along the cut, so that it neither crosses the cut nor
        /// touches it, whatever they are. Every cut read here lies on the real or the imaginary
        /// axis, a line through 0, and does not contain 0.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Three shapes are read. A multiple of its value at the point by something real,
        /// <c>a x</c> at -1, which is <c>-a (-x)</c>: on the line through 0 the value is on, which
        /// is the cut's own line wherever the value is on the cut. And, with a single name
        /// <c>a</c>, <c>a g + h</c> where <c>g</c> is a number <c>g(p)</c> times something real and
        /// <c>h</c> is real, or imaginary for a cut on the imaginary axis: at the point the part
        /// normal to the cut's line is that of <c>a g(p)</c>, so where it is on the cut
        /// <c>a g(p)</c> is on the line too, and so is the argument everywhere. <c>-2 + a (x - 1)</c>
        /// at 1 is on the negative reals for every <c>a</c> and moves along them only for a real
        /// one, so is not read; <c>a x - 2</c> at 1 is on them only for a real <c>a</c> below 2.
        /// With any number of names, <c>h + k g</c> is read the same way, <c>h</c> what is left with
        /// every name 0 and <c>g</c> the rest over its value at the point: <c>(a x)^2 + 1</c> at -1.
        /// </para>
        /// <para>
        /// An argument that is <c>f(u)</c>, with no name in <c>f</c>, is read through <c>u</c>, where
        /// solving <c>f(s) = v</c> says that <c>f(s)</c> is on the cut's line only where <c>s</c> is on
        /// the real or the imaginary axis, and <c>u</c> is in one of the shapes above for that line:
        /// <c>arcosh(a x)</c> is <c>ln(u + sqrt(u + 1) sqrt(u - 1))</c> with <c>u = a x</c>, and
        /// <c>s + sqrt(s + 1) sqrt(s - 1) = v</c> where <c>s = (v^2 + 1) / (2 v)</c>.
        /// </para>
        /// <para>
        /// arccot is read only in the first shape, which is 0 at the point only where it is 0
        /// throughout: along the imaginary axis it jumps at 0, and <c>a x + i (x - 1)</c> passes
        /// through 0 at 1 for <c>a = 0</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </para>
        /// </remarks>
        private static bool TheNamesKeepItAlongItsCut(Entity node, Entity argument, Variable x, Entity point, bool alongTheReals)
        {
            var names = argument.Vars.Where(name => name != x).Distinct().ToList();
            bool OnItsLine(Entity expr)
                => TrySplitIntoParts(expr, x, out var re, out var im)
                    && (alongTheReals ? im : re) is Integer { IsZero: true } && !(alongTheReals ? re : im).Vars.Any(name => name != x);
            // A multiple of its value at the point by something real.
            var atThePoint = argument.Substitute(x, point);
            // Where the value is 0, which no cut contains but arccot's, it is 0 throughout: a x / (-a)
            // is -x provided not a = 0.
            if (atThePoint.Evaled is not Number && MayBeFreeOfNames(argument / atThePoint, x)
                && (argument / atThePoint).Simplify() is var ratio
                && (ratio is Providedf(var multiple, _) ? multiple : ratio) is var real
                && !real.Vars.Any(name => name != x) && TrySplitIntoParts(real, x, out _, out var ratioIm) && ratioIm is Integer { IsZero: true })
                return true;
            if (node is Arccotanf)
                return false;
            if (names.Count == 1)
            {
                var name = names[0];
                var g = argument.DerivativeOver(name).InnerSimplified;
                if (!g.ContainsNode(name) && g.Substitute(x, point).Evaled is Complex { IsNaN: false, IsZero: false } scale)
                {
                    var h = argument.Substitute(name, Integer.Zero).InnerSimplified;
                    if (!h.ContainsNode(name) && OnItsLine(alongTheReals ? h : h * MathS.i)
                        && TrySplitIntoParts((g / scale).InnerSimplified, x, out _, out var im) && im is Integer { IsZero: true })
                        return true;
                }
            }
            if (TheNamesScaleSomethingReal(argument, x, point, names, alongTheReals))
                return true;
            return !inner && ThroughAnInnerArgument(argument, x, point, names, alongTheReals);
        }

        // Whether expr can be free of its names other than x, and of x where x is null: its values
        // at two choices of them, which differ where it is not, and simplifying is asked only
        // where they agree. A value that is not a number decides nothing.
        private static bool MayBeFreeOfNames(Entity expr, Variable? x)
        {
            var at = x is null ? expr : expr.Substitute(x, Rational.Create(5, 11));
            return !at.Vars.Any() || WithNamesChosen(at, 0) is not { } first || WithNamesChosen(at, 1) is not { } second
                || (first - second).Evaled is not Complex { IsNaN: false } difference || Size(difference) <= 1e-9 * (1 + Size(first));
        }

        /// <summary>
        /// Whether <paramref name="expr"/> can be a constant: its values at two choices of its
        /// names, where those are numbers, agree. Asked before it is simplified to see which.
        /// </summary>
        internal static bool MayBeConstant(Entity expr) => MayBeFreeOfNames(expr, null);

        /// <summary>
        /// Whether <paramref name="expr"/>, which has names in it, can be 0 whatever they are: its
        /// value at a choice of them, where that is a number, is not far from 0. Asked before a
        /// difference is simplified to see whether it is 0.
        /// </summary>
        internal static bool MayVanish(Entity expr)
            => WithNamesChosen(expr, 0) is not { } value || Size(value) <= 1e-9;

        // expr with each name a number off the real line, of two choices, where that is a number.
        private static Complex? WithNamesChosen(Entity expr, int choice)
            => expr.Vars.Distinct().Select((name, i) => (name, value: choice == 0
                    ? Rational.Create(7 + 3 * i, 17) + MathS.i * Rational.Create(5, 13 + i)
                    : Rational.Create(-11, 19 + 2 * i) + MathS.i * Rational.Create(9 + i, 23)))
                .Aggregate(expr, (it, pair) => it.Substitute(pair.name, pair.value)).Evaled is Complex { IsNaN: false } value ? value : null;

        private static double Size(Complex c)
            => Math.Max(Math.Abs(c.RealPart.EDecimal.ToDouble()), Math.Abs(c.ImaginaryPart.EDecimal.ToDouble()));

        // h + k g, where h, what is left with every name 0, has none and is on the cut's line, and
        // g, the rest over its value at the point, is real and has none either: (a x)^2 + 1 at -1
        // is 1 + a^2 x^2. Where it is on the cut, k g(p) is on the line, and so is the argument
        // everywhere.
        private static bool TheNamesScaleSomethingReal(Entity argument, Variable x, Entity point, List<Variable> names, bool alongTheReals)
        {
            var h = names.Aggregate(argument, (it, name) => it.Substitute(name, Integer.Zero)).InnerSimplified;
            if (h.Vars.Any(name => name != x) || h.Substitute(x, point).Evaled is not Complex { IsNaN: false }
                || !TrySplitIntoParts(alongTheReals ? h : h * MathS.i, x, out var hRe, out var hIm)
                || (alongTheReals ? hIm : hRe) is not Integer { IsZero: true })
                return false;
            var rest = argument - h;
            if (rest.Substitute(x, point).Evaled is Complex { IsZero: true })
                return false;
            if (!MayBeFreeOfNames(rest / rest.Substitute(x, point), x))
                return false;
            var g = (rest / rest.Substitute(x, point)).Simplify();
            if (g is Providedf(var unconditional, _))
                g = unconditional;
            return !g.Vars.Any(name => name != x) && g.Substitute(x, point).Evaled is Complex { IsNaN: false }
                && TrySplitIntoParts(g, x, out _, out var gIm) && gIm is Integer { IsZero: true };
        }

        // An argument that is f(u) for some u in it, where f has no name in it and is on the cut's
        // line only where u is on a line through 0, along which u moves wherever it is there:
        // a x + sqrt(a x + 1) sqrt(a x - 1), arcosh(a x), is on the negative reals only where
        // a x = (v^2 + 1) / (2 v) for a real v, and a x moves along the reals wherever it is real.
        // Only f made of sums, products, quotients and powers, whose equation is solved here, and
        // not of degree one in u, which is read as the argument itself is.
        [ThreadStatic] private static bool inner;
        private static bool ThroughAnInnerArgument(Entity argument, Variable x, Entity point, List<Variable> names, bool alongTheReals)
        {
            var s = Variable.CreateUnique(argument, "s");
            var v = Variable.CreateUnique(argument + s, "v");
            foreach (var u in argument.Nodes.Where(node => node != argument && node.ContainsNode(x) && node.Vars.Any(names.Contains))
                .Distinct().OrderBy(node => node.Complexity).ToList())
            {
                var f = argument.Substitute(u, s);
                if (f.ContainsNode(x) || f.Vars.Any(names.Contains)
                    || !f.Nodes.All(node => node is Number or Variable or Sumf or Minusf or Mulf or Divf or Powf)
                    || !f.DerivativeOver(s).ContainsNode(s))
                    continue;
                if (MathS.SolveEquation(f - (alongTheReals ? v : MathS.i * v), s) is not Set.FiniteSet { Count: > 0 } roots)
                    continue;
                var unwrapped = roots.Select(root => root is Providedf(var value, _) ? value : root).ToList();
                bool OnALine(Entity factor) => unwrapped.All(root => IsRealValued((root * factor).InnerSimplified, v));
                var line = OnALine(Integer.One) ? (bool?)true : OnALine(-MathS.i) ? false : null;
                if (line is not { } real)
                    continue;
                inner = true;
                try
                {
                    if (TheNamesKeepItAlongItsCut(u, u, x, point, real))
                        return true;
                }
                finally
                {
                    inner = false;
                }
            }
            return false;
        }

        /// <summary>
        /// The branch on the other side of its cut of <paramref name="node"/>, whose argument is on
        /// the cut at <paramref name="point"/>, written with <paramref name="node"/> itself so that
        /// its value and its derivative there are the other side's: <c>ln(t) - 2 pi i</c> where
        /// <c>ln(t)</c> takes its value from above, <c>pi - arcsin(t)</c> past 1. <see langword="null"/>
        /// where it is not written here: a real root of a negative base, Ei, and li on (0, 1) take
        /// neither side's value, and a logarithm to a base that varies has two cuts.
        /// </summary>
        /// <remarks>The values on the far side are those the limits at these cuts take,
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2709">#2709</a> and
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2803">#2803</a>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a></remarks>
        internal static Entity? TheOtherBranch(Entity node, Variable x, Entity point)
        {
            Entity? Sign(Entity part)
                => part.Substitute(x, point).Evaled is Real { IsZero: false } value ? (value.IsPositive ? Integer.One : Integer.MinusOne) : null;
            var twoPiI = 2 * MathS.pi * MathS.i;
            return node switch
            {
                Logf(var @base, _) when @base.ContainsNode(x) => null,
                Logf(var @base, _) => node - twoPiI / MathS.Ln(@base),
                Powf(_, var exponent) when !exponent.ContainsNode(x) && Numerics.IntervalEvaluation.TheRealRootIsTaken(exponent.Evaled) is not null => null,
                Powf(_, var exponent) => node * MathS.Pow(MathS.e, -twoPiI * exponent),
                Cif or Chif => node - twoPiI,
                Arcsinf(var t) when Sign(new Ref(t)) is { } s => s * MathS.pi - node,
                Arccosecantf(var t) when Sign(new Ref(t)) is { } s => s * MathS.pi - node,
                Arccosf(var t) when Sign(new Ref(t)) is { } s => (1 - s) * MathS.pi - node,
                Arcsecantf(var t) when Sign(new Ref(t)) is { } s => (1 - s) * MathS.pi - node,
                Arctanf(var t) when Sign(new Imf(t)) is { } s => node - s * MathS.pi,
                Arccotanf(var t) => node + (Sign(new Imf(t)) is { } s && s == Integer.One ? MathS.pi : -MathS.pi),
                // li(t) is Ei(ln t), and below the negative reals ln t is 2 pi i less than its value.
                Lif(var t) when Sign(new Ref(t)) is { } s && s == Integer.MinusOne => MathS.Ei(MathS.Ln(t) - twoPiI),
                // Below its cut each branch W_k is W_(k-1) above it, which is that one's value on the
                // cut, but W_1 on (-1/e, 0), where it is W_(-1), W_0 having no cut there:
                // W_(-1)(-2) = 0.1728 - 1.6737 i is W_0 just below -2, W_(-2)(-2) = -1.3607 - 7.6786 i
                // is W_(-1) there, and W_(-1)(-1/10) = -3.5772 is W_1 just below -1/10.
                LambertWf(Integer { EInteger: var k }, var t) when Sign(new Ref(t) + 1 / MathS.e) is { } s
                    => MathS.LambertW(k.Equals(EInteger.One) && s == Integer.One ? Integer.MinusOne : Integer.Create(k - 1), t),
                _ => null
            };
        }
        /// <summary>
        /// Whether <paramref name="first"/> and <paramref name="second"/>, each with one cut, the
        /// same, have their arguments on it at <paramref name="point"/> and apart by a number on
        /// its line, so that the coordinates normal to it are one: they cross it, touch it or move
        /// along it together, and take the same side's branch on each side.
        /// <c>sqrt(a x - 1)</c> and <c>sqrt(a x - 3)</c> at 0, in <c>arcosh(a x - 2)</c>, do,
        /// whatever <c>a</c> is.
        /// </summary>
        internal static bool MeetTheirCutTogether(Entity first, Entity second, Variable x, Entity point)
        {
            if (CutsOf(first, x).Where(cut => cut.Argument.ContainsNode(x)).ToList() is not [var one]
                || CutsOf(second, x).Where(cut => cut.Argument.ContainsNode(x)).ToList() is not [var other]
                || !Equals(one.OnTheCut, other.OnTheCut) || one.AlongTheReals != other.AlongTheReals
                || !Equals(one.FromAbove, other.FromAbove) || !Equals(one.FromBelow, other.FromBelow)
                || !MayBeFreeOfNames(one.Argument - other.Argument, null)
                || (one.Argument - other.Argument).Simplify().Evaled is not Complex { IsNaN: false } apart
                || !(one.AlongTheReals ? apart.ImaginaryPart : apart.RealPart).IsZero)
                return false;
            bool OnIt(Entity argument)
                => argument.Substitute(x, point).Simplify().Evaled is Complex { IsNaN: false } at
                    && one.OnTheCut(at.RealPart, at.ImaginaryPart).Evaled is Entity.Boolean on && (bool)on;
            return OnIt(one.Argument) && OnIt(other.Argument);
        }

        private enum InverseHyperbolic { None, Arcosh, Artanh, Arcotanh }

        /// <summary>
        /// The <c>v</c> of which <paramref name="antilogarithm"/> is <c>v + sqrt(v + 1) sqrt(v - 1)</c>,
        /// <c>(1 + v) / (1 - v)</c> or <c>(v + 1) / (v - 1)</c>, as <c>arcosh(v)</c>, <c>artanh(v)</c> and
        /// <c>arcotanh(v)</c> are written, and <see langword="null"/> for any other.
        /// </summary>
        /// <remarks>
        /// With <c>w</c> the first, <c>v = (w + 1 / w) / 2</c> and <c>|w| &gt;= 1</c>, so <c>w</c> is negative just where
        /// <c>v &lt;= -1</c>, and <c>im(v) = im(w) (1 - 1 / |w|^2) / 2</c> has its sign there. The second is negative just where
        /// <c>v</c> is real and <c>v^2 &gt; 1</c>, and its imaginary part is <c>2 im(v) / |1 - v|^2</c>; the third
        /// just where <c>v</c> is real and <c>v^2 &lt; 1</c>, and its is <c>-2 im(v) / |v - 1|^2</c>. So <c>v</c> says how
        /// the logarithm meets its cut, in a fraction of the size: <c>x arcosh(i x sin(x) - 2)</c> keeps its derivative
        /// at 0, where the condition written in <c>w</c> was past the most a condition is written in.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/2819">#2819</a>
        /// </remarks>
        private static Entity? AnInverseHyperbolicArgument(Entity antilogarithm, out InverseHyperbolic shape)
        {
            shape = InverseHyperbolic.None;
            switch (antilogarithm)
            {
                case Sumf(var v, Mulf(Powf(var above, var half), Powf(var below, var otherHalf)))
                        when half == Rational.Create(1, 2) && otherHalf == half && ApartBy(above, v, 1) && ApartBy(below, v, -1):
                    shape = InverseHyperbolic.Arcosh;
                    return v;
                case Divf(Sumf(Integer(1), var v), Minusf(Integer(1), var u)) when u == v:
                    shape = InverseHyperbolic.Artanh;
                    return v;
                case Divf(Sumf(var v, Integer(1)), Minusf(var u, Integer(1))) when u == v:
                    shape = InverseHyperbolic.Arcotanh;
                    return v;
                default:
                    return null;
            }

            // u - v is the number, as written, u = v + 1, or with the numbers gathered, u = x - 1 for v = x - 2.
            static bool ApartBy(Entity u, Entity v, int by)
                => u is Sumf(var shifted, Integer { EInteger: var up }) && shifted == v && up.Equals(EInteger.FromInt32(by))
                || u is Minusf(var lowered, Integer { EInteger: var down }) && lowered == v && down.Equals(EInteger.FromInt32(-by))
                || WithoutItsNumber(u) is var (rest, number) && WithoutItsNumber(v) is var (otherRest, otherNumber)
                    && rest == otherRest && (number - otherNumber).Evaled == Integer.Create(by);

            static (Entity, Entity) WithoutItsNumber(Entity e) => e switch
            {
                Sumf(var rest, Number.Complex number) => (rest, number),
                Sumf(Number.Complex number, var rest) => (rest, number),
                Minusf(var rest, Number.Complex number) => (rest, -number),
                _ => (e, Integer.Zero)
            };
        }

        /// <summary>Whether <paramref name="node"/> has a branch cut in an argument that has <paramref name="x"/> in it.</summary>
        internal static bool HasACut(Entity node, Variable x)
            => CutsOf(node, x).Any(cut => cut.Argument.ContainsNode(x));

        // The arguments of `node` that it has a branch cut in, each with where it is on the cut,
        // given its real and imaginary part, whether the cut is on the reals or on the imaginary
        // axis, and which side's value the node takes there: from above, where the coordinate
        // normal to the cut is positive, and from below, where it is negative; neither where both
        // are null. The cuts are those WhereContinuous lists.
        internal static IEnumerable<(Entity Argument, Func<Entity, Entity, Entity> OnTheCut, bool AlongTheReals,
            Func<Entity, Entity, Entity>? FromAbove, Func<Entity, Entity, Entity>? FromBelow)> CutsOf(Entity node, Variable x)
        {
            static Entity NegativeReal(Entity re, Entity im)
                => im.EqualTo(Integer.Zero) & new Lessf(re, Integer.Zero);
            static Entity PastOne(Entity re, Entity im)
                => im.EqualTo(Integer.Zero) & new Greaterf(re.Pow(2), Integer.One);
            static Entity WithinOne(Entity re, Entity im)
                => im.EqualTo(Integer.Zero) & new Lessf(re.Pow(2), Integer.One);
            static Entity Always(Entity re, Entity im) => Entity.Boolean.True;
            static Entity Never(Entity re, Entity im) => Entity.Boolean.False;
            static Entity LeftOfZero(Entity re, Entity im) => new Lessf(re, Integer.Zero);
            static Entity RightOfZero(Entity re, Entity im) => new Greaterf(re, Integer.Zero);
            switch (node)
            {
                // The logarithm of an inverse hyperbolic function is read by that function's argument,
                // which is on the same side of the reals.
                case Logf(var @base, var antilogarithm):
                    if (AnInverseHyperbolicArgument(antilogarithm, out var shape) is { } hyperbolic)
                        yield return shape switch
                        {
                            InverseHyperbolic.Arcosh => (hyperbolic, static (re, im) => im.EqualTo(Integer.Zero) & new LessOrEqualf(re, Integer.MinusOne), true, Always, Never),
                            InverseHyperbolic.Artanh => (hyperbolic, PastOne, true, Always, Never),
                            _ => (hyperbolic, WithinOne, true, Never, Always),
                        };
                    else
                        yield return (antilogarithm, NegativeReal, true, Always, Never);
                    yield return (@base, NegativeReal, true, Always, Never);
                    break;
                case Powf(var @base, var exponent) when exponent.Evaled is Integer
                        || !@base.ContainsNode(x) && IsARealNumber(@base.Evaled) && ((Complex)@base.Evaled).RealPart.IsPositive:
                    break;
                case Powf(var @base, var exponent):
                    if (!exponent.ContainsNode(x) && Numerics.IntervalEvaluation.TheRealRootIsTaken(exponent.Evaled) is not null)
                        yield return (@base, NegativeReal, true, null, null);
                    else
                        yield return (@base, NegativeReal, true, Always, Never);
                    break;
                case Eif(var t):
                    yield return (t, NegativeReal, true, null, null);
                    break;
                case Cif(var t):
                    yield return (t, NegativeReal, true, Always, Never);
                    break;
                case Chif(var t):
                    yield return (t, NegativeReal, true, Always, Never);
                    break;
                case Arcsinf(var t):
                    yield return (t, PastOne, true, LeftOfZero, RightOfZero);
                    break;
                case Arccosf(var t):
                    yield return (t, PastOne, true, LeftOfZero, RightOfZero);
                    break;
                case Arcsecantf(var t):
                    yield return (t, WithinOne, true, RightOfZero, LeftOfZero);
                    break;
                case Arccosecantf(var t):
                    yield return (t, WithinOne, true, RightOfZero, LeftOfZero);
                    break;
                case Arctanf(var t):
                    yield return (t, static (re, im) => re.EqualTo(Integer.Zero) & new Greaterf(im.Pow(2), Integer.One), false,
                        static (re, im) => new Greaterf(im, Integer.Zero), static (re, im) => new Lessf(im, Integer.Zero));
                    break;
                case Arccotanf(var t):
                    yield return (t, static (re, im) => re.EqualTo(Integer.Zero) & new Lessf(im.Pow(2), Integer.One), false,
                        static (re, im) => !new Greaterf(im, Integer.Zero), static (re, im) => new Greaterf(im, Integer.Zero));
                    break;
                // li(t) = Ei(ln t): ln's cut, from above, and on (0, 1), where ln t is negative,
                // Ei's, on which it is real and takes neither side.
                case Lif(var t):
                    yield return (t, NegativeReal, true, Always, Never);
                    yield return (t, static (re, im) => im.EqualTo(Integer.Zero) & new Greaterf(re, Integer.Zero) & new Lessf(re, Integer.One), true, null, null);
                    break;
                case LambertWf(Integer { IsZero: true }, var t):
                    yield return (t, static (re, im) => im.EqualTo(Integer.Zero) & new Lessf(re, -1 / MathS.e), true, Always, Never);
                    break;
                // W_(-1)(-2) = 0.1728 - 1.6737 i and W_1(-2) = -1.3607 + 7.6786 i, each the
                // value just above.
                case LambertWf(var branch, var t) when !branch.ContainsNode(x):
                    yield return (t, NegativeReal, true, Always, Never);
                    break;
            }
        }

        // Conjunction and disjunction that fold the constant truth values, the left one asked first.
        private static Entity Both(Entity a, Entity b)
            => a == Entity.Boolean.False || b == Entity.Boolean.False ? Entity.Boolean.False
            : a == Entity.Boolean.True ? b : b == Entity.Boolean.True || a == b ? a : a & b;

        private static Entity Either(Entity a, Entity b)
            => a == Entity.Boolean.True || b == Entity.Boolean.True ? Entity.Boolean.True
            : a == Entity.Boolean.False ? b : b == Entity.Boolean.False || a == b ? a : a | b;

        // The shapes IsRealValued lists, with a power to a real exponent that is not whole read
        // as real where its base is positive. An inner base is gathered before the one it is in,
        // so `x > 0` is decided before `sqrt(x) - 1 > 0` is asked of a complex number.
        private static bool GatherTheBasesOfRoots(Entity expr, Variable x, List<Entity> bases)
        {
            if (!expr.ContainsNode(x))
                return IsARealNumber(expr.Evaled);
            switch (expr)
            {
                case Variable variable:
                    return variable == x;
                case Sumf(var augend, var addend):
                    return GatherTheBasesOfRoots(augend, x, bases) && GatherTheBasesOfRoots(addend, x, bases);
                case Minusf(var minuend, var subtrahend):
                    return GatherTheBasesOfRoots(minuend, x, bases) && GatherTheBasesOfRoots(subtrahend, x, bases);
                case Mulf(var multiplier, var multiplicand):
                    return GatherTheBasesOfRoots(multiplier, x, bases) && GatherTheBasesOfRoots(multiplicand, x, bases);
                case Divf(var dividend, var divisor):
                    return GatherTheBasesOfRoots(dividend, x, bases) && GatherTheBasesOfRoots(divisor, x, bases);
                case Powf(var @base, Integer):
                    return GatherTheBasesOfRoots(@base, x, bases);
                case Powf(var constantBase, var exponent) when !constantBase.ContainsNode(x)
                        && IsARealNumber(constantBase.Evaled) && ((Complex)constantBase.Evaled).RealPart.IsPositive:
                    return GatherTheBasesOfRoots(exponent, x, bases);
                case Powf(var @base, var exponent) when !exponent.ContainsNode(x) && IsARealNumber(exponent.Evaled):
                    if (!GatherTheBasesOfRoots(@base, x, bases))
                        return false;
                    if (!bases.Contains(@base))
                        bases.Add(@base);
                    return true;
                // A logarithm to a positive constant base is real where its argument is positive,
                // and so is gathered as a root's base is: sgn(ln(a x^n)), which the antiderivative
                // of sqrt(ln(a x^n)^2)/x carries, is flat where a x^n > 0.
                case Logf(var logBase, var antilogarithm) when !logBase.ContainsNode(x)
                        && IsARealNumber(logBase.Evaled) && ((Complex)logBase.Evaled).RealPart.IsPositive:
                    if (!GatherTheBasesOfRoots(antilogarithm, x, bases))
                        return false;
                    if (!bases.Contains(antilogarithm))
                        bases.Add(antilogarithm);
                    return true;
                case Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf
                     or Arctanf or Arccotanf or Signumf or Erff or Erfcf or Erfif or Eif or Sif or Shif
                     or Conjugatef:
                    return GatherTheBasesOfRoots(expr.DirectChildren[0], x, bases);
                case Polygammaf(var order, var argument) when !order.ContainsNode(x):
                    return GatherTheBasesOfRoots(argument, x, bases);
                case Absf or Iversonf or Argf or Ref or Imf or Mobiusf or PrimeNuf or PrimeOmegaf or PrimePif:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// What is known to hold wherever the expression being read has a value, or
        /// <see langword="null"/>: the condition of the <c>provided</c>, or of the piecewise
        /// case, being differentiated. Thread-static, as the limit machinery's approach is, and
        /// swapped rather than set, so a nested one restores the outer.
        /// </summary>
        [ThreadStatic] private static Entity? assumed;

        /// <summary>
        /// Whether what <see cref="Assuming"/> says is known forces <paramref name="predicate"/>.
        /// </summary>
        internal static bool IsKnown(Entity predicate)
            => assumed is { } known && PredicateEntailment.Entails(known, predicate);

        /// <summary>
        /// Whether what <see cref="Assuming"/> says is known makes <paramref name="expr"/> real: it is
        /// in <c>RR</c>, or it is ordered against something, which an order comparison has a truth
        /// value only for.
        /// </summary>
        internal static bool IsKnownToBeReal(Entity expr)
        {
            if (assumed is not { } known)
                return false;
            if (PredicateEntailment.Entails(known, expr.In(AngouriMath.Core.Domain.Real)))
                return true;
            static bool Orders(Entity condition, Entity expr) => condition switch
            {
                Andf(var left, var right) => Orders(left, expr) || Orders(right, expr),
                ComparisonSign sign => sign.DirectChildren[0] == expr || sign.DirectChildren[1] == expr,
                _ => false
            };
            return Orders(known, expr);
        }

        /// <summary>
        /// Runs <paramref name="work"/> with <paramref name="condition"/> known to hold, as well
        /// as whatever was known already.
        /// </summary>
        internal static T Assuming<T>(Entity condition, Func<T> work)
        {
            var outer = assumed;
            assumed = outer is null ? condition : outer & condition;
            try
            {
                return work();
            }
            finally
            {
                assumed = outer;
            }
        }

        // A real number, or a complex one whose imaginary part is zero: with the downcasting
        // off, `e` evaluates to the latter, and it is no less real for it.
        private static bool IsARealNumber(Entity evaled)
            => evaled is Real { IsNaN: false } || evaled is Complex { IsNaN: false } complex && complex.ImaginaryPart.IsZero;

        /// <summary>
        /// Rewrites <c>abs(c * g)</c>, <c>abs(c / g)</c> and <c>abs(g / c)</c>, for a numeric
        /// <c>c</c> off the real line whose modulus is exact, as <c>|c| * abs(g)</c>,
        /// <c>|c| / abs(g)</c> and <c>abs(g) / |c|</c>, with <c>|c|</c> a number. The modulus is
        /// multiplicative on the whole plane, so nothing is assumed.
        /// </summary>
        /// <remarks>
        /// Only where the modulus is exact: <c>|1 + i|</c> is <c>sqrt(2)</c>, which the number
        /// type can only hold rounded, and a rounded coefficient is a different value. Left inside
        /// the modulus it stays exact. A real factor is left where it is as well -- <c>|3 * x|</c>
        /// and <c>3 * |x|</c> are the same size and there is no phase to take out; what this
        /// exists for is the factor that carries one, <c>|i * x| = |x|</c>, which is what lets a
        /// derivative and a limit read <c>|i / x|</c> as <c>1 / |x|</c>.
        /// <a href="https://github.com/asc-community/AngouriMath/issues/1186">#1186</a>
        /// </remarks>
        internal static bool TryTakeNumericModulusOut(Entity absArgument, out Entity rewritten)
        {
            switch (absArgument)
            {
                case Mulf(var c, var rest) when ExactModulus(c) is { } modulus:
                    rewritten = modulus * new Absf(rest);
                    return true;
                case Mulf(var rest, var c) when ExactModulus(c) is { } modulus:
                    rewritten = modulus * new Absf(rest);
                    return true;
                case Divf(var c, var rest) when ExactModulus(c) is { } modulus:
                    rewritten = modulus / new Absf(rest);
                    return true;
                case Divf(var rest, var c) when ExactModulus(c) is { } modulus:
                    rewritten = new Absf(rest) / modulus;
                    return true;
                default:
                    rewritten = absArgument;
                    return false;
            }
        }

        /// <summary>
        /// The modulus of a closed expression whose value is a number off the real line, where
        /// that modulus is a rational number; <see langword="null"/> for anything else -- a
        /// symbol, a real value, and a modulus the number type could only hold rounded. Read off
        /// the value rather than the node, since <c>3 + 4i</c> is written as a sum.
        /// </summary>
        internal static Rational? ExactModulus(Entity c)
            => c.Evaled is Complex number and not Real ? number.Abs() as Rational : null;
    }
}
