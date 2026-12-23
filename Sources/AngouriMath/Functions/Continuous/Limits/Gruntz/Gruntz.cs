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
    /// <summary>
    /// Gruntz's algorithm for the limit of an expression as x tends to positive infinity,
    /// after D. Gruntz, "On Computing Limits in a Symbolic Manipulation System", ETH 1996.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The idea is to work out which subexpressions grow fastest, rewrite the expression in
    /// terms of a single one of them, and read the answer off the leading term of the power
    /// series that leaves. Two functions are in the same comparability class when
    /// log|f| / log|g| tends to something finite and non-zero, and the set of subexpressions
    /// in the fastest class present is the mrv set. Every member of it can be written as a
    /// power of any other member times something slower, so one member is picked -- turned
    /// upside down if need be, so that it tends to zero -- and everything is written in terms
    /// of it. What is left is a series in that one quantity, and the sign of the leading
    /// exponent says whether the limit is zero, infinite, or the limit of the leading
    /// coefficient, which is a smaller problem of the same kind.
    /// </para>
    /// <para>
    /// This answers the limits that defeat term-by-term expansion because the terms cancel to
    /// every order. lim x -> +oo e^(x + e^(-x)) - e^x is the standard one: expanding the two
    /// exponentials separately gives two divergent series whose difference cancels entirely,
    /// while rewriting the whole expression in w = e^(-x) gives (e^w - 1)/w, whose leading
    /// term is 1.
    /// </para>
    /// <para>
    /// The scope here is the exp-log functions: what can be built from x and the rationals
    /// with the four operations, exp and log. That is the class the algorithm is proved for,
    /// because those functions are eventually monotone and so comparable at all. A sine, a
    /// cosine, a tangent, the arctangent or an error function of an argument that settles at a
    /// point where it is analytic is read as its Taylor series there, which puts it in its
    /// argument's class. Anything else -- a sine of an argument that does not settle, an unknown
    /// function, a factorial -- makes this decline rather than guess, since sin(x) has no limit at
    /// infinity and no comparability class either.
    /// </para>
    /// </remarks>
    internal static class Gruntz
    {
        /// <summary>
        /// How deep the mutual recursion between the limit, the sign and the comparison may
        /// go. Each of them asks the others about strictly smaller subexpressions, so this is
        /// a backstop against an expression the class comparison cannot settle rather than a
        /// bound the algorithm is expected to reach.
        /// </summary>
        private const int MaxDepth = 32;

        [ThreadStatic] private static int depth;

        /// <summary>
        /// The recursion, printed when GRUNTZ_DEBUG is set. The algorithm calls itself through
        /// four different routes and a failure anywhere comes back as a plain decline, so
        /// there is no following it without this.
        /// </summary>
        private static void Trace(string what, object? value)
        {
            if (Environment.GetEnvironmentVariable("GRUNTZ_DEBUG") == "1")
                Console.WriteLine($"{new string(' ', 2 * depth)}{what} = {value ?? "null"}");
        }

        /// <summary>
        /// The limit of <paramref name="expr"/> as <paramref name="x"/> tends to positive
        /// infinity, or <see langword="null"/> where this cannot say.
        /// </summary>
        internal static Entity? LimitToPositiveInfinity(Entity expr, Variable x)
        {
            if (depth > 0)
                return null;                       // already inside; the caller is the entry
            // Asked with each e^(k ln(u)) as u^k first, and as written where that is not answered: see AsThePowerItIs.
            return AsPowers(expr, x) is var powers && !ReferenceEquals(powers, expr) ? AsWritten(powers, x) ?? AsWritten(expr, x) : AsWritten(expr, x);
        }

        private static Entity? AsWritten(Entity expr, Variable x)
        {
            // The algorithm is for real functions, and its series takes the logarithm of a
            // negative leading coefficient as the principal one, which is the limit from above
            // the cut. ln(x^x) at -1 from the right is ln((1/x - 1)^(1/x - 1)) here, whose
            // argument comes to -1 from below, and it answered i pi where the limit is -i pi.
            // https://github.com/asc-community/AngouriMath/issues/2266
            if (expr.Nodes.Any(node => LimitFunctional.TakesItsValueOnACut(node, x, Real.PositiveInfinity)))
                return null;
            // Nor 0 to a power that moves, which AsExponentials would write as e to a multiple of ln(0), -oo: it is 0 or
            // has no value near +oo by the exponent's sign, which Powf's own limit reads, and 0^(-1/x) was read as
            // e^(+oo / x) and answered 1, where it has no value for any x > 0.
            // https://github.com/asc-community/AngouriMath/issues/2859
            if (expr.Nodes.Any(node => node is Powf(var @base, var power)
                    && !@base.ContainsNode(x) && power.ContainsNode(x) && @base.Evaled is Complex { IsZero: true }))
                return null;
            expr = AsExponentials(expr, x);
            // A logarithm of an exponential whose exponent leaves the strip, as its real part and a bounded phase of its own.
            // https://github.com/asc-community/AngouriMath/issues/2895
            if (expr.Vars.Any(static v => v.Name.StartsWith(PhasePrefix)))
                return null;
            var phases = new Dictionary<Entity, Variable>();
            expr = expr.Replace(node => Unwrapped(node, x, () =>
                phases.TryGetValue(node, out var known) ? known : phases[node] = MathS.Var(PhasePrefix + "_" + phases.Count)));
            // An analytic function is read through its Taylor series at the real point its argument tends to, and only
            // where that argument is real on the way. Asked of the argument rather than of the whole expression:
            // sin(x)^(x - 2) at 0 from the left is (-1/x)^... at +oo, not real, and the sine in it is of a real
            // argument; it tends to +oo, as its principal value does. https://github.com/asc-community/AngouriMath/issues/2697
            if (expr.Nodes.Any(node => IsAnalyticFunction(node) && !IsRealOnTheWay(node, x)))
                return null;
            if (expr.Nodes.Any(node => ArrivesOnTheCutOffTheRealLine(node, x)))
                return null;
            if (expr.Nodes.Any(node => WrapsAnExponentOffTheRealLine(node, x)))
                return null;
            return LimitInf(expr, x, directed: true) is { } limit && !limit.Vars.Any(phases.ContainsValue) ? limit : null;
        }

        private const string PhasePrefix = "wrappedphaseofanexponent";

        /// <summary>
        /// A logarithm of an exponential e^(k ln(u)), with k and u real and u eventually negative, whose exponent leaves
        /// the strip, as k ln(-u) + i theta, theta a fresh constant from <paramref name="phase"/>; a power of one to a
        /// constant exponent as the exponential of that times the exponent; anything else as it is.
        /// </summary>
        /// <remarks>
        /// The principal logarithm of e^s is Re s + i theta, theta = Im s wrapped into (-pi, pi]; with s = k ln(u), u
        /// negative and k real, Re s is k ln(-u) and Im s is pi k. The series would read it as s, whose imaginary part
        /// grows with k: x - (x^x)^(1/x) at -oo, which is (-x)^(-x) under a logarithm at +oo, was 0, where it is about
        /// 2 x (-2000001.4 - 2.2i at x = -1000000.7, by mpmath). theta is bounded and moves with x, and is carried as a
        /// constant of its own, one for each logarithm, since two wrap differently: a limit that comes out without it is decided by the real part
        /// whatever the phase does, as (x^x)^(2/3) at -oo is 0 by its modulus, and (x^x)^(2/x) there +oo, its phase
        /// 2 theta / x tending to 0. A limit that keeps it depends on the phase, and is not answered.
        /// https://github.com/asc-community/AngouriMath/issues/2895
        /// </remarks>
        private static Entity Unwrapped(Entity node, Variable x, Func<Variable> phase)
        {
            var (exponential, power) = node switch
            {
                Logf(var @base, var antilog) when @base == MathS.e => (antilog, (Entity?)null),
                Powf(var @base, var p) when @base != MathS.e && !p.ContainsNode(x) && p.Evaled is Real { IsFinite: true } and not Integer
                    => (@base, p),
                _ => ((Entity?)null, (Entity?)null)
            };
            if (exponential is null || !IsExponential(exponential, out var exponent) || !exponent.ContainsNode(x))
                return node;
            // Inside the strip the principal logarithm of e^s is s, and the series' reading is exact.
            if (StaysInsideTheStrip(exponent, x))
                return power is null ? exponent : MathS.Pow(MathS.e, power * exponent);
            if (Parts(exponent, x) is var (real, _))
            {
                var logarithm = real + MathS.i * phase();
                return power is null ? logarithm : MathS.Pow(MathS.e, power * logarithm);
            }
            // (e^s)^c is e^(c s) times a factor of modulus 1, whatever s is: the modulus is e^(c Re s) either way.
            return power is null ? node : MathS.Pow(MathS.e, power * exponent + MathS.i * phase());
        }

        /// <summary>
        /// Whether <paramref name="node"/> is a logarithm, or a power to a constant exponent that is not whole, of something
        /// holding an exponential whose exponent is not real on the way and does not settle at a value with an imaginary
        /// part in (-pi, pi).
        /// </summary>
        /// <remarks>
        /// The series reads ln(e^s) as s and (e^s)^c as e^(c s), which are the principal values only while the imaginary
        /// part of s is in (-pi, pi]; past it the principal logarithm wraps it back, by a multiple of 2 pi i that moves with
        /// x. x^x at -oo is (-x)^(-x) at +oo, e^(-x ln(-x)), whose exponent has the imaginary part -pi x: read as the
        /// exponent, ln(x^x) / x was ln(x), which is ln|x| + i pi, where it is ln|x| and a vanishing imaginary part, and
        /// x - (x^x)^(1/x) at -oo was 0, where it is about 2 x (-2000001.4 - 2.2i at x = -1000000.7, by mpmath). Where
        /// only the size of the answer showed it came out right, and (x^x)^(1/x) at -oo, which is |x|, was +oo; that is
        /// undecided with the rest. An exponent that settles inside the strip is read as before: x^x at 0 from the left is
        /// (-1/x)^(-1/x) at +oo, whose exponent tends to 0.
        /// https://github.com/asc-community/AngouriMath/issues/2895
        /// </remarks>
        private static bool WrapsAnExponentOffTheRealLine(Entity node, Variable x)
        {
            var argument = node switch
            {
                Logf(_, var antilog) => antilog,
                Powf(var @base, var power) when @base != MathS.e && !power.ContainsNode(x) && power.Evaled is not Integer => @base,
                _ => null
            };
            return argument is not null && argument.ContainsNode(x) && argument.Nodes.Any(inner =>
                IsExponential(inner, out var exponent) && exponent.ContainsNode(x)
                && (!IsRealOnTheWay(exponent, x) || exponent.Nodes.Any(static n => n is Complex and not Real))
                && !StaysInsideTheStrip(exponent, x));
        }

        /// <summary>
        /// Whether the imaginary part of <paramref name="exponent"/> is eventually in (-pi, pi], where the principal
        /// logarithm of its exponential is the exponent itself.
        /// </summary>
        /// <remarks>
        /// Read from <see cref="Parts"/> where the exponent is built of real functions and logarithms of real ones:
        /// ((x - 1)^(-x))^(-x) at 1 from the left has the imaginary part -pi x, tending to -pi from inside, and is 0
        /// (-1.0E-8 + 6.3E-16i at x = 1 - 1e-8, by mpmath); ln(-1/x) ln(-x) is real, (ln|x| ... + i pi)(... + i pi) with
        /// the imaginary parts cancelling. Otherwise the exponent has to settle at a value inside.
        /// </remarks>
        private static bool StaysInsideTheStrip(Entity exponent, Variable x)
        {
            if (Parts(exponent, x) is var (_, imaginary))
            {
                if (imaginary is Integer { IsZero: true })
                    return true;
                var im = imaginary.InnerSimplified;
                if (im.Evaled is Real { IsFinite: true } constant)
                    return constant.EDecimal.Abs().CompareTo(MathS.DecimalConst.pi) < 0 || constant == MathS.pi.Evaled;
                return Sign(MathS.pi - im, x) is 1 && Sign(MathS.pi + im, x) is 1;
            }
            return LimitInf(exponent, x) is { } limit && Bare(limit).Evaled is Complex { IsFinite: true, IsNaN: false } value
                   && value.ImaginaryPart.EDecimal.Abs().CompareTo(MathS.DecimalConst.pi) < 0;
        }

        /// <summary>
        /// Whether <paramref name="node"/> is an exponential whose exponent moves and is not known to have a constant
        /// imaginary part on the way to <c>+oo</c>, so that its direction may turn without settling.
        /// </summary>
        internal static bool HasAnExponentThatMayTurn(Entity node, Variable x)
            => IsExponential(node, out var exponent) && exponent.ContainsNode(x)
               && (Parts(exponent, x) is not var (_, imaginary)
                   || imaginary is not Integer { IsZero: true } && imaginary.InnerSimplified.Evaled is not Real { IsFinite: true });

        /// <summary>
        /// The real and imaginary parts of <paramref name="e"/> on the way to <c>+oo</c>, where it is built by sums,
        /// products and real quotients of real functions and natural logarithms of real functions of a settled sign, or
        /// <see langword="null"/>. A logarithm of a negative w is ln(-w) + i pi.
        /// </summary>
        private static (Entity Real, Entity Imaginary)? Parts(Entity e, Variable x)
        {
            Entity zero = Integer.Zero;
            if (!e.Nodes.Any(static n => n is Complex and not Real) && IsRealOnTheWay(e, x))
                return (e, zero);
            switch (e)
            {
                case Complex { IsFinite: true } constant:
                    return (constant.RealPart, constant.ImaginaryPart);
                case Logf(var @base, var w) when @base == MathS.e && !w.Nodes.Any(static n => n is Complex and not Real) && IsRealOnTheWay(w, x):
                    return Sign(w, x) switch
                    {
                        1 => (e, zero),
                        -1 => (MathS.Ln(-w), MathS.pi),
                        _ => null
                    };
                case Sumf(var a, var b) when Parts(a, x) is var (ar, ai) && Parts(b, x) is var (br, bi):
                    return (ar + br, Add(ai, bi));
                case Minusf(var a, var b) when Parts(a, x) is var (ar, ai) && Parts(b, x) is var (br, bi):
                    return (ar - br, Add(ai, Times(Integer.MinusOne, bi)));
                case Mulf(var a, var b) when Parts(a, x) is var (ar, ai) && Parts(b, x) is var (br, bi):
                    return (Add(Times(ar, br), Times(Integer.MinusOne, Times(ai, bi))), Add(Times(ar, bi), Times(ai, br)));
                case Divf(var a, var b) when Parts(a, x) is var (ar, ai) && Parts(b, x) is (var br, Integer { IsZero: true }):
                    return (ar / br, ai is Integer { IsZero: true } ? zero : ai / br);
                default:
                    return null;
            }

            static Entity Add(Entity a, Entity b) => a is Integer { IsZero: true } ? b : b is Integer { IsZero: true } ? a : a + b;
            static Entity Times(Entity a, Entity b) => a is Integer { IsZero: true } || b is Integer { IsZero: true } ? Integer.Zero : a * b;
        }

        /// <summary>
        /// Whether <paramref name="node"/> is a logarithm, or a power to a constant exponent that is not whole, of an
        /// argument that is not real on the way and tends to the negative real line, the cut, or for the power to <c>-oo</c>
        /// along it.
        /// </summary>
        /// <remarks>
        /// Which side of the cut such an argument arrives from decides the answer, and the series takes the principal
        /// value of the leading coefficient, which is the one from above: sqrt((-x)^(x - 1)) at 0 from the right, whose
        /// argument tends to -oo from below the cut (-1.0E+20 - 3.1i at x = 1e-20, by mpmath), was +ooi where it is
        /// -ooi. An argument real on the way arrives along the cut, where the principal value is the limit, and is read.
        /// https://github.com/asc-community/AngouriMath/issues/2697
        /// </remarks>
        private static bool ArrivesOnTheCutOffTheRealLine(Entity node, Variable x)
        {
            var argument = node switch
            {
                Logf(_, var antilog) => antilog,
                Powf(var @base, var power) when @base != MathS.e && !power.ContainsNode(x) && power.Evaled is not Integer => @base,
                _ => null
            };
            if (argument is null || !argument.ContainsNode(x)
                || !argument.Nodes.Any(static n => n is Complex and not Real) && IsRealOnTheWay(argument, x))
                return false;
            // A logarithm of an argument growing without bound grows too, whichever side of the cut it is on.
            return LimitInf(argument, x, directed: true) is not { } limit
                || Bare(limit).Evaled is not Complex { IsNaN: false } value
                || value is Real { IsNegative: true } negative && (negative.IsFinite || node is Powf);
        }

        private static bool IsAnalyticFunction(Entity node)
            => node is Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arctanf or Erff or Erfcf or Erfif or Sif or Shif;

        /// <summary>
        /// Whether every logarithm in <paramref name="e"/> is of something eventually positive, and every power with an
        /// exponent that is not whole of a base that is, as the algorithm's reading of them as real needs.
        /// </summary>
        /// <remarks>
        /// The cut check above reads the value at the destination, and a sine of a vanishing argument is 0 there
        /// whichever side it comes from. Asked only of an expression holding one of the functions <see cref="Mrv"/>
        /// reads through their Taylor series, which before were declined whole: x^x at 0 from the left is
        /// <c>(-1/x)^(-1/x)</c> at <c>+oo</c>, which is not real, and under a sine it was answered <c>sin(1)</c>, and
        /// <c>sin(x)^(x - 1)</c> there <c>+oo</c>, where the library leaves a side that is not real unevaluated.
        /// https://github.com/asc-community/AngouriMath/issues/2690
        /// </remarks>
        private static bool IsRealOnTheWay(Entity e, Variable x)
        {
            foreach (var node in e.Nodes)
            {
                var positive = node switch
                {
                    Logf(var @base, var antilog) => (@base.ContainsNode(x) ? @base : null, antilog.ContainsNode(x) ? antilog : null),
                    Powf(var @base, var power) when @base != MathS.e && !power.ContainsNode(x) && power.Evaled is not Integer
                        => (@base.ContainsNode(x) ? @base : null, (Entity?)null),
                    _ => ((Entity?)null, (Entity?)null)
                };
                if (positive.Item1 is { } first && Sign(first, x) is not 1)
                    return false;
                if (positive.Item2 is { } second && Sign(second, x) is not 1)
                    return false;
            }
            return true;
        }

        /// <param name="e">The expression.</param>
        /// <param name="x">The variable tending to <c>+oo</c>.</param>
        /// <param name="directed">
        /// Whether a leading coefficient that is not real may be read for the direction it tends to, which only the
        /// limit asked for, and its leading coefficients in turn, are: a comparison of classes is not a value.
        /// </param>
        private static Entity? LimitInf(Entity e, Variable x, bool directed = false)
        {
            if (!e.ContainsNode(x))
                return e;
            if (++depth > MaxDepth) { depth--; return null; }
            try
            {
                MultithreadingFunctional.ExitIfCancelled();
                Trace($"limitinf({e.Stringize()})", "...");
                if (MrvLeadTerm(e, x, out var vanishes) is not var (coefficient, power, inARealW))
                {
                    Trace($"limitinf({e.Stringize()}) leadterm", vanishes ? "0 to a positive order" : null);
                    // Every term known cancelled, to an order above w^0: what is left is O(w^p) for some p > 0, with
                    // coefficients of slower classes than w, which tends to 0. (tanh(x + 1/x) - tanh(x)) * x at +oo,
                    // which is 0, leads with e^(2/x) / e^(2/x) - 1, which is 0 and cancels to every order the series
                    // is known to. https://github.com/asc-community/AngouriMath/issues/2850
                    return vanishes ? Integer.Zero : null;
                }
                Trace($"  leadterm({e.Stringize()})", $"({coefficient.Stringize()}, {power})");
                if (power.Sign is not { } sign)
                    return null;
                if (sign > 0)
                    return 0;                       // w^positive tends to zero
                if (sign == 0)
                    return LimitInf(coefficient, x, directed);
                // The term grows without bound, and its direction is the coefficient's only where w is positive.
                // x^(1/x) at 0 from the left, (-1/x)^(-x) at +oo, is written in w = e^(x ln(-1/x)), whose argument
                // pi x keeps turning, and with the coefficient 1 it was +oo.
                // https://github.com/asc-community/AngouriMath/issues/2697
                if (!inARealW)
                    return null;
                return Sign(coefficient, x) switch
                {
                    1 => Real.PositiveInfinity,
                    -1 => Real.NegativeInfinity,
                    _ => directed ? DirectedInfinity(coefficient, x) : null
                };
            }
            finally { depth--; }
        }

        /// <summary>
        /// The infinity in the direction <paramref name="coefficient"/> settles in, as the leading coefficient of a
        /// term <c>coefficient * w^p</c> with <c>w</c> positive and tending to 0 and <c>p</c> negative, or
        /// <see langword="null"/> where the direction does not settle on one of the axes.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The modulus of the term grows without bound, and its argument is the coefficient's, since <c>w</c> is
        /// positive: the substitution in <see cref="Rewrite"/> writes everything in a member whose exponent has a
        /// sign, which it has only where it is real. Where the coefficient tends to a number other than 0, or to an
        /// infinity with a direction, the argument tends to that one's, and the limit is the infinity in that
        /// direction, as <c>ln(x)</c> at 0 from the left is already <c>-oo</c>. x^(x - 1) at 0 from the left is
        /// (-1/x)^(-1/x - 1) at <c>+oo</c>, which leads with <c>e^(-i pi) * w^(-1)</c>, and is <c>-oo</c>:
        /// -1.0E+20 + 3.1415927i at x = -1e-20, by mpmath.
        /// </para>
        /// <para>
        /// The library writes four of these, <c>+oo</c>, <c>-oo</c>, <c>+ooi</c> and <c>-ooi</c>, and a direction
        /// off the axes is left undecided: x^(x - 1/3) at 0 from the left settles at <c>-pi/3</c>. Where the argument
        /// keeps turning, as for x^(1/x) at 0 from the left, whose phase is <c>pi/x</c>, the member written in has an
        /// exponent that is not real, and the rewriting declined before this is asked.
        /// https://github.com/asc-community/AngouriMath/issues/2697
        /// </para>
        /// </remarks>
        private static Entity? DirectedInfinity(Entity coefficient, Variable x)
        {
            if (LimitInf(coefficient, x, directed: true) is not { } limit
                || Bare(limit).Evaled is not Complex { IsNaN: false } direction)
                return null;
            var (real, imaginary) = (direction.RealPart, direction.ImaginaryPart);
            if (direction.IsFinite && direction.IsZero)
                return null;
            if (imaginary.IsZero)
                return real.IsNegative ? Real.NegativeInfinity : Real.PositiveInfinity;
            if (real.IsZero)
                return Complex.Create(Integer.Zero, imaginary.IsNegative ? Real.NegativeInfinity : Real.PositiveInfinity);
            return null;
        }

        /// <summary>
        /// Whether the expression is eventually positive, negative or identically zero, or
        /// <see langword="null"/> where that cannot be settled. This is the one place the
        /// algorithm needs an oracle it cannot have in general, so it declines rather than
        /// assumes.
        /// </summary>
        private static int? Sign(Entity e, Variable x)
        {
            if (!e.ContainsNode(x))
                return Bare(e).Evaled switch
                {
                    Real { IsNaN: false } value => value.IsZero ? 0 : value.IsNegative ? -1 : 1,
                    _ => null
                };
            if (e == x)
                return 1;
            // An exponential is positive where its exponent is real, and only there: e^(-i pi) is -1. Rewritten in
            // the mrv set, x^(x - 1) at 0 from the left, which is (-1/x)^(-1/x - 1) at +oo, leads with
            // e^(-(i pi - x) - x) times 1/w, and read as positive it was +oo, where the principal value tends to
            // -oo + i pi. https://github.com/asc-community/AngouriMath/issues/2693
            if (IsExponential(e, out var exponent))
                return IsRealOnTheWay(exponent, x) && !exponent.Nodes.Any(static node => node is Complex and not Real)
                    ? 1 : null;
            switch (e)
            {
                case Mulf(var multiplier, var multiplicand):
                    return Sign(multiplier, x) is { } left && Sign(multiplicand, x) is { } right
                        ? left * right : null;
                case Divf(var dividend, var divisor):
                    return Sign(dividend, x) is { } above && Sign(divisor, x) is { } below && below != 0
                        ? above * below : null;
            }
            return SignByLeadingTerm(e, x);
        }

        private static int? SignByLeadingTerm(Entity e, Variable x)
        {
            if (++depth > MaxDepth) { depth--; return null; }
            try
            {
                return MrvLeadTerm(e, x) is ({ } coefficient, _, true) ? Sign(coefficient, x) : null;
            }
            finally { depth--; }
        }

        private static bool IsExponential(Entity e, out Entity exponent)
        {
            if (e is Powf(var @base, var power) && @base == MathS.e)
            {
                exponent = power;
                return true;
            }
            exponent = Integer.Zero;
            return false;
        }

        private static Entity Exponential(Entity exponent) => MathS.Pow(MathS.e, exponent);

        /// <summary>
        /// Every power whose exponent moves rewritten as an exponential, which is how
        /// <see cref="Mrv"/> reads one in any case.
        /// </summary>
        /// <remarks>
        /// The mrv set holds subexpressions of the expression and <see cref="Rewrite"/>
        /// substitutes them by name, so a member has to occur in the expression as it stands.
        /// Reading b^p as exp(p * ln(b)) inside Mrv alone put a member in the set that was
        /// nowhere in the expression: for x^x / e^(x * ln(x)) the set came back holding the
        /// same exponential twice, once as the constructed e^(x * ln(x)) and once as the
        /// denominator's own e^(ln(x) * x), and the substitution found only the second. The
        /// numerator went into the series as x^x, whose leading exponent reads as +1, and the
        /// limit came back 0 where the two sides are equal and the answer is 1.
        /// https://github.com/asc-community/AngouriMath/issues/735
        /// This assumes b is positive, which is what Mrv's own reading of the same node
        /// already assumed; the algorithm is scoped to the exp-log functions, and a moving
        /// exponent over a base that changes sign is outside that class either way.
        /// </remarks>
        private static Entity AsExponentials(Entity e, Variable x) => e.Replace(node =>
            node is Powf(var @base, var power)
            && @base != MathS.e
            && power.ContainsNode(x)
                ? Exponential((power * MathS.Ln(@base)).InnerSimplified)
                : node);

        /// <summary>
        /// An exponential of a moving multiple of a logarithm, e^(k ln u), as the power it is, u^k; anything else as it is.
        /// </summary>
        /// <remarks>
        /// They are the same value for any k, and a moving k is never the constant fraction under which u^k would take a
        /// real root, which is why the simplifier no longer makes this rewrite and why a limit can. The power is asked first,
        /// as it was when the simplifier wrote the exponential as the power, and the exponential where that is not answered,
        /// since the two are read by different rules. Asked as the exponential first, x - e^(x ln(x + 1)) at -1 from the
        /// left was -oo, its exponential's limit taken as e to the limit of the exponent, where it is +oo
        /// (1.0000002E+8 - 3.14i at x = -1 - 1e-8, by mpmath); e^(x ln(x)) x at 0 is 0 from each side, and was undecided.
        /// https://github.com/asc-community/AngouriMath/issues/2895
        /// </remarks>
        internal static Entity AsThePowerItIs(Entity e, Variable x)
            => IsExponential(e, out var exponent) && exponent switch
            {
                Mulf(var k, Logf(var @base, var u)) when @base == MathS.e && k.ContainsNode(x) => MathS.Pow(u, k),
                Mulf(Logf(var @base, var u), var k) when @base == MathS.e && k.ContainsNode(x) => MathS.Pow(u, k),
                _ => null
            } is { } power ? power : e;

        /// <summary>Every exponential in <paramref name="e"/> that <see cref="AsThePowerItIs"/> writes as a power, so written.</summary>
        internal static Entity AsPowers(Entity e, Variable x)
            => e.Nodes.Any(node => !ReferenceEquals(AsThePowerItIs(node, x), node)) ? e.Replace(node => AsThePowerItIs(node, x)) : e;

        /// <summary>
        /// The expression without the domain conditions simplification leaves behind. A limit
        /// is taken of an expression read as continuous, so a condition that excludes a point
        /// says nothing about it: x/x simplifies to 1 provided x is not zero, and what is
        /// wanted here is the 1.
        /// </summary>
        private static Entity Bare(Entity e)
        {
            while (e is Providedf(var inner, _)) e = inner;
            return e;
        }

        /// <summary>
        /// Which of the two grows faster: 1 for the first, -1 for the second, 0 for the same
        /// comparability class, or <see langword="null"/> where it cannot be told.
        /// </summary>
        private static int? Compare(Entity a, Entity b, Variable x)
        {
            // The logarithm of an exponential is taken off directly rather than left as
            // log(exp(...)), which the ratio below would never be able to settle.
            var logA = IsExponential(a, out var powerA) ? powerA : MathS.Ln(a);
            var logB = IsExponential(b, out var powerB) ? powerB : MathS.Ln(b);
            if (LimitInf(Bare((logA / logB).Simplify()), x) is not { } ratio)
                return null;
            ratio = Bare(ratio);
            if (ratio.Evaled is Complex { IsZero: true })
                return -1;
            if (IsInfinite(ratio))
                return 1;
            return ratio.Evaled is Complex { IsNaN: false } ? 0 : null;
        }

        private static bool IsInfinite(Entity e)
            => Bare(e).Evaled is Real { IsFinite: false, IsNaN: false };

        /// <summary>
        /// The set of subexpressions in the fastest growing comparability class present, or
        /// <see langword="null"/> if the expression is outside what this can read.
        /// </summary>
        private static HashSet<Entity>? Mrv(Entity e, Variable x)
        {
            MultithreadingFunctional.ExitIfCancelled();
            if (!e.ContainsNode(x))
                return new HashSet<Entity>();
            if (e == x)
                return new HashSet<Entity> { x };
            switch (e)
            {
                case Sumf(var sumLeft, var sumRight):
                    return Both(sumLeft, sumRight);
                case Minusf(var minuend, var subtrahend):
                    return Both(minuend, subtrahend);
                case Mulf(var multiplier, var multiplicand):
                    return Both(multiplier, multiplicand);
                case Divf(var dividend, var divisor):
                    return Both(dividend, divisor);

                case Powf(var @base, var power) when @base == MathS.e && power == x:
                    return new HashSet<Entity> { e };   // e^x, without asking for the limit of x

                case Powf(var @base, var power) when @base == MathS.e:
                    {
                        if (Mrv(power, x) is not { } inner)
                            return null;
                        if (LimitInf(power, x) is not { } limit)
                            return null;
                        return IsInfinite(limit)
                            ? MrvMax(new HashSet<Entity> { e }, inner, x)
                            : inner;
                    }

                case Powf(var @base, var power) when !power.ContainsNode(x):
                    return Mrv(@base, x);

                case Powf(var @base, var power):
                    // b^p with x in the exponent is exp(p log b), which the case above reads.
                    return Mrv(Exponential(power * MathS.Ln(@base)), x);

                case Logf(var @base, var antilog) when !@base.ContainsNode(x):
                    return Mrv(antilog, x);

                // A function analytic where its argument ends up is a power series in how far the argument still
                // is from there, so it is in no class of its own: it is in its argument's.
                // https://github.com/asc-community/AngouriMath/issues/2690
                case Sinf or Cosf or Tanf or Cotanf or Secantf or Cosecantf or Arctanf or Erff or Erfcf or Erfif or Sif or Shif
                    when AnalyticWhereItsArgumentEndsUp(e, x) is { } argument:
                    return Mrv(argument, x);

                default:
                    // Anything else -- a sine of an argument that does not settle, an unknown
                    // function, a factorial -- has no comparability class this knows how to place.
                    return null;
            }

            HashSet<Entity>? Both(Entity left, Entity right)
                => Mrv(left, x) is { } a && Mrv(right, x) is { } b ? MrvMax(a, b, x) : null;
        }

        /// <summary>
        /// The argument of a trigonometric function, the arctangent, an error function or the sine or hyperbolic sine
        /// integral, where it tends to a finite
        /// real number at which the function is analytic, or <see langword="null"/>.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The algorithm is proved for the exp-log functions, and nothing in it needs more of a function analytic at
        /// the limit of its argument: <c>f(u)</c> with <c>u</c> tending to <c>c</c> is the Taylor series of <c>f</c> at
        /// <c>c</c> in <c>u - c</c>, which vanishes, so <c>f(u)</c> is in no class faster than <c>u</c>'s, and its
        /// series is that Taylor series composed with the series of <c>u</c>. A sine whose argument runs off to
        /// infinity has no limit and no class, and is still declined.
        /// </para>
        /// <para>
        /// The tangent and secant are analytic off the zeros of the cosine, the cotangent and cosecant off the zeros of
        /// the sine, and those are only asked at a limit whose cosine or sine is clear of 0; the arctangent, the error
        /// functions and the sine and hyperbolic sine integrals are analytic on the whole real line. Without this, a cosine held this out of every limit at
        /// <c>+oo</c> it appeared in, and of every limit at a finite point moved out to <c>+oo</c> with it: <c>ln(x) cos(x) - ln(x)</c> at 0 from the right, which is <c>ln(1/x) (1 - cos(1/x))</c>
        /// there and tends to 0, was left unevaluated, where with <c>e^x</c> in place of the cosine it was answered.
        /// https://github.com/asc-community/AngouriMath/issues/2690
        /// </para>
        /// <para>
        /// The antiderivative of <c>ln(x) Shi(x)</c> at 0 is <c>ln(x) (x Shi(x) - cosh(x)) + ln(x)</c> and terms with a
        /// finite limit once its <c>Chi(x)</c> is read as <c>eulergamma + ln(x)</c>, an infinity less an infinity that
        /// nothing else settled within twenty seconds, and the hyperbolic sine integral in it held the algorithm out.
        /// https://github.com/asc-community/AngouriMath/issues/2694
        /// </para>
        /// </remarks>
        private static Entity? AnalyticWhereItsArgumentEndsUp(Entity e, Variable x)
        {
            var argument = e switch
            {
                Sinf(var u) => u,
                Cosf(var u) => u,
                Tanf(var u) => u,
                Cotanf(var u) => u,
                Secantf(var u) => u,
                Cosecantf(var u) => u,
                Arctanf(var u) => u,
                Erff(var u) => u,
                Erfcf(var u) => u,
                Erfif(var u) => u,
                Sif(var u) => u,
                Shif(var u) => u,
                _ => null
            };
            if (argument is null || !argument.ContainsNode(x))
                return null;
            if (LimitInf(argument, x) is not { } limit
                || Bare(limit).Evaled is not Real { IsFinite: true, IsNaN: false } at)
                return null;
            const double clearOfZero = 1e-12;
            return e switch
            {
                Tanf or Secantf => System.Math.Abs(System.Math.Cos(at.EDecimal.ToDouble())) > clearOfZero ? argument : null,
                Cotanf or Cosecantf => System.Math.Abs(System.Math.Sin(at.EDecimal.ToDouble())) > clearOfZero ? argument : null,
                _ => argument
            };
        }

        private static HashSet<Entity>? MrvMax(HashSet<Entity> f, HashSet<Entity> g, Variable x)
        {
            if (f.Count == 0) return g;
            if (g.Count == 0) return f;
            if (f.Overlaps(g)) return Union(f, g);
            return Compare(f.First(), g.First(), x) switch
            {
                1 => f,
                -1 => g,
                0 => Union(f, g),
                _ => null
            };
        }

        private static HashSet<Entity> Union(HashSet<Entity> f, HashSet<Entity> g)
        {
            var result = new HashSet<Entity>(f);
            result.UnionWith(g);
            return result;
        }

        /// <summary>
        /// The leading coefficient of the expression and the exponent it sits at, once the
        /// expression has been rewritten in terms of one member of its mrv set.
        /// </summary>
        /// <remarks>
        /// The third element says whether <c>w</c> is real, which it is where the logarithm it is written with is: a
        /// member whose exponent is not real tends to 0 in modulus, which the series and its leading exponent rest on,
        /// but its argument need not settle, and the sign or direction of a term that does not vanish is then not the
        /// coefficient's. https://github.com/asc-community/AngouriMath/issues/2697
        /// </remarks>
        private static (Entity Coefficient, SeriesExponent Power, bool InARealW)? MrvLeadTerm(Entity e, Variable x)
            => MrvLeadTerm(e, x, out _);

        /// <inheritdoc cref="MrvLeadTerm(Entity, Variable)"/>
        /// <param name="e">The expression.</param>
        /// <param name="x">The variable, tending to +oo.</param>
        /// <param name="vanishes">
        /// Where there is no leading term: whether every term of the series was known to cancel to an order above
        /// <c>w^0</c>, in a real <c>w</c>, so that the expression is <c>O(w^p)</c> for some <c>p &gt; 0</c>.
        /// </param>
        private static (Entity Coefficient, SeriesExponent Power, bool InARealW)? MrvLeadTerm(Entity e, Variable x, out bool vanishes)
        {
            vanishes = false;
            if (!e.ContainsNode(x))
                return (e, SeriesExponent.Zero, true);
            if (Mrv(e, x) is not { } omega)
            { Trace($"  mrv({e.Stringize()})", null); return null; }
            Trace($"  mrv({e.Stringize()})", "{" + string.Join(", ", omega.Select(o => o.Stringize())) + "}");
            if (omega.Count == 0)
                return (e, SeriesExponent.Zero, true);

            if (omega.Contains(x))
            {
                // Everything is in the class of x or below, which this cannot resolve: the
                // series would come back as the expression itself times w^0. Substituting
                // e^x for x leaves the limit alone, since e^x tends to infinity, and lifts
                // every class above that of x -- log(x) becomes x, and x becomes e^x, which
                // is an exponential the algorithm can use.
                // Substituted into rather than worked out again: asking for the mrv set of
                // the lifted expression would ask for the limit of x, which is the problem
                // being solved, and the two would call each other until the depth ran out.
                var lifted = new HashSet<Entity>();
                foreach (var member in omega)
                    lifted.Add(member.Substitute(x, Exponential(x)));
                e = e.Substitute(x, Exponential(x));
                omega = lifted;
            }

            var w = Variable.CreateTemp(e.Vars);
            if (Rewrite(e, omega, x, w) is not var (rewritten, logarithmOfW))
            { Trace($"  rewrite({e.Stringize()})", null); return null; }
            Trace($"  rewrite -> ", $"{rewritten.Stringize()}   logw={logarithmOfW.Stringize()}");

            // How far the series has to be carried is not known in advance -- the leading
            // terms may cancel, which is the case the whole algorithm exists for -- so the
            // order is raised until something survives.
            for (var order = 2; order <= 32; order *= 2)
            {
                MultithreadingFunctional.ExitIfCancelled();
                SeriesExponent.Undecided = false;
                var series = AsymptoticSeries.Expand(rewritten, w, logarithmOfW, SeriesExponent.Of(order));
                var undecided = SeriesExponent.Undecided;
                SeriesExponent.Undecided = false;
                // Two exponents that could not be told apart may be one power written two ways,
                // whose terms did not merge, so no leading term read from it can be trusted.
                // https://github.com/asc-community/AngouriMath/issues/2597
                if (undecided)
                { Trace($"  series(order {order})", "undecided exponents"); vanishes = false; return null; }
                if (series is null)
                { Trace($"  series(order {order})", null); vanishes = false; return null; }
                var leading = series.LeadingTerm();
                (undecided, SeriesExponent.Undecided) = (SeriesExponent.Undecided, false);
                if (undecided)
                { Trace($"  series(order {order})", "a leading coefficient that may be 0"); vanishes = false; return null; }
                if (leading is not var (coefficient, power))
                {
                    vanishes = series.Order.Sign is > 0
                        && !logarithmOfW.Nodes.Any(static node => node is Complex and not Real) && IsRealOnTheWay(logarithmOfW, x);
                    continue;                       // everything cancelled; look further out
                }
                vanishes = false;
                // The coefficient has to be free of w and slower than it, or the split into
                // coefficient and power is not the one the algorithm's conclusion rests on.
                return coefficient.ContainsNode(w) ? null
                    : (coefficient, power,
                       !logarithmOfW.Nodes.Any(static node => node is Complex and not Real) && IsRealOnTheWay(logarithmOfW, x));
            }
            return null;
        }

        /// <summary>
        /// The expression rewritten with every member of its mrv set expressed as a power of
        /// one of them, together with the value of the logarithm of that one.
        /// </summary>
        private static (Entity Rewritten, Entity LogarithmOfW)? Rewrite(
            Entity e, HashSet<Entity> omega, Variable x, Variable w)
        {
            var members = new List<(Entity Member, Entity Exponent)>();
            foreach (var member in omega)
            {
                if (!IsExponential(member, out var exponent))
                    return null;                    // after lifting, every member is an exponential
                members.Add((member, exponent));
            }

            // A member containing another member has to be rewritten before the one it
            // contains, or the inner one is no longer there to be found. The one containing
            // none of the others is the one everything is written in terms of: choosing any
            // other reintroduces a member inside the coefficients, and the leading
            // coefficient then lies in the same class as w, which is what the conclusion
            // below is not allowed to rest on.
            int Contained(Entity member)
                => members.Count(other => other.Member != member && member.ContainsNode(other.Member));
            members.Sort((a, b) => Contained(b.Member).CompareTo(Contained(a.Member)));

            var (_, chosen) = members[members.Count - 1];
            if (Sign(chosen, x) is not { } signOfExponent || signOfExponent == 0)
                return null;

            // w has to tend to zero. Where the chosen member runs off to infinity it is its
            // reciprocal that does, so the substitution is by 1/w and the logarithm flips.
            Entity substituted = signOfExponent > 0 ? 1 / w : w;
            var logarithmOfW = signOfExponent > 0 ? -chosen : chosen;

            var rewritten = e;
            foreach (var (member, exponent) in members)
            {
                if (LimitInf(Bare((exponent / chosen).Simplify()), x) is not { } comparison)
                    return null;
                comparison = Bare(comparison);
                Entity power;
                Entity powerOfW;
                if (comparison.Evaled is Rational rational)
                {
                    if (!rational.ERational.IsFinite)
                        return null;
                    power = rational;
                    powerOfW = MathS.Pow(substituted, power);
                }
                // An irrational ratio, as for 3^x written in w = 2^(-x): the power is
                // -ln(3)/ln(2), which the series carries as an exponent of its own.
                // https://github.com/asc-community/AngouriMath/issues/2597
                else if (comparison.Evaled is Real { IsFinite: true, IsNaN: false }
                         && SeriesExponent.Of(comparison) is { IsRational: false })
                {
                    power = comparison;
                    powerOfW = MathS.Pow(w, signOfExponent > 0 ? -comparison : comparison);
                }
                else
                    return null;
                // exp(exponent - c * chosen) is left as one exponential on purpose. Splitting
                // it into a product of exponentials would put back a function of a faster
                // class than w and the series below would no longer mean anything.
                var coefficient = Exponential(Bare((exponent - power * chosen).Simplify()));
                rewritten = rewritten.Substitute(member, coefficient * powerOfW);
            }
            if (rewritten.ContainsNode(x) && !logarithmOfW.ContainsNode(x))
                return null;
            // A member the substitution did not find is a member left in the series, where it
            // is read as part of a coefficient and the conclusion is drawn from a leading term
            // that is not the leading term. There is nothing to salvage from that, and saying
            // nothing is the only safe reading -- this is where x^x / e^(x * ln(x)) answered 0.
            if (members.Any(member => rewritten.ContainsNode(member.Member)))
                return null;
            return (rewritten, logarithmOfW);
        }
    }
}
